namespace LightPOS.Core.Sales;

public enum PaymentMethod
{
    Cash,
    Card,
}

/// <summary>How a sale was paid.</summary>
/// <param name="Amount">The sale total that was paid.</param>
/// <param name="Received">What the customer handed over; equal to the amount for a card.</param>
/// <param name="Change">Received minus amount.</param>
/// <param name="Reference">The card terminal's transaction reference; none for cash.</param>
public sealed record Payment(PaymentMethod Method, decimal Amount, decimal Received, decimal Change, string? Reference)
{
    /// <summary>A cash payment. The received amount must be at least the total.</summary>
    public static Payment Cash(decimal total, decimal received)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(total);
        if (received < total)
            throw new ArgumentOutOfRangeException(nameof(received), received, "The cash received is less than the total.");
        return new Payment(PaymentMethod.Cash, total, received, received - total, null);
    }

    public static Payment Card(decimal amount, string reference)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        ArgumentException.ThrowIfNullOrWhiteSpace(reference);
        return new Payment(PaymentMethod.Card, amount, amount, 0m, reference);
    }
}
