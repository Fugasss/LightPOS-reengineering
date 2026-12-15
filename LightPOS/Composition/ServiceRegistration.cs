using LightPOS.Core.Abstractions;
using LightPOS.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using NickAc.LightPOS.Backend.Currency;
using NickAc.LightPOS.Frontend.CurrencyImpl;

namespace NickAc.LightPOS.Frontend.Composition
{
    /// <summary>The composition root of the application; <c>Program.Main</c> builds the host with it.</summary>
    public static class ServiceRegistration
    {
        public static IServiceCollection AddLightPos(this IServiceCollection services)
        {
            services.AddSingleton<IClock, SystemClock>();
            services.AddSingleton<ICurrentUser, LegacyCurrentUser>();

            // Payment methods are listed here; nothing is discovered from the working directory (S2).
            services.AddSingleton<AbstractCurrency, MoneyCurrencyImpl>();
            services.AddSingleton(provider => new CurrencyManager(provider.GetServices<AbstractCurrency>()));
            return services;
        }
    }
}
