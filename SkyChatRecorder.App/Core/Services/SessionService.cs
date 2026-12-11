using SkyChatRecorder.Core.Models;
namespace SkyChatRecorder.Core.Services;
public sealed record SessionDeletionResult(bool Deleted,bool CleanupPending,string? ReplacementSessionId);
public sealed record SpeakerBatchResult(int Requested,int Matched,int Updated,bool Saved);
public sealed class SessionService
{
    private readonly string dir;
    // A single global async writer is deliberately simpler than per-session locks.
    private readonly SemaphoreSlim gate=new(1,1);
    private readonly Dictionary<string,SessionDocument> documents=new(StringComparer.Ordinal);
    private readonly HashSet<string> dirty=new();
    public event Action<string>? Changed;
    public event Action<string,string>? SaveState;
    public List<string> RecoveryNotices {get;}=new();
    public SessionService(string root){dir=Path.Combine(root,"sessions");Directory.CreateDirectory(dir);}
    private string PathFor(string id){if(!Guid.TryParseExact(id,"N",out _))throw new InvalidDataException("无效会话 ID");return Path.Combine(dir,id+".json");}
    private static SessionDocument Validate(SessionDocument d,string id)
    {
        if(d.SchemaVersion!=1||d.SessionId!=id||d.Entries==null||d.ImportedFileHashes==null||d.NextCaptureSequence<1)throw new InvalidDataException("Invalid session");
        if(d.Entries.Any(e=>e.SessionId!=id||!Guid.TryParseExact(e.Id,"N",out _)||!Guid.TryParseExact(e.BatchId,"N",out _))||d.Entries.Select(e=>e.Id).Distinct().Count()!=d.Entries.Count)throw new InvalidDataException("Invalid entry identity");
        if(d.CustomSpeakers==null||d.CustomSpeakers.Count>SpeakerCatalog.MaxCustom||
           d.CustomSpeakers.Any(n=>SpeakerCatalog.ValidateName(n)!=n)||
           d.CustomSpeakers.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=d.CustomSpeakers.Count||
           d.Entries.Any(e=>!SpeakerCatalog.IsValidChoice(d.CustomSpeakers,new SpeakerChoice(e.Speaker,e.CustomSpeakerName))))
            throw new InvalidDataException("Invalid speaker catalog or identity");
        if(d.Entries.Count>0)d.NextCaptureSequence=Math.Max(d.NextCaptureSequence,d.Entries.Max(e=>e.CaptureSequence)+1);
        return d;
    }
    private static SessionDocument Clone(SessionDocument d)=>JsonSerializer.Deserialize<SessionDocument>(JsonSerializer.Serialize(d,AtomicJson.Options),AtomicJson.Options)!;
    private async Task<T> Locked<T>(Func<T> work){await gate.WaitAsync().ConfigureAwait(false);try{return await Task.Run(work).ConfigureAwait(false);}finally{gate.Release();}}
    private SessionDocument Get(string id)=>documents.TryGetValue(id,out var d)?d:throw new InvalidOperationException("会话不存在");
    private void Persist(SessionDocument d,bool preserveBackup=false)
    {
        dirty.Add(d.SessionId);SaveState?.Invoke(d.SessionId,"保存中");
        try{AtomicJson.Write(PathFor(d.SessionId),d,preserveBackup);dirty.Remove(d.SessionId);SaveState?.Invoke(d.SessionId,"已保存");}
        catch{SaveState?.Invoke(d.SessionId,"保存失败（点击重试）");}
    }
    private void Commit(SessionDocument d)
    {
        DeduplicationService.RecomputeSoftDuplicates(d.Entries);
        d.Revision++;d.UpdatedAt=DateTimeOffset.Now;
        Persist(d);Changed?.Invoke(d.SessionId);
    }
    // The durable marker is authoritative before any chat bytes are removed. A crash
    // between deleting the main file and its backup must never resurrect a session.
    private string DeleteMarker(string id)=>PathFor(id)+".deleted";
    private bool CleanupDeletedFiles(string id)
    {
        var p=PathFor(id);bool ok=true;
        void Remove(string file){try{File.Delete(file);}catch(IOException){ok=false;}catch(UnauthorizedAccessException){ok=false;}}
        Remove(p);Remove(p+".bak");
        try{foreach(var tmp in Directory.EnumerateFiles(dir,id+".json.*.tmp"))Remove(tmp);}
        catch(IOException){ok=false;}catch(UnauthorizedAccessException){ok=false;}
        return ok;
    }
    public Task InitializeAsync()=>Locked(()=>{
        // A committed deletion wins over both the normal file and the recovery backup.
        var deleted=Directory.EnumerateFiles(dir,"*.json.deleted")
            .Select(p=>Path.GetFileName(p)[..^13])
            .Where(id=>Guid.TryParseExact(id,"N",out _)).ToHashSet(StringComparer.Ordinal);
        foreach(var id in deleted)
            if(!CleanupDeletedFiles(id))RecoveryNotices.Add("已删除会话 "+id+" 的残留文件暂无法清理。");
        var ids=Directory.EnumerateFiles(dir,"*.json").Select(Path.GetFileNameWithoutExtension)
            .Concat(Directory.EnumerateFiles(dir,"*.json.bak").Select(p=>Path.GetFileName(p)[..^9]))
            .Where(id=>Guid.TryParseExact(id,"N",out _)&&!deleted.Contains(id!)).Distinct().ToArray();
        foreach(var id in ids)
        {
            var p=PathFor(id!);SessionDocument d;
            try{d=Validate(AtomicJson.Read<SessionDocument>(p),id!);}
            catch
            {
                try{d=Validate(AtomicJson.Read<SessionDocument>(p+".bak"),id!);AtomicJson.Write(p,d,true);RecoveryNotices.Add("会话 "+id+" 从备份恢复。");}
                catch{RecoveryNotices.Add("会话 "+id+" 主文件和备份无法读取，原文件保留。");continue;}
            }
            documents.Add(id!,d);
            bool changed=false;
            foreach(var e in d.Entries.Where(e=>e.Status==EntryStatus.Pending)){e.Status=EntryStatus.Interrupted;e.ErrorMessage="上次中断，点击重试";changed=true;}
            if(changed)Commit(d);
        }
        return true;
    });
    public Task<IReadOnlyList<SessionInfo>> ListAsync()=>Locked<IReadOnlyList<SessionInfo>>(()=>documents.Values.OrderByDescending(d=>d.UpdatedAt).Select(d=>new SessionInfo(d.SessionId,d.CreatedAt,d.UpdatedAt,d.Entries.Count)).ToArray());
    private string NewSession(){var d=new SessionDocument();documents.Add(d.SessionId,d);Commit(d);return d.SessionId;}
    public Task<string> NewAsync()=>Locked(NewSession);
    public Task<SessionDeletionResult> DeleteSessionAsync(string id)=>Locked(()=>{
        if(!documents.ContainsKey(id))return new SessionDeletionResult(false,false,null);
        // If this durable write fails, do not change the in-memory session or either recovery file.
        AtomicJson.Write(DeleteMarker(id),new{SessionId=id,DeletedAt=DateTimeOffset.UtcNow});
        documents.Remove(id);dirty.Remove(id);
        bool cleaned=CleanupDeletedFiles(id);
        // Keep at least one usable session; late tasks for the old ID cannot target the replacement.
        var replacement=documents.Values.OrderByDescending(d=>d.UpdatedAt).FirstOrDefault()?.SessionId??NewSession();
        return new SessionDeletionResult(true,!cleaned,replacement);
    });
    public Task<SessionDocument> SnapshotAsync(string id)=>Locked(()=>Clone(Get(id)));
    public Task<SessionDocument?> TrySnapshotAsync(string id)=>Locked<SessionDocument?>(()=>documents.TryGetValue(id,out var d)?Clone(d):null);
    public Task<bool> IsSavedAsync(string id)=>Locked(()=>documents.ContainsKey(id)&&!dirty.Contains(id));
    public Task<bool> FlushAsync()=>Locked(()=>{foreach(var id in dirty.ToArray())Persist(Get(id));return dirty.Count==0;});
    public Task<bool> RetrySaveAsync(string id)=>Locked(()=>{if(!documents.TryGetValue(id,out var d))return false;Persist(d);return !dirty.Contains(id);});
    private static ChatEntry NewEntry(SessionDocument d,EntrySource source,DateTimeOffset at)=>new(){SessionId=d.SessionId,Source=source,ObservedAt=at,CaptureSequence=d.NextCaptureSequence++};
    public Task<string?> AddTextAsync(string id,string text,EntrySource source,DateTimeOffset? at=null,SpeakerRole speaker=SpeakerRole.Unknown)=>Locked<string?>(()=>{
        text=text.Replace("\r\n","\n").Replace("\r","\n");if(string.IsNullOrWhiteSpace(text))return null;
        if(!documents.TryGetValue(id,out var d))return null;
        if(!SpeakerCatalog.IsValidChoice(d.CustomSpeakers,new SpeakerChoice(speaker)))throw new ArgumentException("Invalid built-in speaker.");
        var e=NewEntry(d,source,at??DateTimeOffset.Now);e.Speaker=speaker;e.OriginalText=e.Text=text;d.Entries.Add(e);Commit(d);return e.Id;
    });
    private static VisionTicket Ticket(ChatEntry e,bool full)=>new(e.SessionId,e.BatchId,e.AttemptGeneration,e.CaptureSequence,e.ObservedAt,e.ImagePath!,e.ImageSha256!,full);
    public Task<VisionTicket?> CreatePendingAsync(string id,ImportedImage image,bool imported,bool full=false)=>Locked<VisionTicket?>(()=>{
        if(!documents.TryGetValue(id,out var d))return null;
        // A repeated input identity is idempotent, but identical pixels from different capture times are not the same conversation.
        string importKey=$"{image.Sha256}|{image.ObservedAt.UtcTicks}|{image.Suffix}";
        if(imported&&!d.ImportedFileHashes.Add(importKey))return null;
        var e=NewEntry(d,EntrySource.Ocr,image.ObservedAt);e.Status=EntryStatus.Pending;e.TimeSourceNote=image.TimeSourceNote;e.ImagePath=image.Path;e.ImageSha256=image.Sha256;e.IsImported=imported;e.ImportKey=imported?importKey:null;
        d.Entries.Add(e);Commit(d);return Ticket(e,full);
    });
    // Imported hashes are kept for a completed no-chat import too; explicit deletion of a batch releases its hash.
    public Task<bool> DeleteAsync(string id,string entryId)=>Locked(()=>{
        if(!documents.TryGetValue(id,out var d))return false;
        var e=d.Entries.FirstOrDefault(x=>x.Id==entryId);if(e==null)return false;
        d.Entries.Remove(e);
        if(e.IsImported&&e.ImportKey!=null&&!d.Entries.Any(x=>x.ImportKey==e.ImportKey))d.ImportedFileHashes.Remove(e.ImportKey);
        Commit(d);return true;
    });
    public Task<bool> EditAsync(string id,string entryId,string? text=null,SpeakerRole? speaker=null,bool restore=false)=>Locked(()=>{
        if(!documents.TryGetValue(id,out var d))return false;
        var e=d.Entries.FirstOrDefault(x=>x.Id==entryId&&x.Status==EntryStatus.Done);if(e==null)return false;
        if(speaker!=null&&!SpeakerCatalog.IsValidChoice(d.CustomSpeakers,new SpeakerChoice(speaker.Value)))
            throw new ArgumentException("Invalid built-in speaker.");
        if(text!=null)e.Text=text.Replace("\r\n","\n").Replace("\r","\n");
        if(speaker!=null){e.Speaker=speaker.Value;e.CustomSpeakerName=null;}
        if(text!=null||speaker!=null||restore)e.UserPinned=true;
        Commit(d);return true;
    });
    // Freeze the exact selected identities at submission. One writer transaction and
    // one recomputation/save for the whole selection, never a loop of individual saves.
    public Task<SpeakerBatchResult> SetSpeakersAsync(string id,IEnumerable<string> entryIds,SpeakerChoice choice)
    {
        var ids=entryIds.ToHashSet(StringComparer.Ordinal);
        return Locked(()=>{
            if(!documents.TryGetValue(id,out var d))return new SpeakerBatchResult(ids.Count,0,0,false);
            if(!SpeakerCatalog.IsValidChoice(d.CustomSpeakers,choice))throw new ArgumentException("该发言方不存在，请重新选择。");
            int matched=0,updated=0;
            foreach(var e in d.Entries)
            {
                if(e.Status!=EntryStatus.Done||!ids.Contains(e.Id))continue;
                matched++;
                if(choice.Matches(e))continue;
                e.Speaker=choice.Role;e.CustomSpeakerName=choice.CustomName;
                e.UserPinned=true;updated++;
            }
            if(updated>0)Commit(d);
            return new SpeakerBatchResult(ids.Count,matched,updated,!dirty.Contains(id));
        });
    }

