using Xunit;
using SkyChatRecorder.Core.Models;
using SkyChatRecorder.Core.Services;
namespace SkyChatRecorder.Tests;
public class SessionServiceTests
{
    [Fact] public async Task AtomicSaveBackupAndRecovery()
    {
        using var r=new TestRoot();var svc=new SessionService(r.Path);var id=await svc.NewAsync();
        await svc.AddTextAsync(id,"ば/ぱ ✨🫶🏻🌸\n二行",EntrySource.Clipboard);
        await svc.AddTextAsync(id,"新しい",EntrySource.Manual);Assert.True(await svc.IsSavedAsync(id));
        var file=Path.Combine(r.Path,"sessions",id+".json");Assert.True(File.Exists(file+".bak"));
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(file)!,"*.tmp"));
        var reload=new SessionService(r.Path);await reload.InitializeAsync();Assert.Equal(2,(await reload.SnapshotAsync(id)).Entries.Count);
        File.WriteAllText(file,"broken");
        var recovered=new SessionService(r.Path);await recovered.InitializeAsync();var e=Assert.Single((await recovered.SnapshotAsync(id)).Entries);
        Assert.Equal("ば/ぱ ✨🫶🏻🌸\n二行",e.OriginalText);Assert.NotEmpty(recovered.RecoveryNotices);
        Assert.Single(AtomicJson.Read<SessionDocument>(file).Entries);
    }
    [Fact] public async Task PendingInterruptedAndNoAutoNetwork()
    {
        using var r=new TestRoot();var svc=new SessionService(r.Path);var id=await svc.NewAsync();
        await svc.CreatePendingAsync(id,r.Image("a.png",DateTimeOffset.Now),true);
        var reload=new SessionService(r.Path);await reload.InitializeAsync();Assert.Equal(EntryStatus.Interrupted,Assert.Single((await reload.SnapshotAsync(id)).Entries).Status);
    }
    [Fact] public async Task ImportIdempotenceScopedAndImageDeletionDoesNotLoseText()
    {
        using var r=new TestRoot();var svc=new SessionService(r.Path);var a=await svc.NewAsync();var b=await svc.NewAsync();var image=r.Image("a.png",DateTimeOffset.Now);
        var t=await svc.CreatePendingAsync(a,image,true);Assert.NotNull(t);Assert.Null(await svc.CreatePendingAsync(a,image,true));Assert.NotNull(await svc.CreatePendingAsync(b,image,true));
        await svc.CompleteAsync(t!,new("chat_history",new[]{new VisionMessage(SpeakerRole.Other,"ありがとう！🌸",OcrConfidence.High)}));
        File.Delete(image.Path);
        var snap=await svc.SnapshotAsync(a);Assert.Equal("ありがとう！🌸",Assert.Single(snap.Entries).Text);Assert.Contains("ありがとう！🌸",SessionService.Export(snap.Entries,false,true));
    }
    [Fact] public async Task SamePixelsDifferentCaptureTimeAreDistinctImports()
    {
        using var r=new TestRoot();var svc=new SessionService(r.Path);var id=await svc.NewAsync();var at=DateTimeOffset.Now;
        var a=r.Image("a.png",at);var b=r.Image("b.png",at.AddMinutes(1));
        Assert.Equal(a.Sha256,b.Sha256);Assert.NotNull(await svc.CreatePendingAsync(id,a,true));Assert.NotNull(await svc.CreatePendingAsync(id,b,true));Assert.Null(await svc.CreatePendingAsync(id,a,true));
        Assert.Equal(2,(await svc.SnapshotAsync(id)).Entries.Count);
    }
    [Fact] public async Task CrossMidnightExportAndRestore()
    {
        using var r=new TestRoot();var svc=new SessionService(r.Path);var id=await svc.NewAsync();var day=new DateTimeOffset(new DateTime(2026,12,10,23,59,59,DateTimeKind.Local));
        await svc.AddTextAsync(id,"第一日🫶🏻",EntrySource.Manual,day);
        await svc.AddTextAsync(id,"第二日\n```🌸",EntrySource.Clipboard,day.AddSeconds(2));
        var a=await svc.CreatePendingAsync(id,r.Image("a.png",day.AddSeconds(3)),false);
        var b=await svc.CreatePendingAsync(id,r.Image("b.png",day.AddSeconds(4)),false);
        var pending=await svc.CreatePendingAsync(id,r.Image("c.png",day.AddSeconds(5)),false);
        var error=await svc.CreatePendingAsync(id,r.Image("d.png",day.AddSeconds(6)),false);
        var result=new VisionResult("floating_bubbles",new[]{new VisionMessage(SpeakerRole.Other,"重复🌸",OcrConfidence.High)});
        await svc.CompleteAsync(a!,result);await svc.CompleteAsync(b!,result);await svc.CompleteAsync(error!,null,"failed");
        var d=await svc.SnapshotAsync(id);var folded=Assert.Single(d.Entries,x=>x.IsCollapsedDuplicate);
        var txt=SessionService.Export(d.Entries,false,true);var md=SessionService.Export(d.Entries,true,true);
        Assert.Contains("=== 2026-12-10 ===",txt);Assert.Contains("=== 2026-12-11 ===",txt);Assert.Contains("## 2026-12-10",md);Assert.Contains("## 2026-12-11",md);
        Assert.Contains("第二日\n```🌸",md);Assert.Equal(1,txt.Split("重复🌸").Length-1);Assert.DoesNotContain("failed",txt);
        await svc.EditAsync(id,folded.Id,restore:true);var restored=await svc.SnapshotAsync(id);
        Assert.Equal(2,SessionService.Export(restored.Entries,false,true).Split("重复🌸").Length-1);
        await svc.EditAsync(id,folded.Id,text:"手工修正");var edited=(await svc.SnapshotAsync(id)).Entries.Single(x=>x.Id==folded.Id);
        Assert.Equal("重复🌸",edited.OriginalText);Assert.True(edited.UserPinned);
    }
}
