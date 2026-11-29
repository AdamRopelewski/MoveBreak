using System.IO;
using System.Windows;
using MoveBreak.Services;
using MoveBreak.Windows;
using WpfApplication = System.Windows.Application;
using WpfMessageBox = System.Windows.MessageBox;

namespace MoveBreak;

internal static class Program
{
    private const string MutexName = "MoveBreak.SingleInstance.41B6B6C7-E828-45AE-90DA-2A41752F2C3E";

    [STAThread]
    private static void Main()
    {
        try { Run(); }
        catch (Exception ex)
        {
            ErrorLog.Write(ex);
            var log = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MoveBreak", "logs", $"movebreak-{DateTime.Now:yyyy-MM}.log");
            WpfMessageBox.Show($"MoveBreak nie uruchomił się.\n\n{ex.Message}\n\nLog: {log}",
                "MoveBreak", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static void Run()
    {
        using var mutex = new Mutex(true, MutexName, out var createdNew);
        if (!createdNew)
        {
            WpfMessageBox.Show("MoveBreak już działa w tle.", "MoveBreak",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var app = new WpfApplication
        {
            ShutdownMode = ShutdownMode.OnMainWindowClose
        };

        app.DispatcherUnhandledException += (_, e) =>
        {
            ErrorLog.Write(e.Exception);
            e.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception ex) ErrorLog.Write(ex);
        };

        try { _ = ExerciseCatalog.All.Count; }
        catch (InvalidDataException ex)
        {
            WpfMessageBox.Show(ex.Message, "MoveBreak", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        var db = new Database();
        db.BackupIfNeeded();
        db.Initialize();
        db.MarkInterruptedSessions();
        var settings = AppSettings.Load(db);
        var scheduler = new WorkoutScheduler(db);

        var window = new MainWindow(db, settings, scheduler);
        app.SessionEnding += (_, _) => window.AllowShutdown();
        app.Run(window);
    }
}
