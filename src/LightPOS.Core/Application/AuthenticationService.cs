using System.Globalization;
using LightPOS.Core.Abstractions;
using LightPOS.Core.Domain;

namespace LightPOS.Core.Application;

/// <summary>
/// Signs users in and out and confirms passwords. Every attempt is audited, and repeated failures
/// for a user name make further attempts wait (S5).
/// </summary>
public sealed class AuthenticationService(
    IUserRepository users,
    IPasswordHasher hasher,
    ICurrentUser currentUser,
    AuditWriter audit,
    IUnitOfWork unitOfWork,
    ISignInAttemptRepository attempts,
    IClock clock,
    SignInThrottleOptions throttle)
{
    private static readonly ServiceError InvalidCredentials =
        new(ErrorCode.InvalidCredentials, "The user name or the password is wrong.");

    public async Task<Result<User>> SignInAsync(string userName, string password, CancellationToken cancellationToken = default)
    {
        var key = SignInAttempts.KeyOf(userName);
        var blocked = await RefuseIfBlockedAsync(key, userName?.Trim() ?? string.Empty, cancellationToken).ConfigureAwait(false);
        if (blocked is not null) return Result.Failure<User>(blocked);

        var user = key.Length == 0
            ? null
            : await users.FindByNameAsync(userName!, cancellationToken).ConfigureAwait(false);
        var verification = user is { IsActive: true }
            ? hasher.Verify(password ?? string.Empty, user.PasswordHash)
            : PasswordVerification.Failed;

        if (user is null || verification == PasswordVerification.Failed)
        {
            // The same answer whether the user exists or not, so that names cannot be probed.
            await RecordFailureAsync(key, user?.Id, userName?.Trim() ?? string.Empty, cancellationToken).ConfigureAwait(false);
            return Result.Failure<User>(InvalidCredentials);
        }

        if (verification == PasswordVerification.SucceededNeedsRehash)
        {
            user = user.WithPasswordHash(hasher.Hash(password!));
            await users.UpdateAsync(user, cancellationToken).ConfigureAwait(false);
        }

        await attempts.RemoveAsync(key, cancellationToken).ConfigureAwait(false);
        await audit.WriteAsync(user.Id, AuditAction.Login, string.Empty, cancellationToken).ConfigureAwait(false);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        currentUser.SignIn(user);
        return Result.Success(user);
    }

    public async Task SignOutAsync(CancellationToken cancellationToken = default)
    {
        if (currentUser.UserId is not int id) return;
        await audit.WriteAsync(id, AuditAction.LogOut, string.Empty, cancellationToken).ConfigureAwait(false);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        currentUser.SignOut();
    }

    /// <summary>The signed-in user as stored now, or null; windows use it to hide what the services would refuse.</summary>
    public async Task<User?> GetSignedInUserAsync(CancellationToken cancellationToken = default)
    {
        if (currentUser.UserId is not int id) return null;
        var user = await users.FindByIdAsync(id, cancellationToken).ConfigureAwait(false);
        return user is { IsActive: true } ? user : null;
    }

    /// <summary>
    /// Checks the password of a given active user without signing in, for a confirmation prompt.
    /// It counts towards the same limit as signing in, so the prompt cannot be used to guess.
    /// </summary>
    public async Task<Result> ConfirmPasswordAsync(int userId, string password, CancellationToken cancellationToken = default)
    {
        var user = await users.FindByIdAsync(userId, cancellationToken).ConfigureAwait(false);
        if (user is not { IsActive: true })
        {
            await audit.WriteAsync(user?.Id, AuditAction.LoginFailed, user?.UserName ?? string.Empty, cancellationToken).ConfigureAwait(false);
            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return Result.Failure(InvalidCredentials.Code, InvalidCredentials.Message);
        }

        var key = SignInAttempts.KeyOf(user.UserName);
        var blocked = await RefuseIfBlockedAsync(key, user.UserName, cancellationToken).ConfigureAwait(false);
        if (blocked is not null) return Result.Failure(blocked.Code, blocked.Message);

        if (hasher.Verify(password ?? string.Empty, user.PasswordHash) == PasswordVerification.Failed)
        {
            await RecordFailureAsync(key, user.Id, user.UserName, cancellationToken).ConfigureAwait(false);
            return Result.Failure(InvalidCredentials.Code, InvalidCredentials.Message);
        }

        await attempts.RemoveAsync(key, cancellationToken).ConfigureAwait(false);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    // A blocked attempt is refused before the password is checked and does not extend the block,
    // so the wait stays predictable for the person who mistyped.
    private async Task<ServiceError?> RefuseIfBlockedAsync(string key, string shownName, CancellationToken cancellationToken)
    {
        if (key.Length == 0) return null;
        var state = await attempts.FindAsync(key, cancellationToken).ConfigureAwait(false);
        var now = clock.UtcNow;
        if (state?.BlockedUntilUtc is not { } until || until <= now) return null;

        await audit.WriteAsync(null, AuditAction.LoginBlocked, shownName, cancellationToken).ConfigureAwait(false);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        var seconds = (int)Math.Ceiling((until - now).TotalSeconds);
        return new ServiceError(
            ErrorCode.TooManyAttempts,
            string.Create(CultureInfo.InvariantCulture, $"Too many failed attempts. Try again in {seconds} s."));
    }

    private async Task RecordFailureAsync(string key, int? userId, string shownName, CancellationToken cancellationToken)
    {
        if (key.Length > 0)
        {
            var previous = await attempts.FindAsync(key, cancellationToken).ConfigureAwait(false);
            await attempts.SaveAsync(throttle.AfterFailure(previous, key, clock.UtcNow), cancellationToken).ConfigureAwait(false);
        }

        await audit.WriteAsync(userId, AuditAction.LoginFailed, shownName, cancellationToken).ConfigureAwait(false);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
