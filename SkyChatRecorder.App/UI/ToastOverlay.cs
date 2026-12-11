using System.Windows.Interop;
using System.Windows.Shapes;
using SkyChatRecorder.Core.Native;
using SkyChatRecorder.Core.Models;

namespace SkyChatRecorder.UI;

public sealed class ToastOverlay : Window
{
    private readonly DispatcherTimer timer;

    public ToastOverlay(string text)
    {
        AllowsTransparency = true;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        Background = Brushes.Transparent;
        SizeToContent = SizeToContent.WidthAndHeight;
        MaxWidth = 420;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = SystemParameters.WorkArea.Right - 360;
        Top = SystemParameters.WorkArea.Top + 20;
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;

        bool isError = text.Contains("失败") || text.Contains("无效") || text.Contains("无法");
        bool isWarn = text.Contains("授权") || text.Contains("冲突") || text.Contains("忽略");
        bool isSuccess = text.Contains("已保存") || text.Contains("已存图") || text.Contains("已导出") || text.Contains("已记录") || text.Contains("已加入");

        string accentKey = isError ? "AccentRose" : isWarn ? "AccentAmber" : isSuccess ? "AccentMint" : "AccentSky";
        string borderKey = isError ? "AccentRoseBorder" : isWarn ? "AccentAmberBorder" : isSuccess ? "AccentMintBorder" : "AccentSkyBorder";

        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var dot = new Ellipse
        {
            Width = 7,
            Height = 7,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 9, 0)
        }.BindFill(accentKey);
        row.Children.Add(dot);

        var tb = new TextBlock
        {
            Text = text,
            FontFamily = (FontFamily)(Application.Current?.TryFindResource("AppFont") ?? new FontFamily("Segoe UI, Microsoft YaHei UI, Yu Gothic UI, Segoe UI Emoji")),
            FontSize = 12.5,
            MaxWidth = 360,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center
        }.BindFg("InkPrimary");
        row.Children.Add(tb);

        Content = new Border
        {
            CornerRadius = new CornerRadius(10),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(14, 9, 16, 9),
            Child = row
        }.BindBg("BgToast").BindBorder(borderKey);

        SourceInitialized += (_, _) =>
            Win32Interop.SetStyle(
                new WindowInteropHelper(this).Handle,
                Win32Interop.WS_EX_LAYERED | Win32Interop.WS_EX_TRANSPARENT | Win32Interop.WS_EX_NOACTIVATE | Win32Interop.WS_EX_TOOLWINDOW);

        timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.9) };
        timer.Tick += (_, _) => { timer.Stop(); Close(); };
        Closed += (_, _) => timer.Stop();
        Loaded += (_, _) =>
        {
            if (Left >= SystemParameters.VirtualScreenLeft - 50)
            {
                Left = Math.Max(SystemParameters.WorkArea.Left + 12, SystemParameters.WorkArea.Right - ActualWidth - 20);
            }
            timer.Start();
        };
    }

    public static void Preview(CaptureRegion region)
    {
        var label = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(228, 20, 32, 48)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(45, 196, 160)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8, 3, 8, 3),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(8),
            Child = new TextBlock
            {
                Text = $"锁定截图区域 · {region.Width} × {region.Height} px",
                FontSize = 11,
                Foreground = new SolidColorBrush(Color.FromRgb(125, 232, 205)),
                TextWrapping = TextWrapping.NoWrap
            }
        };

        var window = new Window
        {
            AllowsTransparency = true,
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            ShowActivated = false,
            ShowInTaskbar = false,
            Topmost = true,
            Background = Brushes.Transparent,
            Content = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(28, 45, 196, 160)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(45, 196, 160)),
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(4),
                Child = label
            },
            Width = 100,
            Height = 100
        };
        window.SourceInitialized += (_, _) =>
        {
            var h = new WindowInteropHelper(window).Handle;
            Win32Interop.SetStyle(h, Win32Interop.WS_EX_LAYERED | Win32Interop.WS_EX_NOACTIVATE | Win32Interop.WS_EX_TRANSPARENT | Win32Interop.WS_EX_TOOLWINDOW);
            Win32Interop.SetWindowPos(h, new IntPtr(-1), region.X, region.Y, region.Width, region.Height, Win32Interop.SWP_NOACTIVATE | Win32Interop.SWP_SHOWWINDOW);
        };
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(750) };
        t.Tick += (_, _) => { t.Stop(); window.Close(); };
        window.Show();
        t.Start();
    }
}
