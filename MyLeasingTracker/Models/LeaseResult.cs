namespace MyLeasingTracker.Models;

public record LeaseResult(
    double Target,
    double Remaining,
    double? Forecast,
    double? Monthly);
