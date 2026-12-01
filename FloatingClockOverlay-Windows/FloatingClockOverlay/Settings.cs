using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows.Media;
using Color = System.Windows.Media.Color;

namespace FloatingClockOverlay;

public class Settings
{
    // Position
    public double? Left { get; set; }
    public double? Top { get; set; }
    public Dictionary<string, double[]> MirrorPositions { get; set; } = new();

    // Time format
    public bool Use24Hour { get; set; }
    public bool ShowSeconds { get; set; } = true;
    public bool ShowAmPm { get; set; } = true;
    public bool AmPmUppercase { get; set; } = true;
    public bool ShowDayOfWeek { get; set; }
    public string ClockLanguage { get; set; } = "";

    // Mode
    public OverlayMode Mode { get; set; } = OverlayMode.Clock;
    public int TimerHours { get; set; }
    public int TimerMinutes { get; set; } = 5;
    public int TimerSeconds { get; set; }

    // Theme
    public ClockTheme Theme { get; set; } = ClockTheme.Transparent;
    public F1Team F1Team { get; set; } = F1Team.Ferrari;
    public double AccentR { get; set; } = 0.30;
    public double AccentG { get; set; } = 0.80;
    public double AccentB { get; set; } = 1.00;
    public double BgR { get; set; }
    public double BgG { get; set; }
    public double BgB { get; set; }
    public double TextR { get; set; } = 1;
    public double TextG { get; set; } = 1;
    public double TextB { get; set; } = 1;
    public double CornerRadius { get; set; } = 12;
    public double BorderOpacity { get; set; } = 0.3;
    public double ShadowStrength { get; set; } = 0.5;
    public double WindowOpacity { get; set; } = 0.85;
    public double BackgroundOpacity { get; set; } = 0.35;

    // Text
    public ClockFontFamily FontFamily { get; set; } = ClockFontFamily.Monospaced;
    public ClockFontWeight FontWeight { get; set; } = ClockFontWeight.Light;
    public double FontSize { get; set; } = 42;
    public double LetterSpacing { get; set; }

    // Window
    public SizePreset SizePreset { get; set; } = SizePreset.Medium;
    public double CustomWidth { get; set; } = 260;
    public double CustomHeight { get; set; } = 70;
    public bool IsFullScreen { get; set; }
    public bool IsVisible { get; set; } = true;
    public bool AdaptiveColor { get; set; } = true;
    public bool ClickThrough { get; set; }
    public bool MirrorToAllDisplays { get; set; }

    // Movement
    public bool BurnInPrevention { get; set; }
    public double BurnInInterval { get; set; } = 120;
    public bool DvdBounce { get; set; }
    public double DvdBounceSpeed { get; set; } = 0.7;

    // General
    public bool LaunchAtLogin { get; set; }
    public bool AutoCheckUpdates { get; set; } = true;
    public string SkippedVersion { get; set; } = "";
    public string InstallId { get; set; } = "";
    public bool InstallTracked { get; set; }
    public string SettingsTab { get; set; } = "Clock";

    [JsonIgnore] public Color AccentColor => ThemeInfo.FromUnit(AccentR, AccentG, AccentB);
    [JsonIgnore] public Color BgColor => ThemeInfo.FromUnit(BgR, BgG, BgB);
    [JsonIgnore] public Color TextColor => ThemeInfo.FromUnit(TextR, TextG, TextB);

    /// <summary>Picks a size; Full Screen keeps the last real size for when it is turned off.</summary>
    public void ChooseSize(SizePreset preset)
    {
        if (preset == SizePreset.FullScreen) { IsFullScreen = true; return; }
        IsFullScreen = false;
        SizePreset = preset;
    }

    [JsonIgnore]
    public System.Windows.Size CardSize =>
        SizePreset.ContentSize() ?? new System.Windows.Size(Math.Max(80, CustomWidth), Math.Max(30, CustomHeight));

    /// <summary>Raised after any change made through <see cref="Update"/>.</summary>
    public event Action? Changed;

    /// <summary>Applies a change, saves it and tells every clock window and the Settings window.</summary>
    public void Update(Action<Settings> change)
    {
        change(this);
        Save();
        Changed?.Invoke();
    }

    public void NotifyChanged() => Changed?.Invoke();

    private static readonly JsonSerializerOptions Json = new()
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private static readonly string Dir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FloatingClockOverlay");
    private static readonly string FilePath = Path.Combine(Dir, "settings.json");

    public static Settings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath), Json) ?? new Settings();
        }
        catch { }
        return new Settings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Json));
        }
        catch { }
    }
}
