namespace MyLeasingTracker.Mobile.Services;

public sealed class MileageService(
    LeasingState state,
    LeasingStorage storage)
{
    public IReadOnlyList<MileageEntry> Entries =>
        state.History
            .OrderBy(x => x.Date)
            .ThenBy(x => x.Mileage)
            .ToList();

    public double? LatestDifference =>
        Entries.Count >= 2
            ? Entries[^1].Mileage - Entries[^2].Mileage
            : null;

    public async Task AddAsync(
        DateTime date,
        double mileage)
    {
        date = date.Date;

        if (!double.IsFinite(mileage)
            || mileage < state.InitialMileage)
        {
            throw new ArgumentException(
                "Ungültiger Kilometerstand.");
        }

        if (date < state.StartDate.Date
            || date > DateTime.Today)
        {
            throw new ArgumentException(
                "Ungültiges Erfassungsdatum.");
        }

        if (date < state.ReadingDate.Date)
        {
            throw new ArgumentException(
                "Das Datum liegt vor der letzten Erfassung.");
        }

        if (mileage < state.CurrentMileage)
        {
            throw new ArgumentException(
                "Der Kilometerstand darf nicht sinken.");
        }

        var settings = LeasingSettings.FromState(state);

        // Bestehenden Kilometerstand als Startwert sichern.
        if (settings.History.Count == 0)
        {
            settings.History.Add(new MileageEntry(
                Guid.NewGuid(),
                state.ReadingDate.Date,
                state.CurrentMileage));
        }

        if (settings.History.Any(x =>
            x.Date.Date == date && x.Mileage == mileage))
        {
            throw new ArgumentException(
                "Dieser Kilometerstand wurde bereits erfasst.");
        }

        settings.History.Add(new MileageEntry(
            Guid.NewGuid(),
            date,
            mileage));

        settings.CurrentMileage = mileage;
        settings.ReadingDate = date;

        await storage.SaveAsync(settings);
    }

    public async Task DeleteAsync(Guid id)
    {
        var settings = LeasingSettings.FromState(state);

        if (settings.History.Count <= 1)
        {
            throw new InvalidOperationException(
                "Mindestens eine Erfassung muss erhalten bleiben.");
        }

        if (settings.History.RemoveAll(x => x.Id == id) == 0)
        {
            return;
        }

        var latest = settings.History
            .OrderBy(x => x.Date)
            .ThenBy(x => x.Mileage)
            .Last();

        settings.CurrentMileage = latest.Mileage;
        settings.ReadingDate = latest.Date;

        await storage.SaveAsync(settings);
    }
}
