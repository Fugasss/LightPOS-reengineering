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
    [Fact]
    public async Task SignIn_AfterThreeFailures_WaitsBeforeTheNextAttempt()
    {
        _f.Seed(2, "Cashier", Permissions.DoSale);
        for (var i = 0; i < 3; i++) await _f.Authentication.SignInAsync("Cashier", "wrong", Ct);

        // Even the right password is refused while the wait lasts, and it is not checked at all.
        var blocked = await _f.Authentication.SignInAsync("Cashier", "secret", Ct);

        Assert.Equal(ErrorCode.TooManyAttempts, blocked.Error!.Code);
        Assert.Equal("Too many failed attempts. Try again in 5 s.", blocked.Error.Message);
        Assert.Null(_f.CurrentUser.UserId);
        Assert.Equal(AuditAction.LoginBlocked, _f.Store.Audit[^1].Action);

        _f.Clock.UtcNow += TimeSpan.FromSeconds(5);
        Assert.True((await _f.Authentication.SignInAsync("Cashier", "secret", Ct)).IsSuccess);
    }

    [Fact]
    public async Task SignIn_EachFurtherFailure_DoublesTheWait_UpToTheMaximum()
    {
        _f.Seed(2, "Cashier", Permissions.DoSale);
        var waits = new List<TimeSpan>();
        for (var i = 0; i < 12; i++)
        {
            await _f.Authentication.SignInAsync("Cashier", "wrong", Ct);
            var until = _f.Store.Attempts["CASHIER"].BlockedUntilUtc;
            waits.Add(until is { } u ? u - _f.Clock.UtcNow : TimeSpan.Zero);
            _f.Clock.UtcNow += waits[^1];
        }

        Assert.Equal([0, 0, 5, 10, 20, 40, 80, 160, 320, 640, 900, 900], waits.Select(w => (int)w.TotalSeconds));
    }

    [Fact]
    public async Task SignIn_Success_ClearsTheFailures()
    {
        _f.Seed(2, "Cashier", Permissions.DoSale);
        await _f.Authentication.SignInAsync("Cashier", "wrong", Ct);
        await _f.Authentication.SignInAsync("Cashier", "wrong", Ct);

        await _f.Authentication.SignInAsync("CASHIER", "secret", Ct);

        Assert.Empty(_f.Store.Attempts);
    }

    [Fact]
    public async Task SignIn_UnknownName_IsSlowedDownTheSameWay()
    {
        for (var i = 0; i < 3; i++) await _f.Authentication.SignInAsync("Nobody", "guess", Ct);

        var result = await _f.Authentication.SignInAsync(" nobody ", "guess", Ct);

        // The same answer as for a real user, so that the wait does not reveal which names exist.
        Assert.Equal(ErrorCode.TooManyAttempts, result.Error!.Code);
    }

    [Fact]
    public async Task SignIn_FailuresOfOneUser_DoNotSlowDownAnother()
    {
        _f.Seed(2, "Cashier", Permissions.DoSale);
        _f.Seed(3, "Manager", Permissions.All);
        for (var i = 0; i < 5; i++) await _f.Authentication.SignInAsync("Cashier", "wrong", Ct);

        Assert.True((await _f.Authentication.SignInAsync("Manager", "secret", Ct)).IsSuccess);
    }

    [Fact]
    public async Task ConfirmPassword_CountsTowardsTheSameLimit()
    {
        _f.Seed(2, "Cashier", Permissions.DoSale);
        for (var i = 0; i < 3; i++) await _f.Authentication.ConfirmPasswordAsync(2, "wrong", Ct);

        Assert.Equal(ErrorCode.TooManyAttempts, (await _f.Authentication.ConfirmPasswordAsync(2, "secret", Ct)).Error!.Code);
        Assert.Equal(ErrorCode.TooManyAttempts, (await _f.Authentication.SignInAsync("Cashier", "secret", Ct)).Error!.Code);
    }
}
