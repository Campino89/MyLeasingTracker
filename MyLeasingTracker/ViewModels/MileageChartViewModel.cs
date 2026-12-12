using System;
using System.Collections.Generic;
using System.ComponentModel;
using MyLeasingTracker.Models;
using MyLeasingTracker.Services.Leasing;

namespace MyLeasingTracker.ViewModels;
public sealed class MileageChartViewModel : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    public IReadOnlyList<MileageChartPoint> Points { get; private set; } = Array.Empty<MileageChartPoint>();
    public void Update(DateTime start, int months, double annual, double initial, IEnumerable<Reading> readings)
    {
        Points = MileageChartCalculator.Calculate(start, months, annual, initial, readings);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Points)));
    }
}
