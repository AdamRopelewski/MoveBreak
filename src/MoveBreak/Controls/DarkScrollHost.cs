namespace MoveBreak.Controls;

internal sealed class DarkScrollHost : Panel
{
    private readonly ScrollableControl _content;
    private readonly Panel _track = new() { BackColor = Theme.Raised };
    private readonly Panel _thumb = new() { BackColor = Theme.Dim, Cursor = Cursors.Hand };
    private int _dragY;

    public DarkScrollHost(ScrollableControl content)
    {
        _content = content;
        BackColor = Theme.Bg;
        _content.AutoScroll = true;
        Controls.Add(_content);
        Controls.Add(_track);
        _track.Controls.Add(_thumb);
        _content.Scroll += (_, _) => UpdateThumb();
        _content.Layout += (_, _) => UpdateThumb();
        _track.MouseDown += (_, e) => ScrollTo(e.Y - _thumb.Height / 2);
        _thumb.MouseDown += (_, e) => _dragY = e.Y;
        _thumb.MouseMove += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) ScrollTo(_thumb.Top + e.Y - _dragY);
        };
        _track.MouseWheel += (_, e) => ScrollByWheel(e.Delta);
        _thumb.MouseWheel += (_, e) => ScrollByWheel(e.Delta);
        MouseWheel += (_, e) => ScrollByWheel(e.Delta);
    }

    protected override void OnResize(EventArgs eventargs)
    {
        base.OnResize(eventargs);
        _content.SetBounds(0, 0, Width + SystemInformation.VerticalScrollBarWidth, Height);
        _track.SetBounds(Math.Max(0, Width - 12), 0, 12, Height);
        UpdateThumb();
    }

    private void ScrollByWheel(int delta)
    {
        var current = -_content.AutoScrollPosition.Y;
        _content.AutoScrollPosition = new Point(0, Math.Max(0, current - delta / 120 * 48));
        UpdateThumb();
    }

    private void ScrollTo(int thumbTop)
    {
        var maxScroll = Math.Max(0, _content.DisplayRectangle.Height - _content.ClientSize.Height);
        var thumbRange = Math.Max(1, _track.Height - _thumb.Height);
        var target = (int)Math.Round(Math.Clamp(thumbTop, 0, thumbRange) * (double)maxScroll / thumbRange);
        _content.AutoScrollPosition = new Point(0, target);
        UpdateThumb();
    }

    private void UpdateThumb()
    {
        if (_track.Height <= 0) return;
        var total = _content.DisplayRectangle.Height;
        var visible = _content.ClientSize.Height;
        var maxScroll = Math.Max(0, total - visible);
        _track.Visible = maxScroll > 0;
        if (maxScroll == 0) return;
        var thumbHeight = Math.Clamp((int)Math.Round(_track.Height * (double)visible / total), 28, _track.Height);
        var thumbRange = _track.Height - thumbHeight;
        var position = Math.Clamp(-_content.AutoScrollPosition.Y, 0, maxScroll);
        _thumb.SetBounds(2, thumbRange * position / maxScroll, 8, thumbHeight);
    }
}
