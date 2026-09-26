using System.Runtime.InteropServices;

namespace MoveBreak.Services;

internal sealed class AudioService
{
    private readonly string _soundDir;
    private string? _lastTemp;

    public AudioService()
    {
        _soundDir = Path.Combine(AppContext.BaseDirectory, "Assets", "Sounds");
    }

    public void PlayBreak(int volume) => Play("break_due_stereo.wav", volume);
    public void PlayComplete(int volume) => Play("series_complete_stereo.wav", volume);

    public void Play(string fileName, int volume)
    {
        volume = Math.Clamp(volume, 0, 100);
        if (volume <= 0) return;

        var source = Path.Combine(_soundDir, fileName);
        if (!File.Exists(source)) return;

        try
        {
            Stop();
            _lastTemp = Path.Combine(Path.GetTempPath(), $"movebreak-{Guid.NewGuid():N}.wav");
            ScalePcm16Wave(source, _lastTemp, volume / 100f);
            PlaySound(_lastTemp, IntPtr.Zero, SND_FILENAME | SND_ASYNC | SND_NODEFAULT);
        }
        catch (Exception ex)
        {
            ErrorLog.Write(ex);
        }
    }

    public void Stop()
    {
        try { PlaySound(null, IntPtr.Zero, 0); } catch { }
        if (!string.IsNullOrWhiteSpace(_lastTemp))
        {
            try { File.Delete(_lastTemp); } catch { }
            _lastTemp = null;
        }
    }

    private static void ScalePcm16Wave(string source, string destination, float factor)
    {
        var bytes = File.ReadAllBytes(source);
        if (bytes.Length < 44 || System.Text.Encoding.ASCII.GetString(bytes, 0, 4) != "RIFF")
        {
            File.Copy(source, destination, overwrite: true);
            return;
        }

        var dataIndex = FindChunk(bytes, "data");
        if (dataIndex < 0)
        {
            File.Copy(source, destination, overwrite: true);
            return;
        }

        var size = BitConverter.ToInt32(bytes, dataIndex + 4);
        var start = dataIndex + 8;
        var end = Math.Min(bytes.Length, start + size);

        for (var i = start; i + 1 < end; i += 2)
        {
            var sample = BitConverter.ToInt16(bytes, i);
            var scaled = (short)Math.Clamp((int)(sample * factor), short.MinValue, short.MaxValue);
            bytes[i] = (byte)(scaled & 0xFF);
            bytes[i + 1] = (byte)((scaled >> 8) & 0xFF);
        }

        File.WriteAllBytes(destination, bytes);
    }

    private static int FindChunk(byte[] bytes, string name)
    {
        var target = System.Text.Encoding.ASCII.GetBytes(name);
        for (var i = 12; i + 8 < bytes.Length;)
        {
            if (bytes[i] == target[0] && bytes[i + 1] == target[1] &&
                bytes[i + 2] == target[2] && bytes[i + 3] == target[3])
                return i;

            var len = BitConverter.ToInt32(bytes, i + 4);
            i += 8 + len + (len % 2);
        }
        return -1;
    }

    private const uint SND_ASYNC = 0x0001;
    private const uint SND_NODEFAULT = 0x0002;
    private const uint SND_FILENAME = 0x00020000;

    [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
    private static extern bool PlaySound(string? pszSound, IntPtr hmod, uint fdwSound);
}
