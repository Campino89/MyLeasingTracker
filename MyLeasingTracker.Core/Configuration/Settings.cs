
using MyLeasingTracker.Models;

namespace MyLeasingTracker.Configuration;

public class Settings
{
    public string Start { get; set; } = "2026-03-24";

    public int Months { get; set; } = 48;

    public double Annual { get; set; } = 15000;

    public decimal ToleranceKm { get; set; } = 2500m;
    public decimal RefundKmPrice { get; set; } = 0.20m;
    public decimal MaxRefundableKm { get; set; } = 10000m;

    public double Initial { get; set; }

    public string ClientId { get; set; } = string.Empty;

    public string VehicleId { get; set; } = string.Empty;

    public List<Reading> History { get; set; } = new();

    public DateTimeOffset? LastSuccessfulRefreshUtc { get; set; }

    public int? LastBatteryLevel { get; set; }
}
