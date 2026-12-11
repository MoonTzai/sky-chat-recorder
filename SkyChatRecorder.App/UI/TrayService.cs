using Forms=System.Windows.Forms;
using Drawing=System.Drawing;
namespace SkyChatRecorder.UI;
public sealed class TrayService:IDisposable
{
    private readonly Forms.NotifyIcon icon;
    public TrayService(AppController c)
    {
        icon=new Forms.NotifyIcon{Icon=Drawing.SystemIcons.Application,Text="Sky Chat Recorder",Visible=true};
        var menu=new Forms.ContextMenuStrip();
        void Add(string label,Action action)=>menu.Items.Add(label,null,(_,_)=>Application.Current.Dispatcher.BeginInvoke(action));
        Add("显示标准工作台",c.ShowMain);Add("切换窄浮窗",c.ShowDock);Add("切换穿透锁定",c.ToggleLock);Add("解除浮窗穿透锁定",c.Unlock);
        Add("开启 / 暂停剪贴板自动监听",()=>c.SetWatch(!c.Config.Clipboard.AutoWatchEnabled));Add("打开截图目录",c.OpenScreenshotDir);Add("退出程序",async ()=>await c.ExitAsync());
        icon.ContextMenuStrip=menu;icon.DoubleClick+=(_,_)=>Application.Current.Dispatcher.BeginInvoke(new Action(c.ShowCurrent));
    }
    public void Dispose(){icon.Visible=false;icon.ContextMenuStrip?.Dispose();icon.Dispose();}
}
