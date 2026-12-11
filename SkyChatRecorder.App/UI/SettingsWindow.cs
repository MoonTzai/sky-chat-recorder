using SkyChatRecorder.Core.Models;
using SkyChatRecorder.Core.Services;
using SkyChatRecorder.Core.Native;
using Drawing = System.Drawing;
using System.Drawing.Imaging;

namespace SkyChatRecorder.UI;

public sealed class SettingsWindow : Window
{
    private readonly AppController c;
    private readonly AppConfig next;
    private readonly TextBlock result = new() { FontSize = 12, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
    private readonly Dictionary<string, TextBox> keys = new();
    private readonly TextBox shots, exports, processes, url, model, timeout, retries, concurrency;
    private readonly PasswordBox key = new() { Name = "VisionApiKey" };
    private readonly CheckBox auth, restrict, watch, linked, activate, jpeg, tags;
    private readonly RadioButton themeLight, themeDark;
    private readonly ComboBox monitor = new();
    private readonly Slider opacity;
    private readonly TextBlock opacityPct;
    private readonly ComboBox providerPicker = new() { Name = "VisionProviderPicker" }, modelPresets = new() { Name = "VisionModelPresets" };
    private readonly TextBlock providerHint = new() { FontSize = 11, TextWrapping = TextWrapping.Wrap };
    private readonly TextBox outputBudget = new() { Name = "VisionOutputBudget" };
    private string activeProviderId = "custom", boundUrl = "";
    private bool changingConnection;
    private CancellationTokenSource? testCts;
    private readonly Border authCard;
    private readonly List<string?> monitorNames = new() { null };
    private readonly List<UIElement> pages = new();
    private readonly string previousTheme;
    private bool saved;

    public SettingsWindow(AppController controller)
    {
        c = controller;
        next = c.CopyConfig();
        activeProviderId = VisionProviderPresets.ResolveProvider(next.Llm.ProviderId,next.Llm.BaseUrl);
        boundUrl = next.Llm.BaseUrl;
        if(activeProviderId=="custom")next.Llm.LastCustomBaseUrl=boundUrl;
        previousTheme = UiHelpers.NormalizeTheme(next.Ui.Theme);

        Title = "Sky Chat Recorder · 设置中心";
        Width = 780;
        Height = 620;
        MinWidth = 600;
        MinHeight = 460;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        UiHelpers.ApplyWindowTheme(this);

        var root = new DockPanel();
        Content = root;

        // ═══════════════════════════════════════════════════════════════════
        // BOTTOM ACTION BAR
        // ═══════════════════════════════════════════════════════════════════
        var footer = new Border
        {
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(18, 11, 18, 11)
        }.BindBg("BgRail").BindBorder("BorderSubtle");
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);

        var footerDock = new DockPanel();
        footer.Child = footerDock;

        var actionBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(actionBtns, Dock.Right);
        var cancelBtn = UiHelpers.Button("取消", Close, "SecondaryButton");
        cancelBtn.Padding = new Thickness(16, 7, 16, 7);
        cancelBtn.Margin = new Thickness(0, 0, 8, 0);
        var saveBtn = UiHelpers.Button("保存设置", Save, "PrimaryButton");
        saveBtn.Padding = new Thickness(18, 7, 18, 7);
        actionBtns.Children.Add(cancelBtn);
        actionBtns.Children.Add(saveBtn);
        footerDock.Children.Add(actionBtns);

        result.BindFg("AccentSky");
        result.Margin = new Thickness(0, 0, 14, 0);
        footerDock.Children.Add(result);

        // ═══════════════════════════════════════════════════════════════════
        // BODY: LEFT CATEGORY RAIL + RIGHT CONTENT STAGE
        // ═══════════════════════════════════════════════════════════════════
        var body = new Grid();
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(182) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        root.Children.Add(body);

        var navBorder = new Border
        {
            BorderThickness = new Thickness(0, 0, 1, 0),
            Padding = new Thickness(10, 16, 10, 12)
        }.BindBg("BgRail").BindBorder("BorderSubtle");
        Grid.SetColumn(navBorder, 0);
        body.Children.Add(navBorder);

        var navStack = new StackPanel();
        navBorder.Child = navStack;

        var navTitle = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 0, 14) };
        var navStar = UiHelpers.Icon("IconSliders", 14, "AccentSky");
        navStar.Margin = new Thickness(0, 0, 8, 0);
        navTitle.Children.Add(navStar);
        navTitle.Children.Add(UiHelpers.Text("设置中心", 14.5, "InkPrimary", FontWeights.SemiBold));
        navStack.Children.Add(navTitle);

        var pageScroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Padding = new Thickness(24, 18, 24, 20)
        };
        var pageHost = new Grid();
        pageScroll.Content = pageHost;
        Grid.SetColumn(pageScroll, 1);
        body.Children.Add(pageScroll);

        // ───────────────────────────────────────────────────────────────────
        // PAGE 0: 全局热键
        // ───────────────────────────────────────────────────────────────────
        var pHotkeys = MakePage("全局热键", "点击输入框直接按下目标键或组合键即可录制；热键冲突时自动回滚原有可用绑定。");
        var hkGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        hkGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        hkGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        hkGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        hkGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        hkGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(10) });
        hkGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        hkGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(10) });
        hkGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var hkDefs = new[]
        {
            ("copy", "记录剪贴板文本", "手动将当前剪贴板写入时间轴", next.Hotkeys.ClipboardCapture, 0, 0),
            ("shot", "本地截图落盘", "按当前截图模式静默保存 PNG", next.Hotkeys.ScreenshotOnly, 0, 2),
            ("ocr", "截图并云端识图", "未授权时仅静默保存本地原图", next.Hotkeys.ScreenshotAndOcr, 2, 0),
            ("lock", "窄浮窗穿透切换", "锁定或解锁游戏跨进程穿透", next.Hotkeys.ToggleFloatingClickThrough, 2, 2),
            ("watch", "自动监听剪贴板", "开启或暂停监听，不抢游戏焦点", next.Hotkeys.ToggleClipboardWatch, 4, 0)
        };
        foreach (var (id, title, hint, val, r, col) in hkDefs)
        {
            var box = new TextBox
            {
                Text = val,
                FontFamily = (FontFamily)FindResource("MonoFont"),
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                Padding = new Thickness(10, 8, 10, 8)
            };
            box.SetResourceReference(Control.ForegroundProperty, "AccentSky");
            keys[id] = box;
            box.PreviewKeyDown += (_, e) =>
            {
                Key k = e.Key == Key.System ? e.SystemKey : e.Key;
                if (k is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift) { e.Handled = true; return; }
                if (k is Key.Tab or Key.Back or Key.Delete) return;
                string s = "";
                var m = Keyboard.Modifiers;
                if (m.HasFlag(ModifierKeys.Control)) s += "Ctrl+";
                if (m.HasFlag(ModifierKeys.Alt)) s += "Alt+";
                if (m.HasFlag(ModifierKeys.Shift)) s += "Shift+";
                s += k is >= Key.D0 and <= Key.D9 ? ((int)k - (int)Key.D0).ToString() : k.ToString();
                box.Text = s;
                e.Handled = true;
            };

            var card = Card(new StackPanel
            {
                Children =
                {
                    UiHelpers.Text(title, 13, "InkPrimary", FontWeights.SemiBold),
                    new TextBlock { Text = hint, FontSize = 11, Margin = new Thickness(0, 2, 0, 9) }.BindFg("InkMuted"),
                    box
                }
            });
            Grid.SetRow(card, r);
            Grid.SetColumn(card, col);
            hkGrid.Children.Add(card);
        }
        pHotkeys.Children.Add(hkGrid);
        pHotkeys.Children.Add(Callout("裸 F12 为 Windows 系统调试保留键且与 Steam 默认截图键冲突，已被禁止注册。本程序不默认要求管理员权限；若游戏或投屏软件以管理员身份运行导致热键无响应，可尝试以相同权限运行。"));

        // ───────────────────────────────────────────────────────────────────
        // PAGE 1: 截图与目录
        // ───────────────────────────────────────────────────────────────────
        var pCapture = MakePage("截图与目录", "管理本地 PNG 落盘路径、目标显示器、固定聊天框锁定区及框选交互。");

        var dirCard = new StackPanel();
        shots = DirectoryField(dirCard, "截图保存目录", next.Capture.ScreenshotDirectory);
        exports = DirectoryField(dirCard, "导出目录（TXT / MD）", next.Capture.ExportDirectory);
        pCapture.Children.Add(Card(dirCard, new Thickness(0, 0, 0, 12)));

        var monCard = new StackPanel();
        monCard.Children.Add(FieldLabel("全屏模式目标显示器"));
        monitor.Items.Add("自动跟随鼠标所在显示器");
        try
        {
            foreach (var m in ScreenCaptureService.Monitors())
            {
                monitor.Items.Add($"{m.DeviceName}  ·  {m.Bounds.Width} × {m.Bounds.Height} px");
                monitorNames.Add(m.DeviceName);
            }
        }
        catch { }
        if (next.Capture.TargetMonitorDeviceName != null && !monitorNames.Contains(next.Capture.TargetMonitorDeviceName))
        {
            monitor.Items.Add(next.Capture.TargetMonitorDeviceName + "（当前不可用）");
            monitorNames.Add(next.Capture.TargetMonitorDeviceName);
        }
        monitor.SelectedIndex = Math.Max(0, monitorNames.IndexOf(next.Capture.TargetMonitorDeviceName));
        monitor.Margin = new Thickness(0, 0, 0, 12);
        monCard.Children.Add(monitor);

        var regionRow = new DockPanel();
        var previewBtn = UiHelpers.Button("预览锁定区", c.PreviewRegion, "SecondaryButton");
        previewBtn.Padding = new Thickness(12, 6, 12, 6);
        DockPanel.SetDock(previewBtn, Dock.Right);
        regionRow.Children.Add(previewBtn);
        var regionInfo = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        regionInfo.Children.Add(UiHelpers.Text(
            next.Capture.LockedRegion == null
                ? "当前尚未设置锁定截图区域"
                : $"已锁定区域：{next.Capture.LockedRegion.Width} × {next.Capture.LockedRegion.Height} px",
            12.5, "InkPrimary", FontWeights.Medium));
        regionInfo.Children.Add(new TextBlock { Text = "可在标准工作台点击「框选锁定」重新拖拽设定", FontSize = 11, Margin = new Thickness(0, 2, 0, 0) }.BindFg("InkMuted"));
        regionRow.Children.Add(regionInfo);
        monCard.Children.Add(regionRow);
        pCapture.Children.Add(Card(monCard, new Thickness(0, 0, 0, 12)));

        var capOpts = new StackPanel();
        var linkedLabel = new StackPanel();
        var linkedHead = new StackPanel { Orientation = Orientation.Horizontal };
        linkedHead.Children.Add(UiHelpers.Text("F9 联动识图", 12.5, "InkPrimary", FontWeights.Medium));
        linkedHead.Children.Add(UiHelpers.PillBadge("会向模型外发截图", "AccentAmberDim", "AccentAmber", new Thickness(8, 0, 0, 0)));
        linkedLabel.Children.Add(linkedHead);
        linkedLabel.Children.Add(new TextBlock { Text = "关闭时 F9 仅保存本地 PNG；开启且模型已授权后将自动外发识图", FontSize = 11, Margin = new Thickness(0, 2, 0, 0) }.BindFg("InkMuted"));
        linked = new CheckBox { Content = linkedLabel, IsChecked = next.Capture.AutoOcrOnScreenshot, Style = UiHelpers.FindStyle("AmberToggleSwitch"), Margin = new Thickness(0, 0, 0, 12) };
        capOpts.Children.Add(linked);

        var escLabel = new StackPanel();
        escLabel.Children.Add(UiHelpers.Text("框选时允许短暂激活遮罩以支持 Esc 取消", 12.5, "InkPrimary", FontWeights.Medium));
        escLabel.Children.Add(new TextBlock { Text = "默认非激活（支持右键或再按热键取消，完全不抢游戏焦点）", FontSize = 11, Margin = new Thickness(0, 2, 0, 0) }.BindFg("InkMuted"));
        activate = new CheckBox { Content = escLabel, IsChecked = next.Capture.AllowOverlayActivateForEsc, Style = UiHelpers.FindStyle("ToggleSwitchCheckBox") };
        capOpts.Children.Add(activate);
        pCapture.Children.Add(Card(capOpts, new Thickness(0, 0, 0, 12)));

        pCapture.Children.Add(Callout("Windows HDR 开启状态下 GDI 截屏可能出现过曝或色偏；游戏需运行在无边框窗口或窗口化模式，不支持独占全屏。"));

        // ───────────────────────────────────────────────────────────────────
        // PAGE 2: 剪贴板与隐私
        // ───────────────────────────────────────────────────────────────────
        var pClip = MakePage("剪贴板与隐私", "自动监听默认每次启动时暂停，建议开启前台进程白名单以防误录其他软件内容。");

        var clipCard = new StackPanel();
        var watchDesc = new StackPanel();
        watchDesc.Children.Add(UiHelpers.Text("启用剪贴板自动监听", 12.5, "InkPrimary", FontWeights.Medium));
        watchDesc.Children.Add(new TextBlock { Text = "监听范围内复制文字自动入库；按住 Shift 复制可标注为「对方」，同样遵循前台限制。每次重启默认暂停", FontSize = 11, Margin = new Thickness(0, 2, 0, 0) }.BindFg("InkMuted"));
        watch = new CheckBox { Content = watchDesc, IsChecked = next.Clipboard.AutoWatchEnabled, Style = UiHelpers.FindStyle("ToggleSwitchCheckBox"), Margin = new Thickness(0, 0, 0, 12) };
        clipCard.Children.Add(watch);

        var restrictDesc = new StackPanel();
        restrictDesc.Children.Add(UiHelpers.Text("仅在指定游戏 / 投屏进程处于前台时录制", 12.5, "InkPrimary", FontWeights.Medium));
        restrictDesc.Children.Add(new TextBlock { Text = "切到浏览器、密码管理器或聊天软件时自动忽略剪贴板变化", FontSize = 11, Margin = new Thickness(0, 2, 0, 0) }.BindFg("InkMuted"));
        restrict = new CheckBox { Content = restrictDesc, IsChecked = next.Clipboard.RestrictToForegroundProcesses, Style = UiHelpers.FindStyle("ToggleSwitchCheckBox"), Margin = new Thickness(0, 0, 0, 12) };
        clipCard.Children.Add(restrict);

        clipCard.Children.Add(FieldLabel("允许的前台进程名（逗号分隔，不含 .exe）"));
        var procDock = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        processes = new TextBox { Text = string.Join(", ", next.Clipboard.AllowedProcessNames) };
        var pickProcBtn = UiHelpers.AsyncButton("3 秒后拾取前台进程", async () =>
        {
            SetResult("请在 3 秒内切换至《光遇》或投屏窗口…", "AccentSky");
            await Task.Delay(3000);
            string? name = Win32Interop.ForegroundProcess();
            if (name != null)
            {
                var list = SplitProcesses(processes.Text);
                if (!list.Contains(name, StringComparer.OrdinalIgnoreCase)) list.Add(name);
                processes.Text = string.Join(", ", list);
                SetResult($"已添加进程：{name}", "AccentMint");
            }
            else SetResult("未能识别当前前台进程名", "AccentAmber");
        }, c, "SecondaryButton");
        pickProcBtn.Padding = new Thickness(11, 7, 11, 7);
        pickProcBtn.Margin = new Thickness(8, 0, 0, 0);
        DockPanel.SetDock(pickProcBtn, Dock.Right);
        procDock.Children.Add(pickProcBtn);
        procDock.Children.Add(processes);
        clipCard.Children.Add(procDock);
        pClip.Children.Add(Card(clipCard, new Thickness(0, 0, 0, 12)));

        pClip.Children.Add(Callout("Windows 剪贴板监听面向系统剪贴板，前台进程白名单是降低误录的实用护栏而非严格来源证明。请仅记录你有权保存的对话，尊重其他玩家隐私。"));

        // ───────────────────────────────────────────────────────────────────
        // PAGE 3: 模型与授权
        // ───────────────────────────────────────────────────────────────────
        var pLlm = MakePage("多模态模型与云端授权", "选择 Coach API 供应商预设，或自定义兼容地址、模型与 API Key。每个连接的密钥独立加密保存。");

        var apiCard = new StackPanel();
        apiCard.Children.Add(FieldLabel("服务商预设"));
        providerPicker.ItemsSource=VisionProviderPresets.All;
        providerPicker.SelectedItem=VisionProviderPresets.Find(activeProviderId);
        providerPicker.Margin=new Thickness(0,0,0,5);
        apiCard.Children.Add(providerPicker);
        providerHint.Text=VisionProviderPresets.Find(activeProviderId).Hint;
        providerHint.Margin=new Thickness(0,0,0,10);providerHint.BindFg("InkMuted");
        apiCard.Children.Add(providerHint);
        apiCard.Children.Add(FieldLabel("Base URL（自定义接口可修改；HTTPS 或本机回环 HTTP）"));
        url = new TextBox { Name = "VisionBaseUrl", Text = next.Llm.BaseUrl, IsReadOnly=activeProviderId!="custom", Margin = new Thickness(0, 0, 0, 10) };
        apiCard.Children.Add(url);

        var row2 = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        row2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        row2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var modelCol = new StackPanel();
        modelCol.Children.Add(FieldLabel("模型名 (Model)"));
        model = new TextBox { Name = "VisionModelName", Text = next.Llm.ModelName };
        modelCol.Children.Add(model);
        Grid.SetColumn(modelCol, 0);

        var keyCol = new StackPanel();
        keyCol.Children.Add(FieldLabel("API Key（Windows DPAPI 加密存储）"));
        try { key.Password = ConfigService.Decrypt(next.Llm.ApiKeyEncrypted); }
        catch { SetResult("原 API Key 无法解密（可能更换了系统用户），请重新输入", "AccentAmber"); }
        keyCol.Children.Add(key);
        keyCol.Children.Add(new TextBlock{Text="自行填写；不会从 Coach 导入或共享密钥。",FontSize=10,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,0)}.BindFg("InkMuted"));
        Grid.SetColumn(keyCol, 2);

        row2.Children.Add(modelCol);
        row2.Children.Add(keyCol);
        apiCard.Children.Add(row2);
        apiCard.Children.Add(FieldLabel("视觉模型快捷选择（也可手填）"));
        modelPresets.ItemsSource=VisionProviderPresets.Find(activeProviderId).Models;
        modelPresets.Margin=new Thickness(0,0,0,10);
        modelPresets.IsEnabled=VisionProviderPresets.Find(activeProviderId).Models.Length>0;
        apiCard.Children.Add(modelPresets);
        apiCard.Children.Add(FieldLabel("最大输出 Token（留空使用服务商默认）"));
        outputBudget.Text=next.Llm.MaxOutputTokens?.ToString()??"";
        outputBudget.Margin=new Thickness(0,0,0,10);
        apiCard.Children.Add(outputBudget);

        var numGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        for (int i = 0; i < 5; i++)
            numGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = i % 2 == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(10) });

        timeout = AddMiniField(numGrid, 0, "单次超时 (5–300 秒)", next.Llm.TimeoutSeconds.ToString());
        retries = AddMiniField(numGrid, 2, "最大重试 (0–5 次)", next.Llm.MaxRetries.ToString());
        concurrency = AddMiniField(numGrid, 4, "并发数 (1–8)", next.Llm.MaxConcurrency.ToString());
        apiCard.Children.Add(numGrid);

        var jpegDesc = new StackPanel();
        jpegDesc.Children.Add(UiHelpers.Text("省流模式（发送 JPEG q=92）", 12.5, "InkPrimary", FontWeights.Medium));
        jpegDesc.Children.Add(new TextBlock { Text = "默认发送无损 PNG（长边上限 2048px）以保护日文浊音细节", FontSize = 11, Margin = new Thickness(0, 2, 0, 0) }.BindFg("InkMuted"));
        jpeg = new CheckBox { Content = jpegDesc, IsChecked = next.Llm.UseJpegForApi, Style = UiHelpers.FindStyle("ToggleSwitchCheckBox") };
        apiCard.Children.Add(jpeg);
        pLlm.Children.Add(Card(apiCard, new Thickness(0, 0, 0, 12)));

        // Prominent Cloud Authorization Card
        authCard = new Border
        {
            CornerRadius = new CornerRadius(10),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(14, 12, 14, 12),
            Margin = new Thickness(0, 0, 0, 12)
        };
        var authStack = new StackPanel();
        auth = new CheckBox
        {
            Name = "VisionCloudAuthorization",
            Content = new TextBlock
            {
                Text = "我确认允许向上述接口发送所选截图，并了解云端隐私与计费风险",
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap
            }.BindFg("InkPrimary"),
            IsChecked = VisionService.Authorized(next.Llm)
        };
        auth.Checked += (_, _) => UpdateAuthCardStyle();
        auth.Unchecked += (_, _) => UpdateAuthCardStyle();
        providerPicker.SelectionChanged += (_,_) =>
        {
            if(!changingConnection&&providerPicker.SelectedItem is VisionProviderPreset preset)SwitchProvider(preset);
        };
        modelPresets.SelectionChanged += (_,_) =>
        {
            if(!changingConnection&&modelPresets.SelectedItem is string chosen)model.Text=chosen;
        };
        url.TextChanged += (_,_) => OnConnectionUrlChanged();
        url.LostKeyboardFocus += (_,_) => BindCustomConnection();
        key.PasswordChanged += (_,_) =>
        {
            if(!changingConnection){auth.IsChecked=false;InvalidateConnectionTest();}
        };
        model.TextChanged += (_,_) => {if(!changingConnection)InvalidateConnectionTest();};
        outputBudget.TextChanged += (_,_) => {if(!changingConnection)InvalidateConnectionTest();};
        auth.Unchecked += (_,_) => InvalidateConnectionTest();
        authStack.Children.Add(auth);
        authStack.Children.Add(new TextBlock
        {
            Text = "切换供应商、地址或 Key 后需重新勾选确认。未授权时按 F10 仅保存本地截图。优先裁切聊天区域；预设模型仍需以实际账号权限及接口测试为准。",
            FontSize = 11,
            Margin = new Thickness(25, 6, 0, 10)
        }.BindFg("InkSecondary"));

        var testBtn = UiHelpers.AsyncButton(UiHelpers.IconLabel("IconSparkle", "测试接口连通性（发送空白测试图，可能计费）", 12.5, "AccentSky", fillIcon: true), TestAsync, c, "SecondaryButton");
        testBtn.HorizontalAlignment = HorizontalAlignment.Left;
        testBtn.Margin = new Thickness(25, 0, 0, 0);
        authStack.Children.Add(testBtn);
        authCard.Child = authStack;
        UpdateAuthCardStyle();
        pLlm.Children.Add(authCard);

        // ───────────────────────────────────────────────────────────────────
        // PAGE 4: 显示与行为（含浅色 / 深色主题切换）
        // ───────────────────────────────────────────────────────────────────
        var pUi = MakePage("显示与行为", "切换浅色/深色外观主题、导出格式、托盘驻留策略与窄浮窗透明度。");

        // Appearance Theme Card
        var themeCardStack = new StackPanel();
        themeCardStack.Children.Add(UiHelpers.Text("外观主题", 13, "InkPrimary", FontWeights.SemiBold));
        themeCardStack.Children.Add(new TextBlock { Text = "默认采用清澈柔和的晨光浅色主题；也可按场景随时切换为深色主题（即时生效）", FontSize = 11, Margin = new Thickness(0, 2, 0, 10) }.BindFg("InkMuted"));

        var themeSegTrack = new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(3)
        }.BindBg("BgControlTrack").BindBorder("BorderSubtle");
        var themeGrid = new Grid();
        themeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        themeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4) });
        themeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        themeLight = new RadioButton
        {
            GroupName = "AppThemeChoice",
            Style = UiHelpers.FindStyle("SegmentRadioButton"),
            Content = UiHelpers.IconLabel("IconSun", "浅色主题（默认）", 13, "AccentSky"),
            Padding = new Thickness(10, 8, 10, 8),
            IsChecked = previousTheme != "Dark"
        };
        themeDark = new RadioButton
        {
            GroupName = "AppThemeChoice",
            Style = UiHelpers.FindStyle("SegmentRadioButton"),
            Content = UiHelpers.IconLabel("IconMoon", "深色主题", 13, "AccentLavender"),
            Padding = new Thickness(10, 8, 10, 8),
            IsChecked = previousTheme == "Dark"
        };
        themeLight.Checked += (_, _) => UiHelpers.ApplyTheme("Light");
        themeDark.Checked += (_, _) => UiHelpers.ApplyTheme("Dark");

        Grid.SetColumn(themeLight, 0);
        Grid.SetColumn(themeDark, 2);
        themeGrid.Children.Add(themeLight);
        themeGrid.Children.Add(themeDark);
        themeSegTrack.Child = themeGrid;
        themeCardStack.Children.Add(themeSegTrack);
        pUi.Children.Add(Card(themeCardStack, new Thickness(0, 0, 0, 12)));

        var uiCard = new StackPanel();
        var tagDesc = new StackPanel();
        tagDesc.Children.Add(UiHelpers.Text("复制与导出时包含发言人标签", 12.5, "InkPrimary", FontWeights.Medium));
        tagDesc.Children.Add(new TextBlock { Text = "为已标注的条目附加 [我] / [对方] 前缀", FontSize = 11, Margin = new Thickness(0, 2, 0, 0) }.BindFg("InkMuted"));
        tags = new CheckBox { Content = tagDesc, IsChecked = next.Ui.ShowSpeakerTags, Style = UiHelpers.FindStyle("ToggleSwitchCheckBox"), Margin = new Thickness(0, 0, 0, 12) };
        uiCard.Children.Add(tags);

        var minDesc = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
        minDesc.Children.Add(UiHelpers.Text("关闭窗口时询问操作", 12.5, "InkPrimary", FontWeights.Medium));
        minDesc.Children.Add(new TextBlock { Text = "每次点击关闭可选择退出或最小化到托盘；托盘驻留时监听和热键继续可用。", FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) }.BindFg("InkMuted"));
        uiCard.Children.Add(minDesc);

        var opHead = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        opacityPct = new TextBlock
        {
            Text = $"{Math.Round(next.Ui.FloatingOpacity * 100)}%",
            FontFamily = (FontFamily)FindResource("MonoFont"),
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center
        }.BindFg("AccentSky");
        DockPanel.SetDock(opacityPct, Dock.Right);
        opHead.Children.Add(opacityPct);
        opHead.Children.Add(UiHelpers.Text("窄浮窗不透明度", 12.5, "InkPrimary", FontWeights.Medium));
        uiCard.Children.Add(opHead);

        opacity = new Slider { Minimum = 0.3, Maximum = 1.0, Value = next.Ui.FloatingOpacity, TickFrequency = 0.05 };
        opacity.ValueChanged += (_, _) => opacityPct.Text = $"{Math.Round(opacity.Value * 100)}%";
        uiCard.Children.Add(opacity);
        pUi.Children.Add(Card(uiCard, new Thickness(0, 0, 0, 12)));

        pUi.Children.Add(Callout("本地安全说明：API Key 使用 Windows DPAPI (CurrentUser) 加密存储，换机或切换系统账户需重新输入；聊天记录 JSON 与截图原图以本地文件形式保存，请妥善保管数据目录与导出文件。"));

        var navSpecs = new (string Icon, string Title, UIElement Page)[]
        {
            ("IconKeyboard", "全局热键", pHotkeys),
            ("IconCamera", "截图与目录", pCapture),
            ("IconShield", "剪贴板与隐私", pClip),
            ("IconSparkle", "模型与授权", pLlm),
            ("IconWindow", "显示与行为", pUi)
        };

        for (int i = 0; i < navSpecs.Length; i++)
        {
            int idx = i;
            pages.Add(navSpecs[i].Page);
            pageHost.Children.Add(navSpecs[i].Page);

            var navBtn = new RadioButton
            {
                GroupName = "SettingsCategory",
                Style = UiHelpers.FindStyle("SettingsNavButton"),
                Content = UiHelpers.IconLabel(navSpecs[i].Icon, navSpecs[i].Title, 13.5, "InkSecondary", fillIcon: navSpecs[i].Icon == "IconSparkle"),
                IsChecked = i == 0
            };
            navBtn.Checked += (_, _) => SelectPage(idx);
            navStack.Children.Add(navBtn);
        }
        SelectPage(0);

        Closed += (_, _) =>
        {
            InvalidateConnectionTest();
            if (!saved) UiHelpers.ApplyTheme(previousTheme);
        };

        UiHelpers.CopyGateway(this, c);
    }

    private void SelectPage(int index)
    {
        for (int i = 0; i < pages.Count; i++)
            pages[i].Visibility = i == index ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateAuthCardStyle()
    {
        bool ok = auth.IsChecked == true;
        authCard.BindBg(ok ? "AccentMintDim" : "AccentAmberDim");
        authCard.BindBorder(ok ? "AccentMintBorder" : "AccentAmberBorder");
    }

    private void SetResult(string text, string brushKey = "AccentSky")
    {
        result.Text = text;
        result.BindFg(brushKey);
    }

    private static StackPanel MakePage(string title, string subtitle)
    {
        var sp = new StackPanel();
        sp.Children.Add(UiHelpers.Text(title, 17, "InkPrimary", FontWeights.SemiBold));
        sp.Children.Add(new TextBlock
        {
            Text = subtitle,
            FontSize = 12,
            Margin = new Thickness(0, 3, 0, 16)
        }.BindFg("InkMuted"));
        return sp;
    }

    private static Border Card(UIElement child, Thickness? margin = null) =>
        new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14, 12, 14, 12),
            Margin = margin ?? new Thickness(0),
            Child = child
        }.BindBg("BgSurface").BindBorder("BorderSubtle");

    private static Border Callout(string text) =>
        new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 9, 12, 9),
            Child = new TextBlock { Text = text, FontSize = 11.5, LineHeight = 18 }.BindFg("InkSecondary")
        }.BindBg("BgSurface").BindBorder("BorderDefault");

    private static TextBlock FieldLabel(string text) =>
        new TextBlock
        {
            Text = text,
            FontSize = 11.5,
            FontWeight = FontWeights.Medium,
            Margin = new Thickness(0, 0, 0, 5)
        }.BindFg("InkSecondary");

    private static TextBox AddMiniField(Grid grid, int col, string label, string value)
    {
        var sp = new StackPanel();
        sp.Children.Add(FieldLabel(label));
        var box = new TextBox { Text = value };
        sp.Children.Add(box);
        Grid.SetColumn(sp, col);
        grid.Children.Add(sp);
        return box;
    }

    private static TextBox DirectoryField(Panel parent, string label, string value)
    {
        parent.Children.Add(FieldLabel(label));
        var bar = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        var t = new TextBox { Text = value };
        var b = UiHelpers.Button("浏览…", () =>
        {
            var dlg = new Microsoft.Win32.OpenFolderDialog { Title = label };
            if (Directory.Exists(t.Text)) dlg.InitialDirectory = t.Text;
            if (dlg.ShowDialog() == true) t.Text = dlg.FolderName;
        }, "SecondaryButton");
        b.Padding = new Thickness(12, 7, 12, 7);
        b.Margin = new Thickness(8, 0, 0, 0);
        DockPanel.SetDock(b, Dock.Right);
        bar.Children.Add(b);
        bar.Children.Add(t);
        parent.Children.Add(bar);
        return t;
    }

    private static List<string> SplitProcesses(string text) =>
        text.Split(new[] { ',', '，', ';', '；', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(x => Path.GetFileNameWithoutExtension(x))
            .Where(x => x.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    private void InvalidateConnectionTest(){testCts?.Cancel();}

    private void RememberBoundConnection()
    {
        if(string.IsNullOrWhiteSpace(boundUrl))return;
        int? budget=int.TryParse(outputBudget.Text,out int value)&&value>=1&&value<=1048576?value:null;
        VisionProviderPresets.Remember(next.Llm,activeProviderId,boundUrl,model.Text.Trim(),ConfigService.Encrypt(key.Password.Trim()),budget);
        if(activeProviderId=="custom"&&VisionProviderPresets.TryProfileId(activeProviderId,boundUrl)!=null)
            next.Llm.LastCustomBaseUrl=boundUrl;
    }

    private void LoadBoundConnection(VisionProviderPreset preset,string targetUrl)
    {
        var profile=VisionProviderPresets.GetSaved(next.Llm,preset.Id,targetUrl);
        boundUrl=targetUrl;
        model.Text=profile?.ModelName??preset.Models.FirstOrDefault()??"";
        outputBudget.Text=profile?.MaxOutputTokens?.ToString()??"";
        key.Password="";
        if(profile!=null)
        {
            try{key.Password=ConfigService.Decrypt(profile.ApiKeyEncrypted);}
            catch{SetResult("该连接的 API Key 无法解密，请重新输入。","AccentAmber");}
        }
    }

    private void SwitchProvider(VisionProviderPreset preset)
    {
        if(preset.Id==activeProviderId)return;
        InvalidateConnectionTest();
        try{BindCustomConnection();RememberBoundConnection();}
        catch{SetResult("当前密钥无法加密保存，请重新输入。","AccentAmber");}
        changingConnection=true;
        try
        {
            activeProviderId=preset.Id;
            var target=preset.Id=="custom"?next.Llm.LastCustomBaseUrl??"":preset.BaseUrl;
            url.IsReadOnly=preset.Id!="custom";
            url.Text=target;
            modelPresets.ItemsSource=preset.Models;
            modelPresets.SelectedIndex=-1;
            modelPresets.IsEnabled=preset.Models.Length>0;
            providerHint.Text=preset.Hint;
            LoadBoundConnection(preset,target);
            auth.IsChecked=false;
        }
        finally{changingConnection=false;UpdateAuthCardStyle();}
    }

    private void OnConnectionUrlChanged()
    {
        if(changingConnection)return;
        // A typed address must never inherit a key from the previous address.
        InvalidateConnectionTest();
        try{RememberBoundConnection();}
        catch{SetResult("当前密钥无法加密保存，请重新输入。","AccentAmber");}
        changingConnection=true;
        try{boundUrl="";key.Password="";outputBudget.Text="";auth.IsChecked=false;}
        finally{changingConnection=false;UpdateAuthCardStyle();}
    }

    private void BindCustomConnection()
    {
        if(changingConnection||activeProviderId!="custom"||!string.IsNullOrEmpty(boundUrl))return;
        if(VisionProviderPresets.TryProfileId("custom",url.Text)==null)return;
        changingConnection=true;
        try
        {
            // A saved key is restored only for this exact custom endpoint, never by model name.
            var profile=VisionProviderPresets.GetSaved(next.Llm,"custom",url.Text);
            if(profile!=null)
            {
                model.Text=profile.ModelName;
                if(string.IsNullOrEmpty(outputBudget.Text))outputBudget.Text=profile.MaxOutputTokens?.ToString()??"";
                if(string.IsNullOrEmpty(key.Password))try{key.Password=ConfigService.Decrypt(profile.ApiKeyEncrypted);}catch{SetResult("该自定义连接密钥无法解密。","AccentAmber");}
            }
            boundUrl=url.Text;
            next.Llm.LastCustomBaseUrl=boundUrl;
        }
        finally{changingConnection=false;}
    }

    private LlmConfig ReadLlm()
    {
        BindCustomConnection();
        var u = VisionProviderPresets.ValidateConnection(activeProviderId,url.Text);
        VisionService.Endpoint(u);
        if (string.IsNullOrWhiteSpace(model.Text)) throw new FormatException("模型名不能为空");
        if (!int.TryParse(timeout.Text, out int t) || t < 5 || t > 300 ||
            !int.TryParse(retries.Text, out int r) || r < 0 || r > 5 ||
            !int.TryParse(concurrency.Text, out int n) || n < 1 || n > 8)
            throw new FormatException("超时 5–300 秒、重试 0–5 次、并发 1–8");
        int? output=null;
        if(!string.IsNullOrWhiteSpace(outputBudget.Text))
        {
            if(!int.TryParse(outputBudget.Text,out int nTokens)||nTokens<1||nTokens>1048576)throw new FormatException("最大输出 Token 必须为 1–1048576 的整数，或留空。");
            output=nTokens;
        }
        var encrypted=ConfigService.Encrypt(key.Password.Trim());
        VisionProviderPresets.Remember(next.Llm,activeProviderId,u,model.Text.Trim(),encrypted,output);
        if(activeProviderId=="custom")next.Llm.LastCustomBaseUrl=u;
        return new LlmConfig
        {
            ProviderId=activeProviderId,
            SavedConnections=next.Llm.SavedConnections,
            LastCustomBaseUrl=next.Llm.LastCustomBaseUrl,
            MaxOutputTokens=output,
            BaseUrl = u,
            ModelName = model.Text.Trim(),
            ApiKeyEncrypted = encrypted,
            CloudOcrAuthorized = auth.IsChecked == true,
            AuthorizedBaseUrl = auth.IsChecked == true ? u : null,
            TimeoutSeconds = t,
            MaxRetries = r,
            MaxConcurrency = n,
            UseJpegForApi = jpeg.IsChecked == true,
            MaxPayloadBytes = next.Llm.MaxPayloadBytes
        };
    }

    private async Task TestAsync()
    {
        try
        {
            var cfg = ReadLlm();
            if (!VisionService.Authorized(cfg))
            {
                SetResult("请先填写 API Key 并勾选云端传输授权确认。", "AccentAmber");
                return;
            }
            SetResult("正在发送空白测试图验证连通性…", "AccentSky");
            using var bitmap = new Drawing.Bitmap(16, 16);
            using (var g = Drawing.Graphics.FromImage(bitmap)) g.Clear(Drawing.Color.White);
            using var ms = new MemoryStream();
            bitmap.Save(ms, ImageFormat.Png);
            using var svc = new VisionService(cfg, key.Password.Trim());
            InvalidateConnectionTest();
            using var requestCts=new CancellationTokenSource();
            testCts=requestCts;
            try
            {
                await svc.RecognizeDataAsync("data:image/png;base64," + Convert.ToBase64String(ms.ToArray()), requestCts.Token);
                if(!requestCts.IsCancellationRequested)SetResult("接口连通性与 JSON 解析验证通过。", "AccentMint");
            }
            finally{if(ReferenceEquals(testCts,requestCts))testCts=null;}
        }
        catch(OperationCanceledException){}
        catch
        {
            SetResult("接口测试未通过，请检查 Base URL、API Key、模型多模态能力及授权。", "AccentRose");
        }
    }

    private void Save()
    {
        try
        {
            next.Hotkeys.ClipboardCapture = keys["copy"].Text;
            next.Hotkeys.ScreenshotOnly = keys["shot"].Text;
            next.Hotkeys.ScreenshotAndOcr = keys["ocr"].Text;
            next.Hotkeys.ToggleFloatingClickThrough = keys["lock"].Text;
            next.Hotkeys.ToggleClipboardWatch = keys["watch"].Text;
            foreach (var value in next.Hotkeys.Values()) HotkeyService.Parse(value);

            next.Capture.ScreenshotDirectory = Path.GetFullPath(shots.Text.Trim());
            next.Capture.ExportDirectory = Path.GetFullPath(exports.Text.Trim());
            next.Capture.TargetMonitorDeviceName = monitorNames[Math.Max(0, monitor.SelectedIndex)];
            next.Capture.AutoOcrOnScreenshot = linked.IsChecked == true;
            next.Capture.AllowOverlayActivateForEsc = activate.IsChecked == true;

            next.Clipboard.AutoWatchEnabled = watch.IsChecked == true;
            next.Clipboard.RestrictToForegroundProcesses = restrict.IsChecked == true;
            next.Clipboard.AllowedProcessNames = SplitProcesses(processes.Text);

            if (next.Clipboard.AutoWatchEnabled && !next.Clipboard.RestrictToForegroundProcesses &&
                MessageBox.Show("取消范围限制后可能记录其他应用复制的文字。确认启用？", "监听范围", MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                return;

            next.Llm = ReadLlm();
            next.Ui.ShowSpeakerTags = tags.IsChecked == true;
            next.Ui.FloatingOpacity = opacity.Value;
            next.Ui.Theme = themeDark.IsChecked == true ? "Dark" : "Light";

            if (c.ApplySettings(next)) { saved = true; Close(); }
            else SetResult("未保存：" + c.HotkeyStatus, "AccentRose");
        }
        catch (FormatException e) { SetResult(e.Message, "AccentRose"); }
        catch { SetResult("配置无效或无法保存，请检查输入。", "AccentRose"); }
    }
}
