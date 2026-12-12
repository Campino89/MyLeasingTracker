using System.Collections.Generic;
using System;
using NUnit.Framework;
using MyLeasingTracker.Models;
using MyLeasingTracker.Services.Leasing;

namespace MyLeasingTracker.Tests.Services.Leasing;
[TestFixture]
public class MileageChartCalculatorTests
{
    private static readonly DateTime Start = new(2026,3,24);
    private static IReadOnlyList<MileageChartPoint> Calculate(params Reading[] readings) => MileageChartCalculator.Calculate(Start,48,15000,10,readings);
    [Test] public void Empty() => Assert.That(Calculate(), Is.Empty);
    [Test] public void Actual() => Assert.That(Calculate(new Reading(Start.AddDays(30),1010))[0].ActualKm, Is.EqualTo(1000));
    [Test] public void Target() { var date=Start.AddDays(90); Assert.That(Calculate(new Reading(date,3010))[0].TargetKm, Is.EqualTo(Lease.Calculate(Start,48,15000,10,3010,date).Target)); }
    [Test] public void Sorted() { var r=Calculate(new Reading(Start.AddDays(90),3010),new Reading(Start.AddDays(30),1010)); Assert.That(r[0].ActualKm,Is.EqualTo(1000)); }
    [Test] public void AtStart() { var p=Calculate(new Reading(Start,10))[0]; Assert.That(p.ActualKm,Is.Zero); Assert.That(p.TargetKm,Is.Zero); }
    [Test] public void BeforeStart() => Assert.That(Calculate(new Reading(Start.AddDays(-1),10)),Is.Empty);
    [Test] public void BelowInitial() => Assert.That(Calculate(new Reading(Start,5)),Is.Empty);
    [Test] public void AfterEnd() { var p=Calculate(new Reading(Start.AddMonths(48).AddDays(30),62010))[0]; Assert.That(p.TargetKm,Is.EqualTo(60000)); Assert.That(p.BufferKm,Is.EqualTo(-2000)); }
    [Test] public void InvalidMonths() => Assert.Throws<ArgumentException>(()=>MileageChartCalculator.Calculate(Start,0,15000,10,Array.Empty<Reading>()));
    [TestCase(1000,true,250)] [TestCase(1500,false,-250)] public void Buffer(double actual,bool within,double buffer) { var p=new MileageChartPoint(Start,actual,1250); Assert.That(p.IsWithinBudget,Is.EqualTo(within)); Assert.That(p.BufferKm,Is.EqualTo(buffer)); }
    [Test] public void NonFiniteReading() => Assert.That(Calculate(new Reading(Start,double.NaN)),Is.Empty);
}