    public Task<bool> AddCustomSpeakerAsync(string id,string name)=>Locked(()=>{
        if(!documents.TryGetValue(id,out var d))return false;
        name=SpeakerCatalog.ValidateName(name);
        if(d.CustomSpeakers.Count>=SpeakerCatalog.MaxCustom)throw new ArgumentException("每个会话最多添加 5 个自定义发言方。");
        SpeakerCatalog.ValidateNewName(d.CustomSpeakers,name);
        d.CustomSpeakers.Add(name);Commit(d);return !dirty.Contains(id);
    });
    public Task<bool> RenameCustomSpeakerAsync(string id,string oldName,string name)=>Locked(()=>{
        if(!documents.TryGetValue(id,out var d))return false;
        int index=d.CustomSpeakers.IndexOf(oldName);
        if(index<0)throw new ArgumentException("该发言方不存在。");
        name=SpeakerCatalog.ValidateName(name);
        SpeakerCatalog.ValidateNewName(d.CustomSpeakers,name,oldName);
        if(name==oldName)return !dirty.Contains(id);
        d.CustomSpeakers[index]=name;
        foreach(var e in d.Entries.Where(e=>e.Speaker==SpeakerRole.Custom&&e.CustomSpeakerName==oldName))
            e.CustomSpeakerName=name;
        Commit(d);return !dirty.Contains(id);
    });
    public Task<bool> RemoveCustomSpeakerAsync(string id,string name)=>Locked(()=>{
        if(!documents.TryGetValue(id,out var d))return false;
        if(d.Entries.Any(e=>e.Speaker==SpeakerRole.Custom&&e.CustomSpeakerName==name))
            throw new ArgumentException("仍有记录使用该发言方，请先筛选并改为其他标注。");
        if(!d.CustomSpeakers.Remove(name))throw new ArgumentException("该发言方不存在。");
        Commit(d);return !dirty.Contains(id);
    });

