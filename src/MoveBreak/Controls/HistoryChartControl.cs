using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using MoveBreak.Models;

namespace MoveBreak.Controls;

internal sealed class HistoryChartControl : FrameworkElement
{
    private IReadOnlyList<DayStat> _data = [];
    private DateTime _selectedDay = DateTime.Today;

    public event EventHandler<DateTime>? DaySelected;

    public DateTime SelectedDay
    {
        get => _selectedDay;
        set
        {
            _selectedDay = value.Date;
            InvalidateVisual();
        }
    }

    public IReadOnlyList<DayStat> Data
    {
        get => _data;
        set
        {
            _data = value;
            InvalidateVisual();
        }
    }

    public HistoryChartControl()
    {
        Height = 170;
        Cursor = System.Windows.Input.Cursors.Hand;
        SnapsToDevicePixels = true;
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (_data.Count == 0) return;

        var pos = e.GetPosition(this);
        var left = 12.0;
        var gap = 5.0;
        var barWidth = Math.Max(4.0, (ActualWidth - 24.0 - gap * (_data.Count - 1)) / _data.Count);
        var index = (int)((pos.X - left) / (barWidth + gap));
        if (index >= 0 && index < _data.Count &&
            pos.X >= left + index * (barWidth + gap) &&
            pos.X <= left + index * (barWidth + gap) + barWidth)
        {
            DaySelected?.Invoke(this, _data[index].Day);
        }
    }

    protected override void OnRender(DrawingContext dc)
    {
        var w = ActualWidth;
        var h = ActualHeight;
        if (w <= 0 || h <= 0) return;

        dc.DrawRectangle(Theme.Panel, null, new Rect(0, 0, w, h));

        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var typeface = new Typeface(new System.Windows.Media.FontFamily("Segoe UI Variable Text, Segoe UI"),
            FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

        if (_data.Count == 0)
        {
            var emptyText = new FormattedText("Brak danych", CultureInfo.CurrentUICulture,
                System.Windows.FlowDirection.LeftToRight, typeface, 13, Theme.Muted, dpi);
            dc.DrawText(emptyText, new System.Windows.Point(12, 12));
            return;
        }

        var left = 12.0;
        var right = w - 12.0;
        var top = 14.0;
        var bottom = h - 26.0;
        var plotHeight = Math.Max(1.0, bottom - top);
        var gap = 5.0;
        var barWidth = Math.Max(4.0, (right - left - gap * (_data.Count - 1)) / _data.Count);

        var gridPen = new System.Windows.Media.Pen(Theme.Line, 1);
        dc.DrawLine(gridPen, new System.Windows.Point(left, bottom), new System.Windows.Point(right, bottom));

        var outlinePen = new System.Windows.Media.Pen(Theme.Accent, 2);

        for (var i = 0; i < _data.Count; i++)
        {
            var d = _data[i];
            var x = left + i * (barWidth + gap);
            var rate = d.Planned == 0 ? 0.0 : (double)d.Completed / d.Planned;
            var barH = plotHeight * rate;
            var fg = rate >= .8 ? Theme.Accent : rate >= .5 ? Theme.Warm : Theme.Bad;

            dc.DrawRoundedRectangle(Theme.Raised, null, new Rect(x, top, barWidth, plotHeight), 2, 2);
            if (barH > 0.5)
                dc.DrawRoundedRectangle(fg, null, new Rect(x, bottom - barH, barWidth, barH), 2, 2);

            if (d.Day.Date == _selectedDay)
                dc.DrawRoundedRectangle(null, outlinePen, new Rect(x, top, barWidth, plotHeight), 2, 2);

            var showLabel = _data.Count <= 10 || i % 3 == 0 || i == _data.Count - 1;
            if (showLabel)
            {
                var label = new FormattedText(d.Day.ToString("dd.MM"), CultureInfo.CurrentUICulture,
                    System.Windows.FlowDirection.LeftToRight, typeface, 10.5, Theme.Dim, dpi);
                dc.DrawText(label, new System.Windows.Point(Math.Max(0, x - 2), bottom + 6));
            }
        }
    }
}
