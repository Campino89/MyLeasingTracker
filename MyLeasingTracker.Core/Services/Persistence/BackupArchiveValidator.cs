using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using MyLeasingTracker.Configuration;

namespace MyLeasingTracker.Services.Persistence;

public sealed class BackupArchiveValidator
{
    public const string SettingsName = "settings.json";
    public const string ForecastName = "forecast-price.txt";
    private const int MaxBytes = 8 * 1024 * 1024;

    public (Settings Settings, decimal? Price) Read(string path)
    {
        using var archive = ZipFile.OpenRead(path);
        if (archive.Entries.Count != 2)
            throw new InvalidDataException("Das Archiv muss genau zwei Dateien enthalten.");
        var settings = ReadEntry(archive, SettingsName);
        var forecast = ReadEntry(archive, ForecastName);
        return (ValidateSettings(settings), ValidatePrice(forecast));
    }

    public Settings ValidateSettings(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object ||
            !new[] { "Start", "Months", "Annual", "Initial", "History" }.All(p => root.TryGetProperty(p, out _)))
            throw new InvalidDataException("Unvollständige Leasing-Einstellungen.");
        var s = JsonSerializer.Deserialize<Settings>(json);
        if (s is null || !DateTime.TryParseExact(s.Start, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var start) ||
            s.Months <= 0 || s.Months > 1200 || !double.IsFinite(s.Annual) || s.Annual <= 0 ||
            !double.IsFinite(s.Initial) || s.Initial < 0 || s.History is null ||
            s.History.Any(r => r is null || !double.IsFinite(r.Km) || r.Km < 0) ||
            s.LastBatteryLevel is < 0 or > 100 || s.ToleranceKm < 0 || s.RefundKmPrice < 0 || s.MaxRefundableKm < 0)
            throw new InvalidDataException("Ungültige Leasing-Daten.");
        try { _ = start.AddMonths(s.Months); }
        catch (ArgumentOutOfRangeException ex) { throw new InvalidDataException("Ungültiges Vertragsende.", ex); }
        return s;
    }

    public decimal? ValidatePrice(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        if (decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var price) && price >= 0) return price;
        throw new InvalidDataException("Ungültiger Kilometerpreis.");
    }

    private static string ReadEntry(ZipArchive archive, string name)
    {
        var entries = archive.Entries.Where(e => e.FullName == name).ToArray();
        if (entries.Length != 1 || entries[0].Length > MaxBytes)
            throw new InvalidDataException($"Ungültiger Archiveintrag: {name}");
        using var input = entries[0].Open();
        using var output = new MemoryStream();
        var buffer = new byte[8192];
        int count;
        while ((count = input.Read(buffer, 0, buffer.Length)) > 0)
        {
            if (output.Length + count > MaxBytes) throw new InvalidDataException("Archiveintrag zu groß.");
            output.Write(buffer, 0, count);
        }
        output.Position = 0;
        using var reader = new StreamReader(output, new System.Text.UTF8Encoding(false, true));
        return reader.ReadToEnd();
    }
}
