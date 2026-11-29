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
    public static readonly WpfColor BgColor = Hex("#0D0E0E");
    public static readonly WpfColor PanelColor = Hex("#181918");
    public static readonly WpfColor RaisedColor = Hex("#1F2120");
    public static readonly WpfColor FieldColor = Hex("#141615");
    public static readonly WpfColor TextColor = Hex("#ECEDF4");
    public static readonly WpfColor SoftColor = Hex("#C9CCDC");
    public static readonly WpfColor MutedColor = Hex("#979DB3");
    public static readonly WpfColor DimColor = Hex("#6B7186");
    public static readonly WpfColor AccentColor = Hex("#99E2B4");
    public static readonly WpfColor Accent2Color = Hex("#88D4AB");
    public static readonly WpfColor AccentInkColor = Hex("#14746F");
    public static readonly WpfColor GoodColor = Hex("#88C58C");
    public static readonly WpfColor BadColor = Hex("#E0787F");
    public static readonly WpfColor WarmColor = Hex("#DDB166");
    public static readonly WpfColor VioletColor = Hex("#C38FD6");
    public static readonly WpfColor TealColor = Hex("#67B9AC");
    public static readonly WpfColor LineColor = WpfColor.FromArgb(20, 255, 255, 255);
    public static readonly WpfColor LineStrongColor = WpfColor.FromArgb(61, 153, 226, 180);

    public static readonly WpfBrush Bg = Freeze(BgColor);
    public static readonly WpfBrush Panel = Freeze(PanelColor);
    public static readonly WpfBrush Raised = Freeze(RaisedColor);
    public static readonly WpfBrush Field = Freeze(FieldColor);
    public static readonly WpfBrush Text = Freeze(TextColor);
    public static readonly WpfBrush Soft = Freeze(SoftColor);
    public static readonly WpfBrush Muted = Freeze(MutedColor);
    public static readonly WpfBrush Dim = Freeze(DimColor);
    public static readonly WpfBrush Accent = Freeze(AccentColor);
    public static readonly WpfBrush Accent2 = Freeze(Accent2Color);
    public static readonly WpfBrush AccentInk = Freeze(AccentInkColor);
    public static readonly WpfBrush Good = Freeze(GoodColor);
    public static readonly WpfBrush Bad = Freeze(BadColor);
    public static readonly WpfBrush Warm = Freeze(WarmColor);
    public static readonly WpfBrush Violet = Freeze(VioletColor);
    public static readonly WpfBrush Teal = Freeze(TealColor);
    public static readonly WpfBrush Line = Freeze(LineColor);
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
