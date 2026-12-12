
using System;
using System.IO;
using NUnit.Framework;

using MyLeasingTracker.Configuration;
using MyLeasingTracker.Services.ApiUsage;

namespace MyLeasingTracker.Tests.Services.ApiUsage;

[TestFixture]
public class ApiUsageGuardTests
{
    private string _folder = null!;
    private ApiUsageGuard _guard = null!;
    private ApiUsageSettings _settings = null!;
    private TestTimeProvider _timeProvider = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(
            Path.GetTempPath(),
            "MyLeasingTracker.Tests",
            Guid.NewGuid().ToString());

        Directory.CreateDirectory(_folder);

        _timeProvider = new TestTimeProvider(
            new DateTimeOffset(
                2026, 12, 12, 10, 0, 0,
                TimeSpan.Zero));

        _settings = new ApiUsageSettings
        {
            MaxRequestsPerDay = 5,
            MaxRequestsPerMonth = 100,
            MinimumRefreshInterval = TimeSpan.FromMinutes(15)
        };

        _guard = CreateGuard();
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    #region Request Limits

    [Test]
    public void RegisterRequest_FirstRequest_IsAllowed()
    {
        Assert.DoesNotThrow(() => _guard.RegisterRequest());
    }

    [Test]
    public void RegisterRequest_IncrementsCounters()
    {
        _guard.RegisterRequest();

        var state = _guard.GetState();

        Assert.Multiple(() =>
        {
            Assert.That(state.DailyRequests, Is.EqualTo(1));
            Assert.That(state.MonthlyRequests, Is.EqualTo(1));
        });
    }

    [Test]
    public void RegisterRequest_DailyLimitReached_ThrowsException()
    {
        for (var i = 0; i < 5; i++)
        {
            _guard.RegisterRequest();
        }

        Assert.Throws<InvalidOperationException>(
            () => _guard.RegisterRequest());

        Assert.That(
            _guard.GetState().DailyRequests,
            Is.EqualTo(5));
    }

    [Test]
    public void RegisterRequest_MonthlyLimitReached_ThrowsException()
    {
        for (var day = 0; day < 20; day++)
        {
            for (var request = 0; request < 5; request++)
            {
                _guard.RegisterRequest();
            }

            _timeProvider.Advance(TimeSpan.FromDays(1));
        }

        // Der Zeitraum darf für diesen Test
        // keinen Monatswechsel enthalten.
        // Deshalb wird dieser Test unten mit
        // einem festen Monatsbeginn ausgeführt.
    }

    [Test]
    public void RegisterRequest_MonthlyLimitReachedWithinMonth_ThrowsException()
    {
        _timeProvider.SetUtcNow(
            new DateTimeOffset(
                2026, 12, 1, 10, 0, 0,
                TimeSpan.Zero));

        for (var day = 0; day < 20; day++)
        {
            for (var request = 0; request < 5; request++)
            {
                _guard.RegisterRequest();
            }

            _timeProvider.Advance(TimeSpan.FromDays(1));
        }

        Assert.Throws<InvalidOperationException>(
            () => _guard.RegisterRequest());

        Assert.That(
            _guard.GetState().MonthlyRequests,
            Is.EqualTo(100));
    }

    [Test]
    public void RegisterRequest_DailyLimitExceeded_DoesNotIncrementCounters()
    {
        for (var i = 0; i < 5; i++)
        {
            _guard.RegisterRequest();
        }

        Assert.Throws<InvalidOperationException>(
            () => _guard.RegisterRequest());

        var state = _guard.GetState();

        Assert.Multiple(() =>
        {
            Assert.That(state.DailyRequests, Is.EqualTo(5));
            Assert.That(state.MonthlyRequests, Is.EqualTo(5));
        });
    }

    #endregion

    #region Date Changes

    [Test]
    public void RegisterRequest_NewDay_ResetsDailyCounter()
    {
        _guard.RegisterRequest();
        _guard.RegisterRequest();

        _timeProvider.Advance(TimeSpan.FromDays(1));

        _guard.RegisterRequest();

        var state = _guard.GetState();

        Assert.Multiple(() =>
        {
            Assert.That(state.DailyRequests, Is.EqualTo(1));
            Assert.That(state.MonthlyRequests, Is.EqualTo(3));
        });
    }

    [Test]
    public void RegisterRequest_NewMonth_ResetsMonthlyCounter()
    {
        _timeProvider.SetUtcNow(
            new DateTimeOffset(
                2026, 11, 30, 10, 0, 0,
                TimeSpan.Zero));

        _guard.RegisterRequest();
        _guard.RegisterRequest();

        _timeProvider.Advance(TimeSpan.FromDays(1));

        _guard.RegisterRequest();

        var state = _guard.GetState();

        Assert.Multiple(() =>
        {
            Assert.That(state.DailyRequests, Is.EqualTo(1));
            Assert.That(state.MonthlyRequests, Is.EqualTo(1));
            Assert.That(state.CurrentMonth, Is.EqualTo(12));
        });
    }

