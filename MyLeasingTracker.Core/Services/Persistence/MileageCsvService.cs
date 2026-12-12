using System.Globalization;
using System.Text;
using MyLeasingTracker.Models;

namespace MyLeasingTracker.Services.Persistence;

public sealed record MileageImportPreview(IReadOnlyList<Reading> NewReadings, int DuplicateCount);

public sealed class MileageCsvService
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("de-DE");
    private const string Header = "Datum;Kilometerstand";

    public void Export(string path, IEnumerable<Reading> readings)
    {
        ArgumentNullException.ThrowIfNull(readings);
        var text = new StringBuilder(Header).Append("\r\n");
        foreach (var reading in readings.OrderBy(r => r.Date))
        {
            Validate(reading);
            text.Append(reading.Date.ToString("dd.MM.yyyy", Culture)).Append(';')
                .Append(reading.Km.ToString("R", Culture)).Append("\r\n");
        }
        // AtomicFileWriter uses UTF-8 without BOM; prepend the BOM explicitly.
        AtomicFileWriter.WriteAllText(path, "\uFEFF" + text.ToString());
    }

    public MileageImportPreview PreviewImport(string path, IEnumerable<Reading> existing)
    {
        ArgumentNullException.ThrowIfNull(existing);
        using var reader = new StreamReader(path, new UTF8Encoding(false, true), true);
        if (reader.ReadLine() != Header)
            throw new InvalidDataException("Ungültiger CSV-Header. Erwartet: " + Header);
        var seen = existing.Select(r => (r.Date.Date, r.Km)).ToHashSet();
        var additions = new List<Reading>();
        var duplicates = 0;
        var lineNumber = 1;
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            lineNumber++;
            if (string.IsNullOrWhiteSpace(line)) continue;
            var fields = line.Split(';');
            if (fields.Length != 2 || !DateTime.TryParseExact(fields[0], "dd.MM.yyyy", Culture, DateTimeStyles.None, out var date) ||
                !double.TryParse(fields[1], NumberStyles.Float, Culture, out var km) || !double.IsFinite(km) || km < 0)
                throw new InvalidDataException($"Ungültige Messung in Zeile {lineNumber}.");
            if (seen.Add((date.Date, km))) additions.Add(new Reading(date, km));
            else duplicates++;
        }
        return new MileageImportPreview(additions.OrderByDescending(r => r.Date).ToArray(), duplicates);
    }

    private static void Validate(Reading reading)
    {
        if (!double.IsFinite(reading.Km) || reading.Km < 0)
            throw new InvalidDataException("Ungültiger Kilometerstand.");
    }
}
