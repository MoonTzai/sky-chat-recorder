using SkyChatRecorder.Core.Models;
using SkyChatRecorder.Core.Services;

namespace SkyChatRecorder.UI;

public sealed class SessionViewModel : INotifyPropertyChanged
{
    private readonly SessionService service;
    private long generation;
    private readonly HashSet<string> expanded = new();
    // Shared row identities preserve editing drafts across the independent projections.
    private readonly Dictionary<string,TimelineRow> rowCache = new(StringComparer.Ordinal);
    public ObservableCollection<TimelineRow> Rows { get; } = new();
    public ObservableCollection<TimelineRow> WorkbenchRows { get; } = new();
    public IReadOnlyList<SessionInfo> Sessions { get; private set; } = Array.Empty<SessionInfo>();
    public string? SessionId { get; private set; }
    public SessionDocument? Snapshot { get; private set; }
    public string SaveStatus { get; private set; } = "准备中";

    public IReadOnlyList<SpeakerChoice> SpeakerOptions=>SpeakerCatalog.Choices(Snapshot?.CustomSpeakers);
    public SpeakerChoice? SpeakerFilter {get;private set;}
    public bool IncludeFolded {get;private set;}
    public bool FilterActive=>SpeakerFilter!=null||IncludeFolded;
    public int WorkbenchCount=>WorkbenchRows.Count(r=>r.Entry?.Status==EntryStatus.Done);
    public bool WorkbenchIsEmpty=>WorkbenchRows.Count==0;

    public int ActiveCount => Snapshot?.Entries.Count(x => x.Status == EntryStatus.Done && !x.IsCollapsedDuplicate) ?? 0;
    public int CollapsedCount => Snapshot?.Entries.Count(x => x.IsCollapsedDuplicate) ?? 0;
    public bool IsEmpty => Rows.Count == 0;
    public bool IsSaveFailed => SaveStatus.Contains("失败");
    public bool IsSaving => SaveStatus.Contains("保存中");

    public string Summary => Snapshot == null
        ? "0 条"
        : CollapsedCount > 0
            ? $"{ActiveCount} 条 · 折叠 {CollapsedCount}"
            : $"{ActiveCount} 条";

    public string ActiveSessionTitle
    {
        get
        {
            var current = Sessions.FirstOrDefault(s => s.Id == SessionId);
            return current == null ? "当前会话" : $"{current.CreatedAt.LocalDateTime:yyyy-MM-dd HH:mm}";
        }
    }

    public SessionViewModel(SessionService s) { service = s; }

    public async Task SwitchAsync(string id)
    {
        // Invalidate in-flight reads, selection, filters and drafts from the previous session.
        generation++;
        SessionId = id;
        SpeakerFilter=null;IncludeFolded=false;
        expanded.Clear();
        Rows.Clear();WorkbenchRows.Clear();rowCache.Clear();
        Snapshot = null;
        Changed(nameof(SessionId));
        Changed(nameof(IsEmpty));
        Changed(nameof(ActiveSessionTitle));
        Changed(nameof(SpeakerOptions));
        Changed(nameof(SpeakerFilter));
        Changed(nameof(IncludeFolded));
        Changed(nameof(WorkbenchCount));
        Changed(nameof(WorkbenchIsEmpty));
        await RefreshAsync();
    }

    public async Task RefreshAsync()
    {
        string? id = SessionId;
        if (id == null) return;
        long g = ++generation;
        var snap = await service.TrySnapshotAsync(id);
        if (snap == null || g != generation || id != SessionId) return;
        var list = await service.ListAsync();
        var saved = await service.IsSavedAsync(id);
        if (g != generation || id != SessionId) return;

        Snapshot = snap;
        Sessions = list;
        SaveStatus = saved ? "已保存" : "保存失败（点击重试）";
        // A removed/renamed custom role cannot leave a hidden stale filter.
        if(SpeakerFilter!=null&&!SpeakerCatalog.IsValidChoice(snap.CustomSpeakers,SpeakerFilter))SpeakerFilter=null;
        RebuildNormalRows(snap);
        RebuildWorkbenchRows();
        var retained=snap.Entries.Select(e=>e.Id).Concat(Rows.Select(r=>r.Key)).Concat(WorkbenchRows.Select(r=>r.Key)).ToHashSet(StringComparer.Ordinal);
        foreach(var k in rowCache.Keys.Where(k=>!retained.Contains(k)).ToArray())rowCache.Remove(k);

        Changed(nameof(Sessions));
        Changed(nameof(SaveStatus));
        Changed(nameof(IsSaveFailed));
        Changed(nameof(IsSaving));
        Changed(nameof(Summary));
        Changed(nameof(ActiveCount));
        Changed(nameof(CollapsedCount));
        Changed(nameof(IsEmpty));
        Changed(nameof(ActiveSessionTitle));
        Changed(nameof(SpeakerOptions));
        Changed(nameof(SpeakerFilter));
        Changed(nameof(IncludeFolded));
        Changed(nameof(WorkbenchCount));
        Changed(nameof(WorkbenchIsEmpty));
    }

