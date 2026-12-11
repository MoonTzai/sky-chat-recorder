using Xunit;
using SkyChatRecorder.Core.Models;
using SkyChatRecorder.Core.Services;
using SkyChatRecorder.UI;
namespace SkyChatRecorder.Tests;

public class SpeakerBatchTests
{
    private static readonly SpeakerChoice Unknown=new(SpeakerRole.Unknown);
    private static readonly SpeakerChoice Me=new(SpeakerRole.Me);
    private static readonly SpeakerChoice Other=new(SpeakerRole.Other);
    private static SpeakerChoice Custom(string name)=>new(SpeakerRole.Custom,name);

    [Fact]
    public async Task LegacySessionWithoutCustomFieldsLoadsNormally()
    {
        using var r=new TestRoot();
        var service=new SessionService(r.Path);var id=await service.NewAsync();
        await service.AddTextAsync(id,"旧记录",EntrySource.Clipboard,speaker:SpeakerRole.Other);
        var path=Path.Combine(r.Path,"sessions",id+".json");
        var legacy=System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        legacy.Remove("CustomSpeakers");
        foreach(var item in legacy["Entries"]!.AsArray())item!.AsObject().Remove("CustomSpeakerName");
        File.WriteAllText(path,legacy.ToJsonString());
        var reload=new SessionService(r.Path);await reload.InitializeAsync();
        var snapshot=await reload.SnapshotAsync(id);
        Assert.Empty(snapshot.CustomSpeakers);
        Assert.Equal(Other,SpeakerChoice.Of(Assert.Single(snapshot.Entries)));
        Assert.Equal(3,SpeakerCatalog.Choices(snapshot.CustomSpeakers).Count);
    }

    [Fact]
    public async Task BulkChangeUsesFrozenIdsAndOneRevisionWithoutTouchingOriginalsOrOtherSessions()
    {
        using var r=new TestRoot();
        var service=new SessionService(r.Path);var id=await service.NewAsync();var another=await service.NewAsync();
        var a=(await service.AddTextAsync(id,"こんにちは",EntrySource.Clipboard))!;
        var b=(await service.AddTextAsync(id,"你好",EntrySource.Manual))!;
        var c=(await service.AddTextAsync(id,"已有标注",EntrySource.Clipboard,speaker:SpeakerRole.Other))!;
        var other=(await service.AddTextAsync(another,"别的会话",EntrySource.Manual))!;
        await service.AddCustomSpeakerAsync(id,"玩家 A");
        var ticket=(await service.CreatePendingAsync(id,r.Image("pending.png",DateTimeOffset.Now),false))!;
        var pending=(await service.SnapshotAsync(id)).Entries.Single(e=>e.BatchId==ticket.BatchId).Id;
        var selected=new[]{a,b,a,pending,other,"missing"};
        var arrival=(await service.AddTextAsync(id,"稍后到达",EntrySource.Clipboard))!;
        var before=await service.SnapshotAsync(id);
        var batch=await service.SetSpeakersAsync(id,selected,Custom("玩家 A"));
        Assert.Equal(5,batch.Requested);Assert.Equal(2,batch.Matched);Assert.Equal(2,batch.Updated);Assert.True(batch.Saved);
        var after=await service.SnapshotAsync(id);
        Assert.Equal(before.Revision+1,after.Revision);
        foreach(var eid in new[]{a,b})
        {
            var original=before.Entries.Single(e=>e.Id==eid);
            var changed=after.Entries.Single(e=>e.Id==eid);
            Assert.Equal(original.OriginalText,changed.OriginalText);
            Assert.Equal(original.Text,changed.Text);
            Assert.Equal(original.CaptureSequence,changed.CaptureSequence);
            Assert.Equal(Custom("玩家 A"),SpeakerChoice.Of(changed));Assert.True(changed.UserPinned);
        }
        Assert.Equal(Other,SpeakerChoice.Of(after.Entries.Single(e=>e.Id==c)));
        Assert.Equal(Unknown,SpeakerChoice.Of(after.Entries.Single(e=>e.Id==arrival)));
        Assert.Equal(EntryStatus.Pending,after.Entries.Single(e=>e.Id==pending).Status);
        Assert.Equal(Unknown,SpeakerChoice.Of(Assert.Single((await service.SnapshotAsync(another)).Entries)));
        Assert.Equal(0,(await service.SetSpeakersAsync(id,new[]{a,b},Custom("玩家 A"))).Updated);
        Assert.Equal(after.Revision,(await service.SnapshotAsync(id)).Revision);
        var reload=new SessionService(r.Path);await reload.InitializeAsync();
        var saved=await reload.SnapshotAsync(id);
        Assert.Equal("玩家 A",Assert.Single(saved.CustomSpeakers));
        Assert.Equal(Custom("玩家 A"),SpeakerChoice.Of(saved.Entries.Single(e=>e.Id==a)));
        Assert.Contains("[玩家 A] こんにちは",SessionService.Export(saved.Entries,false,true));
        Assert.Contains("[玩家 A] 你好",SessionService.Export(saved.Entries,true,true));
        Assert.DoesNotContain("[玩家 A]",SessionService.Export(saved.Entries,false,false));
        Assert.Equal(2,(await reload.SetSpeakersAsync(id,new[]{a,b},Me)).Updated);
        Assert.All((await reload.SnapshotAsync(id)).Entries.Where(e=>e.Id==a||e.Id==b),e=>{Assert.Equal(SpeakerRole.Me,e.Speaker);Assert.Null(e.CustomSpeakerName);});
    }

