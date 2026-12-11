using Xunit;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using SkyChatRecorder.Core.Models;
using SkyChatRecorder.Core.Services;
namespace SkyChatRecorder.Tests;
public class VisionConcurrencyTests
{
    private sealed class MockHandler:HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage,CancellationToken,Task<HttpResponseMessage>> response;
        public int Calls;
        public MockHandler(Func<HttpRequestMessage,CancellationToken,Task<HttpResponseMessage>> response)=>this.response=response;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken token){Interlocked.Increment(ref Calls);return response(req,token);}
    }
    private static LlmConfig Config(int retries=2)=>new(){BaseUrl="https://example.invalid/v1",AuthorizedBaseUrl="https://example.invalid/v1",CloudOcrAuthorized=true,ApiKeyEncrypted="test",ModelName="mock",MaxConcurrency=3,MaxRetries=retries};
    private static HttpResponseMessage Reply(params string[] lines)
    {
        string inner=JsonSerializer.Serialize(new{scene_type="chat_history",messages=lines.Select(text=>new{speaker="unknown",text,confidence="high"})});
        return new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(JsonSerializer.Serialize(new{choices=new[]{new{message=new{content=inner}}}}),Encoding.UTF8,"application/json")};
    }
    private static HttpResponseMessage Error(HttpStatusCode code,string text)=>new(code){Content=new StringContent(text)};
    [Fact] public async Task AllSixCompletionOrdersAreIdentical()
    {
        string? expected=null;
        foreach(var order in new[]{new[]{0,1,2},new[]{0,2,1},new[]{1,0,2},new[]{1,2,0},new[]{2,0,1},new[]{2,1,0}})
        {
            using var r=new TestRoot();var svc=new SessionService(r.Path);var id=await svc.NewAsync();var at=DateTimeOffset.Now;
            var tickets=new VisionTicket[3];for(int i=0;i<3;i++)tickets[i]=(await svc.CreatePendingAsync(id,r.Image(i+".png",at.AddSeconds(i)),false))!;
            var release=Enumerable.Range(0,3).Select(_=>new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously)).ToArray();
            var started=Enumerable.Range(0,3).Select(_=>new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously)).ToArray();
            using var vision=new VisionService(Config(),"test",new MockHandler(async (req,token)=>{
                string body=await req.Content!.ReadAsStringAsync(token);int index=Enumerable.Range(0,3).Single(i=>body.Contains("marker"+i));
                started[index].TrySetResult(true);await release[index].Task.WaitAsync(token);
                return index switch{0=>Reply("A","B","C"),1=>Reply("B","C","D"),_=>Reply("C","D","E")};
            }));
            var jobs=Enumerable.Range(0,3).Select(async i=>{var result=await vision.RecognizeDataAsync("marker"+i,CancellationToken.None);await svc.CompleteAsync(tickets[i],result);}).ToArray();
            await Task.WhenAll(started.Select(x=>x.Task)).WaitAsync(TimeSpan.FromSeconds(5));
            foreach(var i in order){release[i].TrySetResult(true);await jobs[i].WaitAsync(TimeSpan.FromSeconds(5));}
            var d=await svc.SnapshotAsync(id);var sorted=DeduplicationService.Ordered(d.Entries).ToArray();
            var sig=string.Join(";",sorted.Select(e=>$"{e.CaptureSequence}/{e.MessageIndex}/{e.Text}/{e.IsCollapsedDuplicate}/{sorted.FirstOrDefault(x=>x.Id==e.DuplicateOfEntryId)?.CaptureSequence}"));
            expected??=sig;Assert.Equal(expected,sig);Assert.Equal(new[]{"A","B","C","D","E"},sorted.Where(e=>!e.IsCollapsedDuplicate).Select(e=>e.Text));
        }
    }
    [Fact] public async Task SessionRoutingAndStaleAttemptAndDelete()
    {
        using var r=new TestRoot();var s=new SessionService(r.Path);var a=await s.NewAsync();var t=(await s.CreatePendingAsync(a,r.Image("a.png",DateTimeOffset.Now),false))!;
        var b=await s.NewAsync();var e=Assert.Single((await s.SnapshotAsync(a)).Entries);
        var newer=(await s.RetryAsync(a,e.Id,false))!;
        var result=new VisionResult("chat_history",new[]{new VisionMessage(SpeakerRole.Other,"fresh",OcrConfidence.High)});
        Assert.False(await s.CompleteAsync(t,result));Assert.True(await s.CompleteAsync(newer,result));Assert.Empty((await s.SnapshotAsync(b)).Entries);Assert.Equal("fresh",Assert.Single((await s.SnapshotAsync(a)).Entries).Text);
        var deleted=(await s.CreatePendingAsync(a,r.Image("b.png",DateTimeOffset.Now),false))!;
        var row=(await s.SnapshotAsync(a)).Entries.Single(x=>x.BatchId==deleted.BatchId);await s.DeleteAsync(a,row.Id);Assert.False(await s.CompleteAsync(deleted,result));
    }
    [Fact] public async Task CancellationCannotCommitLateResult()
    {
        using var r=new TestRoot();var s=new SessionService(r.Path);var id=await s.NewAsync();
        var t=(await s.CreatePendingAsync(id,r.Image("cancel.png",DateTimeOffset.Now),false))!;
        using var c=new CancellationTokenSource();c.Cancel();
        var result=new VisionResult("chat_history",new[]{new VisionMessage(SpeakerRole.Other,"late",OcrConfidence.High)});
        Assert.False(await s.CompleteAsync(t,result,cancellationToken:c.Token));
        Assert.False(await s.CompleteAsync(t,result));var row=Assert.Single((await s.SnapshotAsync(id)).Entries);Assert.Equal(EntryStatus.Interrupted,row.Status);
    }
    [Fact] public async Task RetryLimitAndCancellation()
    {
        var h=new MockHandler((_,_)=>Task.FromResult(Error(HttpStatusCode.TooManyRequests,"rate")));
        using var s=new VisionService(Config(),"test",h,(_,_)=>Task.CompletedTask);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>s.RecognizeDataAsync("test",CancellationToken.None));Assert.Equal(3,h.Calls);
        using var token=new CancellationTokenSource();token.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>s.RecognizeDataAsync("test",token.Token));Assert.Equal(3,h.Calls);
    }
    [Fact] public async Task ResponseFormatDowngradeOnlyWhenExplicit()
    {
        var bodies=new List<string>();var h=new MockHandler(async(req,token)=>{bodies.Add(await req.Content!.ReadAsStringAsync(token));return bodies.Count==1?Error(HttpStatusCode.BadRequest,"response_format is not supported"):Reply("ok");});
        using var s=new VisionService(Config(),"test",h,(_,_)=>Task.CompletedTask);
        var result=await s.RecognizeDataAsync("x",CancellationToken.None);Assert.Single(result.Messages);Assert.Equal(2,bodies.Count);Assert.Contains("response_format",bodies[0]);Assert.DoesNotContain("response_format",bodies[1]);
        var other=new MockHandler((_,_)=>Task.FromResult(Error(HttpStatusCode.BadRequest,"invalid model")));
        using var s2=new VisionService(Config(),"test",other,(_,_)=>Task.CompletedTask);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>s2.RecognizeDataAsync("x",CancellationToken.None));Assert.Equal(1,other.Calls);
    }
    [Fact] public async Task UnauthorizedDoesNotCallHttp()
    {
        var cfg=Config();cfg.CloudOcrAuthorized=false;var h=new MockHandler((_,_)=>Task.FromResult(Reply("bad")));using var s=new VisionService(cfg,"test",h);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>s.RecognizeDataAsync("x",CancellationToken.None));Assert.Equal(0,h.Calls);
        Assert.Throws<InvalidOperationException>(()=>VisionService.Endpoint("http://remote.invalid/v1"));
    }
}
