namespace MyLeasingTracker.Mobile.Services;

public sealed record MileageEntry(
    Guid Id,
    DateTime Date,
    double Mileage);
