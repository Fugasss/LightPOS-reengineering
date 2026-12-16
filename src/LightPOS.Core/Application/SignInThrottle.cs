using LightPOS.Core.Domain;

namespace LightPOS.Core.Application;

/// <summary>
/// How sign-in attempts are slowed down after failures (S5). The first <see cref="FreeFailures"/>
/// failures cost nothing; every further failure doubles the wait, from <see cref="FirstDelay"/> up to
/// <see cref="MaxDelay"/>. The state is stored, so restarting the application does not reset it.
/// </summary>
public sealed class SignInThrottleOptions
{
    public int FreeFailures { get; init; } = 3;

    public TimeSpan FirstDelay { get; init; } = TimeSpan.FromSeconds(5);

    public TimeSpan MaxDelay { get; init; } = TimeSpan.FromMinutes(15);

    /// <summary>The wait after the given number of failures in a row; zero while they are free.</summary>
    public TimeSpan DelayAfter(int failures)
    {
        if (failures < FreeFailures) return TimeSpan.Zero;
        var doublings = Math.Min(failures - FreeFailures, 30);
        var delay = FirstDelay * Math.Pow(2, doublings);
        return delay < MaxDelay ? delay : MaxDelay;
    }

    /// <summary>The state after one more failure at <paramref name="nowUtc"/>.</summary>
    public SignInAttempts AfterFailure(SignInAttempts? previous, string userNameKey, DateTimeOffset nowUtc)
    {
        var failures = (previous?.Failures ?? 0) + 1;
        var delay = DelayAfter(failures);
        return new SignInAttempts(userNameKey, failures, delay > TimeSpan.Zero ? nowUtc + delay : null);
    }
}
