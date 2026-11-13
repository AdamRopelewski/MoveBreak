
using MoveBreak.Controls;
using MoveBreak.Models;
using MoveBreak.Services;
using System.Diagnostics;
using System.Globalization;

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
    private int _readyPhaseSeconds;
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

    private Panel _preparePage = null!;
    private Label _prepareName = null!;
    private Label _prepareMeta = null!;
    private Label _prepareInstruction = null!;
    private Label _prepareTimer = null!;
    private AccentProgressBar _prepareProgress = null!;
    private Button _prepareSnooze = null!;

    private Panel _workoutPage = null!;
    private PictureBox _exerciseImage = null!;
    private Label _missingVisualization = null!;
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
    private DarkScrollHost _historyScroll = null!;
    private FlowLayoutPanel _patternRows = null!;
    private Button _history7 = null!;
    private Button _history30 = null!;
    private DateTime _historyDate = DateTime.Today;
    private TextBox _exportFrom = null!;
    private TextBox _exportThrough = null!;
    private Button _historyExport = null!;
    private Label _historyDayTitle = null!;
    private long? _historySelectedSessionId;
    private int _historyDays = 7;

    private Panel _galleryPage = null!;
    private Panel _exerciseDetailPage = null!;
    private FlowLayoutPanel _galleryItems = null!;
    private Label _detailTitle = null!;
    private Label _detailMeta = null!;
    private Label _detailInstruction = null!;
    private Label _detailSource = null!;
    private LinkLabel _detailTechniqueLink = null!;
    private LinkLabel _detailMediaLink = null!;
    private PictureBox _detailImage = null!;
    private Label _detailMissing = null!;
    private Control _detailReturnPage = null!;

    private Panel _settingsPage = null!;
    private NumericUpDown _workMinutes = null!;
    private NumericUpDown _snoozeMinutes = null!;
    private NumericUpDown _maxSnoozes = null!;
    private NumericUpDown _readySeconds = null!;
    private NumericUpDown _transitionSeconds = null!;
    private NumericUpDown _workoutMinutes = null!;
    private ComboBox _difficulty = null!;
    private ComboBox _weekStart = null!;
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
        Icon = LoadAppIcon();
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1180, 760);
        MinimumSize = new Size(1140, 700);
        Font = Theme.Font(10);

        BuildShell();
        BuildNowPage();
        BuildPreparePage();
        BuildWorkoutPage();
        BuildHistoryPage();
        BuildGalleryPage();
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
        AddNav(sidebar, "Teraz", "now", y, () => ShowPage(_phase == AppPhase.Workout ? _workoutPage : _phase == AppPhase.GetReady ? _preparePage : _nowPage)); y += 50;
        AddNav(sidebar, "Historia", "history", y, () => { RefreshHistory(); ShowPage(_historyPage); }); y += 50;
        AddNav(sidebar, "Ćwiczenia", "gallery", y, () => ShowPage(_galleryPage)); y += 50;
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
        var key = page == _historyPage || page == _exerciseDetailPage && _detailReturnPage == _historyPage ? "history" : page == _galleryPage || page == _exerciseDetailPage ? "gallery" : page == _settingsPage ? "settings" : "now";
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
            Size = new Size(610, 460)
        };
        _nowPage.Controls.Add(mainCard);

        _nowTitle = Theme.Label("Następna przerwa za", 12, Theme.Muted, FontStyle.Bold);
        _nowTitle.Location = new Point(28, 30);
        mainCard.Controls.Add(_nowTitle);

        _timerLabel = Theme.Label("30:00", 54, Theme.Text, FontStyle.Bold);
        _timerLabel.Location = new Point(24, 66);
        _timerLabel.AutoSize = false;
        _timerLabel.Size = new Size(540, 110);
        mainCard.Controls.Add(_timerLabel);

        _nowSubtitle = Theme.Label("Po czasie dostaniesz 60 sekund na wstanie i przygotowanie.", 10, Theme.Soft);
        _nowSubtitle.AutoSize = false;
        _nowSubtitle.Size = new Size(535, 48);
        _nowSubtitle.Location = new Point(30, 180);
        mainCard.Controls.Add(_nowSubtitle);

        _timerProgress = new AccentProgressBar
        {
            Location = new Point(30, 238),
            Width = 530
        };
        mainCard.Controls.Add(_timerProgress);

        _primaryAction = Theme.Button("Trening teraz", true);
        _primaryAction.Size = new Size(190, 44);
        _primaryAction.Location = new Point(30, 274);
        _primaryAction.Click += (_, _) => PrimaryAction();
        mainCard.Controls.Add(_primaryAction);

        _snoozeButton = Theme.Button("+10 min");
        _snoozeButton.Size = new Size(150, 44);
        _snoozeButton.Location = new Point(230, 274);
        _snoozeButton.Visible = false;
        _snoozeButton.Click += (_, _) => Snooze();
        mainCard.Controls.Add(_snoozeButton);

        _skipSessionButton = Theme.Button("Pomiń sesję");
        _skipSessionButton.Size = new Size(150, 44);
        _skipSessionButton.Location = new Point(390, 274);
        _skipSessionButton.Visible = false;
        _skipSessionButton.Click += (_, _) => SkipSession();
        mainCard.Controls.Add(_skipSessionButton);

        _snoozeInfo = Theme.Label("", 9, Theme.Dim);
        _snoozeInfo.Location = new Point(31, 336);
        mainCard.Controls.Add(_snoozeInfo);

        var hint = Theme.Label("Cel: przerwać siedzenie, a nie zrobić HIIT co pół godziny.", 9.5f, Theme.Muted);
        hint.AutoSize = false;
        hint.Height = 48;
        hint.Location = new Point(31, 380);
        mainCard.Controls.Add(hint);
        mainCard.Resize += (_, _) =>
        {
            _nowSubtitle.Width = Math.Max(0, mainCard.ClientSize.Width - 60);
            _timerLabel.Width = Math.Max(0, mainCard.ClientSize.Width - 50);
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
        _lastFocusStat.Size = new Size(228, 72);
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
            Location = new Point(680, 0),
            Size = new Size(220, 56),
            Anchor = AnchorStyles.Top | AnchorStyles.Right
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
            _confetti.Left = width - _confetti.Width;
        };
    }

    private void BuildPreparePage()
    {
        _preparePage = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Visible = false };
        _content.Controls.Add(_preparePage);

        var card = new CardPanel { Size = new Size(680, 500) };
        _preparePage.Controls.Add(card);

        var title = Theme.Label("Przygotowanie", 14, Theme.Accent, FontStyle.Bold);
        title.Location = new Point(32, 24);
        card.Controls.Add(title);

        _prepareName = Theme.Label("", 24, Theme.Text, FontStyle.Bold);
        _prepareName.AutoSize = false;
        _prepareName.SetBounds(32, 66, 616, 68);
        card.Controls.Add(_prepareName);

        _prepareMeta = Theme.Label("", 10, Theme.Accent, FontStyle.Bold);
        _prepareMeta.Location = new Point(34, 142);
        card.Controls.Add(_prepareMeta);

        _prepareInstruction = Theme.Label("", 11, Theme.Soft);
        _prepareInstruction.AutoSize = false;
        _prepareInstruction.SetBounds(34, 184, 612, 82);
        card.Controls.Add(_prepareInstruction);

        _prepareTimer = Theme.Label("01:00", 52, Theme.Text, FontStyle.Bold);
        _prepareTimer.AutoSize = false;
        _prepareTimer.TextAlign = ContentAlignment.MiddleCenter;
        _prepareTimer.SetBounds(32, 276, 616, 94);
        card.Controls.Add(_prepareTimer);

        _prepareProgress = new AccentProgressBar { Location = new Point(34, 382), Width = 612 };
        card.Controls.Add(_prepareProgress);

        var start = Theme.Button("Zacznij teraz", true);
        start.SetBounds(34, 414, 190, 46);
        start.Click += (_, _) => BeginWorkout();
        card.Controls.Add(start);

        _prepareSnooze = Theme.Button("Odłóż");
        _prepareSnooze.SetBounds(240, 414, 180, 46);
        _prepareSnooze.Click += (_, _) => Snooze();
        card.Controls.Add(_prepareSnooze);

        var skip = Theme.Button("Pomiń sesję");
        skip.SetBounds(436, 414, 210, 46);
        skip.Click += (_, _) => SkipSession();
        card.Controls.Add(skip);

        _preparePage.Resize += (_, _) =>
        {
            card.Left = Math.Max(0, (_preparePage.ClientSize.Width - card.Width) / 2);
            card.Top = Math.Max(0, (_preparePage.ClientSize.Height - card.Height) / 2);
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
            Size = new Size(520, 510)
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

        _missingVisualization = Theme.Label("Brak wizualizacji", 16, Theme.Muted, FontStyle.Bold);
        _missingVisualization.AutoSize = false;
        _missingVisualization.TextAlign = ContentAlignment.MiddleCenter;
        _missingVisualization.Dock = DockStyle.Fill;
        _missingVisualization.Visible = false;
        mediaCard.Controls.Add(_missingVisualization);

        var detailCard = new CardPanel
        {
            Location = new Point(540, 78),
            Size = new Size(360, 510)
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
        _exerciseTimer.AutoSize = false;
        _exerciseTimer.SetBounds(22, 270, 290, 62);
        detailCard.Controls.Add(_exerciseTimer);

        _exerciseProgress = new AccentProgressBar
        {
            Location = new Point(22, 338),
            Width = 314,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        detailCard.Controls.Add(_exerciseProgress);

        _previousExerciseButton = Theme.Button("Poprzednie");
        _previousExerciseButton.Size = new Size(132, 48);
        _previousExerciseButton.Location = new Point(22, 366);
        _previousExerciseButton.Click += (_, _) => PreviousExercise();
        detailCard.Controls.Add(_previousExerciseButton);

        var next = Theme.Button("Gotowe /\nnastępne", true);
        next.Size = new Size(170, 48);
        next.Location = new Point(166, 366);
        next.Click += (_, _) => AdvanceExercise(skipped: false);
        detailCard.Controls.Add(next);

        var stop = Theme.Button("Zakończ sesję");
        stop.Size = new Size(314, 44);
        stop.Location = new Point(22, 422);
        stop.Click += (_, _) => SkipRemainingWorkout();
        detailCard.Controls.Add(stop);

        _sourceLink = new LinkLabel
        {
            Text = "Technika / źródło",
            AutoSize = true,
            Location = new Point(22, 472),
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
            var height = Math.Max(510, _workoutPage.ClientSize.Height - 78);
            var mediaWidth = (width - 20) / 2;
            mediaCard.SetBounds(0, 78, mediaWidth, height);
            detailCard.SetBounds(mediaWidth + 20, 78, width - mediaWidth - 20, height);
            _exerciseImage.SetBounds(22, 22, mediaCard.ClientSize.Width - 44, mediaCard.ClientSize.Height - 44);
            _exerciseName.Width = detailCard.ClientSize.Width - 44;
            _exerciseInstruction.Width = detailCard.ClientSize.Width - 44;
            _exerciseTimer.Width = detailCard.ClientSize.Width - 44;
            _exerciseProgress.Width = detailCard.ClientSize.Width - 48;
            var innerWidth = detailCard.ClientSize.Width - 44;
            _previousExerciseButton.Width = (innerWidth - 12) / 2;
            next.SetBounds(22 + _previousExerciseButton.Width + 12, 366, innerWidth - _previousExerciseButton.Width - 12, 48);
            stop.Width = innerWidth;
        };
    }

    private void BuildHistoryPage()
    {
        _historyPage = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Visible = false };
        _content.Controls.Add(_historyPage);

        var header = Theme.Label("Historia", 22, Theme.Text, FontStyle.Bold);
        header.Location = new Point(0, 0);
        _historyPage.Controls.Add(header);

        _history7 = Theme.Button("Ten tydzień", true);
        _history7.Size = new Size(160, 36);
        _history7.Location = new Point(620, 2);
        _history7.Padding = Padding.Empty;
        _history7.TextAlign = ContentAlignment.MiddleCenter;
        _history7.Click += (_, _) => { _historyDays = 7; RefreshHistory(); };
        _historyPage.Controls.Add(_history7);

        _history30 = Theme.Button("30 dni");
        _history30.Size = new Size(90, 36);
        _history30.Location = new Point(790, 2);
        _history30.Padding = Padding.Empty;
        _history30.TextAlign = ContentAlignment.MiddleCenter;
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
        var delayTip = new ToolTip();
        Disposed += (_, _) => delayTip.Dispose();
        delayTip.SetToolTip(_historyDelay.Parent!, "Średni czas od planowanej przerwy do startu rozpoczętych sesji. Wcześniejszy start liczy się jako 0 min.");
        delayTip.SetToolTip(_historyDelay, "Średni czas od planowanej przerwy do startu rozpoczętych sesji. Wcześniejszy start liczy się jako 0 min.");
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
        _historyChart.DaySelected += (_, day) =>
        {
            _historyDate = day.Date;
            _historySelectedSessionId = null;
            RefreshHistoryRows();
        };

        var patternCard = new CardPanel { Location = new Point(570, 195), Size = new Size(330, 220) };
        _historyPage.Controls.Add(patternCard);
        var patternTitle = Theme.Label("Wzorce ruchu: ukończone ćwiczenia", 10, Theme.Text, FontStyle.Bold);
        patternTitle.SetBounds(14, 12, 300, 24);
        patternTitle.AutoSize = false;
        patternCard.Controls.Add(patternTitle);
        var patternNote = Theme.Label("Obejmuje przerwane sesje. Minuty dotyczą ukończonych sesji.", 8, Theme.Muted);
        patternNote.SetBounds(14, 37, 300, 38);
        patternNote.AutoSize = false;
        patternCard.Controls.Add(patternNote);
        _patternRows = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Theme.Panel };
        var patternScroll = new DarkScrollHost(_patternRows) { Location = new Point(14, 78), Size = new Size(300, 128), BackColor = Theme.Panel };
        patternCard.Controls.Add(patternScroll);

        _historyDayTitle = Theme.Label("Sesje z dnia", 12, Theme.Text, FontStyle.Bold);
        _historyDayTitle.Location = new Point(0, 445);
        _historyPage.Controls.Add(_historyDayTitle);

        var exportFromLabel = Theme.Label("Od", 9, Theme.Muted);
        exportFromLabel.SetBounds(364, 449, 25, 22);
        _historyPage.Controls.Add(exportFromLabel);
        _exportFrom = ExportDateField(Database.HistoryStartDate(DateTime.Today, _historyDays, _settings.WeekStart));
        _exportFrom.SetBounds(392, 441, 105, 28);
        _historyPage.Controls.Add(_exportFrom);
        var exportThroughLabel = Theme.Label("Do", 9, Theme.Muted);
        exportThroughLabel.SetBounds(505, 449, 25, 22);
        _historyPage.Controls.Add(exportThroughLabel);
        _exportThrough = ExportDateField(DateTime.Today);
        _exportThrough.SetBounds(533, 441, 105, 28);
        _historyPage.Controls.Add(_exportThrough);

        _historyExport = Theme.Button("Eksport JSON");
        _historyExport.SetBounds(755, 438, 145, 36);
        _historyExport.Click += (_, _) => ExportHistory();
        _historyPage.Controls.Add(_historyExport);

        _historyRows = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = Theme.Bg
        };
        _historyScroll = new DarkScrollHost(_historyRows)
        {
            Location = new Point(0, 490),
            Size = new Size(900, 130)
        };
        _historyPage.Controls.Add(_historyScroll);

        _historyPage.Resize += (_, _) =>
        {
            var width = _historyPage.ClientSize.Width;
            _history7.Left = width - 260;
            _history30.Left = width - 90;
            _historyExport.Left = width - _historyExport.Width;
            exportThroughLabel.Left = _historyExport.Left - 244;
            _exportThrough.Left = exportThroughLabel.Left + 28;
            exportFromLabel.Left = exportThroughLabel.Left - 141;
            _exportFrom.Left = exportFromLabel.Left + 28;
            metrics.Width = width;
            chartCard.Width = Math.Max(400, (int)(width * 0.60));
            patternCard.SetBounds(chartCard.Right + 12, 195, width - chartCard.Width - 12, 220);
            _historyChart.Width = chartCard.ClientSize.Width - 28;
            patternTitle.Width = Math.Max(0, patternCard.ClientSize.Width - 28);
            patternNote.Width = patternTitle.Width;
            patternScroll.Width = patternTitle.Width;
            _historyScroll.SetBounds(0, 490, width, Math.Max(100, _historyPage.ClientSize.Height - 490));
            foreach (Control row in _historyRows.Controls) row.Width = Math.Max(0, width - 28);
        };
    }

    private static TextBox ExportDateField(DateTime value) => new()
    {
        Text = value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        BackColor = Theme.Field,
        ForeColor = Theme.Text,
        BorderStyle = BorderStyle.FixedSingle,
        Font = Theme.Font(9),
        TextAlign = HorizontalAlignment.Center
    };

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

        var scrollContent = new Panel { BackColor = Theme.Bg };
        var scroll = new DarkScrollHost(scrollContent)
        {
            Location = new Point(0, 60),
            Size = new Size(_settingsPage.ClientSize.Width, Math.Max(0, _settingsPage.ClientSize.Height - 60)),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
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
        scrollContent.Controls.Add(card);

        var y = 18;
        _workMinutes = AddNumber(card, "Interwał pracy", "Minuty do kolejnej przerwy.", AppSettings.MinWorkMinutes, AppSettings.MaxWorkMinutes, _settings.WorkMinutes, ref y);
        _snoozeMinutes = AddNumber(card, "Snooze", "Ile minut dodaje jedno odroczenie.", AppSettings.MinSnoozeMinutes, AppSettings.MaxSnoozeMinutes, _settings.SnoozeMinutes, ref y);
        _maxSnoozes = AddNumber(card, "Maks. snooze", $"Ile razy można odroczyć jedną przerwę. Twardy limit: {AppSettings.MaxMaxSnoozes}.", AppSettings.MinMaxSnoozes, AppSettings.MaxMaxSnoozes, _settings.MaxSnoozes, ref y);
        _readySeconds = AddNumber(card, "Przygotowanie", "Odliczanie przed sesją.", AppSettings.MinReadySeconds, AppSettings.MaxReadySeconds, _settings.ReadySeconds, ref y);
        _transitionSeconds = AddNumber(card, "Przerwa między ćwiczeniami", "Odliczanie przed kolejnym ćwiczeniem.", AppSettings.MinTransitionSeconds, AppSettings.MaxTransitionSeconds, _settings.TransitionSeconds, ref y);
        _workoutMinutes = AddNumber(card, "Długość sesji", "Liczba około minutowych ćwiczeń w sesji.", AppSettings.MinWorkoutMinutes, AppSettings.MaxWorkoutMinutes, _settings.WorkoutMinutes, ref y);

        AddRowText(card, "Początek tygodnia", "Układ wykresu dla bieżącego tygodnia.", y);
        _weekStart = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = Theme.Field,
            ForeColor = Theme.Text,
            FlatStyle = FlatStyle.Flat,
            Font = Theme.Font(10),
            Location = new Point(460, y + 7),
            Width = 200
        };
        _weekStart.Items.AddRange(["Poniedziałek", "Wtorek", "Środa", "Czwartek", "Piątek", "Sobota", "Niedziela"]);
        _weekStart.SelectedIndex = ((int)_settings.WeekStart + 6) % 7;
        card.Controls.Add(_weekStart);
        y += 62;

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
        _allowWall = AddCheck(card, "Ćwiczenia przy ścianie", "Uwzględnij ćwiczenia z oparciem o ścianę.", _settings.AllowWallExercises, ref y);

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
        scroll.Resize += (_, _) => card.Width = Math.Max(720, scroll.ClientSize.Width - 16);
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
            Icon = Icon,
            Text = "MoveBreak",
            Visible = true,
            ContextMenuStrip = menu
        };
        _tray.DoubleClick += (_, _) => RestoreWindow();
    }

    private static Icon LoadAppIcon()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "movebreak.ico");
        if (File.Exists(path))
        {
            try { return new Icon(path); }
            catch (Exception ex) { ErrorLog.Write(ex); }
        }

        return Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application;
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
        ShowPage(_phase == AppPhase.GetReady ? _preparePage : _nowPage);
    }

    private void EnterReady(bool fromDue)
    {
        if (_phase == AppPhase.Workout) return;

        if (_plan is null)
        {
            try { _plan = _scheduler.Build(_settings); }
            catch (InvalidOperationException ex)
            {
                MessageBox.Show(ex.Message, "MoveBreak", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                StartNewCycle();
                return;
            }
        }

        EnsureSession();
        _phase = AppPhase.GetReady;
        _readyWasDue = fromDue;
        _readyPhaseSeconds = _settings.ReadyPhaseSeconds(_readyForNextExercise);
        _phaseEndsAt = DateTimeOffset.Now.AddSeconds(_readyPhaseSeconds);

        if (!_readyForNextExercise && _settings.SoundsEnabled) _audio.PlayBreak(_settings.MasterVolume);
        if (fromDue)
        {
            if (_settings.NotificationsEnabled)
                _tray.ShowBalloonTip(5000, "MoveBreak", $"Czas wstać. Trening ruszy za {_readyPhaseSeconds} s.", ToolTipIcon.Info);
            RestoreWindow();
        }

        ShowPage(_preparePage);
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

        if (_plan is null) return;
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

        var path = string.IsNullOrEmpty(step.Exercise.MediaFile)
            ? null
            : Path.Combine(AppContext.BaseDirectory, "Assets", "Exercises", step.Exercise.MediaFile);
        try
        {
            var old = _exerciseImage.Image;
            _exerciseImage.Image = path is not null && File.Exists(path) ? Image.FromFile(path) : null;
            old?.Dispose();
        }
        catch (Exception ex)
        {
            ErrorLog.Write(ex);
            _exerciseImage.Image?.Dispose();
            _exerciseImage.Image = null;
        }
        _exerciseImage.Visible = _exerciseImage.Image is not null;
        _missingVisualization.Visible = _exerciseImage.Image is null;
        if (_missingVisualization.Visible) _missingVisualization.BringToFront();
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
            if (_plan is not null && _stepIndex < _plan.Steps.Count)
            {
                var exercise = _plan.Steps[_stepIndex].Exercise;
                _prepareName.Text = exercise.Name;
                _prepareMeta.Text = $"{DifficultyName(exercise.Difficulty)}  •  {FocusName(exercise.Focus)}  •  Cel: {exercise.Suggested}";
                _prepareInstruction.Text = exercise.Instruction;
            }
            _prepareTimer.Text = FormatLongTime(remain);
            _prepareProgress.Value = 1 - remain / Math.Max(1, _readyPhaseSeconds);
            _prepareSnooze.Text = $"+{_settings.SnoozeMinutes} min";
            _prepareSnooze.Visible = _readyWasDue && _snoozeCount < _settings.MaxSnoozes;
            return;
        }

        _snoozeInfo.Text = _settings.MaxSnoozes == 0
            ? "Snooze wyłączony."
            : $"Snooze: {_snoozeCount}/{_settings.MaxSnoozes} wykorzystane.";
    }

    private void UpdateNowStats()
    {
        var m = _db.GetMetrics(1);
        _todayStat.Text = $"{m.Completed} / {m.Planned} sesji";

        try
        {
            var now = DateTimeOffset.Now;
            var next = FocusName(_scheduler.Build(_settings, now).Focus);
            var last = _db.GetLastCompletedFocus(now);
            _lastFocusStat.Text = last is null
                ? $"Następny główny focus: {next}."
                : $"Ostatni (24 h): {FocusName(last)}.\nNastępny: {next}.";
        }
        catch (InvalidOperationException)
        {
            _lastFocusStat.Text = "Brak ćwiczeń dla tych ustawień.";
        }
    }

    private void RefreshHistory()
    {
        var m = _db.GetMetrics(_historyDays, _settings.WeekStart);
        _historyPlanned.Text = m.Planned.ToString();
        _historyCompleted.Text = $"{m.CompletionRate * 100:0}%";
        _historyDelay.Text = $"{m.AverageDelayMinutes:0.#} min";
        _historyMinutes.Text = $"{m.MovementMinutes:0.#} min";
        _historyChart.Data = _db.GetDailyStats(_historyDays, _settings.WeekStart);
        _patternRows.SuspendLayout();
        foreach (Control row in _patternRows.Controls.Cast<Control>().ToArray()) row.Dispose();
        var patterns = _db.GetPatternCounts(_historyDays, _settings.WeekStart, DateTime.Today);
        if (patterns.Count == 0)
            _patternRows.Controls.Add(Theme.Label("Brak ukończonych ćwiczeń w tym okresie", 9, Theme.Muted));
        else
            foreach (var (pattern, count) in patterns.OrderBy(x => x.Key))
                _patternRows.Controls.Add(Theme.Label($"{PatternName(pattern)}: {count}", 9, Theme.Text));
        _patternRows.ResumeLayout();

        SetHistoryButtonState(_history7, _historyDays == 7);
        SetHistoryButtonState(_history30, _historyDays == 30);
        _historyChart.SelectedDay = _historyDate;
        RefreshHistoryRows();
    }

    private static string PatternName(MovementPattern pattern) => pattern switch
    {
        MovementPattern.Locomotion => "Przemieszczanie", MovementPattern.CalfRaise => "Wspięcia na palce",
        MovementPattern.Squat => "Przysiad", MovementPattern.Lunge => "Wykrok", MovementPattern.Hinge => "Zawias biodrowy",
        MovementPattern.Push => "Pchanie", MovementPattern.Pull => "Przyciąganie", MovementPattern.Core => "Stabilizacja tułowia",
        MovementPattern.Scapular => "Ruch łopatek", MovementPattern.Mobility => "Mobilność", MovementPattern.ArmMovement => "Ruch ramion",
        _ => "Brak klasyfikacji"
    };

    private static void SetHistoryButtonState(Button button, bool selected)
    {
        button.BackColor = selected ? Theme.Accent : Theme.Raised;
        button.ForeColor = selected ? Theme.Bg : Theme.Text;
        button.FlatAppearance.MouseOverBackColor = selected ? Theme.Accent : Theme.Raised;
        button.FlatAppearance.MouseDownBackColor = selected ? Theme.Accent2 : Theme.Field;
    }

    private void RefreshHistoryRows()
    {
        _historyRows.SuspendLayout();
        foreach (Control row in _historyRows.Controls.Cast<Control>().ToArray()) row.Dispose();
        _historyDayTitle.Text = $"Sesje z dnia {_historyDate:dd.MM.yyyy}";
        _historyChart.SelectedDay = _historyDate;
        var sessions = _db.GetSessionsInDateRange(_historyDate, _historyDate);
        if (sessions.Count == 0)
        {
            var empty = Theme.Label("Brak sesji w tym dniu.", 10, Theme.Muted);
            empty.Margin = new Padding(12, 12, 0, 0);
            _historyRows.Controls.Add(empty);
        }
        foreach (var session in sessions)
        {
            var expanded = _historySelectedSessionId == session.Id;
            IReadOnlyList<SessionExerciseSummary> exercises = expanded ? _db.GetSessionExercises(session.Id) : [];
            var width = Math.Max(600, _historyRows.ClientSize.Width - 28);
            var row = new Panel
            {
                Width = width,
                Height = 42 + (expanded ? 30 + Math.Max(1, exercises.Count) * 30 + 8 : 0),
                BackColor = Theme.Panel,
                Margin = new Padding(0, 0, 0, 6)
            };
            var heading = Theme.Button($"{session.DueAt:HH:mm}    {FocusName(session.Focus)}    {StatusName(session.Status)}    {(expanded ? "▴" : "▾")}");
            heading.TextAlign = ContentAlignment.MiddleLeft;
            heading.Padding = new Padding(12, 0, 0, 0);
            heading.FlatAppearance.BorderSize = 0;
            heading.SetBounds(0, 0, width, 40);
            heading.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            heading.Click += (_, _) =>
            {
                _historySelectedSessionId = expanded ? null : session.Id;
                RefreshHistoryRows();
            };
            row.Controls.Add(heading);
            if (expanded)
            {
                var table = new TableLayoutPanel
                {
                    Location = new Point(12, 42),
                    Size = new Size(width - 24, 30 + Math.Max(1, exercises.Count) * 30),
                    Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                    ColumnCount = 4,
                    RowCount = Math.Max(1, exercises.Count) + 1,
                    BackColor = Theme.Panel,
                    Margin = Padding.Empty,
                    Padding = Padding.Empty
                };
                table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 38));
                table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
                table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 75));
                for (var tableRow = 0; tableRow < table.RowCount; tableRow++)
                    table.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
                var titles = new[] { "#", "Ćwiczenie", "Status", "Czas" };
                for (var col = 0; col < 4; col++)
                {
                    var title = Theme.Label(titles[col], 8, Theme.Muted, FontStyle.Bold);
                    title.Dock = DockStyle.Fill;
                    title.TextAlign = ContentAlignment.MiddleLeft;
                    table.Controls.Add(title, col, 0);
                }
                if (exercises.Count == 0)
                {
                    var empty = Theme.Label("Brak zapisanych ćwiczeń.", 9, Theme.Muted);
                    table.Controls.Add(empty, 1, 1);
                }
                for (var index = 0; index < exercises.Count; index++)
                {
                    var exercise = exercises[index];
                    var definition = ExerciseCatalog.All.FirstOrDefault(x => x.Key == exercise.ExerciseKey);
                    var name = definition?.Name ?? exercise.ExerciseKey;
                    var state = exercise.Skipped ? "pominięte" : exercise.Completed ? "ukończone" : exercise.StartedAt.HasValue ? "rozpoczęte" : "planowane";
                    var cells = new[] { (exercise.Ordinal + 1).ToString(), name, state, $"{exercise.SecondsPlanned} s" };
                    for (var col = 0; col < 4; col++)
                    {
                        var cell = Theme.Button(cells[col]);
                        cell.Dock = DockStyle.Fill;
                        cell.Margin = new Padding(0, 1, 3, 1);
                        cell.Padding = new Padding(4, 0, 0, 0);
                        cell.TextAlign = ContentAlignment.MiddleLeft;
                        cell.Font = Theme.Font(9);
                        cell.FlatAppearance.BorderSize = 0;
                        cell.Click += (_, _) => ShowExerciseDetail(definition, exercise.ExerciseKey, _historyPage);
                        table.Controls.Add(cell, col, index + 1);
                    }
                }
                row.Controls.Add(table);
            }
            _historyRows.Controls.Add(row);
        }
        _historyRows.ResumeLayout();
    }

    private void BuildGalleryPage()
    {
        _galleryPage = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Visible = false };
        _content.Controls.Add(_galleryPage);
        var header = Theme.Label("Ćwiczenia", 22, Theme.Text, FontStyle.Bold);
        header.Location = new Point(0, 0);
        _galleryPage.Controls.Add(header);
        var count = Theme.Label($"{ExerciseCatalog.All.Count} ćwiczenia • wybierz, aby zobaczyć szczegóły", 9, Theme.Muted);
        count.Location = new Point(0, 47);
        _galleryPage.Controls.Add(count);
        _galleryItems = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, WrapContents = true, BackColor = Theme.Bg,
            Padding = new Padding(0, 0, SystemInformation.VerticalScrollBarWidth, 0) };
        var galleryScroll = new DarkScrollHost(_galleryItems) { Location = new Point(0, 84) };
        _galleryPage.Controls.Add(galleryScroll);
        _galleryPage.Resize += (_, _) => galleryScroll.SetBounds(0, 84, _galleryPage.ClientSize.Width, Math.Max(100, _galleryPage.ClientSize.Height - 84));
        foreach (var exercise in ExerciseCatalog.All)
        {
            var tile = new CardPanel { Size = new Size(216, 255), Margin = new Padding(0, 0, 12, 12) };
            var picture = new PictureBox { Location = new Point(12, 12), Size = new Size(192, 150), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Theme.Panel };
            picture.Disposed += (_, _) => picture.Image?.Dispose();
            LoadOwnedImage(picture, exercise.MediaFile);
            tile.Controls.Add(picture);
            if (picture.Image is null)
            {
                var missing = Theme.Label("Brak wizualizacji", 9, Theme.Muted);
                missing.SetBounds(35, 73, 170, 30);
                missing.AutoSize = false;
                missing.TextAlign = ContentAlignment.MiddleCenter;
                tile.Controls.Add(missing);
            }
            var name = Theme.Label(exercise.Name, 10, Theme.Text, FontStyle.Bold);
            name.SetBounds(12, 170, 190, 42);
            name.AutoSize = false;
            tile.Controls.Add(name);
            var meta = Theme.Label($"{DifficultyName(exercise.Difficulty)} • {FocusName(exercise.Focus)}", 8.5f, Theme.Accent);
            meta.SetBounds(12, 213, 190, 30);
            meta.AutoSize = false;
            tile.Controls.Add(meta);
            foreach (Control item in tile.Controls) { item.Cursor = Cursors.Hand; item.Click += (_, _) => ShowExerciseDetail(exercise, exercise.Key, _galleryPage); }
            tile.Cursor = Cursors.Hand;
            tile.Click += (_, _) => ShowExerciseDetail(exercise, exercise.Key, _galleryPage);
            _galleryItems.Controls.Add(tile);
        }

        _exerciseDetailPage = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Visible = false };
        _content.Controls.Add(_exerciseDetailPage);
        var back = Theme.Button("← Wróć");
        back.SetBounds(0, 0, 110, 38);
        back.Click += (_, _) => ShowPage(_detailReturnPage);
        _exerciseDetailPage.Controls.Add(back);
        _detailTitle = Theme.Label("", 22, Theme.Text, FontStyle.Bold);
        _detailTitle.AutoSize = false;
        _detailTitle.SetBounds(0, 58, 900, 42);
        _exerciseDetailPage.Controls.Add(_detailTitle);
        _detailMeta = Theme.Label("", 10, Theme.Accent);
        _detailMeta.AutoSize = false;
        _detailMeta.SetBounds(0, 107, 900, 32);
        _exerciseDetailPage.Controls.Add(_detailMeta);
        _detailImage = new PictureBox { Location = new Point(0, 155), Size = new Size(430, 430), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Theme.Panel };
        _detailImage.Disposed += (_, _) => _detailImage.Image?.Dispose();
        _exerciseDetailPage.Controls.Add(_detailImage);
        _detailMissing = Theme.Label("Brak wizualizacji", 11, Theme.Muted);
        _detailMissing.AutoSize = false;
        _detailMissing.SetBounds(110, 354, 210, 32);
        _detailMissing.TextAlign = ContentAlignment.MiddleCenter;
        _exerciseDetailPage.Controls.Add(_detailMissing);
        _detailInstruction = Theme.Label("", 11, Theme.Text);
        _detailInstruction.SetBounds(460, 155, 425, 150);
        _detailInstruction.AutoSize = false;
        _exerciseDetailPage.Controls.Add(_detailInstruction);
        _detailSource = Theme.Label("", 9, Theme.Muted);
        _detailSource.SetBounds(460, 320, 425, 140);
        _detailSource.AutoSize = false;
        _exerciseDetailPage.Controls.Add(_detailSource);
        _detailTechniqueLink = DetailLink("Źródło techniki", 460, 475);
        _detailMediaLink = DetailLink("Źródło animacji", 460, 505);
        _exerciseDetailPage.Resize += (_, _) =>
        {
            var mediaWidth = Math.Max(300, (_exerciseDetailPage.ClientSize.Width - 24) / 2);
            _detailImage.Width = mediaWidth;
            _detailImage.Height = Math.Max(260, Math.Min(430, _exerciseDetailPage.ClientSize.Height - 180));
            _detailMissing.SetBounds(_detailImage.Left + (_detailImage.Width - _detailMissing.Width) / 2,
                _detailImage.Top + (_detailImage.Height - _detailMissing.Height) / 2, _detailMissing.Width, _detailMissing.Height);
            var textX = mediaWidth + 24;
            var textWidth = Math.Max(200, _exerciseDetailPage.ClientSize.Width - textX);
            foreach (var control in new Control[] { _detailInstruction, _detailSource, _detailTechniqueLink, _detailMediaLink }) { control.Left = textX; control.Width = textWidth; }
        };
    }

    private LinkLabel DetailLink(string label, int x, int y)
    {
        var link = new LinkLabel { Text = label, Location = new Point(x, y), AutoSize = true, LinkColor = Theme.Teal, ActiveLinkColor = Theme.Accent };
        link.LinkClicked += (_, _) =>
        {
            if (link.Tag is string url && Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps)
                OpenUrl(uri.ToString());
        };
        _exerciseDetailPage.Controls.Add(link);
        return link;
    }

    private void ShowExerciseDetail(ExerciseDefinition? exercise, string key, Control returnPage)
    {
        _detailReturnPage = returnPage;
        _detailTitle.Text = exercise?.Name ?? key;
        _detailMeta.Text = exercise is null ? "Ćwiczenie z zapisanej sesji" : $"{DifficultyName(exercise.Difficulty)} • {FocusName(exercise.Focus)}";
        _detailInstruction.Text = exercise is null ? "Brak danych w obecnym katalogu ćwiczeń." : $"Cel: {exercise.Suggested}\n\n{exercise.Instruction}";
        _detailSource.Text = exercise is null ? "" : $"Wymaga podłogi: {(exercise.RequiresFloor ? "tak" : "nie")}\nWymaga ściany: {(exercise.RequiresWall ? "tak" : "nie")}\nAutor animacji: {(!string.IsNullOrEmpty(exercise.MediaAuthor) ? exercise.MediaAuthor : "—")}\nLicencja animacji: {(!string.IsNullOrEmpty(exercise.MediaLicense) ? exercise.MediaLicense : "—")}";
        _detailTechniqueLink.Tag = exercise?.TechniqueSourceUrl;
        _detailMediaLink.Tag = exercise?.MediaSourceUrl;
        _detailTechniqueLink.Visible = !string.IsNullOrEmpty(exercise?.TechniqueSourceUrl);
        _detailMediaLink.Visible = !string.IsNullOrEmpty(exercise?.MediaSourceUrl);
        LoadOwnedImage(_detailImage, exercise?.MediaFile ?? "");
        _detailMissing.Visible = _detailImage.Image is null;
        if (_detailMissing.Visible) _detailMissing.BringToFront();
        ShowPage(_exerciseDetailPage);
    }

    private static void LoadOwnedImage(PictureBox picture, string mediaFile)
    {
        var old = picture.Image;
        picture.Image = null;
        old?.Dispose();
        if (string.IsNullOrEmpty(mediaFile)) return;
        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "Exercises", mediaFile);
        try { if (File.Exists(path)) picture.Image = Image.FromFile(path); }
        catch (Exception ex) { ErrorLog.Write(ex); }
    }

    private void ExportHistory()
    {
        if (!DateOnly.TryParseExact(_exportFrom.Text.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var from) ||
            !DateOnly.TryParseExact(_exportThrough.Text.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var through))
        {
            MessageBox.Show(this, "Wpisz daty w formacie RRRR-MM-DD.", "Zakres dat", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (from > through)
        {
            MessageBox.Show(this, "Data początkowa jest późniejsza niż końcowa.", "Zakres dat", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        using var file = new SaveFileDialog { Filter = "JSON (*.json)|*.json", FileName = $"movebreak-{from:yyyyMMdd}-{through:yyyyMMdd}.json", AddExtension = true };
        if (file.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            File.WriteAllText(file.FileName, _db.ExportHistory(from, through));
        }
        catch (Exception ex)
        {
            ErrorLog.Write(ex);
            MessageBox.Show(this, ex.Message, "Eksport historii", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void SaveSettings()
    {
        _settings.WorkMinutes = (int)_workMinutes.Value;
        _settings.SnoozeMinutes = (int)_snoozeMinutes.Value;
        _settings.MaxSnoozes = (int)_maxSnoozes.Value;
        _settings.ReadySeconds = (int)_readySeconds.Value;
        _settings.TransitionSeconds = (int)_transitionSeconds.Value;
        _settings.WorkoutMinutes = (int)_workoutMinutes.Value;
        _settings.MaxDifficulty = (Difficulty)(_difficulty.SelectedIndex + 1);
        _settings.MasterVolume = _volume.Value;
        _settings.SoundsEnabled = _sounds.Checked;
        _settings.NotificationsEnabled = _notifications.Checked;
        _settings.StartWithWindows = _startup.Checked;
        _settings.AllowFloorExercises = _allowFloor.Checked;
        _settings.AllowWallExercises = _allowWall.Checked;
        _settings.WeekStart = (DayOfWeek)((_weekStart.SelectedIndex + 1) % 7);
        _settings.Save(_db);
        StartupService.SetEnabled(_settings.StartWithWindows);

        _settingsSaved.Text = $"Zapisano {DateTime.Now:HH:mm}. Nowe czasy od kolejnego cyklu.";
        RefreshHistory();
        UpdateNowStats();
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
        public override Color MenuItemSelectedGradientBegin => Theme.Raised;
        public override Color MenuItemSelectedGradientEnd => Theme.Raised;
        public override Color MenuItemPressedGradientBegin => Theme.Field;
        public override Color MenuItemPressedGradientEnd => Theme.Field;
        public override Color MenuItemBorder => Theme.LineStrong;
        public override Color ToolStripDropDownBackground => Theme.Panel;
        public override Color ImageMarginGradientBegin => Theme.Panel;
        public override Color ImageMarginGradientMiddle => Theme.Panel;
        public override Color ImageMarginGradientEnd => Theme.Panel;
        public override Color SeparatorDark => Theme.Line;
        public override Color SeparatorLight => Theme.Line;
    }
}
