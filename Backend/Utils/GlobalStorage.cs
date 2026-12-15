using NickAc.LightPOS.Backend.Currency;
using NickAc.LightPOS.Backend.Objects;

namespace NickAc.LightPOS.Backend.Utils
{
    public static class GlobalStorage
    {
        public static CurrencyManager CurrencyManager { get; set; }

        public static User CurrentUser { get; set; }

        public static Customer DefaultCustomer => new Customer
        {
            Id = -1,
            Name = "generic_customer"
        };
    }
}
