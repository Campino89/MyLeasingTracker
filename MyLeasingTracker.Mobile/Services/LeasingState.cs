using MyLeasingTracker.Models;
using MyLeasingTracker.Services.Leasing;

namespace MyLeasingTracker.Mobile.Services;

public sealed class LeasingState
{
    public List<MileageEntry> History { get; set; } = new();

    public string VehicleName { get; set; } = "Beispielfahrzeug";

    public DateTime StartDate { get; set; } = new(2026, 1, 1);

    public int DurationMonths { get; set; } = 48;

    public double AnnualMileage { get; set; } = 15000;

    public double MonthlyPayment { get; set; } = 300;

    public double InitialMileage { get; set; } = 0;

    public double CurrentMileage { get; set; } = 9000;

    public DateTime ReadingDate { get; set; } = new(2026, 9, 1);

    public DateTime EndDate =>
        StartDate.AddMonths(DurationMonths);

    public double TotalMileage =>
        AnnualMileage * DurationMonths / 12.0;

    public double UsedMileage =>
        CurrentMileage - InitialMileage;

    public double UsedPercentage =>
        TotalMileage > 0
            ? UsedMileage / TotalMileage * 100
            : 0;

    public LeaseResult Calculation =>
        Lease.Calculate(
            StartDate,
            DurationMonths,
            AnnualMileage,
            InitialMileage,
            CurrentMileage,
            ReadingDate);

    public double RemainingMileage =>
        Calculation.Remaining;

    public double MileageDeviation =>
        UsedMileage - Calculation.Target;

    public bool IsWithinBudget =>
        MileageDeviation <= 0;
}

