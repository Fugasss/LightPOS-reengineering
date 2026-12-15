namespace LightPOS.Data;

/// <summary>Conversions between domain values and their stored integer form (ADR 004).</summary>
internal static class Units
{
    public static long ToCents(decimal amount)
    {
        var cents = amount * 100m;
        if (cents != decimal.Truncate(cents))
            throw new ArgumentException($"{amount} has more than two decimals and cannot be stored as cents.", nameof(amount));
        return checked((long)cents);
    }

    public static decimal FromCents(long cents) => cents / 100m;

    public static int ToBasisPoints(decimal rate)
    {
        var points = rate * 10_000m;
        if (points != decimal.Truncate(points))
            throw new ArgumentException($"{rate} has more than four decimals and cannot be stored as basis points.", nameof(rate));
        return checked((int)points);
    }

    public static decimal FromBasisPoints(int points) => points / 10_000m;

    public static long ToUnixMs(DateTimeOffset time) => time.ToUniversalTime().ToUnixTimeMilliseconds();

    public static DateTimeOffset FromUnixMs(long ms) => DateTimeOffset.FromUnixTimeMilliseconds(ms);
}
