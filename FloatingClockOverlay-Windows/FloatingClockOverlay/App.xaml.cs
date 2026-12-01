using System.IO;
using System.Windows;
using Microsoft.Win32;
using Forms = System.Windows.Forms;
using static FloatingClockOverlay.Strings;

namespace FloatingClockOverlay;

public partial class App : System.Windows.Application
{
    internal static readonly (string Code, string Name)[] Languages =
    {
        ("en", "English"), ("es", "Español"), ("ar", "العربية"), ("hi", "हिन्दी"),
        ("bn", "বাংলা"), ("fr", "Français"), ("de", "Deutsch"), ("ja", "日本語"),
        ("zh", "中文"), ("ko", "한국어"), ("pt", "Português"), ("ru", "Русский"),
        ("tr", "Türkçe"), ("it", "Italiano"),
    };

    private static Mutex? _singleInstance;
    private Forms.NotifyIcon? _trayIcon;
    private ClockWindow? _clockWindow;
    private readonly Dictionary<string, ClockWindow> _mirrors = new();

    public static App Instance => (App)Current;
    public ClockWindow? MainClock => _clockWindow;

    public static void OpenSettings()
    {
        if (Instance._clockWindow is { } clock) SettingsWindow.ShowFor(clock);
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += (_, ex) =>
        {
            ReportCrash(ex.Exception);
            ex.Handled = true;
            Shutdown(1);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, ex) => ReportCrash(ex.ExceptionObject as Exception);

        try
        {
            Start(e.Args.Contains("--after-update"));
        }
        catch (Exception ex)
        {
            ReportCrash(ex);
            Shutdown(1);
        }
    }

