using SkyChatRecorder.Core.Models;
namespace SkyChatRecorder.Core.Services;
public sealed class VisionQueue
{
    private readonly SessionService sessions;
    private readonly object sync=new();
    private readonly Dictionary<(string,string,int),(VisionTicket Ticket,CancellationTokenSource Cancel)> active=new();
    private VisionService? service;
    private readonly List<VisionService> retired=new();
    public event Action? Changed;
    public int Count{get{lock(sync)return active.Count;}}
    public VisionQueue(SessionService sessions){this.sessions=sessions;}
    public void Configure(LlmConfig config,string key)
    {
        VisionTicket[] interrupted;
        lock(sync)
        {
            interrupted=active.Values.Select(x=>x.Ticket).ToArray();
            foreach(var x in active.Values)x.Cancel.Cancel();
            if(service!=null){if(active.Count==0)service.Dispose();else retired.Add(service);}
            service=VisionService.Authorized(config)&&key.Length>0?new VisionService(config,key):null;
        }
        _=InterruptAllAsync(interrupted);
    }
    public bool Ready{get{lock(sync)return service!=null;}}
    private async Task InterruptAllAsync(IEnumerable<VisionTicket> tickets){foreach(var t in tickets)await sessions.InterruptAsync(t).ConfigureAwait(false);}
    private Task CancelWhereAsync(Func<VisionTicket,bool> predicate)
    {
        VisionTicket[] tickets;
        lock(sync)
        {
            var selected=active.Values.Where(x=>predicate(x.Ticket)).ToArray();
            tickets=selected.Select(x=>x.Ticket).ToArray();foreach(var x in selected)x.Cancel.Cancel();
        }
        return InterruptAllAsync(tickets);
    }
    public Task CancelAllAsync()=>CancelWhereAsync(_=>true);
    public Task CancelSessionAsync(string session)=>CancelWhereAsync(t=>t.SessionId==session);
    public Task CancelBatchAsync(string session,string batch)=>CancelWhereAsync(t=>t.SessionId==session&&t.BatchId==batch);
    public Task EnqueueAsync(VisionTicket t)
    {
        var k=(t.SessionId,t.BatchId,t.AttemptGeneration);CancellationTokenSource c;VisionService? selected;
        lock(sync){if(active.ContainsKey(k))return Task.CompletedTask;if(active.Count>=200)return sessions.CompleteAsync(t,null,"队列已满，请重试");c=new();active[k]=(t,c);selected=service;}
        Changed?.Invoke();
        return ExecuteAsync(t,k,c,selected);
    }
    private async Task ExecuteAsync(VisionTicket t,(string,string,int) k,CancellationTokenSource c,VisionService? selected)
    {
        try
        {
            if(selected==null){await sessions.CompleteAsync(t,null,"未授权或未配置接口");return;}
            if(!await sessions.IsSavedAsync(t.SessionId).ConfigureAwait(false)){await sessions.CompleteAsync(t,null,"占位未可靠保存，请保存后重试");return;}
            c.Token.ThrowIfCancellationRequested();
            var result=await selected.RecognizeAsync(t,c.Token).ConfigureAwait(false);
            await sessions.CompleteAsync(t,result,cancellationToken:c.Token).ConfigureAwait(false);
        }
        catch(OperationCanceledException){await sessions.InterruptAsync(t).ConfigureAwait(false);}
        catch(Exception ex)
        {
            string error=ex is TimeoutException?"识图请求超时":ex is IOException?"原图不可读、已修改或超出大小限制":ex is InvalidOperationException&&ex.Message.StartsWith("接口错误 HTTP ")?ex.Message:"识图失败，请检查图片与接口设置";
            await sessions.CompleteAsync(t,null,error,cancellationToken:c.Token).ConfigureAwait(false);
        }
        finally
        {
            lock(sync){active.Remove(k);c.Dispose();if(active.Count==0){foreach(var old in retired)old.Dispose();retired.Clear();}}
            Changed?.Invoke();
        }
    }
}
