using System.Windows;
using System.Windows.Media;

namespace MoveBreak.Controls;

internal sealed class AccentProgressBar : FrameworkElement
{
    private double _value;

    public double Value
    {
        get => _value;
        set
        {
            var clamped = Math.Clamp(value, 0, 1);
            if (Math.Abs(_value - clamped) < 0.0001) return;
            _value = clamped;
            InvalidateVisual();
        }
    }

    public AccentProgressBar()
    {
        Height = 6;
        SnapsToDevicePixels = true;
    }

    protected override void OnRender(DrawingContext dc)
    {
        var w = ActualWidth;
        var h = ActualHeight;
        if (w <= 0 || h <= 0) return;

        var radius = h / 2.0;
        dc.DrawRoundedRectangle(Theme.Raised, null, new Rect(0, 0, w, h), radius, radius);

        var fillW = w * _value;
        if (fillW > 0.5)
            dc.DrawRoundedRectangle(Theme.Accent, null, new Rect(0, 0, fillW, h), radius, radius);
    }
}
