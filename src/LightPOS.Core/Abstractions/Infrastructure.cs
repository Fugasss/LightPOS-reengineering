using LightPOS.Core.Domain;
using LightPOS.Core.Sales;

namespace LightPOS.Core.Abstractions;

/// <summary>The current time; tests use a fixed one.</summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }
}

/// <summary>Who is signed in on this terminal. Replaces the static <c>GlobalStorage.CurrentUser</c>.</summary>
public interface ICurrentUser
{
    /// <summary>The signed-in user's id, or null.</summary>
    int? UserId { get; }

    void SignIn(User user);

    void SignOut();
}

public enum PasswordVerification
{
    Failed,
    Succeeded,

    /// <summary>The password is right, but the stored hash uses an old format and must be replaced.</summary>
    SucceededNeedsRehash,
}

public interface IPasswordHasher
{
    string Hash(string password);

    PasswordVerification Verify(string password, string storedHash);
}

public enum CardPaymentStatus
{
    Approved,
    Declined,
    Failed,
}

/// <param name="IdempotencyKey">Repeating a request with the same key returns the first result.</param>
public sealed record CardPaymentRequest(decimal Amount, string Currency, string IdempotencyKey);

/// <param name="Reference">The terminal's transaction reference when approved.</param>
public sealed record CardPaymentResult(CardPaymentStatus Status, string? Reference, string Message);

/// <summary>
/// A card terminal. Only mocks exist in this project; no card data passes through it.
/// </summary>
/// <remarks>
/// Implementations do not throw for terminal problems: a timeout, an unreachable terminal or an
/// error is a <see cref="CardPaymentStatus.Failed"/> result. A timeout is resolved by asking for the
/// status of the same idempotency key, never by charging again.
/// </remarks>
public interface IPaymentGateway
{
    Task<CardPaymentResult> ChargeAsync(CardPaymentRequest request, CancellationToken cancellationToken = default);
}

public interface IReceiptPrinter
{
    Task PrintAsync(Sale sale, CancellationToken cancellationToken = default);
}
