using System.Linq;
using System.Security.Cryptography;
using System.Text;
using NickAc.LightPOS.Backend.Objects;
using Xunit;

namespace LightPOS.Legacy.Tests
{
    public class UserTests
    {
        [Fact]
        public void CheckPassword_AcceptsTheRightPassword()
        {
            var user = User.CreateUser("Cashier", "secret-1", UserPermission.DoSale);

            Assert.True(user.CheckPassword("secret-1"));
        }

        [Theory]
        [InlineData("secret-2")]
        [InlineData("Secret-1")]
        [InlineData("")]
        public void CheckPassword_RejectsAnyOtherPassword(string attempt)
        {
            var user = User.CreateUser("Cashier", "secret-1", UserPermission.DoSale);

            Assert.False(user.CheckPassword(attempt));
        }

        [Fact]
        public void Legacy_PasswordHash_IsOneRoundOfSha256OverSaltAndPassword()
        {
            var user = User.CreateUser("Cashier", "secret-1", UserPermission.DoSale);

            string expected;
            using (var sha = SHA256.Create())
            {
                expected = string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(user.Salt + "secret-1"))
                    .Select(b => b.ToString("x2")));
            }

            Assert.Equal(expected, user.HashedPassword);
            Assert.Equal(32, user.Salt.Length);
        }

        [Fact]
        public void CreateUser_GivesEveryUserADifferentSalt()
        {
            var a = User.CreateUser("A", "same", UserPermission.None);
            var b = User.CreateUser("B", "same", UserPermission.None);

            Assert.NotEqual(a.Salt, b.Salt);
            Assert.NotEqual(a.HashedPassword, b.HashedPassword);
        }

        [Fact]
        public void ChangePassword_KeepsTheSaltAndReplacesTheHash()
        {
            var user = User.CreateUser("Cashier", "old", UserPermission.None);
            var salt = user.Salt;

            user.ChangePassword("new");

            Assert.Equal(salt, user.Salt);
            Assert.True(user.CheckPassword("new"));
            Assert.False(user.CheckPassword("old"));
        }
    }
}
