using LightPOS.Core.Application;
using LightPOS.Core.Domain;
using LightPOS.UnitTests.Fakes;
using Xunit;

namespace LightPOS.UnitTests.Application;

public sealed class UserServiceTests
{
    private readonly ServiceFixture _f = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task FirstAdministrator_CanBeCreatedOnlyOnTheFirstRun()
    {
        Assert.True(await _f.Users.IsFirstRunAsync(Ct));

        var first = await _f.Users.CreateFirstAdministratorAsync("Admin", "correct-horse-1", Ct);
        var second = await _f.Users.CreateFirstAdministratorAsync("Other", "correct-horse-1", Ct);

        Assert.True(first.IsSuccess);
        Assert.Equal(Permissions.All, first.Value.Permissions);
        Assert.Equal("hash:correct-horse-1", first.Value.PasswordHash);
        Assert.Equal(ErrorCode.PermissionDenied, second.Error!.Code);
        Assert.Single(_f.Store.Users);
        Assert.Equal(AuditAction.CreateUser, Assert.Single(_f.Store.Audit).Action);
    }

    [Fact]
    public async Task CreateUser_WithThePermission_StoresAndAudits()
    {
        var admin = _f.SignInAs(Permissions.All);

        var result = await _f.Users.CreateUserAsync("Cashier", "correct-horse-1", Permissions.DoSale, Ct);

        Assert.True(result.IsSuccess);
        Assert.Contains(_f.Store.Users, u => u.UserName == "Cashier" && u.Permissions == Permissions.DoSale);
        var entry = Assert.Single(_f.Store.Audit);
        Assert.Equal((AuditAction.CreateUser, (int?)admin.Id), (entry.Action, entry.UserId));
        Assert.Contains("Cashier", entry.Description, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CreateUser_WithoutThePermission_IsRefused()
    {
        _f.SignInAs(Permissions.All & ~Permissions.CreateUser);

        var result = await _f.Users.CreateUserAsync("Cashier", "correct-horse-1", Permissions.DoSale, Ct);

        Assert.Equal(ErrorCode.PermissionDenied, result.Error!.Code);
        Assert.Single(_f.Store.Users);
        Assert.Empty(_f.Store.Audit);
    }

    [Fact]
    public async Task AnyCall_WithoutASignedInUser_IsRefused()
    {
        _f.Seed(1, "Admin", Permissions.All);

        Assert.Equal(ErrorCode.NotSignedIn, (await _f.Users.CreateUserAsync("x", "correct-horse-1", Permissions.None, Ct)).Error!.Code);
        Assert.Equal(ErrorCode.NotSignedIn, (await _f.Users.UpdateUserAsync(1, "x", Permissions.All, null, Ct)).Error!.Code);
        Assert.Equal(ErrorCode.NotSignedIn, (await _f.Users.DeactivateUserAsync(1, Ct)).Error!.Code);
        Assert.Equal(ErrorCode.NotSignedIn, (await _f.Users.ListUsersAsync(Ct)).Error!.Code);
    }

    [Fact]
    public async Task ADeactivatedActor_IsRefusedAtOnce()
    {
        var admin = _f.SignInAs(Permissions.All);
        _f.Store.Users[0] = admin.Deactivated();

        Assert.Equal(ErrorCode.NotSignedIn, (await _f.Users.CreateUserAsync("x", "correct-horse-1", Permissions.None, Ct)).Error!.Code);
    }

    [Theory]
    [InlineData("", "correct-horse-1")]
    [InlineData("  ", "correct-horse-1")]
    [InlineData("Cashier", "")]
    public async Task CreateUser_RequiresNameAndPassword(string name, string password)
    {
        _f.SignInAs(Permissions.All);

        Assert.Equal(ErrorCode.Validation, (await _f.Users.CreateUserAsync(name, password, Permissions.None, Ct)).Error!.Code);
    }

    [Fact]
    public async Task CreateUser_RejectsATooLongName()
    {
        _f.SignInAs(Permissions.All);

        var result = await _f.Users.CreateUserAsync(new string('a', UserService.MaxUserNameLength + 1), "correct-horse-1", Permissions.None, Ct);

        Assert.Equal(ErrorCode.Validation, result.Error!.Code);
    }

    [Fact]
    public async Task CreateUser_RejectsATakenNameIgnoringCase()
    {
        _f.SignInAs(Permissions.All, name: "Admin");

        Assert.Equal(ErrorCode.DuplicateUserName, (await _f.Users.CreateUserAsync("ADMIN", "correct-horse-1", Permissions.None, Ct)).Error!.Code);
    }

    [Fact]
    public async Task UpdateUser_ChangesNamePermissionsAndPassword_AndAudits()
    {
        _f.SignInAs(Permissions.All);
        _f.Seed(2, "Cashier", Permissions.DoSale);

        var result = await _f.Users.UpdateUserAsync(2, "Senior cashier", Permissions.DoSale | Permissions.PrintReceipt, "new-password-123", Ct);

        Assert.True(result.IsSuccess);
        var stored = _f.Store.Users.Single(u => u.Id == 2);
        Assert.Equal(("Senior cashier", Permissions.DoSale | Permissions.PrintReceipt, "hash:new-password-123"), (stored.UserName, stored.Permissions, stored.PasswordHash));
        var entry = Assert.Single(_f.Store.Audit);
        Assert.Equal(AuditAction.ModifyUser, entry.Action);
        Assert.DoesNotContain("new-password-123", entry.Description, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(UserService.MinPasswordLength - 1, ErrorCode.PasswordTooShort)]
    [InlineData(UserService.MaxPasswordLength + 1, ErrorCode.Validation)]
    public async Task Passwords_OutsideTheLengthLimits_AreRefusedByTheService(int length, ErrorCode expected)
    {
        _f.SignInAs(Permissions.All);
        _f.Seed(2, "Cashier", Permissions.DoSale);
        var password = new string('p', length);

        var created = await _f.Users.CreateUserAsync("New", password, Permissions.DoSale, Ct);
        var updated = await _f.Users.UpdateUserAsync(2, "Cashier", Permissions.DoSale, password, Ct);

        Assert.Equal(expected, created.Error!.Code);
        Assert.Equal(expected, updated.Error!.Code);
        Assert.Equal("hash:secret", _f.Store.Users.Single(u => u.Id == 2).PasswordHash);
        Assert.Empty(_f.Store.Audit);
    }

    [Fact]
    public async Task FirstAdministrator_NeedsALongPasswordToo()
    {
        var result = await _f.Users.CreateFirstAdministratorAsync("Admin", "short", Ct);

        Assert.Equal(ErrorCode.PasswordTooShort, result.Error!.Code);
        Assert.Empty(_f.Store.Users);
    }

    [Theory]
    [InlineData(UserService.MinPasswordLength)]
    [InlineData(UserService.MaxPasswordLength)]
    public async Task Passwords_AtTheLimits_AreAccepted(int length)
    {
        _f.SignInAs(Permissions.All);

        Assert.True((await _f.Users.CreateUserAsync("New", new string('p', length), Permissions.DoSale, Ct)).IsSuccess);
    }

    [Fact]
    public async Task UpdateUser_WithoutPassword_KeepsTheHash()
    {
        _f.SignInAs(Permissions.All);
        _f.Seed(2, "Cashier", Permissions.DoSale);

        await _f.Users.UpdateUserAsync(2, "Cashier", Permissions.DoSale, newPassword: null, Ct);

        Assert.Equal("hash:secret", _f.Store.Users.Single(u => u.Id == 2).PasswordHash);
    }

    [Fact]
    public async Task UpdateUser_WithoutThePermission_IsRefused()
    {
        _f.SignInAs(Permissions.CreateUser | Permissions.RemoveUser);
        _f.Seed(2, "Cashier", Permissions.DoSale);

        var result = await _f.Users.UpdateUserAsync(2, "Boss", Permissions.All, null, Ct);

        Assert.Equal(ErrorCode.PermissionDenied, result.Error!.Code);
        Assert.Equal(Permissions.DoSale, _f.Store.Users.Single(u => u.Id == 2).Permissions);
    }

    [Fact]
    public async Task LastAdministrator_CannotLoseUserManagement()
    {
        // Nobody may change their own permissions, so the last administrator can only lose them
        // through a user who may modify users without being an administrator.
        _f.SignInAs(Permissions.ModifyUser);
        _f.Seed(2, "Only admin", Permissions.All);

        var result = await _f.Users.UpdateUserAsync(2, "Only admin", Permissions.DoSale, null, Ct);

        Assert.Equal(ErrorCode.LastAdministrator, result.Error!.Code);
        Assert.Equal(Permissions.All, _f.Store.Users.Single(u => u.Id == 2).Permissions);
    }

    [Fact]
    public async Task AnAdministrator_CanLoseUserManagement_WhenAnotherOneRemains()
    {
        _f.SignInAs(Permissions.All);
        _f.Seed(2, "Second admin", Permissions.ManageUsers);

        Assert.True((await _f.Users.UpdateUserAsync(2, "Second admin", Permissions.DoSale, null, Ct)).IsSuccess);
    }

    [Fact]
    public async Task DeactivateUser_KeepsTheUserAndAudits()
    {
        _f.SignInAs(Permissions.All);
        _f.Seed(2, "Cashier", Permissions.DoSale);

        var result = await _f.Users.DeactivateUserAsync(2, Ct);

        Assert.True(result.IsSuccess);
        Assert.False(_f.Store.Users.Single(u => u.Id == 2).IsActive);
        Assert.Equal(AuditAction.DeactivateUser, Assert.Single(_f.Store.Audit).Action);
        Assert.DoesNotContain(await _f.Users.ListActiveUsersAsync(Ct), u => u.Id == 2);
    }

    [Fact]
    public async Task DeactivateUser_Self_IsRefused()
    {
        _f.SignInAs(Permissions.All);
        _f.Seed(2, "Second admin", Permissions.All);

        Assert.Equal(ErrorCode.Validation, (await _f.Users.DeactivateUserAsync(1, Ct)).Error!.Code);
    }

    [Fact]
    public async Task LastAdministrator_CannotBeDeactivated()
    {
        _f.SignInAs(Permissions.RemoveUser, id: 1, name: "Remover");
        _f.Seed(2, "Admin", Permissions.All);

        var result = await _f.Users.DeactivateUserAsync(2, Ct);

        Assert.Equal(ErrorCode.LastAdministrator, result.Error!.Code);
        Assert.True(_f.Store.Users.Single(u => u.Id == 2).IsActive);
    }

    [Fact]
    public async Task DeactivateUser_WithoutThePermission_IsRefused()
    {
        _f.SignInAs(Permissions.All & ~Permissions.RemoveUser);
        _f.Seed(2, "Cashier", Permissions.DoSale);

        Assert.Equal(ErrorCode.PermissionDenied, (await _f.Users.DeactivateUserAsync(2, Ct)).Error!.Code);
    }

    [Fact]
    public async Task FailedSave_LeavesNothingBehind()
    {
        _f.SignInAs(Permissions.All);
        _f.Store.FailNextSave = true;

        await Assert.ThrowsAsync<InvalidOperationException>(() => _f.Users.CreateUserAsync("Cashier", "correct-horse-1", Permissions.DoSale, Ct));

        Assert.Single(_f.Store.Users);
        Assert.Empty(_f.Store.Audit);
    }

    [Fact]
    public async Task ListActiveUsers_IsSortedAndNeedsNoSignIn()
    {
        _f.Seed(1, "Zoe", Permissions.DoSale);
        _f.Seed(2, "adam", Permissions.DoSale);
        _f.Seed(3, "Gone", Permissions.DoSale, active: false);

        var names = (await _f.Users.ListActiveUsersAsync(Ct)).Select(u => u.UserName);

        Assert.Equal(["adam", "Zoe"], names);
    }
}
