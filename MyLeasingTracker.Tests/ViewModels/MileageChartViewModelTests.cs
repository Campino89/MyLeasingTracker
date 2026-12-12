using System;
using NUnit.Framework;
using MyLeasingTracker.Models;
using MyLeasingTracker.ViewModels;

namespace MyLeasingTracker.Tests.ViewModels;
[TestFixture]
public class MileageChartViewModelTests
{
    [Test] public void UpdatePublishesPoints()
    {
        var vm=new MileageChartViewModel(); var start=new DateTime(2026,3,24); string? property=null;
        vm.PropertyChanged += (_,e)=>property=e.PropertyName;
        vm.Update(start,48,15000,10,new[]{new Reading(start.AddDays(30),1010)});
        Assert.That(vm.Points[0].ActualKm,Is.EqualTo(1000)); Assert.That(property,Is.EqualTo(nameof(vm.Points)));
    }
}
