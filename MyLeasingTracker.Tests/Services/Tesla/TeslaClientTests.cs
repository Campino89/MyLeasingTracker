
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NUnit.Framework;

using MyLeasingTracker.Configuration;
using MyLeasingTracker.Services.Tesla;
using MyLeasingTracker.Infrastructure;
using MyLeasingTracker.Tests.TestInfrastructure;

namespace MyLeasingTracker.Tests.Services.Tesla;

[TestFixture]
public class TeslaClientTests
{
    private const string ClientId = "test-client-id";
    private const string VehicleId = "123456789";
    private const string AccessToken = "test-access-token";
    private const string RefreshToken = "test-refresh-token";

    private const string VehicleDataResponse = """
        {
            "response": {
                "vehicle_state": {
                    "odometer": 1000.0
                },
                "charge_state": {
                    "battery_level": 75
                }
            }
        }
        """;

    private const string VehicleListResponse = """
        {
            "response": [
                {
                    "id": 123456789
                }
            ]
        }
        """;

    private string _folder = null!;
    private FakeHttpMessageHandler _handler = null!;
    private HttpClient _httpClient = null!;
    private TeslaClient _client = null!;
    private ApiUsageSettings _settings = null!;
    private TestTimeProvider _timeProvider = null!;
    private VehicleIdCache _vehicleIdCache = null!;

    #region Setup / TearDown

    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(
            Path.GetTempPath(),
            "MyLeasingTracker.Tests",
            Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(_folder);

        _handler = new FakeHttpMessageHandler();

        _httpClient = new HttpClient(_handler);

        _settings = new ApiUsageSettings
        {
            MaxRequestsPerDay = 5,
            MaxRequestsPerMonth = 100,
            MinimumRefreshInterval = TimeSpan.FromMinutes(15)
        };

        _timeProvider = new TestTimeProvider(
            new DateTimeOffset(
                2026, 12, 12, 12, 0, 0,
                TimeSpan.Zero));

        _vehicleIdCache = new VehicleIdCache(_folder);

        _client = CreateClient();

        StoreTokens(
            expiresAtUtc: _timeProvider.GetUtcNow()
                .AddHours(1));
    }

