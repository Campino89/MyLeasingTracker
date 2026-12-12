
using NUnit.Framework;

using MyLeasingTracker.Configuration;
using MyLeasingTracker.Services.ApiUsage;
using MyLeasingTracker.ViewModels;

namespace MyLeasingTracker.Tests.ViewModels;

[TestFixture]
public class ApiUsageViewModelTests
{
    private ApiUsageSettings _settings = null!;
    private ApiUsageViewModel _viewModel = null!;
    private TestTimeProvider _timeProvider = null!;

    [SetUp]
    public void SetUp()
    {
        _settings = new ApiUsageSettings
        {
            MaxRequestsPerDay = 5,
            MaxRequestsPerMonth = 100,
            MinimumRefreshInterval = TimeSpan.FromMinutes(15)
        };

        _timeProvider = new TestTimeProvider(
            new DateTimeOffset(
                2026, 12, 12, 12, 0, 0, TimeSpan.Zero));

        _viewModel = new ApiUsageViewModel(
            _settings,
            _timeProvider);
    }

    private void Update(
        int daily = 0,
        int monthly = 0,
        DateTimeOffset? lastRefresh = null)
    {
        var now = _timeProvider.GetUtcNow();

        _viewModel.Update(new ApiUsageState
        {
            CurrentDay = DateOnly.FromDateTime(now.UtcDateTime),
            CurrentYear = now.Year,
            CurrentMonth = now.Month,
            DailyRequests = daily,
            MonthlyRequests = monthly,
            LastRefreshUtc = lastRefresh
        });
    }

    [Test]
    public void Update_RequestZaehler_WerdenUebernommen()
    {
        Update(daily: 2, monthly: 20);

        Assert.Multiple(() =>
        {
            Assert.That(_viewModel.DailyRequests, Is.EqualTo(2));
            Assert.That(_viewModel.MonthlyRequests, Is.EqualTo(20));
        });
    }

    [Test]
    public void Limits_WerdenAusSettingsUebernommen()
    {
        Assert.Multiple(() =>
        {
            Assert.That(_viewModel.MaxDailyRequests, Is.EqualTo(5));
            Assert.That(_viewModel.MaxMonthlyRequests, Is.EqualTo(100));
        });
    }

    [TestCase(0, 5)]
    [TestCase(2, 3)]
    [TestCase(5, 0)]
    [TestCase(7, 0)]
    public void RemainingDailyRequests_WirdBerechnet(
        int requests,
        int expected)
    {
        Update(daily: requests);

        Assert.That(
            _viewModel.RemainingDailyRequests,
            Is.EqualTo(expected));
    }

    [TestCase(0, 100)]
    [TestCase(20, 80)]
    [TestCase(100, 0)]
    [TestCase(110, 0)]
    public void RemainingMonthlyRequests_WirdBerechnet(
        int requests,
        int expected)
    {
        Update(monthly: requests);

        Assert.That(
            _viewModel.RemainingMonthlyRequests,
            Is.EqualTo(expected));
    }

    [TestCase(0, 0)]
    [TestCase(2, 40)]
    [TestCase(5, 100)]
    [TestCase(7, 100)]
    public void DailyUsagePercent_WirdBerechnet(
        int requests,
        double expected)
    {
        Update(daily: requests);

        Assert.That(
            _viewModel.DailyUsagePercent,
            Is.EqualTo(expected).Within(0.001));
    }

    [TestCase(0, 0)]
    [TestCase(25, 25)]
    [TestCase(100, 100)]
    [TestCase(120, 100)]
    public void MonthlyUsagePercent_WirdBerechnet(
        int requests,
        double expected)
    {
        Update(monthly: requests);

        Assert.That(
            _viewModel.MonthlyUsagePercent,
            Is.EqualTo(expected).Within(0.001));
    }

    [Test]
    public void CanRefresh_KeineRequests_LiefertTrue()
    {
        Update();

        Assert.That(_viewModel.CanRefresh, Is.True);
    }

    [Test]
    public void CanRefresh_TageslimitErreicht_LiefertFalse()
    {
        Update(daily: 5, monthly: 10);

        Assert.That(_viewModel.CanRefresh, Is.False);
    }

    [Test]
    public void CanRefresh_MonatslimitErreicht_LiefertFalse()
    {
        Update(daily: 1, monthly: 100);

        Assert.That(_viewModel.CanRefresh, Is.False);
    }

