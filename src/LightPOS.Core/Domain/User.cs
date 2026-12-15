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

    public string UserName { get; }

    /// <summary>Encoded hash produced by <c>IPasswordHasher</c>; never the password itself.</summary>
    public string PasswordHash { get; }

    public Permissions Permissions { get; }

    public bool IsActive { get; }

    /// <summary>An active user with every user-management permission.</summary>
    public bool IsAdministrator => IsActive && Has(Permissions.ManageUsers);

    /// <summary>True when the user is active and has every flag of <paramref name="permission"/>.</summary>
    public bool Has(Permissions permission) => IsActive && (Permissions & permission) == permission;

    public User WithId(int id) => new(id, UserName, PasswordHash, Permissions, IsActive);

    public User WithUserName(string userName) => new(Id, userName, PasswordHash, Permissions, IsActive);

    public User WithPermissions(Permissions permissions) => new(Id, UserName, PasswordHash, permissions, IsActive);

    public User WithPasswordHash(string passwordHash) => new(Id, UserName, passwordHash, Permissions, IsActive);

    public User Deactivated() => new(Id, UserName, PasswordHash, Permissions, isActive: false);
}
