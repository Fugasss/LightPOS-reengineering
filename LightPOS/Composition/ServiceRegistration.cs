using LightPOS.Core.Abstractions;
using LightPOS.Data;
using LightPOS.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using NickAc.LightPOS.Backend.Currency;
using NickAc.LightPOS.Frontend.CurrencyImpl;

namespace NickAc.LightPOS.Frontend.Composition
{
    /// <summary>The composition root of the application; <c>Program.Main</c> builds the host with it.</summary>
    public static class ServiceRegistration
    {
        /// <param name="databasePath">The resolved path of the new database (see <see cref="DatabaseLocation"/>).</param>
        public static IServiceCollection AddLightPos(this IServiceCollection services, string databasePath)
        {
            // The new data layer. The legacy forms still use NHibernate and POS.db until they move to
            // presenters in phase 6; nothing opens this database before that.
            services.AddLightPosData(databasePath);

            services.AddSingleton<IClock, SystemClock>();
            services.AddSingleton<ICurrentUser, LegacyCurrentUser>();

            // Payment methods are listed here; nothing is discovered from the working directory (S2).
            services.AddSingleton<AbstractCurrency, MoneyCurrencyImpl>();
            services.AddSingleton(provider => new CurrencyManager(provider.GetServices<AbstractCurrency>()));
            return services;
        }
    }
}
