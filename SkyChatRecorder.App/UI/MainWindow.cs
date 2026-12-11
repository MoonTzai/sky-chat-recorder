using System.Windows.Controls.Primitives;
using System.Windows.Shapes;
using SkyChatRecorder.Core.Models;
using CaptureMode = SkyChatRecorder.Core.Models.CaptureMode;

namespace SkyChatRecorder.UI;

public sealed class MainWindow : Window
{
    private readonly AppController c;
    private readonly WindowCloseMenu closeMenu;
    private readonly ListBox sessionList;
    private readonly RadioButton modeFull, modeLocked, modeFree;
    private readonly CheckBox watchToggle, autoOcrToggle;
    private readonly TextBlock sessionTitle, summaryText, hotkeyText, watchStatusText, saveStatusText, visionAuthText, queueText;
    private readonly TextBlock shotKeyBadge, ocrKeyBadge, watchTitle, watchHint;
    private readonly Ellipse hotkeyDot, watchDot, saveDot, visionDot;
    private readonly Border queuePill, dropOverlay, emptyState;
    private readonly TextBlock filterEmptyState;
    private readonly Button retrySaveBtn, themeBtn, deleteSessionBtn;
    private WrapPanel? emptyHints;
    private string? emptyHintSignature;
    private bool sync;

