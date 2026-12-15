using LightPOS.Core.Abstractions;
using LightPOS.Core.Domain;

namespace LightPOS.Core.Application;

/// <summary>
/// Checks permissions for the services. The signed-in user is read again for every call, so that
/// a deactivated user or a removed permission takes effect at once.
/// </summary>
public sealed class Authorizer(ICurrentUser currentUser, IUserRepository users)
{
    /// <summary>Returns the signed-in user if active and holding <paramref name="permission"/>.</summary>
    public async Task<Result<User>> RequireAsync(Permissions permission, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not int id)
            return Result.Failure<User>(new ServiceError(ErrorCode.NotSignedIn, "Sign in first."));
        var user = await users.FindByIdAsync(id, cancellationToken).ConfigureAwait(false);
        if (user is null || !user.IsActive)
            return Result.Failure<User>(new ServiceError(ErrorCode.NotSignedIn, "The signed-in user is no longer active."));
        if (!user.Has(permission))
            return Result.Failure<User>(new ServiceError(ErrorCode.PermissionDenied, $"You do not have the permission {permission}."));
        return Result.Success(user);
    }
}

/// <summary>Writes audit records with the current UTC time.</summary>
public sealed class AuditWriter(IAuditLog log, IClock clock)
{
    public Task WriteAsync(int? userId, AuditAction action, string description, CancellationToken cancellationToken) =>
        log.AddAsync(new AuditEntry(clock.UtcNow, userId, action, description), cancellationToken);
}
