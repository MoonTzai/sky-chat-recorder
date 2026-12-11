using System.Windows.Controls.Primitives;
using System.Windows.Markup;

namespace SkyChatRecorder.UI;

/// <summary>One explicit close choice for the workbench and interactive floating window.</summary>
public sealed class WindowCloseMenu
{
    private readonly Window owner;
    private readonly AppController controller;
    private readonly Func<bool> interactive;
    private ContextMenu? current;
    private bool queued;

    public WindowCloseMenu(Window owner,AppController controller,Func<bool>? interactive=null)
    {
        this.owner=owner;this.controller=controller;this.interactive=interactive??(()=>true);
        owner.Closing+=OnClosing;
        owner.IsVisibleChanged+=(_,_)=>{if(!owner.IsVisible)Dismiss();};
        owner.Closed+=(_,_)=>Dismiss();
        owner.StateChanged+=(_,_)=>{if(owner.WindowState==WindowState.Minimized)Dismiss();};
    }

    private bool CanOpen=>owner.IsVisible&&owner.WindowState!=WindowState.Minimized&&
        !controller.Exiting&&!controller.ExitInProgress&&!controller.SessionDeleting&&interactive();

    private void OnClosing(object? sender,CancelEventArgs e)
    {
        if(controller.Exiting)return;
        e.Cancel=true;
        // The native title-bar X and Alt+F4 enter here. Open the menu after WPF has
        // completed the cancelled Closing event, not while the window is closing.
        if(!CanOpen||queued||current?.IsOpen==true)return;
        queued=true;
        owner.Dispatcher.BeginInvoke(new Action(()=>
        {
            queued=false;
            Open();
        }),DispatcherPriority.Normal);
    }

    public void Dismiss()
    {
        if(current!=null)current.IsOpen=false;
    }

    public void Open(FrameworkElement? anchor=null)
    {
        if(!CanOpen)return;
        Dismiss();
        var menu=CreateMenu(controller.MinimizeToTray,controller.ExitAsync,()=>controller.Toast("关闭操作失败，请检查数据保存状态"));
        current=menu;
        if(anchor!=null)
        {
            menu.PlacementTarget=anchor;
            menu.Placement=PlacementMode.Bottom;
        }
        else
        {
            // The native caption is non-client; use the top-right of the client area
            // so keyboard close works without relying on the pointer's location.
            var target=owner.Content as FrameworkElement??owner;
            menu.PlacementTarget=target;
            menu.Placement=PlacementMode.Relative;
            menu.HorizontalOffset=Math.Max(0,target.ActualWidth-menu.Width-6);
            menu.VerticalOffset=4;
        }
        menu.Closed+=(_,_)=>{if(ReferenceEquals(current,menu))current=null;};
        menu.IsOpen=true;
    }

    public static ContextMenu CreateMenu(Action minimize,Func<Task> exit,Action? onError=null)
    {
        var menu=new ContextMenu{Name="WindowCloseOptions",Width=194,StaysOpen=false,Padding=new Thickness(5),BorderThickness=new Thickness(1)};
        menu.SetResourceReference(Control.BackgroundProperty,"BgSurfaceElevated");
        menu.SetResourceReference(Control.BorderBrushProperty,"BorderDefault");
        menu.SetResourceReference(Control.ForegroundProperty,"InkPrimary");
        menu.SetResourceReference(Control.FontFamilyProperty,"AppFont");
        menu.Template=(ControlTemplate)XamlReader.Parse("""
<ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="ContextMenu">
  <Border Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}"
          BorderThickness="{TemplateBinding BorderThickness}" Padding="{TemplateBinding Padding}"
          CornerRadius="8">
    <ItemsPresenter KeyboardNavigation.DirectionalNavigation="Cycle"/>
  </Border>
</ControlTemplate>
""");
        var template=(ControlTemplate)XamlReader.Parse("""
<ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                 xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="MenuItem">
  <Border x:Name="ItemBorder" Background="Transparent" Padding="10,8" CornerRadius="5">
    <ContentPresenter ContentSource="Header" RecognizesAccessKey="True"/>
  </Border>
  <ControlTemplate.Triggers>
    <Trigger Property="IsHighlighted" Value="True">
      <Setter TargetName="ItemBorder" Property="Background" Value="{DynamicResource BgSurfaceHover}"/>
    </Trigger>
    <Trigger Property="IsEnabled" Value="False">
      <Setter TargetName="ItemBorder" Property="Opacity" Value="0.45"/>
    </Trigger>
  </ControlTemplate.Triggers>
</ControlTemplate>
""");
        MenuItem Item(string name,string label,string hint,string brush)
        {
            var text=new StackPanel();
            text.Children.Add(UiHelpers.Text(label,12.5,brush,FontWeights.Medium));
            text.Children.Add(UiHelpers.Text(hint,10.5,"InkMuted"));
            return new MenuItem{Name=name,Header=text,Template=template};
        }
        var tray=Item("CloseToTray","最小化到托盘","保持监听、热键与任务运行","InkPrimary");
        tray.Click+=(_,_)=>{try{minimize();}catch{onError?.Invoke();}};
        var quit=Item("CloseExit","退出程序","保存记录后彻底退出","AccentRose");
        quit.Click+=async (_,_)=>{try{await exit();}catch{onError?.Invoke();}};
        menu.Items.Add(tray);menu.Items.Add(quit);
        return menu;
    }
}
