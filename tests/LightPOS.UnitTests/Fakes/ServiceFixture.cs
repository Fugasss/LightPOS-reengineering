using LightPOS.Core.Application;
using LightPOS.Core.Domain;

namespace LightPOS.UnitTests.Fakes;

/// <summary>Everything a service needs, wired to fakes.</summary>
internal sealed class ServiceFixture
{
    public static readonly DateTimeOffset Now = new(2026, 12, 16, 9, 0, 0, TimeSpan.Zero);

    public InMemoryStore Store { get; } = new();

    public FixedClock Clock { get; } = new(Now);

    public FakeCurrentUser CurrentUser { get; } = new();

    public FakePasswordHasher Hasher { get; } = new();

    public Authorizer Authorizer => new(CurrentUser, Store);

    public AuditWriter Audit => new(Store, Clock);

    public SignInThrottleOptions Throttle { get; } = new();

    public AuthenticationService Authentication => new(Store, Hasher, CurrentUser, Audit, Store, Store, Clock, Throttle);

    public UserService Users => new(Store, Hasher, Authorizer, Audit, Store);

    /// <summary>Stores a user with the password "secret" and signs them in.</summary>
    public User SignInAs(Permissions permissions, int id = 1, string name = "Actor")
    {
        var user = Store.Seed(new User(id, name, "hash:secret", permissions));
        CurrentUser.SignIn(user);
        return user;
    }

    public User Seed(int id, string name, Permissions permissions, bool active = true) =>
        Store.Seed(new User(id, name, "hash:secret", permissions, active));
}
