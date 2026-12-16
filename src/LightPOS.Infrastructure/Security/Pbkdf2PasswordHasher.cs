using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using LightPOS.Core.Abstractions;

namespace LightPOS.Infrastructure.Security;

/// <summary>
/// PBKDF2-HMAC-SHA256 with a random 16-byte salt per password. A hash records its algorithm and
/// iteration count: <c>pbkdf2-sha256$iterations$salt$hash</c> (Base64). The default of 600,000
/// iterations is the OWASP Password Storage Cheat Sheet recommendation
/// (docs/evidence/phase6/owasp-pbkdf2.txt). Comparisons take constant time.
/// </summary>
/// <remarks>
/// Legacy hashes from the importer (<c>legacy-sha256$salt$hex</c>: one round of SHA-256 over salt
/// and password, compared with string.Equals in the legacy code, S4) are accepted, and the result
/// asks the caller to store a new hash; so are PBKDF2 hashes with fewer iterations than configured.
/// </remarks>
public sealed class Pbkdf2PasswordHasher(int iterations = Pbkdf2PasswordHasher.DefaultIterations) : IPasswordHasher
{
    public const int DefaultIterations = 600_000;
    public const string Prefix = "pbkdf2-sha256";
    public const string LegacyPrefix = "legacy-sha256";
    private const int SaltSize = 16;
    private const int HashSize = 32;

    public string Hash(string password)
    {
        ArgumentNullException.ThrowIfNull(password);
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Derive(password, salt, iterations);
        return string.Create(CultureInfo.InvariantCulture, $"{Prefix}${iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}");
    }

    public PasswordVerification Verify(string password, string storedHash)
    {
        if (password is null || string.IsNullOrEmpty(storedHash)) return PasswordVerification.Failed;
        var parts = storedHash.Split('$');
        try
        {
            return parts switch
            {
                [Prefix, var count, var salt, var hash] => VerifyPbkdf2(password, int.Parse(count, CultureInfo.InvariantCulture), Convert.FromBase64String(salt), Convert.FromBase64String(hash)),
                [LegacyPrefix, var salt, var hex] => VerifyLegacy(password, salt, Convert.FromHexString(hex)),
                _ => PasswordVerification.Failed,
            };
        }
        catch (FormatException)
        {
            // A damaged hash never matches; it is not an error the user can fix by typing.
            return PasswordVerification.Failed;
        }
    }

    private PasswordVerification VerifyPbkdf2(string password, int storedIterations, byte[] salt, byte[] expected)
    {
        if (storedIterations < 1) return PasswordVerification.Failed;
        var actual = Derive(password, salt, storedIterations, expected.Length);
        if (!CryptographicOperations.FixedTimeEquals(actual, expected)) return PasswordVerification.Failed;
        return storedIterations < iterations ? PasswordVerification.SucceededNeedsRehash : PasswordVerification.Succeeded;
    }

    private static PasswordVerification VerifyLegacy(string password, string salt, byte[] expected)
    {
        var actual = SHA256.HashData(Encoding.UTF8.GetBytes(salt + password));
        return CryptographicOperations.FixedTimeEquals(actual, expected)
            ? PasswordVerification.SucceededNeedsRehash
            : PasswordVerification.Failed;
    }

    private static byte[] Derive(string password, byte[] salt, int count, int size = HashSize) =>
        Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, count, HashAlgorithmName.SHA256, size);
}
