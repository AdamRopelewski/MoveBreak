using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using MoveBreak.Services;

namespace MoveBreak.Controls;

internal sealed class AnimatedGifImage : System.Windows.Controls.Image
{
    private readonly record struct GifFrame(BitmapSource Bitmap, int DelayMs);

    private readonly DispatcherTimer _timer = new();
    private List<GifFrame> _frames = [];
    private int _frameIndex;

    public bool HasImage => _frames.Count > 0;

    public AnimatedGifImage()
    {
        Stretch = Stretch.Uniform;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        _timer.Tick += OnTick;
        IsVisibleChanged += (_, _) => UpdatePlayback();
        Unloaded += (_, _) => _timer.Stop();
        Loaded += (_, _) => UpdatePlayback();
    }

    public void LoadFile(string? path, bool animate = true)
    {
        _timer.Stop();
        _frames = [];
        _frameIndex = 0;
        Source = null;

        if (string.IsNullOrEmpty(path) || !File.Exists(path))
            return;

        try
        {
            if (!animate)
            {
                var thumb = new BitmapImage();
                thumb.BeginInit();
                thumb.CacheOption = BitmapCacheOption.OnLoad;
                thumb.DecodePixelWidth = 240;
                thumb.UriSource = new Uri(path, UriKind.Absolute);
                thumb.EndInit();
                thumb.Freeze();
                _frames = [new GifFrame(thumb, 100)];
                Source = thumb;
                return;
            }

            using var stream = File.OpenRead(path);
            var decoder = new GifBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            if (decoder.Frames.Count == 0) return;

            var logicalWidth = decoder.Frames[0].PixelWidth;
            var logicalHeight = decoder.Frames[0].PixelHeight;
            if (decoder.Metadata is BitmapMetadata globalMeta)
            {
                if (TryGetQuery<ushort>(globalMeta, "/logscrdesc/Width", out var lw) && lw > 0) logicalWidth = lw;
                if (TryGetQuery<ushort>(globalMeta, "/logscrdesc/Height", out var lh) && lh > 0) logicalHeight = lh;
            }

            var frames = new List<GifFrame>(decoder.Frames.Count);
            BitmapSource? previousCanvas = null;

            foreach (var rawFrame in decoder.Frames)
            {
                var left = 0;
                var top = 0;
                var delayCs = 10;
                byte disposal = 0;

                if (rawFrame.Metadata is BitmapMetadata meta)
                {
                    if (TryGetQuery<ushort>(meta, "/imgdesc/Left", out var l)) left = l;
                    if (TryGetQuery<ushort>(meta, "/imgdesc/Top", out var t)) top = t;
                    if (TryGetQuery<ushort>(meta, "/grctlext/Delay", out var d)) delayCs = d;
                    if (TryGetQuery<byte>(meta, "/grctlext/Disposal", out var disp)) disposal = disp;
                }

                var delayMs = Math.Max(20, (delayCs <= 0 ? 10 : delayCs) * 10);
                var composited = CompositeFrame(previousCanvas, rawFrame, logicalWidth, logicalHeight, left, top);
                frames.Add(new GifFrame(composited, delayMs));

                previousCanvas = disposal switch
                {
                    2 => null,            // Restore to background
                    3 => previousCanvas,  // Restore to previous
                    _ => composited       // Keep current
                };
            }

            _frames = frames;
            Source = _frames[0].Bitmap;
            UpdatePlayback();
        }
        catch (Exception ex)
        {
            ErrorLog.Write(ex);
            _frames = [];
            Source = null;
        }
    }

    private static BitmapSource CompositeFrame(
        BitmapSource? baseFrame,
        BitmapFrame frame,
        int canvasWidth,
        int canvasHeight,
        int left,
        int top)
    {
        if (baseFrame is null && left == 0 && top == 0 &&
            frame.PixelWidth == canvasWidth && frame.PixelHeight == canvasHeight)
        {
            var copy = BitmapFrame.Create(frame);
            copy.Freeze();
            return copy;
        }

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            if (baseFrame is not null)
                dc.DrawImage(baseFrame, new Rect(0, 0, canvasWidth, canvasHeight));
            dc.DrawImage(frame, new Rect(left, top, frame.PixelWidth, frame.PixelHeight));
        }

        var rtb = new RenderTargetBitmap(canvasWidth, canvasHeight, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(visual);
        rtb.Freeze();
        return rtb;
    }

    private static bool TryGetQuery<T>(BitmapMetadata metadata, string query, out T value)
    {
        try
        {
            if (metadata.ContainsQuery(query) && metadata.GetQuery(query) is T typed)
            {
                value = typed;
                return true;
            }
        }
        catch { }

        value = default!;
        return false;
    }

    private void UpdatePlayback()
    {
        if (_frames.Count > 1 && IsVisible && IsLoaded)
        {
            _timer.Interval = TimeSpan.FromMilliseconds(_frames[_frameIndex].DelayMs);
            if (!_timer.IsEnabled) _timer.Start();
        }
        else
        {
            _timer.Stop();
        }
    }

    private void OnTick(object? sender, EventArgs e)
    {
        if (_frames.Count <= 1 || !IsVisible)
        {
            _timer.Stop();
            return;
        }

        _frameIndex = (_frameIndex + 1) % _frames.Count;
        Source = _frames[_frameIndex].Bitmap;
        _timer.Interval = TimeSpan.FromMilliseconds(_frames[_frameIndex].DelayMs);
    }
}
