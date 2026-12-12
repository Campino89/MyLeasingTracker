
using NUnit.Framework;
using System.Text.Json;

using MyLeasingTracker.Services.Tesla;

namespace MyLeasingTracker.Tests.Services.Tesla;

[TestFixture]
public class TeslaTokensTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);

    [Test]
    public void CanReuse_AccessTokenNochGueltig_LiefertTrue()
    {
        var tokens = CreateTokens(Now.AddHours(1));

        Assert.That(tokens.CanReuse(Now), Is.True);
    }

    [Test]
    public void CanReuse_AccessTokenAbgelaufen_LiefertFalse()
    {
        var tokens = CreateTokens(Now.AddMinutes(-1));

        Assert.That(tokens.CanReuse(Now), Is.False);
    }

    [Test]
    public void CanReuse_AccessTokenLaeuftInVierMinutenAb_LiefertFalse()
    {
        var tokens = CreateTokens(Now.AddMinutes(4));

        Assert.That(tokens.CanReuse(Now), Is.False);
    }

    [Test]
    public void CanReuse_AccessTokenLaeuftInFuenfMinutenAb_LiefertFalse()
    {
        var tokens = CreateTokens(Now.AddMinutes(5));

        Assert.That(tokens.CanReuse(Now), Is.False);
    }

    [Test]
    public void CanReuse_AccessTokenLaeuftInSechsMinutenAb_LiefertTrue()
    {
        var tokens = CreateTokens(Now.AddMinutes(6));

        Assert.That(tokens.CanReuse(Now), Is.True);
    }

    [Test]
    public void CanReuse_AblaufzeitpunktUnbekannt_LiefertFalse()
    {
        var tokens = CreateTokens(null);

        Assert.That(tokens.CanReuse(Now), Is.False);
    }

    [TestCase("")]
    [TestCase(" ")]
    [TestCase(null)]
    public void CanReuse_AccessTokenFehlt_LiefertFalse(
        string? accessToken)
    {
        var tokens = new TeslaTokens
        {
            AccessToken = accessToken ?? string.Empty,
            RefreshToken = "refresh-token",
            ExpiresAtUtc = Now.AddHours(1)
        };

        Assert.That(tokens.CanReuse(Now), Is.False);
    }

    [Test]
    public void Deserialisierung_AlteTokenDatei_BleibtKompatibel()
    {
        const string json = """
        {
            "access_token": "old-access-token",
            "refresh_token": "old-refresh-token"
        }
        """;

        var tokens = JsonSerializer.Deserialize<TeslaTokens>(json);

        Assert.That(tokens, Is.Not.Null);

        Assert.Multiple(() =>
        {
            Assert.That(
                tokens!.AccessToken,
                Is.EqualTo("old-access-token"));

            Assert.That(
                tokens.RefreshToken,
                Is.EqualTo("old-refresh-token"));

            Assert.That(tokens.ExpiresAtUtc, Is.Null);
            Assert.That(tokens.CanReuse(Now), Is.False);
        });
    }

    [Test]
    public void Deserialisierung_OAuthAntwort_LiestExpiresIn()
    {
        const string json = """
        {
            "access_token": "access-token",
            "refresh_token": "refresh-token",
            "expires_in": 28800
        }
        """;

        var tokens = JsonSerializer.Deserialize<TeslaTokens>(json);

        Assert.That(tokens!.ExpiresIn, Is.EqualTo(28800));
    }

    [Test]
    public void Serialisierung_Ablaufzeitpunkt_BleibtErhalten()
    {
        var original = CreateTokens(Now.AddHours(1));

        var json = JsonSerializer.Serialize(original);

        var restored =
            JsonSerializer.Deserialize<TeslaTokens>(json);

        Assert.That(
            restored!.ExpiresAtUtc,
            Is.EqualTo(original.ExpiresAtUtc));
    }

    private static TeslaTokens CreateTokens(
        DateTimeOffset? expiresAtUtc)
    {
        return new TeslaTokens
        {
            AccessToken = "access-token",
            RefreshToken = "refresh-token",
            ExpiresAtUtc = expiresAtUtc
        };
    }
}
