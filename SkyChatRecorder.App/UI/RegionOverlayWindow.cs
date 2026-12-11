using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using SkyChatRecorder.Core.Models;
using SkyChatRecorder.Core.Native;

namespace SkyChatRecorder.UI;

public sealed class RegionOverlayWindow : Window
{
    private readonly MonitorSnapshot monitor;
    private readonly bool activate;
    private readonly Canvas layer = new() { Background = Brushes.Transparent };
    private readonly Rectangle[] shades = new Rectangle[4];
    private readonly Rectangle outline = new()
    {
        Stroke = new SolidColorBrush(Color.FromRgb(125, 211, 232)),
        StrokeThickness = 1.5,
        IsHitTestVisible = false
    };
    private readonly Border sizeBadge;
    private readonly TextBlock sizeText;
    private Win32Interop.POINT? start;
    private bool ready;

    public event Action<CaptureRegion?>? Finished;

    public RegionOverlayWindow(MonitorSnapshot monitor, BitmapSource image, bool activate)
    {
        this.monitor = monitor;
        this.activate = activate;

        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        ShowActivated = activate;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = monitor.Bounds.X * 96d / monitor.DpiX;
        Top = monitor.Bounds.Y * 96d / monitor.DpiY;
        Width = monitor.Bounds.Width * 96d / monitor.DpiX;
        Height = monitor.Bounds.Height * 96d / monitor.DpiY;
        Cursor = Cursors.Cross;
        Background = Brushes.Black;
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;

        var grid = new Grid();
        grid.Children.Add(new Image { Source = image, Stretch = Stretch.Fill, IsHitTestVisible = false });
        grid.Children.Add(layer);

        var shadeBrush = new SolidColorBrush(Color.FromArgb(128, 8, 12, 22));
        for (int i = 0; i < 4; i++)
        {
            shades[i] = new Rectangle { Fill = shadeBrush, IsHitTestVisible = false };
            layer.Children.Add(shades[i]);
        }
        layer.Children.Add(outline);

        sizeText = new TextBlock
        {
            FontFamily = (FontFamily)(Application.Current?.TryFindResource("MonoFont") ?? new FontFamily("Consolas")),
            FontSize = 11.5,
            Foreground = new SolidColorBrush(Color.FromRgb(238, 243, 250)),
            TextWrapping = TextWrapping.NoWrap
        };
        sizeBadge = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(232, 14, 20, 32)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(94, 170, 194)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8, 3.5, 8, 3.5),
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed,
            Child = sizeText
        };
        layer.Children.Add(sizeBadge);

        var hintStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        hintStack.Children.Add(new Ellipse
        {
            Width = 6.5,
            Height = 6.5,
            Fill = new SolidColorBrush(Color.FromRgb(125, 211, 232)),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0)
        });
        hintStack.Children.Add(new TextBlock
        {
            Text = activate ? "左键拖拽框选区域 · 右键 / Esc 取消" : "左键拖拽框选区域 · 右键 / 再按截图热键取消",
            FontSize = 12.5,
            Foreground = new SolidColorBrush(Color.FromRgb(238, 243, 250)),
            TextWrapping = TextWrapping.NoWrap
        });
        var hint = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(228, 14, 20, 32)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(64, 96, 122)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14, 8, 14, 8),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 18, 0, 0),
            IsHitTestVisible = false,
            Child = hintStack
        };
        grid.Children.Add(hint);
        Content = grid;

        SourceInitialized += (_, _) =>
        {
            var h = (HwndSource)PresentationSource.FromVisual(this);
            h.AddHook(Hook);
            if (!activate) Win32Interop.SetStyle(h.Handle, Win32Interop.WS_EX_NOACTIVATE | Win32Interop.WS_EX_TOOLWINDOW);
            var b = monitor.Bounds;
            Win32Interop.SetWindowPos(h.Handle, new IntPtr(-1), b.X, b.Y, b.Width, b.Height, Win32Interop.SWP_NOACTIVATE | Win32Interop.SWP_SHOWWINDOW);
        };
        Loaded += (_, _) =>
        {
            Draw(null);
            Dispatcher.BeginInvoke(new Action(() => ready = true), DispatcherPriority.ApplicationIdle);
        };
        SizeChanged += (_, _) => Draw(null);
        MouseLeftButtonDown += (_, e) => { Win32Interop.GetCursorPos(out var p); start = p; CaptureMouse(); e.Handled = true; };
        MouseMove += (_, _) => { if (start != null) { Win32Interop.GetCursorPos(out var p); Draw(Region(start.Value, p)); } };
        MouseLeftButtonUp += (_, e) =>
        {
            if (start == null) return;
            Win32Interop.GetCursorPos(out var p);
            var r = Region(start.Value, p);
            start = null;
            ReleaseMouseCapture();
            e.Handled = true;
            Finished?.Invoke(r.Width >= 10 && r.Height >= 10 ? r : null);
        };
        MouseRightButtonUp += (_, e) => { e.Handled = true; Finished?.Invoke(null); };
        PreviewKeyDown += (_, e) => { if (activate && e.Key == Key.Escape) { e.Handled = true; Finished?.Invoke(null); } };
    }

    private IntPtr Hook(IntPtr hwnd, int msg, IntPtr w, IntPtr l, ref bool handled)
    {
        if (msg == Win32Interop.WM_MOUSEACTIVATE && !activate) { handled = true; return new IntPtr(Win32Interop.MA_NOACTIVATE); }
        if (ready && (msg == Win32Interop.WM_DPICHANGED || msg == Win32Interop.WM_DISPLAYCHANGE)) Dispatcher.BeginInvoke(new Action(() => Finished?.Invoke(null)));
        return IntPtr.Zero;
    }

    private CaptureRegion Region(Win32Interop.POINT a, Win32Interop.POINT b)
    {
        var r = monitor.Bounds;
        int ax = Math.Clamp(a.X, r.X, (int)r.Right), ay = Math.Clamp(a.Y, r.Y, (int)r.Bottom);
        int bx = Math.Clamp(b.X, r.X, (int)r.Right), by = Math.Clamp(b.Y, r.Y, (int)r.Bottom);
        return new(Math.Min(ax, bx), Math.Min(ay, by), Math.Abs(ax - bx), Math.Abs(ay - by), monitor.DeviceName);
    }

    private static void Place(FrameworkElement e, double x, double y, double w, double h)
    {
        Canvas.SetLeft(e, x);
        Canvas.SetTop(e, y);
        e.Width = Math.Max(0, w);
        e.Height = Math.Max(0, h);
    }

    private void Draw(CaptureRegion? r)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w <= 0 || h <= 0) return;
        if (r == null)
        {
            Place(shades[0], 0, 0, w, h);
            for (int i = 1; i < 4; i++) Place(shades[i], 0, 0, 0, 0);
            outline.Visibility = sizeBadge.Visibility = Visibility.Collapsed;
            return;
        }
        var b = monitor.Bounds;
        double x = (r.X - b.X) * w / b.Width, y = (r.Y - b.Y) * h / b.Height;
        double rw = r.Width * w / b.Width, rh = r.Height * h / b.Height;
        Place(shades[0], 0, 0, w, y);
        Place(shades[1], 0, y + rh, w, h - y - rh);
        Place(shades[2], 0, y, x, rh);
        Place(shades[3], x + rw, y, w - x - rw, rh);

        outline.Visibility = sizeBadge.Visibility = Visibility.Visible;
        Place(outline, x, y, rw, rh);
        sizeText.Text = $"{r.Width} × {r.Height} px";
        sizeBadge.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double bw = sizeBadge.DesiredSize.Width, bh = sizeBadge.DesiredSize.Height;
        double bx = Math.Max(6, Math.Min(w - bw - 6, x + rw - bw));
        double by = y + rh + bh + 8 < h ? y + rh + 6 : Math.Max(6, y - bh - 6);
        Canvas.SetLeft(sizeBadge, bx);
        Canvas.SetTop(sizeBadge, by);
    }
}
