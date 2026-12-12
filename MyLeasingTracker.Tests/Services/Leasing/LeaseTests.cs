using NUnit.Framework;
using MyLeasingTracker.Services.Leasing;

namespace MyLeasingTracker.Tests.Services.Leasing;
public class LeaseTests {
 [Test] public void BudgetSubtractsInitialOdometer(){var r=Lease.Calculate(new(2026,3,24),48,15000,20,9020,new(2026,12,5));Assert.That(r.Remaining,Is.EqualTo(51000));}
 [Test] public void StartHasNoForecast(){var r=Lease.Calculate(new(2026,3,24),48,15000,0,0,new(2026,3,24));Assert.That(r.Forecast,Is.Null);}
 [Test] public void EndHasNoMonthlyBudget(){var r=Lease.Calculate(new(2026,3,24),48,15000,0,60000,new(2030,3,24));Assert.That(r.Monthly,Is.Null);Assert.That(r.Target,Is.EqualTo(60000));}
 [Test] public void InvalidReadingThrows(){Assert.Throws<ArgumentException>(()=>Lease.Calculate(new(2026,3,24),48,15000,20,10,new(2026,12,5)));}
}
