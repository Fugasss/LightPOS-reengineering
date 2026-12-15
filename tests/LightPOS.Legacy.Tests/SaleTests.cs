using System;
using System.Collections.Generic;
using System.Linq;
using NickAc.LightPOS.Backend.Data;
using NickAc.LightPOS.Backend.Objects;
using NickAc.LightPOS.Backend.Utils;
using Xunit;

namespace LightPOS.Legacy.Tests
{
    public sealed class SaleTests : IDisposable
    {
        private readonly LegacyDatabase _db = new LegacyDatabase();
        private readonly User _cashier;

        public SaleTests()
        {
            _cashier = User.CreateUser("Cashier", "password", UserPermission.DoSale);
            DataManager.AddUser(_cashier);
            var drinks = new Category { Name = "Drinks", Tax = 0.23m };
            DataManager.AddProduct(new Product { Barcode = "111", Name = "Water", Category = drinks, UnitPrice = 1.50m });
            DataManager.AddProduct(new Product { Barcode = "222", Name = "Juice", Category = drinks, UnitPrice = 3.99m });
        }

        public void Dispose() => _db.Dispose();

        /// <summary>Products as the point of sale form loads them, with a quantity.</summary>
        private static Product[] Basket(params string[] barcodes)
        {
            var catalogue = DataManager.GetProducts();
            return barcodes.Select(b =>
            {
                var p = catalogue.First(x => x.Barcode == b);
                p.Quantity = 1;
                return p;
            }).ToArray();
        }

        /// <summary>Stores a sale with both legacy obstacles worked around (F2, F9).</summary>
        private Sale StoreSaleWithWorkarounds(params string[] barcodes)
        {
            var user = DataManager.GetUserWithSales(_cashier.UserId);
            var customer = new Customer { Name = "generic_customer", Sales = new List<Sale>() };
            var sale = DataManager.CreateSale(customer, user, 100m, Basket(barcodes));
            DataManager.AddSale(sale);
            return sale;
        }

        [Fact]
        public void Legacy_SaleForUserAfterLogin_FailsOnTheLazySalesCollection()
        {
            // The login form takes the current user from GetUsers(); its Sales collection is
            // lazy and its session is closed (finding F9).
            var loggedIn = DataManager.GetUsers().Single(u => u.UserId == _cashier.UserId);

            var error = Assert.ThrowsAny<NHibernate.HibernateException>(() =>
                DataManager.CreateSale(GlobalStorage.DefaultCustomer, loggedIn, 10m, Basket("111")));

            Assert.Contains("collection is not associated with any session", error.Message);
            Assert.Equal(0, _db.Scalar("SELECT COUNT(*) FROM Sales"));
        }

        [Fact]
        public void Legacy_DefaultCustomer_IsANewObjectWithoutSales()
        {
            var a = GlobalStorage.DefaultCustomer;
            var b = GlobalStorage.DefaultCustomer;

            Assert.Equal(-1, a.Id);
            Assert.Null(a.Sales);
            Assert.NotSame(a, b);
        }

        [Fact]
        public void Legacy_SaleWithDefaultCustomer_ThrowsNullReference()
        {
            var user = DataManager.GetUserWithSales(_cashier.UserId);
            var sale = DataManager.CreateSale(GlobalStorage.DefaultCustomer, user, 10m, Basket("111"));

            Assert.Throws<NullReferenceException>(() => DataManager.AddSale(sale));
            Assert.Equal(0, _db.Scalar("SELECT COUNT(*) FROM Sales"));
        }

        [Fact]
        public void SaleWithWorkarounds_StoresTotalsUnrounded()
        {
            var sale = StoreSaleWithWorkarounds("111", "222");

            Assert.Equal(1, _db.Scalar("SELECT COUNT(*) FROM Sales"));
            // 1.50 * 1.23 + 3.99 * 1.23 = 6.7527, stored as it is.
            Assert.Equal(6.7527m, sale.TotalPrice);
            Assert.Equal(100m - 6.7527m, sale.ChangePrice);
        }

        [Fact]
        public void Legacy_Sale_HasNoDateColumn()
        {
            Assert.Equal(0, _db.Scalar(
                "SELECT COUNT(*) FROM pragma_table_info('Sales') WHERE lower(type) IN ('datetime', 'date', 'timestamp')"));
        }

        [Fact]
        public void Legacy_SellingAProductAgain_MovesItFromThePreviousSale()
        {
            var first = StoreSaleWithWorkarounds("111");
            Assert.Equal(first.Id, _db.Scalar("SELECT Sale_id FROM Products WHERE Barcode = '111'"));

            var second = StoreSaleWithWorkarounds("111");

            // Sale to product is one-to-many: the product row now points at the second sale,
            // and the first sale has no products left (finding D2).
            Assert.Equal(second.Id, _db.Scalar("SELECT Sale_id FROM Products WHERE Barcode = '111'"));
            Assert.Equal(0, _db.Scalar($"SELECT COUNT(*) FROM Products WHERE Sale_id = {first.Id}"));
        }

        [Fact]
        public void Legacy_QuantitySold_IsNotStoredAnywhere()
        {
            var user = DataManager.GetUserWithSales(_cashier.UserId);
            var basket = Basket("111");
            basket[0].Quantity = 7;
            DataManager.AddSale(DataManager.CreateSale(
                new Customer { Name = "c", Sales = new List<Sale>() }, user, 100m, basket));

            // The sale only sets Sale_id on the product row; the quantity lives in the detached
            // product object and is lost. Sales has no quantity column (finding D3).
            Assert.Equal(0, _db.Scalar("SELECT Quantity FROM Products WHERE Barcode = '111'"));
            Assert.Equal(0, _db.Scalar("SELECT COUNT(*) FROM pragma_table_info('Sales') WHERE name LIKE '%Quantity%'"));
        }
    }
}