    public Task<VisionTicket?> RetryAsync(string id,string entryId,bool full)=>Locked<VisionTicket?>(()=>{
        if(!documents.TryGetValue(id,out var d))return null;
        var e=d.Entries.FirstOrDefault(x=>x.Id==entryId&&x.Source==EntrySource.Ocr&&x.ImagePath!=null&&x.ImageSha256!=null);
        if(e==null)return null;
        if(!File.Exists(e.ImagePath)||FilenameTimestampParser.HashFile(e.ImagePath)!=e.ImageSha256)throw new IOException("原图已移动、删除或修改，不能重试。");
        if(e.Status==EntryStatus.Done)
        {
            // A new observation keeps all previous OriginalText and manual pins intact.
            if(e.Confidence!=OcrConfidence.Low)return null;
            var n=NewEntry(d,EntrySource.Ocr,e.ObservedAt);n.Status=EntryStatus.Pending;n.TimeSourceNote=e.TimeSourceNote;n.ImagePath=e.ImagePath;n.ImageSha256=e.ImageSha256;
            d.Entries.Add(n);Commit(d);return Ticket(n,full);
        }
        e.AttemptGeneration++;e.Status=EntryStatus.Pending;e.ErrorMessage=null;Commit(d);return Ticket(e,full);
    });
    public Task<bool> CompleteAsync(VisionTicket t,VisionResult? result,string? error=null,bool interrupted=false,CancellationToken cancellationToken=default)=>Locked(()=>{
        if(!documents.TryGetValue(t.SessionId,out var d))return false;
        var e=d.Entries.FirstOrDefault(x=>x.BatchId==t.BatchId&&x.Status==EntryStatus.Pending&&x.AttemptGeneration==t.AttemptGeneration);
        if(e==null||e.CaptureSequence!=t.CaptureSequence||e.ObservedAt!=t.ObservedAt||e.ImagePath!=t.ImagePath||e.ImageSha256!=t.ImageSha256)return false;
        if(cancellationToken.IsCancellationRequested){e.AttemptGeneration++;e.Status=EntryStatus.Interrupted;e.ErrorMessage="已取消，点击重试";Commit(d);return false;}
        if(result==null){e.Status=interrupted?EntryStatus.Interrupted:EntryStatus.Error;e.ErrorMessage=error??"识图失败";Commit(d);return true;}
        if(result.Messages.Any(m=>!SpeakerCatalog.IsValidChoice(d.CustomSpeakers,new SpeakerChoice(m.Speaker))))
            throw new InvalidDataException("识图发言人必须为默认角色。");
        d.Entries.Remove(e);
        for(int i=0;i<result.Messages.Count;i++)
        {
            var m=result.Messages[i];d.Entries.Add(new ChatEntry{Id=i==0?e.Id:Guid.NewGuid().ToString("N"),SessionId=e.SessionId,BatchId=e.BatchId,
                CaptureSequence=e.CaptureSequence,ObservedAt=e.ObservedAt,MessageIndex=i,TimeSourceNote=e.TimeSourceNote,Source=EntrySource.Ocr,
                Speaker=m.Speaker,Confidence=m.Confidence,OriginalText=m.Text,Text=m.Text,ImagePath=e.ImagePath,ImageSha256=e.ImageSha256,
                SceneType=result.SceneType,AttemptGeneration=e.AttemptGeneration,IsImported=e.IsImported,ImportKey=e.ImportKey});
        }
        Commit(d);return true;
    });
    public Task<bool> InterruptAsync(VisionTicket t)=>Locked(()=>{
        if(!documents.TryGetValue(t.SessionId,out var d))return false;
        var e=d.Entries.FirstOrDefault(x=>x.BatchId==t.BatchId&&x.Status==EntryStatus.Pending&&x.AttemptGeneration==t.AttemptGeneration);
        if(e==null)return false;
        e.AttemptGeneration++;e.Status=EntryStatus.Interrupted;e.ErrorMessage="已取消，点击重试";Commit(d);return true;
    });
    public static string Export(IEnumerable<ChatEntry> entries,bool markdown,bool tags,bool includeTextHeader=false)
    {
        var items=DeduplicationService.Ordered(entries.Where(e=>e.Status==EntryStatus.Done&&!e.IsCollapsedDuplicate)).ToArray();
        var b=new StringBuilder();
        if(markdown)b.AppendLine("# 光遇聊天记录").AppendLine().AppendLine($"共 {items.Length} 条 · 剪贴板 {items.Count(x=>x.Source==EntrySource.Clipboard)} · 识图 {items.Count(x=>x.Source==EntrySource.Ocr)} · 手动 {items.Count(x=>x.Source==EntrySource.Manual)}").AppendLine().AppendLine("时间为采集时间，并非实际发送时间。").AppendLine();
        if(!markdown&&includeTextHeader)b.AppendLine("光遇聊天记录 · 以下时间为采集时间，并非实际发送时间。").AppendLine();
        DateTime? date=null;
        foreach(var e in items)
        {
            var local=e.ObservedAt.LocalDateTime;
            if(date!=local.Date){date=local.Date;b.AppendLine(markdown?$"## {date:yyyy-MM-dd}":$"=== {date:yyyy-MM-dd} ===");}
            string s=$"[{local:HH:mm:ss}] "+(tags&&e.Speaker!=SpeakerRole.Unknown?$"[{SpeakerChoice.Of(e).Label}] ":"")+e.Text;
            if(markdown){int ticks=3;while(s.Contains(new string('`',ticks)))ticks++;string fence=new('`',ticks);b.AppendLine(fence).AppendLine(s).AppendLine(fence).AppendLine();}
            else b.AppendLine(s);
        }
        return b.ToString();
    }
}
