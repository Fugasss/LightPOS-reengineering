using LightPOS.Core.Abstractions;
using LightPOS.Infrastructure.Payments;
using Xunit;

namespace LightPOS.UnitTests.Infrastructure;

public sealed class SimulatedPaymentGatewayTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static CardPaymentRequest Request(string key) => new(5.69m, "EUR", key);

    [Theory]
    [InlineData(PaymentScenario.Approve, CardPaymentStatus.Approved)]
    [InlineData(PaymentScenario.Decline, CardPaymentStatus.Declined)]
    [InlineData(PaymentScenario.Timeout, CardPaymentStatus.Failed)]
    [InlineData(PaymentScenario.Error, CardPaymentStatus.Failed)]
    public async Task Scenario_DecidesTheResult(PaymentScenario scenario, CardPaymentStatus expected)
    {
        var gateway = new SimulatedPaymentGateway(new SimulatedTerminalOptions { Scenario = scenario });

        var result = await gateway.ChargeAsync(Request("key-1"), Ct);

        Assert.Equal(expected, result.Status);
        Assert.Equal(expected == CardPaymentStatus.Approved, result.Reference is not null);
        Assert.Contains(SimulatedPaymentGateway.MockNotice, result.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RepeatedKey_ReturnsTheFirstResult_EvenAfterTheScenarioChanged()
    {
        var options = new SimulatedTerminalOptions { Scenario = PaymentScenario.Approve };
        var gateway = new SimulatedPaymentGateway(options);
        var first = await gateway.ChargeAsync(Request("key-1"), Ct);

        options.Scenario = PaymentScenario.Decline;
        var repeated = await gateway.ChargeAsync(Request("key-1"), Ct);
        var other = await gateway.ChargeAsync(Request("key-2"), Ct);

        Assert.Same(first, repeated);
        Assert.Equal(CardPaymentStatus.Declined, other.Status);
    }

    [Fact]
    public async Task DefaultScenario_IsApprove()
    {
        Assert.Equal(CardPaymentStatus.Approved, (await new SimulatedPaymentGateway(new SimulatedTerminalOptions()).ChargeAsync(Request("k"), Ct)).Status);
    }
}
