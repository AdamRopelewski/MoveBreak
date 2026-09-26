namespace MoveBreak.Controls;

internal sealed class ConfettiControl : Control
{
    private sealed class Particle
    {
        public float X;
        public float Y;
        public float Vy;
        public float Vx;
        public float Rotation;
        public float Vr;
        public int Size;
        public Color Color;
    }

    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 30 };
    private readonly List<Particle> _particles = [];
    private readonly Random _random = new();
    private int _ticks;

    public ConfettiControl()
    {
        Dock = DockStyle.Fill;
        DoubleBuffered = true;
        SetStyle(ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Enabled = false;
        _timer.Tick += (_, _) => Step();
    }

    public void Burst()
    {
        _particles.Clear();
        _ticks = 0;
        var colors = new[] { Theme.Accent, Theme.Accent2, Theme.Warm, Theme.Violet, Theme.Teal, Theme.Text };
        for (var i = 0; i < 28; i++)
        {
            _particles.Add(new Particle
            {
                X = Width / 2f + _random.Next(-45, 46),
                Y = Height * 0.55f + _random.Next(-8, 9),
                Vx = (float)(_random.NextDouble() * 4 - 2),
                Vy = (float)(-_random.NextDouble() * 3 - 1),
                Rotation = _random.Next(0, 180),
                Vr = (float)(_random.NextDouble() * 16 - 8),
                Size = _random.Next(5, 11),
                Color = colors[_random.Next(colors.Length)]
            });
        }
        BringToFront();
        Visible = true;
        _timer.Start();
    }

    private void Step()
    {
        _ticks++;
        foreach (var p in _particles)
        {
            p.X += p.Vx;
            p.Y += p.Vy;
            p.Vy += 0.32f;
            p.Rotation += p.Vr;
        }
        Invalidate();
        if (_ticks > 45)
        {
            _timer.Stop();
            Visible = false;
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        foreach (var p in _particles)
        {
            e.Graphics.TranslateTransform(p.X, p.Y);
            e.Graphics.RotateTransform(p.Rotation);
            using var b = new SolidBrush(p.Color);
            e.Graphics.FillRectangle(b, -p.Size / 2f, -p.Size / 3f, p.Size, p.Size * .6f);
            e.Graphics.ResetTransform();
        }
    }
}
