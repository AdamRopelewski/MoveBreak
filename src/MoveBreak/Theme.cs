using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace MoveBreak;

internal static class Theme
{
    public static readonly Color Bg = Hex("#0D0E0E");
    public static readonly Color Panel = Hex("#181918");
    public static readonly Color Raised = Hex("#1F2120");
    public static readonly Color Field = Hex("#141615");
    public static readonly Color Text = Hex("#ECEDF4");
    public static readonly Color Soft = Hex("#C9CCDC");
    public static readonly Color Muted = Hex("#979DB3");
    public static readonly Color Dim = Hex("#6B7186");
    public static readonly Color Accent = Hex("#99E2B4");
    public static readonly Color Accent2 = Hex("#88D4AB");
    public static readonly Color AccentInk = Hex("#14746F");
    public static readonly Color Good = Hex("#88C58C");
    public static readonly Color Bad = Hex("#E0787F");
    public static readonly Color Warm = Hex("#DDB166");
    public static readonly Color Violet = Hex("#C38FD6");
    public static readonly Color Teal = Hex("#67B9AC");
    public static readonly Color Line = Color.FromArgb(20, 255, 255, 255);
    public static readonly Color LineStrong = Color.FromArgb(61, 153, 226, 180);

    public static Color Hex(string value) => ColorTranslator.FromHtml(value);

    public static Font Font(float size, FontStyle style = FontStyle.Regular)
    {
        try { return new Font("Segoe UI Variable Text", size, style, GraphicsUnit.Point); }
        catch { return new Font("Segoe UI", size, style, GraphicsUnit.Point); }
    }

    public static Button Button(string text, bool primary = false)
    {
        var button = new Button
        {
            Text = text,
            AutoSize = false,
            Height = 42,
            FlatStyle = FlatStyle.Flat,
            UseVisualStyleBackColor = false,
            Cursor = Cursors.Hand,
            BackColor = primary ? Accent : Raised,
            ForeColor = primary ? Bg : Text,
            Font = Font(10, FontStyle.Bold),
            Padding = new Padding(14, 0, 14, 0),
            TabStop = false
        };
        button.FlatAppearance.BorderSize = primary ? 0 : 1;
        button.FlatAppearance.BorderColor = primary ? Accent : LineStrong;
        button.FlatAppearance.MouseOverBackColor = primary ? Accent : Raised;
        button.FlatAppearance.MouseDownBackColor = primary ? Accent2 : Raised;
        return button;
    }

    public static Label Label(string text, float size = 10, Color? color = null, FontStyle style = FontStyle.Regular)
        => new()
        {
            Text = text,
            AutoSize = true,
            ForeColor = color ?? Text,
            BackColor = Color.Transparent,
            Font = Font(size, style)
        };

    public static void DarkenTitleBar(Form form)
    {
        if (!OperatingSystem.IsWindows()) return;
        const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        var value = 1;
        try { DwmSetWindowAttribute(form.Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref value, sizeof(int)); }
        catch { }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

}

internal sealed class CardPanel : Panel
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Radius { get; set; } = 10;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BorderColor { get; set; } = Theme.Line;

    public CardPanel()
    {
        BackColor = Theme.Panel;
        Padding = new Padding(18);
        DoubleBuffered = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Radius <= 0) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = RoundedRect(ClientRectangle, Radius);
        using var pen = new Pen(BorderColor, 1);
        e.Graphics.DrawPath(pen, path);
    }

    protected override void OnResize(EventArgs eventargs)
    {
        base.OnResize(eventargs);
        if (Width <= 0 || Height <= 0) return;
        using var path = RoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), Radius);
        var previous = Region;
        Region = new Region(path);
        previous?.Dispose();
    }

    private static GraphicsPath RoundedRect(Rectangle r, int radius)
    {
        var p = new GraphicsPath();
        var d = radius * 2;
        var rr = new Rectangle(r.X, r.Y, d, d);
        p.AddArc(rr, 180, 90);
        rr.X = r.Right - d - 1;
        p.AddArc(rr, 270, 90);
        rr.Y = r.Bottom - d - 1;
        p.AddArc(rr, 0, 90);
        rr.X = r.Left;
        p.AddArc(rr, 90, 90);
        p.CloseFigure();
        return p;
    }
}
