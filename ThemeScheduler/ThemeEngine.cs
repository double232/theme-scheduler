using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;

namespace ThemeScheduler;

// ── Data Models ─────────────────────────────────────────────────────────────

class Config
{
    [JsonPropertyName("latitude")]
    public double Latitude { get; set; } = 26.3683;

    [JsonPropertyName("longitude")]
    public double Longitude { get; set; } = -80.1289;

    [JsonPropertyName("light_mode_hour")]
    public int LightModeHour { get; set; } = 8;

    [JsonPropertyName("light_mode_minute")]
    public int LightModeMinute { get; set; } = 0;

    [JsonPropertyName("sunset_offset_minutes")]
    public int SunsetOffsetMinutes { get; set; } = 0;
}

class IpInfo
{
    [JsonPropertyName("city")]
    public string City { get; set; } = "";

    [JsonPropertyName("region")]
    public string Region { get; set; } = "";

    [JsonPropertyName("loc")]
    public string Loc { get; set; } = "";
}

[JsonSerializable(typeof(Config))]
[JsonSerializable(typeof(IpInfo))]
[JsonSourceGenerationOptions(WriteIndented = true)]
partial class JsonCtx : JsonSerializerContext { }

// ── Core Engine ─────────────────────────────────────────────────────────────

static class ThemeEngine
{
    public static readonly string AppDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "ThemeScheduler");

    public static readonly string ConfigPath = Path.Combine(AppDir, "config.json");

    static readonly string LogPath = Path.Combine(AppDir, "theme.log");
    const string ThemeRegPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    const string RunRegPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    const string StartupName = "ThemeScheduler";

    static ThemeEngine()
    {
        Directory.CreateDirectory(AppDir);
    }

    // ── Configuration ───────────────────────────────────────────────────

    public static Config? LoadConfig()
    {
        if (!File.Exists(ConfigPath)) return null;
        var json = File.ReadAllText(ConfigPath);
        return JsonSerializer.Deserialize(json, JsonCtx.Default.Config);
    }

    public static void SaveConfig(Config config)
    {
        var json = JsonSerializer.Serialize(config, JsonCtx.Default.Config);
        File.WriteAllText(ConfigPath, json);
    }

    public static Config LoadOrAutoConfig()
    {
        var config = LoadConfig();
        if (config != null) return config;

        // First run -- try IP-based auto-detect
        try
        {
            var (lat, lon, _, _) = DetectLocationAsync().GetAwaiter().GetResult();
            config = new Config { Latitude = lat, Longitude = lon };
        }
        catch
        {
            config = new Config(); // defaults
        }

        SaveConfig(config);
        Log($"Auto-configured location: {config.Latitude}, {config.Longitude}");
        return config;
    }

    // ── Location Detection ──────────────────────────────────────────────

    public static async Task<(double lat, double lon, string city, string region)> DetectLocationAsync()
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
        var json = await http.GetStringAsync("https://ipinfo.io/json");
        var info = JsonSerializer.Deserialize(json, JsonCtx.Default.IpInfo)
            ?? throw new Exception("Empty response");

        var parts = info.Loc.Split(',');
        if (parts.Length != 2
            || !double.TryParse(parts[0], out var lat)
            || !double.TryParse(parts[1], out var lon))
            throw new FormatException("Invalid coordinates");

        return (lat, lon, info.City, info.Region);
    }

    // ── Theme Control ───────────────────────────────────────────────────

    public static void SetTheme(bool dark)
    {
        int value = dark ? 0 : 1;
        using var key = Registry.CurrentUser.OpenSubKey(ThemeRegPath, writable: true);
        if (key == null) return;

        key.SetValue("AppsUseLightTheme", value, RegistryValueKind.DWord);
        key.SetValue("SystemUsesLightTheme", value, RegistryValueKind.DWord);
        BroadcastSettingChange();
        Log($"Theme -> {(dark ? "Dark" : "Light")}");
    }

    public static bool IsLightTheme()
    {
        using var key = Registry.CurrentUser.OpenSubKey(ThemeRegPath);
        return key?.GetValue("AppsUseLightTheme") is int v && v == 1;
    }

    // ── Sunset Calculation ──────────────────────────────────────────────

    public static DateTime CalcSunset(double lat, double lon, int offsetMin = 0, DateTime? date = null)
    {
        var d = date ?? DateTime.Now;
        int n = d.DayOfYear;

        const double toRad = Math.PI / 180.0;
        const double toDeg = 180.0 / Math.PI;

        double decl = -23.44 * Math.Cos(toRad * 360.0 / 365.0 * (n + 10));
        double latR = lat * toRad;
        double declR = decl * toRad;
        double cosH = -Math.Tan(latR) * Math.Tan(declR);

        if (Math.Abs(cosH) > 1.0)
            return d.Date.AddHours(19); // polar fallback

        double H = Math.Acos(cosH) * toDeg;
        double noonUtc = 12.0 - (lon / 15.0);
        double sunsetUtc = noonUtc + (H / 15.0);
        double tzOffset = TimeZoneInfo.Local.GetUtcOffset(d).TotalHours;

        return d.Date.AddHours(sunsetUtc + tzOffset).AddMinutes(offsetMin);
    }

    /// <summary>Apply correct theme based on current time. Returns true if theme was changed.</summary>
    public static bool ApplyAuto(Config config)
    {
        var now = DateTime.Now;
        var sunset = CalcSunset(config.Latitude, config.Longitude, config.SunsetOffsetMinutes, now);
        var lightStart = now.Date.AddHours(config.LightModeHour).AddMinutes(config.LightModeMinute);

        bool shouldBeLight = now >= lightStart && now < sunset;
        bool isLight = IsLightTheme();

        if (shouldBeLight != isLight)
        {
            SetTheme(dark: !shouldBeLight);
            return true;
        }
        return false;
    }

    // ── Startup Management ──────────────────────────────────────────────

    public static bool IsStartupEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunRegPath);
        return key?.GetValue(StartupName) != null;
    }

    public static void SetStartup(bool enabled)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunRegPath, writable: true);
        if (key == null) return;

        if (enabled)
        {
            var exePath = Process.GetCurrentProcess().MainModule?.FileName ?? "";
            key.SetValue(StartupName, $"\"{exePath}\"");
        }
        else
        {
            key.DeleteValue(StartupName, throwOnMissingValue: false);
        }
    }

    // ── Logging ─────────────────────────────────────────────────────────

    public static void Log(string message)
    {
        var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {message}";
        try { File.AppendAllText(LogPath, line + Environment.NewLine); } catch { }
    }

    // ── Native Interop ──────────────────────────────────────────────────

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    private static extern IntPtr SendMessageTimeout(
        IntPtr hWnd, uint msg, UIntPtr wParam, string lParam,
        uint flags, uint timeout, out UIntPtr result);

    static void BroadcastSettingChange()
    {
        try
        {
            SendMessageTimeout(
                (IntPtr)0xFFFF, 0x001A, UIntPtr.Zero,
                "ImmersiveColorSet", 0x0002, 5000, out _);
        }
        catch { }
    }
}
