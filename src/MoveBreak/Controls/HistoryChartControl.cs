using System.ComponentModel;
using MoveBreak.Models;

namespace MoveBreak.Controls;

internal sealed class HistoryChartControl : Control
{
    private IReadOnlyList<DayStat> _data = [];
    private DateTime _selectedDay = DateTime.Today;

    public event EventHandler<DateTime>? DaySelected;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public DateTime SelectedDay
    {
        get => _selectedDay;
        set { _selectedDay = value.Date; Invalidate(); }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public IReadOnlyList<DayStat> Data
    {
        get => _data;
        set
        {
            _data = value;
            Invalidate();
        }
    }

    public HistoryChartControl()
    {
        Height = 170;
        DoubleBuffered = true;
        BackColor = Theme.Panel;
        Cursor = Cursors.Hand;
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (_data.Count == 0) return;
        var left = 12;
        var gap = 5f;
        var barWidth = MathF.Max(4f, (Width - 24 - gap * (_data.Count - 1)) / _data.Count);
        var index = (int)((e.X - left) / (barWidth + gap));
        if (index >= 0 && index < _data.Count && e.X >= left + index * (barWidth + gap) && e.X <= left + index * (barWidth + gap) + barWidth)
            DaySelected?.Invoke(this, _data[index].Day);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.Clear(Theme.Panel);

        if (_data.Count == 0)
        {
            using var font = Theme.Font(10);
            using var brush = new SolidBrush(Theme.Muted);
            e.Graphics.DrawString("Brak danych", font, brush, 12, 12);
            return;
        }

        var left = 12;
        var right = Width - 12;
        var top = 18;
        var bottom = Height - 28;
        var plotHeight = Math.Max(1, bottom - top);
        var gap = 5f;
        var barWidth = MathF.Max(4f, (right - left - gap * (_data.Count - 1)) / _data.Count);

        using var grid = new Pen(Theme.Line, 1);
        e.Graphics.DrawLine(grid, left, bottom, right, bottom);

        for (var i = 0; i < _data.Count; i++)
        {
            var d = _data[i];
            var x = left + i * (barWidth + gap);
            var rate = d.Planned == 0 ? 0 : (double)d.Completed / d.Planned;
            var h = (float)(plotHeight * rate);

            using var bg = new SolidBrush(Theme.Raised);
            using var fg = new SolidBrush(rate >= .8 ? Theme.Accent : rate >= .5 ? Theme.Warm : Theme.Bad);

            e.Graphics.FillRectangle(bg, x, top, barWidth, plotHeight);
            if (h > 0) e.Graphics.FillRectangle(fg, x, bottom - h, barWidth, h);
            if (d.Day.Date == _selectedDay)
            {
                using var outline = new Pen(Theme.Accent, 2);
                e.Graphics.DrawRectangle(outline, x, top, barWidth, plotHeight);
            }

            var showLabel = _data.Count <= 10 || i % 3 == 0 || i == _data.Count - 1;
            if (showLabel)
            {
                using var font = Theme.Font(7.5f);
                using var brush = new SolidBrush(Theme.Dim);
                var label = d.Day.ToString("dd.MM");
                e.Graphics.DrawString(label, font, brush, x - 2, bottom + 5);
            }
        }
    }
}
