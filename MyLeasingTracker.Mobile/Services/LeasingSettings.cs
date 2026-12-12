namespace MyLeasingTracker.Mobile.Services;

public sealed class LeasingSettings
{
    public List<MileageEntry> History { get; set; } = new();

    public string VehicleName { get; set; } = "Beispielfahrzeug";
    public DateTime StartDate { get; set; } = new(2026, 1, 1);
    public int DurationMonths { get; set; } = 48;
    public double AnnualMileage { get; set; } = 15000;
    public double MonthlyPayment { get; set; } = 300;
    public double InitialMileage { get; set; }
    public double CurrentMileage { get; set; } = 9000;
    public DateTime ReadingDate { get; set; } = new(2026, 9, 1);

    public static LeasingSettings FromState(LeasingState state)
    {
        return new LeasingSettings
        {
            History = state.History.ToList(),
            VehicleName = state.VehicleName,
            StartDate = state.StartDate,
            DurationMonths = state.DurationMonths,
            AnnualMileage = state.AnnualMileage,
            MonthlyPayment = state.MonthlyPayment,
            InitialMileage = state.InitialMileage,
            CurrentMileage = state.CurrentMileage,
            ReadingDate = state.ReadingDate
        };
    }

    public void ApplyTo(LeasingState state)
    {
        state.History = History.ToList();
        state.VehicleName = VehicleName;
        state.StartDate = StartDate;
        state.DurationMonths = DurationMonths;
        state.AnnualMileage = AnnualMileage;
        state.MonthlyPayment = MonthlyPayment;
        state.InitialMileage = InitialMileage;
        state.CurrentMileage = CurrentMileage;
        state.ReadingDate = ReadingDate;
    }

    public bool IsValid()
    {
        return !string.IsNullOrWhiteSpace(VehicleName)
            && DurationMonths > 0
            && DurationMonths <= 120
            && double.IsFinite(AnnualMileage)
            && AnnualMileage > 0
            && double.IsFinite(MonthlyPayment)
            && MonthlyPayment >= 0
            && double.IsFinite(InitialMileage)
            && InitialMileage >= 0
            && double.IsFinite(CurrentMileage)
            && CurrentMileage >= InitialMileage
            && StartDate.Year <= 9989
            && ReadingDate >= StartDate
            && ReadingDate.Date <= DateTime.Today;
    }
}



