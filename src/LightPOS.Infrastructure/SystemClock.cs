using LightPOS.Core.Abstractions;

namespace LightPOS.Infrastructure;

/// <summary>The real clock. Everything else gets the time through <see cref="IClock"/>.</summary>
public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
