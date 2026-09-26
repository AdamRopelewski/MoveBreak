using Microsoft.Win32;

namespace MoveBreak.Services;

internal static class StartupService
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "MoveBreak";

    public static void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
        if (key is null) return;

        if (enabled)
        {
            var exe = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(exe))
                key.SetValue(ValueName, $"\"{exe}\" --startup");
        }
        else
        {
            key.DeleteValue(ValueName, false);
        }
    }

    public static bool IsStartupLaunch()
        => Environment.GetCommandLineArgs().Any(x => x.Equals("--startup", StringComparison.OrdinalIgnoreCase));
}
