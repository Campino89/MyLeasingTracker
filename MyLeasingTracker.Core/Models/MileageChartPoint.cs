using System;
namespace MyLeasingTracker.Models;
public sealed record MileageChartPoint(DateTime Date, double ActualKm, double TargetKm)
{
    public double BufferKm => TargetKm - ActualKm;
    public bool IsWithinBudget => BufferKm >= 0;
}