    private static void ReportCrash(Exception? ex)
    {
        var text = ex?.ToString() ?? "Unknown error";
        try
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FloatingClockOverlay");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "crash.log"), text);
        }
        catch { }
        System.Windows.MessageBox.Show(text, "Floating Clock Overlay crashed", MessageBoxButton.OK, MessageBoxImage.Error);
    }

    private const string OpenSettingsEventName = "FloatingClockOverlay.OpenSettings";

    // One clock at a time. A copy started by the updater waits for the old one to
    // exit; opening the app again while it runs brings up its Settings instead.
    private static bool AcquireSingleInstance(bool afterUpdate)
    {
        _singleInstance = new Mutex(true, "FloatingClockOverlay.SingleInstance", out bool created);
        if (created) return true;
        if (!afterUpdate)
        {
            try { EventWaitHandle.OpenExisting(OpenSettingsEventName).Set(); } catch { }
            return false;
        }
        try { return _singleInstance.WaitOne(TimeSpan.FromSeconds(10)); }
        catch (AbandonedMutexException) { return true; }
    }

    private void ListenForOpenSettings()
    {
        var signal = new EventWaitHandle(false, EventResetMode.AutoReset, OpenSettingsEventName);
        var thread = new Thread(() =>
        {
            while (signal.WaitOne())
                Dispatcher.BeginInvoke(OpenSettings);
        }) { IsBackground = true };
        thread.Start();
    }

    private void Start(bool afterUpdate)
    {
        if (!AcquireSingleInstance(afterUpdate))
        {
            Shutdown();
            return;
        }
        ListenForOpenSettings();
        Updater.CleanUpPreviousUpdate();

        var s = Settings.Load();
        TimeController.Shared.Attach(s);
        _clockWindow = new ClockWindow(s);
        if (s.LaunchAtLogin) StartupRegistration.Apply(true); // keeps the path current after updates

        _trayIcon = new Forms.NotifyIcon
        {
            Icon = LoadTrayIcon(),
            Visible = true,
            Text = "Floating Clock Overlay"
        };
        _trayIcon.ContextMenuStrip = BuildMenu(s);
        _trayIcon.DoubleClick += (_, _) => OpenSettings();

        TimeController.Shared.TimerFinished += () =>
            _trayIcon?.ShowBalloonTip(5000, T("Timer Finished"), T("Your countdown timer has reached zero."), Forms.ToolTipIcon.Info);

        s.Changed += UpdateMirrors;
        SystemEvents.DisplaySettingsChanged += (_, _) => Dispatcher.BeginInvoke(() => UpdateMirrors(rebuild: true));
        UpdateMirrors();

        Updater.StartAutomaticChecks(s);
        InstallTracker.TrackFirstLaunchIfNeeded(s);
    }

    // The app icon at the tray's size (16 px at 100% scaling, larger on high-DPI screens),
    // so Windows doesn't shrink a big frame and blur it. Falls back to the generic icon.
    private static System.Drawing.Icon LoadTrayIcon()
    {
        try
        {
            using var stream = typeof(App).Assembly.GetManifestResourceStream("AppIcon.ico");
            if (stream != null) return new System.Drawing.Icon(stream, Forms.SystemInformation.SmallIconSize);
        }
        catch { }
        return System.Drawing.SystemIcons.Application;
    }

    // ── Tray menu (matches the Mac menu-bar menu) ─────────────

    private Forms.ContextMenuStrip BuildMenu(Settings s)
    {
        var menu = new Forms.ContextMenuStrip();
        var refreshers = new List<Action>();

        Forms.ToolStripMenuItem Item(string label, Action click)
        {
            var item = new Forms.ToolStripMenuItem(label);
            item.Click += (_, _) => click();
            return item;
        }
        Forms.ToolStripMenuItem Toggle(string label, Func<bool> get, Action<bool> set)
        {
            var item = Item(label, () => s.Update(_ => set(!get())));
            refreshers.Add(() => item.Checked = get());
            return item;
        }
        Forms.ToolStripMenuItem Choice<TValue>(string label, IEnumerable<(string Name, TValue Value)> options,
            Func<TValue> get, Action<TValue> set)
        {
            var parent = new Forms.ToolStripMenuItem(label);
            foreach (var (name, value) in options)
            {
                var item = Item(name, () => s.Update(_ => set(value)));
                refreshers.Add(() => item.Checked = EqualityComparer<TValue>.Default.Equals(get(), value));
                parent.DropDownItems.Add(item);
            }
            return parent;
        }
        void Sep() => menu.Items.Add(new Forms.ToolStripSeparator());

        var openSettings = Item(T("Settings…"), OpenSettings);
        openSettings.Font = new System.Drawing.Font(menu.Font, System.Drawing.FontStyle.Bold);
        menu.Items.Add(openSettings);
        Sep();

        menu.Items.Add(Toggle(T("Show Overlay"), () => s.IsVisible, v => s.IsVisible = v));
        menu.Items.Add(Toggle(T("Click-Through (Ctrl+Alt+C)"), () => s.ClickThrough, v => s.ClickThrough = v));
        Sep();

        menu.Items.Add(Toggle(T("Launch at Login"), () => s.LaunchAtLogin, v =>
        {
            s.LaunchAtLogin = v;
            StartupRegistration.Apply(v);
        }));
        Sep();

        menu.Items.Add(Choice(T("Theme"), Enum.GetValues<ClockTheme>().Select(t => (t.Label(), t)),
            () => s.Theme, v => s.Theme = v));
        var sizes = new[] { SizePreset.Small, SizePreset.Medium, SizePreset.Large, SizePreset.ExtraLarge, SizePreset.FullScreen };
        menu.Items.Add(Choice(T("Size"), sizes.Select(p => (T(p.Label()), p)),
            () => s.IsFullScreen ? SizePreset.FullScreen : s.SizePreset, v => s.ChooseSize(v)));
        menu.Items.Add(Choice(T("Mode"), Enum.GetValues<OverlayMode>().Select(m => (T(m.ToString()), m)),
            () => s.Mode, v => s.Mode = v));
        Sep();

        var tc = TimeController.Shared;
        var timerStart = Item(T("Timer: Start"), () => { s.Update(x => x.Mode = OverlayMode.Timer); tc.TimerStartPause(); });
        menu.Items.Add(timerStart);
        menu.Items.Add(Item(T("Timer: Reset"), tc.TimerReset));
        Sep();
        var swStart = Item(T("Stopwatch: Start"), () => { s.Update(x => x.Mode = OverlayMode.Stopwatch); tc.StopwatchStartPause(); });
        menu.Items.Add(swStart);
        menu.Items.Add(Item(T("Stopwatch: Lap"), tc.StopwatchLap));
        menu.Items.Add(Item(T("Stopwatch: Reset"), tc.StopwatchReset));
        refreshers.Add(() =>
        {
            timerStart.Text = T(tc.TimerState == TimerRunState.Running ? "Timer: Pause" : "Timer: Start");
            swStart.Text = T(tc.StopwatchState == StopwatchRunState.Running ? "Stopwatch: Pause" : "Stopwatch: Start");
        });
        Sep();

        menu.Items.Add(Toggle(T("24-hour"), () => s.Use24Hour, v => s.Use24Hour = v));
        menu.Items.Add(Toggle(T("Show Seconds"), () => s.ShowSeconds, v => s.ShowSeconds = v));
        menu.Items.Add(Toggle(T("Show Day of Week"), () => s.ShowDayOfWeek, v => s.ShowDayOfWeek = v));
        menu.Items.Add(Toggle(T("Adaptive Color"), () => s.AdaptiveColor, v => s.AdaptiveColor = v));
        menu.Items.Add(Choice(T("Clock Language"), Languages.Prepend(("", T("System Default"))).Select(l => (l.Item2, l.Item1)),
            () => s.ClockLanguage, v => s.ClockLanguage = v));
        Sep();

        menu.Items.Add(Item(T("Check for Updates"), async () => await Updater.Check(s, userInitiated: true)));
        menu.Items.Add(Toggle(T("Automatically Check for Updates"), () => s.AutoCheckUpdates, v => s.AutoCheckUpdates = v));
        menu.Items.Add(Item(T("Reset Position"), ResetPosition));
        menu.Items.Add(Item(T("Quit"), Shutdown));

        menu.Opening += (_, _) => { foreach (var r in refreshers) r(); };
        return menu;
    }

    public void ResetPosition()
    {
        if (_clockWindow == null) return;
        var s = _clockWindow.Settings;
        s.Update(x => { x.IsFullScreen = false; x.SizePreset = SizePreset.Medium; x.DvdBounce = false; });
        _clockWindow.ResetPosition();
    }

    // ── Show on all displays ──────────────────────────────────

    private void UpdateMirrors() => UpdateMirrors(rebuild: false);

    private void UpdateMirrors(bool rebuild)
    {
        if (_clockWindow == null) return;
        var s = _clockWindow.Settings;
        var wanted = new HashSet<string>();
        if (s.MirrorToAllDisplays)
        {
            var mainScreen = Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(_clockWindow).Handle);
            foreach (var screen in Forms.Screen.AllScreens)
                if (screen.DeviceName != mainScreen.DeviceName) wanted.Add(screen.DeviceName);
        }

        foreach (var name in _mirrors.Keys.ToList())
        {
            if (wanted.Contains(name) && !rebuild) continue;
            _mirrors[name].Close();
            _mirrors.Remove(name);
        }
        foreach (var name in wanted)
            if (!_mirrors.ContainsKey(name))
                _mirrors[name] = new ClockWindow(s, name);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _trayIcon?.Dispose();
        try { _singleInstance?.ReleaseMutex(); } catch { }
        base.OnExit(e);
    }
}

// Launch at Login: a value under HKCU\...\Run pointing at this exe.
internal static class StartupRegistration
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "FloatingClockOverlay";

    public static void Apply(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (enabled && Environment.ProcessPath is string exe) key.SetValue(ValueName, $"\"{exe}\"");
            else key.DeleteValue(ValueName, throwOnMissingValue: false);
        }
        catch { }
    }
}
