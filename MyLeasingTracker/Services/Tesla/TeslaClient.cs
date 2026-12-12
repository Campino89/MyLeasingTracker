
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using MyLeasingTracker.Configuration;
using MyLeasingTracker.Services.ApiUsage;

namespace MyLeasingTracker.Services.Tesla;

public class TeslaClient
{
    private const string Redirect =
        "http://localhost:8765/callback/";

    private const string Audience =
        "https://fleet-api.prd.eu.vn.cloud.tesla.com";

    private const string TokenUrl =
        "https://fleet-auth.prd.vn.cloud.tesla.com/oauth2/v3/token";

    private const string AuthorizationUrl =
        "https://auth.tesla.com/oauth2/v3/authorize";

    private readonly string _folder;

    private readonly HttpClient _http;
    private readonly TimeProvider _timeProvider;
    private readonly ApiUsageGuard _apiUsageGuard;
    private readonly VehicleIdCache _vehicleIdCache;

    public ApiUsageSettings UsageSettings { get; }

    private static readonly HttpClient DefaultHttpClient = new()
    {
        Timeout = TimeSpan.FromSeconds(30)
    };

    #region Constructors

    public TeslaClient(string folder)
        : this(
            folder,
            DefaultHttpClient,
            new ApiUsageSettings(),
            TimeProvider.System)
    {
    }

    public TeslaClient(
        string folder,
        HttpClient httpClient,
        ApiUsageSettings apiUsageSettings,
        TimeProvider timeProvider)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(apiUsageSettings);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _folder = folder;
        _http = httpClient;
        _timeProvider = timeProvider;

        UsageSettings = apiUsageSettings;

        _apiUsageGuard = new ApiUsageGuard(
            _folder,
            UsageSettings,
            _timeProvider);

