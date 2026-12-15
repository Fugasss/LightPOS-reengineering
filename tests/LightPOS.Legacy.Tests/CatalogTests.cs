using System;
using System.Linq;
using NickAc.LightPOS.Backend.Data;
using NickAc.LightPOS.Backend.Objects;
using Xunit;

namespace LightPOS.Legacy.Tests
{
    public sealed class CatalogTests : IDisposable
    {
        private readonly LegacyDatabase _db = new LegacyDatabase();

        public void Dispose() => _db.Dispose();

        [Fact]
        public void AddCategory_StoresNameAndTax()
        {
            DataManager.AddCategory(new Category { Name = "Drinks", Tax = 0.23m });

            var stored = DataManager.GetCategories().Single();
            Assert.Equal("Drinks", stored.Name);
            Assert.Equal(0.23m, stored.Tax);
        }

        [Fact]
        public void AddCategory_WithAnExistingId_UpdatesIt()
        {
            var category = new Category { Name = "Drinks", Tax = 0.23m };
            DataManager.AddCategory(category);

            category.Name = "Beverages";
            DataManager.AddCategory(category);

            Assert.Equal("Beverages", DataManager.GetCategories().Single().Name);
        }

        [Fact]
        public void AddProduct_StoresTheProductWithItsCategory()
        {
            var drinks = new Category { Name = "Drinks", Tax = 0.23m };
            DataManager.AddProduct(new Product
            {
                Barcode = "111",
                Name = "Water",
                Category = drinks,
                UnitPrice = 1.50m,
                Price = 1.50m
            });

            var stored = DataManager.GetProducts().Single();
            Assert.Equal("111", stored.Barcode);
            Assert.Equal("Water", stored.Name);
            Assert.Equal(1.50m, stored.UnitPrice);
            Assert.Equal("Drinks", stored.Category.Name);
            Assert.Single(DataManager.GetCategories());
        }

        [Fact]
        public void GetProductByBarcode_FindsTheProduct()
        {
            DataManager.AddProduct(new Product { Barcode = "111", Name = "Water", Category = new Category { Name = "D" } });

            Assert.Equal("Water", DataManager.GetProduct("111").Name);
            Assert.Null(DataManager.GetProduct("999"));
        }

        [Fact]
        public void Legacy_GetProductByBarcode_CannotBePricedAfterwards()
        {
            DataManager.AddProduct(new Product
            {
                Barcode = "111",
                Name = "Water",
                UnitPrice = 1m,
                Quantity = 1,
                Category = new Category { Name = "D", Tax = 0.1m }
            });

            var product = DataManager.GetProduct("111");

            Assert.Throws<NHibernate.LazyInitializationException>(() => product.CalculatePrice());
        }

        [Fact]
        public void Legacy_AddProductWithoutCategory_Throws()
        {
            var product = new Product { Barcode = "111", Name = "Gift bag", Category = null };

            Assert.ThrowsAny<Exception>(() => DataManager.AddProduct(product));
            Assert.Equal(0, _db.Scalar("SELECT COUNT(*) FROM Products"));
        }

        [Fact]
        public void Legacy_DuplicateBarcode_IsRejectedByTheDatabase()
        {
            var category = new Category { Name = "D" };
            DataManager.AddProduct(new Product { Barcode = "111", Name = "First", Category = category });

            Assert.ThrowsAny<Exception>(() =>
                DataManager.AddProduct(new Product { Barcode = "111", Name = "Second", Category = category }));
            Assert.Equal(1, _db.Scalar("SELECT COUNT(*) FROM Products"));
        }

        [Fact]
        public void RemoveProduct_DeletesIt()
        {
            var product = new Product { Barcode = "111", Name = "Water", Category = new Category { Name = "D" } };
            DataManager.AddProduct(product);

            DataManager.RemoveProduct(product);

            Assert.Empty(DataManager.GetProducts());
        }
    }
}
