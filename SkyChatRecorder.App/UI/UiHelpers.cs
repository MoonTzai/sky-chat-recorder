using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Shapes;

namespace SkyChatRecorder.UI;

public static class UiHelpers
{
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1 = 19;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    public static bool IsDarkTheme { get; private set; }
    public static event Action? ThemeChanged;

    public static string NormalizeTheme(string? theme) =>
        string.Equals(theme, "Dark", StringComparison.OrdinalIgnoreCase) ? "Dark" : "Light";

    public static void ApplyTheme(string? theme)
    {
        bool dark = string.Equals(theme, "Dark", StringComparison.OrdinalIgnoreCase);
        IsDarkTheme = dark;
        var app = Application.Current;
        if (app != null)
        {
            var merged = app.Resources.MergedDictionaries;
            var targetUri = new Uri(
                dark
                    ? "pack://application:,,,/SkyChatRecorder.App;component/UI/Styles/ThemeDark.xaml"
                    : "pack://application:,,,/SkyChatRecorder.App;component/UI/Styles/ThemeLight.xaml",
                UriKind.Absolute);
            var nextDict = new ResourceDictionary { Source = targetUri };
            int idx = -1;
            for (int i = 0; i < merged.Count; i++)
            {
                var src = merged[i].Source?.OriginalString ?? "";
                if (src.Contains("ThemeLight.xaml", StringComparison.OrdinalIgnoreCase) ||
                    src.Contains("ThemeDark.xaml", StringComparison.OrdinalIgnoreCase))
                {
                    idx = i;
                    break;
                }
            }
            if (idx >= 0) merged[idx] = nextDict;
            else merged.Insert(0, nextDict);

            foreach (Window w in app.Windows)
            {
                if (!w.AllowsTransparency) SetTitleBarDarkMode(w, dark);
            }
        }
        ThemeChanged?.Invoke();
    }

    public static void ApplyWindowTheme(Window window, bool manageTitleBar = true)
    {
        window.SetResourceReference(Control.BackgroundProperty, "BgCanvas");
        window.SetResourceReference(Control.ForegroundProperty, "InkPrimary");
        window.FontFamily = (FontFamily)(Application.Current?.TryFindResource("AppFont") ?? new FontFamily("Segoe UI, Microsoft YaHei UI, Yu Gothic UI, Segoe UI Emoji"));
        window.FontSize = 13;
        window.UseLayoutRounding = true;
        window.SnapsToDevicePixels = true;
        TextOptions.SetTextFormattingMode(window, TextFormattingMode.Display);

        if (manageTitleBar)
        {
            window.SourceInitialized += (_, _) => SetTitleBarDarkMode(window, IsDarkTheme);
        }
    }

