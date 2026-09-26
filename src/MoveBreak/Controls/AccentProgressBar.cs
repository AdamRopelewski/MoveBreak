using System.ComponentModel;
namespace MoveBreak.Controls;

internal sealed class AccentProgressBar : Control
{
    private double _value;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public double Value
    {
        get => _value;
        set
        {
            _value = Math.Clamp(value, 0, 1);
            Invalidate();
        }
    }

    public AccentProgressBar()
    {
        Height = 6;
        DoubleBuffered = true;
        BackColor = Theme.Raised;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.Clear(Theme.Raised);
        var width = (int)Math.Round(ClientSize.Width * Value);
        if (width > 0)
            using (var b = new SolidBrush(Theme.Accent))
                e.Graphics.FillRectangle(b, 0, 0, width, ClientSize.Height);
    }
}
