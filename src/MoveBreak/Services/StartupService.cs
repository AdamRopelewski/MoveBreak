using System.Runtime.InteropServices;
using Microsoft.Win32;
using Windows.ApplicationModel;

namespace MoveBreak.Services;

internal static class StartupService
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "MoveBreak";
    private const string StartupTaskId = "MoveBreakStartup";
    private const int AppModelErrorNoPackage = 15700;

    public static bool IsPackaged()
    {
        if (!OperatingSystem.IsWindows()) return false;
        try
        {
            var length = 0;
            return GetCurrentPackageFullName(ref length, null) != AppModelErrorNoPackage;
        }
        catch
        {
            return false;
        }
    }

    public static void SetEnabled(bool enabled)
    {
        if (IsPackaged())
        {
            SetPackagedStartup(enabled);
            return;
        }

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
    {
        if (Environment.GetCommandLineArgs().Any(x => x.Equals("--startup", StringComparison.OrdinalIgnoreCase)))
            return true;

        if (IsPackaged())
        {
            try
            {
                var args = AppInstance.GetActivatedEventArgs();
                if (args is not null && args.Kind == global::Windows.ApplicationModel.Activation.ActivationKind.StartupTask)
                    return true;
            }
            catch { }
        }

        return false;
    }

    private static void SetPackagedStartup(bool enabled)
    {
        try
        {
            var task = StartupTask.GetAsync(StartupTaskId).AsTask().GetAwaiter().GetResult();
            if (enabled)
            {
                if (task.State is StartupTaskState.Disabled or StartupTaskState.DisabledByUser)
                    task.RequestEnableAsync().AsTask().GetAwaiter().GetResult();
            }
            else
            {
                if (task.State == StartupTaskState.Enabled)
                    task.Disable();
            }
        }
        catch (Exception ex)
        {
            ErrorLog.Write(ex);
        }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = false)]
    private static extern int GetCurrentPackageFullName(ref int packageFullNameLength, char[]? packageFullName);
}
