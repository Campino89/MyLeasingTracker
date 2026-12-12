
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace MyLeasingTracker;

public class TeslaClient(string folder)
{
    private const string Redirect =
        "http://localhost:8765/callback/";

    private const string Audience =
        "https://fleet-api.prd.eu.vn.cloud.tesla.com";

    private const string TokenUrl =
        "https://fleet-auth.prd.vn.cloud.tesla.com/oauth2/v3/token";

    private const string AuthorizationUrl =
        "https://auth.tesla.com/oauth2/v3/authorize";

    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(30)
    };

    private record Tokens(
        string access_token,
        string refresh_token);

    #region Credential Storage

    private string FilePath(string name)
    {
        return Path.Combine(folder, name);
    }

    private void Protect(string name, string value)
    {
        Directory.CreateDirectory(folder);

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

    private async Task<Tokens> Exchange(
        Dictionary<string, string> fields)
    {
        using var content = new FormUrlEncodedContent(fields);

        using var response = await Http.PostAsync(
            TokenUrl,
            content);

        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"Tesla OAuth: HTTP {(int)response.StatusCode} " +
                $"({response.ReasonPhrase}). " +
                "Registrierung und Zugangsdaten prüfen.");
        }

        var json = await response.Content.ReadAsStringAsync();

        var tokens = JsonSerializer.Deserialize<Tokens>(json)
            ?? throw new InvalidOperationException(
                "Keine Tokens erhalten.");

        if (string.IsNullOrWhiteSpace(tokens.access_token))
        {
            throw new InvalidOperationException(
                "Access-Token fehlt.");
        }

        if (string.IsNullOrWhiteSpace(tokens.refresh_token))
        {
            throw new InvalidOperationException(
                "Refresh-Token fehlt.");
        }

        Protect(
            "tokens.bin",
            JsonSerializer.Serialize(tokens));

        return tokens;
    }

    private async Task<Tokens> RefreshToken(string clientId)
    {
        var storedTokens = Unprotect("tokens.bin");

        var oldTokens =
            JsonSerializer.Deserialize<Tokens>(storedTokens)
            ?? throw new InvalidOperationException(
                "Gespeicherte Tokens sind ungültig.");

        return await Exchange(new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["client_id"] = clientId,
            ["refresh_token"] = oldTokens.refresh_token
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

        using var response = await Http.SendAsync(request);

        if (!response.IsSuccessStatusCode)
        {
            var message = response.StatusCode switch
            {
                HttpStatusCode.Unauthorized =>
                    "Tesla-Anmeldung ungültig.",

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

    public async Task<(double Km, int Battery)> Read(
        string clientId,
        string vehicleId)
    {
        if (string.IsNullOrWhiteSpace(clientId))
        {
            throw new InvalidOperationException(
                "Client ID fehlt.");
        }

        var tokens = await RefreshToken(clientId);

        if (string.IsNullOrWhiteSpace(vehicleId))
        {
            vehicleId = await GetVehicleId(
                tokens.access_token);
        }

        var path =
            $"/api/1/vehicles/{Encode(vehicleId)}/vehicle_data" +
            "?endpoints=vehicle_state%3Bcharge_state";

        using var document = await Get(
            path,
            tokens.access_token);

        var response = document.RootElement
            .GetProperty("response");

        var vehicleState = response.GetProperty("vehicle_state");
        var chargeState = response.GetProperty("charge_state");

        var odometerMiles = vehicleState
            .GetProperty("odometer")
            .GetDouble();

        var batteryLevel = chargeState
            .GetProperty("battery_level")
            .GetInt32();

        const double milesToKilometers = 1.609344;

        var odometerKm = odometerMiles * milesToKilometers;

        return (odometerKm, batteryLevel);
    }

    #endregion

    private static string Encode(string value)
    {
        return Uri.EscapeDataString(value);
    }
}