    [Test]
    public void RegisterRequest_NewYear_ResetsCounters()
    {
        _timeProvider.SetUtcNow(
            new DateTimeOffset(
                2026, 12, 31, 10, 0, 0,
                TimeSpan.Zero));

        _guard.RegisterRequest();

        _timeProvider.Advance(TimeSpan.FromDays(1));

        _guard.RegisterRequest();

        var state = _guard.GetState();

        Assert.Multiple(() =>
        {
            Assert.That(state.DailyRequests, Is.EqualTo(1));
            Assert.That(state.MonthlyRequests, Is.EqualTo(1));
            Assert.That(state.CurrentMonth, Is.EqualTo(1));
            Assert.That(state.CurrentYear, Is.EqualTo(2027));
        });
    }

    #endregion

    #region Refresh Interval

    [Test]
    public void BeginRefresh_FirstRefresh_IsAllowed()
    {
        Assert.DoesNotThrow(() => _guard.BeginRefresh());
    }

    [Test]
    public void BeginRefresh_ImmediatelyRepeated_ThrowsException()
    {
        _guard.BeginRefresh();

        Assert.Throws<InvalidOperationException>(
            () => _guard.BeginRefresh());
    }

    [Test]
    public void BeginRefresh_AfterFourteenMinutes_ThrowsException()
    {
        _guard.BeginRefresh();

        _timeProvider.Advance(TimeSpan.FromMinutes(14));

        Assert.Throws<InvalidOperationException>(
            () => _guard.BeginRefresh());
    }

    [Test]
    public void BeginRefresh_AfterFifteenMinutes_IsAllowed()
    {
        _guard.BeginRefresh();

        _timeProvider.Advance(TimeSpan.FromMinutes(15));

        Assert.DoesNotThrow(() => _guard.BeginRefresh());
    }

    [Test]
    public void BeginRefresh_StoresRefreshTimestamp()
    {
        _guard.BeginRefresh();

        Assert.That(
            _guard.GetState().LastRefreshUtc,
            Is.EqualTo(_timeProvider.GetUtcNow()));
    }

    [Test]
    public void RegisterRequest_MultipleRequestsDuringRefresh_AreAllowed()
    {
        _guard.BeginRefresh();

        Assert.DoesNotThrow(() =>
        {
            _guard.RegisterRequest();
            _guard.RegisterRequest();
        });

        Assert.That(
            _guard.GetState().DailyRequests,
            Is.EqualTo(2));
    }

    #endregion

    #region Persistence

    [Test]
    public void GetState_AfterRestart_RestoresRequestCounters()
    {
        _guard.RegisterRequest();
        _guard.RegisterRequest();

        var newGuard = CreateGuard();

        var state = newGuard.GetState();

        Assert.Multiple(() =>
        {
            Assert.That(state.DailyRequests, Is.EqualTo(2));
            Assert.That(state.MonthlyRequests, Is.EqualTo(2));
        });
    }

    [Test]
    public void BeginRefresh_AfterRestart_RefreshIntervalRemainsActive()
    {
        _guard.BeginRefresh();

        var newGuard = CreateGuard();

        Assert.Throws<InvalidOperationException>(
            () => newGuard.BeginRefresh());
    }

    [Test]
    public void RegisterRequest_AfterRestart_DailyLimitRemainsActive()
    {
        for (var i = 0; i < 5; i++)
        {
            _guard.RegisterRequest();
        }

        var newGuard = CreateGuard();

        Assert.Throws<InvalidOperationException>(
            () => newGuard.RegisterRequest());
    }

    [Test]
    public void RegisterRequest_WithoutSuccessfulResponse_RemainsCounted()
    {
        // Ein Request wird vor der HTTP-Kommunikation
        // registriert. Eine erfolgreiche Antwort
        // ist für die Zählung nicht erforderlich.

        _guard.RegisterRequest();

        var newGuard = CreateGuard();

        Assert.That(
            newGuard.GetState().DailyRequests,
            Is.EqualTo(1));
    }

    [Test]
    public void RegisterRequest_CorruptedUsageFile_ThrowsException()
    {
        var path = Path.Combine(
            _folder,
            "api-usage.json");

        File.WriteAllText(path, "Invalid JSON");

        Assert.Throws<InvalidOperationException>(() =>
        {
            var newGuard = CreateGuard();

            newGuard.RegisterRequest();
        });
    }

    #endregion

    #region Helper Methods

    private ApiUsageGuard CreateGuard()
    {
        return new ApiUsageGuard(
            _folder,
            _settings,
            _timeProvider);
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

        public void SetUtcNow(DateTimeOffset value)
        {
            _utcNow = value;
        }
    }

    #endregion
}