    [Fact]
    public async Task CatalogLimitReservedNamesRenameAndSafeRemoval()
    {
        using var r=new TestRoot();var s=new SessionService(r.Path);var id=await s.NewAsync();var other=await s.NewAsync();
        Assert.True(await s.AddCustomSpeakerAsync(id,"  Alice  "));
        await Assert.ThrowsAsync<ArgumentException>(()=>s.AddCustomSpeakerAsync(id,"alice"));
        foreach(var bad in new[]{"","我","对方","未标注","全部","自定义","A\nB","[A]",new string('a',25)})
            await Assert.ThrowsAsync<ArgumentException>(()=>s.AddCustomSpeakerAsync(id,bad));
        foreach(var n in new[]{"Bob","C","D","E"})Assert.True(await s.AddCustomSpeakerAsync(id,n));
        await Assert.ThrowsAsync<ArgumentException>(()=>s.AddCustomSpeakerAsync(id,"F"));
        Assert.Empty((await s.SnapshotAsync(other)).CustomSpeakers);
        var entry=(await s.AddTextAsync(id,"原始文本",EntrySource.Manual))!;
        await s.SetSpeakersAsync(id,new[]{entry},Custom("Alice"));
        await Assert.ThrowsAsync<ArgumentException>(()=>s.RemoveCustomSpeakerAsync(id,"Alice"));
        await Assert.ThrowsAsync<ArgumentException>(()=>s.RenameCustomSpeakerAsync(id,"Alice","Bob"));
        Assert.True(await s.RenameCustomSpeakerAsync(id,"Alice","小雪"));
        var renamed=await s.SnapshotAsync(id);
        Assert.Equal(Custom("小雪"),SpeakerChoice.Of(Assert.Single(renamed.Entries)));
        Assert.Equal("原始文本",Assert.Single(renamed.Entries).OriginalText);
        await Assert.ThrowsAsync<ArgumentException>(()=>s.SetSpeakersAsync(id,new[]{entry},Custom("Alice")));
        Assert.True(await s.RemoveCustomSpeakerAsync(id,"Bob"));
        Assert.True(await s.AddCustomSpeakerAsync(id,"F"));
        Assert.Equal(SpeakerCatalog.MaxCustom,(await s.SnapshotAsync(id)).CustomSpeakers.Count);
        await s.SetSpeakersAsync(id,new[]{entry},Unknown);
        Assert.True(await s.RemoveCustomSpeakerAsync(id,"小雪"));
    }

    [Fact]
    public void DifferentCustomSpeakersCannotBeCollapsedAsTheSameSpeaker()
    {
        var time=DateTimeOffset.Now;
        ChatEntry Entry(string name,long seq)=>new(){Source=EntrySource.Ocr,SceneType="floating_bubbles",Speaker=SpeakerRole.Custom,CustomSpeakerName=name,
            OriginalText="同じ言葉",Text="同じ言葉",ObservedAt=time.AddSeconds(seq),CaptureSequence=seq};
        var a=Entry("A",1);var b=Entry("B",2);var c=Entry("A",3);
        DeduplicationService.RecomputeSoftDuplicates(new[]{a,b,c});
        Assert.False(a.IsCollapsedDuplicate);Assert.False(b.IsCollapsedDuplicate);
        Assert.True(c.IsCollapsedDuplicate);Assert.Equal(a.Id,c.DuplicateOfEntryId);
    }

