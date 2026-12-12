
using System.Text.Json.Serialization;

namespace MyLeasingTracker.Services.Tesla;

public sealed class TeslaTokens
{
    private static readonly TimeSpan RefreshBuffer =
        TimeSpan.FromMinutes(5);

    [JsonPropertyName("access_token")]
    public string AccessToken { get; init; } = string.Empty;

    [JsonPropertyName("refresh_token")]
    public string RefreshToken { get; init; } = string.Empty;

    [JsonPropertyName("expires_in")]
    public long ExpiresIn { get; init; }

    [JsonPropertyName("expires_at_utc")]
    public DateTimeOffset? ExpiresAtUtc { get; init; }

    public bool CanReuse(DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(AccessToken))
        {
            return false;
        }

        if (!ExpiresAtUtc.HasValue)
        {
            return false;
        }

        var remainingLifetime = ExpiresAtUtc.Value - now;

        return remainingLifetime > RefreshBuffer;
    }
}
