using SkyChatRecorder.Core.Services;
using SkyChatRecorder.Core.Native;
using SkyChatRecorder.UI;
namespace SkyChatRecorder;
public partial class App : Application
{
    private DataRootService? root;
    private AppController? controller;
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try
        {
            root=new DataRootService();
            if(!root.IsOwner){MessageWindow.RequestShow(root.InstanceName);Shutdown();return;}
            controller=new AppController(root);
            await controller.StartAsync();
        }
        catch
        {
            MessageBox.Show("启动失败。请检查数据目录、配置及备份是否可读。未自动删除任何历史文件。","Sky Chat Recorder",MessageBoxButton.OK,MessageBoxImage.Error);
            Shutdown(1);
        }
    }
    protected override void OnExit(ExitEventArgs e){controller?.Dispose();root?.Dispose();base.OnExit(e);}
}
