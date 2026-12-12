using NUnit.Framework;
using MyLeasingTracker.Services.Leasing;

namespace MyLeasingTracker.Tests.Services.Leasing;

[TestFixture]
public class LeaseSettlementCalculatorTests
{
    [TestCase(40000, 0, 2000)]
    [TestCase(47500, 0, 2000)]
    [TestCase(50000, 0, 1500)]
    [TestCase(55000, 0, 500)]
    [TestCase(57500, 0, 0)]
    [TestCase(60000, 0, 0)]
    [TestCase(62500, 0, 0)]
    [TestCase(65000, 975, 0)]
    [TestCase(70000, 2925, 0)]
    public void Calculate_ContractExamples(int actual, int cost, int refund)
    {
        var result = LeaseSettlementCalculator.Calculate(60000, actual);
        Assert.That(result.AdditionalCost, Is.EqualTo((decimal)cost));
        Assert.That(result.Refund, Is.EqualTo((decimal)refund));
        Assert.That(result.NetCost, Is.EqualTo((decimal)(cost - refund)));
    }

    [Test]
    public void Calculate_RefundCap_AppliesAfterTolerance()
    {
        var result = LeaseSettlementCalculator.Calculate(60000, 40000);
        Assert.That(result.DifferenceKm, Is.EqualTo(-20000m));
        Assert.That(result.RefundableKm, Is.EqualTo(10000m));
        Assert.That(result.ChargeableKm, Is.Zero);
    }

    [Test]
    public void Calculate_CustomParameters_AreUsed()
    {
        var result = LeaseSettlementCalculator.Calculate(10000, 8000, 500, 0.5m, 0.3m, 1000);
        Assert.That(result.Refund, Is.EqualTo(300m));
    }

    [Test]
    public void Calculate_ZeroRefundCap_DisablesRefund()
    {
        Assert.That(LeaseSettlementCalculator.Calculate(60000, 40000, maxRefundableKm: 0).Refund, Is.Zero);
    }

    [Test]
    public void Calculate_RoundsToCents()
    {
        Assert.That(LeaseSettlementCalculator.Calculate(60000, 62500.5m).AdditionalCost, Is.EqualTo(0.20m));
    }

    [TestCase(0, 100, 0, 1, 1, 1)]
    [TestCase(100, -1, 0, 1, 1, 1)]
    [TestCase(100, 100, -1, 1, 1, 1)]
    [TestCase(100, 100, 0, -1, 1, 1)]
    [TestCase(100, 100, 0, 1, -1, 1)]
    [TestCase(100, 100, 0, 1, 1, -1)]
    public void Calculate_InvalidParameter_Throws(int contract, int actual, int tolerance, int extra, int refund, int cap)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => LeaseSettlementCalculator.Calculate(contract, actual, tolerance, extra, refund, cap));
    }
}
