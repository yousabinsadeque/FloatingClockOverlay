using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using Forms = System.Windows.Forms;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using Point = System.Windows.Point;
using Size = System.Windows.Size;

namespace FloatingClockOverlay;

public partial class ClockWindow : Window
{
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TRANSPARENT = 0x20;
    private const int WS_EX_LAYERED = 0x80;
    private const int WM_HOTKEY = 0x0312;
    private const int WM_NCHITTEST = 0x0084;
    private const int WM_ENTERSIZEMOVE = 0x0231;
    private const int WM_EXITSIZEMOVE = 0x0232;
    private const int HOTKEY_ID = 9000;
    private const uint MOD_CONTROL = 0x0002;
    private const uint MOD_ALT = 0x0001;
    private const uint VK_C = 0x43;
    private const uint WDA_EXCLUDEFROMCAPTURE = 0x11;
    private const uint SWP_NOSIZE = 0x0001, SWP_NOZORDER = 0x0004, SWP_NOACTIVATE = 0x0010;

    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hWnd, int nIndex);
    [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
    [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    [DllImport("user32.dll")] private static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

    private static readonly Dictionary<string, char> NativeZero = new()
    {
        ["ar"] = '٠', ["hi"] = '०', ["bn"] = '০', ["fa"] = '۰', ["th"] = '๐', ["my"] = '၀',
    };

    public Settings Settings { get; }
    /// <summary>Device name of the display a mirror clock belongs to; null for the main clock.</summary>
    public string? MirrorScreen { get; }
    private bool IsMirror => MirrorScreen != null;

    private readonly DispatcherTimer _clockTimer;
    private readonly DispatcherTimer _colorTimer;
    private readonly DispatcherTimer _flashTimer;
    private DispatcherTimer? _burnInTimer;
    private DispatcherTimer? _glideTimer;
    private IntPtr _hwnd;
    private bool _useWhiteText = true;
    private bool _flashOn = true;
    private int _burnInDirection = 1;
    private string _layoutKey = "";
    private bool _burnInOn;
    private double _burnInInterval;
    private Size _sizeAtMoveStart;

    // DVD bounce state, in physical pixels
    private bool _bouncing;
    private double _dvdX, _dvdY, _dvdVX, _dvdVY;
    private TimeSpan _dvdLast;

    public ClockWindow(Settings settings, string? mirrorScreen = null)
    {
        InitializeComponent();
        Settings = settings;
        MirrorScreen = mirrorScreen;
        MinWidth = 80; MinHeight = 30; MaxWidth = 3000; MaxHeight = 1000;

        ApplyLayout(force: true);
        if (!Settings.IsFullScreen) RestorePosition();

        _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _clockTimer.Tick += (_, _) => UpdateClock();
        _clockTimer.Start();

        _colorTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _colorTimer.Tick += (_, _) => UpdateAdaptiveColor();
        _colorTimer.Start();

        _flashTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
        _flashTimer.Tick += (_, _) =>
        {
            bool finished = Settings.Mode == OverlayMode.Timer && TimeController.Shared.TimerState == TimerRunState.Finished;
            bool next = finished ? !_flashOn : true;
            if (next != _flashOn) { _flashOn = next; UpdateClock(); }
        };
        _flashTimer.Start();

        Settings.Changed += ApplySettings;
        TimeController.Shared.Changed += UpdateClock;
        WeatherService.Shared.Changed += OnWeatherChanged;

        // Create the native window now so the hotkey works even if the clock starts hidden.
        new WindowInteropHelper(this).EnsureHandle();
        ApplySettings();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;
        HwndSource.FromHwnd(_hwnd)?.AddHook(WndProc);
        if (!IsMirror) RegisterHotKeyWithRetry(5);
        // Hide our own window from screen captures so adaptive color samples what's behind it.
        if (Environment.GetEnvironmentVariable("FCO_ALLOW_CAPTURE") != "1")
            SetWindowDisplayAffinity(_hwnd, WDA_EXCLUDEFROMCAPTURE);
        ApplyClickThrough();
        UpdateDvdBounce();
    }

    private void RegisterHotKeyWithRetry(int attemptsLeft)
    {
        if (RegisterHotKey(_hwnd, HOTKEY_ID, MOD_CONTROL | MOD_ALT, VK_C) || attemptsLeft <= 0) return;
        var retry = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        retry.Tick += (_, _) => { retry.Stop(); RegisterHotKeyWithRetry(attemptsLeft - 1); };
        retry.Start();
    }

    protected override void OnClosed(EventArgs e)
    {
        Settings.Changed -= ApplySettings;
        TimeController.Shared.Changed -= UpdateClock;
        WeatherService.Shared.Changed -= OnWeatherChanged;
        _clockTimer.Stop(); _colorTimer.Stop(); _flashTimer.Stop(); _burnInTimer?.Stop(); _glideTimer?.Stop();
        StopDvdBounce(returnHome: false);
        if (!IsMirror) UnregisterHotKey(_hwnd, HOTKEY_ID);
        base.OnClosed(e);
    }

    private void OnWeatherChanged()
    {
        if (Settings.Theme == ClockTheme.Weather) UpdateClock();
    }

    // ── Window messages: hotkey, edge resizing, end of drag ───

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        switch (msg)
        {
            case WM_HOTKEY when wParam.ToInt32() == HOTKEY_ID:
                ToggleClickThrough();
                handled = true;
                break;

            case WM_NCHITTEST when !Settings.ClickThrough && !Settings.IsFullScreen && !_bouncing:
                int hit = EdgeHitTest(lParam);
                if (hit != 0) { handled = true; return new IntPtr(hit); }
                break;

            case WM_ENTERSIZEMOVE:
                _sizeAtMoveStart = new Size(ActualWidth, ActualHeight);
                break;

            case WM_EXITSIZEMOVE:
                bool resized = Math.Abs(ActualWidth - _sizeAtMoveStart.Width) > 0.5 ||
                               Math.Abs(ActualHeight - _sizeAtMoveStart.Height) > 0.5;
                SavePosition();
                if (resized && !Settings.IsFullScreen)
                {
                    double w = ActualWidth, h = ActualHeight;
                    Settings.Update(s => { s.SizePreset = SizePreset.Custom; s.CustomWidth = w; s.CustomHeight = h; });
                }
                break;
        }
        return IntPtr.Zero;
    }

    // Lets the user drag any edge or corner to resize, like the Mac version.
    private int EdgeHitTest(IntPtr lParam)
    {
        int x = unchecked((short)(long)lParam), y = unchecked((short)((long)lParam >> 16));
        if (!GetWindowRect(_hwnd, out var r)) return 0;
        int edge = (int)Math.Ceiling(6 * DpiScale);
        bool left = x < r.Left + edge, right = x >= r.Right - edge;
        bool top = y < r.Top + edge, bottom = y >= r.Bottom - edge;
        if (top && left) return 13;
        if (top && right) return 14;
        if (bottom && left) return 16;
        if (bottom && right) return 17;
        if (left) return 10;
        if (right) return 11;
        if (top) return 12;
        if (bottom) return 15;
        return 0;
    }

    // ── Settings → window ─────────────────────────────────────

    private void ApplySettings()
    {
        Opacity = Math.Clamp(Settings.WindowOpacity, 0.1, 1.0);
        ApplyLayout(force: false);
        ApplyClickThrough();
        ApplyTheme();
        UpdateBurnIn();
        UpdateDvdBounce();
        UpdateClock();

        if (Settings.IsVisible && !IsVisible) Show();
        else if (!Settings.IsVisible && IsVisible) Hide();
    }

    private void ApplyLayout(bool force)
    {
        var card = Settings.CardSize;
        string key = $"{Settings.IsFullScreen}|{card.Width:0.#}|{card.Height:0.#}";
        if (!force && key == _layoutKey) return;
        bool wasFullScreen = _layoutKey.StartsWith("True");
        _layoutKey = key;

        if (Settings.IsFullScreen)
        {
            StopDvdBounce(returnHome: false);
            var b = ScreenBoundsDip(CurrentScreen());
            Left = b.Left; Top = b.Top; Width = b.Width; Height = b.Height;
            Card.Width = card.Width; Card.Height = card.Height;
            Card.HorizontalAlignment = HorizontalAlignment.Right;
            Card.VerticalAlignment = VerticalAlignment.Top;
            Card.Margin = new Thickness(24);
            return;
        }

        Card.Width = double.NaN; Card.Height = double.NaN;
        Card.HorizontalAlignment = HorizontalAlignment.Stretch;
        Card.VerticalAlignment = VerticalAlignment.Stretch;
        Card.Margin = new Thickness(0);
        Width = card.Width; Height = card.Height;

        if (wasFullScreen) RestorePosition();
        else if (!force) ClampToScreen();
    }

    private void ApplyClickThrough()
    {
        Handles.Visibility = Settings.ClickThrough ? Visibility.Collapsed : Visibility.Visible;
        if (_hwnd == IntPtr.Zero) return;
        int style = GetWindowLong(_hwnd, GWL_EXSTYLE);
        int wanted = Settings.ClickThrough ? style | WS_EX_TRANSPARENT | WS_EX_LAYERED : style & ~WS_EX_TRANSPARENT;
        if (wanted != style) SetWindowLong(_hwnd, GWL_EXSTYLE, wanted);
    }

    private ThemeStyle CurrentStyle => Settings.Theme.Resolve(Settings);

    private void ApplyTheme()
    {
        var style = CurrentStyle;
        var theme = Settings.Theme;
        double cr = style.CornerRadius;

        BgFill.CornerRadius = new CornerRadius(cr);
        BgFill.Background = !style.UseGlass && theme != ClockTheme.Weather && style.BgOpacity > 0
            ? new SolidColorBrush(style.BgColor.WithOpacity(style.BgColor.A / 255.0 * style.BgOpacity))
            : null;

        GlassLayer.Visibility = style.UseGlass ? Visibility.Visible : Visibility.Collapsed;
        if (style.UseGlass) BuildGlass(cr);

        Anim.Visibility = theme.IsAnimated() ? Visibility.Visible : Visibility.Collapsed;
        Anim.Configure(theme, Settings.F1Team, cr);

        BorderLayer.CornerRadius = new CornerRadius(cr);
        BorderLayer.BorderBrush = style.BorderOpacity > 0
            ? new SolidColorBrush(style.BorderColor.WithOpacity(style.BorderColor.A / 255.0 * style.BorderOpacity))
            : null;

        DashedOutline.RadiusX = DashedOutline.RadiusY = Math.Max(4, Settings.CornerRadius);

        var family = Settings.FontFamily.Family();
        ClockText.SetFont(family, Settings.FontWeight.Weight(), Math.Clamp(Settings.FontSize, 8, 200), Settings.LetterSpacing);
        DayText.FontFamily = family;
        DayText.FontSize = Math.Max(9, Settings.FontSize * 0.22);
        DayText.FontWeight = FontWeights.Medium;
        BadgeText.FontSize = Math.Max(9, Settings.FontSize * 0.18);
    }

    // Approximates the Mac's layered "liquid glass" card. WPF overlays can't blur
    // what's behind them, so a soft tint stands in for the blur layer.
    private void BuildGlass(double cornerRadius)
    {
        double cr = Math.Max(8, cornerRadius);
        bool dark = IsSystemDark();
        Color W(double a) => Colors.White.WithOpacity(a);
        LinearGradientBrush V(params (Color c, double at)[] stops)
        {
            var b = new LinearGradientBrush { StartPoint = new Point(0.5, 0), EndPoint = new Point(0.5, 1) };
            foreach (var (c, at) in stops) b.GradientStops.Add(new GradientStop(c, at));
            return b;
        }

        GlassLayer.Children.Clear();
        GlassLayer.Children.Add(new System.Windows.Controls.Border
        {
            CornerRadius = new CornerRadius(cr),
            Background = new SolidColorBrush(dark ? Colors.Black.WithOpacity(0.22) : Colors.White.WithOpacity(0.22)),
        });
        GlassLayer.Children.Add(new System.Windows.Controls.Border
        {
            CornerRadius = new CornerRadius(cr),
            Background = V((W(dark ? 0.08 : 0.15), 0), (W(dark ? 0.02 : 0.05), 1)),
        });
        GlassLayer.Children.Add(new System.Windows.Controls.Border
        {
            CornerRadius = new CornerRadius(cr),
            Margin = new Thickness(1, 1, 1, 0),
            Background = V((W(dark ? 0.20 : 0.35), 0), (W(dark ? 0.06 : 0.12), 0.25), (Colors.Transparent, 0.5)),
        });
        GlassLayer.Children.Add(new System.Windows.Controls.Border
        {
            CornerRadius = new CornerRadius(cr - 0.5),
            Margin = new Thickness(0.5),
            BorderThickness = new Thickness(1),
            BorderBrush = V((W(dark ? 0.30 : 0.50), 0), (W(dark ? 0.05 : 0.10), 0.4), (W(0.02), 1)),
        });
        GlassLayer.Children.Add(new System.Windows.Controls.Border
        {
            CornerRadius = new CornerRadius(cr),
            BorderThickness = new Thickness(0.5),
            BorderBrush = V((W(dark ? 0.18 : 0.30), 0), (W(dark ? 0.06 : 0.10), 0.5), (W(0.03), 1)),
        });
    }

    private static bool IsSystemDark()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int v && v == 0;
        }
        catch { return true; }
    }

    // ── Text ──────────────────────────────────────────────────

    private CultureInfo ClockCulture =>
        string.IsNullOrEmpty(Settings.ClockLanguage)
            ? CultureInfo.CurrentCulture
            : CultureInfo.GetCultureInfo(Settings.ClockLanguage);

    private string Localize(string s)
    {
        if (!NativeZero.TryGetValue(ClockCulture.TwoLetterISOLanguageName, out var zero)) return s;
        var chars = s.ToCharArray();
        for (int i = 0; i < chars.Length; i++)
            if (chars[i] >= '0' && chars[i] <= '9') chars[i] = (char)(zero + (chars[i] - '0'));
        return new string(chars);
    }

    private string ClockTimeString(DateTime now)
    {
        var culture = ClockCulture;
        string format = Settings.Use24Hour
            ? (Settings.ShowSeconds ? "HH:mm:ss" : "HH:mm")
            : Settings.ShowAmPm
                ? (Settings.ShowSeconds ? "h:mm:ss tt" : "h:mm tt")
                : (Settings.ShowSeconds ? "h:mm:ss" : "h:mm");
        string text = now.ToString(format, culture).Trim();
        if (!Settings.Use24Hour && Settings.ShowAmPm && !Settings.AmPmUppercase)
        {
            var dtf = culture.DateTimeFormat;
            foreach (var d in new[] { dtf.AMDesignator, dtf.PMDesignator })
                if (!string.IsNullOrEmpty(d)) text = text.Replace(d, d.ToLower(culture));
        }
        return Localize(text);
    }

    public void UpdateClock()
    {
        var now = DateTime.Now;
        var tc = TimeController.Shared;
        var style = CurrentStyle;

        ClockText.Text = Settings.Mode switch
        {
            OverlayMode.Timer => TimeController.Hms(tc.TimerRemaining),
            OverlayMode.Stopwatch => TimeController.Hms(tc.StopwatchElapsed),
            _ => ClockTimeString(now),
        };

        var textColor = ActiveTextColor(style);
        ClockText.Foreground = new SolidColorBrush(textColor);

        bool showDay = Settings.ShowDayOfWeek && Settings.Mode == OverlayMode.Clock;
        DayText.Visibility = showDay ? Visibility.Visible : Visibility.Collapsed;
        if (showDay)
        {
            DayText.Text = ClockCulture.DateTimeFormat.GetDayName(now.DayOfWeek);
            DayText.Foreground = new SolidColorBrush(textColor.WithOpacity(0.6));
        }

        var ws = WeatherService.Shared;
        bool showWeather = Settings.Theme == ClockTheme.Weather && ws.IsLoaded;
        WeatherText.Visibility = showWeather ? Visibility.Visible : Visibility.Collapsed;
        if (showWeather)
        {
            WeatherText.Text = $"{ws.Palette.Emoji} {ws.Temperature}°";
            WeatherText.Foreground = new SolidColorBrush(ws.Palette.Text.WithOpacity(0.8));
        }

        string badge = ModeBadge();
        BadgeText.Visibility = badge.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        BadgeText.Text = badge;
        BadgeText.Foreground = new SolidColorBrush(style.TextColor.WithOpacity(0.5));

        // Two layered shadows: a neon glow for glowing themes, a soft drop shadow otherwise.
        double o1 = _flashOn ? 0.9 : 0.4, o2 = _flashOn ? 0.5 : 0.2;
        if (style.UseNeonGlow)
        {
            SetShadow(Shadow1, style.GlowColor, o1, 20, 0);
            SetShadow(Shadow2, style.GlowColor, o2, 44, 0);
        }
        else
        {
            SetShadow(Shadow1, Colors.Black, style.ShadowOpacity * o1, 6, 1);
            SetShadow(Shadow2, Colors.Black, style.ShadowOpacity * o2, 16, 4);
        }
    }

    private static void SetShadow(System.Windows.Media.Effects.DropShadowEffect e, Color c, double opacity, double blur, double depth)
    {
        e.Color = c; e.Opacity = Math.Clamp(opacity, 0, 1); e.BlurRadius = blur; e.ShadowDepth = depth;
    }

    private Color ActiveTextColor(ThemeStyle style)
    {
        if (Settings.Mode == OverlayMode.Timer && TimeController.Shared.TimerState == TimerRunState.Finished)
            return _flashOn ? Colors.Red : style.TextColor;
        if (AdaptiveApplies) return _useWhiteText ? Colors.White : Colors.Black;
        return style.TextColor;
    }

    private string ModeBadge()
    {
        var tc = TimeController.Shared;
        return Settings.Mode switch
        {
            OverlayMode.Timer => tc.TimerState switch
            {
                TimerRunState.Running => "TIMER ▶",
                TimerRunState.Paused => "TIMER ⏸",
                TimerRunState.Finished => "TIMER ✓",
                _ => "TIMER",
            },
            OverlayMode.Stopwatch => tc.StopwatchState switch
            {
                StopwatchRunState.Running => "STOPWATCH ▶",
                StopwatchRunState.Paused => "STOPWATCH ⏸",
                _ => "STOPWATCH",
            },
            _ => "",
        };
    }

    // ── Adaptive color ────────────────────────────────────────

    // Pop-culture themes paint opaque artwork behind the text, so what's on the
    // desktop says nothing about contrast. Weather is see-through, so it adapts.
    private bool AdaptiveApplies => Settings.AdaptiveColor && !Settings.Theme.IsPopCulture();

    private void UpdateAdaptiveColor()
    {
        if (!AdaptiveApplies || !IsVisible) return;
        double screen = SampleBrightness();
        if (screen < 0) return;

        // The text sits on the theme's card, blended over the desktop.
        var style = CurrentStyle;
        double brightness = screen;
        if (!style.UseGlass)
        {
            double a = Math.Clamp(style.BgOpacity * style.BgColor.A / 255.0, 0, 1);
            double card = (0.2126 * style.BgColor.R + 0.7152 * style.BgColor.G + 0.0722 * style.BgColor.B) / 255.0;
            brightness = a * card + (1 - a) * screen;
        }

        bool before = _useWhiteText;
        if (_useWhiteText && brightness > 0.55) _useWhiteText = false;
        else if (!_useWhiteText && brightness < 0.45) _useWhiteText = true;
        if (before != _useWhiteText) UpdateClock();
    }

    private double SampleBrightness()
    {
        try
        {
            int x, y, w, h;
            if (Settings.IsFullScreen)
            {
                // Only the card, not the whole display.
                var tl = Card.PointToScreen(new Point(0, 0));
                var br = Card.PointToScreen(new Point(Card.ActualWidth, Card.ActualHeight));
                x = (int)tl.X; y = (int)tl.Y; w = (int)(br.X - tl.X); h = (int)(br.Y - tl.Y);
            }
            else
            {
                // Ask Windows for the window's on-screen rectangle instead of scaling
                // WPF units by hand, which goes wrong when monitors use different scaling.
                if (!GetWindowRect(_hwnd, out var r)) return -1;
                x = r.Left; y = r.Top; w = r.Right - r.Left; h = r.Bottom - r.Top;
            }
            w = Math.Max(1, w); h = Math.Max(1, h);

            using var bmp = new Bitmap(w, h);
            using (var g = Graphics.FromImage(bmp))
                g.CopyFromScreen(x, y, 0, 0, new System.Drawing.Size(w, h));

            const int grid = 8;
            double total = 0;
            for (int i = 0; i < grid; i++)
            for (int j = 0; j < grid; j++)
            {
                var c = bmp.GetPixel(i * (w - 1) / (grid - 1), j * (h - 1) / (grid - 1));
                total += (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255.0;
            }
            return total / (grid * grid);
        }
        catch
        {
            return -1;
        }
    }

    // ── Screens & position ────────────────────────────────────

    private static double? _dpiScale;
    /// <summary>Physical pixels per WPF unit (the app is system-DPI aware).</summary>
    public static double DpiScale
    {
        get
        {
            if (_dpiScale is double d) return d;
            using var g = Graphics.FromHwnd(IntPtr.Zero);
            return (_dpiScale = g.DpiX / 96.0).Value;
        }
    }

    private static Rect ToDip(Rectangle r) =>
        new(r.X / DpiScale, r.Y / DpiScale, r.Width / DpiScale, r.Height / DpiScale);

    public static Rect WorkAreaDip(Forms.Screen s) => ToDip(s.WorkingArea);
    public static Rect ScreenBoundsDip(Forms.Screen s) => ToDip(s.Bounds);

    private Forms.Screen CurrentScreen()
    {
        if (IsMirror)
        {
            var match = Forms.Screen.AllScreens.FirstOrDefault(s => s.DeviceName == MirrorScreen);
            if (match != null) return match;
        }
        double l = double.IsNaN(Left) ? 0 : Left, t = double.IsNaN(Top) ? 0 : Top;
        var center = new System.Drawing.Point((int)((l + ActualWidth / 2) * DpiScale), (int)((t + ActualHeight / 2) * DpiScale));
        return Forms.Screen.FromPoint(center);
    }

    private static bool IsOnScreen(double left, double top, double width, double height)
    {
        var rect = new Rect(left, top, width, height);
        return Forms.Screen.AllScreens.Any(s => WorkAreaDip(s).IntersectsWith(rect));
    }

    private Point DefaultPosition()
    {
        var screen = IsMirror ? CurrentScreen() : Forms.Screen.PrimaryScreen ?? Forms.Screen.AllScreens[0];
        var wa = WorkAreaDip(screen);
        return new Point(wa.Right - Width - 20, wa.Top + 20);
    }

    private void RestorePosition()
    {
        double? l = Settings.Left, t = Settings.Top;
        if (IsMirror && Settings.MirrorPositions.TryGetValue(MirrorScreen!, out var p) && p.Length == 2)
        { l = p[0]; t = p[1]; }
        else if (IsMirror) { l = null; t = null; }

        if (l is double left && t is double top && IsOnScreen(left, top, Width, Height))
        {
            Left = left; Top = top;
        }
        else
        {
            var d = DefaultPosition();
            Left = d.X; Top = d.Y;
        }
    }

    private void ClampToScreen()
    {
        var wa = WorkAreaDip(CurrentScreen());
        Left = Math.Max(wa.Left, Math.Min(Left, wa.Right - Width));
        Top = Math.Max(wa.Top, Math.Min(Top, wa.Bottom - Height));
    }

    public void ResetPosition()
    {
        StopDvdBounce(returnHome: false);
        var d = DefaultPosition();
        Left = d.X; Top = d.Y;
        SavePosition();
    }

    private void SavePosition()
    {
        // While bouncing or full screen, keep the last normal spot as the saved one.
        if (_bouncing || Settings.IsFullScreen) return;
        if (IsMirror) Settings.MirrorPositions[MirrorScreen!] = new[] { Left, Top };
        else { Settings.Left = Left; Settings.Top = Top; }
        Settings.Save();
    }

    private void Card_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            App.OpenSettings();
            return;
        }
        if (e.ButtonState == MouseButtonState.Pressed && !Settings.IsFullScreen && !_bouncing)
        {
            DragMove();
            SavePosition();
        }
    }

    public void ToggleClickThrough() => Settings.Update(s => s.ClickThrough = !s.ClickThrough);

    public void ToggleVisibility() => Settings.Update(s => s.IsVisible = !s.IsVisible);

    // Moves smoothly to a spot (in WPF units), easing in and out.
    private void GlideTo(double left, double top, double seconds, Action? done = null)
    {
        _glideTimer?.Stop();
        double fromL = Left, fromT = Top;
        var start = DateTime.UtcNow;
        _glideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(15) };
        _glideTimer.Tick += (_, _) =>
        {
            double p = Math.Min(1, (DateTime.UtcNow - start).TotalSeconds / seconds);
            double e = p < 0.5 ? 2 * p * p : 1 - Math.Pow(-2 * p + 2, 2) / 2;
            Left = fromL + (left - fromL) * e;
            Top = fromT + (top - fromT) * e;
            if (p >= 1) { _glideTimer!.Stop(); done?.Invoke(); }
        };
        _glideTimer.Start();
    }

    // ── Burn-in prevention: nudge the clock a few pixels now and then ──

    private void UpdateBurnIn()
    {
        if (Settings.BurnInPrevention == _burnInOn && Settings.BurnInInterval == _burnInInterval) return;
        _burnInOn = Settings.BurnInPrevention;
        _burnInInterval = Settings.BurnInInterval;
        _burnInTimer?.Stop();
        if (!_burnInOn) return;
        _burnInTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(Math.Max(30, _burnInInterval)) };
        _burnInTimer.Tick += (_, _) => Drift();
        _burnInTimer.Start();
    }

    private void Drift()
    {
        if (Settings.IsFullScreen || _bouncing || !IsVisible) return;
        _burnInDirection *= -1;
        double d = 4 * _burnInDirection;
        var wa = WorkAreaDip(CurrentScreen());
        double l = Math.Max(wa.Left, Math.Min(Left + d, wa.Right - Width));
        double t = Math.Max(wa.Top, Math.Min(Top + d, wa.Bottom - Height));
        GlideTo(l, t, 1.5, SavePosition);
    }

    // ── DVD bounce: float around the screen, bouncing off the edges ──

    private void UpdateDvdBounce()
    {
        bool want = Settings.DvdBounce && !Settings.IsFullScreen && _hwnd != IntPtr.Zero;
        if (want && !_bouncing) StartDvdBounce();
        else if (!want && _bouncing) StopDvdBounce(returnHome: true);
        else if (want)
        {
            // Speed changed: keep the direction, change the length.
            double len = Math.Sqrt(_dvdVX * _dvdVX + _dvdVY * _dvdVY);
            double speed = Settings.DvdBounceSpeed * DpiScale;
            if (len > 0 && Math.Abs(len - speed) > 0.001) { _dvdVX = _dvdVX / len * speed; _dvdVY = _dvdVY / len * speed; }
        }
    }

    private void StartDvdBounce()
    {
        _glideTimer?.Stop();
        SavePosition();
        if (!GetWindowRect(_hwnd, out var r)) return;
        _bouncing = true;
        _dvdX = r.Left; _dvdY = r.Top;
        double speed = Settings.DvdBounceSpeed * DpiScale;
        double angle = 0.3 + Random.Shared.NextDouble() * 0.9;
        _dvdVX = speed * Math.Cos(angle);
        _dvdVY = -speed * Math.Sin(angle);
        _dvdLast = TimeSpan.Zero;
        CompositionTarget.Rendering += DvdTick;
    }

    private void StopDvdBounce(bool returnHome)
    {
        if (!_bouncing) return;
        CompositionTarget.Rendering -= DvdTick;
        _bouncing = false;
        if (!returnHome || Settings.IsFullScreen) return;
        double? l = Settings.Left, t = Settings.Top;
        if (IsMirror && Settings.MirrorPositions.TryGetValue(MirrorScreen!, out var p) && p.Length == 2) { l = p[0]; t = p[1]; }
        if (l is double left && t is double top) GlideTo(left, top, 0.45);
    }

    private void DvdTick(object? sender, EventArgs e)
    {
        var now = ((RenderingEventArgs)e).RenderingTime;
        double dt = _dvdLast == TimeSpan.Zero ? 1 : Math.Min((now - _dvdLast).TotalSeconds, 0.05) * 60;
        _dvdLast = now;
        if (dt <= 0 || !GetWindowRect(_hwnd, out var r)) return;

        double w = r.Right - r.Left, h = r.Bottom - r.Top;
        double x = _dvdX + _dvdVX * dt, y = _dvdY + _dvdVY * dt;

        var screen = Forms.Screen.FromPoint(new System.Drawing.Point((int)(_dvdX + w / 2), (int)(_dvdY + h / 2)));
        var wa = screen.WorkingArea;

        bool OtherScreenAt(double cx, double cy)
        {
            var p = new System.Drawing.Point((int)cx, (int)cy);
            return Forms.Screen.AllScreens.Any(s => s.DeviceName != screen.DeviceName && s.WorkingArea.Contains(p));
        }

        // Left/right edges bounce unless another display continues that way.
        if (x < wa.Left && !OtherScreenAt(x + w / 2, y + h / 2)) { x = wa.Left; _dvdVX = Math.Abs(_dvdVX); }
        else if (x + w > wa.Right && !OtherScreenAt(x + w / 2, y + h / 2)) { x = wa.Right - w; _dvdVX = -Math.Abs(_dvdVX); }
        if (y < wa.Top) { y = wa.Top; _dvdVY = Math.Abs(_dvdVY); }
        else if (y + h > wa.Bottom) { y = wa.Bottom - h; _dvdVY = -Math.Abs(_dvdVY); }

        // Never settle in a gap between displays.
        var centre = new System.Drawing.Point((int)(x + w / 2), (int)(y + h / 2));
        if (!Forms.Screen.AllScreens.Any(s => s.WorkingArea.Contains(centre)))
        {
            var near = Forms.Screen.FromPoint(centre).WorkingArea;
            x = Math.Max(near.Left, Math.Min(x, near.Right - w));
            y = Math.Max(near.Top, Math.Min(y, near.Bottom - h));
        }

        _dvdX = x; _dvdY = y;
        SetWindowPos(_hwnd, IntPtr.Zero, (int)Math.Round(x), (int)Math.Round(y), 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
    }
}
