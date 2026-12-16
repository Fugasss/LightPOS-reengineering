namespace LightPOS.Core.Domain;

/// <summary>
/// Failed sign-ins in a row for one user name, and until when further attempts are refused. Kept for
/// names that do not exist too, so that the answers do not reveal which names do.
/// </summary>
public sealed record SignInAttempts(string UserNameKey, int Failures, DateTimeOffset? BlockedUntilUtc)
{
    /// <summary>The longest key stored; no user name is that long, so a longer one is cut.</summary>
    public const int MaxKeyLength = 64;

    /// <summary>The key of a user name: trimmed and in upper case, as names are unique ignoring case.</summary>
    public static string KeyOf(string userName)
    {
        var key = (userName ?? string.Empty).Trim().ToUpperInvariant();
        return key.Length > MaxKeyLength ? key[..MaxKeyLength] : key;
    }
}
