using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using BLOODLINE_X.Crosshair;
using BLOODLINE_X.Macro;
using BLOODLINE_X.Models;
using BLOODLINE_X.Performance;
using BLOODLINE_X.Services;
using WF = System.Windows.Forms;

namespace BLOODLINE_X;

public partial class MainWindow : Window
{
    private readonly SettingsService _settingsService = new();
    private readonly StartupService _startupService = new();
    private readonly TempCleanupService _cleanupService = new();
    private readonly StartupEntriesService _startupEntries = new();
    private readonly SystemMonitorService _monitor = new();
    private readonly AppSettings _settings;
    private readonly MacroService _macro = new();
    private readonly DispatcherTimer _monitorTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly DateTime _startedAt = DateTime.Now;
    private CrosshairOverlayWindow? _overlay;
    private WF.NotifyIcon? _trayIcon;
    private bool _allowClose;
    private bool _isNavigating;
    private string _activePage = "Dashboard";

    private TextBlock? _dashCpu, _dashRam, _dashCombos, _dashUptime, _dashCpuName, _dashMacroStatus, _dashCrosshairStatus;
    private TextBlock? _macroStatus, _macroSession, _macroTotal, _macroCurrent;
    private readonly TextBlock[] _stepLabels = new TextBlock[4];
    private CrosshairPreview? _crossPreview;
    private readonly Dictionary<string, Slider> _crossSliders = new();
    private ComboBox? _crossColorCombo, _crossShapeCombo;
    private CheckBox? _crossDotCheck, _crossOutlineCheck;
    private TextBlock? _crossPositionText;
    private ComboBox? _profileCombo;
    private TextBox? _profileName;
    private TextBlock? _fpsCpu, _fpsRam, _fpsAvailable, _fpsGpu, _fpsCpuName, _fpsCores, _fpsWindows, _fpsGamingMode;
    private StackPanel? _processList, _startupList;

    public MainWindow()
    {
        InitializeComponent();
        _settings = _settingsService.Load();
        _settings.StartWithWindows = _startupService.IsEnabled();
        _macro.EnabledChanged += enabled => Dispatcher.InvokeAsync(() => UpdateMacroState(enabled));
        _macro.StepChanged += (key, index) => Dispatcher.InvokeAsync(() => UpdateMacroStep(key, index));
        _macro.ComboCountChanged += count => Dispatcher.InvokeAsync(() =>
        {
            _settings.TotalCombos++;
            _settingsService.Save(_settings);
            if (_macroSession is not null) _macroSession.Text = count.ToString("N0");
            if (_macroTotal is not null) _macroTotal.Text = _settings.TotalCombos.ToString("N0");
            if (_dashCombos is not null) _dashCombos.Text = _settings.TotalCombos.ToString("N0");
        });
        _macro.StatusChanged += message => Dispatcher.InvokeAsync(() =>
        {
            HeaderStatus.Text = _macro.IsEnabled ? "● MACRO READY" : "● MACRO PAUSED";
            if (_macroCurrent is not null) _macroCurrent.Text = message;
        });
        _monitorTimer.Tick += MonitorTimer_Tick;
        ConfigureTray();
        Navigate("Dashboard");
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        _macro.Start(_settings.MacroHoldMs, _settings.ToggleHotkey, _settings.MacroEnabled);
        _monitorTimer.Start();
        RefreshSystemMetrics();
        if (_settings.CrosshairEnabled) EnableOverlay();
        var args = Environment.GetCommandLineArgs();
        if (_settings.StartMinimized || args.Contains("--minimized", StringComparer.OrdinalIgnoreCase))
        {
            WindowState = WindowState.Minimized;
            if (_settings.MinimizeToTray) Hide();
        }
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (!_allowClose && _settings.MinimizeToTray)
        {
            e.Cancel = true;
            Hide();
            return;
        }
        _monitorTimer.Stop();
        _macro.StopAsync().GetAwaiter().GetResult();
        _overlay?.Close();
        _trayIcon?.Dispose();
        _trayIcon = null;
        _settingsService.Save(_settings);
    }