        _vehicleIdCache = new VehicleIdCache(_folder);
    }

    #endregion

    #region Credential Storage

    private string FilePath(string name)
    {
        return Path.Combine(_folder, name);
    }

    private void Protect(string name, string value)
    {
        Directory.CreateDirectory(_folder);

        var bytes = Encoding.UTF8.GetBytes(value);

        var protectedBytes = ProtectedData.Protect(
            bytes,
            null,
            DataProtectionScope.CurrentUser);

        File.WriteAllBytes(
            FilePath(name),
            protectedBytes);
    }

    private string Unprotect(string name)
    {
        var path = FilePath(name);

        if (!File.Exists(path))
        {
            throw new InvalidOperationException(
                "Keine gespeicherten Tesla-Zugangsdaten vorhanden.");
        }

        var protectedBytes = File.ReadAllBytes(path);

        var bytes = ProtectedData.Unprotect(
            protectedBytes,
            null,
            DataProtectionScope.CurrentUser);

        return Encoding.UTF8.GetString(bytes);
    }

    public void StoreSecret(string secret)
    {
        if (string.IsNullOrWhiteSpace(secret))
        {
            throw new ArgumentException(
                "Client Secret darf nicht leer sein.",
                nameof(secret));
        }

        Protect("secret.bin", secret);
    }

    #endregion

    #region Local Authorization

    public bool HasStoredAuthorization()
    {
        try
        {
            var tokens = JsonSerializer.Deserialize<TeslaTokens>(Unprotect("tokens.bin"));
            return tokens is not null &&
                (tokens.CanReuse(_timeProvider.GetUtcNow()) ||
                 !string.IsNullOrWhiteSpace(tokens.RefreshToken));
        }
        catch (Exception exception) when (exception is IOException or
            UnauthorizedAccessException or CryptographicException or
            JsonException or InvalidOperationException)
        {
            return false;
        }
    }

    public void Disconnect()
    {
        File.Delete(FilePath("tokens.bin"));
        _vehicleIdCache.Clear();
    }

    #endregion

    #region OAuth Authentication

    public async Task Login(string clientId)
    {
        if (string.IsNullOrWhiteSpace(clientId))
        {
            throw new InvalidOperationException(
                "Client ID fehlt.");
        }

        var clientSecret = Unprotect("secret.bin");

        var state = Convert.ToHexString(
            RandomNumberGenerator.GetBytes(32));

        using var listener = new HttpListener();

        listener.Prefixes.Add("http://localhost:8765/");
        listener.Start();

        var url =
            $"{AuthorizationUrl}" +
            "?response_type=code" +
            $"&client_id={Encode(clientId)}" +
            $"&redirect_uri={Encode(Redirect)}" +
            $"&scope={Encode("openid offline_access vehicle_device_data")}" +
            $"&state={Encode(state)}";

        Process.Start(new ProcessStartInfo(url)
        {
            UseShellExecute = true
        });

        HttpListenerContext context;

        try
        {
            context = await listener
                .GetContextAsync()
                .WaitAsync(TimeSpan.FromMinutes(3));
        }
        catch (TimeoutException)
        {
            throw new InvalidOperationException(
                "Zeitüberschreitung bei der Tesla-Anmeldung.");
        }

        var code = context.Request.QueryString["code"];
        var returnedState = context.Request.QueryString["state"];

        var valid =
            context.Request.Url?.AbsolutePath == "/callback/"
            && returnedState == state
            && !string.IsNullOrWhiteSpace(code);

        var message = valid
            ? "Autorisierung empfangen. Dieses Fenster kann geschlossen werden."
            : "Tesla-Anmeldung fehlgeschlagen.";

        var body = Encoding.UTF8.GetBytes(message);

        context.Response.StatusCode = valid ? 200 : 400;
        context.Response.ContentType = "text/plain; charset=utf-8";
        context.Response.ContentLength64 = body.Length;

        await context.Response.OutputStream.WriteAsync(body);

        context.Response.Close();

        if (!valid)
        {
            throw new InvalidOperationException(
                "OAuth-Callback ungültig oder verweigert.");
        }

        _vehicleIdCache.Clear();

        await Exchange(new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["client_id"] = clientId,
            ["client_secret"] = clientSecret,
            ["code"] = code!,
            ["redirect_uri"] = Redirect,
            ["audience"] = Audience
        });
    }

    private async Task<TeslaTokens> Exchange(
        Dictionary<string, string> fields)
    {
        var requestedAtUtc = _timeProvider.GetUtcNow();

        using var content = new FormUrlEncodedContent(fields);

        using var response = await _http.PostAsync(
            TokenUrl,
            content);

        if (!response.IsSuccessStatusCode)
        {
            if (fields.ContainsKey("refresh_token") &&
                response.StatusCode == HttpStatusCode.BadRequest)
            {
                var errorBody = await response.Content.ReadAsStringAsync();
                try
                {
                    using var error = JsonDocument.Parse(errorBody);
                    if (error.RootElement.ValueKind == JsonValueKind.Object &&
                        error.RootElement.TryGetProperty("error", out var code) &&
                        code.ValueKind == JsonValueKind.String &&
                        code.GetString() == "invalid_grant")
                    {
                        Disconnect();
                        throw new InvalidOperationException(
                            "Tesla-Autorisierung abgelaufen oder widerrufen. Bitte erneut anmelden.");
                    }
                }
                catch (JsonException)
                {
                    // Unbekannte Fehlerantwort: lokale Anmeldung behalten.
                }
            }

            throw new InvalidOperationException(
                $"Tesla OAuth: HTTP {(int)response.StatusCode} " +
                $"({response.ReasonPhrase}). " +
                "Registrierung und Zugangsdaten prüfen.");
        }

        var json = await response.Content.ReadAsStringAsync();

        var receivedTokens =
            JsonSerializer.Deserialize<TeslaTokens>(json)
            ?? throw new InvalidOperationException(
                "Keine Tokens erhalten.");

        if (string.IsNullOrWhiteSpace(receivedTokens.AccessToken))
        {
            throw new InvalidOperationException(
                "Access-Token fehlt.");
        }

        var refreshToken = receivedTokens.RefreshToken;

        if (string.IsNullOrWhiteSpace(refreshToken) &&
            fields.TryGetValue("refresh_token", out var previousToken))
        {
            refreshToken = previousToken;
        }

        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            throw new InvalidOperationException(
                "Refresh-Token fehlt.");
        }

        var tokens = new TeslaTokens
        {
            AccessToken = receivedTokens.AccessToken,
            RefreshToken = refreshToken,
            ExpiresIn = receivedTokens.ExpiresIn,

            ExpiresAtUtc = receivedTokens.ExpiresIn > 0
                ? requestedAtUtc.AddSeconds(receivedTokens.ExpiresIn)
                : null
        };

        Protect(
            "tokens.bin",
            JsonSerializer.Serialize(tokens));

        return tokens;
    }

    private async Task<TeslaTokens> GetAccessTokens(string clientId)
    {
        var storedTokens = Unprotect("tokens.bin");

        var tokens =
            JsonSerializer.Deserialize<TeslaTokens>(storedTokens)
            ?? throw new InvalidOperationException(
                "Gespeicherte Tokens sind ungültig.");

        // Gültigen Access-Token wiederverwenden.
        if (tokens.CanReuse(_timeProvider.GetUtcNow()))
        {
            return tokens;
        }

        if (string.IsNullOrWhiteSpace(tokens.RefreshToken))
        {
            throw new InvalidOperationException(
                "Refresh-Token fehlt. " +
                "Bitte erneut bei Tesla anmelden.");
        }

        // Access-Token erneuern.
        return await Exchange(new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["client_id"] = clientId,
            ["refresh_token"] = tokens.RefreshToken
        });
    }

    #endregion

    #region API Communication

    private async Task<JsonDocument> Get(
        string path,
        string token)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            Audience + path);

        request.Headers.Authorization = new(
            "Bearer",
            token);

        // API-Limit prüfen und Request verbuchen.
        // Auch fehlgeschlagene Requests werden gezählt.
        _apiUsageGuard.RegisterRequest();

        using var response = await _http.SendAsync(request);

        if (!response.IsSuccessStatusCode)
        {
            var message = response.StatusCode switch
            {
                HttpStatusCode.Unauthorized =>
                    "Tesla-Anmeldung ungültig. Bitte in den Einstellungen erneut anmelden.",

                HttpStatusCode.Forbidden =>
                    "Berechtigung oder Partnerregistrierung fehlt.",

                HttpStatusCode.RequestTimeout =>
                    "Fahrzeug möglicherweise im Schlafmodus.",

                HttpStatusCode.TooManyRequests =>
                    "Tesla API-Abfragelimit erreicht.",

                HttpStatusCode.PaymentRequired =>
                    "Tesla API-Abrechnung prüfen.",

                _ =>
                    response.ReasonPhrase ?? "Unbekannter Fehler."
            };

            throw new InvalidOperationException(
                $"Tesla API: HTTP {(int)response.StatusCode}. " +
                message);
        }

        var json = await response.Content.ReadAsStringAsync();

        return JsonDocument.Parse(json);
    }

    #endregion

    #region Vehicle Data

    private async Task<string> GetVehicleId(string accessToken)
    {
        using var document = await Get(
            "/api/1/vehicles",
            accessToken);

        var vehicles = document.RootElement
            .GetProperty("response");

        if (vehicles.GetArrayLength() == 0)
        {
            throw new InvalidOperationException(
                "Kein Tesla-Fahrzeug gefunden.");
        }

        if (vehicles.GetArrayLength() > 1)
        {
            throw new InvalidOperationException(
                "Mehrere Fahrzeuge gefunden. " +
                "Bitte Fahrzeug-ID in den Einstellungen angeben.");
        }

        return vehicles[0]
            .GetProperty("id")
            .ToString();
    }

    private async Task<string> ResolveVehicleId(
        string vehicleId,
        string accessToken)
    {
        // Manuell hinterlegte Fahrzeug-ID hat Vorrang.
        if (!string.IsNullOrWhiteSpace(vehicleId))
        {
            return vehicleId.Trim();
        }

        // Gespeicherte Fahrzeug-ID verwenden.
        var cachedVehicleId = _vehicleIdCache.Load();

        if (!string.IsNullOrWhiteSpace(cachedVehicleId))
        {
            return cachedVehicleId;
        }

        // Fahrzeug-ID über die Tesla API ermitteln.
        var resolvedVehicleId = await GetVehicleId(accessToken);

        _vehicleIdCache.Save(resolvedVehicleId);

        return resolvedVehicleId;
    }

    public async Task<(double Km, int Battery)> Read(
        string clientId,
        string vehicleId)
    {
        if (string.IsNullOrWhiteSpace(clientId))
        {
            throw new InvalidOperationException(
                "Client ID fehlt.");
        }

        // Cooldown und API-Limits prüfen.
        _apiUsageGuard.BeginRefresh();

        // Gültigen Token laden oder erneuern.
        var tokens = await GetAccessTokens(clientId);

        // Fahrzeug-ID auflösen.
        vehicleId = await ResolveVehicleId(
            vehicleId,
            tokens.AccessToken);

        // Nur benötigte Fahrzeugdaten abrufen.
        var path =
            $"/api/1/vehicles/{Encode(vehicleId)}/vehicle_data" +
            "?endpoints=vehicle_state%3Bcharge_state";

        using var document = await Get(
            path,
            tokens.AccessToken);

        var response = document.RootElement
            .GetProperty("response");

        var vehicleState = response
            .GetProperty("vehicle_state");

        var chargeState = response
            .GetProperty("charge_state");

        var odometerMiles = vehicleState
            .GetProperty("odometer")
            .GetDouble();

        var batteryLevel = chargeState
            .GetProperty("battery_level")
            .GetInt32();

        const double milesToKilometers = 1.609344;

        return (
            odometerMiles * milesToKilometers,
            batteryLevel);
    }

    #endregion

    #region API Usage

    public ApiUsageState GetApiUsage()
    {
        return _apiUsageGuard.GetState();
    }

    #endregion

    #region Helpers

    private static string Encode(string value)
    {
        return Uri.EscapeDataString(value);
    }

    #endregion
}
