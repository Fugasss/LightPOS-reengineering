using NickAc.LightPOS.Backend.Data;
using NickAc.LightPOS.Backend.Objects;
using Xunit;

namespace LightPOS.Legacy.Tests
{
    public class PriceTests
    {
        private static readonly Category Drinks = new Category { Name = "Drinks", Tax = 0.23m };

        [Fact]
        public void CalculatePrice_IsUnitPriceTimesQuantityPlusTax()
        {
            var product = new Product { UnitPrice = 1.50m, Quantity = 2, Category = Drinks };

            Assert.Equal(3.69m, product.CalculatePrice());
        }

        [Fact]
        public void CalculateUnitPrice_AddsTheTaxOfTheCategory()
        {
            var product = new Product { UnitPrice = 1.50m, Category = Drinks };

            Assert.Equal(1.845m, product.CalculateUnitPrice());
        }

        [Fact]
        public void Legacy_ProductWithoutCategory_CostsOne()
        {
            var product = new Product { UnitPrice = 9.99m, Quantity = 3, Category = null };

            Assert.Equal(1m, product.CalculatePrice());
        }

        [Fact]
        public void Legacy_ProductWithoutCategory_UnitPriceIsOne()
        {
            var product = new Product { UnitPrice = 9.99m, Category = null };

            Assert.Equal(1m, product.CalculateUnitPrice());
        }

        [Fact]
        public void Legacy_ProductWithZeroQuantity_CostsNothing()
        {
            var product = new Product { UnitPrice = 1.50m, Quantity = 0, Category = Drinks };

            Assert.Equal(0m, product.CalculatePrice());
        }

        [Fact]
        public void Legacy_CalculateTotal_IsNotRounded()
        {
            var water = new Product { UnitPrice = 1.50m, Quantity = 2, Category = Drinks };
            var roll = new Product { UnitPrice = 0.45m, Quantity = 3, Category = new Category { Tax = 0.06m } };

            Assert.Equal(5.121m, DataManager.CalculateTotal(new[] { water, roll }));
        }
    }
}
