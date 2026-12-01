using System.Windows;
using System.Windows.Media;
using Color = System.Windows.Media.Color;
using FontFamily = System.Windows.Media.FontFamily;

namespace FloatingClockOverlay;

// Mirrors the Mac app's Theme.swift so both platforms offer the same looks.

public enum ClockTheme
{
    Transparent, Glass, Dark, Light, Neon, Minimal, Custom,
    Weather,
    ToyStory, F1, Naruto, WeatheringYou, YourName, Frozen, OnePiece,
}

public enum F1Team { RedBull, Ferrari, Mercedes, McLaren, AstonMartin, Alpine, Williams, RB, Cadillac, Stake }

public enum OverlayMode { Clock, Timer, Stopwatch }

public enum ClockFontFamily { System, Rounded, Monospaced, Serif }

public enum ClockFontWeight { Thin, Light, Regular, Medium, Semibold, Bold }

public enum SizePreset { Small, Medium, Large, ExtraLarge, FullScreen, Custom }

public record ThemeStyle(
    bool UseGlass,
    Color BgColor, double BgOpacity,
    Color TextColor, double CornerRadius,
    Color BorderColor, double BorderOpacity,
    double ShadowOpacity,
    bool UseNeonGlow, Color GlowColor);

public static class ThemeInfo
{
    public static Color Hex(string hex)
    {
        hex = hex.TrimStart('#');
        return Color.FromRgb(
            Convert.ToByte(hex[..2], 16),
            Convert.ToByte(hex.Substring(2, 2), 16),
            Convert.ToByte(hex.Substring(4, 2), 16));
    }

    public static Color Gray(double white)
    {
        byte v = (byte)Math.Round(Math.Clamp(white, 0, 1) * 255);
        return Color.FromRgb(v, v, v);
    }

    public static Color WithOpacity(this Color c, double opacity) =>
        Color.FromArgb((byte)Math.Round(Math.Clamp(opacity, 0, 1) * 255), c.R, c.G, c.B);

    public static Color FromUnit(double r, double g, double b) =>
        Color.FromRgb((byte)Math.Round(Math.Clamp(r, 0, 1) * 255),
                      (byte)Math.Round(Math.Clamp(g, 0, 1) * 255),
                      (byte)Math.Round(Math.Clamp(b, 0, 1) * 255));

    // ── Themes ────────────────────────────────────────────────

    public static string Label(this ClockTheme t) => t switch
    {
        ClockTheme.Weather => "Weather",
        ClockTheme.Transparent => "Transparent",
        ClockTheme.Glass => "Glass",
        ClockTheme.Dark => "Dark",
        ClockTheme.Light => "Light",
        ClockTheme.Neon => "Neon",
        ClockTheme.Minimal => "Minimal",
        ClockTheme.Custom => "Custom",
        ClockTheme.ToyStory => "Toy Story",
        ClockTheme.F1 => "F1",
        ClockTheme.Naruto => "Naruto",
        ClockTheme.WeatheringYou => "Weathering",
        ClockTheme.YourName => "Your Name",
        ClockTheme.Frozen => "Frozen",
        ClockTheme.OnePiece => "One Piece",
        _ => t.ToString(),
    };

    public static bool IsPopCulture(this ClockTheme t) => t is ClockTheme.ToyStory or ClockTheme.F1 or
        ClockTheme.Naruto or ClockTheme.WeatheringYou or ClockTheme.YourName or ClockTheme.Frozen or ClockTheme.OnePiece;

    public static bool IsAnimated(this ClockTheme t) => t.IsPopCulture() || t == ClockTheme.Weather;

    public static ThemeStyle Resolve(this ClockTheme theme, Settings s)
    {
        double cr = s.CornerRadius;
        var white = Colors.White;
        var clear = Colors.Transparent;
        var text = s.TextColor;
        var accent = s.AccentColor;

        return theme switch
        {
            ClockTheme.Transparent => new(false, Colors.Black, s.BackgroundOpacity, text, cr, white, 0, s.ShadowStrength, false, clear),
            ClockTheme.Glass => new(true, clear, 0, text, cr, white, 0, 0.25, false, clear),
            ClockTheme.Dark => new(false, Gray(0.08), 0.92, text, cr, white, 0.12, 0.7, false, clear),
            ClockTheme.Light => new(false, Gray(0.97), 0.93, text, cr, Gray(0.5), 0.12, 0.15, false, clear),
            ClockTheme.Neon => new(false, Gray(0.03), 0.90, accent, cr, accent, 0.8, 0, true, accent),
            ClockTheme.Minimal => new(false, clear, 0, text, 0, clear, 0, s.ShadowStrength, false, clear),
            ClockTheme.Custom => new(false, s.BgColor, s.BackgroundOpacity, text, cr, accent, s.BorderOpacity, s.ShadowStrength, false, clear),
            ClockTheme.Weather => new(false, clear, 0, text, 0, clear, 0, 0.6, false, clear),
            ClockTheme.ToyStory => new(false, Hex("1E1031"), 0.90, Hex("FFD659"), cr, Hex("72E327"), 0.6, 0, true, Hex("5CF115")),
            ClockTheme.F1 => new(false, Hex("1A1C20"), 0.90, Hex("FFCC00"), cr, Hex("E10600"), 0.7, 0, true, Hex("FF3333")),
            ClockTheme.Naruto => new(false, Hex("0D1117"), 0.90, Hex("F7F7F7"), cr, Hex("FF7B00"), 0.7, 0, true, Hex("53A6FD")),
            ClockTheme.WeatheringYou => new(false, Hex("161F2E"), 0.90, Hex("FFEA8C"), cr, Hex("4BA3E3"), 0.6, 0, true, Hex("FFB732")),
            ClockTheme.YourName => new(false, Hex("161224"), 0.90, Hex("E0F7FA"), cr, Hex("FF4D85"), 0.6, 0, true, Hex("00E5FF")),
            ClockTheme.Frozen => new(false, Hex("09142B"), 0.90, white, cr, Hex("4DD0E1"), 0.6, 0, true, Hex("81D4FA")),
            ClockTheme.OnePiece => new(false, Hex("0A192F"), 0.90, Hex("FDE047"), cr, Hex("DC2626"), 0.7, 0, true, Hex("FBBF24")),
            _ => new(false, Colors.Black, s.BackgroundOpacity, text, cr, white, 0, s.ShadowStrength, false, clear),
        };
    }

