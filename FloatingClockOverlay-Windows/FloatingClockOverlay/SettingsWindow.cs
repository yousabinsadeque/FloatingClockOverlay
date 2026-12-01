using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using static FloatingClockOverlay.Strings;
using Application = System.Windows.Application;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Button = System.Windows.Controls.Button;
using CheckBox = System.Windows.Controls.CheckBox;
using Color = System.Windows.Media.Color;
using ComboBox = System.Windows.Controls.ComboBox;
using Cursors = System.Windows.Input.Cursors;
using FontFamily = System.Windows.Media.FontFamily;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using Orientation = System.Windows.Controls.Orientation;
using TextBox = System.Windows.Controls.TextBox;

namespace FloatingClockOverlay;

// Same layout as the Mac Settings window: quick toggles, then Clock / Look / Window / General tabs.
public class SettingsWindow : Window
{
    private static SettingsWindow? _open;
    private static bool _moreLookOpen;

    private readonly ClockWindow _clock;
    private Settings S => _clock.Settings;
    private TimeController TC => TimeController.Shared;

    private readonly StackPanel _quickBar = new() { Margin = new Thickness(16, 14, 16, 4) };
    private readonly UniformGrid _tabBar = new() { Rows = 1, Margin = new Thickness(16, 10, 16, 10) };
    private readonly StackPanel _content = new() { Margin = new Thickness(20) };
    private readonly ScrollViewer _scroll;
    private bool _suppress;
    private string _timeSignature = "";
    private TextBlock? _timerLive, _stopwatchLive;

    private static readonly Brush Accent = new SolidColorBrush(Color.FromRgb(0x00, 0x67, 0xC0));
    private static readonly Brush AccentSoft = new SolidColorBrush(Color.FromArgb(0x26, 0x00, 0x67, 0xC0));
    private static readonly Brush Muted = new SolidColorBrush(Color.FromRgb(0x6E, 0x6E, 0x73));
    private static readonly Brush Faint = new SolidColorBrush(Color.FromRgb(0x9A, 0x9A, 0xA0));
    private static readonly Brush Hairline = new SolidColorBrush(Color.FromRgb(0xE2, 0xE2, 0xE6));
    private static readonly Brush ChipOff = new SolidColorBrush(Color.FromRgb(0xE8, 0xE8, 0xEC));

    public static void ShowFor(ClockWindow clock)
    {
        if (_open != null) { _open.Activate(); return; }
        _open = new SettingsWindow(clock);
        _open.Closed += (_, _) => _open = null;
        _open.Show();
        _open.Activate();
    }

    private SettingsWindow(ClockWindow clock)
    {
        _clock = clock;
        Title = T("Floating Clock Overlay Settings");
        Width = 460;
        Height = Math.Min(760, SystemParameters.WorkArea.Height - 40);
        MinHeight = 360;
        ResizeMode = ResizeMode.CanResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Color.FromRgb(0xF5, 0xF5, 0xF7));
        FontFamily = new FontFamily("Segoe UI");

