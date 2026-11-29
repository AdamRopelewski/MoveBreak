using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using MoveBreak.Controls;
using MoveBreak.Models;
using MoveBreak.Services;
using WinForms = System.Windows.Forms;
using DrawingColor = System.Drawing.Color;
using DrawingIcon = System.Drawing.Icon;
using DrawingSystemIcons = System.Drawing.SystemIcons;
using WpfButton = System.Windows.Controls.Button;
using WpfCheckBox = System.Windows.Controls.CheckBox;
using WpfComboBox = System.Windows.Controls.ComboBox;
using WpfMessageBox = System.Windows.MessageBox;

namespace MoveBreak.Windows;

internal partial class MainWindow : Window
{
    private readonly Database _db;
    private readonly AppSettings _settings;
    private readonly WorkoutScheduler _scheduler;
    private readonly AudioService _audio = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(250) };

    private readonly Dictionary<string, WpfButton> _navButtons = new(StringComparer.OrdinalIgnoreCase);
    private WinForms.NotifyIcon _tray = null!;
    private DrawingIcon? _trayIcon;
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

    private DateTime _historyDate = DateTime.Today;
    private long? _historySelectedSessionId;
    private int _historyDays = 7;

    private UIElement _detailReturnPage = null!;
    private bool _galleryBuilt;

    private NumberStepper _workMinutes = null!;
    private NumberStepper _snoozeMinutes = null!;
    private NumberStepper _maxSnoozes = null!;
    private NumberStepper _readySeconds = null!;
    private NumberStepper _transitionSeconds = null!;
    private NumberStepper _workoutMinutes = null!;
    private WpfComboBox _difficulty = null!;
    private WpfComboBox _weekStart = null!;
    private Slider _volume = null!;
    private TextBlock _volumeValue = null!;
    private WpfCheckBox _sounds = null!;
    private WpfCheckBox _notifications = null!;
    private WpfCheckBox _startup = null!;
    private WpfCheckBox _allowFloor = null!;
    private WpfCheckBox _allowWall = null!;
    private TextBlock _settingsSaved = null!;

    public MainWindow(Database db, AppSettings settings, WorkoutScheduler scheduler)
    {
        _db = db;
        _settings = settings;
        _scheduler = scheduler;

        Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("/MoveBreak;component/Styles/DarkTheme.xaml", UriKind.Relative)
        });

        InitializeComponent();

        TryLoadWindowIcon();
        _navButtons["now"] = _navNow;
        _navButtons["history"] = _navHistory;
        _navButtons["gallery"] = _navGallery;
        _navButtons["settings"] = _navSettings;

        _exportFrom.Text = Database.HistoryStartDate(DateTime.Today, _historyDays, _settings.WeekStart)
            .ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        _exportThrough.Text = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        _historyChart.DaySelected += (_, day) =>
        {
            _historyDate = day.Date;
            _historySelectedSessionId = null;
            RefreshHistoryRows();
        };

        BuildSettingsControls();
        BuildTray();

        _timer.Tick += (_, _) => Tick();
        SourceInitialized += (_, _) => Theme.DarkenTitleBar(this);
        Loaded += (_, _) =>
        {
            if (StartupService.IsStartupLaunch())
                Dispatcher.BeginInvoke(Hide);
        };
        Closing += OnWindowClosing;
        Closed += OnWindowClosed;

        StartNewCycle();
        _timer.Start();
    }

    private void TryLoadWindowIcon()
    {
        var icoPath = Path.Combine(AppContext.BaseDirectory, "Assets", "movebreak.ico");
        if (File.Exists(icoPath))
        {
            try { Icon = BitmapFrame.Create(new Uri(icoPath, UriKind.Absolute)); }
            catch (Exception ex) { ErrorLog.Write(ex); }
        }

        var pngPath = Path.Combine(AppContext.BaseDirectory, "Assets", "movebreak.png");
        if (File.Exists(pngPath))
        {
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.UriSource = new Uri(pngPath, UriKind.Absolute);
                bmp.EndInit();
                bmp.Freeze();
                _brandLogo.Source = bmp;
            }
            catch (Exception ex) { ErrorLog.Write(ex); }
        }

        var ver = typeof(MainWindow).Assembly.GetName().Version;
        if (ver is not null)
            _appVersionRun.Text = $"v{ver.Major}.{ver.Minor}.{ver.Build}";
    }

    private void AuthorLink_Click(object sender, RoutedEventArgs e)
        => OpenUrl("https://github.com/AdamRopelewski/MoveBreak");

    private void ShowPage(UIElement page)
    {
        _nowPage.Visibility = Visibility.Collapsed;
        _preparePage.Visibility = Visibility.Collapsed;
        _workoutPage.Visibility = Visibility.Collapsed;
        _historyPage.Visibility = Visibility.Collapsed;
        _galleryPage.Visibility = Visibility.Collapsed;
        _exerciseDetailPage.Visibility = Visibility.Collapsed;
        _settingsPage.Visibility = Visibility.Collapsed;

        page.Visibility = Visibility.Visible;

        foreach (var pair in _navButtons)
            pair.Value.Tag = null;

        var key = page == _historyPage || (page == _exerciseDetailPage && _detailReturnPage == _historyPage)
            ? "history"
            : page == _galleryPage || page == _exerciseDetailPage
                ? "gallery"
                : page == _settingsPage
                    ? "settings"
                    : "now";

        if (_navButtons.TryGetValue(key, out var active))
            active.Tag = "Active";
    }

    private void NavNow_Click(object sender, RoutedEventArgs e)
        => ShowPage(_phase == AppPhase.Workout ? _workoutPage : _phase == AppPhase.GetReady ? _preparePage : _nowPage);

    private void NavHistory_Click(object sender, RoutedEventArgs e)
    {
        RefreshHistory();
        ShowPage(_historyPage);
    }

    private void NavGallery_Click(object sender, RoutedEventArgs e)
    {
        if (!_galleryBuilt)
            BuildGalleryItems();
        ShowPage(_galleryPage);
    }
    private void NavSettings_Click(object sender, RoutedEventArgs e) => ShowPage(_settingsPage);

    private void PrimaryAction_Click(object sender, RoutedEventArgs e) => PrimaryAction();
    private void BeginWorkout_Click(object sender, RoutedEventArgs e) => BeginWorkout();
    private void Snooze_Click(object sender, RoutedEventArgs e) => Snooze();
    private void SkipSession_Click(object sender, RoutedEventArgs e) => SkipSession();
    private void PreviousExercise_Click(object sender, RoutedEventArgs e) => PreviousExercise();
    private void NextExercise_Click(object sender, RoutedEventArgs e) => AdvanceExercise(skipped: false);
    private void SkipRemainingWorkout_Click(object sender, RoutedEventArgs e) => SkipRemainingWorkout();
    private void History7_Click(object sender, RoutedEventArgs e) { _historyDays = 7; RefreshHistory(); }
    private void History30_Click(object sender, RoutedEventArgs e) { _historyDays = 30; RefreshHistory(); }
    private void ExportHistory_Click(object sender, RoutedEventArgs e) => ExportHistory();
    private void DetailBack_Click(object sender, RoutedEventArgs e) => ShowPage(_detailReturnPage);

    private void WorkoutSourceLink_Click(object sender, RoutedEventArgs e)
    {
        if (_plan is null || _stepIndex >= _plan.Steps.Count) return;
        OpenUrl(_plan.Steps[_stepIndex].Exercise.TechniqueSourceUrl);
    }

    private void DetailLink_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Hyperlink link && link.Tag is string url &&
            Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps)
        {
            OpenUrl(uri.ToString());
        }
    }

    private void BuildGalleryItems()
    {
        _galleryBuilt = true;
        _galleryCount.Text = $"{ExerciseCatalog.All.Count} ćwiczeń • wybierz, aby zobaczyć szczegóły";
        _galleryItems.Children.Clear();

        foreach (var exercise in ExerciseCatalog.All)
        {
            var card = new Border
            {
                Style = (Style)FindResource("CardBorder"),
                Width = 220,
                Padding = new Thickness(12),
                Margin = new Thickness(0, 0, 12, 12),
                Cursor = System.Windows.Input.Cursors.Hand
            };

            var stack = new StackPanel();
            var mediaHost = new Grid { Height = 150, Margin = new Thickness(0, 0, 0, 10) };
            var gif = new AnimatedGifImage();
            LoadExerciseGif(gif, exercise.MediaFile, animate: false);
            mediaHost.Children.Add(gif);

            if (!gif.HasImage)
            {
                mediaHost.Children.Add(new TextBlock
                {
                    Text = "Brak wizualizacji",
                    FontSize = 12,
                    Foreground = Theme.Muted,
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                });
            }
            stack.Children.Add(mediaHost);

            stack.Children.Add(new TextBlock
            {
                Text = exercise.Name,
                FontSize = 13.5,
                FontWeight = FontWeights.Bold,
                Foreground = Theme.Text,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 4)
            });

            stack.Children.Add(new TextBlock
            {
                Text = $"{DifficultyName(exercise.Difficulty)} • {FocusName(exercise.Focus)}",
                FontSize = 11.5,
                Foreground = Theme.Accent,
                TextWrapping = TextWrapping.Wrap
            });

            card.Child = stack;
            var captured = exercise;
            card.MouseLeftButtonUp += (_, _) => ShowExerciseDetail(captured, captured.Key, _galleryPage);
            card.MouseEnter += (_, _) => { card.Background = Theme.Raised; card.BorderBrush = Theme.LineStrong; };
            card.MouseLeave += (_, _) => { card.Background = Theme.Panel; card.BorderBrush = Theme.Line; };

            _galleryItems.Children.Add(card);
        }
    }

    private void BuildSettingsControls()
    {
        _settingsStack.Children.Clear();

        _workMinutes = AddSettingNumber("Interwał pracy", "Minuty do kolejnej przerwy.", AppSettings.MinWorkMinutes, AppSettings.MaxWorkMinutes, _settings.WorkMinutes);
        _snoozeMinutes = AddSettingNumber("Snooze", "Ile minut dodaje jedno odroczenie.", AppSettings.MinSnoozeMinutes, AppSettings.MaxSnoozeMinutes, _settings.SnoozeMinutes);
        _maxSnoozes = AddSettingNumber("Maks. snooze", $"Ile razy można odroczyć jedną przerwę. Twardy limit: {AppSettings.MaxMaxSnoozes}.", AppSettings.MinMaxSnoozes, AppSettings.MaxMaxSnoozes, _settings.MaxSnoozes);
        _readySeconds = AddSettingNumber("Przygotowanie", "Odliczanie przed sesją (sekundy).", AppSettings.MinReadySeconds, AppSettings.MaxReadySeconds, _settings.ReadySeconds);
        _transitionSeconds = AddSettingNumber("Przerwa między ćwiczeniami", "Odliczanie przed kolejnym ćwiczeniem (sekundy).", AppSettings.MinTransitionSeconds, AppSettings.MaxTransitionSeconds, _settings.TransitionSeconds);
        _workoutMinutes = AddSettingNumber("Długość sesji", "Liczba około minutowych ćwiczeń w sesji.", AppSettings.MinWorkoutMinutes, AppSettings.MaxWorkoutMinutes, _settings.WorkoutMinutes);
        AddSettingDivider();

        _weekStart = new WpfComboBox { Style = (Style)FindResource("DarkComboBox"), Width = 200 };
        foreach (var day in new[] { "Poniedziałek", "Wtorek", "Środa", "Czwartek", "Piątek", "Sobota", "Niedziela" })
            _weekStart.Items.Add(day);
        _weekStart.SelectedIndex = ((int)_settings.WeekStart + 6) % 7;
        AddSettingRow("Początek tygodnia", "Układ wykresu dla bieżącego tygodnia.", _weekStart);

        _difficulty = new WpfComboBox { Style = (Style)FindResource("DarkComboBox"), Width = 200 };
        foreach (var diff in new[] { "Łatwy", "Średni", "Trudny" })
            _difficulty.Items.Add(diff);
        _difficulty.SelectedIndex = (int)_settings.MaxDifficulty - 1;
        AddSettingRow("Maks. trudność", "Scheduler może wybierać łatwiejsze ćwiczenia, ale nie trudniejsze.", _difficulty);
        AddSettingDivider();

        var volumePanel = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        _volume = new Slider
        {
            Style = (Style)FindResource("DarkSlider"),
            Minimum = AppSettings.MinMasterVolume,
            Maximum = AppSettings.MaxMasterVolume,
            TickFrequency = 10,
            IsSnapToTickEnabled = false,
            Value = _settings.MasterVolume,
            Width = 160,
            VerticalAlignment = VerticalAlignment.Center
        };
        _volumeValue = new TextBlock
        {
            Text = $"{_settings.MasterVolume}%",
            FontSize = 12.5,
            FontWeight = FontWeights.Bold,
            Foreground = Theme.Soft,
            Width = 42,
            TextAlignment = TextAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0)
        };
        _volume.ValueChanged += (_, _) => _volumeValue.Text = $"{(int)Math.Round(_volume.Value)}%";
        volumePanel.Children.Add(_volume);
        volumePanel.Children.Add(_volumeValue);
        AddSettingRow("Master volume", "Głośność wszystkich dźwięków MoveBreak.", volumePanel);

        _sounds = AddSettingCheck("Dźwięki", "Sygnał przerwy i krótki dźwięk po ukończeniu.", _settings.SoundsEnabled);
        _notifications = AddSettingCheck("Powiadomienia", "Balonik z traya, gdy nadejdzie czas przerwy.", _settings.NotificationsEnabled);
        _startup = AddSettingCheck("Start z Windowsem", "Uruchom w trayu i od razu zacznij odliczanie.", _settings.StartWithWindows);
        AddSettingDivider();
        _allowFloor = AddSettingCheck("Ćwiczenia na podłodze", "Pozwala na plank, klasyczne pompki i mountain climbers.", _settings.AllowFloorExercises);
        _allowWall = AddSettingCheck("Ćwiczenia przy ścianie", "Uwzględnij ćwiczenia z oparciem o ścianę.", _settings.AllowWallExercises);

        var actions = new WrapPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0) };
        var save = new WpfButton
        {
            Content = "Zapisz ustawienia",
            Style = (Style)FindResource("PrimaryButton"),
            MinWidth = 170,
            Margin = new Thickness(0, 0, 10, 6)
        };
        save.Click += (_, _) => SaveSettings();
        actions.Children.Add(save);

        var test = new WpfButton
        {
            Content = "Test dźwięku",
            Style = (Style)FindResource("SecondaryButton"),
            MinWidth = 140,
            Margin = new Thickness(0, 0, 14, 6)
        };
        test.Click += (_, _) => _audio.PlayBreak((int)Math.Round(_volume.Value));
        actions.Children.Add(test);

        _settingsSaved = new TextBlock
        {
            Text = "Zmiany timera obowiązują od następnego cyklu.",
            FontSize = 12,
            Foreground = Theme.Dim,
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap
        };
        actions.Children.Add(_settingsSaved);
        _settingsStack.Children.Add(actions);
    }

    private void AddSettingDivider()
    {
        _settingsStack.Children.Add(new Border
        {
            Height = 1,
            Background = Theme.LineSoft,
            Margin = new Thickness(0, 0, 0, 16)
        });
    }

    private NumberStepper AddSettingNumber(string title, string description, int min, int max, int value)
    {
        var stepper = new NumberStepper { Minimum = min, Maximum = max, Value = Math.Clamp(value, min, max) };
        AddSettingRow(title, description, stepper);
        return stepper;
    }

    private WpfCheckBox AddSettingCheck(string title, string description, bool value)
    {
        var check = new WpfCheckBox { Style = (Style)FindResource("DarkCheckBox"), IsChecked = value };
        AddSettingRow(title, description, check);
        return check;
    }

    private void AddSettingRow(string title, string description, UIElement control)
    {
        var grid = new Grid { Margin = new Thickness(0, 0, 0, 16) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        textStack.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 13.5,
            FontWeight = FontWeights.Bold,
            Foreground = Theme.Text,
            TextWrapping = TextWrapping.Wrap
        });
        textStack.Children.Add(new TextBlock
        {
            Text = description,
            FontSize = 12,
            Foreground = Theme.Muted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 2, 0, 0)
        });

        Grid.SetColumn(textStack, 0);
        Grid.SetColumn(control, 2);
        grid.Children.Add(textStack);
        grid.Children.Add(control);

        _settingsStack.Children.Add(grid);
    }

    private void BuildTray()
    {
        var menu = new WinForms.ContextMenuStrip
        {
            BackColor = Theme.ToDrawing(Theme.PanelColor),
            ForeColor = Theme.ToDrawing(Theme.TextColor),
            ShowImageMargin = false,
            Renderer = new DarkMenuRenderer()
        };
        menu.Items.Add("Otwórz", null, (_, _) => Dispatcher.Invoke(RestoreWindow));
        menu.Items.Add("Trening teraz", null, (_, _) => Dispatcher.Invoke(StartWorkoutFromAnywhere));
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(_settings.SoundsEnabled ? "Wycisz" : "Włącz dźwięk", null, (_, _) => Dispatcher.Invoke(() =>
        {
            _settings.SoundsEnabled = !_settings.SoundsEnabled;
            _settings.Save(_db);
            ((WinForms.ToolStripMenuItem)menu.Items[3]).Text = _settings.SoundsEnabled ? "Wycisz" : "Włącz dźwięk";
        }));
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add("Wyjdź", null, (_, _) => Dispatcher.Invoke(() =>
        {
            _reallyExit = true;
            _tray.Visible = false;
            Close();
        }));

        _trayIcon = LoadTrayIcon();
        _tray = new WinForms.NotifyIcon
        {
            Icon = _trayIcon,
            Text = "MoveBreak",
            Visible = true,
            ContextMenuStrip = menu
        };
        _tray.DoubleClick += (_, _) => Dispatcher.Invoke(RestoreWindow);
    }

    private static DrawingIcon LoadTrayIcon()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "movebreak.ico");
        if (File.Exists(path))
        {
            try { return new DrawingIcon(path); }
            catch (Exception ex) { ErrorLog.Write(ex); }
        }

        var exe = Environment.ProcessPath;
        if (!string.IsNullOrEmpty(exe))
        {
            try { return DrawingIcon.ExtractAssociatedIcon(exe) ?? DrawingSystemIcons.Application; }
            catch { }
        }
        return DrawingSystemIcons.Application;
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
                WpfMessageBox.Show(this, ex.Message, "MoveBreak", MessageBoxButton.OK, MessageBoxImage.Warning);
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
                _tray.ShowBalloonTip(5000, "MoveBreak", $"Czas wstać. Trening ruszy za {_readyPhaseSeconds} s.", WinForms.ToolTipIcon.Info);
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
        _previousExerciseButton.IsEnabled = _stepIndex > 0;
    }

    private void LoadExercise(WorkoutStep step)
    {
        _exerciseCount.Text = $"{_stepIndex + 1} / {_plan!.Steps.Count}   •   {FocusName(_plan.Focus)}";
        _exerciseName.Text = step.Exercise.Name;
        _exerciseMeta.Text = $"{DifficultyName(step.Exercise.Difficulty)}  •  {FocusName(step.Exercise.Focus)}";
        _exerciseSuggested.Text = $"Cel: {step.Exercise.Suggested}";
        _exerciseInstruction.Text = step.Exercise.Instruction;
        _sourceLink.Tag = step.Exercise.TechniqueSourceUrl;
        _sourceLinkContainer.Visibility = string.IsNullOrWhiteSpace(step.Exercise.TechniqueSourceUrl)
            ? Visibility.Collapsed
            : Visibility.Visible;

        LoadExerciseGif(_exerciseImage, step.Exercise.MediaFile);
        _exerciseImage.Visibility = _exerciseImage.HasImage ? Visibility.Visible : Visibility.Collapsed;
        _missingVisualization.Visibility = _exerciseImage.HasImage ? Visibility.Collapsed : Visibility.Visible;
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
        _primaryAction.Content = "Zacznij kolejny cykl";
        _primaryAction.Visibility = Visibility.Visible;
        _snoozeButton.Visibility = Visibility.Collapsed;
        _skipSessionButton.Visibility = Visibility.Collapsed;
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
            _primaryAction.Content = "Trening teraz";
            _primaryAction.Visibility = Visibility.Visible;
            _snoozeButton.Visibility = Visibility.Collapsed;
            _skipSessionButton.Visibility = Visibility.Collapsed;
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
            _prepareSnooze.Content = $"+{_settings.SnoozeMinutes} min";
            _prepareSnooze.Visibility = _readyWasDue && _snoozeCount < _settings.MaxSnoozes
                ? Visibility.Visible
                : Visibility.Collapsed;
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
        _historyPlanned.Text = m.Planned.ToString(CultureInfo.InvariantCulture);
        _historyCompleted.Text = $"{m.CompletionRate * 100:0}%";
        _historyDelay.Text = $"{m.AverageDelayMinutes:0.#} min";
        _historyMinutes.Text = $"{m.MovementMinutes:0.#} min";
        _historyChart.Data = _db.GetDailyStats(_historyDays, _settings.WeekStart);

        _patternRows.Children.Clear();
        var patterns = _db.GetPatternCounts(_historyDays, _settings.WeekStart, DateTime.Today);
        if (patterns.Count == 0)
        {
            _patternRows.Children.Add(new TextBlock
            {
                Text = "Brak ukończonych ćwiczeń w tym okresie",
                FontSize = 12,
                Foreground = Theme.Muted,
                TextWrapping = TextWrapping.Wrap
            });
        }
        else
        {
            foreach (var (pattern, count) in patterns.OrderByDescending(x => x.Value).ThenBy(x => x.Key))
            {
                var row = new Grid { Margin = new Thickness(0, 0, 0, 6) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var label = new TextBlock
                {
                    Text = PatternName(pattern),
                    FontSize = 12.5,
                    Foreground = Theme.Soft,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                var val = new TextBlock
                {
                    Text = count.ToString(CultureInfo.InvariantCulture),
                    FontSize = 12.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Theme.Text,
                    Margin = new Thickness(12, 0, 4, 0)
                };
                Typography.SetNumeralAlignment(val, FontNumeralAlignment.Tabular);
                Grid.SetColumn(label, 0);
                Grid.SetColumn(val, 1);
                row.Children.Add(label);
                row.Children.Add(val);
                _patternRows.Children.Add(row);
            }
        }

        _history7.Style = (Style)FindResource(_historyDays == 7 ? "PrimaryButton" : "SecondaryButton");
        _history30.Style = (Style)FindResource(_historyDays == 30 ? "PrimaryButton" : "SecondaryButton");
        _historyChart.SelectedDay = _historyDate;
        RefreshHistoryRows();
    }

    private void RefreshHistoryRows()
    {
        _historyRows.Children.Clear();
        _historyDayTitle.Text = $"Sesje z dnia {_historyDate:dd.MM.yyyy}";
        _historyChart.SelectedDay = _historyDate;

        var sessions = _db.GetSessionsInDateRange(_historyDate, _historyDate);
        if (sessions.Count == 0)
        {
            _historyRows.Children.Add(new TextBlock
            {
                Text = "Brak sesji w tym dniu.",
                FontSize = 13.5,
                Foreground = Theme.Muted,
                Margin = new Thickness(4, 10, 0, 0)
            });
            return;
        }

        foreach (var session in sessions)
        {
            var expanded = _historySelectedSessionId == session.Id;
            var card = new Border
            {
                Style = (Style)FindResource("CardBorder"),
                Padding = new Thickness(0),
                Margin = new Thickness(0, 0, 0, 8)
            };

            var stack = new StackPanel();
            var heading = new WpfButton
            {
                Content = $"{session.DueAt:HH:mm}    {FocusName(session.Focus)}    {StatusName(session.Status)}    {(expanded ? "▴" : "▾")}",
                Style = (Style)FindResource("NavButton"),
                Foreground = Theme.Text,
                Padding = new Thickness(14, 10, 14, 10)
            };
            var sessionId = session.Id;
            heading.Click += (_, _) =>
            {
                _historySelectedSessionId = expanded ? null : sessionId;
                RefreshHistoryRows();
            };
            stack.Children.Add(heading);

            if (expanded)
            {
                var exercises = _db.GetSessionExercises(session.Id);
                var table = new Grid { Margin = new Thickness(14, 4, 14, 12) };
                table.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
                table.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                table.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
                table.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });

                table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var headers = new[] { "#", "Ćwiczenie", "Status", "Czas" };
                for (var col = 0; col < 4; col++)
                {
                    var hdr = new TextBlock
                    {
                        Text = headers[col],
                        FontSize = 11,
                        FontWeight = FontWeights.Bold,
                        Foreground = Theme.Muted,
                        Margin = new Thickness(6, 4, 6, 6)
                    };
                    Grid.SetRow(hdr, 0);
                    Grid.SetColumn(hdr, col);
                    table.Children.Add(hdr);
                }

                if (exercises.Count == 0)
                {
                    table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                    var empty = new TextBlock
                    {
                        Text = "Brak zapisanych ćwiczeń.",
                        FontSize = 12.5,
                        Foreground = Theme.Muted,
                        Margin = new Thickness(6, 4, 6, 4)
                    };
                    Grid.SetRow(empty, 1);
                    Grid.SetColumn(empty, 1);
                    table.Children.Add(empty);
                }
                else
                {
                    for (var idx = 0; idx < exercises.Count; idx++)
                    {
                        var ex = exercises[idx];
                        var def = ExerciseCatalog.All.FirstOrDefault(x => x.Key == ex.ExerciseKey);
                        var name = def?.Name ?? ex.ExerciseKey;
                        var state = ex.Skipped ? "pominięte" : ex.Completed ? "ukończone" : ex.StartedAt.HasValue ? "rozpoczęte" : "planowane";
                        var rowIdx = idx + 1;
                        table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

                        var rowBorder = new Border
                        {
                            Background = Theme.Raised,
                            CornerRadius = new CornerRadius(5),
                            Margin = new Thickness(0, 2, 0, 2),
                            Padding = new Thickness(0, 6, 0, 6),
                            Cursor = System.Windows.Input.Cursors.Hand
                        };
                        Grid.SetRow(rowBorder, rowIdx);
                        Grid.SetColumnSpan(rowBorder, 4);

                        var capturedDef = def;
                        var capturedKey = ex.ExerciseKey;
                        rowBorder.MouseLeftButtonUp += (_, _) => ShowExerciseDetail(capturedDef, capturedKey, _historyPage);
                        rowBorder.MouseEnter += (_, _) => rowBorder.Background = Theme.Hover;
                        rowBorder.MouseLeave += (_, _) => rowBorder.Background = Theme.Raised;
                        table.Children.Add(rowBorder);

                        var cells = new[] { (ex.Ordinal + 1).ToString(CultureInfo.InvariantCulture), name, state, $"{ex.SecondsPlanned} s" };
                        for (var col = 0; col < 4; col++)
                        {
                            var cell = new TextBlock
                            {
                                Text = cells[col],
                                FontSize = 12.5,
                                Foreground = Theme.Text,
                                Margin = new Thickness(6, 6, 6, 6),
                                IsHitTestVisible = false,
                                TextTrimming = TextTrimming.CharacterEllipsis
                            };
                            Grid.SetRow(cell, rowIdx);
                            Grid.SetColumn(cell, col);
                            table.Children.Add(cell);
                        }
                    }
                }

                stack.Children.Add(table);
            }

            card.Child = stack;
            _historyRows.Children.Add(card);
        }
    }

    private void ShowExerciseDetail(ExerciseDefinition? exercise, string key, UIElement returnPage)
    {
        _detailReturnPage = returnPage;
        _detailTitle.Text = exercise?.Name ?? key;
        _detailMeta.Text = exercise is null
            ? "Ćwiczenie z zapisanej sesji"
            : $"{DifficultyName(exercise.Difficulty)} • {FocusName(exercise.Focus)}";
        _detailInstruction.Text = exercise is null
            ? "Brak danych w obecnym katalogu ćwiczeń."
            : $"Cel: {exercise.Suggested}\n\n{exercise.Instruction}";
        _detailSource.Text = exercise is null
            ? ""
            : $"Wymaga podłogi: {(exercise.RequiresFloor ? "tak" : "nie")}\n" +
              $"Wymaga ściany: {(exercise.RequiresWall ? "tak" : "nie")}\n" +
              $"Autor animacji: {(!string.IsNullOrEmpty(exercise.MediaAuthor) ? exercise.MediaAuthor : "—")}\n" +
              $"Licencja animacji: {(!string.IsNullOrEmpty(exercise.MediaLicense) ? exercise.MediaLicense : "—")}";

        _detailTechniqueLink.Tag = exercise?.TechniqueSourceUrl;
        _detailMediaLink.Tag = exercise?.MediaSourceUrl;
        _detailTechniqueWrap.Visibility = !string.IsNullOrEmpty(exercise?.TechniqueSourceUrl) ? Visibility.Visible : Visibility.Collapsed;
        _detailMediaWrap.Visibility = !string.IsNullOrEmpty(exercise?.MediaSourceUrl) ? Visibility.Visible : Visibility.Collapsed;

        LoadExerciseGif(_detailImage, exercise?.MediaFile ?? "");
        _detailImage.Visibility = _detailImage.HasImage ? Visibility.Visible : Visibility.Collapsed;
        _detailMissing.Visibility = _detailImage.HasImage ? Visibility.Collapsed : Visibility.Visible;

        ShowPage(_exerciseDetailPage);
    }

    private static void LoadExerciseGif(AnimatedGifImage image, string mediaFile, bool animate = true)
    {
        image.LoadFile(ExerciseCatalog.ResolveMediaPath(mediaFile), animate);
    }

    private void ExportHistory()
    {
        if (!DateOnly.TryParseExact(_exportFrom.Text.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var from) ||
            !DateOnly.TryParseExact(_exportThrough.Text.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var through))
        {
            WpfMessageBox.Show(this, "Wpisz daty w formacie RRRR-MM-DD.", "Zakres dat", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (from > through)
        {
            WpfMessageBox.Show(this, "Data początkowa jest późniejsza niż końcowa.", "Zakres dat", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Filter = "JSON (*.json)|*.json",
            FileName = $"movebreak-{from:yyyyMMdd}-{through:yyyyMMdd}.json",
            AddExtension = true
        };
        if (dialog.ShowDialog(this) != true) return;

        try
        {
            File.WriteAllText(dialog.FileName, _db.ExportHistory(from, through));
        }
        catch (Exception ex)
        {
            ErrorLog.Write(ex);
            WpfMessageBox.Show(this, ex.Message, "Eksport historii", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void SaveSettings()
    {
        _settings.WorkMinutes = _workMinutes.Value;
        _settings.SnoozeMinutes = _snoozeMinutes.Value;
        _settings.MaxSnoozes = _maxSnoozes.Value;
        _settings.ReadySeconds = _readySeconds.Value;
        _settings.TransitionSeconds = _transitionSeconds.Value;
        _settings.WorkoutMinutes = _workoutMinutes.Value;
        _settings.MaxDifficulty = (Difficulty)(_difficulty.SelectedIndex + 1);
        _settings.MasterVolume = (int)Math.Round(_volume.Value);
        _settings.SoundsEnabled = _sounds.IsChecked == true;
        _settings.NotificationsEnabled = _notifications.IsChecked == true;
        _settings.StartWithWindows = _startup.IsChecked == true;
        _settings.AllowFloorExercises = _allowFloor.IsChecked == true;
        _settings.AllowWallExercises = _allowWall.IsChecked == true;
        _settings.WeekStart = (DayOfWeek)((_weekStart.SelectedIndex + 1) % 7);
        _settings.Save(_db);
        StartupService.SetEnabled(_settings.StartWithWindows);

        _settingsSaved.Foreground = Theme.Accent;
        _settingsSaved.Text = $"✓ Zapisano ({DateTime.Now:HH:mm}). Nowe czasy od kolejnego cyklu.";
        RefreshHistory();
        UpdateNowStats();
        UpdateUi();
        ShowPage(_phase == AppPhase.Workout ? _workoutPage : _phase == AppPhase.GetReady ? _preparePage : _nowPage);
    }

    private void RestoreWindow()
    {
        if (!IsVisible) Show();
        WindowState = WindowState.Normal;
        ShowInTaskbar = true;
        Activate();
        Topmost = true;
        Topmost = false;
        Focus();
    }

    internal void AllowShutdown()
    {
        _reallyExit = true;
    }

    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        if (_reallyExit) return;
        e.Cancel = true;
        Hide();
        _tray.ShowBalloonTip(2500, "MoveBreak", "Aplikacja nadal działa w tle.", WinForms.ToolTipIcon.Info);
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        _timer.Stop();
        _tray.Visible = false;
        _tray.Dispose();
        _trayIcon?.Dispose();
        _audio.Stop();
    }

    private static string PatternName(MovementPattern pattern) => pattern switch
    {
        MovementPattern.Locomotion => "Przemieszczanie",
        MovementPattern.CalfRaise => "Wspięcia na palce",
        MovementPattern.Squat => "Przysiad",
        MovementPattern.Lunge => "Wykrok",
        MovementPattern.Hinge => "Zawias biodrowy",
        MovementPattern.Push => "Pchanie",
        MovementPattern.Pull => "Przyciąganie",
        MovementPattern.Core => "Stabilizacja tułowia",
        MovementPattern.Scapular => "Ruch łopatek",
        MovementPattern.Mobility => "Mobilność",
        MovementPattern.ArmMovement => "Ruch ramion",
        _ => "Brak klasyfikacji"
    };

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
        if (string.IsNullOrWhiteSpace(url)) return;
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ErrorLog.Write(ex);
        }
    }

    private sealed class DarkMenuRenderer : WinForms.ToolStripProfessionalRenderer
    {
        public DarkMenuRenderer() : base(new DarkMenuColors()) { }

        protected override void OnRenderMenuItemBackground(WinForms.ToolStripItemRenderEventArgs e)
        {
            var rect = new System.Drawing.Rectangle(2, 1, e.Item.Width - 4, e.Item.Height - 2);
            if (e.Item.Pressed)
            {
                using var brush = new System.Drawing.SolidBrush(Theme.ToDrawing(Theme.FieldColor));
                e.Graphics.FillRectangle(brush, rect);
            }
            else if (e.Item.Selected)
            {
                using var brush = new System.Drawing.SolidBrush(Theme.ToDrawing(Theme.HoverColor));
                using var pen = new System.Drawing.Pen(Theme.ToDrawing(Theme.LineStrongColor));
                e.Graphics.FillRectangle(brush, rect);
                e.Graphics.DrawRectangle(pen, rect);
            }
        }

        protected override void OnRenderItemText(WinForms.ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = Theme.ToDrawing(Theme.TextColor);
            base.OnRenderItemText(e);
        }
    }

    private sealed class DarkMenuColors : WinForms.ProfessionalColorTable
    {
        public override DrawingColor MenuItemSelected => Theme.ToDrawing(Theme.HoverColor);
        public override DrawingColor MenuItemSelectedGradientBegin => Theme.ToDrawing(Theme.HoverColor);
        public override DrawingColor MenuItemSelectedGradientEnd => Theme.ToDrawing(Theme.HoverColor);
        public override DrawingColor MenuItemPressedGradientBegin => Theme.ToDrawing(Theme.FieldColor);
        public override DrawingColor MenuItemPressedGradientEnd => Theme.ToDrawing(Theme.FieldColor);
        public override DrawingColor MenuItemBorder => Theme.ToDrawing(Theme.LineStrongColor);
        public override DrawingColor ToolStripDropDownBackground => Theme.ToDrawing(Theme.PanelColor);
        public override DrawingColor ImageMarginGradientBegin => Theme.ToDrawing(Theme.PanelColor);
        public override DrawingColor ImageMarginGradientMiddle => Theme.ToDrawing(Theme.PanelColor);
        public override DrawingColor ImageMarginGradientEnd => Theme.ToDrawing(Theme.PanelColor);
        public override DrawingColor SeparatorDark => Theme.ToDrawing(Theme.LineColor);
        public override DrawingColor SeparatorLight => Theme.ToDrawing(Theme.LineColor);
    }
}
