namespace MoveBreak.Services;

internal static class ErrorLog
{
    private static readonly object Gate = new();

    public static void Write(Exception ex)
    {
        try
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MoveBreak", "logs");
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, $"movebreak-{DateTime.Now:yyyy-MM}.log");
            lock (Gate)
            {
                File.AppendAllText(path,
                    $"[{DateTime.Now:O}] {ex}\r\n\r\n");
            }
        }
        catch { }
    }
}
