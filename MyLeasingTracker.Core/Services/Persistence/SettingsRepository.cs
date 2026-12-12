using System.Text.Json;
using MyLeasingTracker.Configuration;
using MyLeasingTracker.Core.Interfaces;
namespace MyLeasingTracker.Services.Persistence;
public sealed class SettingsRepository(string folder) : ISettingsRepository
{
    private string FilePath => Path.Combine(folder, "settings.json");
    public Settings Load() => File.Exists(FilePath)
        ? JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new Settings()
        : new Settings();
    public void Save(Settings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        Directory.CreateDirectory(folder);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true }));
    }
}
