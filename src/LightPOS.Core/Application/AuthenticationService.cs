using LightPOS.Core.Abstractions;
using LightPOS.Core.Domain;

namespace LightPOS.Core.Application;

/// <summary>Signs users in and out and confirms passwords. Every attempt is audited.</summary>
public sealed class AuthenticationService(
    IUserRepository users,
    IPasswordHasher hasher,
    ICurrentUser currentUser,
    AuditWriter audit,
    IUnitOfWork unitOfWork)
{
    private static readonly ServiceError InvalidCredentials =
        new(ErrorCode.InvalidCredentials, "The user name or the password is wrong.");

    public async Task<Result<User>> SignInAsync(string userName, string password, CancellationToken cancellationToken = default)
    {
        var user = string.IsNullOrWhiteSpace(userName)
            ? null
            : await users.FindByNameAsync(userName, cancellationToken).ConfigureAwait(false);
        var verification = user is { IsActive: true }
            ? hasher.Verify(password ?? string.Empty, user.PasswordHash)
            : PasswordVerification.Failed;

        if (user is null || verification == PasswordVerification.Failed)
        {
            // The same answer whether the user exists or not, so that names cannot be probed.
            await audit.WriteAsync(user?.Id, AuditAction.LoginFailed, userName?.Trim() ?? string.Empty, cancellationToken).ConfigureAwait(false);
            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return Result.Failure<User>(InvalidCredentials);
        }

        if (verification == PasswordVerification.SucceededNeedsRehash)
        {
            user = user.WithPasswordHash(hasher.Hash(password!));
            await users.UpdateAsync(user, cancellationToken).ConfigureAwait(false);
        }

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

    /// <summary>Checks the password of a given active user without signing in, for a confirmation prompt.</summary>
    public async Task<Result> ConfirmPasswordAsync(int userId, string password, CancellationToken cancellationToken = default)
    {
        var user = await users.FindByIdAsync(userId, cancellationToken).ConfigureAwait(false);
        if (user is not { IsActive: true } || hasher.Verify(password ?? string.Empty, user.PasswordHash) == PasswordVerification.Failed)
        {
            await audit.WriteAsync(user?.Id, AuditAction.LoginFailed, user?.UserName ?? string.Empty, cancellationToken).ConfigureAwait(false);
            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return Result.Failure(InvalidCredentials.Code, InvalidCredentials.Message);
        }

        return Result.Success();
    }
}