    [Fact]
    public async Task WorkbenchFilterPreservesDockAndHandlesFoldedEvidenceAndSessionSwitch()
    {
        using var r=new TestRoot();var svc=new SessionService(r.Path);var id=await svc.NewAsync();var second=await svc.NewAsync();
        var at=DateTimeOffset.Now;
        await svc.AddTextAsync(id,"普通未标注",EntrySource.Manual,at);
        await svc.AddTextAsync(id,"我",EntrySource.Clipboard,at.AddSeconds(1),SpeakerRole.Me);
        await svc.AddCustomSpeakerAsync(id,"C");
        var custom=(await svc.AddTextAsync(id,"自定义记录",EntrySource.Manual,at.AddSeconds(2)))!;
        await svc.SetSpeakersAsync(id,new[]{custom},Custom("C"));
        var result=new VisionResult("floating_bubbles",new[]{new VisionMessage(SpeakerRole.Unknown,"重複した文章",OcrConfidence.High)});
        var t1=(await svc.CreatePendingAsync(id,r.Image("first.png",at.AddSeconds(3)),false))!;
        var t2=(await svc.CreatePendingAsync(id,r.Image("second.png",at.AddSeconds(4)),false))!;
        await svc.CompleteAsync(t1,result);await svc.CompleteAsync(t2,result);
        await svc.CreatePendingAsync(id,r.Image("pending.png",at.AddSeconds(5)),false);
        var view=new SessionViewModel(svc);await view.SwitchAsync(id);
        var dockIds=view.Rows.Where(x=>x.Entry!=null).Select(x=>x.Entry!.Id).ToArray();
        Assert.Equal(4,view.WorkbenchCount);
        Assert.Equal(1,view.CollapsedCount);
        view.SetSpeakerFilter(Unknown,false);
        Assert.Equal(2,view.WorkbenchCount);
        Assert.All(view.WorkbenchRows.Where(x=>x.Entry!=null),x=>Assert.Equal(Unknown,SpeakerChoice.Of(x.Entry!)));
        Assert.Equal(dockIds,view.Rows.Where(x=>x.Entry!=null).Select(x=>x.Entry!.Id).ToArray());
        var shared=view.WorkbenchRows.First(x=>x.Entry!=null);
        Assert.Same(shared,view.Rows.Single(x=>x.Key==shared.Key));
        view.SetSpeakerFilter(Unknown,true);
        Assert.Equal(3,view.WorkbenchCount);Assert.Contains(view.WorkbenchRows,x=>x.Entry?.IsCollapsedDuplicate==true);
        var ids=view.WorkbenchRows.Where(x=>x.Entry!=null).Select(x=>x.Entry!.Id).ToArray();
        var late=(await svc.AddTextAsync(id,"迟到",EntrySource.Clipboard))!;
        Assert.Equal(3,(await svc.SetSpeakersAsync(id,ids,Other)).Updated);
        await view.RefreshAsync();
        Assert.Equal(1,view.WorkbenchCount);Assert.Equal(late,Assert.Single(view.WorkbenchRows,x=>x.Entry!=null).Entry!.Id);
        Assert.Equal(0,view.CollapsedCount);
        view.SetSpeakerFilter(Custom("C"),false);
        Assert.Equal(custom,Assert.Single(view.WorkbenchRows,x=>x.Entry!=null).Entry!.Id);
        view.SetSpeakerFilter(Unknown,false);
        await view.SwitchAsync(second);
        Assert.Null(view.SpeakerFilter);Assert.False(view.IncludeFolded);Assert.Empty(view.WorkbenchRows);
        Assert.Equal(3,view.SpeakerOptions.Count);
    }

    [Fact]
    public async Task DeletedSessionAndRemovedRoleCannotReceiveLateBatch()
    {
        using var r=new TestRoot();var s=new SessionService(r.Path);var id=await s.NewAsync();
        var e=(await s.AddTextAsync(id,"old",EntrySource.Manual))!;
        await s.AddCustomSpeakerAsync(id,"C");
        await s.RemoveCustomSpeakerAsync(id,"C");
        await Assert.ThrowsAsync<ArgumentException>(()=>s.SetSpeakersAsync(id,new[]{e},Custom("C")));
        await s.DeleteSessionAsync(id);
        var result=await s.SetSpeakersAsync(id,new[]{e},Me);
        Assert.False(result.Saved);Assert.Equal(0,result.Updated);
        Assert.Empty((await s.SnapshotAsync(Assert.Single(await s.ListAsync()).Id)).Entries);
    }
}