    private void Window_StateChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Minimized && _settings.MinimizeToTray) Hide();
        MaximizeButton.Content = WindowState == WindowState.Maximized ? "❐" : "□";
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2) { ToggleMaximize(); return; }
        if (e.LeftButton == MouseButtonState.Pressed) DragMove();
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void Maximize_Click(object sender, RoutedEventArgs e) => ToggleMaximize();
    private void Close_Click(object sender, RoutedEventArgs e)
    {
        if (_settings.MinimizeToTray) Hide(); else Close();
    }
    private void ToggleMaximize() => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void Nav_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.Tag is string page) Navigate(page);
    }

    private void Navigate(string page)
    {
        if (_isNavigating) return;
        _isNavigating = true;
        _activePage = page;
        SetNavState(page);
        UIElement content = page switch
        {
            "Macro Studio" => BuildMacroPage(),
            "Crosshair Studio" => BuildCrosshairPage(),
            "FPS Boost Center" => BuildFpsPage(),
            "Settings" => BuildSettingsPage(),
            "About" => BuildAboutPage(),
            _ => BuildDashboardPage()
        };
        PageHost.Content = content;
        if (_settings.AnimationsEnabled)
        {
            content.Opacity = 0;
            var animation = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
            content.BeginAnimation(OpacityProperty, animation);
        }
        _isNavigating = false;
        if (page == "FPS Boost Center") { RefreshSystemMetrics(); RefreshProcessList(); RefreshStartupEntries(); }
    }

    private void SetNavState(string active)
    {
        var map = new Dictionary<string, Button>
        {
            ["Dashboard"] = NavDashboard, ["Macro Studio"] = NavMacro, ["Crosshair Studio"] = NavCrosshair,
            ["FPS Boost Center"] = NavFps, ["Settings"] = NavSettings, ["About"] = NavAbout
        };
        foreach (var (name, button) in map)
        {
            button.Background = name == active ? new SolidColorBrush(Color.FromRgb(27, 43, 30)) : Brushes.Transparent;
            button.BorderBrush = name == active ? new SolidColorBrush(Color.FromRgb(75, 120, 45)) : Brushes.Transparent;
            button.Foreground = name == active ? (Brush)FindResource("AccentBrush") : (Brush)FindResource("TextBrush");
        }
    }

    private ScrollViewer PageShell(string title, string subtitle, out StackPanel body)
    {
        body = new StackPanel();
        body.Margin = new Thickness(28, 24, 28, 28);
        body.Children.Add(Txt(title, 25, Brushes.White, FontWeights.Bold));
        body.Children.Add(Txt(subtitle, 12, (Brush)FindResource("MutedBrush")));
        body.Children.Add(Spacer(20));
        return new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = body };
    }

    private UIElement BuildDashboardPage()
    {
        var scroll = PageShell("Command Center", "Your gaming workspace, system telemetry and quick controls.", out var body);
        var hero = new Border
        {
            CornerRadius = new CornerRadius(18), Padding = new Thickness(24), Margin = new Thickness(0, 0, 0, 16),
            BorderBrush = new SolidColorBrush(Color.FromRgb(57, 82, 48)), BorderThickness = new Thickness(1),
            Background = new LinearGradientBrush(Color.FromRgb(25, 43, 29), Color.FromRgb(12, 19, 14), 20)
        };
        var heroGrid = new Grid(); heroGrid.ColumnDefinitions.Add(new ColumnDefinition()); heroGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var heroText = new StackPanel();
        heroText.Children.Add(Txt("ItzCyrus Macro", 30, Brushes.White, FontWeights.Black));
        heroText.Children.Add(Txt("PRECISION TOOLS. CLEAN PERFORMANCE.", 10, (Brush)FindResource("AccentBrush"), FontWeights.Bold));
        heroText.Children.Add(Txt("Native Windows gaming utilities crafted by ItzCyrus.", 12, (Brush)FindResource("MutedBrush")));
        heroGrid.Children.Add(heroText);
        var mark = new Border { Width = 78, Height = 78, CornerRadius = new CornerRadius(20), Background = new SolidColorBrush(Color.FromRgb(182, 255, 53)), VerticalAlignment = VerticalAlignment.Center };
        mark.Child = Txt("ICM", 20, new SolidColorBrush(Color.FromRgb(10, 17, 10)), FontWeights.Black);
        Grid.SetColumn(mark, 1); heroGrid.Children.Add(mark); hero.Child = heroGrid; body.Children.Add(hero);

        var metrics = new UniformGrid { Columns = 4, Margin = new Thickness(0, 0, 0, 16) };
        var cpuCard = MetricCard("CPU LOAD", "--", out _dashCpu, "%");
        var ramCard = MetricCard("RAM USAGE", "--", out _dashRam, "%");
        var combosCard = MetricCard("TOTAL COMBOS", _settings.TotalCombos.ToString("N0"), out _dashCombos, "ALL TIME");
        var upCard = MetricCard("SESSION TIME", "00:00:00", out _dashUptime, "RUNNING");
        foreach (var card in new[] { cpuCard, ramCard, combosCard, upCard }) { card.Margin = new Thickness(0, 0, 10, 0); metrics.Children.Add(card); }
        body.Children.Add(metrics);

        var systemCard = Card("SYSTEM OVERVIEW", "Live hardware information");
        _dashCpuName = Txt("Processor: detecting...", 12, (Brush)FindResource("MutedBrush"));
        systemCard.Children.Add(_dashCpuName);
        systemCard.Children.Add(Txt($"Logical processors: {Environment.ProcessorCount}     •     Windows: {Environment.OSVersion.VersionString}", 11, (Brush)FindResource("MutedBrush")));
        body.Children.Add(WrapCard(systemCard));

        var quick = Card("QUICK ACCESS", "Jump directly into a workspace");
        var actions = new WrapPanel();
        actions.Children.Add(ActionButton("Open Macro Studio", () => Navigate("Macro Studio"), true));
        actions.Children.Add(ActionButton("Customize Crosshair", () => Navigate("Crosshair Studio")));
        actions.Children.Add(ActionButton("FPS Boost Center", () => Navigate("FPS Boost Center")));
        var stop = ActionButton("Emergency Stop", () => _macro.EmergencyStop(), false, true);
        actions.Children.Add(stop);
        quick.Children.Add(actions); body.Children.Add(WrapCard(quick));

        var state = Card("LIVE STATUS", "Current feature availability");
        _dashMacroStatus = Txt($"Macro: {(_settings.MacroEnabled ? "ENABLED" : "DISABLED")}", 12, (Brush)FindResource("AccentBrush"));
        _dashCrosshairStatus = Txt($"Crosshair overlay: {(_settings.CrosshairEnabled ? "ON" : "OFF")}     •     FPS tools: READY", 12, (Brush)FindResource("AccentBrush"));
        state.Children.Add(_dashMacroStatus); state.Children.Add(_dashCrosshairStatus);
        state.Children.Add(Txt("Made with ♥ by ItzCyrus", 11, (Brush)FindResource("MutedBrush")));
        body.Children.Add(WrapCard(state));
        RefreshSystemMetrics();
        return scroll;
    }

    private UIElement BuildMacroPage()
    {
        var scroll = PageShell("Macro Studio", "Original macro sequence preserved with a native Windows input engine.", out var body);
        var main = Card("MACRO ENGINE", "Right mouse release triggers one sequence");
        var header = new DockPanel();
        _macroStatus = Txt(_settings.MacroEnabled ? "● ACTIVE" : "● DISABLED", 22, _settings.MacroEnabled ? (Brush)FindResource("AccentBrush") : Brushes.IndianRed, FontWeights.Bold);
        header.Children.Add(_macroStatus);
        var toggle = new CheckBox { Content = "Enable macro", IsChecked = _settings.MacroEnabled, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
        toggle.Checked += (_, _) => { _settings.MacroEnabled = true; _macro.SetEnabled(true); SaveSettings(); };
        toggle.Unchecked += (_, _) => { _settings.MacroEnabled = false; _macro.SetEnabled(false); SaveSettings(); };
        DockPanel.SetDock(toggle, Dock.Right); header.Children.Add(toggle); main.Children.Add(header);
        main.Children.Add(Spacer(12));
        var sequence = new UniformGrid { Columns = 4 };
        string[] keys = ["Q", "E", "Q", "="];
        for (var i = 0; i < 4; i++)
        {
            var chip = new Border { Background = new SolidColorBrush(Color.FromRgb(23, 33, 25)), BorderBrush = new SolidColorBrush(Color.FromRgb(43, 61, 45)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(16), Margin = new Thickness(0, 0, 8, 0) };
            var text = Txt(keys[i], 20, Brushes.White, FontWeights.Bold); text.HorizontalAlignment = HorizontalAlignment.Center; text.VerticalAlignment = VerticalAlignment.Center;
            chip.Child = text; sequence.Children.Add(chip); _stepLabels[i] = text;
        }
        main.Children.Add(sequence);
        main.Children.Add(Spacer(12));
        main.Children.Add(Txt("TRIGGER", 9, (Brush)FindResource("MutedBrush"), FontWeights.Bold));
        main.Children.Add(Txt("Right mouse button release", 13, Brushes.White));
        main.Children.Add(Txt("KEY ORDER", 9, (Brush)FindResource("MutedBrush"), FontWeights.Bold));
        main.Children.Add(Txt("Q  →  E  →  Q  →  =", 14, (Brush)FindResource("AccentBrush"), FontWeights.Bold));
        body.Children.Add(WrapCard(main));

        var timing = Card("TIMING & HOTKEY", "Adjust how long each key remains pressed");
        var timingRow = new DockPanel { LastChildFill = true };
        var holdValue = Txt($"{_settings.MacroHoldMs} ms", 13, (Brush)FindResource("AccentBrush"), FontWeights.Bold);
        DockPanel.SetDock(holdValue, Dock.Right); timingRow.Children.Add(holdValue);
        timingRow.Children.Add(Txt("Key hold duration", 12)); timing.Children.Add(timingRow);
        var slider = new Slider { Minimum = 5, Maximum = 250, Value = _settings.MacroHoldMs, TickFrequency = 5, IsSnapToTickEnabled = true };
        slider.ValueChanged += (_, e) => { _settings.MacroHoldMs = (int)e.NewValue; holdValue.Text = $"{_settings.MacroHoldMs} ms"; _macro.UpdateTiming(_settings.MacroHoldMs); SaveSettings(); };
        timing.Children.Add(slider);
        var hotkeyRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
        hotkeyRow.Children.Add(Txt("Global toggle key", 12));
        var hotkey = new ComboBox { Width = 125, Margin = new Thickness(16, 0, 0, 0), ItemsSource = new[] { "Delete", "Home", "F8", "F9" }, SelectedItem = _settings.ToggleHotkey };
        hotkey.SelectionChanged += (_, _) => { if (hotkey.SelectedItem is string value) { _settings.ToggleHotkey = value; _macro.UpdateHotkey(value); SaveSettings(); } };
        hotkeyRow.Children.Add(hotkey); timing.Children.Add(hotkeyRow);
        body.Children.Add(WrapCard(timing));

        var stats = Card("EXECUTION COUNTERS", "Counts are stored locally between sessions");
        var statGrid = new UniformGrid { Columns = 2 };
        statGrid.Children.Add(MetricCard("THIS SESSION", "0", out _macroSession, "RUNS"));
        statGrid.Children.Add(MetricCard("ALL TIME", _settings.TotalCombos.ToString("N0"), out _macroTotal, "RUNS"));
        stats.Children.Add(statGrid);
        _macroCurrent = Txt("Ready. Waiting for right-click release.", 11, (Brush)FindResource("MutedBrush")); stats.Children.Add(_macroCurrent);
        body.Children.Add(WrapCard(stats));

        var safety = Card("SAFETY CONTROLS", "Stop input generation immediately when needed");
        safety.Children.Add(ActionButton("Restore Original Macro Defaults", () =>
        {
            _settings.MacroHoldMs = 30; _settings.ToggleHotkey = "Delete"; _settings.MacroEnabled = true;
            _macro.UpdateTiming(30); _macro.UpdateHotkey("Delete"); _macro.SetEnabled(true); SaveSettings(); Navigate("Macro Studio");
        }));
        safety.Children.Add(ActionButton("EMERGENCY STOP", () => { _settings.MacroEnabled = false; _macro.EmergencyStop(); SaveSettings(); UpdateMacroState(false); }, false, true));
        safety.Children.Add(Txt("This tool uses standard Windows input events. It does not modify game files, inspect game memory, or bypass anti-cheat systems.", 10, (Brush)FindResource("MutedBrush")));
        body.Children.Add(WrapCard(safety));
        return scroll;
    }

    private UIElement BuildCrosshairPage()
    {
        var scroll = PageShell("Crosshair Studio", "Configure a transparent, click-through desktop overlay.", out var body);
        var layout = new Grid();
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.05, GridUnitType.Star) });
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var left = new StackPanel(); var right = new StackPanel(); Grid.SetColumn(right, 1); layout.Children.Add(left); layout.Children.Add(right);

        var previewCard = Card("LIVE PREVIEW", "Preview updates as settings change");
        var previewFrame = new Border { Height = 230, Background = new SolidColorBrush(Color.FromRgb(12, 19, 14)), BorderBrush = new SolidColorBrush(Color.FromRgb(42, 59, 45)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), ClipToBounds = true };
        _crossPreview = new CrosshairPreview { Profile = CrosshairOverlayWindow.SettingsToProfile(_settings), HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
        previewFrame.Child = _crossPreview; previewCard.Children.Add(previewFrame);
        var enabled = new CheckBox { Content = "Enable desktop overlay", IsChecked = _settings.CrosshairEnabled, Margin = new Thickness(0, 12, 0, 0) };
        enabled.Checked += (_, _) => { _settings.CrosshairEnabled = true; EnableOverlay(); UpdateCrossPreview(); SaveSettings(); if (_dashCrosshairStatus is not null) _dashCrosshairStatus.Text = "Crosshair overlay: ON     •     FPS tools: READY"; };
        enabled.Unchecked += (_, _) => { _settings.CrosshairEnabled = false; _overlay?.Hide(); UpdateCrossPreview(); SaveSettings(); if (_dashCrosshairStatus is not null) _dashCrosshairStatus.Text = "Crosshair overlay: OFF     •     FPS tools: READY"; };
        previewCard.Children.Add(enabled); left.Children.Add(WrapCard(previewCard));

        var appearance = Card("APPEARANCE", "Adjust the crosshair geometry");
        var colors = new[] { new { Name = "Neon Green", Hex = "#B6FF35" }, new { Name = "Cyan", Hex = "#36E6FF" }, new { Name = "White", Hex = "#FFFFFF" }, new { Name = "Red", Hex = "#FF4C5B" }, new { Name = "Yellow", Hex = "#FFE45C" }, new { Name = "Magenta", Hex = "#FF65D4" } };
        var colorCombo = new ComboBox { ItemsSource = colors, DisplayMemberPath = "Name", SelectedValuePath = "Hex", SelectedValue = _settings.CrosshairColor };
        _crossColorCombo = colorCombo;
        colorCombo.SelectionChanged += (_, _) => { if (colorCombo.SelectedValue is string color) { _settings.CrosshairColor = color; UpdateCrosshair(); } };
        appearance.Children.Add(Txt("Color", 11, (Brush)FindResource("MutedBrush"))); appearance.Children.Add(colorCombo);
        var shapes = new ComboBox { ItemsSource = new[] { "Cross", "Cross + Dot", "Dot", "Circle" }, SelectedItem = _settings.CrosshairShape };
        _crossShapeCombo = shapes;
        shapes.SelectionChanged += (_, _) => { if (shapes.SelectedItem is string value) { _settings.CrosshairShape = value; UpdateCrosshair(); } };
        appearance.Children.Add(Txt("Shape", 11, (Brush)FindResource("MutedBrush"))); appearance.Children.Add(shapes);
        AddCrossSlider(appearance, "Horizontal length", 2, 60, _settings.HorizontalLength, v => _settings.HorizontalLength = v);
        AddCrossSlider(appearance, "Vertical length", 2, 60, _settings.VerticalLength, v => _settings.VerticalLength = v);
        AddCrossSlider(appearance, "Center gap", 0, 35, _settings.CrosshairGap, v => _settings.CrosshairGap = v);
        AddCrossSlider(appearance, "Thickness", 1, 10, _settings.CrosshairThickness, v => _settings.CrosshairThickness = v);
        AddCrossSlider(appearance, "Opacity", 10, 100, _settings.CrosshairOpacity, v => _settings.CrosshairOpacity = v);
        var dots = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
        var dot = new CheckBox { Content = "Center dot", IsChecked = _settings.CenterDot };
        _crossDotCheck = dot;
        dot.Checked += (_, _) => { _settings.CenterDot = true; UpdateCrosshair(); }; dot.Unchecked += (_, _) => { _settings.CenterDot = false; UpdateCrosshair(); };
        var outline = new CheckBox { Content = "Dark outline", IsChecked = _settings.CrosshairOutline, Margin = new Thickness(20, 7, 0, 7) };
        _crossOutlineCheck = outline;
        outline.Checked += (_, _) => { _settings.CrosshairOutline = true; UpdateCrosshair(); }; outline.Unchecked += (_, _) => { _settings.CrosshairOutline = false; UpdateCrosshair(); };
        dots.Children.Add(dot); dots.Children.Add(outline); appearance.Children.Add(dots); left.Children.Add(WrapCard(appearance));

        var position = Card("POSITION CONTROL", "Move in 5-pixel increments relative to primary display center");
        var arrows = new Grid { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 8) };
        arrows.RowDefinitions.Add(new RowDefinition()); arrows.RowDefinitions.Add(new RowDefinition()); arrows.RowDefinitions.Add(new RowDefinition());
        arrows.ColumnDefinitions.Add(new ColumnDefinition()); arrows.ColumnDefinitions.Add(new ColumnDefinition()); arrows.ColumnDefinitions.Add(new ColumnDefinition());
        var up = ActionButton("UP  ↑", () => MoveCrosshair(0, -5)); Grid.SetRow(up, 0); Grid.SetColumn(up, 1); arrows.Children.Add(up);
        var leftBtn = ActionButton("←  LEFT", () => MoveCrosshair(-5, 0)); Grid.SetRow(leftBtn, 1); Grid.SetColumn(leftBtn, 0); arrows.Children.Add(leftBtn);
        var center = ActionButton("CENTER", CenterCrosshair, true); Grid.SetRow(center, 1); Grid.SetColumn(center, 1); arrows.Children.Add(center);
        var rightBtn = ActionButton("RIGHT  →", () => MoveCrosshair(5, 0)); Grid.SetRow(rightBtn, 1); Grid.SetColumn(rightBtn, 2); arrows.Children.Add(rightBtn);
        var down = ActionButton("DOWN  ↓", () => MoveCrosshair(0, 5)); Grid.SetRow(down, 2); Grid.SetColumn(down, 1); arrows.Children.Add(down);
        position.Children.Add(arrows);
        var xy = Txt($"X: {_settings.CrosshairX}px     Y: {_settings.CrosshairY}px", 11, (Brush)FindResource("AccentBrush"));
        _crossPositionText = xy; position.Children.Add(xy);
        _crossPreview?.InvalidateVisual(); right.Children.Add(WrapCard(position));

        var profiles = Card("PROFILES", "Save and switch between crosshair presets");
        _profileCombo = new ComboBox { ItemsSource = _settings.CrosshairProfiles.Select(p => p.Name).ToList(), SelectedItem = _settings.DefaultCrosshairProfile };
        _profileCombo.SelectionChanged += (_, _) => LoadSelectedProfile(); profiles.Children.Add(_profileCombo);
        _profileName = new TextBox { Text = "", Margin = new Thickness(0, 7, 0, 7) }; profiles.Children.Add(_profileName);
        var profileBtns = new WrapPanel();
        profileBtns.Children.Add(ActionButton("Save New", SaveNewProfile, true));
        profileBtns.Children.Add(ActionButton("Update", UpdateSelectedProfile));
        profileBtns.Children.Add(ActionButton("Rename", RenameSelectedProfile));
        profileBtns.Children.Add(ActionButton("Delete", DeleteSelectedProfile, false, true));
        profiles.Children.Add(profileBtns); right.Children.Add(WrapCard(profiles));

        body.Children.Add(layout);
        body.Children.Add(Txt("Overlay note: Windows may hide overlays above exclusive full-screen applications. Borderless/windowed modes are generally more compatible.", 10, (Brush)FindResource("MutedBrush")));
        return scroll;
    }

    private UIElement BuildFpsPage()
    {
        var scroll = PageShell("FPS Boost Center", "Real system telemetry and reversible Windows optimization guidance.", out var body);
        var metrics = new UniformGrid { Columns = 3, Margin = new Thickness(0, 0, 0, 14) };
        metrics.Children.Add(MetricCard("CPU LOAD", "--", out _fpsCpu, "%"));
        metrics.Children.Add(MetricCard("RAM LOAD", "--", out _fpsRam, "%"));
        metrics.Children.Add(MetricCard("AVAILABLE RAM", "--", out _fpsAvailable, "FREE"));
        body.Children.Add(metrics);

        var hardware = Card("HARDWARE & WINDOWS", "Read-only system information");
        _fpsCpuName = Txt("Processor: reading...", 11, (Brush)FindResource("MutedBrush")); hardware.Children.Add(_fpsCpuName);
        _fpsCores = Txt($"Logical processors: {Environment.ProcessorCount}", 11, (Brush)FindResource("MutedBrush")); hardware.Children.Add(_fpsCores);
        _fpsGpu = Txt("Graphics adapter: reading...", 11, (Brush)FindResource("MutedBrush")); hardware.Children.Add(_fpsGpu);
        _fpsWindows = Txt(Environment.OSVersion.VersionString, 11, (Brush)FindResource("MutedBrush")); hardware.Children.Add(_fpsWindows);
        body.Children.Add(WrapCard(hardware));

        var gaming = Card("GAMING MODE & WINDOWS SHORTCUTS", "No critical services or security settings are changed");
        gaming.Children.Add(Txt("Windows Gaming Mode: read-only status check", 11, (Brush)FindResource("MutedBrush")));
        _fpsGamingMode = Txt("Status: checking...", 11, (Brush)FindResource("AccentBrush"));
        gaming.Children.Add(_fpsGamingMode);
        var shortcuts = new WrapPanel();
        shortcuts.Children.Add(ActionButton("Windows Game Mode", () => OpenWindowsSettings("ms-settings:gaming-gamemode"), true));
        shortcuts.Children.Add(ActionButton("Graphics Settings", () => OpenWindowsSettings("ms-settings:display-advancedgraphics")));
        shortcuts.Children.Add(ActionButton("Power Mode", () => OpenWindowsSettings("ms-settings:powersleep")));
        shortcuts.Children.Add(ActionButton("Startup Apps", () => OpenWindowsSettings("ms-settings:startupapps")));
        gaming.Children.Add(shortcuts);
        gaming.Children.Add(ActionButton("Analyze & Show Safe Suggestions", ShowGamingSuggestions));
        body.Children.Add(WrapCard(gaming));

        var cleanup = Card("TEMPORARY FILE CLEANUP", "Only the current user's temporary folder is considered");
        cleanup.Children.Add(Txt("Files modified within the last 24 hours are skipped. Locked or inaccessible files are left untouched.", 10, (Brush)FindResource("MutedBrush")));
        var cleanButton = ActionButton("Clean Old Temporary Files", () => { _ = CleanTempFilesAsync(); }, true);
        cleanup.Children.Add(cleanButton); body.Children.Add(WrapCard(cleanup));

        var usage = Card("TOP MEMORY CONSUMERS", "Read-only list; no process will be closed automatically");
        _processList = new StackPanel(); usage.Children.Add(_processList);
        usage.Children.Add(ActionButton("Refresh Process List", RefreshProcessList)); body.Children.Add(WrapCard(usage));

        var startup = Card("STARTUP PROGRAMS", "Entries found in the standard Windows Run registry keys");
        _startupList = new StackPanel(); startup.Children.Add(_startupList);
        startup.Children.Add(ActionButton("Manage Startup in Windows", () => OpenWindowsSettings("ms-settings:startupapps")));
        body.Children.Add(WrapCard(startup));

        body.Children.Add(Txt("Performance depends on the game, hardware, drivers and background workload. ItzCyrus Macro does not promise a specific FPS increase.", 10, (Brush)FindResource("MutedBrush")));
        return scroll;
    }

    private UIElement BuildSettingsPage()
    {
        var scroll = PageShell("Settings", "Application behavior and local preferences.", out var body);
        var app = Card("APPLICATION", "Changes are saved locally as you make them");
        AddSettingToggle(app, "Run ItzCyrus Macro when Windows starts", _settings.StartWithWindows, value =>
        {
            try { _startupService.SetEnabled(value, _settings.StartMinimized); _settings.StartWithWindows = value; SaveSettings(); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Startup setting", MessageBoxButton.OK, MessageBoxImage.Warning); }
        });
        AddSettingToggle(app, "Start minimized", _settings.StartMinimized, value => { _settings.StartMinimized = value; if (_settings.StartWithWindows) _startupService.SetEnabled(true, value); SaveSettings(); });
        AddSettingToggle(app, "Minimize to system tray", _settings.MinimizeToTray, value => { _settings.MinimizeToTray = value; ConfigureTray(); SaveSettings(); });
        AddSettingToggle(app, "Enable interface animations", _settings.AnimationsEnabled, value => { _settings.AnimationsEnabled = value; SaveSettings(); });
        AddSettingToggle(app, "Enable in-app notifications", _settings.NotificationsEnabled, value => { _settings.NotificationsEnabled = value; SaveSettings(); });
        body.Children.Add(WrapCard(app));

        var defaults = Card("DEFAULTS & DATA", "Settings are stored under your local Windows profile");
        defaults.Children.Add(Txt("Default crosshair profile", 11, (Brush)FindResource("MutedBrush")));
        var defaultProfile = new ComboBox { ItemsSource = _settings.CrosshairProfiles.Select(p => p.Name).ToList(), SelectedItem = _settings.DefaultCrosshairProfile };
        defaultProfile.SelectionChanged += (_, _) =>
        {
            if (defaultProfile.SelectedItem is string name)
            {
                _settings.DefaultCrosshairProfile = name;
                ApplyProfileByName(name);
                SaveSettings();
            }
        };
        defaults.Children.Add(defaultProfile);
        defaults.Children.Add(Txt("Settings file: %LOCALAPPDATA%\\ItzCyrus Macro\\settings.json", 10, (Brush)FindResource("MutedBrush")));
        defaults.Children.Add(ActionButton("Restore Default Settings", RestoreDefaults, false, true));
        body.Children.Add(WrapCard(defaults));
        return scroll;
    }

    private UIElement BuildAboutPage()
    {
        var scroll = PageShell("About ItzCyrus Macro", "A native Windows gaming utility suite.", out var body);
        var brand = Card("ItzCyrus Macro", "Developed by ItzCyrus ♥");
        brand.Children.Add(Txt("Made with ♥ by ItzCyrus", 16, (Brush)FindResource("AccentBrush"), FontWeights.Bold));
        brand.Children.Add(Txt("Version 1.0.0  •  Windows 10 / Windows 11  •  x64", 11, (Brush)FindResource("MutedBrush")));
        body.Children.Add(WrapCard(brand));

        var credits = Card("CREDITS", "Original macro lineage");
        credits.Children.Add(Txt("Original creators: AmirAlone and KasraKhaeN", 13, Brushes.White, FontWeights.SemiBold));
        credits.Children.Add(Txt("ItzCyrus Macro is a native C# / WPF desktop implementation. The original key order and right-button-release trigger are retained.", 11, (Brush)FindResource("MutedBrush")));
        body.Children.Add(WrapCard(credits));

        var community = Card("COMMUNITY", "Official community link");
        community.Children.Add(ActionButton("چنل روبیکا", () =>
        {
            try { WindowsLauncher.OpenUrl("https://rubika.ir/joinc/EDCABAIB0WFVWZAIBSKTIGWNOQHUMUOG"); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Link error", MessageBoxButton.OK, MessageBoxImage.Warning); }
        }, true));
        body.Children.Add(WrapCard(community));
        return scroll;
    }

    private Border MetricCard(string title, string value, out TextBlock valueLabel, string footer)
    {
        var content = new StackPanel();
        content.Children.Add(Txt(title, 9, (Brush)FindResource("MutedBrush"), FontWeights.Bold));
        valueLabel = Txt(value, 24, Brushes.White, FontWeights.Bold); valueLabel.Margin = new Thickness(0, 8, 0, 2); content.Children.Add(valueLabel);
        content.Children.Add(Txt(footer, 9, (Brush)FindResource("AccentBrush"), FontWeights.Bold));
        return new Border { Background = new SolidColorBrush(Color.FromRgb(16, 22, 18)), BorderBrush = new SolidColorBrush(Color.FromRgb(38, 52, 42)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(13), Padding = new Thickness(14), Child = content };
    }

    private StackPanel Card(string title, string subtitle)
    {
        var panel = new StackPanel();
        panel.Children.Add(Txt(title, 13, Brushes.White, FontWeights.Bold));
        panel.Children.Add(Txt(subtitle, 10, (Brush)FindResource("MutedBrush")));
        panel.Children.Add(Spacer(12));
        return panel;
    }

    private static Border WrapCard(UIElement child) => new()
    {
        Background = new SolidColorBrush(Color.FromRgb(16, 22, 18)),
        BorderBrush = new SolidColorBrush(Color.FromRgb(38, 52, 42)),
        BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14),
        Padding = new Thickness(18), Margin = new Thickness(0, 0, 0, 14), Child = child
    };

    private static TextBlock Txt(string text, double size = 13, Brush? color = null, FontWeight? weight = null) => new()
    {
        Text = text, FontSize = size, Foreground = color ?? Brushes.White,
        FontWeight = weight ?? FontWeights.Normal, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 3)
    };

    private static FrameworkElement Spacer(double height) => new Border { Height = height, Background = Brushes.Transparent };

    private Button ActionButton(string label, Action action, bool primary = false, bool danger = false)
    {
        object styleKey = typeof(Button);
        if (primary) styleKey = "PrimaryButton";
        else if (danger) styleKey = "DangerButton";
        var buttonStyle = (Style)FindResource(styleKey);
        var button = new Button { Content = label, Margin = new Thickness(0, 4, 8, 4), MinWidth = 115, Style = buttonStyle };
        button.Click += (_, _) => action();
        return button;
    }

    private void AddCrossSlider(StackPanel panel, string label, int min, int max, int current, Action<int> setter)
    {
        var row = new DockPanel { Margin = new Thickness(0, 5, 0, 0) };
        var value = Txt(current.ToString(), 10, (Brush)FindResource("AccentBrush")); value.Width = 36; DockPanel.SetDock(value, Dock.Right); row.Children.Add(value);
        row.Children.Add(Txt(label, 10, (Brush)FindResource("MutedBrush"))); panel.Children.Add(row);
        var slider = new Slider { Minimum = min, Maximum = max, Value = current, TickFrequency = 1, IsSnapToTickEnabled = true };
        _crossSliders[label] = slider;
        slider.ValueChanged += (_, e) => { var v = (int)e.NewValue; value.Text = v.ToString(); setter(v); UpdateCrosshair(); };
        panel.Children.Add(slider);
    }

    private void UpdateCrosshair()
    {
        if (_crossPositionText is not null) _crossPositionText.Text = $"X: {_settings.CrosshairX}px     Y: {_settings.CrosshairY}px";
        SaveSettings();
        UpdateCrossPreview();
        if (_settings.CrosshairEnabled) EnableOverlay();
        _overlay?.UpdateSettings(_settings);
        if (_overlay is not null && _settings.CrosshairEnabled && !_overlay.IsVisible) _overlay.Show();
    }

    private void UpdateCrossPreview()
    {
        if (_crossPreview is null) return;
        _crossPreview.Profile = CrosshairOverlayWindow.SettingsToProfile(_settings);
        _crossPreview.InvalidateVisual();
    }

    private void MoveCrosshair(int dx, int dy)
    {
        _settings.CrosshairX = Math.Clamp(_settings.CrosshairX + dx, -1000, 1000);
        _settings.CrosshairY = Math.Clamp(_settings.CrosshairY + dy, -1000, 1000);
        UpdateCrosshair();
    }

    private void CenterCrosshair() { _settings.CrosshairX = 0; _settings.CrosshairY = 0; UpdateCrosshair(); }

    private void EnableOverlay()
    {
        if (_overlay is null)
        {
            _overlay = new CrosshairOverlayWindow(_settings);
            _overlay.Closed += (_, _) => _overlay = null;
        }
        _overlay.UpdateSettings(_settings);
        if (!_overlay.IsVisible) _overlay.Show();
    }

    private void SaveNewProfile()
    {
        var name = _profileName?.Text.Trim();
        if (string.IsNullOrWhiteSpace(name)) { MessageBox.Show("Enter a profile name first.", "Crosshair profiles", MessageBoxButton.OK, MessageBoxImage.Information); return; }
        if (_settings.CrosshairProfiles.Any(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) { MessageBox.Show("A profile with this name already exists.", "Crosshair profiles", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
        _settings.CrosshairProfiles.Add(CaptureProfile(name));
        RefreshProfiles(name); SaveSettings();
    }

    private void UpdateSelectedProfile()
    {
        var profile = GetSelectedProfile(); if (profile is null) return;
        CopyProfile(CaptureProfile(profile.Name), profile); SaveSettings();
        MessageBox.Show("Profile updated.", "Crosshair profiles", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void RenameSelectedProfile()
    {
        var profile = GetSelectedProfile(); var name = _profileName?.Text.Trim();
        if (profile is null || string.IsNullOrWhiteSpace(name)) return;
        if (_settings.CrosshairProfiles.Any(p => !ReferenceEquals(p, profile) && p.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) { MessageBox.Show("That profile name is already in use."); return; }
        profile.Name = name; RefreshProfiles(name); SaveSettings();
    }

    private void DeleteSelectedProfile()
    {
        var profile = GetSelectedProfile(); if (profile is null) return;
        if (_settings.CrosshairProfiles.Count <= 1) { MessageBox.Show("At least one profile must remain."); return; }
        if (MessageBox.Show($"Delete profile '{profile.Name}'?", "Confirm deletion", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        _settings.CrosshairProfiles.Remove(profile); RefreshProfiles(_settings.CrosshairProfiles[0].Name); SaveSettings();
    }

    private CrosshairProfile? GetSelectedProfile() => _settings.CrosshairProfiles.FirstOrDefault(p => p.Name == _profileCombo?.SelectedItem?.ToString());
    private CrosshairProfile CaptureProfile(string name) => new()
    {
        Name = name, X = _settings.CrosshairX, Y = _settings.CrosshairY, HorizontalLength = _settings.HorizontalLength,
        VerticalLength = _settings.VerticalLength, Gap = _settings.CrosshairGap, Thickness = _settings.CrosshairThickness,
        Opacity = _settings.CrosshairOpacity, CenterDot = _settings.CenterDot, Outline = _settings.CrosshairOutline,
        Color = _settings.CrosshairColor, Shape = _settings.CrosshairShape
    };
    private static void CopyProfile(CrosshairProfile from, CrosshairProfile to)
    {
        to.X = from.X; to.Y = from.Y; to.HorizontalLength = from.HorizontalLength; to.VerticalLength = from.VerticalLength;
        to.Gap = from.Gap; to.Thickness = from.Thickness; to.Opacity = from.Opacity; to.CenterDot = from.CenterDot;
        to.Outline = from.Outline; to.Color = from.Color; to.Shape = from.Shape;
    }

    private void LoadSelectedProfile()
    {
        if (_profileCombo?.SelectedItem is not string name) return;
        ApplyProfileByName(name);
    }

    private void ApplyProfileByName(string name)
    {
        var p = _settings.CrosshairProfiles.FirstOrDefault(x => x.Name == name); if (p is null) return;
        _settings.CrosshairX = p.X; _settings.CrosshairY = p.Y; _settings.HorizontalLength = p.HorizontalLength;
        _settings.VerticalLength = p.VerticalLength; _settings.CrosshairGap = p.Gap; _settings.CrosshairThickness = p.Thickness;
        _settings.CrosshairOpacity = p.Opacity; _settings.CenterDot = p.CenterDot; _settings.CrosshairOutline = p.Outline;
        _settings.CrosshairColor = p.Color; _settings.CrosshairShape = p.Shape; _settings.DefaultCrosshairProfile = p.Name;
        SyncCrosshairControls();
        SaveSettings(); UpdateCrosshair();
    }

    private void SyncCrosshairControls()
    {
        if (_crossSliders.TryGetValue("Horizontal length", out var horizontal)) horizontal.Value = _settings.HorizontalLength;
        if (_crossSliders.TryGetValue("Vertical length", out var vertical)) vertical.Value = _settings.VerticalLength;
        if (_crossSliders.TryGetValue("Center gap", out var gap)) gap.Value = _settings.CrosshairGap;
        if (_crossSliders.TryGetValue("Thickness", out var thickness)) thickness.Value = _settings.CrosshairThickness;
        if (_crossSliders.TryGetValue("Opacity", out var opacity)) opacity.Value = _settings.CrosshairOpacity;
        if (_crossColorCombo is not null) _crossColorCombo.SelectedValue = _settings.CrosshairColor;
        if (_crossShapeCombo is not null) _crossShapeCombo.SelectedItem = _settings.CrosshairShape;
        if (_crossDotCheck is not null) _crossDotCheck.IsChecked = _settings.CenterDot;
        if (_crossOutlineCheck is not null) _crossOutlineCheck.IsChecked = _settings.CrosshairOutline;
        if (_crossPositionText is not null) _crossPositionText.Text = $"X: {_settings.CrosshairX}px     Y: {_settings.CrosshairY}px";
    }

    private void RefreshProfiles(string selected)
    {
        if (_profileCombo is null) return;
        _profileCombo.ItemsSource = _settings.CrosshairProfiles.Select(p => p.Name).ToList();
        _profileCombo.SelectedItem = selected;
        _settings.DefaultCrosshairProfile = selected;
    }

    private void AddSettingToggle(StackPanel panel, string label, bool initial, Action<bool> changed)
    {
        var toggle = new CheckBox { Content = label, IsChecked = initial };
        toggle.Checked += (_, _) => changed(true); toggle.Unchecked += (_, _) => changed(false); panel.Children.Add(toggle);
    }

    private void UpdateMacroState(bool enabled)
    {
        _settings.MacroEnabled = enabled;
        if (_macroStatus is not null) { _macroStatus.Text = enabled ? "● ACTIVE" : "● DISABLED"; _macroStatus.Foreground = enabled ? (Brush)FindResource("AccentBrush") : Brushes.IndianRed; }
        if (_dashMacroStatus is not null) _dashMacroStatus.Text = "Macro: " + (enabled ? "ENABLED" : "DISABLED");
        HeaderStatus.Text = enabled ? "● MACRO READY" : "● MACRO PAUSED";
        SaveSettings();
        if (_trayIcon?.Visible == true && _settings.NotificationsEnabled) _trayIcon.ShowBalloonTip(1600, "ItzCyrus Macro", enabled ? "Macro enabled" : "Macro disabled", WF.ToolTipIcon.Info);
    }

    private void UpdateMacroStep(string key, int index)
    {
        for (var i = 0; i < _stepLabels.Length; i++)
        {
            if (_stepLabels[i] is null) continue;
            _stepLabels[i].Foreground = i == index ? (Brush)FindResource("AccentBrush") : Brushes.White;
            _stepLabels[i].Effect = i == index ? new System.Windows.Media.Effects.DropShadowEffect { Color = Color.FromRgb(182, 255, 53), BlurRadius = 16, ShadowDepth = 0, Opacity = 0.9 } : null;
        }
    }

    private void MonitorTimer_Tick(object? sender, EventArgs e)
    {
        RefreshSystemMetrics();
        if (_dashUptime is not null) _dashUptime.Text = (DateTime.Now - _startedAt).ToString(@"hh\:mm\:ss");
        if (_macroSession is not null) _macroSession.Text = _macro.SessionCount.ToString("N0");
    }

    private void RefreshSystemMetrics()
    {
        try
        {
            var snapshot = _monitor.GetSnapshot();
            if (_dashCpu is not null) _dashCpu.Text = snapshot.CpuPercent.ToString("0") + "%";
            if (_dashRam is not null) _dashRam.Text = snapshot.RamPercent.ToString("0") + "%";
            if (_dashCpuName is not null) _dashCpuName.Text = "Processor: " + snapshot.CpuName;
            if (_dashCombos is not null) _dashCombos.Text = _settings.TotalCombos.ToString("N0");
            if (_fpsCpu is not null) _fpsCpu.Text = snapshot.CpuPercent.ToString("0") + "%";
            if (_fpsRam is not null) _fpsRam.Text = snapshot.RamPercent.ToString("0") + "%";
            if (_fpsAvailable is not null) _fpsAvailable.Text = FormatBytes(snapshot.AvailableRamBytes);
            if (_fpsCpuName is not null) _fpsCpuName.Text = "Processor: " + snapshot.CpuName;
            if (_fpsCores is not null) _fpsCores.Text = $"Logical processors: {snapshot.LogicalProcessors}";
            if (_fpsGpu is not null) _fpsGpu.Text = "Graphics adapter: " + _monitor.GetGpuName();
            if (_fpsWindows is not null) _fpsWindows.Text = "Windows: " + snapshot.WindowsVersion;
            if (_fpsGamingMode is not null) _fpsGamingMode.Text = "Gaming Mode: " + _monitor.GetGamingModeStatus();
        }
        catch (Exception ex) { if (_macroCurrent is not null) _macroCurrent.Text = "System monitoring: " + ex.Message; }
    }

    private void RefreshProcessList()
    {
        if (_processList is null) return;
        _processList.Children.Clear();
        foreach (var process in _monitor.GetTopProcesses(6))
            _processList.Children.Add(Txt($"{process.Name}   •   PID {process.ProcessId}   •   {FormatBytes((ulong)Math.Max(0, process.WorkingSetBytes))}", 10, (Brush)FindResource("MutedBrush")));
    }

    private void RefreshStartupEntries()
    {
        if (_startupList is null) return;
        _startupList.Children.Clear();
        var entries = _startupEntries.ReadEntries();
        if (entries.Count == 0) _startupList.Children.Add(Txt("No standard Run entries were found.", 10, (Brush)FindResource("MutedBrush")));
        foreach (var item in entries.Take(12)) _startupList.Children.Add(Txt($"{item.Name}   •   {item.RegistryLocation}", 10, (Brush)FindResource("MutedBrush")));
    }

    private async Task CleanTempFilesAsync()
    {
        if (MessageBox.Show("Clean files older than 24 hours in your current user's temporary folder? Locked and recent files will be skipped.", "Confirm cleanup", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        try
        {
            var result = await _cleanupService.CleanCurrentUserTempAsync();
            MessageBox.Show($"Cleanup finished.\nFiles removed: {result.Files:N0}\nSpace freed: {FormatBytes((ulong)result.Bytes)}", "Cleanup complete", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { MessageBox.Show("Cleanup could not be completed: " + ex.Message, "Cleanup", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private void ShowGamingSuggestions()
    {
        var processes = _monitor.GetTopProcesses(5);
        var details = string.Join(Environment.NewLine, processes.Select(p => $"• {p.Name} — {FormatBytes((ulong)Math.Max(0, p.WorkingSetBytes))}"));
        MessageBox.Show("Review these safe suggestions before gaming:\n\n" +
            "• Close only apps you recognize and do not need.\n" +
            "• Check Windows Game Mode and per-game Graphics Settings.\n" +
            "• Keep Windows Security and Windows Update enabled.\n" +
            "• Avoid unknown 'FPS booster' scripts or registry packs.\n\n" +
            "Largest current memory users (information only):\n" + details,
            "Gaming Mode — recommendations", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private static string FormatBytes(ulong bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double value = bytes; var unit = 0;
        while (value >= 1024 && unit < units.Length - 1) { value /= 1024; unit++; }
        return $"{value:0.0} {units[unit]}";
    }

    private void OpenWindowsSettings(string uri)
    {
        try { WindowsLauncher.OpenSettings(uri); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Windows Settings", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private void RestoreDefaults()
    {
        if (MessageBox.Show("Restore application settings and crosshair defaults? Total combo statistics will be preserved.", "Restore defaults", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        var total = _settings.TotalCombos;
        var hadStartup = _settings.StartWithWindows;
        var defaults = new AppSettings { TotalCombos = total };
        CopySettings(defaults, _settings);
        if (hadStartup) { try { _startupService.SetEnabled(false); } catch { } }
        _overlay?.Hide();
        _macro.UpdateTiming(_settings.MacroHoldMs); _macro.UpdateHotkey(_settings.ToggleHotkey); _macro.SetEnabled(_settings.MacroEnabled);
        SaveSettings(); ConfigureTray(); _overlay?.UpdateSettings(_settings);
        Navigate("Settings");
    }

    private static void CopySettings(AppSettings source, AppSettings target)
    {
        target.MacroEnabled = source.MacroEnabled; target.MacroHoldMs = source.MacroHoldMs; target.ToggleHotkey = source.ToggleHotkey;
        target.CrosshairEnabled = source.CrosshairEnabled; target.CrosshairX = source.CrosshairX; target.CrosshairY = source.CrosshairY;
        target.HorizontalLength = source.HorizontalLength; target.VerticalLength = source.VerticalLength; target.CrosshairGap = source.CrosshairGap;
        target.CrosshairThickness = source.CrosshairThickness; target.CrosshairOpacity = source.CrosshairOpacity; target.CenterDot = source.CenterDot;
        target.CrosshairOutline = source.CrosshairOutline; target.CrosshairColor = source.CrosshairColor; target.CrosshairShape = source.CrosshairShape;
        target.StartWithWindows = source.StartWithWindows; target.StartMinimized = source.StartMinimized; target.MinimizeToTray = source.MinimizeToTray;
        target.AnimationsEnabled = source.AnimationsEnabled; target.NotificationsEnabled = source.NotificationsEnabled;
        target.DefaultCrosshairProfile = source.DefaultCrosshairProfile; target.CrosshairProfiles = source.CrosshairProfiles;
    }

    private void SaveSettings()
    {
        try { _settingsService.Save(_settings); }
        catch (Exception ex) { MessageBox.Show("Could not save settings: " + ex.Message, "Settings", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private void ConfigureTray()
    {
        if (!_settings.MinimizeToTray)
        {
            if (_trayIcon is not null) { _trayIcon.Visible = false; _trayIcon.Dispose(); _trayIcon = null; }
            return;
        }
        if (_trayIcon is not null) return;
        _trayIcon = new WF.NotifyIcon { Icon = System.Drawing.SystemIcons.Application, Text = "ItzCyrus Macro", Visible = true };
        _trayIcon.DoubleClick += (_, _) => Dispatcher.Invoke(ShowFromTray);
        var menu = new WF.ContextMenuStrip();
        menu.Items.Add("Open ItzCyrus Macro", null, (_, _) => Dispatcher.Invoke(ShowFromTray));
        menu.Items.Add("Emergency Stop", null, (_, _) => Dispatcher.Invoke(_macro.EmergencyStop));
        menu.Items.Add(new WF.ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => Dispatcher.Invoke(ExitFromTray));
        _trayIcon.ContextMenuStrip = menu;
    }

    private void ShowFromTray()
    {
        Show(); WindowState = WindowState.Normal; Activate();
    }

    private void ExitFromTray()
    {
        _allowClose = true; _trayIcon?.Dispose(); _trayIcon = null; Close();
    }
}
