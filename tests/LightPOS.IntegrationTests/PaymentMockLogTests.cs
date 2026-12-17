using System.Collections.Concurrent;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace LightPOS.IntegrationTests;

/// <summary>
/// Whoever reads the terminal's log must see that no real payment happened, so every message the
/// mock writes about a payment says MOCK. Runs in process only: the log of a container is not
/// visible to the test.
/// </summary>
public sealed class PaymentMockLogTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task EveryPaymentLogMessage_SaysMock()
    {
        var sink = new CapturingLoggerProvider();
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddSingleton<ILoggerProvider>(sink)));
        var client = factory.CreateClient();
        var payments = new Uri("/payments", UriKind.Relative);
        var key = Guid.NewGuid().ToString("N");

        await client.PostAsJsonAsync(payments, new { amount = 5.69m, currency = "EUR", idempotencyKey = key }, Ct);
        await client.PostAsJsonAsync(payments, new { amount = 5.69m, currency = "EUR", idempotencyKey = key }, Ct);
        await client.PostAsJsonAsync(payments, new { amount = 9.99m, currency = "EUR", idempotencyKey = key }, Ct);

        var messages = sink.Messages.Where(m => m.Category.StartsWith("LightPOS.PaymentMock", StringComparison.Ordinal)).ToList();
        Assert.Equal(3, messages.Count);
        Assert.All(messages, m => Assert.StartsWith("MOCK", m.Text, StringComparison.Ordinal));
    }

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        public ConcurrentQueue<(string Category, string Text)> Messages { get; } = new();

        public ILogger CreateLogger(string categoryName) => new CapturingLogger(categoryName, Messages);

        public void Dispose()
        {
        }

        private sealed class CapturingLogger(string category, ConcurrentQueue<(string, string)> messages) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                ArgumentNullException.ThrowIfNull(formatter);
                messages.Enqueue((category, formatter(state, exception)));
            }
        }
    }
}
