using System.Text.Json;
using MyLeasingTracker.Configuration;
using MyLeasingTracker.Services.Persistence;

namespace MyLeasingTracker.Services.ApiUsage;

public sealed class ApiCostSettingsStore(string folder)
{
    private string FilePath => Path.Combine(folder, "api-cost-settings.json");
    public ApiUsageSettings Load()
    {
        if (!File.Exists(FilePath)) return new ApiUsageSettings();
        var settings = JsonSerializer.Deserialize<ApiUsageSettings>(File.ReadAllText(FilePath))
            ?? throw new InvalidDataException("API-Kosteneinstellungen sind ungültig.");
        Validate(settings);
        return settings;
    }
    public void Save(ApiUsageSettings settings)
    {
        Validate(settings);
        AtomicFileWriter.WriteAllText(FilePath, JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true }));
    }
    private static void Validate(ApiUsageSettings settings)
    {
        ApiCostCalculator.Calculate(0, settings);
        if (settings.MaxRequestsPerDay <= 0 || settings.MaxRequestsPerMonth <= 0 || settings.MinimumRefreshInterval < TimeSpan.Zero)
            throw new ArgumentException("Ungültige API-Limits.");
        ApiCostCalculator.Calculate(settings.MaxRequestsPerMonth, settings);
    }
}
