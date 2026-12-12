using System;
using System.Collections.Generic;
using System.Linq;
using MyLeasingTracker.Models;

namespace MyLeasingTracker.Services.Leasing;
public static class MileageChartCalculator
{
    public static IReadOnlyList<MileageChartPoint> Calculate(DateTime start, int months, double annual, double initial, IEnumerable<Reading> readings)
    {
        ArgumentNullException.ThrowIfNull(readings);
        if (!double.IsFinite(annual) || !double.IsFinite(initial)) throw new ArgumentException("Ungültige Vertragsdaten.");
        Lease.Calculate(start, months, annual, initial, initial, start);
        return readings.Where(r => r.Date.Date >= start.Date && double.IsFinite(r.Km) && r.Km >= initial)
            .OrderBy(r => r.Date)
            .Select(r => new MileageChartPoint(r.Date.Date, r.Km - initial,
                Lease.Calculate(start, months, annual, initial, r.Km, r.Date).Target)).ToArray();
    }
}
