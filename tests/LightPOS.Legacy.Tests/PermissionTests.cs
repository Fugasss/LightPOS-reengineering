using NickAc.LightPOS.Backend.Objects;
using Xunit;

namespace LightPOS.Legacy.Tests
{
    public class PermissionTests
    {
        private static User With(UserPermission permissions) => User.CreateUser("u", "p", permissions);

        [Fact]
        public void All_GrantsEveryPermission()
        {
            var user = With(UserPermission.All);

            Assert.True(user.CanDoSale());
            Assert.True(user.CanPrintReceipts());
            Assert.True(user.CanCreateUsers());
            Assert.True(user.CanRemoveUsers());
            Assert.True(user.CanModifyUsers());
            Assert.True(user.CanApplyDiscounts());
            Assert.True(user.CanManageProducts());
            Assert.True(user.CanOpenManagement());
        }

        [Fact]
        public void None_GrantsNothing()
        {
            var user = With(UserPermission.None);

            Assert.False(user.CanDoSale());
            Assert.False(user.CanOpenManagement());
            Assert.False(user.HasPermission(UserPermission.DoSale));
        }

        [Fact]
        public void Cashier_CanSellButNotOpenManagement()
        {
            var user = With(UserPermission.DoSale | UserPermission.PrintReceipt);

            Assert.True(user.CanDoSale());
            Assert.True(user.CanPrintReceipts());
            Assert.False(user.CanOpenManagement());
        }

        [Theory]
        [InlineData(UserPermission.CreateUser)]
        [InlineData(UserPermission.RemoveUser)]
        [InlineData(UserPermission.ModifyUser)]
        [InlineData(UserPermission.CreateProducts)]
        public void AnyManagementPermission_OpensManagement(UserPermission permission)
        {
            Assert.True(With(permission).CanOpenManagement());
        }

        [Theory]
        [InlineData(UserPermission.ModifyProducts)]
        [InlineData(UserPermission.RemoveProducts)]
        public void Legacy_ModifyOrRemoveProductsAlone_DoesNotOpenManagement(UserPermission permission)
        {
            var user = With(permission);

            Assert.False(user.CanManageProducts());
            Assert.False(user.CanOpenManagement());
        }

        [Fact]
        public void HasPermission_IsTrueForEachGrantedFlag()
        {
            var user = With(UserPermission.DoSale | UserPermission.ApplyDiscount);

            Assert.True(user.HasPermission(UserPermission.DoSale));
            Assert.True(user.HasPermission(UserPermission.ApplyDiscount));
            Assert.False(user.HasPermission(UserPermission.PrintReceipt));
        }
    }
}
