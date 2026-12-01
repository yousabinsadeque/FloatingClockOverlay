using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Color = System.Windows.Media.Color;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;
using Size = System.Windows.Size;
using static FloatingClockOverlay.ThemeInfo;

namespace FloatingClockOverlay;

// Animated backgrounds for the Weather and pop-culture themes, redrawn at 30 fps.
// Port of AnimatedThemeBackground.swift; same particles, speeds and colours.
public class AnimatedBackground : FrameworkElement
{
    private ClockTheme _theme;
    private F1Team _team;
    private double _cornerRadius;
    private bool _hooked;
    private TimeSpan _lastFrame;
    private static readonly DateTime Epoch = new(2001, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public AnimatedBackground()
    {
        IsHitTestVisible = false;
        Loaded += (_, _) => UpdateHook();
        Unloaded += (_, _) => Unhook();
        IsVisibleChanged += (_, _) => UpdateHook();
    }

    public void Configure(ClockTheme theme, F1Team team, double cornerRadius)
    {
        _theme = theme; _team = team; _cornerRadius = cornerRadius;
        if (theme == ClockTheme.Weather) WeatherService.Shared.StartIfNeeded();
        UpdateHook();
        InvalidateVisual();
    }

    private void UpdateHook()
    {
        bool want = IsLoaded && IsVisible && _theme.IsAnimated();
        if (want && !_hooked) { CompositionTarget.Rendering += OnFrame; _hooked = true; }
        else if (!want) Unhook();
    }

    private void Unhook()
    {
        if (!_hooked) return;
        CompositionTarget.Rendering -= OnFrame;
        _hooked = false;
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        var now = ((RenderingEventArgs)e).RenderingTime;
        if (now - _lastFrame < TimeSpan.FromMilliseconds(33)) return;
        _lastFrame = now;
        InvalidateVisual();
    }

    private static SolidColorBrush B(Color c, double a) => new(c.WithOpacity(c.A / 255.0 * a));
    private static void Dot(DrawingContext dc, Color c, double a, double x, double y, double r) =>
        dc.DrawEllipse(B(c, a), null, new Point(x, y), r, r);
    private static void Line(DrawingContext dc, Color c, double a, double w, double x1, double y1, double x2, double y2) =>
        dc.DrawLine(new Pen(B(c, a), w), new Point(x1, y1), new Point(x2, y2));

    protected override void OnRender(DrawingContext dc)
    {
        var size = new Size(ActualWidth, ActualHeight);
        if (size.Width <= 0 || size.Height <= 0 || !_theme.IsAnimated()) return;
        double t = (DateTime.UtcNow - Epoch).TotalSeconds;

        bool clip = _theme.IsPopCulture();
        if (clip) dc.PushClip(new RectangleGeometry(new Rect(size), _cornerRadius, _cornerRadius));
        switch (_theme)
        {
            case ClockTheme.Weather: DrawWeather(dc, size, t); break;
            case ClockTheme.ToyStory: DrawToyStory(dc, size, t); break;
            case ClockTheme.F1: DrawF1(dc, size, t); break;
            case ClockTheme.Naruto: DrawNaruto(dc, size, t); break;
            case ClockTheme.WeatheringYou: DrawWeathering(dc, size, t); break;
            case ClockTheme.YourName: DrawYourName(dc, size, t); break;
            case ClockTheme.Frozen: DrawFrozen(dc, size, t); break;
            case ClockTheme.OnePiece: DrawOnePiece(dc, size, t); break;
        }
        if (clip) dc.Pop();
    }

    private static void Fill(DrawingContext dc, Size size, string hex) =>
        dc.DrawRectangle(new SolidColorBrush(Hex(hex)), null, new Rect(size));

    // ── Weather ───────────────────────────────────────────────

    private static void DrawWeather(DrawingContext dc, Size size, double t)
    {
        var ws = WeatherService.Shared;
        var p = ws.Palette;
        bool night = ws.TimeOfDay == TimeOfDay.Night;
        switch (ws.Condition)
        {
            case WeatherCondition.Rain: Rain(dc, size, t, p); break;
            case WeatherCondition.Snow: Snow(dc, size, t, p); break;
            case WeatherCondition.Thunderstorm: Rain(dc, size, t, p); Lightning(dc, size, t, p); break;
            case WeatherCondition.Hot: if (night) Stars(dc, size, t, p); else SunRays(dc, size, t, p, true); break;
            case WeatherCondition.Clear: if (night) Stars(dc, size, t, p); else SunRays(dc, size, t, p, false); break;
            case WeatherCondition.Cloudy: Clouds(dc, size, t, p); break;
            case WeatherCondition.Fog: Fog(dc, size, t, p); break;
        }
    }

    private static void Rain(DrawingContext dc, Size size, double t, WeatherPalette p)
    {
        for (int i = 0; i < 35; i++)
        {
            double seed = i * 43.7;
            double x = seed * 17.3 % size.Width;
            double speed = 70 + seed % 50;
            double y = (t * speed + seed * 11) % (size.Height + 20) - 10;
            double len = 6 + seed % 10;
            double alpha = 0.25 + 0.2 * (seed % 1.0);
            Line(dc, p.Particle, alpha, 1.5, x, y, x - 1.5, y + len);
        }
    }

    private static void Snow(DrawingContext dc, Size size, double t, WeatherPalette p)
    {
        for (int i = 0; i < 25; i++)
        {
            double seed = i * 53.9;
            double speed = 10 + seed % 15;
            double drift = Math.Sin(t * 0.6 + seed) * 12;
            double x = seed * 11.3 % size.Width + drift;
            double y = (t * speed + seed * 17) % (size.Height + 10) - 5;
            double r = 1.5 + seed % 3.0;
            double alpha = 0.5 + 0.4 * (0.5 + 0.5 * Math.Sin(t * 0.8 + seed));
            Dot(dc, i % 3 == 0 ? p.Secondary : p.Particle, alpha, x, y, r);
        }
    }

    private static void SunRays(DrawingContext dc, Size size, double t, WeatherPalette p, bool intense)
    {
        double cx = size.Width * 0.8, cy = size.Height * 0.2;
        double pulse = (intense ? 0.12 : 0.08) + 0.04 * Math.Sin(t * 0.6);
        double glowR = Math.Min(size.Width, size.Height) * (intense ? 1.0 : 0.8);
        Dot(dc, p.Glow, pulse * 0.5, cx, cy, glowR / 2);

        int rays = intense ? 12 : 8;
        for (int i = 0; i < rays; i++)
        {
            double angle = i * Math.PI * 2 / rays + t * 0.15;
            double len = Math.Min(size.Width, size.Height) * (intense ? 0.45 : 0.35);
            double alpha = 0.06 + 0.04 * Math.Sin(t * 0.8 + i);
            Line(dc, p.Particle, alpha, intense ? 2.5 : 2, cx, cy, cx + Math.Cos(angle) * len, cy + Math.Sin(angle) * len);
        }
        Dot(dc, p.Particle, 0.3, cx, cy, intense ? 8 : 6);
    }

    private static void Stars(DrawingContext dc, Size size, double t, WeatherPalette p)
    {
        double mx = size.Width * 0.75, my = size.Height * 0.2;
        double moonPulse = 0.06 + 0.03 * Math.Sin(t * 0.4);
        Dot(dc, p.Glow, moonPulse, mx, my, Math.Min(size.Width, size.Height) * 0.25);
        Dot(dc, p.Particle, 0.4, mx, my, 4);

        for (int i = 0; i < 18; i++)
        {
            double seed = i * 113.7;
            double x = seed * 7.1 % size.Width;
            double y = seed * 13.3 % size.Height;
            double twinkle = 0.15 + 0.6 * (0.5 + 0.5 * Math.Sin(t * (1.2 + seed % 2.0) + seed));
            double r = 0.6 + seed % 1.5;
            Dot(dc, i % 4 == 0 ? p.Secondary : p.Particle, twinkle, x, y, r);
        }
    }

    private static void Clouds(DrawingContext dc, Size size, double t, WeatherPalette p)
    {
        for (int i = 0; i < 5; i++)
        {
            double seed = i * 97.1;
            double x = (seed * 3.7 + t * (5 + seed % 8)) % (size.Width + 60) - 30;
            double y = seed * 7.3 % (size.Height * 0.6);
            double w = 30 + seed % 25, h = w * 0.45;
            double alpha = 0.08 + 0.06 * (seed % 1.0);
            dc.DrawEllipse(B(p.Particle, alpha), null, new Point(x + w / 2, y + h / 2), w / 2, h / 2);
            dc.DrawEllipse(B(p.Secondary, alpha * 0.8), null, new Point(x + w * 0.6, y - h * 0.3 + h * 0.4), w * 0.3, h * 0.4);
        }
    }

    private static void Fog(DrawingContext dc, Size size, double t, WeatherPalette p)
    {
        for (int i = 0; i < 6; i++)
        {
            double seed = i * 67.3;
            double y = size.Height * (0.2 + i * 0.12);
            double drift = Math.Sin(t * 0.2 + seed) * 15;
            double alpha = 0.06 + 0.03 * Math.Sin(t * 0.4 + seed);
            double w = size.Width + 20;
            dc.DrawEllipse(B(p.Particle, alpha), null, new Point(drift - 10 + w / 2, y + 4), w / 2, 4);
        }
    }

    private static void Lightning(DrawingContext dc, Size size, double t, WeatherPalette p)
    {
        if (t % 3.0 >= 0.15) return;
        double flash = 0.12 + 0.15 * Math.Sin(t * 40);
        dc.DrawRectangle(B(p.Glow, flash), null, new Rect(size));
    }

    // ── Toy Story: floating stars ─────────────────────────────

    private static void DrawToyStory(DrawingContext dc, Size size, double t)
    {
        Fill(dc, size, "1E1031");
        for (int i = 0; i < 25; i++)
        {
            double seed = i * 137.508;
            double speed = 0.3 + seed % 1.7;
            double x = (seed * 7.3 + t * speed * 8) % (size.Width + 20) - 10;
            double y = seed * 13.1 % size.Height + Math.Sin(t * speed + seed) * 6;
            double r = 1.0 + seed % 2.5;
            double pulse = 0.4 + 0.6 * (0.5 + 0.5 * Math.Sin(t * 2.0 + seed));
            if (i % 3 == 0) Dot(dc, Hex("5CF115"), pulse, x, y, r);
            else Dot(dc, Hex("FFD659"), pulse * 0.8, x, y, r);
        }
    }

    // ── F1: car lapping the border every 60 s ─────────────────

    private void DrawF1(DrawingContext dc, Size size, double t)
    {
        var team = _team;
        Fill(dc, size, "1A1C20");
        const double pad = 6;
        double l = pad, r = size.Width - pad, top = pad, bot = size.Height - pad;
        double h = r - l, v = bot - top, perim = (h + v) * 2;
        double progress = t % 60.0 / 60.0;

        var dashed = new Pen(B(team.AccentColor(), 0.4), 4) { DashStyle = new DashStyle(new[] { 2.0, 2.0 }, 0) };
        dc.DrawRoundedRectangle(null, dashed, new Rect(l, top, h, v), 6, 6);

        // Checkered flag
        const double sq = 4, flagW = 24, flagH = 12;
        double flagX = size.Width / 2 - flagW / 2;
        for (int row = 0; row < (int)(flagH / sq); row++)
            for (int col = 0; col < (int)(flagW / sq); col++)
                dc.DrawRectangle(B((row + col) % 2 == 0 ? Colors.White : Colors.Black, 0.45), null,
                    new Rect(flagX + col * sq, row * sq, sq, sq));

        // Speed lines
        for (int i = 0; i < 12; i++)
        {
            double seed = i * 73.7;
            double speed = 60 + seed % 100;
            double y = seed * 13.3 % size.Height;
            double startX = (t * speed + seed * 4) % (size.Width + 150) - 150;
            double len = 12 + seed % 25;
            double alpha = 0.06 + 0.1 * (0.5 + 0.5 * Math.Sin(t * 2 + seed));
            Line(dc, i % 3 == 0 ? team.CarColor() : team.AccentColor(), alpha, 1, startX, y, startX + len, y);
        }

        Point Pos(double prog)
        {
            double d = prog * perim;
            if (d < h) return new(l + d, top);
            if (d < h + v) return new(r, top + d - h);
            if (d < h * 2 + v) return new(r - (d - h - v), bot);
            return new(l, bot - (d - h * 2 - v));
        }
        double Angle(double prog)
        {
            double d = prog * perim;
            if (d < h) return 0;
            if (d < h + v) return 90;
            if (d < h * 2 + v) return 180;
            return -90;
        }

        // Exhaust trail
        for (int s = 1; s < 21; s++)
        {
            double sp = progress - s * 0.0025;
            var pos = Pos(sp < 0 ? sp + 1 : sp);
            double age = s / 20.0;
            double rad = 2 + age * 7;
            double jitter = Math.Sin(t * 8 + s) * 1.5;
            Dot(dc, Gray(0.6 + age * 0.3), (1 - age) * 0.5, pos.X + jitter, pos.Y, rad);
        }

        var car = Pos(progress);
        dc.PushTransform(new TranslateTransform(car.X, car.Y));
        dc.PushTransform(new RotateTransform(Angle(progress)));

        dc.DrawRectangle(new SolidColorBrush(Hex("333333")), null, new Rect(-13, -6, 2, 12)); // rear wing
        var body = new StreamGeometry();
        using (var g = body.Open())
        {
            g.BeginFigure(new Point(-11, -4), true, true);
            g.PolyLineTo(new[] { new Point(10, -2), new Point(12, 0), new Point(10, 2), new Point(-11, 4) }, true, false);
        }
        dc.DrawGeometry(new SolidColorBrush(team.CarColor()), null, body);
        dc.DrawRoundedRectangle(new SolidColorBrush(Hex("222222")), null, new Rect(-2, -2, 5, 4), 1, 1); // cockpit
        dc.DrawRectangle(new SolidColorBrush(Hex("444444")), null, new Rect(11, -5, 2, 10)); // front wing
        var wheel = new SolidColorBrush(Hex("111111"));
        foreach (var (wx, wy) in new[] { (-10.0, -7.0), (-10.0, 4.0), (7.0, -6.0), (7.0, 3.0) })
            dc.DrawEllipse(wheel, null, new Point(wx + 2, wy + 1.5), 2, 1.5);

        var num = new FormattedText(team.Number(), CultureInfo.InvariantCulture, System.Windows.FlowDirection.LeftToRight,
            new Typeface(new System.Windows.Media.FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Black, FontStretches.Normal),
            5, System.Windows.Media.Brushes.White, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        dc.DrawText(num, new Point(-5 - num.Width / 2, -num.Height / 2));

        dc.Pop();
        dc.Pop();
    }

    // ── Naruto: swirling chakra ───────────────────────────────

    private static void DrawNaruto(DrawingContext dc, Size size, double t)
    {
        Fill(dc, size, "0D1117");
        double cx = size.Width / 2, cy = size.Height / 2;
        for (int i = 0; i < 20; i++)
        {
            double seed = i * 67.1;
            double angle = t * (0.4 + seed % 0.8) + seed;
            double radius = 10 + seed % (Math.Min(size.Width, size.Height) * 0.45);
            double x = cx + Math.Cos(angle) * radius;
            double y = cy + Math.Sin(angle) * radius * 0.6;
            double pulse = 0.3 + 0.7 * (0.5 + 0.5 * Math.Sin(t * 3.0 + seed));
            double r = 1.5 + seed % 3.0;
            if (i % 2 == 0) Dot(dc, Hex("FF7B00"), pulse * 0.7, x, y, r);
            else Dot(dc, Hex("53A6FD"), pulse * 0.5, x, y, r);
        }
    }

    // ── Weathering with You: rain with golden light ───────────

    private static void DrawWeathering(DrawingContext dc, Size size, double t)
    {
        Fill(dc, size, "161F2E");
        double sunPulse = 0.06 + 0.04 * Math.Sin(t * 0.8);
        var sun = new Rect(size.Width * 0.6, -size.Height * 0.3, size.Width * 0.8, size.Height * 0.8);
        dc.DrawEllipse(B(Hex("FFB732"), sunPulse), null, new Point(sun.X + sun.Width / 2, sun.Y + sun.Height / 2), sun.Width / 2, sun.Height / 2);

        for (int i = 0; i < 30; i++)
        {
            double seed = i * 43.7;
            double x = seed * 17.3 % size.Width;
            double speed = 60 + seed % 40;
            double y = (t * speed + seed * 11) % (size.Height + 20) - 10;
            double len = 4 + seed % 8;
            double alpha = 0.15 + 0.15 * (seed % 1.0);
            Line(dc, Hex("4BA3E3"), alpha, 1.0, x, y, x - 1, y + len);
        }
    }

    // ── Your Name: comet across twilight ──────────────────────

    private static void DrawYourName(DrawingContext dc, Size size, double t)
    {
        Fill(dc, size, "161224");
        for (int i = 0; i < 15; i++)
        {
            double seed = i * 113.7;
            double x = seed * 7.1 % size.Width;
            double y = seed * 13.3 % size.Height;
            double twinkle = 0.2 + 0.8 * (0.5 + 0.5 * Math.Sin(t * (1.5 + seed % 2.0) + seed));
            Dot(dc, Colors.White, twinkle * 0.6, x, y, 0.8 + seed % 1.5);
        }

        double cometT = t % 8.0 / 8.0;
        double cometX = -size.Width * 0.2 + cometT * size.Width * 1.4;
        double cometY = size.Height * 0.15 + cometT * size.Height * 0.5;
        const double tailLen = 35;
        for (int j = 0; j < 12; j++)
        {
            double frac = j / 12.0;
            double alpha = (1.0 - frac) * 0.5 * (cometT < 0.95 ? 1.0 : (1.0 - cometT) * 20);
            double r = (1.0 - frac) * 2.5;
            double tx = cometX - frac * tailLen, ty = cometY - frac * tailLen * 0.3;
            if (frac < 0.3) Dot(dc, Hex("E0F7FA"), alpha, tx, ty, r);
            else Dot(dc, Hex("FF4D85"), alpha * 0.8, tx, ty, r);
        }
    }

    // ── Frozen: snowflakes with ice shimmer ───────────────────

    private static void DrawFrozen(DrawingContext dc, Size size, double t)
    {
        Fill(dc, size, "09142B");
        double shimmer = 0.03 + 0.03 * Math.Sin(t * 1.2);
        dc.DrawRectangle(null, new Pen(B(Hex("81D4FA"), shimmer), 4), new Rect(-7, -7, size.Width + 14, size.Height + 14));

        for (int i = 0; i < 22; i++)
        {
            double seed = i * 53.9;
            double speed = 12 + seed % 18;
            double drift = Math.Sin(t * 0.8 + seed) * 10;
            double x = seed * 11.3 % size.Width + drift;
            double y = (t * speed + seed * 17) % (size.Height + 10) - 5;
            double r = 1.0 + seed % 2.5;
            double alpha = 0.3 + 0.4 * (0.5 + 0.5 * Math.Sin(t + seed));
            Dot(dc, Colors.White, alpha, x, y, r);
        }
    }

    // ── One Piece: ocean waves and gold ───────────────────────

    private static void DrawOnePiece(DrawingContext dc, Size size, double t)
    {
        Fill(dc, size, "0A192F");
        for (int w = 0; w < 4; w++)
        {
            double waveY = size.Height * (0.55 + w * 0.12);
            double speed = 0.6 + w * 0.15, amp = 3.0 + w * 1.5, alpha = 0.08 + w * 0.03;
            var geo = new StreamGeometry();
            using (var g = geo.Open())
            {
                g.BeginFigure(new Point(0, waveY + Math.Sin(t * speed) * amp), false, false);
                for (double px = 2; px < size.Width; px += 2)
                    g.LineTo(new Point(px, waveY + Math.Sin(px * 0.03 + t * speed) * amp), true, false);
            }
            dc.DrawGeometry(null, new Pen(B(Hex("4BA3E3"), alpha), 1.5), geo);
        }

        for (int i = 0; i < 12; i++)
        {
            double seed = i * 87.3;
            double x = seed * 9.1 % size.Width;
            double y = seed * 14.7 % (size.Height * 0.5) + Math.Sin(t * 0.7 + seed) * 5;
            double pulse = 0.3 + 0.5 * (0.5 + 0.5 * Math.Sin(t * 1.8 + seed));
            Dot(dc, Hex("FBBF24"), pulse * 0.6, x, y, 1.2 + seed % 1.8);
        }
    }
}
