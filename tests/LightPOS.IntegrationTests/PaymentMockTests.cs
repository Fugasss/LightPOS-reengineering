using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LightPOS.Core.Abstractions;
using LightPOS.Infrastructure.Payments;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace LightPOS.IntegrationTests;

/// <summary>The mock terminal in memory, answering slowly in the timeout scenario.</summary>
public sealed class PaymentMockFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.UseSetting("Mock:TimeoutDelaySeconds", "3");
    }
}

public sealed class PaymentMockTests(PaymentMockFactory factory) : IClassFixture<PaymentMockFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string NewKey() => Guid.NewGuid().ToString("N");

    private HttpPaymentGateway Gateway(PaymentScenario scenario, TimeSpan? timeout = null) =>
        new(factory.CreateClient(), new HttpPaymentGatewayOptions
        {
            BaseAddress = factory.Server.BaseAddress,
            Scenario = scenario,
            Timeout = timeout ?? TimeSpan.FromSeconds(10),
        });

    [Fact]
    public async Task Health_IsOk()
    {
        var response = await factory.CreateClient().GetAsync(new Uri("/health", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task OpenApiDocument_DescribesThePaymentEndpoints()
    {
        var document = await factory.CreateClient().GetStringAsync(new Uri("/openapi/v1.json", UriKind.Relative), Ct);

        Assert.Contains("/payments", document, StringComparison.Ordinal);
        Assert.Contains("/payments/{id}", document, StringComparison.Ordinal);
        Assert.Contains("/health", document, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Approve_ReturnsAReference()
    {
        var result = await Gateway(PaymentScenario.Approve).ChargeAsync(new CardPaymentRequest(5.69m, "EUR", NewKey()), Ct);

        Assert.Equal(CardPaymentStatus.Approved, result.Status);
        Assert.StartsWith("MOCK-", result.Reference, StringComparison.Ordinal);
        Assert.Contains("MOCK TERMINAL - no real payment", result.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Decline_IsDeclinedWithoutReference()
    {
        var result = await Gateway(PaymentScenario.Decline).ChargeAsync(new CardPaymentRequest(5.69m, "EUR", NewKey()), Ct);

        Assert.Equal((CardPaymentStatus.Declined, (string?)null), (result.Status, result.Reference));
    }

    [Fact]
    public async Task Error_IsAFailureNotAnException()
    {
        var result = await Gateway(PaymentScenario.Error).ChargeAsync(new CardPaymentRequest(5.69m, "EUR", NewKey()), Ct);

        Assert.Equal(CardPaymentStatus.Failed, result.Status);
        Assert.Contains("nothing was charged", result.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Timeout_IsResolvedByAStatusQuery_WithoutASecondCharge()
    {
        var key = NewKey();
        var client = factory.CreateClient();

        var result = await Gateway(PaymentScenario.Timeout, TimeSpan.FromMilliseconds(300)).ChargeAsync(new CardPaymentRequest(5.69m, "EUR", key), Ct);

        // The mock charged the card but answered too late; the status query finds the charge.
        Assert.Equal(CardPaymentStatus.Approved, result.Status);
        var stored = await client.GetFromJsonAsync<JsonElement>(new Uri($"/payments/{key}", UriKind.Relative), Ct);
        Assert.Equal(result.Reference, stored.GetProperty("reference").GetString());
    }

    [Fact]
    public async Task RepeatedKey_ReturnsTheFirstResult()
    {
        var key = NewKey();
        var first = await Gateway(PaymentScenario.Approve).ChargeAsync(new CardPaymentRequest(5.69m, "EUR", key), Ct);

        var repeated = await Gateway(PaymentScenario.Decline).ChargeAsync(new CardPaymentRequest(5.69m, "EUR", key), Ct);

        Assert.Equal(CardPaymentStatus.Approved, repeated.Status);
        Assert.Equal(first.Reference, repeated.Reference);
    }

    [Fact]
    public async Task RepeatedKey_ForAnotherAmount_IsAConflict()
    {
        var key = NewKey();
        var client = factory.CreateClient();
        await client.PostAsJsonAsync(new Uri("/payments", UriKind.Relative), new { amount = 5.69m, currency = "EUR", idempotencyKey = key }, Ct);

        var response = await client.PostAsJsonAsync(new Uri("/payments", UriKind.Relative), new { amount = 9.99m, currency = "EUR", idempotencyKey = key }, Ct);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Theory]
    [InlineData(0, "EUR", true)]
    [InlineData(1.555, "EUR", true)]
    [InlineData(1, "EURO", true)]
    [InlineData(1, "EUR", false)]
    public async Task InvalidRequest_IsRejected(decimal amount, string currency, bool validKey)
    {
        var key = validKey ? NewKey() : "short";

        var response = await factory.CreateClient().PostAsJsonAsync(new Uri("/payments", UriKind.Relative), new { amount, currency, idempotencyKey = key }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task UnknownPayment_IsNotFound()
    {
        var response = await factory.CreateClient().GetAsync(new Uri($"/payments/{NewKey()}", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task UnreachableTerminal_IsAFailureAndTellsToCheckTheTerminal()
    {
        using var http = new HttpClient();
        var gateway = new HttpPaymentGateway(http, new HttpPaymentGatewayOptions
        {
            // Nothing listens on port 9 (discard) on the test machines.
            BaseAddress = new Uri("http://127.0.0.1:9/"),
            Timeout = TimeSpan.FromSeconds(2),
            StatusAttempts = 1,
        });

        var result = await gateway.ChargeAsync(new CardPaymentRequest(1m, "EUR", NewKey()), Ct);

        Assert.Equal(CardPaymentStatus.Failed, result.Status);
        Assert.Contains("Check the terminal", result.Message, StringComparison.Ordinal);
    }
}
