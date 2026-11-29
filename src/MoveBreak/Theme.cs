using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using WpfColor = System.Windows.Media.Color;
using WpfBrush = System.Windows.Media.SolidColorBrush;
using DrawingColor = System.Drawing.Color;

namespace MoveBreak;

internal static class Theme
{
    // R0pel Design: neutral graphite surfaces, restrained mint accent
    public static readonly WpfColor BgColor = Hex("#0B0D0E");
    public static readonly WpfColor PanelColor = Hex("#151819");
    public static readonly WpfColor RaisedColor = Hex("#1D2122");
    public static readonly WpfColor HoverColor = Hex("#252A2C");
    public static readonly WpfColor FieldColor = Hex("#111516");
    public static readonly WpfColor TextColor = Hex("#E9EBF0");
    public static readonly WpfColor SoftColor = Hex("#C2C7D0");
    public static readonly WpfColor MutedColor = Hex("#969EAA");
    public static readonly WpfColor DimColor = Hex("#737C87");
    public static readonly WpfColor AccentColor = Hex("#91D3B6");
    public static readonly WpfColor Accent2Color = Hex("#82C7AC");
    public static readonly WpfColor AccentStrongColor = Hex("#A8E8CD");
    public static readonly WpfColor AccentWashColor = WpfColor.FromArgb(25, 145, 211, 182);
    public static readonly WpfColor OnAccentColor = Hex("#112820");
    public static readonly WpfColor GoodColor = Hex("#88C58C");
    public static readonly WpfColor BadColor = Hex("#E0787F");
    public static readonly WpfColor WarmColor = Hex("#DDB166");
    public static readonly WpfColor VioletColor = Hex("#C38FD6");
    public static readonly WpfColor TealColor = Hex("#67B9AC");
    public static readonly WpfColor LineColor = WpfColor.FromArgb(20, 255, 255, 255);
    public static readonly WpfColor LineSoftColor = WpfColor.FromArgb(12, 255, 255, 255);
    public static readonly WpfColor LineStrongColor = WpfColor.FromArgb(37, 255, 255, 255);

    public static readonly WpfBrush Bg = Freeze(BgColor);
    public static readonly WpfBrush Panel = Freeze(PanelColor);
    public static readonly WpfBrush Raised = Freeze(RaisedColor);
    public static readonly WpfBrush Hover = Freeze(HoverColor);
    public static readonly WpfBrush Field = Freeze(FieldColor);
    public static readonly WpfBrush Text = Freeze(TextColor);
    public static readonly WpfBrush Soft = Freeze(SoftColor);
    public static readonly WpfBrush Muted = Freeze(MutedColor);
    public static readonly WpfBrush Dim = Freeze(DimColor);
    public static readonly WpfBrush Accent = Freeze(AccentColor);
    public static readonly WpfBrush Accent2 = Freeze(Accent2Color);
    public static readonly WpfBrush AccentStrong = Freeze(AccentStrongColor);
    public static readonly WpfBrush AccentWash = Freeze(AccentWashColor);
    public static readonly WpfBrush OnAccent = Freeze(OnAccentColor);
    public static readonly WpfBrush Good = Freeze(GoodColor);
    public static readonly WpfBrush Bad = Freeze(BadColor);
    public static readonly WpfBrush Warm = Freeze(WarmColor);
    public static readonly WpfBrush Violet = Freeze(VioletColor);
    public static readonly WpfBrush Teal = Freeze(TealColor);
    public static readonly WpfBrush Line = Freeze(LineColor);
    public static readonly WpfBrush LineSoft = Freeze(LineSoftColor);
    public static readonly WpfBrush LineStrong = Freeze(LineStrongColor);

    public static WpfColor Hex(string value)
        => (WpfColor)System.Windows.Media.ColorConverter.ConvertFromString(value);

    public static DrawingColor ToDrawing(WpfColor c)
        => DrawingColor.FromArgb(c.A, c.R, c.G, c.B);

    private static WpfBrush Freeze(WpfColor color)
    {
        var brush = new WpfBrush(color);
        brush.Freeze();
        return brush;
    }

    public static void DarkenTitleBar(Window window)
    {
        if (!OperatingSystem.IsWindows()) return;
        const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        var value = 1;
        try
        {
            var hwnd = new WindowInteropHelper(window).EnsureHandle();
            DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref value, sizeof(int));
        }
        catch { }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);
}
