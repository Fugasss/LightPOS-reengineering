using System.Security.Cryptography;
using System.Text;
using LightPOS.Core.Abstractions;
using LightPOS.Infrastructure.Security;
using Xunit;

namespace LightPOS.UnitTests.Infrastructure;

public sealed class Pbkdf2PasswordHasherTests
{
    // Fewer iterations keep the tests fast; one test uses the default.
    private static readonly Pbkdf2PasswordHasher Hasher = new(1_000);

    [Fact]
    public void Hash_RecordsAlgorithmIterationsSaltAndHash()
    {
        var parts = Hasher.Hash("secret").Split('$');

        Assert.Equal(4, parts.Length);
        Assert.Equal(("pbkdf2-sha256", "1000"), (parts[0], parts[1]));
        Assert.Equal(16, Convert.FromBase64String(parts[2]).Length);
        Assert.Equal(32, Convert.FromBase64String(parts[3]).Length);
    }

    [Fact]
    public void Hash_UsesANewSaltEveryTime()
    {
        Assert.NotEqual(Hasher.Hash("secret"), Hasher.Hash("secret"));
    }

    [Fact]
    public void Verify_AcceptsTheRightPasswordOnly()
    {
        var hash = Hasher.Hash("secret");

        Assert.Equal(PasswordVerification.Succeeded, Hasher.Verify("secret", hash));
        Assert.Equal(PasswordVerification.Failed, Hasher.Verify("Secret", hash));
        Assert.Equal(PasswordVerification.Failed, Hasher.Verify("", hash));
    }

    [Fact]
    public void DefaultIterations_FollowOwasp()
    {
        Assert.Equal(600_000, Pbkdf2PasswordHasher.DefaultIterations);
        var hasher = new Pbkdf2PasswordHasher();

        var hash = hasher.Hash("secret");

        Assert.StartsWith("pbkdf2-sha256$600000$", hash, StringComparison.Ordinal);
        Assert.Equal(PasswordVerification.Succeeded, hasher.Verify("secret", hash));
    }

    [Fact]
    public void Verify_FewerIterationsThanConfigured_AsksForARehash()
    {
        var old = new Pbkdf2PasswordHasher(500).Hash("secret");

        Assert.Equal(PasswordVerification.SucceededNeedsRehash, Hasher.Verify("secret", old));
    }

    [Fact]
    public void Verify_LegacyHash_IsAcceptedOnceWithARehash()
    {
        // The format the legacy importer writes: one round of SHA-256 over salt + password (S4).
        const string salt = "6d61f630c09c47a78895f138cc5cd80d";
        var legacy = $"legacy-sha256${salt}${Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(salt + "admin-fixture-1")))}";

        Assert.Equal(PasswordVerification.SucceededNeedsRehash, Hasher.Verify("admin-fixture-1", legacy));
        Assert.Equal(PasswordVerification.Failed, Hasher.Verify("wrong", legacy));
    }

    [Theory]
    [InlineData("")]
    [InlineData("plain")]
    [InlineData("pbkdf2-sha256$x$AAAA$AAAA")]
    [InlineData("pbkdf2-sha256$1000$not-base64$AAAA")]
    [InlineData("legacy-sha256$salt$zz")]
    [InlineData("md5$whatever")]
    public void Verify_DamagedOrUnknownHash_Fails(string stored)
    {
        Assert.Equal(PasswordVerification.Failed, Hasher.Verify("secret", stored));
    }
}
