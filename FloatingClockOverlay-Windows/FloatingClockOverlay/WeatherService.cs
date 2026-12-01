using System.Net.Http;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Threading;
using Windows.Devices.Geolocation;
using Color = System.Windows.Media.Color;
using static FloatingClockOverlay.ThemeInfo;

namespace FloatingClockOverlay;

public enum WeatherCondition { Clear, Cloudy, Rain, Snow, Thunderstorm, Fog, Hot }
public enum TimeOfDay { Dawn, Day, Dusk, Night }

public record WeatherPalette(Color Particle, Color Glow, Color Text, Color Secondary, string Emoji)
{
    public static WeatherPalette For(WeatherCondition c, TimeOfDay t) => (c, t) switch
    {
        (WeatherCondition.Clear, TimeOfDay.Dawn) => new(Hex("FF9E6C"), Hex("FFB88C"), Hex("FFF5E6"), Hex("FF7E45"), "🌅"),
        (WeatherCondition.Clear, TimeOfDay.Day) => new(Hex("FFD700"), Hex("FFA500"), Colors.White, Hex("FFE44D"), "☀️"),
        (WeatherCondition.Clear, TimeOfDay.Dusk) => new(Hex("E86F3A"), Hex("C44DFF"), Hex("FFF0E0"), Hex("FF6B9D"), "🌇"),
        (WeatherCondition.Clear, _) => new(Hex("C0C0C0"), Hex("8899BB"), Hex("E8F0FF"), Hex("6677AA"), "🌙"),

        (WeatherCondition.Hot, TimeOfDay.Dawn) => new(Hex("FF6B35"), Hex("FF4500"), Hex("FFEECC"), Hex("FF8C00"), "🌅"),
        (WeatherCondition.Hot, TimeOfDay.Day) => new(Hex("FF4500"), Hex("FF0000"), Colors.White, Hex("FFD700"), "🔥"),
        (WeatherCondition.Hot, TimeOfDay.Dusk) => new(Hex("FF3300"), Hex("CC2200"), Hex("FFE8D0"), Hex("FF6633"), "🌇"),
        (WeatherCondition.Hot, _) => new(Hex("CC5500"), Hex("AA3300"), Hex("FFD0A0"), Hex("884400"), "🌙"),

        (WeatherCondition.Rain, TimeOfDay.Dawn) => new(Hex("7BAFD4"), Hex("FF9E6C"), Hex("E8F0FF"), Hex("A0C8E8"), "🌦"),
        (WeatherCondition.Rain, TimeOfDay.Day) => new(Hex("4A90D9"), Hex("6BAED6"), Colors.White, Hex("7CB9E8"), "🌧"),
        (WeatherCondition.Rain, TimeOfDay.Dusk) => new(Hex("6A7FBB"), Hex("9966CC"), Hex("E8E0F0"), Hex("8877AA"), "🌧"),
        (WeatherCondition.Rain, _) => new(Hex("5577AA"), Hex("334466"), Hex("C8D8F0"), Hex("445588"), "🌧"),

        (WeatherCondition.Snow, TimeOfDay.Dawn) => new(Hex("FFE0E0"), Hex("FFB0A0"), Hex("FFF5F0"), Hex("FFCCBB"), "🌨"),
        (WeatherCondition.Snow, TimeOfDay.Day) => new(Colors.White, Hex("B0D4F1"), Colors.White, Hex("E0F0FF"), "❄️"),
        (WeatherCondition.Snow, TimeOfDay.Dusk) => new(Hex("E8D0E8"), Hex("CC88BB"), Hex("F0E8F0"), Hex("DDAACC"), "🌨"),
        (WeatherCondition.Snow, _) => new(Hex("B8C8E0"), Hex("6688AA"), Hex("D8E8FF"), Hex("8899BB"), "❄️"),

        (WeatherCondition.Thunderstorm, TimeOfDay.Dawn) => new(Hex("7090B0"), Hex("FFEE55"), Hex("E0E8F0"), Hex("8888CC"), "⛈"),
        (WeatherCondition.Thunderstorm, TimeOfDay.Day) => new(Hex("4A6080"), Hex("FFD700"), Colors.White, Hex("6688AA"), "⛈"),
        (WeatherCondition.Thunderstorm, TimeOfDay.Dusk) => new(Hex("555588"), Hex("EEDD44"), Hex("E0D8F0"), Hex("776699"), "⛈"),
        (WeatherCondition.Thunderstorm, _) => new(Hex("334466"), Hex("FFFF88"), Hex("C0D0E8"), Hex("445566"), "⛈"),

        (WeatherCondition.Cloudy, TimeOfDay.Dawn) => new(Hex("DDBBAA"), Hex("FFAA77"), Hex("FFF0E0"), Hex("CCAA99"), "⛅"),
        (WeatherCondition.Cloudy, TimeOfDay.Day) => new(Hex("CCCCCC"), Hex("AABBCC"), Colors.White, Hex("BBBBCC"), "☁️"),
        (WeatherCondition.Cloudy, TimeOfDay.Dusk) => new(Hex("AA8899"), Hex("CC77AA"), Hex("F0E0E8"), Hex("9977AA"), "☁️"),
        (WeatherCondition.Cloudy, _) => new(Hex("667788"), Hex("445566"), Hex("C8D0E0"), Hex("556677"), "☁️"),

        (WeatherCondition.Fog, TimeOfDay.Dawn) => new(Hex("DDCCBB"), Hex("FFBB88"), Hex("FFF0E0"), Hex("CCBBAA"), "🌫"),
        (WeatherCondition.Fog, TimeOfDay.Day) => new(Hex("CCCCCC"), Hex("AAAAAA"), Colors.White, Hex("BBBBBB"), "🌫"),
        (WeatherCondition.Fog, TimeOfDay.Dusk) => new(Hex("998888"), Hex("886688"), Hex("E8E0E0"), Hex("887788"), "🌫"),
        _ => new(Hex("556666"), Hex("334455"), Hex("C0D0D8"), Hex("445555"), "🌫"),
    };
}

