using System.IO;
using System.Text.Json;
using Imgo.Models;

namespace Imgo.Services;

public sealed class SettingsPersistenceService : ISettingsPersistenceService
{
    private static string SettingsPath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Imgo", "settings.json");

    public PersistedSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var json = File.ReadAllText(SettingsPath);
                var obj = JsonSerializer.Deserialize<PersistedSettings>(json);
                return obj ?? new PersistedSettings();
            }
        }
        catch
        {
            // ignore
        }
        return new PersistedSettings();
    }

    public void Save(PersistedSettings settings)
    {
        try
        {
            var dir = Path.GetDirectoryName(SettingsPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            var json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(SettingsPath, json);
        }
        catch
        {
            // ignore
        }
    }
}
