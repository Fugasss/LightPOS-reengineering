using System.Collections.Concurrent;
using LightPOS.Core.Abstractions;

namespace LightPOS.Infrastructure.Payments;

/// <summary>What the mock terminal answers.</summary>
public enum PaymentScenario
{
    Approve,
    Decline,
    Timeout,
    Error,
}

/// <summary>Settings of the in-process terminal; the scenario can be changed while running.</summary>
public sealed class SimulatedTerminalOptions
{
    public PaymentScenario Scenario { get; set; } = PaymentScenario.Approve;
}

/// <summary>
/// MOCK: an in-process card terminal for demonstrations and tests. No real payment happens. The
/// result is chosen by <see cref="SimulatedTerminalOptions.Scenario"/>; a repeated idempotency key
/// returns the first result, so a retry can never charge twice.
/// </summary>
public sealed class SimulatedPaymentGateway(SimulatedTerminalOptions options) : IPaymentGateway
{
    public const string MockNotice = "MOCK TERMINAL - no real payment";

    private readonly ConcurrentDictionary<string, CardPaymentResult> _results = new(StringComparer.Ordinal);

    public Task<CardPaymentResult> ChargeAsync(CardPaymentRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.IdempotencyKey);
        cancellationToken.ThrowIfCancellationRequested();
        var result = _results.GetOrAdd(request.IdempotencyKey, key => options.Scenario switch
        {
            PaymentScenario.Approve => new CardPaymentResult(CardPaymentStatus.Approved, $"SIM-{key[..Math.Min(12, key.Length)]}", $"Approved. {MockNotice}"),
            PaymentScenario.Decline => new CardPaymentResult(CardPaymentStatus.Declined, null, $"The card was declined. {MockNotice}"),
            PaymentScenario.Timeout => new CardPaymentResult(CardPaymentStatus.Failed, null, $"The terminal did not answer; nothing was charged. {MockNotice}"),
            _ => new CardPaymentResult(CardPaymentStatus.Failed, null, $"The terminal reported an error; nothing was charged. {MockNotice}"),
        });
        return Task.FromResult(result);
    }
}