    private TimelineRow Row(string key, ChatEntry? e, string kind, string label, List<ChatEntry>? group = null)
    {
        if(!rowCache.TryGetValue(key,out var row))rowCache[key]=row=new TimelineRow(key);
        row.Update(e,kind,label,group);
        return row;
    }

    private static void Synchronize(ObservableCollection<TimelineRow> rows,List<TimelineRow> next)
    {
        // Keep the original incremental projection/virtualization contract. Avoid resetting
        // the collection, which would discard the selected row objects and editing state.
        for(int i=0;i<next.Count;i++)
        {
            if(i<rows.Count&&ReferenceEquals(rows[i],next[i]))continue;
            int existing=rows.IndexOf(next[i]);
            if(existing>=0)rows.Move(existing,i);
            else rows.Insert(i,next[i]);
        }
        while(rows.Count>next.Count)rows.RemoveAt(rows.Count-1);
    }

    private void RebuildNormalRows(SessionDocument snap)
    {
        var next=new List<TimelineRow>();
        var entries=DeduplicationService.Ordered(snap.Entries).ToArray();
        DateTime? day=null;
        for(int i=0;i<entries.Length;)
        {
            var e=entries[i];var date=e.ObservedAt.LocalDateTime.Date;
            if(day!=date){day=date;next.Add(Row("date-"+date.ToString("yyyyMMdd"),null,"date",$"{date:yyyy-MM-dd}"));}
            if(e.IsCollapsedDuplicate)
            {
                int j=i+1;
                while(j<entries.Length&&entries[j].IsCollapsedDuplicate&&entries[j].ObservedAt.LocalDateTime.Date==date)j++;
                var group=entries[i..j].ToList();string key="group-"+e.Id;bool exp=expanded.Contains(key);
                next.Add(Row(key,null,"group",$"{(exp?"▾":"▸")}  已折叠 {group.Count} 条疑似重复 · {(exp?"点击收起":"点击展开原文并恢复")}",group));
                if(exp)foreach(var x in group)next.Add(Row(x.Id,x,"entry",""));
                i=j;
            }
            else{next.Add(Row(e.Id,e,"entry",""));i++;}
        }
        Synchronize(Rows,next);
    }

    private void RebuildWorkbenchRows()
    {
        if(Snapshot==null){WorkbenchRows.Clear();return;}
        if(!FilterActive){Synchronize(WorkbenchRows,Rows.ToList());return;}
        var next=new List<TimelineRow>();DateTime? day=null;
        foreach(var e in DeduplicationService.Ordered(Snapshot.Entries))
        {
            if(!IncludeFolded&&e.IsCollapsedDuplicate)continue;
            if(SpeakerFilter!=null&&(e.Status!=EntryStatus.Done||!SpeakerFilter.Matches(e)))continue;
            var date=e.ObservedAt.LocalDateTime.Date;
            if(day!=date){day=date;next.Add(Row("date-"+date.ToString("yyyyMMdd"),null,"date",$"{date:yyyy-MM-dd}"));}
            next.Add(Row(e.Id,e,"entry",""));
        }
        Synchronize(WorkbenchRows,next);
    }

    public void SetSpeakerFilter(SpeakerChoice? choice,bool includeFolded)
    {
        if(choice!=null&&!SpeakerCatalog.IsValidChoice(Snapshot?.CustomSpeakers??new List<string>(),choice))choice=null;
        if(Equals(SpeakerFilter,choice)&&IncludeFolded==includeFolded)return;
        SpeakerFilter=choice;IncludeFolded=includeFolded;
        RebuildWorkbenchRows();
        Changed(nameof(SpeakerFilter));Changed(nameof(IncludeFolded));
        Changed(nameof(WorkbenchCount));Changed(nameof(WorkbenchIsEmpty));
    }

    public void SetSaveStatus(string id, string status)
    {
        if (id == SessionId)
        {
            SaveStatus = status;
            Changed(nameof(SaveStatus));
            Changed(nameof(IsSaveFailed));
            Changed(nameof(IsSaving));
        }
    }

    public Task ToggleGroupAsync(TimelineRow row)
    {
        if (!expanded.Add(row.Key)) expanded.Remove(row.Key);
        return RefreshAsync();
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void Changed([CallerMemberName] string? p = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(p));
}