    public MainWindow(AppController controller)
    {
        c = controller;
        closeMenu = new WindowCloseMenu(this,c);
        Title = "Sky Chat Recorder · 光遇聊天记录";
        Width = 1040;
        Height = 740;
        MinWidth = 680;
        MinHeight = 500;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        AllowDrop = true;
        UiHelpers.ApplyWindowTheme(this);

        var outerGrid = new Grid();
        Content = outerGrid;

        var layout = new Grid();
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(264) });
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        outerGrid.Children.Add(layout);

        // ═══════════════════════════════════════════════════════════════════
        // LEFT RAIL
        // ═══════════════════════════════════════════════════════════════════
        var railBorder = new Border { BorderThickness = new Thickness(0, 0, 1, 0) }
            .BindBg("BgRail")
            .BindBorder("BorderSubtle");
        Grid.SetColumn(railBorder, 0);
        layout.Children.Add(railBorder);

        var railDock = new DockPanel { Margin = new Thickness(12, 14, 12, 12) };
        railBorder.Child = railDock;

        // 1. Brand Header + Theme Toggle + Dock + Settings
        var brandRow = new DockPanel { Margin = new Thickness(2, 0, 2, 12) };
        DockPanel.SetDock(brandRow, Dock.Top);
        railDock.Children.Add(brandRow);

        var brandRight = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(brandRight, Dock.Right);

        themeBtn = UiHelpers.Button(UiHelpers.Icon("IconMoon", 13.5, "InkSecondary"), c.ToggleTheme, "GhostButton", "切换浅色 / 深色主题");
        themeBtn.Padding = new Thickness(6, 5, 6, 5);
        var dockIconBtn = UiHelpers.Button(UiHelpers.Icon("IconDock", 13.5, "InkSecondary"), c.ShowDock, "GhostButton", "切换至游戏窄浮窗");
        dockIconBtn.Padding = new Thickness(6, 5, 6, 5);
        var settingsIconBtn = UiHelpers.Button(UiHelpers.Icon("IconSliders", 13.5, "InkSecondary"), c.Settings, "GhostButton", "打开设置中心");
        settingsIconBtn.Padding = new Thickness(6, 5, 6, 5);

        brandRight.Children.Add(themeBtn);
        brandRight.Children.Add(dockIconBtn);
        brandRight.Children.Add(settingsIconBtn);
        brandRow.Children.Add(brandRight);

        var brandLeft = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var starBadge = new Border
        {
            Width = 28,
            Height = 28,
            CornerRadius = new CornerRadius(8),
            BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 0, 9, 0),
            Child = UiHelpers.Icon("IconStar", 14, "AccentSky", 0, fill: true)
        }.BindBg("AccentSkyDim").BindBorder("AccentSkyBorder");
        brandLeft.Children.Add(starBadge);
        var brandTitles = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        brandTitles.Children.Add(UiHelpers.Text("Sky Chat", 15, "InkPrimary", FontWeights.SemiBold));
        brandTitles.Children.Add(UiHelpers.Text("光遇聊天伴侣", 10.5, "InkMuted"));
        brandLeft.Children.Add(brandTitles);
        brandRow.Children.Add(brandLeft);

        // 2. Capture Hub Card
        var captureCard = new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(10),
            Margin = new Thickness(0, 0, 0, 10)
        }.BindBg("BgSurface").BindBorder("BorderSubtle");
        DockPanel.SetDock(captureCard, Dock.Top);
        railDock.Children.Add(captureCard);

        var capStack = new StackPanel();
        captureCard.Child = capStack;

        var primaryActions = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        primaryActions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        primaryActions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
        primaryActions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.22, GridUnitType.Star) });

        var shotContent = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var shotIcon = UiHelpers.Icon("IconCamera", 13.5, "InkPrimary");
        shotIcon.Margin = new Thickness(0, 0, 5, 0);
        shotContent.Children.Add(shotIcon);
        shotContent.Children.Add(new TextBlock { Text = "截图", VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.NoWrap });
        shotKeyBadge = new TextBlock { Text = c.Config.Hotkeys.ScreenshotOnly, FontFamily = (FontFamily)FindResource("MonoFont"), FontSize = 10, Margin = new Thickness(5, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }.BindFg("InkMuted");
        shotContent.Children.Add(shotKeyBadge);
        var shotBtn = UiHelpers.AsyncButton(shotContent, () => c.CaptureAsync(false), c, "SecondaryButton", "本地截图落盘（默认不上传）");
        shotBtn.Padding = new Thickness(8, 7, 8, 7);
        Grid.SetColumn(shotBtn, 0);
        primaryActions.Children.Add(shotBtn);

        var ocrContent = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var ocrIcon = UiHelpers.Icon("IconSparkle", 13.5, "InkOnPrimary", 0, fill: true);
        ocrIcon.Margin = new Thickness(0, 0, 5, 0);
        ocrContent.Children.Add(ocrIcon);
        ocrContent.Children.Add(new TextBlock { Text = "识图", VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.NoWrap });
        ocrKeyBadge = new TextBlock { Text = c.Config.Hotkeys.ScreenshotAndOcr, FontFamily = (FontFamily)FindResource("MonoFont"), FontSize = 10, Margin = new Thickness(5, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }.BindFg("InkOnPrimaryMuted");
        ocrContent.Children.Add(ocrKeyBadge);
        var ocrBtn = UiHelpers.AsyncButton(ocrContent, () => c.CaptureAsync(true), c, "PrimaryButton", "截图并发送至已授权模型识图（未授权时仅存本地图）");
        ocrBtn.Padding = new Thickness(8, 7, 8, 7);
        Grid.SetColumn(ocrBtn, 2);
        primaryActions.Children.Add(ocrBtn);
        capStack.Children.Add(primaryActions);

        // Mode Segmented Switcher
        var segTrack = new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(2.5),
            Margin = new Thickness(0, 0, 0, 8)
        }.BindBg("BgControlTrack").BindBorder("BorderSubtle");
        var segGrid = new Grid();
        for (int i = 0; i < 3; i++) segGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        modeFull = MakeModeSegment("全屏", CaptureMode.FullScreen);
        modeLocked = MakeModeSegment("锁定区", CaptureMode.LockedRegion);
        modeFree = MakeModeSegment("自由框选", CaptureMode.FreeSelect);
        Grid.SetColumn(modeFull, 0);
        Grid.SetColumn(modeLocked, 1);
        Grid.SetColumn(modeFree, 2);
        segGrid.Children.Add(modeFull);
        segGrid.Children.Add(modeLocked);
        segGrid.Children.Add(modeFree);
        segTrack.Child = segGrid;
        capStack.Children.Add(segTrack);

        // Secondary capture tools
        var capTools = new Grid { Margin = new Thickness(0, 0, 0, 7) };
        capTools.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        capTools.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4) });
        capTools.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.75, GridUnitType.Star) });
        capTools.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4) });
        capTools.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var lockRegionBtn = UiHelpers.AsyncButton("框选锁定", c.LockRegionAsync, c, "GhostButton", "拖拽设定固定聊天框截图区域");
        lockRegionBtn.Padding = new Thickness(4, 5, 4, 5);
        lockRegionBtn.FontSize = 11.5;
        Grid.SetColumn(lockRegionBtn, 0);

        var previewBtn = UiHelpers.Button("预览", c.PreviewRegion, "GhostButton", "在屏幕上闪现当前锁定区域边框");
        previewBtn.Padding = new Thickness(4, 5, 4, 5);
        previewBtn.FontSize = 11.5;
        Grid.SetColumn(previewBtn, 2);

        var batchBtn = UiHelpers.AsyncButton("批量识图", c.BrowseImportAsync, c, "GhostButton", "选择多张历史截图按采集时间批量识图并合并");
        batchBtn.Padding = new Thickness(4, 5, 4, 5);
        batchBtn.FontSize = 11.5;
        Grid.SetColumn(batchBtn, 4);

        capTools.Children.Add(lockRegionBtn);
        capTools.Children.Add(previewBtn);
        capTools.Children.Add(batchBtn);
        capStack.Children.Add(capTools);

        // Cloud Auth status link
        var authRow = new Button
        {
            Style = UiHelpers.FindStyle("GhostButton"),
            Padding = new Thickness(6, 4, 6, 4),
            HorizontalContentAlignment = HorizontalAlignment.Left,
            ToolTip = "点击前往设置中心配置模型接口与云端传输授权"
        };
        authRow.Click += (_, _) => c.Settings();
        var authPanel = new StackPanel { Orientation = Orientation.Horizontal };
        visionDot = new Ellipse { Width = 6, Height = 6, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };
        visionAuthText = new TextBlock { FontSize = 11, TextWrapping = TextWrapping.NoWrap, VerticalAlignment = VerticalAlignment.Center };
        authPanel.Children.Add(visionDot);
        authPanel.Children.Add(visionAuthText);
        authRow.Content = authPanel;
        capStack.Children.Add(authRow);

        // 3. Live Toggle Switches Card
        var togglesCard = new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(10, 9, 10, 9),
            Margin = new Thickness(0, 0, 0, 12)
        }.BindBg("BgSurface").BindBorder("BorderSubtle");
        DockPanel.SetDock(togglesCard, Dock.Top);
        railDock.Children.Add(togglesCard);

        var toggleStack = new StackPanel();
        togglesCard.Child = toggleStack;

        var watchLabel = new StackPanel();
        watchTitle = UiHelpers.Text("自动监听剪贴板", 12.5, "InkPrimary");
        watchTitle.TextWrapping = TextWrapping.Wrap;
        watchHint = UiHelpers.Text("", 10, "InkMuted");
        watchHint.TextWrapping = TextWrapping.Wrap;
        watchLabel.Children.Add(watchTitle);
        watchLabel.Children.Add(watchHint);
        watchLabel.ToolTip = "自动监听时，按住 Shift 复制文字，采集为「对方」；与自动监听共用前台限制。普通复制仍为未标注。";
        watchToggle = new CheckBox { Content = watchLabel, Style = UiHelpers.FindStyle("ToggleSwitchCheckBox"), Margin = new Thickness(0, 0, 0, 9) };
        watchToggle.Checked += (_, _) => { if (!sync) c.SetWatch(true); };
        watchToggle.Unchecked += (_, _) => { if (!sync) c.SetWatch(false); };
        toggleStack.Children.Add(watchToggle);

        var autoOcrLabel = new StackPanel();
        var autoOcrTop = new StackPanel { Orientation = Orientation.Horizontal };
        autoOcrTop.Children.Add(UiHelpers.Text("F9 联动识图", 12.5, "InkPrimary"));
        autoOcrTop.Children.Add(UiHelpers.PillBadge("外发", "AccentAmberDim", "AccentAmber", new Thickness(6, 0, 0, 0)));
        autoOcrLabel.Children.Add(autoOcrTop);
        autoOcrLabel.Children.Add(UiHelpers.Text("开启后按截图键将自动上传识图", 10, "InkMuted"));
        autoOcrToggle = new CheckBox { Content = autoOcrLabel, Style = UiHelpers.FindStyle("AmberToggleSwitch") };
        autoOcrToggle.Checked += (_, _) => { if (!sync) c.SetAutoOcr(true); };
        autoOcrToggle.Unchecked += (_, _) => { if (!sync) c.SetAutoOcr(false); };
        toggleStack.Children.Add(autoOcrToggle);

        // 4. Rail Footer Quick Links
        var railFooter = new Border
        {
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(0, 9, 0, 0),
            Margin = new Thickness(0, 8, 0, 0)
        }.BindBorder("BorderSubtle");
        DockPanel.SetDock(railFooter, Dock.Bottom);
        railDock.Children.Add(railFooter);

        var footerLinks = new Grid();
        footerLinks.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        footerLinks.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4) });
        footerLinks.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var openDirBtn = UiHelpers.Button(UiHelpers.IconLabel("IconFolder", "截图目录", 12.5, "InkSecondary"), c.OpenScreenshotDir, "GhostButton", "在资源管理器打开截图保存目录");
        openDirBtn.Padding = new Thickness(6, 6, 6, 6);
        Grid.SetColumn(openDirBtn, 0);

        var dockQuickBtn = UiHelpers.Button(UiHelpers.IconLabel("IconDock", "窄浮窗", 12.5, "AccentSky"), c.ShowDock, "GhostButton", "切换至游戏伴侣窄浮窗（支持穿透锁定）");
        dockQuickBtn.Padding = new Thickness(6, 6, 6, 6);
        Grid.SetColumn(dockQuickBtn, 2);

        footerLinks.Children.Add(openDirBtn);
        footerLinks.Children.Add(dockQuickBtn);
        railFooter.Child = footerLinks;

        // 5. Session List Section
        var sessionDock = new DockPanel();
        railDock.Children.Add(sessionDock);

        var sessionHeader = new DockPanel { Margin = new Thickness(2, 0, 0, 6) };
        DockPanel.SetDock(sessionHeader, Dock.Top);
        var newSessionBtn = UiHelpers.AsyncButton(UiHelpers.IconLabel("IconPlus", "新建", 11, "AccentSky"), c.NewAsync, c, "GhostButton", "创建新的聊天记录会话");
        newSessionBtn.Padding = new Thickness(7, 3, 7, 3);
        newSessionBtn.FontSize = 11.5;
        DockPanel.SetDock(newSessionBtn, Dock.Right);
        sessionHeader.Children.Add(newSessionBtn);
        deleteSessionBtn = UiHelpers.AsyncButton((object)"删除", async () =>
        {
            if (sessionList?.SelectedItem is SessionInfo selected) await c.DeleteSessionAsync(selected);
        }, c, "DangerMicroButton", "删除选中的会话及聊天记录（不会删除截图原图）");
        deleteSessionBtn.Name = "DeleteSessionButton";
        deleteSessionBtn.Padding = new Thickness(7, 3, 7, 3);
        deleteSessionBtn.FontSize = 11.5;
        DockPanel.SetDock(deleteSessionBtn, Dock.Right);
        sessionHeader.Children.Add(deleteSessionBtn);
        sessionHeader.Children.Add(UiHelpers.Text("会话记录", 11.5, "InkMuted", FontWeights.SemiBold));
        sessionDock.Children.Add(sessionHeader);

        sessionList = new ListBox
        {
            Style = UiHelpers.FindStyle("SkyListBox"),
            ItemContainerStyle = UiHelpers.FindStyle("SessionRailItem"),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            ItemTemplate = BuildSessionItemTemplate()
        };
        sessionList.SelectionChanged += async (_, _) =>
        {
            if (!sync && sessionList.SelectedItem is SessionInfo si)
                await c.SwitchAsync(si.Id);
        };
        sessionDock.Children.Add(sessionList);

        // ═══════════════════════════════════════════════════════════════════
        // RIGHT STAGE
        // ═══════════════════════════════════════════════════════════════════
        var stageDock = new DockPanel();
        stageDock.SetResourceReference(Panel.BackgroundProperty, "BgCanvas");
        Grid.SetColumn(stageDock, 1);
        layout.Children.Add(stageDock);

        // 1. Stage Header
        var headerBorder = new Border
        {
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(18, 11, 16, 11)
        }.BindBg("BgCanvas").BindBorder("BorderSubtle");
        DockPanel.SetDock(headerBorder, Dock.Top);
        stageDock.Children.Add(headerBorder);

        var headerGrid = new Grid();
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        headerBorder.Child = headerGrid;

        var headerRight = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
        Grid.SetColumn(headerRight, 1);

        queuePill = new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(8, 3, 4, 3),
            Margin = new Thickness(0, 0, 8, 0),
            Visibility = Visibility.Collapsed
        }.BindBg("AccentSkyDim").BindBorder("AccentSkyBorder");
        var qPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        queueText = new TextBlock { FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) }.BindFg("AccentSky");
        var cancelQueueBtn = UiHelpers.Button("取消", c.CancelVision, "DangerMicroButton", "取消全部待处理识图任务");
        cancelQueueBtn.Padding = new Thickness(6, 2, 6, 2);
        qPanel.Children.Add(queueText);
        qPanel.Children.Add(cancelQueueBtn);
        queuePill.Child = qPanel;
        headerRight.Children.Add(queuePill);

        var copyAllBtn = UiHelpers.AsyncButton(UiHelpers.IconLabel("IconCopy", "复制全部", 12.5, "InkSecondary"), () => c.CopyEntriesAsync(), c, "SecondaryButton", "将当前会话已完成的展开记录复制到剪贴板");
        copyAllBtn.Padding = new Thickness(10, 5.5, 10, 5.5);
        copyAllBtn.Margin = new Thickness(0, 0, 6, 0);

        var exportTxtBtn = UiHelpers.AsyncButton("TXT", () => c.ExportAsync(false), c, "GhostButton", "导出为纯净时间戳文本 (.txt)");
        exportTxtBtn.Padding = new Thickness(9, 5.5, 9, 5.5);
        exportTxtBtn.Margin = new Thickness(0, 0, 2, 0);

        var exportMdBtn = UiHelpers.AsyncButton("MD", () => c.ExportAsync(true), c, "GhostButton", "导出为结构化 Markdown 文档 (.md)");
        exportMdBtn.Padding = new Thickness(9, 5.5, 9, 5.5);

        headerRight.Children.Add(copyAllBtn);
        headerRight.Children.Add(exportTxtBtn);
        headerRight.Children.Add(exportMdBtn);
        headerGrid.Children.Add(headerRight);

        var headerLeft = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(headerLeft, 0);
        var titleLine = new Grid();
        titleLine.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        titleLine.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        sessionTitle = UiHelpers.Text("当前会话", 14.5, "InkPrimary", FontWeights.SemiBold);
        sessionTitle.TextTrimming = TextTrimming.CharacterEllipsis;
        sessionTitle.TextWrapping = TextWrapping.NoWrap;
        Grid.SetColumn(sessionTitle, 0);
        titleLine.Children.Add(sessionTitle);
        var summaryPill = new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(8, 2, 8, 2),
            Margin = new Thickness(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center
        }.BindBg("BgSurface").BindBorder("BorderSubtle");
        summaryText = new TextBlock { FontSize = 11, TextWrapping = TextWrapping.NoWrap }.BindFg("InkSecondary");
        summaryPill.Child = summaryText;
        Grid.SetColumn(summaryPill, 1);
        titleLine.Children.Add(summaryPill);
        headerLeft.Children.Add(titleLine);

        var subtitleTb = new TextBlock
        {
            Text = "外部只读 · 时间均为采集时刻 · 双击正文可内联编辑 · 支持拖入截图批量识图",
            FontSize = 11,
            Margin = new Thickness(0, 2, 0, 0),
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = TextWrapping.NoWrap
        }.BindFg("InkMuted");
        headerLeft.Children.Add(subtitleTb);
        headerGrid.Children.Add(headerLeft);

        // 2. Bottom Status Strip
        var statusBar = new Border
        {
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(16, 6, 16, 6)
        }.BindBg("BgRail").BindBorder("BorderSubtle");
        DockPanel.SetDock(statusBar, Dock.Bottom);
        stageDock.Children.Add(statusBar);

        var statusDock = new DockPanel();
        statusBar.Child = statusDock;

        var statusRight = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(statusRight, Dock.Right);
        saveDot = new Ellipse { Width = 6.5, Height = 6.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };
        saveStatusText = new TextBlock { FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.NoWrap };
        retrySaveBtn = UiHelpers.AsyncButton("重试保存", async () => { await c.RetrySaveAsync(); }, c, "DangerMicroButton", "重新尝试将当前会话写入磁盘");
        retrySaveBtn.Margin = new Thickness(6, 0, 0, 0);
        retrySaveBtn.Visibility = Visibility.Collapsed;
        statusRight.Children.Add(saveDot);
        statusRight.Children.Add(saveStatusText);
        statusRight.Children.Add(retrySaveBtn);
        statusDock.Children.Add(statusRight);

        var statusLeft = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        hotkeyDot = new Ellipse { Width = 6.5, Height = 6.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };
        hotkeyText = new TextBlock { FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.NoWrap, Margin = new Thickness(0, 0, 14, 0) }.BindFg("InkSecondary");
        watchDot = new Ellipse { Width = 6.5, Height = 6.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };
        watchStatusText = new TextBlock { FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.NoWrap };
        statusLeft.Children.Add(hotkeyDot);
        statusLeft.Children.Add(hotkeyText);
        statusLeft.Children.Add(watchDot);
        statusLeft.Children.Add(watchStatusText);
        statusDock.Children.Add(statusLeft);

        // 3. Bottom Composer Card
        var composerHost = new Border { Padding = new Thickness(14, 8, 14, 10) }.BindBg("BgCanvas");
        DockPanel.SetDock(composerHost, Dock.Bottom);
        stageDock.Children.Add(composerHost);

        var composerCard = new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(10, 6, 8, 6)
        }.BindBg("BgInput").BindBorder("BorderDefault");
        composerHost.Child = composerCard;

        var composerGrid = new Grid();
        composerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        composerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        composerCard.Child = composerGrid;

        var inputOverlayGrid = new Grid();
        var input = new TextBox
        {
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            MinHeight = 36,
            MaxHeight = 112,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(2, 4, 8, 4),
            VerticalContentAlignment = VerticalAlignment.Top,
            ToolTip = "手动补录聊天内容；Enter 提交，Shift+Enter 换行"
        };
        var placeholder = new TextBlock
        {
            Text = "手动补录聊天记录…（Enter 追加，Shift+Enter 换行）",
            FontSize = 12.5,
            Margin = new Thickness(5, 6, 8, 4),
            IsHitTestVisible = false,
            VerticalAlignment = VerticalAlignment.Top
        }.BindFg("InkMuted");
        input.TextChanged += (_, _) => placeholder.Visibility = string.IsNullOrEmpty(input.Text) ? Visibility.Visible : Visibility.Collapsed;
        input.GotKeyboardFocus += (_, _) => composerCard.BindBorder("BorderAccent");
        input.LostKeyboardFocus += (_, _) => composerCard.BindBorder("BorderDefault");

        async Task Submit()
        {
            var t = input.Text;
            if (string.IsNullOrWhiteSpace(t)) return;
            input.Clear();
            await c.ManualAsync(t);
        }

        input.PreviewKeyDown += async (_, e) =>
        {
            if (e.Key == Key.Enter && !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
            {
                e.Handled = true;
                await Submit();
            }
        };

        inputOverlayGrid.Children.Add(placeholder);
        inputOverlayGrid.Children.Add(input);
        Grid.SetColumn(inputOverlayGrid, 0);
        composerGrid.Children.Add(inputOverlayGrid);

        var sendBtn = UiHelpers.AsyncButton(UiHelpers.IconLabel("IconSend", "追加", 12, "InkOnPrimary"), Submit, c, "PrimaryButton", "追加手动记录到时间轴 (Enter)");
        sendBtn.VerticalAlignment = VerticalAlignment.Bottom;
        sendBtn.Padding = new Thickness(12, 6.5, 12, 6.5);
        sendBtn.Margin = new Thickness(4, 2, 0, 2);
        Grid.SetColumn(sendBtn, 1);
        composerGrid.Children.Add(sendBtn);

        // 4. Timeline Stage + Empty State
        var timelineHost = new Grid();
        stageDock.Children.Add(timelineHost);

        var timeline = new TimelineList(c) { Name="WorkbenchTimeline", Padding = new Thickness(0, 6, 0, 8) };
        timelineHost.Children.Add(timeline);

        var speakerTools=new SpeakerBatchBar(c,timeline);
        DockPanel.SetDock(speakerTools,Dock.Top);
        stageDock.Children.Insert(1,speakerTools);

        emptyState = BuildEmptyState();
        timelineHost.Children.Add(emptyState);
        filterEmptyState=new TextBlock
        {
            Name="SpeakerFilterEmptyState",Text="当前筛选条件下没有匹配记录。",FontSize=13,
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
            Margin=new Thickness(16),TextWrapping=TextWrapping.Wrap,IsHitTestVisible=false,Visibility=Visibility.Collapsed
        }.BindFg("InkMuted");
        timelineHost.Children.Add(filterEmptyState);

        // 5. Drag-and-Drop Overlay
        dropOverlay = new Border
        {
            BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(12),
            Margin = new Thickness(16),
            Visibility = Visibility.Collapsed,
            IsHitTestVisible = false,
            Child = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    UiHelpers.Icon("IconBatch", 32, "AccentSky"),
                    new TextBlock { Text = "松开即可导入批量识图", FontSize = 17, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 12, 0, 4) }.BindFg("AccentSky"),
                    new TextBlock { Text = "按文件名采集时间排序合并 · 重复文件自动幂等跳过", FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center }.BindFg("InkSecondary")
                }
            }
        }.BindBg("BgDropOverlay").BindBorder("AccentSky");
        outerGrid.Children.Add(dropOverlay);

        c.View.PropertyChanged += (_, _) => Refresh();
        c.StatusChanged += Refresh;
        UiHelpers.ThemeChanged += UpdateThemeButton;
        Refresh();

        DragEnter += (_, e) =>
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                dropOverlay.Visibility = Visibility.Visible;
                e.Effects = DragDropEffects.Copy;
            }
            else e.Effects = DragDropEffects.None;
            e.Handled = true;
        };
        DragOver += (_, e) =>
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        };
        DragLeave += (_, _) => dropOverlay.Visibility = Visibility.Collapsed;
        Drop += async (_, e) =>
        {
            dropOverlay.Visibility = Visibility.Collapsed;
            if (e.Data.GetData(DataFormats.FileDrop) is string[] paths) await c.ImportAsync(paths);
        };

        // WindowCloseMenu owns the native title-bar close and Alt+F4 paths.
        Closed += (_, _) => UiHelpers.ThemeChanged -= UpdateThemeButton;

        UiHelpers.CopyGateway(this, c);
    }

    private void UpdateThemeButton()
    {
        bool dark = UiHelpers.IsDarkTheme;
        themeBtn.Content = UiHelpers.Icon(dark ? "IconSun" : "IconMoon", 13.5, "InkSecondary");
        themeBtn.ToolTip = dark ? "当前深色主题 · 点击切换浅色" : "当前浅色主题 · 点击切换深色";
    }

    private RadioButton MakeModeSegment(string text, CaptureMode targetMode)
    {
        var rb = new RadioButton
        {
            Content = text,
            GroupName = "CaptureModeGroup",
            Style = UiHelpers.FindStyle("SegmentRadioButton")
        };
        rb.Checked += (_, _) =>
        {
            if (!sync) c.SetMode(targetMode);
        };
        return rb;
    }

    private Border BuildEmptyState()
    {
        var panel = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MaxWidth = 420
        };
        var badge = new Border
        {
            Width = 48,
            Height = 48,
            CornerRadius = new CornerRadius(14),
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 14),
            Child = UiHelpers.Icon("IconStar", 22, "AccentSky", 0, fill: true)
        }.BindBg("AccentSkyDim").BindBorder("AccentSkyBorder");
        panel.Children.Add(badge);
        panel.Children.Add(new TextBlock
        {
            Text = "准备就绪 · 等待第一条光遇对话",
            FontSize = 15,
            FontWeight = FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 6)
        }.BindFg("InkPrimary"));
        panel.Children.Add(new TextBlock
        {
            Text = "在无边框《光遇》或投屏窗口中按下热键即可静默记录，也可以直接拖入历史截图进行批量识图。",
            FontSize = 12,
            TextAlignment = TextAlignment.Center,
            Margin = new Thickness(0, 0, 0, 16)
        }.BindFg("InkMuted"));

        emptyHints = new WrapPanel { Name = "EmptySessionHotkeyHints", HorizontalAlignment = HorizontalAlignment.Center };
        UpdateEmptyHints();
        panel.Children.Add(emptyHints);

        return new Border
        {
            Background = Brushes.Transparent,
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed,
            Child = panel
        };
    }

    private void UpdateEmptyHints()
    {
        if (emptyHints == null) return;
        var keys = c.Config.Hotkeys;
        var signature = string.Join("\n", keys.Values());
        if (signature == emptyHintSignature) return;
        emptyHintSignature = signature;
        emptyHints.Children.Clear();
        emptyHints.Children.Add(MakeHintChip(keys.ToggleClipboardWatch, "自动监听"));
        emptyHints.Children.Add(MakeHintChip(keys.ClipboardCapture, "录剪贴板"));
        emptyHints.Children.Add(MakeHintChip(keys.ScreenshotOnly, "静默截图"));
        emptyHints.Children.Add(MakeHintChip(keys.ScreenshotAndOcr, "截图识图"));
        emptyHints.Children.Add(MakeHintChip(keys.ToggleFloatingClickThrough, "浮窗穿透"));
    }

    private static Border MakeHintChip(string key, string label)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        sp.Children.Add(UiHelpers.KeyCap(key, new Thickness(0, 0, 6, 0)));
        sp.Children.Add(new TextBlock { Text = label, FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center }.BindFg("InkSecondary"));
        return new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(8, 5, 10, 5),
            Margin = new Thickness(4),
            Child = sp
        }.BindBg("BgSurface").BindBorder("BorderSubtle");
    }

    private static DataTemplate BuildSessionItemTemplate() =>
        (DataTemplate)System.Windows.Markup.XamlReader.Parse("""
<DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
  <DockPanel>
    <Border DockPanel.Dock="Right" Background="{DynamicResource BgBadgeNeutral}" CornerRadius="8" Padding="6,1.5" VerticalAlignment="Center" Margin="6,0,0,0">
      <TextBlock Text="{Binding Count, StringFormat={}{0} 条}" FontSize="10.5" Foreground="{DynamicResource InkSecondary}" TextWrapping="NoWrap"/>
    </Border>
    <StackPanel VerticalAlignment="Center">
      <TextBlock Text="{Binding CreatedAt.LocalDateTime, StringFormat=MM-dd HH:mm}" FontSize="12.5" FontWeight="Medium" Foreground="{DynamicResource InkPrimary}" TextWrapping="NoWrap"/>
      <TextBlock Text="{Binding CreatedAt.LocalDateTime, StringFormat=yyyy 年}" FontSize="10" Foreground="{DynamicResource InkMuted}" TextWrapping="NoWrap"/>
    </StackPanel>
  </DockPanel>
</DataTemplate>
""");

    private void Refresh()
    {
        sync = true;
        try
        {
            UpdateThemeButton();
            UpdateEmptyHints();
            if (Content is UIElement content) content.IsEnabled = !c.SessionDeleting&&!c.ExitInProgress;

            modeFull.IsChecked = c.Config.Capture.Mode == CaptureMode.FullScreen;
            modeLocked.IsChecked = c.Config.Capture.Mode == CaptureMode.LockedRegion;
            modeFree.IsChecked = c.Config.Capture.Mode == CaptureMode.FreeSelect;

            watchToggle.IsChecked = c.Config.Clipboard.AutoWatchEnabled;
            watchTitle.Text = $"自动监听剪贴板 {c.Config.Hotkeys.ToggleClipboardWatch}";
            watchHint.Text = $"启动默认暂停 · 也可按 {c.Config.Hotkeys.ClipboardCapture} 手动录";
            autoOcrToggle.IsChecked = c.Config.Capture.AutoOcrOnScreenshot;

            shotKeyBadge.Text = c.Config.Hotkeys.ScreenshotOnly;
            ocrKeyBadge.Text = c.Config.Hotkeys.ScreenshotAndOcr;

            if (c.VisionReady)
            {
                visionDot.BindFill("AccentMint");
                visionAuthText.Text = "云端识图已授权 · 去配置";
                visionAuthText.BindFg("AccentMint");
            }
            else
            {
                visionDot.BindFill("AccentAmber");
                visionAuthText.Text = "识图未授权（仅存图）· 去配置";
                visionAuthText.BindFg("AccentAmber");
            }

            if (!ReferenceEquals(sessionList.ItemsSource, c.View.Sessions))
                sessionList.ItemsSource = c.View.Sessions;
            var activeSession = c.View.Sessions.FirstOrDefault(x => x.Id == c.View.SessionId);
            if (!Equals(sessionList.SelectedItem, activeSession))
                sessionList.SelectedItem = activeSession;
            deleteSessionBtn.IsEnabled = activeSession != null && !c.SessionDeleting;

            sessionTitle.Text = c.View.ActiveSessionTitle;
            summaryText.Text = c.View.Summary;
            emptyState.Visibility = c.View.IsEmpty&&!c.View.FilterActive ? Visibility.Visible : Visibility.Collapsed;
            filterEmptyState.Visibility = c.View.FilterActive&&c.View.WorkbenchIsEmpty ? Visibility.Visible : Visibility.Collapsed;

            int q = c.VisionQueueCount;
            queuePill.Visibility = q > 0 ? Visibility.Visible : Visibility.Collapsed;
            queueText.Text = $"识图中 · 队列 {q}";

            bool hkIssue = c.HotkeyStatus.Contains("冲突") || c.HotkeyStatus.Contains("失败") || c.HotkeyStatus.Contains("未注册");
            hotkeyDot.BindFill(hkIssue ? "AccentAmber" : "AccentMint");
            hotkeyText.Text = c.HotkeyStatus;

            bool watching = c.Config.Clipboard.AutoWatchEnabled;
            watchDot.BindFill(watching ? "AccentMint" : "InkMuted");
            watchStatusText.Text = watching
                ? (c.Config.Clipboard.RestrictToForegroundProcesses ? "剪贴板监听中（限前台白名单）" : "剪贴板监听中（全局）")
                : "剪贴板监听已暂停";
            watchStatusText.BindFg(watching ? "AccentMint" : "InkMuted");

            saveStatusText.Text = c.View.SaveStatus;
            if (c.View.IsSaveFailed)
            {
                saveDot.BindFill("AccentRose");
                saveStatusText.BindFg("AccentRose");
                retrySaveBtn.Visibility = Visibility.Visible;
            }
            else if (c.View.IsSaving)
            {
                saveDot.BindFill("AccentSky");
                saveStatusText.BindFg("AccentSky");
                retrySaveBtn.Visibility = Visibility.Collapsed;
            }
            else
            {
                saveDot.BindFill("AccentMint");
                saveStatusText.BindFg("InkSecondary");
                retrySaveBtn.Visibility = Visibility.Collapsed;
            }
        }
        finally { sync = false; }
    }
}
