using MoveBreak.Forms;
using MoveBreak.Services;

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
            MessageBox.Show($"MoveBreak nie uruchomił się.\n\n{ex.Message}\n\nLog: {log}",
                "MoveBreak", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static void Run()
    {
        using var mutex = new Mutex(true, MutexName, out var createdNew);
        if (!createdNew)
        {
            MessageBox.Show("MoveBreak już działa w tle.", "MoveBreak",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => ErrorLog.Write(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception ex) ErrorLog.Write(ex);
        };

        try { _ = ExerciseCatalog.All.Count; }
        catch (InvalidDataException ex)
        {
            MessageBox.Show(ex.Message, "MoveBreak", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        var db = new Database();
        db.BackupIfNeeded();
        db.Initialize();
        db.MarkInterruptedSessions();
        var settings = AppSettings.Load(db);
        var scheduler = new WorkoutScheduler(db);

        Application.Run(new MainForm(db, settings, scheduler));
    }
}
