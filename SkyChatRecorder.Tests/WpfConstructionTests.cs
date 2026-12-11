using Xunit;
using SkyChatRecorder.Core.Services;
using SkyChatRecorder.Core.Models;
using SkyChatRecorder.UI;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace SkyChatRecorder.Tests;
public class WpfConstructionTests
{
    [Fact] public async Task WindowAndTemplateConstructionOnStaWithoutShowingWindows()
    {
        var done=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread=new Thread(()=>{
            try
            {
                using var temp=new TestRoot();
                var app=new SkyChatRecorder.App();app.InitializeComponent();
                // A real WPF Dispatcher.Run installs this synchronization context. Our
                // never-shown STA harness must install it before asynchronous UI operations.
                SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext(System.Windows.Threading.Dispatcher.CurrentDispatcher));
                using var root=new DataRootService(temp.Path);Assert.True(root.IsOwner);
                using var controller=new AppController(root);
                var list=new TimelineList(controller);Assert.NotNull(list.ItemTemplate.LoadContent());
                var compactList=new TimelineList(controller,true);Assert.NotNull(compactList.ItemTemplate.LoadContent());
                Assert.Equal(ScrollBarVisibility.Disabled,ScrollViewer.GetHorizontalScrollBarVisibility(list));
                Assert.Equal(ScrollBarVisibility.Disabled,ScrollViewer.GetHorizontalScrollBarVisibility(compactList));

                var main=new MainWindow(controller);var dock=new FloatingDockWindow(controller);
                var settings=new SettingsWindow(controller);var toast=new ToastOverlay("synthetic");
                var hints=FindNamed<WrapPanel>(main,"EmptySessionHotkeyHints");
                Assert.Contains(Descendants(hints).OfType<TextBlock>(),t=>t.Text=="F7");
                Assert.NotNull(FindNamed<Button>(main,"DeleteSessionButton"));
                var workbench=FindNamed<TimelineList>(main,"WorkbenchTimeline");
                Assert.Same(controller.View.WorkbenchRows,workbench.ItemsSource);
                Assert.Same(controller.View.Rows,compactList.ItemsSource);
                Assert.NotNull(FindNamed<ComboBox>(main,"SpeakerFilterPicker"));
                Assert.NotNull(FindNamed<ComboBox>(main,"BatchSpeakerTargetPicker"));
                Assert.NotNull(FindNamed<Button>(main,"ManageSpeakersButton"));
                Assert.NotNull(FindNamed<Button>(main,"SelectFilteredEntriesButton"));
                Assert.NotNull(FindNamed<Button>(main,"ApplyBatchSpeakerButton"));
                var dateRow=new TimelineRow("date");dateRow.Update(null,"date","today");
                var completedRow=new TimelineRow("complete");completedRow.Update(new ChatEntry{Text="hello",Speaker=SpeakerRole.Custom,CustomSpeakerName="C"},"entry","");
                var pendingRow=new TimelineRow("pending");pendingRow.Update(new ChatEntry{Status=EntryStatus.Pending},"entry","");
                controller.View.WorkbenchRows.Add(dateRow);controller.View.WorkbenchRows.Add(completedRow);controller.View.WorkbenchRows.Add(pendingRow);
                workbench.SelectVisibleCompleted();
                Assert.Same(completedRow.Entry,Assert.Single(workbench.SelectedCompletedEntries()));
                Assert.Equal("C",completedRow.Speaker);Assert.Equal("C",completedRow.SpeakerBadge);
                Assert.Equal("custom",completedRow.SpeakerKind);
                Assert.Single(workbench.SelectedItems.Cast<object>());
                workbench.UnselectAll();controller.View.WorkbenchRows.Clear();
                var manager=new SpeakerManagerWindow(controller,"synthetic",new[]{"A","B"});
                Assert.Equal(2,FindNamed<ListBox>(manager,"CustomSpeakerList").Items.Count);
                Assert.IsType<SolidColorBrush>(manager.Background);
                manager.Close();

                // Exercise actual filter/select controls with the production projection in a
                // temporary session. Pump only this test's STA dispatcher, never show windows.
                var create=controller.Sessions.NewAsync();WaitSta(create);var session=create.Result;
                WaitSta(controller.Sessions.AddTextAsync(session,"unknown A",EntrySource.Clipboard));
                WaitSta(controller.Sessions.AddTextAsync(session,"known",EntrySource.Manual,speaker:SpeakerRole.Other));
                WaitSta(controller.Sessions.AddCustomSpeakerAsync(session,"C"));
                var otherSessionTask=controller.Sessions.NewAsync();WaitSta(otherSessionTask);
                WaitSta(controller.View.SwitchAsync(session));
                WaitSta(controller.View.RefreshAsync());
                var filter=FindNamed<ComboBox>(main,"SpeakerFilterPicker");
                Assert.Equal(5,filter.Items.Count);
                filter.SelectedItem=filter.Items.Cast<object>().Single(i=>i.ToString()=="未标注");
                Assert.Equal(SpeakerRole.Unknown,controller.View.SpeakerFilter!.Role);
                Assert.Equal(1,controller.View.WorkbenchCount);
                var select=FindNamed<Button>(main,"SelectFilteredEntriesButton");
                Assert.True(select.IsEnabled);
                select.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.Equal("unknown A",Assert.Single(workbench.SelectedCompletedEntries()).Text);
                Assert.True(FindNamed<Button>(main,"ApplyBatchSpeakerButton").IsEnabled);
                Assert.Equal(2,controller.View.Rows.Count(r=>r.Entry!=null));
                WaitSta(controller.View.SwitchAsync(otherSessionTask.Result));
                Assert.Equal("全部发言方",filter.SelectedItem!.ToString());
                Assert.Equal(4,filter.Items.Count);
                Assert.Empty(workbench.SelectedItems.Cast<object>());
                Assert.False(FindNamed<Button>(main,"ApplyBatchSpeakerButton").IsEnabled);

                controller.Config.Hotkeys.ToggleClipboardWatch="Ctrl+F7";controller.NotifyStatus();
                Assert.Contains(Descendants(hints).OfType<TextBlock>(),t=>t.Text=="Ctrl+F7");
                controller.Config.Hotkeys.ToggleClipboardWatch="F7";controller.NotifyStatus();

                // Exercise the real settings controls with synthetic credentials only.
                var picker=FindNamed<ComboBox>(settings,"VisionProviderPicker");
                var url=FindNamed<TextBox>(settings,"VisionBaseUrl");
                var model=FindNamed<TextBox>(settings,"VisionModelName");
                var key=FindNamed<PasswordBox>(settings,"VisionApiKey");
                var budget=FindNamed<TextBox>(settings,"VisionOutputBudget");
                var auth=FindNamed<CheckBox>(settings,"VisionCloudAuthorization");
                Assert.Equal(VisionProviderPresets.All.Count,picker.Items.Count);
                picker.SelectedItem=VisionProviderPresets.Find("deepseek");
                Assert.Equal("https://api.deepseek.com",url.Text);Assert.True(url.IsReadOnly);
                Assert.Equal("deepseek-flash",model.Text);
                key.Password="synthetic-ds";budget.Text="4096";auth.IsChecked=true;
                picker.SelectedItem=VisionProviderPresets.Find("gemini");
                Assert.Equal("https://generativelanguage.googleapis.com/v1beta/openai",url.Text);
                Assert.Equal("",key.Password);Assert.False(auth.IsChecked==true);
                key.Password="synthetic-gemini";budget.Text="8192";
                picker.SelectedItem=VisionProviderPresets.Find("deepseek");
                Assert.Equal("synthetic-ds",key.Password);Assert.Equal("4096",budget.Text);
                Assert.False(auth.IsChecked==true);
                picker.SelectedItem=VisionProviderPresets.Find("custom");
                Assert.False(url.IsReadOnly);Assert.Equal("",key.Password);
                url.Text="https://example.invalid/v1";model.Text="custom-vision";key.Password="synthetic-custom";
                picker.SelectedItem=VisionProviderPresets.Find("openai");
                Assert.Equal("",key.Password);
                picker.SelectedItem=VisionProviderPresets.Find("custom");
                Assert.Equal("https://example.invalid/v1",url.Text);Assert.Equal("synthetic-custom",key.Password);
                url.Text="https://example.invalid/v2";
                Assert.Equal("",key.Password);Assert.False(auth.IsChecked==true);
                picker.SelectedItem=VisionProviderPresets.Find("gemini");
                Assert.Equal("synthetic-gemini",key.Password);Assert.Equal("8192",budget.Text);
                key.Clear();
                var image=BitmapSource.Create(16,16,96,96,PixelFormats.Bgra32,null,new byte[16*16*4],16*4);
                var overlay=new RegionOverlayWindow(new MonitorSnapshot("TEST",new CaptureRegion(0,0,16,16,"TEST"),96,96),image,false);
                Assert.False(main.IsVisible);Assert.False(dock.IsVisible);Assert.False(overlay.IsVisible);Assert.False(settings.IsVisible);Assert.False(toast.IsVisible);

                // Verify default Light theme applies explicitly and live Dark/Light switching updates Window brushes
                Assert.False(UiHelpers.IsDarkTheme);
                Assert.IsType<SolidColorBrush>(main.Background);
                var lightBg=((SolidColorBrush)main.Background).Color;
                Assert.Equal(Color.FromRgb(0xF5,0xF7,0xFB),lightBg);
                Assert.IsType<SolidColorBrush>(settings.Background);
                Assert.Equal(lightBg,((SolidColorBrush)settings.Background).Color);

                UiHelpers.ApplyTheme("Dark");
                Assert.True(UiHelpers.IsDarkTheme);
                var darkBg=((SolidColorBrush)main.Background).Color;
                Assert.NotEqual(lightBg,darkBg);
                Assert.Equal(Color.FromRgb(0x0E,0x13,0x1D),darkBg);
                Assert.Equal(darkBg,((SolidColorBrush)settings.Background).Color);

                UiHelpers.ApplyTheme("Light");
                Assert.False(UiHelpers.IsDarkTheme);
                Assert.Equal(lightBg,((SolidColorBrush)main.Background).Color);

                // Verify FloatingDock native click-through preconditions and lock state transitions
                Assert.True(dock.AllowsTransparency);
                Assert.False(dock.ShowActivated);
                Assert.True(dock.Topmost);
                Assert.False(dock.Locked);
                var watchButton=FindNamed<Button>(dock,"DockWatchButton");
                var watchText=FindNamed<TextBlock>(dock,"DockWatchStatusText");
                var closeButton=FindNamed<Button>(dock,"DockCloseButton");
                var header=FindNamed<Border>(dock,"DockInteractiveHeader");
                // A click on nested text/geometry must be classified as a button
                // interaction rather than a request to drag the header.
                Assert.True(UiHelpers.IsButtonSource(watchButton));
                Assert.True(UiHelpers.IsButtonSource(watchText));
                Assert.True(UiHelpers.IsButtonSource(watchButton.Content));
                Assert.True(UiHelpers.IsButtonSource(closeButton));
                Assert.False(UiHelpers.IsButtonSource(header));
                // The test uses an isolated data root and an impossible foreground
                // whitelist so the actual listener cannot capture user clipboard text.
                controller.Config.Clipboard.RestrictToForegroundProcesses=true;
                controller.Config.Clipboard.AllowedProcessNames=new(){"__synthetic_qa_no_such_process__"};
                controller.SetWatch(false);
                try
                {
                    Assert.True(watchButton.IsEnabled);Assert.Equal("监听关",watchText.Text);
                    watchButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert.True(controller.Config.Clipboard.AutoWatchEnabled);Assert.Equal("监听开",watchText.Text);
                    watchButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert.False(controller.Config.Clipboard.AutoWatchEnabled);Assert.Equal("监听关",watchText.Text);
                    dock.SetLocked(true);
                    Assert.True(dock.Locked);
                    Assert.Equal(ResizeMode.NoResize,dock.ResizeMode);
                    Assert.Equal(Visibility.Collapsed,header.Visibility);
                    Assert.False(watchButton.IsEnabled);Assert.False(closeButton.IsEnabled);
                    watchButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert.False(controller.Config.Clipboard.AutoWatchEnabled);
                    dock.SetLocked(false);
                    Assert.False(dock.Locked);
                    Assert.Equal(ResizeMode.CanResizeWithGrip,dock.ResizeMode);
                    Assert.Equal(Visibility.Visible,header.Visibility);
                    Assert.True(watchButton.IsEnabled);Assert.True(closeButton.IsEnabled);
                }
                finally{controller.SetWatch(false);}

                // Both windows use the shared themed menu, with two distinct actions.
                // Use test delegates instead of actually shutting down the test host.
                int minimized=0,exited=0,closeErrors=0;
                var closeMenu=WindowCloseMenu.CreateMenu(()=>minimized++,()=>{exited++;return Task.CompletedTask;},()=>closeErrors++);
                Assert.NotNull(closeMenu.Template.LoadContent());
                var menuItems=closeMenu.Items.Cast<MenuItem>().ToArray();
                Assert.Equal(2,menuItems.Length);
                Assert.Equal("CloseToTray",menuItems[0].Name);Assert.Equal("CloseExit",menuItems[1].Name);
                Assert.All(menuItems,item=>Assert.NotNull(item.Template.LoadContent()));
                Assert.Equal(0,minimized);Assert.Equal(0,exited);
                menuItems[0].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Assert.Equal(1,minimized);Assert.Equal(0,exited);
                menuItems[1].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Assert.Equal(1,minimized);Assert.Equal(1,exited);Assert.Equal(0,closeErrors);

                // Even a legacy config that previously chose immediate exit cannot
                // bypass the menu. Never-shown windows cancel Close without a popup.
                controller.Config.Ui.MinimizeToTrayOnClose=false;
                bool mainClosed=false,dockClosed=false;
                main.Closed+=(_,_)=>mainClosed=true;dock.Closed+=(_,_)=>dockClosed=true;
                main.Close();dock.Close();
                Assert.False(mainClosed);Assert.False(dockClosed);Assert.False(controller.Exiting);

                overlay.Close();toast.Close();settings.Close();
                // Main/dock Close is now an explicit choice, not a configured automatic action.
                done.TrySetResult(true);
            }
            catch(Exception ex){done.TrySetException(ex);}
        }){IsBackground=true};
        thread.SetApartmentState(ApartmentState.STA);thread.Start();
        Assert.True(await done.Task.WaitAsync(TimeSpan.FromSeconds(20)));
    }
    private static void WaitSta(Task task)
    {
        if(!task.IsCompleted)
        {
            var frame=new System.Windows.Threading.DispatcherFrame();
            var dispatcher=System.Windows.Threading.Dispatcher.CurrentDispatcher;
            var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(5)};
            timer.Tick+=(_,_)=>frame.Continue=false;
            _=task.ContinueWith(_=>dispatcher.BeginInvoke(new Action(()=>frame.Continue=false),System.Windows.Threading.DispatcherPriority.ApplicationIdle),TaskScheduler.Default);
            timer.Start();
            try{System.Windows.Threading.Dispatcher.PushFrame(frame);}
            finally{timer.Stop();}
        }
        Assert.True(task.IsCompleted,"STA operation timed out");
        task.GetAwaiter().GetResult();
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject node)
    {
        yield return node;
        foreach(var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())
            foreach(var descendant in Descendants(child))yield return descendant;
    }
    private static T FindNamed<T>(DependencyObject root,string name) where T:FrameworkElement
        =>Assert.Single(Descendants(root).OfType<T>(),e=>e.Name==name);

    [Fact] public void DpapiRoundTripWithSyntheticSecret()
    {
        var encrypted=ConfigService.Encrypt("synthetic-unit-test-key");
        Assert.NotEqual("synthetic-unit-test-key",encrypted);
        Assert.Equal("synthetic-unit-test-key",ConfigService.Decrypt(encrypted));
    }
    [Fact] public void TimelineRowEditModePreservesOriginalEvidence()
    {
        var row=new TimelineRow("k1");
        var entry=new ChatEntry{Status=EntryStatus.Done,OriginalText="元の文章🌸",Text="元の文章🌸"};
        row.Update(entry,"entry","");
        Assert.Equal(Visibility.Visible,row.ReadingTextVisibility);
        Assert.Equal(Visibility.Collapsed,row.EditingBoxVisibility);
        row.IsEditing=true;
        Assert.Equal(Visibility.Collapsed,row.ReadingTextVisibility);
        Assert.Equal(Visibility.Visible,row.EditingBoxVisibility);
        row.EditText="編集後🌸";
        Assert.True(row.HasDraft);
        Assert.Equal("元の文章🌸",row.Original);
    }
}