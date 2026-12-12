using System.Text.Json;

using MyLeasingTracker.Configuration;
using MyLeasingTracker.Core.Interfaces;

namespace MyLeasingTracker.Services.Persistence;

public sealed class SettingsRepository(
    string folder) : ISettingsRepository
{
    private string FilePath =>
        Path.Combine(folder, "settings.json");

    private static readonly JsonSerializerOptions SerializerOptions =
        new()
        {
            WriteIndented = true
        };

    public Settings Load()
    {
        if (!File.Exists(FilePath))
        {
            return new Settings();
        }

        return JsonSerializer.Deserialize<Settings>(
            File.ReadAllText(FilePath))
            ?? new Settings();
    }

    public void Save(Settings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var json = JsonSerializer.Serialize(
            settings,
            SerializerOptions);

        AtomicFileWriter.WriteAllText(
            FilePath,
            json);
    }
}