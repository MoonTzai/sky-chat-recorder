using System.Windows.Interop;
using System.Windows.Shapes;
using System.Windows.Shell;
using SkyChatRecorder.Core.Native;

namespace SkyChatRecorder.UI;

public sealed class FloatingDockWindow : Window
{
    private readonly AppController c;
    private readonly Border frame, interactiveHeader, opacityBar, lockedRibbon, footerBar;
    private readonly TextBlock lockHintText, statusLeft, statusRight, watchPillText, opacityValueText, emptyHint;
    private readonly Ellipse watchPillDot, saveDot;
    private readonly Border watchPillBorder;
    private readonly Button watchButton, retrySaveBtn, closeButton;
    private readonly FrameworkElement dockBrandIcon, dockBrandText;
    private readonly WindowCloseMenu closeMenu;
    private readonly Slider slider;
    private readonly TimelineList timeline;
    private bool sync, loaded, opacityOpen;
    private readonly DispatcherTimer geometryTimer = new() { Interval = TimeSpan.FromMilliseconds(350) };

    public bool Locked { get; private set; }

    public FloatingDockWindow(AppController c)
    {
        this.c = c;
        closeMenu = new WindowCloseMenu(this,c,()=>!Locked);
        Title = "Sky · 窄浮窗";
        AllowsTransparency = true;
        WindowStyle = WindowStyle.None;
        Topmost = true;
        ShowActivated = false;
        ShowInTaskbar = false;
        Background = Brushes.Transparent;
        SetResourceReference(ForegroundProperty, "InkPrimary");
        FontFamily = (FontFamily)(Application.Current?.TryFindResource("AppFont") ?? new FontFamily("Segoe UI, Microsoft YaHei UI, Yu Gothic UI, Segoe UI Emoji"));
        FontSize = 12.5;
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

        MinWidth = 248;
        MinHeight = 200;
        ResizeMode = ResizeMode.CanResizeWithGrip;

        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            CaptionHeight = 0,
            ResizeBorderThickness = new Thickness(6),
            GlassFrameThickness = new Thickness(0),
            CornerRadius = new CornerRadius(0)
        });

        var root = new DockPanel();
        frame = new Border
        {
            CornerRadius = new CornerRadius(12),
            BorderThickness = new Thickness(1),
            ClipToBounds = true,
            Child = root
        }.BindBg("BgDock").BindBorder("BorderDock");
        Content = frame;

        var topStack = new StackPanel();
        DockPanel.SetDock(topStack, Dock.Top);
        root.Children.Add(topStack);

        // 1. Locked Ambient Ribbon
        lockedRibbon = new Border
        {
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(10, 4.5, 10, 4.5),
            Visibility = Visibility.Collapsed
        }.BindBg("BgDockLockedRibbon").BindBorder("BorderDockLocked");
        var lockPanel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        var lockStar = UiHelpers.Icon("IconStar", 9.5, "AccentSky", 0, fill: true);
        lockStar.Margin = new Thickness(0, 0, 6, 0);
        lockHintText = new TextBlock
        {
            Text = "穿透锁定 · Alt+L 或托盘解锁",
            FontSize = 10.5,
            FontWeight = FontWeights.Medium,
            TextWrapping = TextWrapping.NoWrap
        }.BindFg("AccentSky");
        lockPanel.Children.Add(lockStar);
        lockPanel.Children.Add(lockHintText);
        lockedRibbon.Child = lockPanel;
        topStack.Children.Add(lockedRibbon);

        // 2. Interactive Top Bar
        interactiveHeader = new Border
        {
            Name = "DockInteractiveHeader",
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(9, 6, 7, 6)
        }.BindBg("BgDockHeader").BindBorder("BorderSubtle");
        interactiveHeader.MouseLeftButtonDown += (_, e) =>
        {
            if (!Locked && !e.Handled && !UiHelpers.IsButtonSource(e.OriginalSource) && e.ButtonState == MouseButtonState.Pressed)
            {
                e.Handled = true;
                try { DragMove(); } catch { }
            }
        };

        var headerDock = new DockPanel();
        interactiveHeader.Child = headerDock;

        // Collapsible Slim Opacity Drawer (initialized before button capture)
        opacityBar = new Border
        {
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(10, 4, 10, 4),
            Visibility = Visibility.Collapsed
        }.BindBg("BgDockDrawer").BindBorder("BorderSubtle");

        var rightTools = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(rightTools, Dock.Right);

        opacityValueText = new TextBlock
        {
            Text = "85%",
            FontFamily = (FontFamily)(Application.Current?.TryFindResource("MonoFont") ?? new FontFamily("Consolas")),
            FontSize = 10.5,
            VerticalAlignment = VerticalAlignment.Center
        }.BindFg("InkSecondary");
        var opacityBtn = UiHelpers.Button(opacityValueText, () =>
        {
            opacityOpen = !opacityOpen;
            opacityBar.Visibility = opacityOpen && !Locked ? Visibility.Visible : Visibility.Collapsed;
        }, "GhostButton", "展开/收起浮窗透明度调节");
        opacityBtn.Padding = new Thickness(6, 3.5, 6, 3.5);
        opacityBtn.Margin = new Thickness(0, 0, 2, 0);

        var lockBtn = UiHelpers.Button(UiHelpers.IconLabel("IconLock", "穿透", 11, "AccentSky"), () => SetLocked(true), "RecoveryPillButton", "进入游戏穿透锁定态（鼠标点击穿透到游戏）");
        lockBtn.Padding = new Thickness(7, 3.5, 8, 3.5);
        lockBtn.FontSize = 11;
        lockBtn.Margin = new Thickness(2, 0, 2, 0);

        var mainBtn = UiHelpers.Button(UiHelpers.Icon("IconWindow", 12.5, "InkSecondary"), c.ShowMain, "GhostButton", "切回标准工作台");
        mainBtn.Padding = new Thickness(6, 4, 6, 4);

        closeButton = new Button
        {
            Name = "DockCloseButton", Content = "×", FontSize = 17, FontWeight = FontWeights.Normal,
            Style = UiHelpers.FindStyle("GhostButton"), Padding = new Thickness(5, 1, 5, 1),
            ToolTip = "关闭选项：最小化到托盘或退出程序", Cursor = Cursors.Hand,
            VerticalAlignment = VerticalAlignment.Center
        };
        System.Windows.Automation.AutomationProperties.SetName(closeButton,"关闭选项");
        closeButton.Click += (_,_)=>closeMenu.Open(closeButton);
        rightTools.Children.Add(opacityBtn);
        rightTools.Children.Add(lockBtn);
        rightTools.Children.Add(mainBtn);
        rightTools.Children.Add(closeButton);
        headerDock.Children.Add(rightTools);

        var leftGroup = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var dockStar = UiHelpers.Icon("IconStar", 12, "AccentSky", 0, fill: true);
        dockStar.Margin = new Thickness(0, 0, 5, 0);
        dockBrandIcon = dockStar;
        leftGroup.Children.Add(dockBrandIcon);
        dockBrandText = new TextBlock
        {
            Text = "Sky",
            FontSize = 12.5,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 7, 0),
            TextWrapping = TextWrapping.NoWrap
        }.BindFg("InkPrimary");
        leftGroup.Children.Add(dockBrandText);

        watchPillDot = new Ellipse { Width = 5.5, Height = 5.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4.5, 0) };
        watchPillText = new TextBlock { Name = "DockWatchStatusText", FontSize = 10.5, FontWeight = FontWeights.Medium, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.NoWrap };
        var wpStack = new StackPanel { Orientation = Orientation.Horizontal };
        wpStack.Children.Add(watchPillDot);
        wpStack.Children.Add(watchPillText);
        watchPillBorder = new Border
        {
            CornerRadius = new CornerRadius(10),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(6.5, 2, 7, 2),
            Cursor = Cursors.Hand,
            ToolTip = "点击开启或暂停剪贴板自动监听",
            Child = wpStack
        };
        watchButton = new Button
        {
            Name = "DockWatchButton", Content = watchPillBorder,
            Style = UiHelpers.FindStyle("GhostButton"), Padding = new Thickness(0),
            BorderThickness = new Thickness(0), VerticalAlignment = VerticalAlignment.Center,
            Cursor = Cursors.Hand
        };
        System.Windows.Automation.AutomationProperties.SetName(watchButton,"开启或暂停剪贴板监听");
        watchButton.Click += (_,_)=>
        {
            if(!Locked&&!c.Exiting&&!c.ExitInProgress&&!c.SessionDeleting)
                c.SetWatch(!c.Config.Clipboard.AutoWatchEnabled);
        };
        leftGroup.Children.Add(watchButton);
        headerDock.Children.Add(leftGroup);

        topStack.Children.Add(interactiveHeader);

        // 3. Populate Opacity Drawer
        var opDock = new DockPanel();
        var opLabel = new TextBlock { Text = "透明度", FontSize = 10.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) }.BindFg("InkMuted");
        DockPanel.SetDock(opLabel, Dock.Left);
        opDock.Children.Add(opLabel);
        slider = new Slider { Minimum = 0.3, Maximum = 1.0, Value = c.Config.Ui.FloatingOpacity };
        slider.ValueChanged += (_, _) =>
        {
            if (!sync) c.SetOpacity(slider.Value);
        };
        opDock.Children.Add(slider);
        opacityBar.Child = opDock;
        topStack.Children.Add(opacityBar);

        // 4. Compact Footer Bar
        footerBar = new Border
        {
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(10, 4, 16, 4)
        }.BindBg("BgDockFooter").BindBorder("BorderSubtle");
        DockPanel.SetDock(footerBar, Dock.Bottom);
        root.Children.Add(footerBar);

        var footDock = new DockPanel();
        footerBar.Child = footDock;

        var footRight = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(footRight, Dock.Right);
        saveDot = new Ellipse { Width = 5.5, Height = 5.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 5, 0) };
        statusRight = new TextBlock { FontSize = 10.5, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.NoWrap };
        retrySaveBtn = UiHelpers.AsyncButton("重试", async () => { await c.RetrySaveAsync(); }, c, "DangerMicroButton");
        retrySaveBtn.Padding = new Thickness(5, 1, 5, 1);
        retrySaveBtn.FontSize = 10;
        retrySaveBtn.Margin = new Thickness(4, 0, 0, 0);
        retrySaveBtn.Visibility = Visibility.Collapsed;
        footRight.Children.Add(saveDot);
        footRight.Children.Add(statusRight);
        footRight.Children.Add(retrySaveBtn);
        footDock.Children.Add(footRight);

        statusLeft = new TextBlock { FontSize = 10.5, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.NoWrap }.BindFg("InkMuted");
        footDock.Children.Add(statusLeft);

        // 5. Compact Timeline Stage
        var bodyHost = new Grid();
        root.Children.Add(bodyHost);

        timeline = new TimelineList(c, true) { Padding = new Thickness(0, 4, 0, 4) };
        bodyHost.Children.Add(timeline);

        emptyHint = new TextBlock
        {
            Text = "暂无记录\n按热键采集或切回工作台",
            FontSize = 11.5,
            TextAlignment = TextAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed
        }.BindFg("InkMuted");
        bodyHost.Children.Add(emptyHint);

        // Native Lifecycle & Geometry Persistence (100% preserved)
        SourceInitialized += (_, _) => ApplyStyles();
        Loaded += (_, _) => loaded = true;
        LocationChanged += (_, _) => ScheduleGeometry();
        SizeChanged += (_, _) => { UpdateCompactHeader(); ScheduleGeometry(); };
        geometryTimer.Tick += (_, _) =>
        {
            geometryTimer.Stop();
            if (loaded && !Locked) c.SaveDockGeometry(Left, Top, Width, Height);
        };

        c.StatusChanged += Refresh;
        c.View.PropertyChanged += (_, _) => Refresh();
        ApplyConfig();
        UiHelpers.CopyGateway(this, c);
    }

    private void UpdateCompactHeader()
    {
        // Give the listening and close buttons priority at the minimum dock width.
        double width=ActualWidth>0?ActualWidth:Width;
        var visible=width>=295?Visibility.Visible:Visibility.Collapsed;
        dockBrandIcon.Visibility=visible;
        dockBrandText.Visibility=visible;
    }

    private void ScheduleGeometry()
    {
        if (!loaded || sync || Locked) return;
        geometryTimer.Stop();
        geometryTimer.Start();
    }

    private void ApplyStyles()
    {
        var h = new WindowInteropHelper(this).Handle;
        if (h == IntPtr.Zero) return;
        Win32Interop.SetStyle(
            h,
            Win32Interop.WS_EX_LAYERED | Win32Interop.WS_EX_TOOLWINDOW | (Locked ? Win32Interop.WS_EX_TRANSPARENT | Win32Interop.WS_EX_NOACTIVATE : 0),
            Locked ? 0 : Win32Interop.WS_EX_TRANSPARENT | Win32Interop.WS_EX_NOACTIVATE);
    }

    public void SetLocked(bool value)
    {
        if (Locked == value) return;
        Locked = value;
        if(value)closeMenu.Dismiss();
        ApplyStyles();

        interactiveHeader.Visibility = value ? Visibility.Collapsed : Visibility.Visible;
        opacityBar.Visibility = !value && opacityOpen ? Visibility.Visible : Visibility.Collapsed;
        footerBar.Visibility = value ? Visibility.Collapsed : Visibility.Visible;
        lockedRibbon.Visibility = value ? Visibility.Visible : Visibility.Collapsed;

        frame.BindBg(value ? "BgDockLocked" : "BgDock");
        frame.BindBorder(value ? "BorderDockLocked" : "BorderDock");

        timeline.Tag = value ? "locked" : null;
        timeline.IsHitTestVisible = !value;
        ResizeMode = value ? ResizeMode.NoResize : ResizeMode.CanResizeWithGrip;
        Refresh();
    }

    public void ApplyOpacity() => Opacity = Math.Clamp(c.Config.Ui.FloatingOpacity, 0.3, 1.0);

    public void ApplyConfig()
    {
        sync = true;
        try
        {
            var cfg = c.Config.Ui;
            Width = cfg.FloatingWidth;
            Height = cfg.FloatingHeight;
            ApplyOpacity();
            slider.Value = cfg.FloatingOpacity;
            if (cfg.FloatingLeft.HasValue && cfg.FloatingTop.HasValue)
            {
                Left = cfg.FloatingLeft.Value;
                Top = cfg.FloatingTop.Value;
            }
            else
            {
                Left = SystemParameters.WorkArea.Right - Width - 20;
                Top = SystemParameters.WorkArea.Top + 70;
            }
            if (!new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight)
                .IntersectsWith(new Rect(Left, Top, Width, Height)))
            {
                Left = SystemParameters.WorkArea.Right - Width - 20;
                Top = SystemParameters.WorkArea.Top + 70;
            }
        }
        finally { sync = false; }
        Refresh();
    }

    private void Refresh()
    {
        sync = true;
        try
        {
            UpdateCompactHeader();
            bool watching = c.Config.Clipboard.AutoWatchEnabled;
            watchButton.IsEnabled=!Locked&&!c.Exiting&&!c.ExitInProgress&&!c.SessionDeleting;
            closeButton.IsEnabled=!Locked&&!c.Exiting&&!c.ExitInProgress&&!c.SessionDeleting;
            watchPillDot.BindFill(watching ? "AccentMint" : "InkMuted");
            watchPillText.Text = watching ? "监听开" : "监听关";
            watchButton.ToolTip = $"点击或按 {c.Config.Hotkeys.ToggleClipboardWatch} 开启/暂停监听；按住 Shift 复制标注为对方，遵循前台限制";
            watchPillBorder.ToolTip=watchButton.ToolTip;
            System.Windows.Automation.AutomationProperties.SetName(watchButton,watching?"暂停剪贴板监听":"开启剪贴板监听");
            watchPillText.BindFg(watching ? "AccentMint" : "InkMuted");
            watchPillBorder.BindBg(watching ? "AccentMintDim" : "BgSurface");
            watchPillBorder.BindBorder(watching ? "AccentMintBorder" : "BorderSubtle");

            slider.Value = c.Config.Ui.FloatingOpacity;
            opacityValueText.Text = $"{Math.Round(c.Config.Ui.FloatingOpacity * 100)}%";
            lockHintText.Text = $"穿透锁定 · {c.Config.Hotkeys.ToggleFloatingClickThrough} 或托盘解锁";

            statusLeft.Text = c.View.Summary + (c.VisionQueueCount > 0 ? $" · 识图 {c.VisionQueueCount}" : "");
            statusRight.Text = c.View.IsSaveFailed ? "保存失败" : c.View.SaveStatus;
            if (c.View.IsSaveFailed)
            {
                saveDot.BindFill("AccentRose");
                statusRight.BindFg("AccentRose");
                retrySaveBtn.Visibility = Visibility.Visible;
            }
            else if (c.View.IsSaving)
            {
                saveDot.BindFill("AccentSky");
                statusRight.BindFg("AccentSky");
                retrySaveBtn.Visibility = Visibility.Collapsed;
            }
            else
            {
                saveDot.BindFill("AccentMint");
                statusRight.BindFg("InkSecondary");
                retrySaveBtn.Visibility = Visibility.Collapsed;
            }

            emptyHint.Visibility = c.View.IsEmpty ? Visibility.Visible : Visibility.Collapsed;
        }
        finally { sync = false; }
    }
}
