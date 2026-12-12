using System;
using NUnit.Framework;
using MyLeasingTracker.Models;
using MyLeasingTracker.Services.Leasing;

namespace MyLeasingTracker.Tests.Services.Leasing;

public class LeasingForecastCalculatorTests
{
    private static readonly DateTime Start = new(2026, 1, 1);
    [Test]
    public void Midyear_ProjectsMileageAndCost()
    {
        var date = Start.AddDays(100);
        var result = LeasingForecastCalculator.Calculate(Start, 12, 10000, 100, new Reading(date, 4100), date, 0.20m);
        Assert.That(result.ForecastKm, Is.EqualTo(14600).Within(0.001));
        Assert.That(result.ExtraCost, Is.EqualTo(920m).Within(0.01m));
        Assert.That(result.DailyKm, Is.EqualTo(6000.0 / 265).Within(0.001));
    }
    [Test]
    public void MissingReading_HasNoForecast()
    {
        var result = LeasingForecastCalculator.Calculate(Start, 12, 10000, 0, null, Start, null);
        Assert.That(result.ForecastKm, Is.Null);
        Assert.That(result.RemainingDays, Is.EqualTo(365));
    }
    [Test]
    public void MissingPrice_WithExcess_HasNoCost()
    {
        var date = Start.AddDays(100);
        Assert.That(LeasingForecastCalculator.Calculate(Start, 12, 10000, 0, new Reading(date, 4000), date, null).ExtraCost, Is.Null);
    }
    [Test]
    public void EndDate_HasNoDailyBudget()
    {
        var end = Start.AddYears(1);
        var result = LeasingForecastCalculator.Calculate(Start, 12, 10000, 0, new Reading(end, 9000), end, null);
        Assert.That(result.DailyKm, Is.Null);
        Assert.That(result.ExtraCost, Is.EqualTo(0m));
    }
    [Test]
    public void StaleReading_UsesTodayForRemainingBudget()
    {
        var result = LeasingForecastCalculator.Calculate(Start, 12, 10000, 0, new Reading(Start.AddDays(100), 2000), Start.AddDays(200), null);
        Assert.That(result.DailyKm, Is.EqualTo(8000.0 / 165).Within(0.001));
    }
    [Test]
    public void OverBudget_DailyBudgetIsZero()
    {
        var date = Start.AddDays(100);
        Assert.That(LeasingForecastCalculator.Calculate(Start, 12, 10000, 0, new Reading(date, 11000), date, null).DailyKm, Is.Zero);
    }
}
