using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NUnit.Framework;

using MyLeasingTracker.Services.Tesla;
using MyLeasingTracker.Infrastructure;

namespace MyLeasingTracker.Tests.Services.Tesla;

[TestFixture]
public class TeslaAuthorizationTests
{
    private string _folder = null!;
    private TeslaClient _client = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(_folder);
        _client = new TeslaClient(_folder, new WindowsCredentialStore(_folder));
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, true);

    private void Store(TeslaTokens tokens)
    {
        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(tokens));
        File.WriteAllBytes(Path.Combine(_folder, "tokens.bin"),
            ProtectedData.Protect(bytes, null, DataProtectionScope.CurrentUser));
    }

    [Test]
    public void MissingTokens_ReturnsFalse() => Assert.That(_client.HasStoredAuthorization(), Is.False);

    [Test]
    public void CorruptTokens_ReturnsFalse()
    {
        File.WriteAllText(Path.Combine(_folder, "tokens.bin"), "invalid");
        Assert.That(_client.HasStoredAuthorization(), Is.False);
    }

    [Test]
    public void ExpiredAccessWithRefresh_ReturnsTrue()
    {
        Store(new TeslaTokens { AccessToken = "access", RefreshToken = "refresh", ExpiresAtUtc = DateTimeOffset.UtcNow.AddHours(-1) });
        Assert.That(_client.HasStoredAuthorization(), Is.True);
    }

    [Test]
    public void ExpiredWithoutRefresh_ReturnsFalse()
    {
        Store(new TeslaTokens { AccessToken = "access", ExpiresAtUtc = DateTimeOffset.UtcNow.AddHours(-1) });
        Assert.That(_client.HasStoredAuthorization(), Is.False);
    }

    [Test]
    public void ValidAccess_ReturnsTrue()
    {
        Store(new TeslaTokens { AccessToken = "access", ExpiresAtUtc = DateTimeOffset.UtcNow.AddHours(1) });
        Assert.That(_client.HasStoredAuthorization(), Is.True);
    }

    [Test]
    public void Disconnect_RemovesTokensAndCache_PreservesSettings()
    {
        Store(new TeslaTokens { RefreshToken = "refresh" });
        File.WriteAllText(Path.Combine(_folder, "vehicle-id.txt"), "123");
        File.WriteAllText(Path.Combine(_folder, "settings.json"), "{}");
        _client.StoreSecret("test-secret");
        _client.Disconnect();
        Assert.That(_client.HasStoredAuthorization(), Is.False);
        Assert.That(File.Exists(Path.Combine(_folder, "vehicle-id.txt")), Is.False);
        Assert.That(File.Exists(Path.Combine(_folder, "settings.json")), Is.True);
        Assert.That(File.Exists(Path.Combine(_folder, "secret.bin")), Is.True);
    }

    [Test]
    public void Disconnect_WithoutTokens_IsSafe()
    {
        _client.Disconnect();
        Assert.That(_client.HasStoredAuthorization(), Is.False);
    }
}
