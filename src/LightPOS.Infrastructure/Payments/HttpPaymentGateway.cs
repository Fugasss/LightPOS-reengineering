using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using LightPOS.Core.Abstractions;

namespace LightPOS.Infrastructure.Payments;

public sealed class HttpPaymentGatewayOptions
{
    /// <summary>Base address of LightPOS.PaymentMock, for example http://127.0.0.1:8080/.</summary>
    public Uri BaseAddress { get; set; } = new("http://127.0.0.1:8080/");

    /// <summary>How long one request may take before the gateway asks for the status instead.</summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>How often the status is asked for after a timeout.</summary>
    public int StatusAttempts { get; set; } = 3;

    /// <summary>MOCK: the scenario the mock terminal should play.</summary>
    public PaymentScenario Scenario { get; set; } = PaymentScenario.Approve;
}

/// <summary>
/// MOCK client for the HTTP terminal (LightPOS.PaymentMock). The idempotency key is the payment
/// id. After a timeout or a lost connection the gateway asks for the status of that id and never
/// posts the payment again, so a slow terminal cannot cause a second charge.
/// </summary>
public sealed class HttpPaymentGateway(HttpClient http, HttpPaymentGatewayOptions options) : IPaymentGateway
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public async Task<CardPaymentResult> ChargeAsync(CardPaymentRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var body = new { request.Amount, request.Currency, request.IdempotencyKey, Scenario = options.Scenario };
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(options.Timeout);
            using var response = await http.PostAsJsonAsync(new Uri(options.BaseAddress, "payments"), body, Json, timeout.Token).ConfigureAwait(false);
            return await ReadAsync(response, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return await QueryStatusAsync(request.IdempotencyKey, "The terminal did not answer in time", cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException e)
        {
            return await QueryStatusAsync(request.IdempotencyKey, $"The connection to the terminal failed ({e.Message})", cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<CardPaymentResult> QueryStatusAsync(string key, string reason, CancellationToken cancellationToken)
    {
        for (var attempt = 1; attempt <= Math.Max(1, options.StatusAttempts); attempt++)
        {
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeout.CancelAfter(options.Timeout);
                using var response = await http.GetAsync(new Uri(options.BaseAddress, $"payments/{Uri.EscapeDataString(key)}"), timeout.Token).ConfigureAwait(false);
                if (response.StatusCode == HttpStatusCode.NotFound)
                    return new CardPaymentResult(CardPaymentStatus.Failed, null, $"{reason}; the terminal has no record of the payment, so nothing was charged.");
                return await ReadAsync(response, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // Try again; the next attempt asks the same question, it never charges.
            }
            catch (HttpRequestException)
            {
                // Same as above.
            }
        }

        return new CardPaymentResult(CardPaymentStatus.Failed, null,
            $"{reason}, and its status could not be found out. Check the terminal before trying again.");
    }

    private static async Task<CardPaymentResult> ReadAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (!response.IsSuccessStatusCode)
        {
            var problem = await response.Content.ReadFromJsonAsync<Problem>(Json, cancellationToken).ConfigureAwait(false);
            return new CardPaymentResult(CardPaymentStatus.Failed, null, problem?.Title ?? $"The terminal answered {(int)response.StatusCode}.");
        }

        var payment = await response.Content.ReadFromJsonAsync<Payment>(Json, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidDataException("The terminal sent an empty answer.");
        var status = payment.Status switch
        {
            "approved" => CardPaymentStatus.Approved,
            "declined" => CardPaymentStatus.Declined,
            _ => CardPaymentStatus.Failed,
        };
        return new CardPaymentResult(status, payment.Reference, payment.Message);
    }

    private sealed record Payment(string Id, string Status, string? Reference, string Message);

    private sealed record Problem(string? Title);
}
