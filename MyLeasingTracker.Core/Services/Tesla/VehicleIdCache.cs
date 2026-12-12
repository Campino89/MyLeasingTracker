
using System.IO;

namespace MyLeasingTracker.Services.Tesla;

public sealed class VehicleIdCache
{
    private readonly string _folder;
    private readonly string _filePath;

    public VehicleIdCache(string folder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);

        _folder = folder;
        _filePath = Path.Combine(folder, "vehicle-id.txt");
    }

    public string? Load()
    {
        if (!File.Exists(_filePath))
        {
            return null;
        }

        var vehicleId = File.ReadAllText(_filePath).Trim();

        return string.IsNullOrWhiteSpace(vehicleId)
            ? null
            : vehicleId;
    }

    public void Save(string vehicleId)
    {
        if (string.IsNullOrWhiteSpace(vehicleId))
        {
            throw new ArgumentException(
                "Die Fahrzeug-ID darf nicht leer sein.",
                nameof(vehicleId));
        }

        Directory.CreateDirectory(_folder);

        var temporaryPath = _filePath + ".tmp";

        File.WriteAllText(
            temporaryPath,
            vehicleId.Trim());

        File.Move(
            temporaryPath,
            _filePath,
            overwrite: true);
    }

    public void Clear()
    {
        if (File.Exists(_filePath))
        {
            File.Delete(_filePath);
        }
    }
}
