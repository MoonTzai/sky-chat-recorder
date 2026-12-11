using Xunit;
using SkyChatRecorder.Core.Models;
using SkyChatRecorder.Core.Services;
namespace SkyChatRecorder.Tests;
public class SessionDeletionTests
{
    [Fact] public async Task DeleteOneSessionPreservesOtherSessionAndExternalFiles()
    {
        using var r=new TestRoot();
        var svc=new SessionService(r.Path);var a=await svc.NewAsync();var b=await svc.NewAsync();
        var image=r.Image("source.png",DateTimeOffset.Now);
        await svc.AddTextAsync(a,"delete me",EntrySource.Clipboard);
        var t=(await svc.CreatePendingAsync(a,image,false))!;
        await svc.AddTextAsync(b,"keep me",EntrySource.Manual);
        var exported=Path.Combine(r.Path,"export.txt");File.WriteAllText(exported,"external export");
        string path=Path.Combine(r.Path,"sessions",a+".json");
        Assert.True(File.Exists(path));Assert.True(File.Exists(path+".bak"));
        var deletion=await svc.DeleteSessionAsync(a);
        Assert.True(deletion.Deleted);Assert.False(deletion.CleanupPending);Assert.Equal(b,deletion.ReplacementSessionId);
        Assert.False(File.Exists(path));Assert.False(File.Exists(path+".bak"));Assert.True(File.Exists(path+".deleted"));
        Assert.True(File.Exists(image.Path));Assert.Equal("external export",File.ReadAllText(exported));
        Assert.False(await svc.CompleteAsync(t,new("chat_history",new[]{new VisionMessage(SpeakerRole.Other,"late",OcrConfidence.High)})));
        Assert.False(await svc.InterruptAsync(t));Assert.Null(await svc.AddTextAsync(a,"late clip",EntrySource.Clipboard));Assert.Null(await svc.CreatePendingAsync(a,image,false));
        Assert.False(await svc.IsSavedAsync(a));Assert.False(await svc.RetrySaveAsync(a));Assert.Null(await svc.TrySnapshotAsync(a));Assert.False((await svc.DeleteSessionAsync(a)).Deleted);
        var reload=new SessionService(r.Path);await reload.InitializeAsync();
        Assert.Equal(b,Assert.Single(await reload.ListAsync()).Id);Assert.Equal("keep me",Assert.Single((await reload.SnapshotAsync(b)).Entries).Text);
    }
    [Fact] public async Task LastSessionDeletionCreatesFreshDurableSession()
    {
        using var r=new TestRoot();var svc=new SessionService(r.Path);var id=await svc.NewAsync();
        await svc.AddTextAsync(id,"old",EntrySource.Manual);
        var result=await svc.DeleteSessionAsync(id);
        Assert.True(result.Deleted);Assert.NotNull(result.ReplacementSessionId);Assert.NotEqual(id,result.ReplacementSessionId);
        var replacement=result.ReplacementSessionId!;
        Assert.True(await svc.IsSavedAsync(replacement));Assert.Empty((await svc.SnapshotAsync(replacement)).Entries);
        var reload=new SessionService(r.Path);await reload.InitializeAsync();Assert.Equal(replacement,Assert.Single(await reload.ListAsync()).Id);
    }
    [Fact] public async Task DurableMarkerDominatesStaleMainAndBackupOnRestart()
    {
        using var r=new TestRoot();var svc=new SessionService(r.Path);var id=await svc.NewAsync();
        await svc.AddTextAsync(id,"stale",EntrySource.Manual);
        var path=Path.Combine(r.Path,"sessions",id+".json");
        var old=File.ReadAllBytes(path);var oldBackup=File.ReadAllBytes(path+".bak");
        var result=await svc.DeleteSessionAsync(id);
        // Simulate a crash or late filesystem restoration after durable deletion.
        File.WriteAllBytes(path,old);File.WriteAllBytes(path+".bak",oldBackup);
        var reload=new SessionService(r.Path);await reload.InitializeAsync();
        Assert.Null(await reload.TrySnapshotAsync(id));Assert.False(File.Exists(path));Assert.False(File.Exists(path+".bak"));
        Assert.Equal(result.ReplacementSessionId,Assert.Single(await reload.ListAsync()).Id);
    }
    [Fact] public async Task MarkerWriteFailureLeavesExistingSessionIntact()
    {
        using var r=new TestRoot();var svc=new SessionService(r.Path);var id=await svc.NewAsync();
        await svc.AddTextAsync(id,"preserve on failure",EntrySource.Manual);
        var path=Path.Combine(r.Path,"sessions",id+".json");
        Directory.CreateDirectory(path+".deleted");
        await Assert.ThrowsAnyAsync<Exception>(()=>svc.DeleteSessionAsync(id));
        Assert.Equal("preserve on failure",Assert.Single((await svc.SnapshotAsync(id)).Entries).Text);
        Assert.True(File.Exists(path));Assert.True(File.Exists(path+".bak"));
    }
}
