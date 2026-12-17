using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json.Serialization;
using LightPOS.PaymentMock;

// The container image has no shell and no curl, so its health check runs this program again:
// "healthcheck" asks the running server for /health and returns 0 when it answers 200.
if (args is ["healthcheck", ..])
{
    var port = Environment.GetEnvironmentVariable("ASPNETCORE_HTTP_PORTS")?.Split(';', ',')[0] ?? "8080";
    using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try
    {
        using var response = await probe.GetAsync(new Uri($"http://127.0.0.1:{port}/health")).ConfigureAwait(false);
        return response.IsSuccessStatusCode ? 0 : 1;
    }
    catch (HttpRequestException)
    {
        return 1;
    }
    catch (TaskCanceledException)
    {
        return 1;
    }
}

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddSingleton<PaymentStore>();
builder.Services.Configure<MockOptions>(builder.Configuration.GetSection(MockOptions.Section));
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter(System.Text.Json.JsonNamingPolicy.CamelCase)));

var app = builder.Build();
app.MapOpenApi();
app.MapGet("/health", () => Results.Ok(new { status = "healthy", mock = true }))
    .WithSummary("Liveness check for the container health check.");
app.MapPost("/payments", PaymentEndpoints.CreateAsync)
    .WithSummary("Charge an amount. MOCK: no real payment; the result follows the scenario.");
app.MapGet("/payments/{id}", PaymentEndpoints.Get)
    .WithSummary("The payment with this id, which is the idempotency key of its request.");
await app.RunAsync().ConfigureAwait(false);
return 0;

public partial class Program;

namespace LightPOS.PaymentMock
{
    public sealed class MockOptions
    {
        public const string Section = "Mock";

        /// <summary>How long the timeout scenario holds back its answer.</summary>
        public double TimeoutDelaySeconds { get; set; } = 30;
    }

    [JsonConverter(typeof(JsonStringEnumConverter<Scenario>))]
    public enum Scenario
    {
        Approve,
        Decline,
        Timeout,
        Error,
    }

    public enum PaymentStatus
    {
        Approved,
        Declined,
        Failed,
    }

    /// <param name="Scenario">Chooses the mock's answer; approve when missing.</param>
    public sealed record PaymentRequest(decimal Amount, string Currency, string IdempotencyKey, Scenario? Scenario);

    /// <param name="Id">The idempotency key of the request.</param>
    public sealed record Payment(string Id, PaymentStatus Status, decimal Amount, string Currency, string? Reference, string Message, bool Mock = true);

    internal sealed class PaymentStore
    {
        public ConcurrentDictionary<string, (PaymentRequest Request, Payment Payment)> Payments { get; } = new(StringComparer.Ordinal);
    }

    internal static partial class PaymentEndpoints
    {
        public const string MockNotice = "MOCK TERMINAL - no real payment";

        public static async Task<IResult> CreateAsync(PaymentRequest request, PaymentStore store,
            Microsoft.Extensions.Options.IOptions<MockOptions> options, ILogger<PaymentStore> logger, CancellationToken cancellationToken)
        {
            var problems = Validate(request);
            if (problems.Count > 0) return Results.ValidationProblem(problems);

            var scenario = request.Scenario ?? Scenario.Approve;
            var created = false;
            var entry = store.Payments.GetOrAdd(request.IdempotencyKey, key =>
            {
                created = true;
                return (request, Decide(key, request, scenario));
            });

            if (!created)
            {
                if (entry.Request.Amount != request.Amount || !string.Equals(entry.Request.Currency, request.Currency, StringComparison.OrdinalIgnoreCase))
                {
                    LogConflict(logger, request.IdempotencyKey);
                    return Results.Problem(statusCode: StatusCodes.Status409Conflict, title: "The idempotency key was used for another amount or currency.");
                }

                LogRepeated(logger, request.IdempotencyKey, entry.Payment.Status);
                return Results.Ok(entry.Payment);
            }

            LogCharged(logger, request.IdempotencyKey, entry.Payment.Status, request.Amount, request.Currency, scenario);
            switch (scenario)
            {
                case Scenario.Timeout:
                    // The charge is recorded; only the answer is late, as when a terminal's reply is lost.
                    await Task.Delay(TimeSpan.FromSeconds(options.Value.TimeoutDelaySeconds), cancellationToken).ConfigureAwait(false);
                    break;
                case Scenario.Error:
                    return Results.Problem(statusCode: StatusCodes.Status500InternalServerError, title: entry.Payment.Message);
            }

            return Results.Created($"/payments/{Uri.EscapeDataString(entry.Payment.Id)}", entry.Payment);
        }

        public static IResult Get(string id, PaymentStore store) =>
            store.Payments.TryGetValue(id, out var entry) ? Results.Ok(entry.Payment) : Results.NotFound();

        private static Payment Decide(string key, PaymentRequest request, Scenario scenario) => scenario switch
        {
            Scenario.Approve or Scenario.Timeout => new Payment(key, PaymentStatus.Approved, request.Amount, request.Currency.ToUpperInvariant(),
                "MOCK-" + key[..Math.Min(12, key.Length)], $"Approved. {MockNotice}"),
            Scenario.Decline => new Payment(key, PaymentStatus.Declined, request.Amount, request.Currency.ToUpperInvariant(), null, $"The card was declined. {MockNotice}"),
            _ => new Payment(key, PaymentStatus.Failed, request.Amount, request.Currency.ToUpperInvariant(), null, $"Terminal error; nothing was charged. {MockNotice}"),
        };

        private static Dictionary<string, string[]> Validate(PaymentRequest request)
        {
            var problems = new Dictionary<string, string[]>();
            if (request.Amount <= 0m || decimal.Round(request.Amount, 2) != request.Amount)
                problems["amount"] = ["The amount must be positive with at most two decimals."];
            if (request.Currency is not { Length: 3 } || !request.Currency.All(char.IsAsciiLetter))
                problems["currency"] = ["The currency is a three-letter code such as EUR."];
            if (request.IdempotencyKey is not { Length: >= 8 and <= 100 })
                problems["idempotencyKey"] = ["The idempotency key has 8 to 100 characters."];
            return problems;
        }

        // Logs carry the key, amount, currency, status and scenario only; there is no personal or card data.
        // Each message starts with MOCK so that nobody reading the log takes it for a real payment.
        [LoggerMessage(Level = LogLevel.Information, Message = "MOCK payment {Key}: {Status}, {Amount} {Currency}, scenario {Scenario}")]
        private static partial void LogCharged(ILogger logger, string key, PaymentStatus status, decimal amount, string currency, Scenario scenario);

        [LoggerMessage(Level = LogLevel.Information, Message = "MOCK payment {Key}: repeated request, answered with the stored status {Status}")]
        private static partial void LogRepeated(ILogger logger, string key, PaymentStatus status);

        [LoggerMessage(Level = LogLevel.Warning, Message = "MOCK payment {Key}: key reused for another amount or currency")]
        private static partial void LogConflict(ILogger logger, string key);
    }
}
