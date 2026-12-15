namespace LightPOS.Core.Domain;

/// <summary>
/// A person who works with the application. Users are deactivated, never deleted, so that their
/// sales and audit records remain.
/// </summary>
public sealed class User
{
    public User(int id, string userName, string passwordHash, Permissions permissions, bool isActive = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);
        Id = id;
        UserName = userName.Trim();
        PasswordHash = passwordHash;
        Permissions = permissions;
        IsActive = isActive;
    }

    public int Id { get; }

    public string UserName { get; private set; }

    /// <summary>Encoded hash produced by <c>IPasswordHasher</c>; never the password itself.</summary>
    public string PasswordHash { get; private set; }

    public Permissions Permissions { get; private set; }

    public bool IsActive { get; private set; }

    /// <summary>An active user with every user-management permission.</summary>
    public bool IsAdministrator => IsActive && Has(Permissions.ManageUsers);

    /// <summary>True when the user is active and has every flag of <paramref name="permission"/>.</summary>
    public bool Has(Permissions permission) => IsActive && (Permissions & permission) == permission;

    public User WithId(int id) => new(id, UserName, PasswordHash, Permissions, IsActive);

    internal void Rename(string userName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);
        UserName = userName.Trim();
    }

    internal void SetPermissions(Permissions permissions) => Permissions = permissions;

    internal void SetPasswordHash(string passwordHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);
        PasswordHash = passwordHash;
    }

    internal void Deactivate() => IsActive = false;
}