    public static void SetTitleBarDarkMode(Window window, bool dark)
    {
        try
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;
            int enabled = dark ? 1 : 0;
            if (DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref enabled, sizeof(int)) != 0)
            {
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1, ref enabled, sizeof(int));
            }
        }
        catch { }
    }

    // Mouse events may originate on a TextBlock, Path, Border or other element
    // nested in a button's template. Do not let a draggable header consume them.
    public static bool IsButtonSource(object? source)
    {
        var node=source as DependencyObject;
        while(node!=null)
        {
            if(node is System.Windows.Controls.Primitives.ButtonBase)return true;
            DependencyObject? parent=null;
            if(node is Visual||node is System.Windows.Media.Media3D.Visual3D)
                parent=VisualTreeHelper.GetParent(node);
            if(parent==null&&node is ContentElement content)parent=ContentOperations.GetParent(content);
            if(parent==null&&node is FrameworkContentElement frameworkContent)parent=frameworkContent.Parent;
            parent??=LogicalTreeHelper.GetParent(node);
            if(ReferenceEquals(parent,node))break;
            node=parent;
        }
        return false;
    }

    public static Brush Brush(string key) =>
        (Brush)(Application.Current?.TryFindResource(key) ?? Brushes.Transparent);

    public static Style? FindStyle(string key) =>
        Application.Current?.TryFindResource(key) as Style;

    public static Geometry? FindGeometry(string key) =>
        Application.Current?.TryFindResource(key) as Geometry;

    public static T BindBg<T>(this T element, string key) where T : Border { element.SetResourceReference(Border.BackgroundProperty, key); return element; }
    public static T BindBorder<T>(this T element, string key) where T : Border { element.SetResourceReference(Border.BorderBrushProperty, key); return element; }
    public static T BindFg<T>(this T element, string key) where T : TextBlock { element.SetResourceReference(TextBlock.ForegroundProperty, key); return element; }
    public static T BindFill<T>(this T element, string key) where T : Shape { element.SetResourceReference(Shape.FillProperty, key); return element; }

    public static System.Windows.Shapes.Path Icon(string geometryKey, double size = 14, string brushKey = "InkSecondary", double strokeThickness = 1.5, bool fill = false)
    {
        var p = new System.Windows.Shapes.Path
        {
            Data = FindGeometry(geometryKey),
            Width = size,
            Height = size,
            Stretch = Stretch.Uniform,
            StrokeThickness = strokeThickness,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            IsHitTestVisible = false
        };
        if (fill) p.SetResourceReference(Shape.FillProperty, brushKey);
        else p.SetResourceReference(Shape.StrokeProperty, brushKey);
        return p;
    }

    public static StackPanel IconLabel(string geometryKey, string label, double iconSize = 13.5, string iconBrush = "InkSecondary", string? keyHint = null, bool fillIcon = false)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var ico = Icon(geometryKey, iconSize, iconBrush, 1.5, fillIcon);
        ico.Margin = new Thickness(0, 0, 6, 0);
        sp.Children.Add(ico);
        sp.Children.Add(new TextBlock
        {
            Text = label,
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.NoWrap
        });
        if (!string.IsNullOrWhiteSpace(keyHint))
        {
            sp.Children.Add(KeyCap(keyHint, new Thickness(7, 0, 0, 0)));
        }
        return sp;
    }

    public static Border KeyCap(string text, Thickness? margin = null)
    {
        var tb = new TextBlock
        {
            Text = text,
            FontFamily = (FontFamily)(Application.Current?.TryFindResource("MonoFont") ?? new FontFamily("Consolas")),
            FontSize = 10.5,
            TextWrapping = TextWrapping.NoWrap
        };
        tb.SetResourceReference(TextBlock.ForegroundProperty, "InkSecondary");
        var b = new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(5, 1, 5, 1),
            Margin = margin ?? new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = tb
        };
        b.SetResourceReference(Border.BackgroundProperty, "BgKeyCap");
        b.SetResourceReference(Border.BorderBrushProperty, "BorderKeyCap");
        return b;
    }

    public static Border PillBadge(string text, string bgKey, string fgKey, Thickness? margin = null)
    {
        var tb = new TextBlock
        {
            Text = text,
            FontSize = 10.5,
            FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.NoWrap
        };
        tb.SetResourceReference(TextBlock.ForegroundProperty, fgKey);
        var b = new Border
        {
            CornerRadius = new CornerRadius(4.5),
            Padding = new Thickness(6, 2, 6, 2),
            Margin = margin ?? new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = tb
        };
        b.SetResourceReference(Border.BackgroundProperty, bgKey);
        return b;
    }

    public static Button Button(string label, Action action, string? styleKey = null)
    {
        var b = new Button { Content = label };
        if (styleKey != null && FindStyle(styleKey) is Style st) b.Style = st;
        b.Click += (_, _) => action();
        return b;
    }

    public static Button Button(object content, Action action, string? styleKey = null, string? tooltip = null)
    {
        var b = new Button { Content = content, ToolTip = tooltip };
        if (styleKey != null && FindStyle(styleKey) is Style st) b.Style = st;
        b.Click += (_, _) => action();
        return b;
    }

    public static Button AsyncButton(string label, Func<Task> action, AppController c, string? styleKey = null) =>
        AsyncButton((object)label, action, c, styleKey);

    public static Button AsyncButton(object content, Func<Task> action, AppController c, string? styleKey = null, string? tooltip = null)
    {
        var b = new Button { Content = content, ToolTip = tooltip };
        if (styleKey != null && FindStyle(styleKey) is Style st) b.Style = st;
        b.Click += async (_, _) =>
        {
            try { await action(); }
            catch { c.Toast("操作失败，请检查设置"); }
        };
        return b;
    }

    public static CheckBox Check(string label, bool value, Action<bool> action, string? styleKey = null)
    {
        var cb = new CheckBox { Content = label, IsChecked = value };
        if (styleKey != null && FindStyle(styleKey) is Style st) cb.Style = st;
        cb.Checked += (_, _) => action(true);
        cb.Unchecked += (_, _) => action(false);
        return cb;
    }

    public static TextBlock Text(string s, double size = 13, string brushKey = "InkPrimary", FontWeight? weight = null)
    {
        var tb = new TextBlock
        {
            Text = s,
            FontSize = size,
            FontWeight = weight ?? FontWeights.Normal,
            VerticalAlignment = VerticalAlignment.Center
        };
        tb.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
        return tb;
    }

    public static void CopyGateway(Window w, AppController c)
    {
        CommandManager.AddPreviewExecutedHandler(w, async (_, e) =>
        {
            if (e.Command != ApplicationCommands.Copy) return;
            if (e.OriginalSource is TextBox box) { e.Handled = true; if (box.SelectionLength > 0) await c.CopyAsync(box.SelectedText); }
            else if (Keyboard.FocusedElement is TextBox focused) { e.Handled = true; if (focused.SelectionLength > 0) await c.CopyAsync(focused.SelectedText); }
        });
    }

    public static void Add(Panel p, params UIElement[] items)
    {
        foreach (var x in items) p.Children.Add(x);
    }
}
