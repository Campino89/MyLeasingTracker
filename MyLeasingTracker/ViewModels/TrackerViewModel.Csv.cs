using MyLeasingTracker.Models;
using MyLeasingTracker.Services.Persistence;

namespace MyLeasingTracker.ViewModels;

public partial class TrackerViewModel
{
    private readonly MileageCsvService _csv = new();

    public void ExportMileage(string path)
    {
        if (_syncing) throw new InvalidOperationException("Ein Tesla-Vorgang läuft.");
        _csv.Export(path, History);
    }

    public MileageImportPreview PreviewMileageImport(string path)
    {
        if (_syncing) throw new InvalidOperationException("Ein Tesla-Vorgang läuft.");
        return _csv.PreviewImport(path, History);
    }

    public int ImportMileage(MileageImportPreview preview)
    {
        ArgumentNullException.ThrowIfNull(preview);
        if (_syncing) throw new InvalidOperationException("Ein Tesla-Vorgang läuft.");
        var seen = History.Select(r => (r.Date.Date, r.Km)).ToHashSet();
        var additions = new List<Reading>();
        foreach (var reading in preview.NewReadings)
        {
            if (!double.IsFinite(reading.Km) || reading.Km < 0)
                throw new ArgumentException("Ungültiger Kilometerstand.");
            if (seen.Add((reading.Date.Date, reading.Km))) additions.Add(reading);
        }
        if (additions.Count == 0) return 0;
        var merged = History.Concat(additions).OrderByDescending(r => r.Date).ToList();
        var previous = _data.History;
        _data.History = merged;
        try { _settingsRepository.Save(_data); }
        catch { _data.History = previous; throw; }
        History.Clear();
        foreach (var reading in merged) History.Add(reading);
        RestoreLastReading();
        Try(UpdateMileageChart);
        UpdateForecast();
        Status = $"{additions.Count} Messungen importiert.";
        return additions.Count;
    }
}
