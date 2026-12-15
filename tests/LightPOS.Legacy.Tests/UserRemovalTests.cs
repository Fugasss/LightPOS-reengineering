using System;
using System.Collections.Generic;
using System.Linq;
using NickAc.LightPOS.Backend.Data;
using NickAc.LightPOS.Backend.Objects;
using Xunit;

namespace LightPOS.Legacy.Tests
{
    public sealed class UserRemovalTests : IDisposable
    {
        private readonly LegacyDatabase _db = new LegacyDatabase();

        public void Dispose() => _db.Dispose();

        private static User UserWithActionAndSale()
        {
            var user = User.CreateUser("Cashier", "password", UserPermission.DoSale);
            DataManager.AddUser(user);
            DataManager.LogAction(user, UserAction.Action.Login, "");
            DataManager.AddProduct(new Product
            {
                Barcode = "111",
                Name = "Water",
                Quantity = 1,
                UnitPrice = 1m,
                Category = new Category { Name = "D" }
            });
            var product = DataManager.GetProducts().Single();
            product.Quantity = 1;
            var withSales = DataManager.GetUserWithSales(user.UserId);
            DataManager.AddSale(DataManager.CreateSale(
                new Customer { Name = "c", Sales = new List<Sale>() }, withSales, 5m, product));
            return user;
        }

        [Fact]
        public void Legacy_RemoveUserWithSales_FailsOnAForeignKey()
        {
            var user = UserWithActionAndSale();

            // The path of the "delete user" menu item in ModifyUserForm. The cascade deletes the
            // sale before the product row that still points at it (finding D4).
            var error = Assert.ThrowsAny<NHibernate.HibernateException>(() => DataManager.RemoveUser(user.UserId));

            Assert.Contains("FOREIGN KEY constraint failed", error.InnerException?.Message);
            Assert.Equal(1, _db.Scalar("SELECT COUNT(*) FROM Users"));
            Assert.Equal(1, _db.Scalar("SELECT COUNT(*) FROM Sales"));
            Assert.Equal(1, _db.Scalar("SELECT COUNT(*) FROM UserActions"));
        }

        [Fact]
        public void Legacy_RemoveUserWithoutSales_DeletesTheirAuditRecords()
        {
            var user = User.CreateUser("Clerk", "password", UserPermission.CreateProducts);
            DataManager.AddUser(user);
            DataManager.LogAction(user, UserAction.Action.Login, "");
            DataManager.LogAction(user, UserAction.Action.CreateProduct, "Water");

            DataManager.RemoveUser(user.UserId);

            Assert.Equal(0, _db.Scalar("SELECT COUNT(*) FROM Users"));
            Assert.Equal(0, _db.Scalar("SELECT COUNT(*) FROM UserActions"));
        }
    }
}
