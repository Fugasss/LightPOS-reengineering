using LightPOS.Core.Application;
using LightPOS.Core.Domain;
using Xunit;

namespace LightPOS.IntegrationTests;

public sealed class SignInThrottleTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TheWait_SurvivesARestartOfTheApplication()
    {
        await using var db = await TestDatabase.CreateAsync(Ct);
        var clock = new TestClock();
        await using (var app = AppHarness.Build(db, new TestCurrentUser(), clock))
        {
            await app.InScopeAsync<UserService, Result<User>>(s => s.CreateFirstAdministratorAsync("Admin", "correct-horse-1", Ct));
            for (var i = 0; i < 3; i++)
                await app.InScopeAsync<AuthenticationService, Result<User>>(s => s.SignInAsync("Admin", "wrong", Ct));
        }

        // A new service provider on the same file is a restart: nothing is kept in memory.
        await using var restarted = AppHarness.Build(db, new TestCurrentUser(), clock);
        var blocked = await restarted.InScopeAsync<AuthenticationService, Result<User>>(s => s.SignInAsync("admin", "correct-horse-1", Ct));

        Assert.Equal(ErrorCode.TooManyAttempts, blocked.Error!.Code);
        // The refused attempt is not counted, so the wait does not grow while it lasts.
        Assert.Equal(3L, await db.ScalarAsync("SELECT Failures FROM SignInAttempts WHERE UserNameKey = 'ADMIN'", Ct));

        clock.UtcNow += TimeSpan.FromSeconds(5);
        var signedIn = await restarted.InScopeAsync<AuthenticationService, Result<User>>(s => s.SignInAsync("Admin", "correct-horse-1", Ct));

        Assert.True(signedIn.IsSuccess);
        Assert.Equal(0L, await db.ScalarAsync("SELECT COUNT(*) FROM SignInAttempts", Ct));
    }
}
