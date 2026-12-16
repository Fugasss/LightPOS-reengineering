using LightPOS.Core.Abstractions;
using LightPOS.Core.Domain;

namespace LightPOS.Core.Application;

/// <summary>
/// Creates, changes and deactivates users. Users are never deleted, so their sales and audit
/// records stay. The last active administrator cannot be deactivated or lose a user management
/// permission. Every change is audited (S6).
/// </summary>
public sealed class UserService(
    IUserRepository users,
    IPasswordHasher hasher,
    Authorizer authorizer,
    AuditWriter audit,
    IUnitOfWork unitOfWork)
{
    public const int MaxUserNameLength = 50;

    /// <summary>
    /// The OWASP Authentication Cheat Sheet calls passwords shorter than 15 characters weak when there
    /// is no second factor, which this application has not (docs/evidence/phase7/owasp-password-length.txt).
    /// </summary>
    public const int MinPasswordLength = 15;

    /// <summary>Long enough for passphrases (the same source asks for at least 64); bounds the hashing work.</summary>
    public const int MaxPasswordLength = 128;

    /// <summary>The users that can sign in; needed before anyone is signed in.</summary>
    public async Task<IReadOnlyList<User>> ListActiveUsersAsync(CancellationToken cancellationToken = default) =>
        (await users.ListAsync(cancellationToken).ConfigureAwait(false)).Where(u => u.IsActive).OrderBy(u => u.UserName, StringComparer.OrdinalIgnoreCase).ToList();

    /// <summary>All users, active or not, for user management.</summary>
    public async Task<Result<IReadOnlyList<User>>> ListUsersAsync(CancellationToken cancellationToken = default)
    {
        var actor = await authorizer.RequireAsync(Permissions.ModifyUser, cancellationToken).ConfigureAwait(false);
        if (!actor.IsSuccess) return Result.Failure<IReadOnlyList<User>>(actor.Error!);
        return Result.Success<IReadOnlyList<User>>((await users.ListAsync(cancellationToken).ConfigureAwait(false))
            .OrderBy(u => u.UserName, StringComparer.OrdinalIgnoreCase).ToList());
    }

    public async Task<bool> IsFirstRunAsync(CancellationToken cancellationToken = default) =>
        (await users.ListAsync(cancellationToken).ConfigureAwait(false)).Count == 0;

    /// <summary>Creates the first user with every permission. Only possible while there is no user at all.</summary>
    public async Task<Result<User>> CreateFirstAdministratorAsync(string userName, string password, CancellationToken cancellationToken = default)
    {
        if (!await IsFirstRunAsync(cancellationToken).ConfigureAwait(false))
            return Result.Failure<User>(new ServiceError(ErrorCode.PermissionDenied, "An administrator already exists."));
        var invalid = Validate(userName, password, passwordRequired: true);
        if (invalid is not null) return Result.Failure<User>(invalid);

        var created = await users.AddAsync(new User(0, userName, hasher.Hash(password), Permissions.All), cancellationToken).ConfigureAwait(false);
        await audit.WriteAsync(created.Id, AuditAction.CreateUser, created.UserName, cancellationToken).ConfigureAwait(false);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(created);
    }

    public async Task<Result<User>> CreateUserAsync(string userName, string password, Permissions permissions, CancellationToken cancellationToken = default)
    {
        var actor = await authorizer.RequireAsync(Permissions.CreateUser, cancellationToken).ConfigureAwait(false);
        if (!actor.IsSuccess) return Result.Failure<User>(actor.Error!);
        var invalid = CheckGrant(actor.Value, Permissions.None, permissions)
            ?? Validate(userName, password, passwordRequired: true)
            ?? await CheckNameIsFreeAsync(userName, exceptId: null, cancellationToken).ConfigureAwait(false);
        if (invalid is not null) return Result.Failure<User>(invalid);

        var created = await users.AddAsync(new User(0, userName, hasher.Hash(password), permissions), cancellationToken).ConfigureAwait(false);
        await audit.WriteAsync(actor.Value.Id, AuditAction.CreateUser, $"{created.UserName} ({permissions})", cancellationToken).ConfigureAwait(false);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(created);
    }

    /// <summary>Renames a user, sets the permissions and, if <paramref name="newPassword"/> is given, the password.</summary>
    public async Task<Result<User>> UpdateUserAsync(int userId, string userName, Permissions permissions, string? newPassword, CancellationToken cancellationToken = default)
    {
        var actor = await authorizer.RequireAsync(Permissions.ModifyUser, cancellationToken).ConfigureAwait(false);
        if (!actor.IsSuccess) return Result.Failure<User>(actor.Error!);
        var user = await users.FindByIdAsync(userId, cancellationToken).ConfigureAwait(false);
        if (user is null) return Result.Failure<User>(new ServiceError(ErrorCode.NotFound, "The user does not exist."));
        if (user.Id == actor.Value.Id && permissions != user.Permissions)
            return Result.Failure<User>(new ServiceError(ErrorCode.PermissionDenied, "You cannot change your own permissions."));
        var invalid = CheckGrant(actor.Value, user.Permissions, permissions)
            ?? Validate(userName, newPassword, passwordRequired: false)
            ?? await CheckNameIsFreeAsync(userName, userId, cancellationToken).ConfigureAwait(false);
        if (invalid is not null) return Result.Failure<User>(invalid);

        var changed = user.WithUserName(userName).WithPermissions(permissions);
        if (!string.IsNullOrEmpty(newPassword)) changed = changed.WithPasswordHash(hasher.Hash(newPassword));
        if (user.IsAdministrator && !changed.IsAdministrator && await IsLastAdministratorAsync(cancellationToken).ConfigureAwait(false))
            return Result.Failure<User>(new ServiceError(ErrorCode.LastAdministrator, "The last administrator must keep the user management permissions."));

        await users.UpdateAsync(changed, cancellationToken).ConfigureAwait(false);
        var passwordNote = string.IsNullOrEmpty(newPassword) ? string.Empty : ", password changed";
        await audit.WriteAsync(actor.Value.Id, AuditAction.ModifyUser, $"{user.UserName} -> {changed.UserName} ({permissions}{passwordNote})", cancellationToken).ConfigureAwait(false);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(changed);
    }

    public async Task<Result> DeactivateUserAsync(int userId, CancellationToken cancellationToken = default)
    {
        var actor = await authorizer.RequireAsync(Permissions.RemoveUser, cancellationToken).ConfigureAwait(false);
        if (!actor.IsSuccess) return actor;
        if (actor.Value.Id == userId)
            return Result.Failure(ErrorCode.Validation, "You cannot deactivate yourself.");
        var user = await users.FindByIdAsync(userId, cancellationToken).ConfigureAwait(false);
        if (user is null) return Result.Failure(ErrorCode.NotFound, "The user does not exist.");
        if (!user.IsActive) return Result.Success();
        if (user.IsAdministrator && await IsLastAdministratorAsync(cancellationToken).ConfigureAwait(false))
            return Result.Failure(ErrorCode.LastAdministrator, "The last administrator cannot be deactivated.");

        await users.UpdateAsync(user.Deactivated(), cancellationToken).ConfigureAwait(false);
        await audit.WriteAsync(actor.Value.Id, AuditAction.DeactivateUser, user.UserName, cancellationToken).ConfigureAwait(false);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    // A user may only hand out permissions they hold themselves; otherwise CreateUser or ModifyUser
    // alone would be enough to make an accomplice, or oneself, an administrator. Permissions the
    // target already has may stay, so that renaming a user needs no more than ModifyUser.
    private static ServiceError? CheckGrant(User actor, Permissions current, Permissions requested)
    {
        var added = requested & ~current;
        var lacking = added & ~actor.Permissions;
        return lacking == Permissions.None
            ? null
            : new ServiceError(ErrorCode.PermissionDenied, $"You cannot grant permissions you do not have: {lacking}.");
    }

    private static ServiceError? Validate(string userName, string? password, bool passwordRequired)
    {
        if (string.IsNullOrWhiteSpace(userName))
            return new ServiceError(ErrorCode.Validation, "Enter a user name.");
        if (userName.Trim().Length > MaxUserNameLength)
            return new ServiceError(ErrorCode.Validation, $"A user name has at most {MaxUserNameLength} characters.");
        if (passwordRequired && string.IsNullOrEmpty(password))
            return new ServiceError(ErrorCode.Validation, "Enter a password.");
        if (!string.IsNullOrEmpty(password) && password.Length < MinPasswordLength)
            return new ServiceError(ErrorCode.PasswordTooShort, $"A password has at least {MinPasswordLength} characters.");
        if (!string.IsNullOrEmpty(password) && password.Length > MaxPasswordLength)
            return new ServiceError(ErrorCode.Validation, $"A password has at most {MaxPasswordLength} characters.");
        return null;
    }

    private async Task<ServiceError?> CheckNameIsFreeAsync(string userName, int? exceptId, CancellationToken cancellationToken)
    {
        var existing = await users.FindByNameAsync(userName, cancellationToken).ConfigureAwait(false);
        return existing is not null && existing.Id != exceptId
            ? new ServiceError(ErrorCode.DuplicateUserName, "Another user already has this name.")
            : null;
    }

    private async Task<bool> IsLastAdministratorAsync(CancellationToken cancellationToken) =>
        (await users.ListAsync(cancellationToken).ConfigureAwait(false)).Count(u => u.IsAdministrator) <= 1;
}
