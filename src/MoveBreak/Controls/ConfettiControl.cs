using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace MoveBreak.Controls;

internal sealed class ConfettiControl : FrameworkElement
{
    private sealed class Particle
    {
        public double X;
        public double Y;
        public double Vx;
        public double Vy;
        public double Rotation;
        public double Vr;
        public double Size;
        public SolidColorBrush Brush = Theme.Accent;
    }

    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(30) };
    private readonly List<Particle> _particles = [];
    private readonly Random _random = new();
    private int _ticks;

    public ConfettiControl()
    {
        IsHitTestVisible = false;
        Visibility = Visibility.Collapsed;
        _timer.Tick += (_, _) => Step();
        Unloaded += (_, _) => _timer.Stop();
    }

    public void Burst()
    {
        _particles.Clear();
        _ticks = 0;
        var w = ActualWidth > 0 ? ActualWidth : 220;
        var h = ActualHeight > 0 ? ActualHeight : 56;
        var brushes = new[] { Theme.Accent, Theme.Accent2, Theme.Warm, Theme.Violet, Theme.Teal, Theme.Text };

        for (var i = 0; i < 28; i++)
        {
            _particles.Add(new Particle
            {
                X = w / 2.0 + _random.Next(-45, 46),
                Y = h * 0.55 + _random.Next(-8, 9),
                Vx = _random.NextDouble() * 4 - 2,
                Vy = -_random.NextDouble() * 3 - 1,
                Rotation = _random.Next(0, 180),
                Vr = _random.NextDouble() * 16 - 8,
                Size = _random.Next(5, 11),
                Brush = brushes[_random.Next(brushes.Length)]
            });
        }

        Visibility = Visibility.Visible;
        _timer.Start();
        InvalidateVisual();
    }

    private void Step()
    {
        _ticks++;
        foreach (var p in _particles)
        {
            p.X += p.Vx;
            p.Y += p.Vy;
            p.Vy += 0.32;
            p.Rotation += p.Vr;
        }
        InvalidateVisual();
        if (_ticks > 45)
        {
            _timer.Stop();
            Visibility = Visibility.Collapsed;
        }
    }

    protected override void OnRender(DrawingContext dc)
    {
        foreach (var p in _particles)
        {
            dc.PushTransform(new TranslateTransform(p.X, p.Y));
            dc.PushTransform(new RotateTransform(p.Rotation));
            dc.DrawRectangle(p.Brush, null, new Rect(-p.Size / 2.0, -p.Size / 3.0, p.Size, p.Size * 0.6));
            dc.Pop();
            dc.Pop();
        }
    }
}