    // Colors for the small preview cards in Settings.
    public static Color PreviewText(this ClockTheme t) => t switch
    {
        ClockTheme.Light => Gray(0.1),
        ClockTheme.Neon => Colors.Cyan,
        ClockTheme.ToyStory => Hex("FFD659"),
        ClockTheme.F1 => Hex("FFCC00"),
        ClockTheme.Naruto => Hex("F7F7F7"),
        ClockTheme.WeatheringYou => Hex("FFEA8C"),
        ClockTheme.YourName => Hex("E0F7FA"),
        ClockTheme.OnePiece => Hex("FDE047"),
        _ => Colors.White,
    };

    public static Color? PreviewGlow(this ClockTheme t) => t switch
    {
        ClockTheme.Neon => Colors.Cyan,
        ClockTheme.ToyStory => Hex("5CF115"),
        ClockTheme.F1 => Hex("FF3333"),
        ClockTheme.Naruto => Hex("53A6FD"),
        ClockTheme.WeatheringYou => Hex("FFB732"),
        ClockTheme.YourName => Hex("00E5FF"),
        ClockTheme.Frozen => Hex("81D4FA"),
        ClockTheme.OnePiece => Hex("FBBF24"),
        _ => null,
    };

    // ── F1 teams ──────────────────────────────────────────────

    public static string Label(this F1Team t) => t switch
    {
        F1Team.RedBull => "Red Bull",
        F1Team.McLaren => "McLaren",
        F1Team.AstonMartin => "Aston Martin",
        _ => t.ToString(),
    };

    public static Color CarColor(this F1Team t) => Hex(t switch
    {
        F1Team.RedBull => "1B2A4A", F1Team.Ferrari => "E8002D", F1Team.Mercedes => "27F4D2",
        F1Team.McLaren => "FF8000", F1Team.AstonMartin => "229971", F1Team.Alpine => "FF87BC",
        F1Team.Williams => "64C4FF", F1Team.RB => "6692FF", F1Team.Cadillac => "1E1E1E", _ => "00E701",
    });

    public static Color AccentColor(this F1Team t) => Hex(t switch
    {
        F1Team.RedBull => "FFD700", F1Team.Ferrari => "FFCC00", F1Team.Mercedes => "00A19C",
        F1Team.McLaren => "FFD700", F1Team.AstonMartin => "CEDC00", F1Team.Alpine => "0093CC",
        F1Team.Williams => "FFFFFF", F1Team.RB => "FF3333", F1Team.Cadillac => "C0A44D", _ => "00E701",
    });

    public static string Number(this F1Team t) => t switch
    {
        F1Team.RedBull => "1", F1Team.Ferrari => "16", F1Team.Mercedes => "44", F1Team.McLaren => "4",
        F1Team.AstonMartin => "14", F1Team.Alpine => "10", F1Team.Williams => "23", F1Team.RB => "22",
        F1Team.Cadillac => "2", _ => "27",
    };

    // ── Fonts ─────────────────────────────────────────────────

    // Windows has no built-in rounded face, so Rounded uses one when installed and
    // falls back to Segoe UI.
    public static FontFamily Family(this ClockFontFamily f) => new(f switch
    {
        ClockFontFamily.Rounded => "Arial Rounded MT Bold, Segoe UI Variable Display, Segoe UI",
        ClockFontFamily.Monospaced => "Cascadia Mono, Consolas, Courier New",
        ClockFontFamily.Serif => "Georgia, Cambria, Times New Roman",
        _ => "Segoe UI Variable Display, Segoe UI",
    });

    public static FontWeight Weight(this ClockFontWeight w) => w switch
    {
        ClockFontWeight.Thin => FontWeights.Thin,
        ClockFontWeight.Light => FontWeights.Light,
        ClockFontWeight.Medium => FontWeights.Medium,
        ClockFontWeight.Semibold => FontWeights.SemiBold,
        ClockFontWeight.Bold => FontWeights.Bold,
        _ => FontWeights.Normal,
    };

    // ── Sizes ─────────────────────────────────────────────────

    public static string Label(this SizePreset p) => p switch
    {
        SizePreset.ExtraLarge => "Extra Large",
        SizePreset.FullScreen => "Full Screen",
        _ => p.ToString(),
    };

    public static System.Windows.Size? ContentSize(this SizePreset p) => p switch
    {
        SizePreset.Small => new(160, 50),
        SizePreset.Medium => new(260, 70),
        SizePreset.Large => new(380, 90),
        SizePreset.ExtraLarge => new(520, 120),
        _ => null,
    };
}