    [TearDown]
    public void TearDown()
    {
        _httpClient.Dispose();

        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    #endregion

    #region Vehicle Data

    [Test]
    public async Task Read_Kilometerstand_WirdKorrektUmgerechnet()
    {
        EnqueueVehicleData();

        var result = await _client.Read(
            ClientId,
            VehicleId);

        Assert.That(
            result.Km,
            Is.EqualTo(1609.344).Within(0.001));
    }

    [Test]
    public async Task Read_Akkustand_WirdKorrektAusgelesen()
    {
        EnqueueVehicleData();

        var result = await _client.Read(
            ClientId,
            VehicleId);

        Assert.That(result.Battery, Is.EqualTo(75));
    }

    [Test]
    public async Task Read_Fahrzeugdaten_VerwendetKorrektenEndpoint()
    {
        EnqueueVehicleData();

        await _client.Read(ClientId, VehicleId);

        var request = _handler.Requests.Single();

        Assert.Multiple(() =>
        {
            Assert.That(
                request.Method,
                Is.EqualTo(HttpMethod.Get));

            Assert.That(
                request.Url,
                Does.Contain(
                    $"/api/1/vehicles/{VehicleId}/vehicle_data"));

            Assert.That(
                Uri.UnescapeDataString(request.Url),
                Does.Contain(
                    "endpoints=vehicle_state;charge_state"));
        });
    }

    [Test]
    public async Task Read_AccessToken_WirdAlsBearerTokenGesendet()
    {
        EnqueueVehicleData();

        await _client.Read(ClientId, VehicleId);

        var request = _handler.Requests.Single();

        Assert.Multiple(() =>
        {
            Assert.That(
                request.AuthorizationScheme,
                Is.EqualTo("Bearer"));

            Assert.That(
                request.AuthorizationToken,
                Is.EqualTo(AccessToken));
        });
    }

    [Test]
    public void Read_ClientIdFehlt_WirftException()
    {
        var exception = Assert.ThrowsAsync<InvalidOperationException>(
            async () => await _client.Read(
                string.Empty,
                VehicleId));

        Assert.Multiple(() =>
        {
            Assert.That(
                exception!.Message,
                Does.Contain("Client ID fehlt"));

            Assert.That(
                _handler.RequestCount,
                Is.Zero);
        });
    }

    #endregion

    #region Vehicle ID Cache

    [Test]
    public async Task Read_ManuelleVehicleId_NurEinRequest()
    {
        EnqueueVehicleData();

        await _client.Read(ClientId, VehicleId);

        Assert.That(
            _handler.RequestCount,
            Is.EqualTo(1));
    }

    [Test]
    public async Task Read_GespeicherteVehicleId_NurEinRequest()
    {
        _vehicleIdCache.Save(VehicleId);

        EnqueueVehicleData();

        await _client.Read(ClientId, string.Empty);

        Assert.Multiple(() =>
        {
            Assert.That(
                _handler.RequestCount,
                Is.EqualTo(1));

            Assert.That(
                _handler.Requests.Single().Url,
                Does.Contain($"/vehicles/{VehicleId}/"));
        });
    }

    [Test]
    public async Task Read_ManuelleVehicleId_HatVorrangVorCache()
    {
        _vehicleIdCache.Save("999999");

        EnqueueVehicleData();

        await _client.Read(ClientId, VehicleId);

        Assert.Multiple(() =>
        {
            Assert.That(
                _handler.RequestCount,
                Is.EqualTo(1));

            Assert.That(
                _handler.Requests.Single().Url,
                Does.Contain($"/vehicles/{VehicleId}/"));

            Assert.That(
                _vehicleIdCache.Load(),
                Is.EqualTo("999999"));
        });
    }

    [Test]
    public async Task Read_KeinCache_VehicleIdWirdErmittelt()
    {
        EnqueueVehicleList();
        EnqueueVehicleData();

        await _client.Read(ClientId, string.Empty);

        Assert.Multiple(() =>
        {
            Assert.That(
                _handler.RequestCount,
                Is.EqualTo(2));

            Assert.That(
                _handler.Requests[0].Url,
                Does.EndWith("/api/1/vehicles"));

            Assert.That(
                _handler.Requests[1].Url,
                Does.Contain($"/vehicles/{VehicleId}/"));

            Assert.That(
                _vehicleIdCache.Load(),
                Is.EqualTo(VehicleId));
        });
    }

    [Test]
    public async Task Read_ZweiterAufruf_VerwendetVehicleIdCache()
    {
        EnqueueVehicleList();
        EnqueueVehicleData();

        await _client.Read(ClientId, string.Empty);

        _timeProvider.Advance(
            TimeSpan.FromMinutes(15));

        EnqueueVehicleData();

        await _client.Read(ClientId, string.Empty);

        Assert.Multiple(() =>
        {
            Assert.That(
                _handler.RequestCount,
                Is.EqualTo(3));

            Assert.That(
                _handler.Requests.Count(
                    x => x.Url.EndsWith("/api/1/vehicles")),
                Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Read_NeueClientInstanz_VerwendetPersistiertenCache()
    {
        EnqueueVehicleList();
        EnqueueVehicleData();

        await _client.Read(ClientId, string.Empty);

        _timeProvider.Advance(
            TimeSpan.FromMinutes(15));

        var newClient = CreateClient();

        EnqueueVehicleData();

        await newClient.Read(ClientId, string.Empty);

        Assert.That(
            _handler.RequestCount,
            Is.EqualTo(3));
    }

    [Test]
    public void Read_KeinFahrzeugVorhanden_WirftException()
    {
        _handler.EnqueueResponse(
            HttpStatusCode.OK,
            """{"response":[]}""");

        var exception = Assert.ThrowsAsync<InvalidOperationException>(
            async () => await _client.Read(
                ClientId,
                string.Empty));

        Assert.Multiple(() =>
        {
            Assert.That(
                exception!.Message,
                Does.Contain("Kein Tesla-Fahrzeug"));

            Assert.That(
                _handler.RequestCount,
                Is.EqualTo(1));

            Assert.That(
                _vehicleIdCache.Load(),
                Is.Null);
        });
    }

    [Test]
    public void Read_MehrereFahrzeugeVorhanden_WirftException()
    {
        _handler.EnqueueResponse(
            HttpStatusCode.OK,
            """
            {
                "response": [
                    {"id": 123},
                    {"id": 456}
                ]
            }
            """);

        var exception = Assert.ThrowsAsync<InvalidOperationException>(
            async () => await _client.Read(
                ClientId,
                string.Empty));

        Assert.Multiple(() =>
        {
            Assert.That(
                exception!.Message,
                Does.Contain("Mehrere Fahrzeuge"));

            Assert.That(
                _handler.RequestCount,
                Is.EqualTo(1));

            Assert.That(
                _vehicleIdCache.Load(),
                Is.Null);
        });
    }

    #endregion

    #region Token Caching

    [Test]
    public async Task Read_GueltigerAccessToken_KeinOAuthRequest()
    {
        EnqueueVehicleData();

        await _client.Read(ClientId, VehicleId);

        Assert.Multiple(() =>
        {
            Assert.That(
                _handler.RequestCount,
                Is.EqualTo(1));

            Assert.That(
                _handler.Requests.Single().Method,
                Is.EqualTo(HttpMethod.Get));
        });
    }

    [Test]
    public async Task Read_AbgelaufenerAccessToken_WirdErneuert()
    {
        StoreTokens(
            expiresAtUtc: _timeProvider.GetUtcNow()
                .AddMinutes(-1));

        EnqueueTokenResponse();
        EnqueueVehicleData();

        await _client.Read(ClientId, VehicleId);

        Assert.Multiple(() =>
        {
            Assert.That(
                _handler.RequestCount,
                Is.EqualTo(2));

            Assert.That(
                _handler.Requests[0].Method,
                Is.EqualTo(HttpMethod.Post));

            Assert.That(
                _handler.Requests[0].Url,
                Does.EndWith("/oauth2/v3/token"));

            Assert.That(
                _handler.Requests[0].Body,
                Does.Contain("grant_type=refresh_token"));

            Assert.That(
                _handler.Requests[0].Body,
                Does.Contain($"refresh_token={RefreshToken}"));

            Assert.That(
                _handler.Requests[1].AuthorizationToken,
                Is.EqualTo("new-access-token"));
        });
    }

    [Test]
    public async Task Read_TokenKurzVorAblauf_WirdErneuert()
    {
        StoreTokens(
            expiresAtUtc: _timeProvider.GetUtcNow()
                .AddMinutes(3));

        EnqueueTokenResponse();
        EnqueueVehicleData();

        await _client.Read(ClientId, VehicleId);

        Assert.That(
            _handler.RequestCount,
            Is.EqualTo(2));
    }

    [Test]
    public async Task Read_ErneuerterToken_WirdPersistiert()
    {
        StoreTokens(
            expiresAtUtc: _timeProvider.GetUtcNow()
                .AddMinutes(-1));

        EnqueueTokenResponse();
        EnqueueVehicleData();

        await _client.Read(ClientId, VehicleId);

        var storedTokens = LoadTokens();

        Assert.Multiple(() =>
        {
            Assert.That(
                storedTokens.AccessToken,
                Is.EqualTo("new-access-token"));

            Assert.That(
                storedTokens.RefreshToken,
                Is.EqualTo("new-refresh-token"));

            Assert.That(
                storedTokens.ExpiresAtUtc,
                Is.EqualTo(
                    _timeProvider.GetUtcNow().AddHours(1)));
        });
    }

    [Test]
    public async Task Read_ErneuerterToken_WirdBeimNaechstenAufrufVerwendet()
    {
        StoreTokens(
            expiresAtUtc: _timeProvider.GetUtcNow()
                .AddMinutes(-1));

        EnqueueTokenResponse();
        EnqueueVehicleData();

        await _client.Read(ClientId, VehicleId);

        _timeProvider.Advance(
            TimeSpan.FromMinutes(15));

        EnqueueVehicleData();

        await CreateClient().Read(ClientId, VehicleId);

        Assert.Multiple(() =>
        {
            Assert.That(
                _handler.RequestCount,
                Is.EqualTo(3));

            Assert.That(
                _handler.Requests.Count(
                    x => x.Method == HttpMethod.Post),
                Is.EqualTo(1));

            Assert.That(
                _handler.Requests.Last().AuthorizationToken,
                Is.EqualTo("new-access-token"));
        });
    }

    [Test]
    public async Task Read_OAuthOhneNeuenRefreshToken_BehaeltAltenToken()
    {
        StoreTokens(
            expiresAtUtc: _timeProvider.GetUtcNow()
                .AddMinutes(-1));

        _handler.EnqueueResponse(
            HttpStatusCode.OK,
            """
            {
                "access_token": "new-access-token",
                "expires_in": 3600
            }
            """);

        EnqueueVehicleData();

        await _client.Read(ClientId, VehicleId);

        Assert.That(
            LoadTokens().RefreshToken,
            Is.EqualTo(RefreshToken));
    }

    [Test]
    public void Read_OAuthFehlgeschlagen_KeineFahrzeugabfrage()
    {
        StoreTokens(
            expiresAtUtc: _timeProvider.GetUtcNow()
                .AddMinutes(-1));

        _handler.EnqueueResponse(
            HttpStatusCode.Unauthorized);

        var exception = Assert.ThrowsAsync<InvalidOperationException>(
            async () => await _client.Read(
                ClientId,
                VehicleId));

        Assert.Multiple(() =>
        {
            Assert.That(
                exception!.Message,
                Does.Contain("Tesla OAuth: HTTP 401"));

            Assert.That(
                _handler.RequestCount,
                Is.EqualTo(1));

            Assert.That(
                _client.GetApiUsage().DailyRequests,
                Is.Zero);
        });
    }

    [Test]
    public void Read_TokensFehlen_KeinHttpRequest()
    {
        File.Delete(
            Path.Combine(_folder, "tokens.bin"));

        Assert.ThrowsAsync<InvalidOperationException>(
            async () => await _client.Read(
                ClientId,
                VehicleId));

        Assert.That(
            _handler.RequestCount,
            Is.Zero);
    }

    #endregion

    #region API Usage Guard

    [Test]
    public async Task Read_ErfolgreicherRequest_WirdGezaehlt()
    {
        EnqueueVehicleData();

        await _client.Read(ClientId, VehicleId);

        var usage = _client.GetApiUsage();

        Assert.Multiple(() =>
        {
            Assert.That(
                usage.DailyRequests,
                Is.EqualTo(1));

            Assert.That(
                usage.MonthlyRequests,
                Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Read_VehicleIdUndVehicleData_ZweiRequestsGezaehlt()
    {
        EnqueueVehicleList();
        EnqueueVehicleData();

        await _client.Read(ClientId, string.Empty);

        var usage = _client.GetApiUsage();

        Assert.Multiple(() =>
        {
            Assert.That(
                usage.DailyRequests,
                Is.EqualTo(2));

            Assert.That(
                usage.MonthlyRequests,
                Is.EqualTo(2));
        });
    }

    [Test]
    public async Task Read_OAuthRequest_WirdNichtAlsFleetRequestGezaehlt()
    {
        StoreTokens(
            expiresAtUtc: _timeProvider.GetUtcNow()
                .AddMinutes(-1));

        EnqueueTokenResponse();
        EnqueueVehicleData();

        await _client.Read(ClientId, VehicleId);

        Assert.Multiple(() =>
        {
            Assert.That(
                _handler.RequestCount,
                Is.EqualTo(2));

            Assert.That(
                _client.GetApiUsage().DailyRequests,
                Is.EqualTo(1));

            Assert.That(
                _client.GetApiUsage().MonthlyRequests,
                Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Read_CooldownAktiv_KeinWeitererRequest()
    {
        EnqueueVehicleData();

        await _client.Read(ClientId, VehicleId);

        Assert.ThrowsAsync<InvalidOperationException>(
            async () => await _client.Read(
                ClientId,
                VehicleId));

        Assert.That(
            _handler.RequestCount,
            Is.EqualTo(1));
    }

    [Test]
    public async Task Read_CooldownAbgelaufen_WeitererRequestErlaubt()
    {
        EnqueueVehicleData();
        EnqueueVehicleData();

        await _client.Read(ClientId, VehicleId);

        _timeProvider.Advance(
            TimeSpan.FromMinutes(15));

        await _client.Read(ClientId, VehicleId);

        Assert.That(
            _handler.RequestCount,
            Is.EqualTo(2));
    }

    [Test]
    public async Task Read_TageslimitErreicht_KeinWeitererRequest()
    {
        var settings = new ApiUsageSettings
        {
            MaxRequestsPerDay = 1,
            MaxRequestsPerMonth = 100,
            MinimumRefreshInterval = TimeSpan.FromMinutes(15)
        };

        var client = CreateClient(settings);

        EnqueueVehicleData();

        await client.Read(ClientId, VehicleId);

        _timeProvider.Advance(
            TimeSpan.FromMinutes(15));

        Assert.ThrowsAsync<InvalidOperationException>(
            async () => await client.Read(
                ClientId,
                VehicleId));

        Assert.Multiple(() =>
        {
            Assert.That(
                _handler.RequestCount,
                Is.EqualTo(1));

            Assert.That(
                client.GetApiUsage().DailyRequests,
                Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Read_MonatslimitErreicht_KeinWeitererRequest()
    {
        var settings = new ApiUsageSettings
        {
            MaxRequestsPerDay = 5,
            MaxRequestsPerMonth = 1,
            MinimumRefreshInterval = TimeSpan.FromMinutes(15)
        };

        var client = CreateClient(settings);

        EnqueueVehicleData();

        await client.Read(ClientId, VehicleId);

        _timeProvider.Advance(
            TimeSpan.FromMinutes(15));

        Assert.ThrowsAsync<InvalidOperationException>(
            async () => await client.Read(
                ClientId,
                VehicleId));

        Assert.Multiple(() =>
        {
            Assert.That(
                _handler.RequestCount,
                Is.EqualTo(1));

            Assert.That(
                client.GetApiUsage().MonthlyRequests,
                Is.EqualTo(1));
        });
    }

    [Test]
    public void Read_NurEinRequestVerfuegbar_LimitWirdNichtUeberschritten()
    {
        var settings = new ApiUsageSettings
        {
            MaxRequestsPerDay = 1,
            MaxRequestsPerMonth = 100,
            MinimumRefreshInterval = TimeSpan.FromMinutes(15)
        };

        var client = CreateClient(settings);

        EnqueueVehicleList();

        Assert.ThrowsAsync<InvalidOperationException>(
            async () => await client.Read(
                ClientId,
                string.Empty));

        Assert.Multiple(() =>
        {
            Assert.That(
                _handler.RequestCount,
                Is.EqualTo(1));

            Assert.That(
                client.GetApiUsage().DailyRequests,
                Is.EqualTo(1));

            Assert.That(
                _vehicleIdCache.Load(),
                Is.EqualTo(VehicleId));
        });
    }

    [Test]
    public async Task Read_Tageswechsel_RequestWiederErlaubt()
    {
        var settings = new ApiUsageSettings
        {
            MaxRequestsPerDay = 1,
            MaxRequestsPerMonth = 100,
            MinimumRefreshInterval = TimeSpan.FromMinutes(15)
        };

        var client = CreateClient(settings);

        EnqueueVehicleData();

        await client.Read(ClientId, VehicleId);

        _timeProvider.Advance(
            TimeSpan.FromDays(1));

        StoreTokens(
            expiresAtUtc: _timeProvider.GetUtcNow()
                .AddHours(1));

        EnqueueVehicleData();

        await client.Read(ClientId, VehicleId);

        var usage = client.GetApiUsage();

        Assert.Multiple(() =>
        {
            Assert.That(
                _handler.RequestCount,
                Is.EqualTo(2));

            Assert.That(
                usage.DailyRequests,
                Is.EqualTo(1));

            Assert.That(
                usage.MonthlyRequests,
                Is.EqualTo(2));
        });
    }

    [Test]
    public async Task Read_NeueClientInstanz_LimitBleibtErhalten()
    {
        var settings = new ApiUsageSettings
        {
            MaxRequestsPerDay = 1,
            MaxRequestsPerMonth = 100,
            MinimumRefreshInterval = TimeSpan.FromMinutes(15)
        };

        var client = CreateClient(settings);

        EnqueueVehicleData();

        await client.Read(ClientId, VehicleId);

        _timeProvider.Advance(
            TimeSpan.FromMinutes(15));

        var newClient = CreateClient(settings);

        Assert.ThrowsAsync<InvalidOperationException>(
            async () => await newClient.Read(
                ClientId,
                VehicleId));

        Assert.That(
            _handler.RequestCount,
            Is.EqualTo(1));
    }

    #endregion

    #region HTTP Error Handling

    [TestCase(
        HttpStatusCode.Unauthorized,
        "Tesla-Anmeldung ungültig")]

    [TestCase(
        HttpStatusCode.Forbidden,
        "Berechtigung oder Partnerregistrierung fehlt")]

    [TestCase(
        HttpStatusCode.RequestTimeout,
        "Fahrzeug möglicherweise im Schlafmodus")]

    [TestCase(
        HttpStatusCode.TooManyRequests,
        "Tesla API-Abfragelimit erreicht")]

    [TestCase(
        HttpStatusCode.PaymentRequired,
        "Tesla API-Abrechnung prüfen")]

    [TestCase(
        HttpStatusCode.InternalServerError,
        "Tesla API: HTTP 500")]

    public void Read_HttpFehler_WirftPassendeException(
        HttpStatusCode statusCode,
        string expectedMessage)
    {
        _handler.EnqueueResponse(statusCode);

        var exception = Assert.ThrowsAsync<InvalidOperationException>(
            async () => await _client.Read(
                ClientId,
                VehicleId));

        Assert.Multiple(() =>
        {
            Assert.That(
                exception!.Message,
                Does.Contain(expectedMessage));

            Assert.That(
                _handler.RequestCount,
                Is.EqualTo(1));

            Assert.That(
                _client.GetApiUsage().DailyRequests,
                Is.EqualTo(1));

            Assert.That(
                _client.GetApiUsage().MonthlyRequests,
                Is.EqualTo(1));
        });
    }

    [Test]
    public void Read_UngueltigesJson_RequestWirdTrotzdemGezaehlt()
    {
        _handler.EnqueueResponse(
            HttpStatusCode.OK,
            "invalid-json");

        Assert.CatchAsync<JsonException>(
            async () => await _client.Read(
                ClientId,
                VehicleId));

        Assert.That(
            _client.GetApiUsage().DailyRequests,
            Is.EqualTo(1));
    }

    [Test]
    public void Read_FahrzeugSchlaeft_KeinAutomatischerWakeUpRequest()
    {
        _handler.EnqueueResponse(
            HttpStatusCode.RequestTimeout);

        Assert.ThrowsAsync<InvalidOperationException>(
            async () => await _client.Read(
                ClientId,
                VehicleId));

        Assert.Multiple(() =>
        {
            Assert.That(
                _handler.RequestCount,
                Is.EqualTo(1));

            Assert.That(
                _handler.Requests.Any(
                    x => x.Url.Contains("wake_up")),
                Is.False);
        });
    }

    #endregion

    #region Helpers

    private TeslaClient CreateClient(
        ApiUsageSettings? settings = null)
    {
        return new TeslaClient(
            _folder,
            _httpClient,
            settings ?? _settings,
            _timeProvider,
            new WindowsCredentialStore(_folder));
    }

    private void EnqueueVehicleData()
    {
        _handler.EnqueueResponse(
            HttpStatusCode.OK,
            VehicleDataResponse);
    }

    private void EnqueueVehicleList()
    {
        _handler.EnqueueResponse(
            HttpStatusCode.OK,
            VehicleListResponse);
    }

    private void EnqueueTokenResponse()
    {
        _handler.EnqueueResponse(
            HttpStatusCode.OK,
            """
            {
                "access_token": "new-access-token",
                "refresh_token": "new-refresh-token",
                "expires_in": 3600
            }
            """);
    }

    private void StoreTokens(
        DateTimeOffset? expiresAtUtc)
    {
        var tokens = new TeslaTokens
        {
            AccessToken = AccessToken,
            RefreshToken = RefreshToken,
            ExpiresIn = 3600,
            ExpiresAtUtc = expiresAtUtc
        };

        var json = JsonSerializer.Serialize(tokens);

        var protectedBytes = ProtectedData.Protect(
            Encoding.UTF8.GetBytes(json),
            null,
            DataProtectionScope.CurrentUser);

        File.WriteAllBytes(
            Path.Combine(_folder, "tokens.bin"),
            protectedBytes);
    }

    private TeslaTokens LoadTokens()
    {
        var protectedBytes = File.ReadAllBytes(
            Path.Combine(_folder, "tokens.bin"));

        var bytes = ProtectedData.Unprotect(
            protectedBytes,
            null,
            DataProtectionScope.CurrentUser);

        return JsonSerializer.Deserialize<TeslaTokens>(
            Encoding.UTF8.GetString(bytes))!;
    }

    private sealed class TestTimeProvider(
        DateTimeOffset utcNow) : TimeProvider
    {
        private DateTimeOffset _utcNow = utcNow;

        public override DateTimeOffset GetUtcNow()
        {
            return _utcNow;
        }

        public void Advance(TimeSpan duration)
        {
            _utcNow = _utcNow.Add(duration);
        }
    }

    #endregion
}
