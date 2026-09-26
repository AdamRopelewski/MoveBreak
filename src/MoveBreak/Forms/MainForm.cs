
using MoveBreak.Controls;
using MoveBreak.Models;
using MoveBreak.Services;
using System.Diagnostics;

namespace MoveBreak.Forms;

internal sealed class MainForm : Form
{
    private readonly Database _db;
    private readonly AppSettings _settings;
    private readonly WorkoutScheduler _scheduler;
    private readonly AudioService _audio = new();
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 250 };

    private readonly Panel _content = new();
    private readonly Dictionary<string, Button> _navButtons = new(StringComparer.OrdinalIgnoreCase);
    private NotifyIcon _tray = null!;
    private bool _reallyExit;

    private AppPhase _phase;
    private DateTimeOffset _cycleStartedAt;
    private DateTimeOffset _originalDueAt;
    private DateTimeOffset _dueAt;
    private DateTimeOffset _phaseEndsAt;
    private bool _readyWasDue;
    private int _snoozeCount;
    private long? _sessionId;
    private WorkoutPlan? _plan;
    private int _stepIndex;
    private bool _readyForNextExercise;
    private DateTimeOffset _exerciseStartedAt;
    private double _movementSeconds;
    private double[] _stepMovementSeconds = [];

    private Panel _nowPage = null!;
    private Label _nowTitle = null!;
    private Label _timerLabel = null!;
    private Label _nowSubtitle = null!;
    private Label _snoozeInfo = null!;
    private AccentProgressBar _timerProgress = null!;
    private Button _primaryAction = null!;
    private Button _snoozeButton = null!;
    private Button _skipSessionButton = null!;
    private Label _todayStat = null!;
    private Label _lastFocusStat = null!;
    private ConfettiControl _confetti = null!;

    private Panel _workoutPage = null!;
    private PictureBox _exerciseImage = null!;
    private Label _exerciseCount = null!;
    private Label _exerciseName = null!;
    private Label _exerciseMeta = null!;
    private Label _exerciseInstruction = null!;
    private Label _exerciseTimer = null!;
    private Label _exerciseSuggested = null!;
    private AccentProgressBar _exerciseProgress = null!;
    private Button _previousExerciseButton = null!;
    private LinkLabel _sourceLink = null!;

    private Panel _historyPage = null!;
    private Label _historyPlanned = null!;
    private Label _historyCompleted = null!;
    private Label _historyDelay = null!;
    private Label _historyMinutes = null!;
    private HistoryChartControl _historyChart = null!;
    private FlowLayoutPanel _historyRows = null!;
    private Button _history7 = null!;
    private Button _history30 = null!;
    private int _historyDays = 7;

    private Panel _settingsPage = null!;
    private NumericUpDown _workMinutes = null!;
    private NumericUpDown _snoozeMinutes = null!;
    private NumericUpDown _maxSnoozes = null!;
    private NumericUpDown _readySeconds = null!;
    private NumericUpDown _workoutMinutes = null!;
    private ComboBox _difficulty = null!;
    private TrackBar _volume = null!;
    private Label _volumeValue = null!;
    private CheckBox _sounds = null!;
    private CheckBox _notifications = null!;
    private CheckBox _startup = null!;
    private CheckBox _allowFloor = null!;
    private CheckBox _allowWall = null!;
    private Label _settingsSaved = null!;

    public MainForm(Database db, AppSettings settings, WorkoutScheduler scheduler)
    {
        _db = db;
        _settings = settings;
        _scheduler = scheduler;

        Text = "MoveBreak";
        Icon = new Icon(Path.Combine(AppContext.BaseDirectory, "Assets", "movebreak.ico"));
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1180, 760);
        MinimumSize = new Size(1140, 700);
        Font = Theme.Font(10);

        BuildShell();
        BuildNowPage();
        BuildWorkoutPage();
        BuildHistoryPage();
        BuildSettingsPage();
        BuildTray();

        _timer.Tick += (_, _) => Tick();
        FormClosing += OnFormClosing;
        Shown += (_, _) =>
        {
            Theme.DarkenTitleBar(this);
            if (StartupService.IsStartupLaunch())
                BeginInvoke(new Action(Hide));
        };

        StartNewCycle();
        _timer.Start();
    }

    private void BuildShell()
    {
        var sidebar = new Panel
        {
            Dock = DockStyle.Left,
            Width = 178,
            BackColor = Theme.Panel,
            Padding = new Padding(14, 18, 14, 18)
        };
        Controls.Add(sidebar);

        var brand = Theme.Label("MOVEBREAK", 15, Theme.Accent, FontStyle.Bold);
        brand.Location = new Point(15, 20);
        sidebar.Controls.Add(brand);

        var tagline = Theme.Label("rusz się, wróć do pracy", 8.5f, Theme.Muted);
        tagline.Location = new Point(16, 49);
        sidebar.Controls.Add(tagline);

        var y = 102;
        AddNav(sidebar, "Teraz", "now", y, () => ShowPage(_phase == AppPhase.Workout ? _workoutPage : _nowPage)); y += 50;
        AddNav(sidebar, "Historia", "history", y, () => { RefreshHistory(); ShowPage(_historyPage); }); y += 50;
        AddNav(sidebar, "Ustawienia", "settings", y, () => ShowPage(_settingsPage));

        var dbInfo = Theme.Label("Dane lokalne\nSQLite • offline", 8.5f, Theme.Dim);
        dbInfo.AutoSize = false;
        dbInfo.Size = new Size(145, 44);
        dbInfo.Location = new Point(16, sidebar.Height - 72);
        dbInfo.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
        sidebar.Controls.Add(dbInfo);

        _content.Dock = DockStyle.Fill;
        _content.BackColor = Theme.Bg;
        _content.Padding = new Padding(30, 26, 30, 26);
        Controls.Add(_content);
        _content.BringToFront();
    }

    private void AddNav(Control parent, string text, string key, int y, Action action)
    {
        var button = Theme.Button(text);
        button.FlatAppearance.BorderSize = 0;
        button.TextAlign = ContentAlignment.MiddleLeft;
        button.BackColor = Color.Transparent;
        button.ForeColor = Theme.Soft;
        button.Width = 148;
        button.Height = 42;
        button.Location = new Point(14, y);
        button.Click += (_, _) => action();
        parent.Controls.Add(button);
        _navButtons[key] = button;
    }

    private void ShowPage(Control page)
    {
        foreach (Control c in _content.Controls) c.Visible = false;
        page.Visible = true;
        page.BringToFront();

        foreach (var pair in _navButtons)
        {
            pair.Value.ForeColor = Theme.Soft;
            pair.Value.BackColor = Color.Transparent;
        }
        var key = page == _historyPage ? "history" : page == _settingsPage ? "settings" : "now";
        if (_navButtons.TryGetValue(key, out var active))
        {
            active.ForeColor = Theme.Accent;
            active.BackColor = Theme.Raised;
        }
    }

    private void BuildNowPage()
    {
        _nowPage = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
        _content.Controls.Add(_nowPage);

        var header = Theme.Label("Teraz", 22, Theme.Text, FontStyle.Bold);
        header.Location = new Point(0, 0);
        _nowPage.Controls.Add(header);

        var mainCard = new CardPanel
        {
            Location = new Point(0, 60),
            Size = new Size(610, 420)
        };
        _nowPage.Controls.Add(mainCard);

        _nowTitle = Theme.Label("Następna przerwa za", 12, Theme.Muted, FontStyle.Bold);
        _nowTitle.Location = new Point(28, 30);
        mainCard.Controls.Add(_nowTitle);

        _timerLabel = Theme.Label("30:00", 54, Theme.Text, FontStyle.Bold);
        _timerLabel.Location = new Point(24, 66);
        mainCard.Controls.Add(_timerLabel);

        _nowSubtitle = Theme.Label("Po czasie dostaniesz 60 sekund na wstanie i przygotowanie.", 10, Theme.Soft);
        _nowSubtitle.AutoSize = false;
        _nowSubtitle.Size = new Size(535, 48);
        _nowSubtitle.Location = new Point(30, 148);
        mainCard.Controls.Add(_nowSubtitle);

        _timerProgress = new AccentProgressBar
        {
            Location = new Point(30, 208),
            Width = 530
        };
        mainCard.Controls.Add(_timerProgress);

        _primaryAction = Theme.Button("Trening teraz", true);
        _primaryAction.Size = new Size(190, 44);
        _primaryAction.Location = new Point(30, 248);
        _primaryAction.Click += (_, _) => PrimaryAction();
        mainCard.Controls.Add(_primaryAction);

        _snoozeButton = Theme.Button("+10 min");
        _snoozeButton.Size = new Size(150, 44);
        _snoozeButton.Location = new Point(230, 248);
        _snoozeButton.Visible = false;
        _snoozeButton.Click += (_, _) => Snooze();
        mainCard.Controls.Add(_snoozeButton);

        _skipSessionButton = Theme.Button("Pomiń sesję");
        _skipSessionButton.Size = new Size(150, 44);
        _skipSessionButton.Location = new Point(390, 248);
        _skipSessionButton.Visible = false;
        _skipSessionButton.Click += (_, _) => SkipSession();
        mainCard.Controls.Add(_skipSessionButton);

        _snoozeInfo = Theme.Label("", 9, Theme.Dim);
        _snoozeInfo.Location = new Point(31, 310);
        mainCard.Controls.Add(_snoozeInfo);

        var hint = Theme.Label("Cel: przerwać siedzenie, a nie zrobić HIIT co pół godziny.", 9.5f, Theme.Muted);
        hint.AutoSize = false;
        hint.Height = 48;
        hint.Location = new Point(31, 355);
        mainCard.Controls.Add(hint);
        mainCard.Resize += (_, _) =>
        {
            _nowSubtitle.Width = Math.Max(0, mainCard.ClientSize.Width - 60);
            _timerProgress.Width = Math.Max(0, mainCard.ClientSize.Width - 60);
            hint.Width = Math.Max(0, mainCard.ClientSize.Width - 62);
        };

        var statCard = new CardPanel
        {
            Location = new Point(630, 60),
            Size = new Size(270, 200)
        };
        _nowPage.Controls.Add(statCard);

        var statHeader = Theme.Label("DZISIAJ", 9, Theme.Accent, FontStyle.Bold);
        statHeader.Location = new Point(20, 18);
        statCard.Controls.Add(statHeader);

        _todayStat = Theme.Label("0 / 0 sesji", 22, Theme.Text, FontStyle.Bold);
        _todayStat.Location = new Point(18, 54);
        statCard.Controls.Add(_todayStat);

        _lastFocusStat = Theme.Label("Jeszcze bez treningu.", 9, Theme.Muted);
        _lastFocusStat.AutoSize = false;
        _lastFocusStat.Size = new Size(220, 56);
        _lastFocusStat.Location = new Point(20, 108);
        statCard.Controls.Add(_lastFocusStat);

        var ruleCard = new CardPanel
        {
            Location = new Point(630, 278),
            Size = new Size(270, 202)
        };
        _nowPage.Controls.Add(ruleCard);

        var ruleTitle = Theme.Label("ZASADA ROTACJI", 9, Theme.Accent, FontStyle.Bold);
        ruleTitle.Location = new Point(20, 18);
        ruleCard.Controls.Add(ruleTitle);
        var ruleText = Theme.Label("Główna partia nie powtarza się w dwóch kolejnych sesjach. Lekkie ruchy na krążenie mogą wracać częściej.", 9.5f, Theme.Soft);
        ruleText.AutoSize = false;
        ruleText.Size = new Size(220, 120);
        ruleText.Location = new Point(20, 54);
        ruleCard.Controls.Add(ruleText);

        _confetti = new ConfettiControl
        {
            Dock = DockStyle.None,
            Location = new Point(0, 0),
            Size = new Size(900, 200),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        _nowPage.Controls.Add(_confetti);
        _confetti.BringToFront();
        _confetti.Visible = false;

        _nowPage.Resize += (_, _) =>
        {
            var width = _nowPage.ClientSize.Width;
            var right = width - 270;
            mainCard.Width = right - 20;
            statCard.Left = right;
            ruleCard.Left = right;
            _confetti.Width = width;
        };
    }

    private void BuildWorkoutPage()
    {
        _workoutPage = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Visible = false };
        _content.Controls.Add(_workoutPage);

        var header = Theme.Label("Trening", 22, Theme.Text, FontStyle.Bold);
        header.Location = new Point(0, 0);
        _workoutPage.Controls.Add(header);

        _exerciseCount = Theme.Label("1 / 4", 10, Theme.Accent, FontStyle.Bold);
        _exerciseCount.Location = new Point(0, 42);
        _workoutPage.Controls.Add(_exerciseCount);

        var mediaCard = new CardPanel
        {
            Location = new Point(0, 78),
            Size = new Size(520, 470)
        };
        _workoutPage.Controls.Add(mediaCard);

        _exerciseImage = new PictureBox
        {
            Location = new Point(22, 22),
            Size = new Size(474, 400),
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Theme.Panel,
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
        };
        mediaCard.Controls.Add(_exerciseImage);

        var detailCard = new CardPanel
        {
            Location = new Point(540, 78),
            Size = new Size(360, 470)
        };
        _workoutPage.Controls.Add(detailCard);

        _exerciseName = Theme.Label("Marsz w miejscu", 22, Theme.Text, FontStyle.Bold);
        _exerciseName.AutoSize = false;
        _exerciseName.Size = new Size(310, 66);
        _exerciseName.Location = new Point(22, 22);
        _exerciseName.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        detailCard.Controls.Add(_exerciseName);

        _exerciseMeta = Theme.Label("Łatwy • Ruch", 9, Theme.Accent, FontStyle.Bold);
        _exerciseMeta.Location = new Point(22, 92);
        detailCard.Controls.Add(_exerciseMeta);

        _exerciseSuggested = Theme.Label("Cel: 60 s", 11, Theme.Soft, FontStyle.Bold);
        _exerciseSuggested.Location = new Point(22, 126);
        detailCard.Controls.Add(_exerciseSuggested);

        _exerciseInstruction = Theme.Label("", 10, Theme.Soft);
        _exerciseInstruction.AutoSize = false;
        _exerciseInstruction.Size = new Size(305, 100);
        _exerciseInstruction.Location = new Point(22, 166);
        _exerciseInstruction.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        detailCard.Controls.Add(_exerciseInstruction);

        _exerciseTimer = Theme.Label("01:00", 35, Theme.Text, FontStyle.Bold);
        _exerciseTimer.Location = new Point(20, 270);
        detailCard.Controls.Add(_exerciseTimer);

        _exerciseProgress = new AccentProgressBar
        {
            Location = new Point(24, 326),
            Width = 290,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        detailCard.Controls.Add(_exerciseProgress);

        _previousExerciseButton = Theme.Button("Poprzednie");
        _previousExerciseButton.Size = new Size(132, 44);
        _previousExerciseButton.Location = new Point(22, 356);
        _previousExerciseButton.Click += (_, _) => PreviousExercise();
        detailCard.Controls.Add(_previousExerciseButton);

        var next = Theme.Button("Gotowe / następne", true);
        next.Size = new Size(170, 44);
        next.Location = new Point(166, 356);
        next.Click += (_, _) => AdvanceExercise(skipped: false);
        detailCard.Controls.Add(next);

        var stop = Theme.Button("Zakończ sesję");
        stop.Size = new Size(314, 44);
        stop.Location = new Point(22, 402);
        stop.Click += (_, _) => SkipRemainingWorkout();
        detailCard.Controls.Add(stop);

        _sourceLink = new LinkLabel
        {
            Text = "Technika / źródło",
            AutoSize = true,
            Location = new Point(22, 450),
            LinkColor = Theme.Teal,
            ActiveLinkColor = Theme.Accent,
            VisitedLinkColor = Theme.Teal,
            Font = Theme.Font(9)
        };
        _sourceLink.LinkClicked += (_, _) =>
        {
            if (_plan is null || _stepIndex >= _plan.Steps.Count) return;
            OpenUrl(_plan.Steps[_stepIndex].Exercise.TechniqueSourceUrl);
        };
        detailCard.Controls.Add(_sourceLink);

        _workoutPage.Resize += (_, _) =>
        {
            var width = _workoutPage.ClientSize.Width;
            var height = Math.Max(470, _workoutPage.ClientSize.Height - 78);
            var mediaWidth = (width - 20) / 2;
            mediaCard.SetBounds(0, 78, mediaWidth, height);
            detailCard.SetBounds(mediaWidth + 20, 78, width - mediaWidth - 20, height);
            _exerciseImage.SetBounds(22, 22, mediaCard.ClientSize.Width - 44, mediaCard.ClientSize.Height - 44);
            _exerciseName.Width = detailCard.ClientSize.Width - 44;
            _exerciseInstruction.Width = detailCard.ClientSize.Width - 44;
            _exerciseProgress.Width = detailCard.ClientSize.Width - 48;
        };
    }

    private void BuildHistoryPage()
    {
        _historyPage = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Visible = false };
        _content.Controls.Add(_historyPage);

        var header = Theme.Label("Historia", 22, Theme.Text, FontStyle.Bold);
        header.Location = new Point(0, 0);
        _historyPage.Controls.Add(header);

        _history7 = Theme.Button("7 dni", true);
        _history7.Size = new Size(90, 36);
        _history7.Location = new Point(690, 2);
        _history7.Click += (_, _) => { _historyDays = 7; RefreshHistory(); };
        _historyPage.Controls.Add(_history7);

        _history30 = Theme.Button("30 dni");
        _history30.Size = new Size(90, 36);
        _history30.Location = new Point(790, 2);
        _history30.Click += (_, _) => { _historyDays = 30; RefreshHistory(); };
        _historyPage.Controls.Add(_history30);

        var metrics = new TableLayoutPanel
        {
            Location = new Point(0, 60),
            Height = 118,
            Width = 900,
            ColumnCount = 4,
            RowCount = 1,
            BackColor = Theme.Bg
        };
        for (var i = 0; i < 4; i++) metrics.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        _historyPage.Controls.Add(metrics);

        _historyPlanned = AddMetric(metrics, 0, "PLANOWANE", "0");
        _historyCompleted = AddMetric(metrics, 1, "UKOŃCZONE", "0%");
        _historyDelay = AddMetric(metrics, 2, "ŚR. OPÓŹNIENIE", "0 min");
        _historyMinutes = AddMetric(metrics, 3, "RUCH", "0 min");

        var chartCard = new CardPanel
        {
            Location = new Point(0, 195),
            Size = new Size(900, 220)
        };
        _historyPage.Controls.Add(chartCard);

        var chartTitle = Theme.Label("Regularność", 11, Theme.Text, FontStyle.Bold);
        chartTitle.Location = new Point(18, 14);
        chartCard.Controls.Add(chartTitle);

        _historyChart = new HistoryChartControl
        {
            Location = new Point(14, 42),
            Size = new Size(850, 160)
        };
        chartCard.Controls.Add(_historyChart);

        var recentTitle = Theme.Label("Ostatnie sesje", 12, Theme.Text, FontStyle.Bold);
        recentTitle.Location = new Point(0, 438);
        _historyPage.Controls.Add(recentTitle);

        _historyRows = new FlowLayoutPanel
        {
            Location = new Point(0, 470),
            Size = new Size(900, 150),
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BackColor = Theme.Bg
        };
        _historyPage.Controls.Add(_historyRows);

        _historyPage.Resize += (_, _) =>
        {
            var width = _historyPage.ClientSize.Width;
            _history7.Left = width - 190;
            _history30.Left = width - 90;
            metrics.Width = width;
            chartCard.Width = width;
            _historyChart.Width = chartCard.ClientSize.Width - 28;
            _historyRows.SetBounds(0, 470, width, Math.Max(100, _historyPage.ClientSize.Height - 470));
            foreach (Control row in _historyRows.Controls) row.Width = Math.Max(0, _historyRows.ClientSize.Width - 28);
        };
    }

    private static Label AddMetric(TableLayoutPanel parent, int column, string caption, string value)
    {
        var card = new CardPanel { Dock = DockStyle.Fill, Margin = new Padding(column == 0 ? 0 : 7, 0, column == 3 ? 0 : 7, 0) };
        parent.Controls.Add(card, column, 0);

        var cap = Theme.Label(caption, 8.5f, Theme.Muted, FontStyle.Bold);
        cap.Location = new Point(15, 14);
        card.Controls.Add(cap);

        var val = Theme.Label(value, 21, Theme.Text, FontStyle.Bold);
        val.Location = new Point(13, 49);
        card.Controls.Add(val);
        return val;
    }

    private void BuildSettingsPage()
    {
        _settingsPage = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Visible = false };
        _content.Controls.Add(_settingsPage);

        var header = Theme.Label("Ustawienia", 22, Theme.Text, FontStyle.Bold);
        header.Location = new Point(0, 0);
        _settingsPage.Controls.Add(header);

        var scroll = new Panel
        {
            Location = new Point(0, 60),
            Size = new Size(_settingsPage.ClientSize.Width, Math.Max(0, _settingsPage.ClientSize.Height - 60)),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            AutoScroll = true,
            BackColor = Theme.Bg
        };
        _settingsPage.Controls.Add(scroll);
        scroll.BringToFront();
        header.BringToFront();

        var card = new CardPanel
        {
            Location = new Point(0, 0),
            Size = new Size(720, 760)
        };
        scroll.Controls.Add(card);

        var y = 18;
        _workMinutes = AddNumber(card, "Interwał pracy", "Minuty do kolejnej przerwy.", AppSettings.MinWorkMinutes, AppSettings.MaxWorkMinutes, _settings.WorkMinutes, ref y);
        _snoozeMinutes = AddNumber(card, "Snooze", "Ile minut dodaje jedno odroczenie.", AppSettings.MinSnoozeMinutes, AppSettings.MaxSnoozeMinutes, _settings.SnoozeMinutes, ref y);
        _maxSnoozes = AddNumber(card, "Maks. snooze", $"Ile razy można odroczyć jedną przerwę. Twardy limit: {AppSettings.MaxMaxSnoozes}.", AppSettings.MinMaxSnoozes, AppSettings.MaxMaxSnoozes, _settings.MaxSnoozes, ref y);
        _readySeconds = AddNumber(card, "Przygotowanie", "Odliczanie przed automatycznym startem treningu.", AppSettings.MinReadySeconds, AppSettings.MaxReadySeconds, _settings.ReadySeconds, ref y);
        _workoutMinutes = AddNumber(card, "Długość sesji", "Liczba około minutowych ćwiczeń w sesji.", AppSettings.MinWorkoutMinutes, AppSettings.MaxWorkoutMinutes, _settings.WorkoutMinutes, ref y);

        AddRowText(card, "Maks. trudność", "Scheduler może wybierać łatwiejsze ćwiczenia, ale nie trudniejsze.", y);
        _difficulty = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = Theme.Field,
            ForeColor = Theme.Text,
            FlatStyle = FlatStyle.Flat,
            Font = Theme.Font(10),
            Location = new Point(460, y + 7),
            Width = 200
        };
        _difficulty.Items.AddRange(["Łatwy", "Średni", "Trudny"]);
        _difficulty.SelectedIndex = (int)_settings.MaxDifficulty - 1;
        card.Controls.Add(_difficulty);
        y += 62;

        AddRowText(card, "Master volume", "Głośność wszystkich dźwięków MoveBreak.", y);
        _volume = new TrackBar
        {
            Minimum = AppSettings.MinMasterVolume,
            Maximum = AppSettings.MaxMasterVolume,
            TickFrequency = 10,
            Value = _settings.MasterVolume,
            BackColor = Theme.Panel,
            Location = new Point(450, y + 3),
            Width = 170
        };
        _volumeValue = Theme.Label($"{_settings.MasterVolume}%", 9, Theme.Soft, FontStyle.Bold);
        _volumeValue.Location = new Point(625, y + 12);
        _volume.Scroll += (_, _) => _volumeValue.Text = $"{_volume.Value}%";
        card.Controls.Add(_volume);
        card.Controls.Add(_volumeValue);
        y += 62;

        _sounds = AddCheck(card, "Dźwięki", "Sygnał przerwy i krótki dźwięk po ukończeniu.", _settings.SoundsEnabled, ref y);
        _notifications = AddCheck(card, "Powiadomienia", "Balonik z traya, gdy nadejdzie czas przerwy.", _settings.NotificationsEnabled, ref y);
        _startup = AddCheck(card, "Start z Windowsem", "Uruchom w trayu i od razu zacznij odliczanie.", _settings.StartWithWindows, ref y);
        _allowFloor = AddCheck(card, "Ćwiczenia na podłodze", "Pozwala na plank, klasyczne pompki i mountain climbers.", _settings.AllowFloorExercises, ref y);
        _allowWall = AddCheck(card, "Ćwiczenia przy ścianie", "Wymaga GIF-ów, aby wyłączone ćwiczenia pojawiły się w treningu.", _settings.AllowWallExercises, ref y);

        var save = Theme.Button("Zapisz ustawienia", true);
        save.Size = new Size(180, 42);
        save.Location = new Point(18, y + 5);
        save.Click += (_, _) => SaveSettings();
        card.Controls.Add(save);

        var test = Theme.Button("Test dźwięku");
        test.Size = new Size(150, 42);
        test.Location = new Point(210, y + 5);
        test.Click += (_, _) => _audio.PlayBreak(_volume.Value);
        card.Controls.Add(test);

        _settingsSaved = Theme.Label("Zmiany timera obowiązują od następnego cyklu.", 9, Theme.Dim);
        _settingsSaved.Location = new Point(380, y + 17);
        card.Controls.Add(_settingsSaved);
        card.Height = y + 65;
        scroll.Resize += (_, _) => card.Width = Math.Max(720, scroll.ClientSize.Width - SystemInformation.VerticalScrollBarWidth);
    }

    private NumericUpDown AddNumber(Control parent, string title, string description, int min, int max, int value, ref int y)
    {
        AddRowText(parent, title, description, y);
        var n = new NumericUpDown
        {
            Minimum = min,
            Maximum = max,
            Value = Math.Clamp(value, min, max),
            BackColor = Theme.Field,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
            Font = Theme.Font(10),
            Location = new Point(530, y + 8),
            Width = 130
        };
        parent.Controls.Add(n);
        y += 62;
        return n;
    }

    private static void AddRowText(Control parent, string title, string description, int y)
    {
        var t = Theme.Label(title, 10, Theme.Text, FontStyle.Bold);
        t.Location = new Point(18, y + 4);
        parent.Controls.Add(t);

        var d = Theme.Label(description, 8.5f, Theme.Muted);
        d.Location = new Point(18, y + 28);
        parent.Controls.Add(d);
    }

    private static CheckBox AddCheck(Control parent, string title, string description, bool value, ref int y)
    {
        AddRowText(parent, title, description, y);
        var c = new CheckBox
        {
            Checked = value,
            AutoSize = true,
            BackColor = Theme.Panel,
            ForeColor = Theme.Text,
            Font = Theme.Font(10),
            Location = new Point(625, y + 12)
        };
        parent.Controls.Add(c);
        y += 62;
        return c;
    }

    private void BuildTray()
    {
        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "movebreak.ico");
        var icon = File.Exists(iconPath) ? new Icon(iconPath) : SystemIcons.Application;

        var menu = new ContextMenuStrip
        {
            BackColor = Theme.Panel,
            ForeColor = Theme.Text,
            Renderer = new ToolStripProfessionalRenderer(new DarkMenuColors())
        };
        menu.Items.Add("Otwórz", null, (_, _) => RestoreWindow());
        menu.Items.Add("Trening teraz", null, (_, _) => StartWorkoutFromAnywhere());
        menu.Items.Add(new ToolStripSeparator());
        var mute = menu.Items.Add("Wycisz", null, (_, _) =>
        {
            _settings.SoundsEnabled = !_settings.SoundsEnabled;
            _settings.Save(_db);
            ((ToolStripMenuItem)menu.Items[3]).Text = _settings.SoundsEnabled ? "Wycisz" : "Włącz dźwięk";
        });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Wyjdź", null, (_, _) =>
        {
            _reallyExit = true;
            _tray.Visible = false;
            Close();
        });

        _tray = new NotifyIcon
        {
            Icon = icon,
            Text = "MoveBreak",
            Visible = true,
            ContextMenuStrip = menu
        };
        _tray.DoubleClick += (_, _) => RestoreWindow();
    }

    private void StartNewCycle()
    {
        _phase = AppPhase.Work;
        _cycleStartedAt = DateTimeOffset.Now;
        _originalDueAt = _cycleStartedAt.AddMinutes(_settings.WorkMinutes);
        _dueAt = _originalDueAt;
        _phaseEndsAt = _dueAt;
        _readyWasDue = false;
        _snoozeCount = 0;
        _sessionId = null;
        _plan = null;
        _stepIndex = 0;
        _readyForNextExercise = false;
        _movementSeconds = 0;
        _stepMovementSeconds = [];

        ShowPage(_nowPage);
        UpdateNowStats();
        UpdateUi();
    }

    private void Tick()
    {
        var now = DateTimeOffset.Now;

        if (_phase == AppPhase.Work && now >= _dueAt)
            EnterReady(fromDue: true);
        else if (_phase == AppPhase.GetReady && now >= _phaseEndsAt)
            BeginWorkout();
        else if (_phase == AppPhase.Complete && now >= _phaseEndsAt)
            StartNewCycle();

        UpdateUi();
    }

    private void PrimaryAction()
    {
        if (_phase == AppPhase.Work)
            EnterReady(fromDue: false);
        else if (_phase == AppPhase.GetReady)
            BeginWorkout();
        else if (_phase == AppPhase.Complete)
            StartNewCycle();
    }

    private void StartWorkoutFromAnywhere()
    {
        if (_phase == AppPhase.Workout)
        {
            RestoreWindow();
            ShowPage(_workoutPage);
            return;
        }

        // A completed session must never be reused when the tray action is clicked
        // during the short reward screen. Start a clean cycle first.
        if (_phase == AppPhase.Complete)
            StartNewCycle();

        if (_phase == AppPhase.Work)
            EnterReady(fromDue: false);
        RestoreWindow();
        ShowPage(_nowPage);
    }

    private void EnterReady(bool fromDue)
    {
        if (_phase == AppPhase.Workout) return;

        EnsureSession();
        _phase = AppPhase.GetReady;
        _readyWasDue = fromDue;
        _phaseEndsAt = DateTimeOffset.Now.AddSeconds(_settings.ReadySeconds);

        if (fromDue)
        {
            if (_settings.SoundsEnabled) _audio.PlayBreak(_settings.MasterVolume);
            if (_settings.NotificationsEnabled)
                _tray.ShowBalloonTip(5000, "MoveBreak", "Czas wstać. Trening ruszy za minutę.", ToolTipIcon.Info);
            RestoreWindow();
        }

        ShowPage(_nowPage);
        UpdateUi();
    }

    private void Snooze()
    {
        if (_phase != AppPhase.GetReady || !_readyWasDue) return;
        if (_snoozeCount >= _settings.MaxSnoozes) return;

        EnsureSession();
        _snoozeCount++;
        _dueAt = DateTimeOffset.Now.AddMinutes(_settings.SnoozeMinutes);
        _phaseEndsAt = _dueAt;
        _phase = AppPhase.Work;
        _readyWasDue = false;

        if (_sessionId.HasValue)
            _db.UpdateSnooze(_sessionId.Value, _dueAt, _snoozeCount);

        ShowPage(_nowPage);
        UpdateUi();
    }

    private void BeginWorkout()
    {
        if (_phase == AppPhase.Workout) return;

        if (_readyForNextExercise && _plan is not null)
        {
            _readyForNextExercise = false;
            _phase = AppPhase.Workout;
            StartExerciseStep();
            ShowPage(_workoutPage);
            return;
        }

        try { _plan = _scheduler.Build(_settings); }
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(ex.Message, "MoveBreak", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        EnsureSession();
        _stepIndex = 0;
        _phase = AppPhase.Workout;
        _movementSeconds = 0;
        _stepMovementSeconds = new double[_plan.Steps.Count];

        _db.BeginSession(_sessionId!.Value, _plan, _settings.MaxDifficulty);
        StartExerciseStep();
        RestoreWindow();
        ShowPage(_workoutPage);
    }

    private void StartExerciseStep()
    {
        if (_plan is null || _stepIndex >= _plan.Steps.Count)
        {
            CompleteWorkout();
            return;
        }

        var step = _plan.Steps[_stepIndex];
        _exerciseStartedAt = DateTimeOffset.Now;
        _phaseEndsAt = _exerciseStartedAt.AddSeconds(step.Seconds);
        _db.MarkExerciseStarted(_sessionId!.Value, _stepIndex);
        LoadExercise(step);
        _previousExerciseButton.Enabled = _stepIndex > 0;
    }

    private void LoadExercise(WorkoutStep step)
    {
        _exerciseCount.Text = $"{_stepIndex + 1} / {_plan!.Steps.Count}   •   {FocusName(_plan.Focus)}";
        _exerciseName.Text = step.Exercise.Name;
        _exerciseMeta.Text = $"{DifficultyName(step.Exercise.Difficulty)}  •  {FocusName(step.Exercise.Focus)}";
        _exerciseSuggested.Text = $"Cel: {step.Exercise.Suggested}";
        _exerciseInstruction.Text = step.Exercise.Instruction;
        _sourceLink.Tag = step.Exercise.TechniqueSourceUrl;

        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "Exercises", step.Exercise.MediaFile);
        try
        {
            var old = _exerciseImage.Image;
            _exerciseImage.Image = File.Exists(path) ? Image.FromFile(path) : null;
            old?.Dispose();
        }
        catch (Exception ex)
        {
            ErrorLog.Write(ex);
            _exerciseImage.Image?.Dispose();
            _exerciseImage.Image = null;
        }
    }

    private void AdvanceExercise(bool skipped)
    {
        if (_phase != AppPhase.Workout || _plan is null || !_sessionId.HasValue) return;

        var elapsed = Math.Min(_plan.Steps[_stepIndex].Seconds, Math.Max(0, (DateTimeOffset.Now - _exerciseStartedAt).TotalSeconds));
        _movementSeconds += elapsed - _stepMovementSeconds[_stepIndex];
        _stepMovementSeconds[_stepIndex] = elapsed;
        _db.CompleteExercise(_sessionId.Value, _stepIndex, skipped);
        _stepIndex++;

        if (_stepIndex >= _plan.Steps.Count)
            CompleteWorkout();
        else
        {
            _readyForNextExercise = true;
            _phase = AppPhase.GetReady;
            EnterReady(fromDue: false);
        }
    }

    private void PreviousExercise()
    {
        if (_phase != AppPhase.Workout || _plan is null || !_sessionId.HasValue || _stepIndex == 0) return;

        _stepIndex--;
        _movementSeconds -= _stepMovementSeconds[_stepIndex];
        _stepMovementSeconds[_stepIndex] = 0;
        StartExerciseStep();
        UpdateUi();
    }

    private void SkipRemainingWorkout()
    {
        if (_phase != AppPhase.Workout || _plan is null || !_sessionId.HasValue) return;

        _db.CompleteExercise(_sessionId.Value, _stepIndex, skipped: true);
        for (var i = _stepIndex + 1; i < _plan.Steps.Count; i++)
            _db.CompleteExercise(_sessionId.Value, i, skipped: true);

        _db.SkipSession(_sessionId.Value);
        StartNewCycle();
    }

    private void CompleteWorkout()
    {
        if (!_sessionId.HasValue) return;

        var seconds = Math.Max(1, (int)Math.Round(_movementSeconds));
        _db.CompleteSession(_sessionId.Value, seconds);

        _phase = AppPhase.Complete;
        _phaseEndsAt = DateTimeOffset.Now.AddSeconds(4);

        if (_settings.SoundsEnabled) _audio.PlayComplete(_settings.MasterVolume);

        ShowPage(_nowPage);
        _nowTitle.Text = "Sesja ukończona";
        _timerLabel.Text = "✓";
        _nowSubtitle.Text = $"{seconds / 60.0:0.0} min ruchu zapisane. Nowy cykl zacznie się za chwilę.";
        _primaryAction.Text = "Zacznij kolejny cykl";
        _primaryAction.Visible = true;
        _snoozeButton.Visible = false;
        _skipSessionButton.Visible = false;
        _timerProgress.Value = 1;
        UpdateNowStats();
        _confetti.Burst();
    }

    private void SkipSession()
    {
        EnsureSession();
        if (_readyForNextExercise && _plan is not null && _sessionId.HasValue)
            for (var i = _stepIndex; i < _plan.Steps.Count; i++)
                _db.CompleteExercise(_sessionId.Value, i, skipped: true);
        if (_sessionId.HasValue) _db.SkipSession(_sessionId.Value);
        StartNewCycle();
    }

    private void EnsureSession()
    {
        if (_sessionId.HasValue) return;
        _sessionId = _db.CreateSession(_originalDueAt, _dueAt, _snoozeCount);
    }

    private void UpdateUi()
    {
        if (_phase == AppPhase.Workout)
        {
            if (_plan is null || _stepIndex >= _plan.Steps.Count) return;
            var step = _plan.Steps[_stepIndex];
            var remain = Math.Max(0, (_phaseEndsAt - DateTimeOffset.Now).TotalSeconds);
            _exerciseTimer.Text = TimeSpan.FromSeconds(Math.Ceiling(remain)).ToString(@"mm\:ss");
            _exerciseProgress.Value = 1 - (remain / step.Seconds);
            return;
        }

        if (_phase == AppPhase.Complete) return;

        if (_phase == AppPhase.Work)
        {
            var remain = Math.Max(0, (_dueAt - DateTimeOffset.Now).TotalSeconds);
            _nowTitle.Text = _snoozeCount > 0 ? "Odroczona przerwa za" : "Następna przerwa za";
            _timerLabel.Text = FormatLongTime(remain);
            _nowSubtitle.Text = _snoozeCount > 0
                ? $"Odroczenie {_snoozeCount}/{_settings.MaxSnoozes}. Po tym czasie zacznie się {_settings.ReadySeconds}-sekundowe przygotowanie."
                : $"Po czasie dostaniesz {_settings.ReadySeconds} sekund na wstanie i przygotowanie.";
            _primaryAction.Text = "Trening teraz";
            _primaryAction.Visible = true;
            _snoozeButton.Visible = false;
            _skipSessionButton.Visible = false;
            var total = Math.Max(1, (_dueAt - _cycleStartedAt).TotalSeconds);
            _timerProgress.Value = 1 - remain / total;
        }
        else if (_phase == AppPhase.GetReady)
        {
            var remain = Math.Max(0, (_phaseEndsAt - DateTimeOffset.Now).TotalSeconds);
            _nowTitle.Text = _readyForNextExercise ? "Następne ćwiczenie za" : "Wstań. Start za";
            _timerLabel.Text = FormatLongTime(remain);
            _nowSubtitle.Text = _readyForNextExercise && _plan is not null
                ? $"{_plan.Steps[_stepIndex].Exercise.Name}. Kliknij Zacznij teraz, aby pominąć odliczanie."
                : "Możesz zacząć od razu. Snooze wraca do odliczania i zachowuje historię odroczenia.";
            _primaryAction.Text = "Zacznij teraz";
            _primaryAction.Visible = true;
            _snoozeButton.Text = $"+{_settings.SnoozeMinutes} min";
            _snoozeButton.Visible = _readyWasDue && _snoozeCount < _settings.MaxSnoozes;
            _skipSessionButton.Visible = true;
            _timerProgress.Value = 1 - remain / Math.Max(1, _settings.ReadySeconds);
        }

        _snoozeInfo.Text = _settings.MaxSnoozes == 0
            ? "Snooze wyłączony."
            : $"Snooze: {_snoozeCount}/{_settings.MaxSnoozes} wykorzystane.";
    }

    private void UpdateNowStats()
    {
        var m = _db.GetMetrics(1);
        _todayStat.Text = $"{m.Completed} / {m.Planned} sesji";

        var last = _db.GetLastCompletedFocusToday();
        _lastFocusStat.Text = last is null
            ? "Jeszcze bez ukończonej sesji."
            : $"Ostatni główny focus: {FocusName(last)}.\nNastępna sesja go pominie.";
    }

    private void RefreshHistory()
    {
        var m = _db.GetMetrics(_historyDays);
        _historyPlanned.Text = m.Planned.ToString();
        _historyCompleted.Text = $"{m.CompletionRate * 100:0}%";
        _historyDelay.Text = $"{m.AverageDelayMinutes:0.#} min";
        _historyMinutes.Text = $"{m.MovementMinutes:0.#} min";
        _historyChart.Data = _db.GetDailyStats(_historyDays);

        _history7.BackColor = _historyDays == 7 ? Theme.Accent : Theme.Raised;
        _history7.ForeColor = _historyDays == 7 ? Theme.Bg : Theme.Text;
        _history30.BackColor = _historyDays == 30 ? Theme.Accent : Theme.Raised;
        _history30.ForeColor = _historyDays == 30 ? Theme.Bg : Theme.Text;

        _historyRows.SuspendLayout();
        _historyRows.Controls.Clear();

        foreach (var s in _db.GetRecentSessions())
        {
            var row = new Panel
            {
                Width = Math.Max(720, _historyRows.ClientSize.Width - 28),
                Height = 38,
                BackColor = Theme.Panel,
                Margin = new Padding(0, 0, 0, 6)
            };
            var statusColor = s.Status == "completed" ? Theme.Good :
                s.Status is "skipped" or "interrupted" ? Theme.Bad : Theme.Warm;
            var left = Theme.Label($"{s.DueAt:dd.MM HH:mm}", 9, Theme.Muted);
            left.Location = new Point(12, 10);
            row.Controls.Add(left);

            var mid = Theme.Label(string.IsNullOrWhiteSpace(s.Focus) ? "—" : FocusName(s.Focus), 9, Theme.Soft, FontStyle.Bold);
            mid.Location = new Point(120, 10);
            row.Controls.Add(mid);

            var snooze = Theme.Label(s.SnoozeCount == 0 ? "bez snooze" : $"snooze ×{s.SnoozeCount}", 9, Theme.Muted);
            snooze.Location = new Point(300, 10);
            row.Controls.Add(snooze);

            var status = Theme.Label(StatusName(s.Status), 9, statusColor, FontStyle.Bold);
            status.Location = new Point(480, 10);
            row.Controls.Add(status);

            _historyRows.Controls.Add(row);
        }

        _historyRows.ResumeLayout();
    }

    private void SaveSettings()
    {
        _settings.WorkMinutes = (int)_workMinutes.Value;
        _settings.SnoozeMinutes = (int)_snoozeMinutes.Value;
        _settings.MaxSnoozes = (int)_maxSnoozes.Value;
        _settings.ReadySeconds = (int)_readySeconds.Value;
        _settings.WorkoutMinutes = (int)_workoutMinutes.Value;
        _settings.MaxDifficulty = (Difficulty)(_difficulty.SelectedIndex + 1);
        _settings.MasterVolume = _volume.Value;
        _settings.SoundsEnabled = _sounds.Checked;
        _settings.NotificationsEnabled = _notifications.Checked;
        _settings.StartWithWindows = _startup.Checked;
        _settings.AllowFloorExercises = _allowFloor.Checked;
        _settings.AllowWallExercises = _allowWall.Checked;
        _settings.Save(_db);
        StartupService.SetEnabled(_settings.StartWithWindows);

        _settingsSaved.Text = $"Zapisano {DateTime.Now:HH:mm}. Nowe czasy od kolejnego cyklu.";
        UpdateUi();
    }

    private void RestoreWindow()
    {
        if (!Visible) Show();
        WindowState = FormWindowState.Normal;
        ShowInTaskbar = true;
        Activate();
        BringToFront();
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (_reallyExit) return;
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            _tray.ShowBalloonTip(2500, "MoveBreak", "Aplikacja nadal działa w tle.", ToolTipIcon.Info);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Dispose();
            _tray?.Dispose();
            _audio.Stop();
            _exerciseImage?.Image?.Dispose();
        }
        base.Dispose(disposing);
    }

    private static string FormatLongTime(double seconds)
    {
        var span = TimeSpan.FromSeconds(Math.Ceiling(seconds));
        return span.TotalHours >= 1 ? span.ToString(@"hh\:mm\:ss") : span.ToString(@"mm\:ss");
    }

    private static string FocusName(string focus) => focus switch
    {
        "Legs" => "Nogi",
        "Push" => "Push / klatka",
        "Core" => "Core",
        "Posterior" => "Tył ciała",
        "Posture" => "Postawa / łopatki",
        "Circulation" => "Ruch / krążenie",
        _ => focus
    };

    private static string DifficultyName(Difficulty difficulty) => difficulty switch
    {
        Difficulty.Easy => "Łatwy",
        Difficulty.Medium => "Średni",
        Difficulty.Hard => "Trudny",
        _ => difficulty.ToString()
    };

    private static string StatusName(string status) => status switch
    {
        "completed" => "ukończona",
        "skipped" => "pominięta",
        "interrupted" => "przerwana",
        "active" => "w toku",
        "ready" => "gotowa",
        "planned" => "odroczona",
        _ => status
    };

    private static void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ErrorLog.Write(ex);
        }
    }

    private sealed class DarkMenuColors : ProfessionalColorTable
    {
        public override Color MenuItemSelected => Theme.Raised;
        public override Color MenuItemBorder => Theme.LineStrong;
        public override Color ToolStripDropDownBackground => Theme.Panel;
        public override Color ImageMarginGradientBegin => Theme.Panel;
        public override Color ImageMarginGradientMiddle => Theme.Panel;
        public override Color ImageMarginGradientEnd => Theme.Panel;
        public override Color SeparatorDark => Theme.Line;
        public override Color SeparatorLight => Theme.Line;
    }
}
