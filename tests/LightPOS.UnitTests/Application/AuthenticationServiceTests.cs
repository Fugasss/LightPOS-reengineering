using LightPOS.Core.Application;
using LightPOS.Core.Domain;
using LightPOS.UnitTests.Fakes;
using Xunit;

namespace LightPOS.UnitTests.Application;

public sealed class AuthenticationServiceTests
{
    private readonly ServiceFixture _f = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SignIn_WithTheRightPassword_SignsInAndAudits()
    {
        var cashier = _f.Seed(2, "Cashier", Permissions.DoSale);

        var result = await _f.Authentication.SignInAsync(" cashier ", "secret", Ct);

        Assert.True(result.IsSuccess);
        Assert.Equal(cashier.Id, _f.CurrentUser.UserId);
        var entry = Assert.Single(_f.Store.Audit);
        Assert.Equal((ServiceFixture.Now, (int?)2, AuditAction.Login), (entry.TimestampUtc, entry.UserId, entry.Action));
    }

    [Theory]
    [InlineData("Cashier", "wrong")]
    [InlineData("Nobody", "secret")]
    [InlineData("", "secret")]
    public async Task SignIn_Failure_GivesTheSameErrorAndIsAudited(string userName, string password)
    {
        _f.Seed(2, "Cashier", Permissions.DoSale);

        var result = await _f.Authentication.SignInAsync(userName, password, Ct);

        Assert.Equal(ErrorCode.InvalidCredentials, result.Error!.Code);
        Assert.Null(_f.CurrentUser.UserId);
        Assert.Equal(AuditAction.LoginFailed, Assert.Single(_f.Store.Audit).Action);
    }

    [Fact]
    public async Task SignIn_OfADeactivatedUser_Fails()
    {
        _f.Seed(2, "Former", Permissions.All, active: false);

        var result = await _f.Authentication.SignInAsync("Former", "secret", Ct);

        Assert.Equal(ErrorCode.InvalidCredentials, result.Error!.Code);
    }

    [Fact]
    public async Task SignIn_WithALegacyHash_ReplacesTheHash()
    {
        _f.Store.Seed(new User(2, "Cashier", "legacy:secret", Permissions.DoSale));

        var result = await _f.Authentication.SignInAsync("Cashier", "secret", Ct);

        Assert.True(result.IsSuccess);
        Assert.Equal("hash:secret", _f.Store.Users.Single().PasswordHash);
    }

    [Fact]
    public async Task SignOut_AuditsAndClearsTheCurrentUser()
    {
        _f.SignInAs(Permissions.DoSale);

        await _f.Authentication.SignOutAsync(Ct);

        Assert.Null(_f.CurrentUser.UserId);
        Assert.Equal(AuditAction.LogOut, Assert.Single(_f.Store.Audit).Action);
    }

    [Fact]
    public async Task ConfirmPassword_ChecksWithoutSigningIn()
    {
        _f.Seed(2, "Cashier", Permissions.DoSale);

        Assert.True((await _f.Authentication.ConfirmPasswordAsync(2, "secret", Ct)).IsSuccess);
        Assert.Equal(ErrorCode.InvalidCredentials, (await _f.Authentication.ConfirmPasswordAsync(2, "nope", Ct)).Error!.Code);
        Assert.Null(_f.CurrentUser.UserId);
    }

    [Fact]
    public async Task GetSignedInUser_ReturnsTheStoredActiveUserOnly()
    {
        Assert.Null(await _f.Authentication.GetSignedInUserAsync(Ct));

        var actor = _f.SignInAs(Permissions.DoSale);
        Assert.Equal(actor.Id, (await _f.Authentication.GetSignedInUserAsync(Ct))!.Id);

        _f.Store.Users[0] = actor.Deactivated();
        Assert.Null(await _f.Authentication.GetSignedInUserAsync(Ct));
    }
}
