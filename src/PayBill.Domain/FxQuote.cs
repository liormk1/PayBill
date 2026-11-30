namespace PayBill.Domain;

public static class FxQuote
{
    public static long ChargeMinor(long sourceMinor, decimal rate, decimal margin, MidpointRounding rounding)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sourceMinor);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rate);
        ArgumentOutOfRangeException.ThrowIfNegative(margin);
        return checked((long)Math.Round(sourceMinor * rate * (1m + margin), 0, rounding));
    }
}