    [Test]
    public void CanRefresh_CooldownAktiv_LiefertFalse()
    {
        Update(
            daily: 1,
            monthly: 1,
            lastRefresh: _timeProvider.GetUtcNow()
                .AddMinutes(-5));

        Assert.That(_viewModel.CanRefresh, Is.False);
    }

    [Test]
    public void CanRefresh_CooldownAbgelaufen_LiefertTrue()
    {
        Update(
            daily: 1,
            monthly: 1,
            lastRefresh: _timeProvider.GetUtcNow()
                .AddMinutes(-15));

        Assert.That(_viewModel.CanRefresh, Is.True);
    }

    [Test]
    public void RemainingCooldown_KeineAktualisierung_LiefertZero()
    {
        Update();

        Assert.That(
            _viewModel.RemainingCooldown,
            Is.EqualTo(TimeSpan.Zero));
    }

    [Test]
    public void RemainingCooldown_FuenfMinutenVergangen_LiefertZehnMinuten()
    {
        Update(
            lastRefresh: _timeProvider.GetUtcNow()
                .AddMinutes(-5));

        Assert.That(
            _viewModel.RemainingCooldown,
            Is.EqualTo(TimeSpan.FromMinutes(10)));
    }

    [Test]
    public void RemainingCooldown_IntervallAbgelaufen_LiefertZero()
    {
        Update(
            lastRefresh: _timeProvider.GetUtcNow()
                .AddMinutes(-20));

        Assert.That(
            _viewModel.RemainingCooldown,
            Is.EqualTo(TimeSpan.Zero));
    }

    [Test]
    public void CanRefresh_ZeitFortgeschritten_LiefertTrue()
    {
        Update(lastRefresh: _timeProvider.GetUtcNow());

        Assert.That(_viewModel.CanRefresh, Is.False);

        _timeProvider.Advance(TimeSpan.FromMinutes(15));

        Assert.That(_viewModel.CanRefresh, Is.True);
    }

    [Test]
    public void LastRefreshUtc_WirdUebernommen()
    {
        var lastRefresh = _timeProvider.GetUtcNow()
            .AddMinutes(-5);

        Update(lastRefresh: lastRefresh);

        Assert.That(
            _viewModel.LastRefreshUtc,
            Is.EqualTo(lastRefresh));
    }

    [Test]
    public void Update_PropertyChanged_WirdAusgeloest()
    {
        var properties = new List<string?>();

        _viewModel.PropertyChanged +=
            (_, args) => properties.Add(args.PropertyName);

        Update(daily: 2, monthly: 10);

        Assert.That(
            properties,
            Does.Contain(nameof(ApiUsageViewModel.DailyRequests)));

        Assert.That(
            properties,
            Does.Contain(nameof(ApiUsageViewModel.CanRefresh)));
    }


    [Test]
    public void LastRefreshLocal_OhneAbfrage_IstNull()
    {
        var vm = new ApiUsageViewModel(
            new ApiUsageSettings(),
            TimeProvider.System);

        Assert.That(vm.LastRefreshLocal, Is.Null);
    }

    [Test]
    public void LastRefreshLocal_WirdInLokalzeitUmgewandelt()
    {
        var utc = new DateTimeOffset(
            2026, 12, 12, 1, 57, 38,
            TimeSpan.Zero);

        var vm = new ApiUsageViewModel(
            new ApiUsageSettings(),
            TimeProvider.System);

        vm.Update(new ApiUsageState
        {
            LastRefreshUtc = utc
        });

        Assert.Multiple(() =>
        {
            Assert.That(
                vm.LastRefreshLocal,
                Is.EqualTo(utc.ToLocalTime()));

            Assert.That(
                vm.LastRefreshLocal!.Value.Offset,
                Is.EqualTo(utc.ToLocalTime().Offset));
        });
    }

    [Test]
    public void Update_LastRefreshLocal_LoestPropertyChangedAus()
    {
        var vm = new ApiUsageViewModel(
            new ApiUsageSettings(),
            TimeProvider.System);

        var changedProperties = new List<string?>();

        vm.PropertyChanged += (_, args) =>
            changedProperties.Add(args.PropertyName);

        vm.Update(new ApiUsageState
        {
            LastRefreshUtc = DateTimeOffset.UtcNow
        });

        Assert.That(
            changedProperties,
            Does.Contain(nameof(ApiUsageViewModel.LastRefreshLocal)));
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
}