// Live weather for the Weather theme, from Open-Meteo (no API key). Uses Windows
// location when allowed and falls back to Toronto, like the Mac app. Only runs
// while the Weather theme is showing.
public sealed class WeatherService
{
    public static WeatherService Shared { get; } = new();

    public WeatherCondition Condition { get; private set; } = WeatherCondition.Clear;
    public int Temperature { get; private set; }
    public TimeOfDay TimeOfDay { get; private set; } = CurrentTimeOfDay();
    public bool IsLoaded { get; private set; }
    public WeatherPalette Palette => WeatherPalette.For(Condition, TimeOfDay);

    public event Action? Changed;

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };
    private DateTime _lastFetch = DateTime.MinValue;
    private bool _fetching;
    private DispatcherTimer? _timer;

    public static TimeOfDay CurrentTimeOfDay() => DateTime.Now.Hour switch
    {
        >= 5 and < 7 => TimeOfDay.Dawn,
        >= 7 and < 18 => TimeOfDay.Day,
        >= 18 and < 20 => TimeOfDay.Dusk,
        _ => TimeOfDay.Night,
    };

    public void StartIfNeeded()
    {
        TimeOfDay = CurrentTimeOfDay();
        if (_timer == null)
        {
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
            _timer.Tick += (_, _) =>
            {
                var tod = CurrentTimeOfDay();
                if (tod != TimeOfDay) { TimeOfDay = tod; Changed?.Invoke(); }
                if (DateTime.UtcNow - _lastFetch > TimeSpan.FromMinutes(10)) _ = FetchAsync();
            };
            _timer.Start();
        }
        if (DateTime.UtcNow - _lastFetch > TimeSpan.FromMinutes(10)) _ = FetchAsync();
    }

    private async Task FetchAsync()
    {
        if (_fetching) return;
        _fetching = true;
        try
        {
            var (lat, lon) = await LocateAsync();
            var url = FormattableString.Invariant(
                $"https://api.open-meteo.com/v1/forecast?latitude={lat:0.##}&longitude={lon:0.##}&current=temperature_2m,weather_code&timezone=auto");
            using var doc = JsonDocument.Parse(await Http.GetStringAsync(url));
            var current = doc.RootElement.GetProperty("current");
            double temp = current.GetProperty("temperature_2m").GetDouble();
            int code = current.GetProperty("weather_code").GetInt32();
            Temperature = (int)temp;
            Condition = Map(code, temp);
            IsLoaded = true;
            _lastFetch = DateTime.UtcNow;
            Changed?.Invoke();
        }
        catch { }
        finally { _fetching = false; }
    }

    private static async Task<(double, double)> LocateAsync()
    {
        try
        {
            if (await Geolocator.RequestAccessAsync() == GeolocationAccessStatus.Allowed)
            {
                var geo = new Geolocator { DesiredAccuracyInMeters = 3000 };
                var pos = await geo.GetGeopositionAsync(TimeSpan.FromMinutes(30), TimeSpan.FromSeconds(10));
                return (pos.Coordinate.Point.Position.Latitude, pos.Coordinate.Point.Position.Longitude);
            }
        }
        catch { }
        return (43.65, -79.38);
    }

    private static WeatherCondition Map(int code, double temp) => code switch
    {
        0 or 1 => temp > 32 ? WeatherCondition.Hot : WeatherCondition.Clear,
        2 or 3 => WeatherCondition.Cloudy,
        45 or 48 => WeatherCondition.Fog,
        >= 51 and <= 67 => WeatherCondition.Rain,
        >= 71 and <= 77 => WeatherCondition.Snow,
        >= 80 and <= 82 => WeatherCondition.Rain,
        85 or 86 => WeatherCondition.Snow,
        95 or 96 or 99 => WeatherCondition.Thunderstorm,
        _ => WeatherCondition.Clear,
    };
}
