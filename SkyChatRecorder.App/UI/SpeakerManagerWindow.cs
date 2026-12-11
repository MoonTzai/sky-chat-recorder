using SkyChatRecorder.Core.Models;

namespace SkyChatRecorder.UI;

/// <summary>Custom participants belong to one session, never to the OCR/Shift protocol.</summary>
public sealed class SpeakerManagerWindow : Window
{
    private readonly AppController controller;
    private readonly string sessionId;
    private readonly ListBox speakers = new(){Name="CustomSpeakerList"};
    private readonly TextBox nameInput = new(){Name="CustomSpeakerNameInput",MaxLength=24};
    private readonly TextBlock status = new(){TextWrapping=TextWrapping.Wrap,FontSize=11.5};
    private readonly Button add,rename,remove,done;
    private bool busy;

    public SpeakerManagerWindow(AppController c,string sessionId,IReadOnlyList<string> names)
    {
        controller=c;this.sessionId=sessionId;
        Title="管理发言方";
        Width=450;Height=370;MinWidth=390;MinHeight=320;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;
        ShowInTaskbar=false;
        UiHelpers.ApplyWindowTheme(this);
        var host=new DockPanel{Margin=new Thickness(18)};
        Content=host;
        var head=new StackPanel{Margin=new Thickness(0,0,0,10)};
        head.Children.Add(UiHelpers.Text("本会话的自定义发言方",15,"InkPrimary",FontWeights.SemiBold));
        head.Children.Add(new TextBlock{Text="默认「我／对方／未标注」始终可用。最多新增 5 个名称；Shift 仍固定标注为对方。",FontSize=12,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,5,0,0)}.BindFg("InkMuted"));
        DockPanel.SetDock(head,Dock.Top);host.Children.Add(head);

        var footer=new StackPanel{Margin=new Thickness(0,12,0,0)};
        footer.Children.Add(UiHelpers.Text("输入名称（1–24 个字符）",11.5,"InkSecondary"));
        nameInput.Margin=new Thickness(0,4,0,8);footer.Children.Add(nameInput);
        var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Left};
        add=UiHelpers.AsyncButton("新增",()=>MutateAsync("add"),c,"PrimaryButton");
        rename=UiHelpers.AsyncButton("重命名所选",()=>MutateAsync("rename"),c,"SecondaryButton");
        remove=UiHelpers.AsyncButton("移除所选",()=>MutateAsync("remove"),c,"DangerMicroButton");
        done=UiHelpers.Button("完成",Close,"GhostButton");
        foreach(var button in new[]{add,rename,remove,done}){button.Margin=new Thickness(0,0,6,5);button.Padding=new Thickness(10,5,10,5);actions.Children.Add(button);}
        footer.Children.Add(actions);
        status.Margin=new Thickness(0,3,0,0);status.BindFg("InkMuted");footer.Children.Add(status);
        DockPanel.SetDock(footer,Dock.Bottom);host.Children.Add(footer);

        if(UiHelpers.FindStyle("SkyListBox") is Style style)speakers.Style=style;
        speakers.SetResourceReference(Control.ForegroundProperty,"InkPrimary");
        speakers.SetResourceReference(Control.BackgroundProperty,"BgSurface");
        speakers.SetResourceReference(Control.BorderBrushProperty,"BorderSubtle");
        speakers.ItemsSource=names.ToArray();
        speakers.SelectionChanged+=(_,_)=>{
            if(speakers.SelectedItem is string n)nameInput.Text=n;
            UpdateButtons();
        };
        nameInput.TextChanged+=(_,_)=>UpdateButtons();
        host.Children.Add(speakers);
        Closing+=(_,e)=>{if(busy)e.Cancel=true;};
        ShowStatus("已添加 "+names.Count+" / 5 个。重命名会同步已有标注；仅可移除未使用的名称。","InkMuted");
        UpdateButtons();
    }

    private void ShowStatus(string text,string brush){status.Text=text;status.BindFg(brush);}
    private void UpdateButtons()
    {
        add.IsEnabled=!busy&&speakers.Items.Count<SpeakerCatalog.MaxCustom&&!string.IsNullOrWhiteSpace(nameInput.Text);
        rename.IsEnabled=!busy&&speakers.SelectedItem is string n&&!string.IsNullOrWhiteSpace(nameInput.Text)&&nameInput.Text.Trim()!=n;
        remove.IsEnabled=!busy&&speakers.SelectedItem is string;
        done.IsEnabled=!busy;speakers.IsEnabled=!busy;nameInput.IsEnabled=!busy;
    }
    private async Task MutateAsync(string action)
    {
        if(busy)return;
        var selected=speakers.SelectedItem as string;var name=nameInput.Text.Trim();
        if(action!="add"&&selected==null)return;
        busy=true;UpdateButtons();
        try
        {
            bool saved=action switch
            {
                "add"=>await controller.Sessions.AddCustomSpeakerAsync(sessionId,name),
                "rename"=>await controller.Sessions.RenameCustomSpeakerAsync(sessionId,selected!,name),
                "remove"=>await controller.Sessions.RemoveCustomSpeakerAsync(sessionId,selected!),
                _=>false
            };
            var snap=await controller.Sessions.TrySnapshotAsync(sessionId);
            if(snap==null){ShowStatus("会话已不存在。","AccentRose");return;}
            speakers.ItemsSource=snap.CustomSpeakers.ToArray();
            speakers.SelectedItem=action=="remove"?null:name;
            if(action=="remove")nameInput.Clear();
            if(controller.View.SessionId==sessionId)await controller.View.RefreshAsync();
            ShowStatus(saved?$"已保存 · {snap.CustomSpeakers.Count} / 5 个": "修改尚未可靠保存，请回工作台重试保存。",saved?"AccentMint":"AccentRose");
        }
        catch(ArgumentException e){ShowStatus(e.Message,"AccentAmber");}
        catch{ShowStatus("操作失败，请检查数据目录。","AccentRose");}
        finally{busy=false;UpdateButtons();}
    }
}
