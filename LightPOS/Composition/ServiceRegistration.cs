#nullable enable
using System;
using System.IO;
using System.Net.Http;
using LightPOS.Core.Abstractions;
using LightPOS.Core.Application;
using LightPOS.Data;
using LightPOS.Infrastructure;
using LightPOS.Infrastructure.Payments;
using LightPOS.Infrastructure.Receipts;
using LightPOS.Infrastructure.Security;
using LightPOS.Presentation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace NickAc.LightPOS.Frontend.Composition
{
    /// <summary>The composition root of the application; <c>Program.Main</c> builds the host with it.</summary>
    public static class ServiceRegistration
    {
        /// <param name="databasePath">The resolved path of the database (see <see cref="DatabaseLocation"/>).</param>
        /// <param name="configuration">
        /// Reads <c>Sales:Currency</c> (default EUR), <c>Receipts:Folder</c>, <c>Payments:Terminal</c>
        /// (<c>simulated</c>, the default, or <c>http</c>) and <c>Payments:BaseAddress</c>.
        /// </param>
        public static IServiceCollection AddLightPos(this IServiceCollection services, string databasePath, IConfiguration configuration)
        {
            ArgumentNullException.ThrowIfNull(configuration);
            var dataFolder = Path.GetDirectoryName(databasePath)!;
            services.AddLightPosData(databasePath);

            services.AddSingleton<IClock, SystemClock>();
            services.AddSingleton<ICurrentUser, CurrentUserSession>();
            services.AddSingleton<IPasswordHasher>(new Pbkdf2PasswordHasher());
            services.AddSingleton(new SalesOptions(configuration["Sales:Currency"] ?? "EUR"));
            services.AddSingleton(new ReceiptOptions
            {
                Folder = configuration["Receipts:Folder"] ?? Path.Combine(dataFolder, "receipts"),
                Currency = configuration["Sales:Currency"] ?? "EUR",
            });
            services.AddSingleton<IReceiptPrinter, FileReceiptPrinter>();
            AddPaymentTerminal(services, configuration);

            services.AddScoped<Authorizer>();
            services.AddScoped<AuditWriter>();
            services.AddSingleton(new SignInThrottleOptions());
            services.AddScoped<AuthenticationService>();
            services.AddScoped<UserService>();
            services.AddScoped<CatalogService>();
            services.AddScoped<SaleService>();

            services.AddScoped<IApplicationStartup, DatabaseStartup>();
            services.AddSingleton<INavigator, WinFormsNavigator>();
            return services;
        }

        // MOCK terminals only: the in-process simulator by default, or the LightPOS.PaymentMock service.
        private static void AddPaymentTerminal(IServiceCollection services, IConfiguration configuration)
        {
            if (string.Equals(configuration["Payments:Terminal"], "http", StringComparison.OrdinalIgnoreCase))
            {
                var options = new HttpPaymentGatewayOptions();
                if (configuration["Payments:BaseAddress"] is { } address) options.BaseAddress = new Uri(address);
                services.AddSingleton(options);
                services.AddSingleton(new HttpClient());
                services.AddSingleton<IPaymentGateway, HttpPaymentGateway>();
            }
            else
            {
                services.AddSingleton(new SimulatedTerminalOptions());
                services.AddSingleton<IPaymentGateway, SimulatedPaymentGateway>();
            }
        }
    }
}
