using System.Globalization;
using System.IO;

namespace FluentScope;

/// <summary>
/// Tiny persisted settings (language + always-on-top) in
/// %LOCALAPPDATA%\FluentScope\settings.cfg as key=value lines.
/// Loading never throws: corrupt or missing files fall back to defaults.
/// </summary>
public static class AppSettings
{
    public static AppLang Lang { get; set; } = DetectSystemLang();
    public static bool AlwaysOnTop { get; set; }

    public static string SettingsPath
    {
        get
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "FluentScope");
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, "settings.cfg");
        }
    }

    public static void Load()
    {
        string path;
        try
        {
            path = SettingsPath;
            if (!File.Exists(path))
            {
                Lang = DetectSystemLang();
                return;
            }
        }
        catch
        {
            return;
        }

        try
        {
            foreach (string raw in File.ReadAllLines(path))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith('#'))
                    continue;
                int eq = line.IndexOf('=');
                if (eq <= 0)
                    continue;
                string key = line[..eq].Trim().ToLowerInvariant();
                string value = line[(eq + 1)..].Trim();
                if (key == "lang")
                    Lang = Localization.FromCode(value);
                else if (key == "topmost")
                    AlwaysOnTop = value == "1" || value.Equals("true", StringComparison.OrdinalIgnoreCase);
            }
        }
        catch
        {
            // Corrupt file: keep defaults.
        }
    }

    public static void Save()
    {
        try
        {
            File.WriteAllLines(SettingsPath, new[]
            {
                "# FluentScope settings (key=value).",
                $"lang={Localization.Code(Lang)}",
                $"topmost={(AlwaysOnTop ? "1" : "0")}",
            });
        }
        catch
        {
            // Settings are optional: they must never crash the application.
        }
    }

    private static AppLang DetectSystemLang()
        => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.ToLowerInvariant() switch
        {
            "fr" => AppLang.Fr,
            "it" => AppLang.It,
            "de" => AppLang.De,
            "es" => AppLang.Es,
            _ => AppLang.En,
        };
}
