using SkyChatRecorder.Core.Native;
using SkyChatRecorder.Core.Models;
namespace SkyChatRecorder.Core.Services;
public sealed class HotkeyService:IDisposable
{
    private readonly MessageWindow message;private readonly Dictionary<int,(uint Mod,uint Vk)> registered=new();
    public string Status {get;private set;}="未注册";
    public HotkeyService(MessageWindow m){message=m;}
    public static (uint Mod,uint Vk) Parse(string text)
    {
        var tokens=text.Split('+',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries);
        if(tokens.Length==0)throw new FormatException("空热键");
        uint mod=0x4000;
        foreach(var p in tokens.Take(tokens.Length-1))mod|=p.ToLowerInvariant() switch{"ctrl" or "control"=>2u,"alt"=>1u,"shift"=>4u,_=>throw new FormatException("未知修饰键")};
        string key=tokens[^1];
        if(key.Length==1&&char.IsAsciiLetterOrDigit(key[0]))return(mod,(uint)char.ToUpperInvariant(key[0]));
        if(!Enum.TryParse<Key>(key,true,out var k)||k==Key.None)throw new FormatException("未知热键");
        uint vk=(uint)KeyInterop.VirtualKeyFromKey(k);
        if(vk==0||k==Key.F12&&mod==0x4000)throw new FormatException("裸 F12 为系统保留热键");
        return(mod,vk);
    }
    public bool Apply(HotkeyConfig config,bool initial=false)
    {
        var vals=config.Values();var planned=new Dictionary<int,(uint Mod,uint Vk)>();
        try{for(int i=0;i<vals.Length;i++)planned[i+1]=Parse(vals[i]);if(planned.Values.Distinct().Count()!=planned.Count)throw new FormatException("热键重复");}
        catch(FormatException e){Status=e.Message;return false;}
        var previous=new Dictionary<int,(uint Mod,uint Vk)>(registered);
        UnregisterAll();var failures=new List<string>();
        foreach(var (id,p) in planned){if(Win32Interop.RegisterHotKey(message.Handle,id,p.Mod,p.Vk))registered[id]=p;else failures.Add(vals[id-1]);}
        if(failures.Count==0){Status="热键已注册";return true;}
        if(!initial)
        {
            UnregisterAll();
            foreach(var (id,p) in previous)if(Win32Interop.RegisterHotKey(message.Handle,id,p.Mod,p.Vk))registered[id]=p;
        }
        Status="热键冲突："+string.Join("、",failures)+(initial?"":registered.Count==previous.Count?"；已恢复原热键":"；部分原热键恢复失败，请重新设置");
        return false;
    }
    private void UnregisterAll(){foreach(int id in registered.Keys)Win32Interop.UnregisterHotKey(message.Handle,id);registered.Clear();}
    public void Dispose()=>UnregisterAll();
}
