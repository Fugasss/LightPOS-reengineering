using System;
using System.Collections.Generic;
using LightPOS.Core.Abstractions;
using LightPOS.Core.Application;
using LightPOS.Infrastructure;
using LightPOS.Infrastructure.Payments;
using LightPOS.Infrastructure.Security;
using LightPOS.Presentation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NickAc.LightPOS.Frontend.Composition;
using Xunit;

namespace LightPOS.WinForms.Tests
{
    public sealed class CompositionTests : IDisposable
    {
        private readonly string _folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "lightpos-composition", Guid.NewGuid().ToString("N"));

        public void Dispose()
        {
            if (System.IO.Directory.Exists(_folder)) System.IO.Directory.Delete(_folder, recursive: true);
        }

        private ServiceProvider Compose(Dictionary<string, string?>? settings = null) =>
            new ServiceCollection()
                .AddLightPos(System.IO.Path.Combine(_folder, "LightPOS.db"), new ConfigurationBuilder().AddInMemoryCollection(settings ?? []).Build())
                .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        [Fact]
        public void CompositionRoot_ResolvesEveryService()
        {
            using var provider = Compose();
            using var scope = provider.CreateScope();

            Assert.IsType<SystemClock>(provider.GetRequiredService<IClock>());
            Assert.IsType<CurrentUserSession>(provider.GetRequiredService<ICurrentUser>());
            Assert.IsType<Pbkdf2PasswordHasher>(provider.GetRequiredService<IPasswordHasher>());
            Assert.IsType<WinFormsNavigator>(provider.GetRequiredService<INavigator>());
            Assert.IsType<DatabaseStartup>(scope.ServiceProvider.GetRequiredService<IApplicationStartup>());
            Assert.NotNull(scope.ServiceProvider.GetRequiredService<SaleService>());
            Assert.Equal("EUR", provider.GetRequiredService<SalesOptions>().Currency);
        }

        [Fact]
        public void PaymentTerminal_IsTheSimulatorByDefault_AndTheHttpMockOnRequest()
        {
            using (var provider = Compose())
                Assert.IsType<SimulatedPaymentGateway>(provider.GetRequiredService<IPaymentGateway>());

            using (var provider = Compose(new() { ["Payments:Terminal"] = "http", ["Payments:BaseAddress"] = "http://127.0.0.1:8080/" }))
            {
                Assert.IsType<HttpPaymentGateway>(provider.GetRequiredService<IPaymentGateway>());
                Assert.Equal(new Uri("http://127.0.0.1:8080/"), provider.GetRequiredService<HttpPaymentGatewayOptions>().BaseAddress);
            }
        }
    }
}
