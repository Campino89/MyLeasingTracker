namespace MyLeasingTracker.Services.Leasing;

public sealed record LeaseSettlementResult(
    decimal DifferenceKm,
    decimal ChargeableKm,
    decimal RefundableKm,
    decimal AdditionalCost,
    decimal Refund)
{
    public decimal NetCost => AdditionalCost - Refund;
}

public static class LeaseSettlementCalculator
{
    public static LeaseSettlementResult Calculate(
        decimal contractedKm, decimal actualKm,
        decimal toleranceKm = 2500m,
        decimal extraKmPrice = 0.39m,
        decimal refundKmPrice = 0.20m,
        decimal maxRefundableKm = 10000m)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(contractedKm);
        ArgumentOutOfRangeException.ThrowIfNegative(actualKm);
        ArgumentOutOfRangeException.ThrowIfNegative(toleranceKm);
        ArgumentOutOfRangeException.ThrowIfNegative(extraKmPrice);
        ArgumentOutOfRangeException.ThrowIfNegative(refundKmPrice);
        ArgumentOutOfRangeException.ThrowIfNegative(maxRefundableKm);

        var difference = actualKm - contractedKm;
        var chargeable = Math.Max(0m, difference - toleranceKm);
        var refundable = Math.Min(maxRefundableKm, Math.Max(0m, -difference - toleranceKm));
        return new LeaseSettlementResult(difference, chargeable, refundable,
            decimal.Round(chargeable * extraKmPrice, 2, MidpointRounding.AwayFromZero),
            decimal.Round(refundable * refundKmPrice, 2, MidpointRounding.AwayFromZero));
    }
}
