using System;
using System.Linq;
using LightPOS.Core.Abstractions;
using LightPOS.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using NickAc.LightPOS.Backend.Currency;
using NickAc.LightPOS.Backend.Objects;
using NickAc.LightPOS.Backend.Utils;
using NickAc.LightPOS.Frontend.Composition;
using NickAc.LightPOS.Frontend.CurrencyImpl;
using Xunit;
using CoreUser = LightPOS.Core.Domain.User;

namespace LightPOS.Legacy.Tests
{
    public sealed class CompositionTests : IDisposable
    {
        private readonly LegacyDatabase _db = new LegacyDatabase();

        public void Dispose()
        {
            GlobalStorage.CurrentUser = null;
            _db.Dispose();
        }

        private ServiceProvider Compose() =>
            new ServiceCollection()
                .AddLightPos(System.IO.Path.Combine(_db.Folder, "LightPOS.db"))
                .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        [Fact]
        public void CompositionRoot_ResolvesTheClockAndTheCashPaymentOnly()
        {
            using var provider = Compose();

            Assert.IsType<SystemClock>(provider.GetRequiredService<IClock>());
            var currencies = provider.GetRequiredService<CurrencyManager>().Currencies;
            Assert.IsType<MoneyCurrencyImpl>(Assert.Single(currencies));
        }

        [Fact]
        public void CurrentUser_IsSharedWithTheLegacyForms()
        {
            var legacy = NickAc.LightPOS.Backend.Objects.User.CreateUser("Cashier", "pw", UserPermission.DoSale);
            NickAc.LightPOS.Backend.Data.DataManager.AddUser(legacy);
            using var provider = Compose();
            var currentUser = provider.GetRequiredService<ICurrentUser>();

            currentUser.SignIn(new CoreUser(legacy.UserId, "Cashier", "hash", LightPOS.Core.Domain.Permissions.DoSale));
            Assert.Equal(legacy.UserId, GlobalStorage.CurrentUser.UserId);
            Assert.Equal(legacy.UserId, currentUser.UserId);

            currentUser.SignOut();
            Assert.Null(GlobalStorage.CurrentUser);
            Assert.Null(currentUser.UserId);
        }
    }
}
