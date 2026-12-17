using System.IO;
using System.Text.Json;

namespace DashboardTool.App.Services;

public sealed record AppSettings(bool IsDarkTheme = false, string Language = "en");

/// <summary>
/// Persists user preferences locally in %LocalAppData%\DashboardTool\settings.json.
/// </summary>
public sealed class AppSettingsService
{
    private readonly string _settingsFilePath;

    public AppSettingsService(string? settingsDirectory = null)
    {
        var baseDir = string.IsNullOrWhiteSpace(settingsDirectory)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "DashboardTool")
            : settingsDirectory;

        Directory.CreateDirectory(baseDir);
        _settingsFilePath = Path.Combine(baseDir, "settings.json");
    }

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(_settingsFilePath))
            {
                return new AppSettings();
            }

            var json = File.ReadAllText(_settingsFilePath);
            return JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
        }
        catch
        {
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        try
        {
            var json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_settingsFilePath, json);
        }
        catch
        {
            // Ignore write failure so UI never crashes
        }
    }
}
