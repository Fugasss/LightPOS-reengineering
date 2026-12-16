using LightPOS.Core.Abstractions;
using LightPOS.Core.Application;
using LightPOS.Core.Domain;
using LightPOS.Data;
using Microsoft.Extensions.DependencyInjection;

namespace LightPOS.IntegrationTests;

internal sealed class TestClock : IClock
{
    public DateTimeOffset UtcNow { get; set; } = new(2026, 12, 16, 9, 0, 0, TimeSpan.Zero);
}

internal sealed class TestCurrentUser : ICurrentUser
{
    public int? UserId { get; private set; }

    public void SignIn(User user) => UserId = user.Id;

    public void SignOut() => UserId = null;
}

/// <summary>Deterministic password hashing for tests; the real hasher is tested in the unit tests.</summary>
internal sealed class TestHasher : IPasswordHasher
{
    public string Hash(string password) => "test:" + password;

    public PasswordVerification Verify(string password, string storedHash) =>
        storedHash == "test:" + password ? PasswordVerification.Succeeded : PasswordVerification.Failed;
}

internal sealed class ApprovingGateway : IPaymentGateway
{
    public Task<CardPaymentResult> ChargeAsync(CardPaymentRequest request, CancellationToken cancellationToken = default) =>
        Task.FromResult(new CardPaymentResult(CardPaymentStatus.Approved, "txn-" + request.IdempotencyKey[..8], "Approved"));
}

internal sealed class NoReceipts : IReceiptPrinter
{
    public Task PrintAsync(LightPOS.Core.Sales.Sale sale, CancellationToken cancellationToken = default) => Task.CompletedTask;
}

/// <summary>The Core services on the real data layer, one DI scope per operation like the application.</summary>
internal static class AppHarness
{
    public static ServiceProvider Build(TestDatabase db, TestCurrentUser currentUser, TestClock? clock = null, IPaymentGateway? gateway = null, IPasswordHasher? hasher = null)
        => Build(db.Path, currentUser, clock, gateway, hasher);

    public static ServiceProvider Build(string databasePath, TestCurrentUser currentUser, TestClock? clock = null, IPaymentGateway? gateway = null, IPasswordHasher? hasher = null)
    {
        var services = new ServiceCollection();
        services.AddLightPosData(databasePath);
        services.AddSingleton<IClock>(clock ?? new TestClock());
        services.AddSingleton<ICurrentUser>(currentUser);
        services.AddSingleton(hasher ?? new TestHasher());
        services.AddSingleton(gateway ?? new ApprovingGateway());
        services.AddSingleton<IReceiptPrinter, NoReceipts>();
        services.AddSingleton(new SalesOptions("EUR"));
        services.AddScoped<Authorizer>();
        services.AddScoped<AuditWriter>();
        services.AddSingleton(new SignInThrottleOptions());
        services.AddScoped<AuthenticationService>();
        services.AddScoped<UserService>();
        services.AddScoped<CatalogService>();
        services.AddScoped<SaleService>();
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }

    public static async Task<T> InScopeAsync<TService, T>(this ServiceProvider provider, Func<TService, Task<T>> action)
        where TService : notnull
    {
        await using var scope = provider.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<TService>());
    }
}
