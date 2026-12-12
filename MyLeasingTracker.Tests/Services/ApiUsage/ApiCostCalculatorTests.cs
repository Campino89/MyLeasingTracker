using System;
using System.IO;
using NUnit.Framework;
using MyLeasingTracker.Configuration;
using MyLeasingTracker.Services.ApiUsage;

namespace MyLeasingTracker.Tests.Services.ApiUsage;

[TestFixture]
public class ApiCostCalculatorTests
{
    [TestCase(0, 0, 0)]
    [TestCase(1000, 2, 0)]
    [TestCase(5000, 10, 0)]
    [TestCase(6000, 12, 2)]
    public void Calculate_DefaultTariff(int requests, int gross, int net)
    {
        var result = ApiCostCalculator.Calculate(requests, new ApiUsageSettings());
        Assert.That(result.GrossCost, Is.EqualTo((decimal)gross));
        Assert.That(result.NetCost, Is.EqualTo((decimal)net));
        Assert.That(result.RemainingCredit, Is.EqualTo(Math.Max(0m, 10m - gross)));
    }

    [Test]
    public void Calculate_PreservesSubCentPrecision()
    {
        Assert.That(ApiCostCalculator.Calculate(1, new ApiUsageSettings()).GrossCost, Is.EqualTo(0.002m));
    }

    [Test]
    public void Calculate_RejectsNegativeRequests()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ApiCostCalculator.Calculate(-1, new ApiUsageSettings()));
    }

    [Test]
    public void Calculate_RejectsNegativePrice()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ApiCostCalculator.Calculate(1, new ApiUsageSettings { EstimatedPricePerRequest = -1m }));
    }

    [Test]
    public void Guard_BlocksBeforeExceedingBudget()
    {
        var folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var guard = new ApiUsageGuard(folder, new ApiUsageSettings { EstimatedPricePerRequest = 0.6m, MonthlyCredit = 1m, MaxMonthlyNetCost = 0.2m }, TimeProvider.System);
            guard.RegisterRequest();
            guard.RegisterRequest();
            Assert.Throws<InvalidOperationException>(() => guard.RegisterRequest());
            Assert.Throws<InvalidOperationException>(() => guard.BeginRefresh());
            Assert.That(guard.GetState().MonthlyRequests, Is.EqualTo(2));
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }
}
