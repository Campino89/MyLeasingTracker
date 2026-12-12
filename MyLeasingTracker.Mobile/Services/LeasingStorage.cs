using System.Text.Json;
using Microsoft.JSInterop;

namespace MyLeasingTracker.Mobile.Services;

public sealed class LeasingStorage(
    IJSRuntime js,
    LeasingState state)
{
    private const string StorageKey =
        "myleasingtracker.settings.v1";

    private bool _initialized;

    public async Task InitializeAsync()
    {
        if (_initialized)
            return;

        var json = await js.InvokeAsync<string?>(
            "localStorage.getItem",
            StorageKey);

        if (!string.IsNullOrWhiteSpace(json))
        {
            var settings =
                JsonSerializer.Deserialize<LeasingSettings>(json);

            if (settings is null || !settings.IsValid())
                throw new InvalidOperationException(
                    "Gespeicherte Vertragsdaten sind ungueltig.");

            settings.ApplyTo(state);
        }

        _initialized = true;
    }

    public async Task SaveAsync(LeasingSettings settings)
    {
        if (!settings.IsValid())
            throw new ArgumentException(
                "Die Vertragsdaten sind ungueltig.");

        var json = JsonSerializer.Serialize(settings);

        await js.InvokeVoidAsync(
            "localStorage.setItem",
            StorageKey,
            json);

        settings.ApplyTo(state);
        _initialized = true;
    }
}