        _scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _content };
        var root = new DockPanel();
        DockPanel.SetDock(_quickBar, Dock.Top);
        DockPanel.SetDock(_tabBar, Dock.Top);
        var line = new Border { Height = 1, Background = Hairline };
        DockPanel.SetDock(line, Dock.Top);
        root.Children.Add(_quickBar);
        root.Children.Add(_tabBar);
        root.Children.Add(line);
        root.Children.Add(_scroll);
        Content = root;

        S.Changed += OnSettingsChanged;
        TC.Changed += OnTimeChanged;
        Closed += (_, _) => { S.Changed -= OnSettingsChanged; TC.Changed -= OnTimeChanged; };
        Rebuild();
    }

    // ── Change plumbing ───────────────────────────────────────

    private void OnSettingsChanged() { if (!_suppress) Rebuild(); }

    /// <summary>A change that doesn't alter which rows are shown (sliders, text): no rebuild.</summary>
    private void Set(Action<Settings> change)
    {
        _suppress = true;
        try { S.Update(change); } finally { _suppress = false; }
    }

    /// <summary>A change that can show or hide rows: rebuild the page afterwards.</summary>
    private void SetAndRebuild(Action<Settings> change) => S.Update(change);

    private string TimeSignature() => $"{TC.TimerState}|{TC.StopwatchState}|{TC.Laps.Count}|{TC.StopwatchElapsed == TimeSpan.Zero}";

    private void OnTimeChanged()
    {
        if (S.Mode != OverlayMode.Clock && S.SettingsTab == "Clock" && TimeSignature() != _timeSignature)
        {
            Rebuild();
            return;
        }
        if (_timerLive != null)
        {
            _timerLive.Text = TimeController.Hms(TC.TimerRemaining);
            _timerLive.Foreground = TC.TimerState == TimerRunState.Finished ? Brushes.Red : Brushes.Black;
        }
        if (_stopwatchLive != null) _stopwatchLive.Text = TimeController.Hms(TC.StopwatchElapsed);
    }

    private void Rebuild()
    {
        double offset = _scroll.VerticalOffset;
        _timeSignature = TimeSignature();
        _timerLive = _stopwatchLive = null;
        BuildQuickBar();
        BuildTabBar();
        _content.Children.Clear();
        switch (S.SettingsTab)
        {
            case "Look": LookTab(); break;
            case "Window": WindowTab(); break;
            case "General": GeneralTab(); break;
            default: ClockTab(); break;
        }
        Dispatcher.BeginInvoke(() => _scroll.ScrollToVerticalOffset(offset), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    // ── Quick bar & tabs ──────────────────────────────────────

    private void BuildQuickBar()
    {
        _quickBar.Children.Clear();
        var toggles = new UniformGrid { Rows = 1 };
        toggles.Children.Add(QuickToggle(T("Show"), S.IsVisible, () => SetAndRebuild(s => s.IsVisible = !s.IsVisible)));
        toggles.Children.Add(QuickToggle(T("Click-Through"), S.ClickThrough, () => SetAndRebuild(s => s.ClickThrough = !s.ClickThrough)));
        toggles.Children.Add(QuickToggle(T("Adaptive"), S.AdaptiveColor, () => SetAndRebuild(s => s.AdaptiveColor = !s.AdaptiveColor)));
        toggles.Children.Add(QuickToggle(T("24-hour"), S.Use24Hour, () => SetAndRebuild(s => s.Use24Hour = !s.Use24Hour)));
        toggles.Children.Add(QuickToggle(T("Seconds"), S.ShowSeconds, () => SetAndRebuild(s => s.ShowSeconds = !s.ShowSeconds)));
        _quickBar.Children.Add(toggles);

        var row = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
        var themes = Combo(Enum.GetValues<ClockTheme>().Select(t => (t.Label(), t)), S.Theme, v => SetAndRebuild(s => s.Theme = v), 120);
        DockPanel.SetDock(themes, Dock.Right);
        themes.Margin = new Thickness(8, 0, 0, 0);
        row.Children.Add(themes);
        row.Children.Add(Segmented(SizeChoices(), S.IsFullScreen ? (SizePreset?)null : S.SizePreset,
            v => SetAndRebuild(s => s.ChooseSize(v!.Value)), small: true));
        _quickBar.Children.Add(row);
    }

    private static IEnumerable<(string, SizePreset?)> SizeChoices() =>
        new[] { SizePreset.Small, SizePreset.Medium, SizePreset.Large, SizePreset.ExtraLarge }
            .Select(p => (T(p.Label()), (SizePreset?)p));

    private void BuildTabBar()
    {
        _tabBar.Children.Clear();
        foreach (var (key, label) in new[] { ("Clock", T("Clock")), ("Look", T("Look")), ("Window", T("Window")), ("General", T("General")) })
        {
            bool on = S.SettingsTab == key || (key == "Clock" && S.SettingsTab is not ("Look" or "Window" or "General"));
            var b = new Button
            {
                Content = label, Padding = new Thickness(0, 7, 0, 7), Margin = new Thickness(2, 0, 2, 0),
                Background = on ? AccentSoft : Brushes.Transparent, Foreground = on ? Accent : Muted,
                BorderThickness = new Thickness(0), FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal, Cursor = Cursors.Hand,
            };
            b.Click += (_, _) => { S.SettingsTab = key; S.Save(); Rebuild(); _scroll.ScrollToTop(); };
            _tabBar.Children.Add(b);
        }
    }

    private static UIElement QuickToggle(string label, bool on, Action click)
    {
        var b = new Button
        {
            Content = new TextBlock { Text = label, FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis },
            MinHeight = 40, Margin = new Thickness(3, 0, 3, 0), BorderThickness = new Thickness(0),
            Background = on ? Accent : ChipOff, Foreground = on ? Brushes.White : Brushes.Black, Cursor = Cursors.Hand,
            ToolTip = label,
        };
        b.Click += (_, _) => click();
        return b;
    }

    // ── Clock tab ─────────────────────────────────────────────

    private void ClockTab()
    {
        var mode = new List<UIElement>
        {
            Pad(Segmented(Enum.GetValues<OverlayMode>().Select(m => (T(m.ToString()), (OverlayMode?)m)), S.Mode,
                v => SetAndRebuild(s => s.Mode = v!.Value))),
        };
        if (S.Mode == OverlayMode.Timer) mode.Add(TimerControls());
        if (S.Mode == OverlayMode.Stopwatch) mode.Add(StopwatchControls());
        _content.Children.Add(Card(T("MODE"), mode.ToArray()));

        var rows = new List<UIElement>
        {
            Row(T("Hour Format"), Segmented(new[] { (T("12-hour"), (bool?)false), (T("24-hour"), (bool?)true) }, S.Use24Hour,
                v => SetAndRebuild(s => s.Use24Hour = v!.Value), small: true, width: 150)),
            Toggle(T("Show Seconds"), S.ShowSeconds, v => SetAndRebuild(s => s.ShowSeconds = v)),
        };
        if (!S.Use24Hour)
        {
            rows.Add(Toggle(T("Show AM/PM"), S.ShowAmPm, v => SetAndRebuild(s => s.ShowAmPm = v)));
            if (S.ShowAmPm)
                rows.Add(Row(T("AM/PM Style"), Segmented(new[] { ("AM / PM", (bool?)true), ("am / pm", (bool?)false) }, S.AmPmUppercase,
                    v => SetAndRebuild(s => s.AmPmUppercase = v!.Value), small: true, width: 150)));
        }
        rows.Add(Toggle(T("Show Day of Week"), S.ShowDayOfWeek, v => SetAndRebuild(s => s.ShowDayOfWeek = v)));
        rows.Add(Row(T("Clock Language"), Combo(App.Languages.Prepend(("", T("System Default"))).Select(l => (l.Item2, l.Item1)),
            S.ClockLanguage, v => Set(s => s.ClockLanguage = v), 150)));
        _content.Children.Add(Card(T("TIME FORMAT"), rows.ToArray()));
    }

    private UIElement TimerControls()
    {
        var panel = new StackPanel { Margin = new Thickness(12, 4, 12, 12) };
        var state = TC.TimerState;
        if (state is TimerRunState.Idle or TimerRunState.Finished)
        {
            var fields = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            fields.Children.Add(DurationField(T("Hours"), S.TimerHours, 23, v => s => s.TimerHours = v));
            fields.Children.Add(Colon());
            fields.Children.Add(DurationField(T("Minutes"), S.TimerMinutes, 59, v => s => s.TimerMinutes = v));
            fields.Children.Add(Colon());
            fields.Children.Add(DurationField(T("Seconds"), S.TimerSeconds, 59, v => s => s.TimerSeconds = v));
            panel.Children.Add(fields);
        }
        else
        {
            _timerLive = BigTime(TimeController.Hms(TC.TimerRemaining));
            panel.Children.Add(_timerLive);
        }

        var buttons = ButtonLine();
        bool zero = S.TimerHours + S.TimerMinutes + S.TimerSeconds == 0;
        buttons.Children.Add(state switch
        {
            TimerRunState.Running => Btn(T("Pause"), TC.TimerPause),
            TimerRunState.Paused => Btn(T("Resume"), TC.TimerStart, primary: true),
            TimerRunState.Finished => Btn(T("Restart"), () => { TC.TimerReset(); TC.TimerStart(); }, primary: true),
            _ => Btn(T("Start"), TC.TimerStart, primary: true, enabled: !zero),
        });
        buttons.Children.Add(Btn(T("Reset"), TC.TimerReset, enabled: state != TimerRunState.Idle));
        panel.Children.Add(buttons);

        if (state == TimerRunState.Finished)
            panel.Children.Add(new TextBlock { Text = T("Timer finished!"), Foreground = Brushes.Red, FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 0) });
        return panel;
    }

    private UIElement StopwatchControls()
    {
        var panel = new StackPanel { Margin = new Thickness(12, 4, 12, 12) };
        _stopwatchLive = BigTime(TimeController.Hms(TC.StopwatchElapsed));
        panel.Children.Add(_stopwatchLive);

        var buttons = ButtonLine();
        switch (TC.StopwatchState)
        {
            case StopwatchRunState.Running:
                buttons.Children.Add(Btn(T("Pause"), TC.StopwatchPause));
                buttons.Children.Add(Btn(T("Lap"), TC.StopwatchLap));
                break;
            case StopwatchRunState.Paused:
                buttons.Children.Add(Btn(T("Resume"), TC.StopwatchStart, primary: true));
                break;
            default:
                buttons.Children.Add(Btn(T("Start"), TC.StopwatchStart, primary: true));
                break;
        }
        buttons.Children.Add(Btn(T("Reset"), TC.StopwatchReset,
            enabled: !(TC.StopwatchState == StopwatchRunState.Idle && TC.StopwatchElapsed == TimeSpan.Zero)));
        panel.Children.Add(buttons);

        if (TC.Laps.Count > 0)
        {
            var laps = new StackPanel();
            for (int i = 0; i < TC.Laps.Count; i++)
            {
                var split = i == 0 ? TC.Laps[0] : TC.Laps[i] - TC.Laps[i - 1];
                var line = new DockPanel { Margin = new Thickness(10, 5, 10, 5) };
                var time = new TextBlock { Text = TimeController.MmSs(split), FontSize = 11, FontFamily = new FontFamily("Cascadia Mono, Consolas") };
                DockPanel.SetDock(time, Dock.Right);
                line.Children.Add(time);
                line.Children.Add(new TextBlock { Text = string.Format(T("Lap {0}"), i + 1), FontSize = 11, Foreground = Muted, FontWeight = FontWeights.Medium });
                laps.Children.Add(line);
            }
            panel.Children.Add(new Border
            {
                Child = laps, CornerRadius = new CornerRadius(7), BorderBrush = Hairline, BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 12, 0, 0), Background = new SolidColorBrush(Color.FromRgb(0xFA, 0xFA, 0xFB)),
            });
        }
        return panel;
    }

    private UIElement DurationField(string label, int value, int max, Func<int, Action<Settings>> apply)
    {
        var box = new TextBox
        {
            Text = value.ToString("00"), Width = 58, FontSize = 22, FontWeight = FontWeights.Light,
            FontFamily = new FontFamily("Cascadia Mono, Consolas"), TextAlignment = TextAlignment.Center, Padding = new Thickness(2),
        };
        void Commit()
        {
            int v = int.TryParse(box.Text, out var n) ? Math.Clamp(n, 0, max) : value;
            box.Text = v.ToString("00");
            if (v == value) return;
            value = v;
            Set(apply(v));
            TC.UpdateTimerDuration();
        }
        box.LostKeyboardFocus += (_, _) => Commit();
        box.KeyDown += (_, e) => { if (e.Key == Key.Enter) Commit(); };
        var stack = new StackPanel();
        stack.Children.Add(box);
        stack.Children.Add(new TextBlock { Text = label, FontSize = 10, Foreground = Muted, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 3, 0, 0) });
        return stack;
    }

    private static UIElement Colon() => new TextBlock { Text = ":", FontSize = 22, Foreground = Muted, Margin = new Thickness(4, 2, 4, 0) };

    private static TextBlock BigTime(string text) => new()
    {
        Text = text, FontSize = 34, FontWeight = FontWeights.Light, FontFamily = new FontFamily("Cascadia Mono, Consolas"),
        HorizontalAlignment = HorizontalAlignment.Center,
    };

    private static StackPanel ButtonLine() => new()
    {
        Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 12, 0, 0),
    };

    // ── Look tab ──────────────────────────────────────────────

    private void LookTab()
    {
        var theme = new List<UIElement>
        {
            SubHeading(T("Theme")),
            ThemeGrid(Enum.GetValues<ClockTheme>().Where(t => !t.IsPopCulture())),
            SubHeading(T("Pop Culture")),
            ThemeGrid(Enum.GetValues<ClockTheme>().Where(t => t.IsPopCulture())),
        };
        if (S.Theme == ClockTheme.F1)
        {
            theme.Add(SubHeading(T("F1 Team")));
            var teams = new WrapPanel { Margin = new Thickness(10, 0, 10, 10) };
            foreach (var team in Enum.GetValues<F1Team>())
            {
                bool on = S.F1Team == team;
                var chip = new Border
                {
                    Width = 44, Height = 28, CornerRadius = new CornerRadius(6), Background = new SolidColorBrush(team.CarColor()),
                    BorderBrush = on ? Accent : Brushes.Transparent, BorderThickness = new Thickness(2),
                    Child = new TextBlock { Text = team.Number(), Foreground = Brushes.White, FontWeight = FontWeights.Heavy, FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
                };
                var stack = new StackPanel { Margin = new Thickness(4), Cursor = Cursors.Hand, Background = Brushes.Transparent };
                stack.Children.Add(chip);
                stack.Children.Add(new TextBlock { Text = team.Label(), FontSize = 9, Foreground = on ? Brushes.Black : Muted, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 3, 0, 0) });
                stack.MouseLeftButtonUp += (_, _) => SetAndRebuild(s => s.F1Team = team);
                teams.Children.Add(stack);
            }
            theme.Add(teams);
        }
        _content.Children.Add(Card(T("THEME"), theme.ToArray()));

        var more = new StackPanel();
        more.Children.Add(Slider(T("Letter Spacing"), S.LetterSpacing, -4, 20, v => $"{v:0}pt", v => Set(s => s.LetterSpacing = v)));
        more.Children.Add(Slider(T("Window Opacity"), S.WindowOpacity, 0.1, 1, v => $"{v * 100:0}%", v => Set(s => s.WindowOpacity = v)));
        more.Children.Add(ColorRow(T("Accent / Glow Color"), S.AccentColor, c => SetAndRebuild(s => (s.AccentR, s.AccentG, s.AccentB) = Unit(c))));
        if (S.Theme == ClockTheme.Custom)
        {
            more.Children.Add(ColorRow(T("Background Color"), S.BgColor, c => SetAndRebuild(s => (s.BgR, s.BgG, s.BgB) = Unit(c))));
            more.Children.Add(Slider(T("Background Opacity"), S.BackgroundOpacity, 0, 1, v => $"{v * 100:0}%", v => Set(s => s.BackgroundOpacity = v)));
            more.Children.Add(Slider(T("Corner Radius"), S.CornerRadius, 0, 32, v => $"{v:0}pt", v => Set(s => s.CornerRadius = v)));
            more.Children.Add(Slider(T("Border Opacity"), S.BorderOpacity, 0, 1, v => $"{v * 100:0}%", v => Set(s => s.BorderOpacity = v)));
            more.Children.Add(Slider(T("Shadow Strength"), S.ShadowStrength, 0, 1, v => $"{v * 100:0}%", v => Set(s => s.ShadowStrength = v)));
        }
        if (S.Theme is ClockTheme.Transparent or ClockTheme.Minimal)
            more.Children.Add(Slider(T("Background Opacity"), S.BackgroundOpacity, 0, 1, v => $"{v * 100:0}%", v => Set(s => s.BackgroundOpacity = v)));

        var expander = new Expander { Header = T("More Options"), IsExpanded = _moreLookOpen, Content = more, Margin = new Thickness(12, 8, 12, 8) };
        expander.Expanded += (_, _) => _moreLookOpen = true;
        expander.Collapsed += (_, _) => _moreLookOpen = false;

        _content.Children.Add(Card(T("TEXT & COLORS"),
            Row(T("Font"), Combo(Enum.GetValues<ClockFontFamily>().Select(f => (T(f.ToString()), f)), S.FontFamily, v => Set(s => s.FontFamily = v), 130)),
            Row(T("Weight"), Combo(Enum.GetValues<ClockFontWeight>().Select(w => (T(w.ToString()), w)), S.FontWeight, v => Set(s => s.FontWeight = v), 110)),
            Slider(T("Font Size"), S.FontSize, 16, 80, v => $"{v:0}pt", v => Set(s => s.FontSize = v)),
            expander));
    }

    private static (double, double, double) Unit(Color c) => (c.R / 255.0, c.G / 255.0, c.B / 255.0);

    private UIElement ThemeGrid(IEnumerable<ClockTheme> themes)
    {
        var wrap = new WrapPanel { Margin = new Thickness(8, 0, 8, 8) };
        foreach (var theme in themes) wrap.Children.Add(ThemeCard(theme));
        return wrap;
    }

    private UIElement ThemeCard(ClockTheme theme)
    {
        bool on = S.Theme == theme;
        var preview = new Grid { Width = 76, Height = 44, ClipToBounds = true };
        Brush? bg = theme switch
        {
            ClockTheme.Weather => new LinearGradientBrush(ThemeInfo.Hex("1a2a4a"), ThemeInfo.Hex("0d1520"), 90),
            ClockTheme.Dark => new SolidColorBrush(ThemeInfo.Gray(0.08)),
            ClockTheme.Light => new SolidColorBrush(ThemeInfo.Gray(0.97)),
            ClockTheme.Neon => new SolidColorBrush(Color.FromArgb(230, 0, 0, 0)),
            ClockTheme.Custom => new LinearGradientBrush(Color.FromArgb(77, 0, 0, 255), Color.FromArgb(77, 128, 0, 128), 45),
            _ when theme.IsPopCulture() => new SolidColorBrush(theme.Resolve(S).BgColor),
            _ => null,
        };
        if (theme is ClockTheme.Transparent or ClockTheme.Glass or ClockTheme.Minimal) preview.Children.Add(new Border { Background = Checkerboard() });
        if (theme == ClockTheme.Transparent) preview.Children.Add(new Border { Background = new SolidColorBrush(Color.FromArgb(89, 0, 0, 0)) });
        if (theme == ClockTheme.Glass) preview.Children.Add(new Border { Background = new LinearGradientBrush(Color.FromArgb(110, 255, 255, 255), Color.FromArgb(40, 255, 255, 255), 90), BorderBrush = new SolidColorBrush(Color.FromArgb(120, 255, 255, 255)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8) });
        if (bg != null) preview.Children.Add(new Border { Background = bg });
        var text = new TextBlock
        {
            Text = "10:10", FontSize = 11, FontWeight = FontWeights.Light, FontFamily = new FontFamily("Cascadia Mono, Consolas"),
            Foreground = new SolidColorBrush(theme.PreviewText()), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        if (theme.PreviewGlow() is Color glow)
            text.Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = glow, ShadowDepth = 0, BlurRadius = 8, Opacity = 0.8 };
        preview.Children.Add(text);

        var frame = new Border
        {
            CornerRadius = new CornerRadius(8), Child = preview, BorderBrush = on ? Accent : Hairline,
            BorderThickness = new Thickness(on ? 2 : 1),
        };
        preview.Clip = new RectangleGeometry(new Rect(0, 0, 76, 44), 7, 7);

        var stack = new StackPanel { Margin = new Thickness(4), Cursor = Cursors.Hand, Background = Brushes.Transparent, ToolTip = theme.Label() };
        stack.Children.Add(frame);
        stack.Children.Add(new TextBlock { Text = theme.Label(), FontSize = 10, Foreground = on ? Accent : Muted, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) });
        stack.MouseLeftButtonUp += (_, _) => SetAndRebuild(s => s.Theme = theme);
        return stack;
    }

    private static Brush Checkerboard()
    {
        var group = new DrawingGroup();
        group.Children.Add(new GeometryDrawing(new SolidColorBrush(ThemeInfo.Gray(0.8)), null, new RectangleGeometry(new Rect(0, 0, 16, 16))));
        var dark = new SolidColorBrush(ThemeInfo.Gray(0.6));
        group.Children.Add(new GeometryDrawing(dark, null, new RectangleGeometry(new Rect(0, 0, 8, 8))));
        group.Children.Add(new GeometryDrawing(dark, null, new RectangleGeometry(new Rect(8, 8, 8, 8))));
        return new DrawingBrush(group) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 16, 16), ViewportUnits = BrushMappingMode.Absolute };
    }

    // ── Window tab ────────────────────────────────────────────

    private void WindowTab()
    {
        var reset = new Button { Content = T("Reset Size & Position"), Padding = new Thickness(10, 5, 10, 5), Margin = new Thickness(12) };
        reset.Click += (_, _) => App.Instance.ResetPosition();
        _content.Children.Add(Card(T("SIZE & POSITION"),
            SubHeading(T("Size")),
            Pad(Segmented(SizeChoices(), S.IsFullScreen ? (SizePreset?)null : S.SizePreset, v => SetAndRebuild(s => s.ChooseSize(v!.Value)))),
            reset));

        _content.Children.Add(Card(T("BEHAVIOR"),
            Toggle(T("Click-Through"), S.ClickThrough, v => SetAndRebuild(s => s.ClickThrough = v),
                S.ClickThrough ? T("Clicks pass to apps below") + " (Ctrl+Alt+C)" : T("Drag mode active")),
            Toggle(T("Adaptive Color"), S.AdaptiveColor, v => SetAndRebuild(s => s.AdaptiveColor = v), T("Auto-adjust text color to match background")),
            Toggle(T("Show on All Displays"), S.MirrorToAllDisplays, v => SetAndRebuild(s => s.MirrorToAllDisplays = v), T("Mirror the clock to every connected monitor"))));

        var movement = new List<UIElement>
        {
            Toggle(T("Burn-in Prevention"), S.BurnInPrevention, v => SetAndRebuild(s => s.BurnInPrevention = v), T("Slowly drifts the clock to protect your display")),
        };
        if (S.BurnInPrevention)
            movement.Add(Slider(T("Drift Interval"), S.BurnInInterval, 30, 600, v => $"{v:0}s", v => Set(s => s.BurnInInterval = Math.Round(v))));
        movement.Add(Toggle(T("DVD Bounce"), S.DvdBounce, v => SetAndRebuild(s => s.DvdBounce = v), T("Clock floats around the screen bouncing off edges")));
        if (S.DvdBounce)
            movement.Add(Slider(T("Bounce Speed"), S.DvdBounceSpeed, 0.5, 5, v => $"{v:0.0}", v => Set(s => s.DvdBounceSpeed = v)));
        _content.Children.Add(Card(T("MOVEMENT"), movement.ToArray()));
    }

    // ── General tab ───────────────────────────────────────────

    private void GeneralTab()
    {
        _content.Children.Add(Card(T("GENERAL"),
            Toggle(T("Show Overlay"), S.IsVisible, v => SetAndRebuild(s => s.IsVisible = v)),
            Toggle(T("Launch at Login"), S.LaunchAtLogin, v => SetAndRebuild(s => { s.LaunchAtLogin = v; StartupRegistration.Apply(v); })),
            Toggle(T("Automatically Check for Updates"), S.AutoCheckUpdates, v => SetAndRebuild(s => s.AutoCheckUpdates = v),
                T("Shows a small pop-up when a new version is available"))));

        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "";
        var about = new StackPanel { Margin = new Thickness(12) };
        about.Children.Add(new TextBlock { Text = "Floating Clock Overlay", FontSize = 15, FontWeight = FontWeights.SemiBold });
        var created = new TextBlock { FontSize = 13, Margin = new Thickness(0, 8, 0, 0) };
        created.Inlines.Add(new System.Windows.Documents.Run(T("Created by") + " "));
        created.Inlines.Add(new System.Windows.Documents.Run("Yousa Bin Sadeque") { FontWeight = FontWeights.SemiBold });
        about.Children.Add(created);
        about.Children.Add(new TextBlock { Text = T("Free for personal and educational use."), FontSize = 13, Margin = new Thickness(0, 6, 0, 0) });
        about.Children.Add(new TextBlock
        {
            Text = T("Commercial, business, corporate, resale, SaaS, paid redistribution, internal company use, client work, contract work, monetized use, or use as a feature inside another app/product/service requires prior written permission from Yousa Bin Sadeque."),
            FontSize = 11, Foreground = Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0),
        });
        about.Children.Add(new Border { Height = 1, Background = Hairline, Margin = new Thickness(0, 10, 0, 8) });
        var links = new StackPanel { Orientation = Orientation.Horizontal };
        links.Children.Add(Link(T("Feedback"), () => OpenUrl("https://github.com/yousabinsadeque/FloatingClockOverlay/issues")));
        links.Children.Add(Link("GitHub", () => OpenUrl("https://github.com/yousabinsadeque/FloatingClockOverlay")));
        links.Children.Add(Link(T("Check for Updates"), async () => await Updater.Check(S, userInitiated: true)));
        about.Children.Add(links);
        var footer = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
        var ver = new TextBlock { Text = $"v{version}", FontSize = 11, Foreground = Faint };
        DockPanel.SetDock(ver, Dock.Right);
        footer.Children.Add(ver);
        footer.Children.Add(new TextBlock { Text = "Copyright © 2026 Yousa Bin Sadeque. All rights reserved.", FontSize = 11, Foreground = Muted, TextWrapping = TextWrapping.Wrap });
        about.Children.Add(footer);
        _content.Children.Add(Card(T("ABOUT"), about));

        var quit = new Button
        {
            Content = T("Quit Floating Clock Overlay"), Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 4, 0, 8),
            Background = new SolidColorBrush(Color.FromRgb(0xD9, 0x3B, 0x30)), Foreground = Brushes.White, BorderThickness = new Thickness(0),
        };
        quit.Click += (_, _) => Application.Current.Shutdown();
        _content.Children.Add(quit);
    }

    private static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }

    // ── Building blocks ───────────────────────────────────────

    private static Border Card(string title, params UIElement[] rows)
    {
        var panel = new StackPanel();
        panel.Children.Add(new TextBlock
        {
            Text = title, FontSize = 11, FontWeight = FontWeights.SemiBold,
            Foreground = Brushes.Gray, Margin = new Thickness(12, 10, 12, 4)
        });
        foreach (var row in rows) panel.Children.Add(row);
        return new Border
        {
            Background = Brushes.White, CornerRadius = new CornerRadius(10), BorderBrush = Hairline,
            BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 0, 14), Padding = new Thickness(0, 0, 0, 6), Child = panel,
        };
    }

    private static UIElement SubHeading(string text) =>
        new TextBlock { Text = text, FontSize = 13, Margin = new Thickness(12, 8, 12, 6) };

    private static UIElement Pad(UIElement e) => new Border { Child = e, Margin = new Thickness(12, 6, 12, 6) };

    private static UIElement Row(string label, FrameworkElement control)
    {
        var row = new DockPanel { Margin = new Thickness(12, 6, 12, 6) };
        DockPanel.SetDock(control, Dock.Right);
        row.Children.Add(control);
        row.Children.Add(new TextBlock { Text = label, FontSize = 13, VerticalAlignment = VerticalAlignment.Center });
        return row;
    }

    private static UIElement Toggle(string label, bool value, Action<bool> set, string? hint = null)
    {
        var box = new CheckBox { IsChecked = value, Margin = new Thickness(12, 6, 12, 6), VerticalContentAlignment = VerticalAlignment.Center };
        var text = new StackPanel();
        text.Children.Add(new TextBlock { Text = label, FontSize = 13 });
        if (hint != null)
            text.Children.Add(new TextBlock { Text = hint, FontSize = 11, Foreground = Faint, TextWrapping = TextWrapping.Wrap, MaxWidth = 360 });
        box.Content = text;
        box.Checked += (_, _) => set(true);
        box.Unchecked += (_, _) => set(false);
        return box;
    }

    private static UIElement Slider(string label, double value, double min, double max, Func<double, string> format, Action<double> set)
    {
        var panel = new StackPanel { Margin = new Thickness(12, 6, 12, 6) };
        var head = new DockPanel();
        var shown = new TextBlock { Text = format(value), FontSize = 11, Foreground = Muted, Width = 46, TextAlignment = TextAlignment.Right };
        DockPanel.SetDock(shown, Dock.Right);
        head.Children.Add(shown);
        head.Children.Add(new TextBlock { Text = label, FontSize = 13 });
        panel.Children.Add(head);
        var slider = new System.Windows.Controls.Slider { Minimum = min, Maximum = max, Value = Math.Clamp(value, min, max), Margin = new Thickness(0, 4, 0, 0) };
        slider.ValueChanged += (_, e) => { shown.Text = format(e.NewValue); set(e.NewValue); };
        panel.Children.Add(slider);
        return panel;
    }

    private static ComboBox Combo<TValue>(IEnumerable<(string Name, TValue Value)> items, TValue selected, Action<TValue> set, double width)
    {
        var combo = new ComboBox { Width = width, VerticalAlignment = VerticalAlignment.Center };
        foreach (var (name, value) in items)
        {
            var item = new ComboBoxItem { Content = name, Tag = value };
            combo.Items.Add(item);
            if (EqualityComparer<TValue>.Default.Equals(value, selected)) combo.SelectedItem = item;
        }
        combo.SelectionChanged += (_, _) => { if (combo.SelectedItem is ComboBoxItem { Tag: TValue v }) set(v); };
        return combo;
    }

    private static FrameworkElement Segmented<TValue>(IEnumerable<(string Name, TValue Value)> options, TValue selected, Action<TValue> set,
        bool small = false, double width = double.NaN)
    {
        var grid = new UniformGrid { Rows = 1, Width = width };
        foreach (var (name, value) in options)
        {
            bool on = EqualityComparer<TValue>.Default.Equals(value, selected);
            var b = new Button
            {
                Content = name, FontSize = small ? 11 : 12, Padding = new Thickness(6, small ? 3 : 5, 6, small ? 3 : 5),
                Background = on ? Accent : ChipOff, Foreground = on ? Brushes.White : Brushes.Black,
                BorderBrush = Brushes.White, BorderThickness = new Thickness(0.5), Cursor = Cursors.Hand,
            };
            b.Click += (_, _) => { if (!on) set(value); };
            grid.Children.Add(b);
        }
        return grid;
    }

    private static UIElement ColorRow(string label, Color color, Action<Color> set)
    {
        var swatch = new Button
        {
            Width = 28, Height = 22, Background = new SolidColorBrush(color), BorderBrush = Brushes.Gray,
            BorderThickness = new Thickness(1), Cursor = Cursors.Hand, ToolTip = label,
        };
        swatch.Click += (_, _) =>
        {
            using var dialog = new System.Windows.Forms.ColorDialog
            {
                Color = System.Drawing.Color.FromArgb(color.R, color.G, color.B), FullOpen = true,
            };
            if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                set(Color.FromRgb(dialog.Color.R, dialog.Color.G, dialog.Color.B));
        };
        return Row(label, swatch);
    }

    private static Button Btn(string label, Action click, bool primary = false, bool enabled = true)
    {
        var b = new Button
        {
            Content = label, Padding = new Thickness(14, 5, 14, 5), Margin = new Thickness(4, 0, 4, 0), IsEnabled = enabled,
            Background = primary && enabled ? Accent : ChipOff, Foreground = primary && enabled ? Brushes.White : Brushes.Black,
            BorderThickness = new Thickness(0),
        };
        b.Click += (_, _) => click();
        return b;
    }

    private static UIElement Link(string label, Action click)
    {
        var t = new TextBlock { Text = label, FontSize = 11, Foreground = Muted, Margin = new Thickness(0, 0, 14, 0), Cursor = Cursors.Hand, TextDecorations = TextDecorations.Underline };
        t.MouseLeftButtonUp += (_, _) => click();
        return t;
    }
}
