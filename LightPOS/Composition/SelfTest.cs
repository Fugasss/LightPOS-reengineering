#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LightPOS.Core.Application;
using LightPOS.Core.Domain;
using LightPOS.Core.Sales;
using LightPOS.Presentation;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace NickAc.LightPOS.Frontend.Composition
{
    /// <summary>
    /// "LightPOS.exe --self-test": composes the application as <c>Program.Main</c> does, migrates a
    /// new database in a temporary folder, makes one sale with the in-process MOCK card terminal and
    /// writes its receipt, then deletes the folder. Exit code 0 means every step worked. The release
    /// job runs it on both published forms before anything is uploaded.
    /// </summary>
    internal static class SelfTest
    {
        public const string Argument = "--self-test";

        public static async Task<int> RunAsync(TextWriter output, CancellationToken cancellationToken = default)
        {
            var folder = Path.Combine(Path.GetTempPath(), "lightpos-self-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                var configuration = new ConfigurationBuilder()
                    .AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["Payments:Terminal"] = "simulated",
                        ["Receipts:Folder"] = Path.Combine(folder, "receipts"),
                    })
                    .Build();
                var services = new ServiceCollection();
                services.AddLightPos(Path.Combine(folder, "LightPOS.db"), configuration);
                await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

                // One scope per step, like one window per step in the application.
                await InScopeAsync<IApplicationStartup>(provider, s => s.InitializeAsync(cancellationToken));
                await Expect(provider, (UserService s) => s.CreateFirstAdministratorAsync("Self-test", "self-test-password", cancellationToken), "create the administrator");
                await Expect(provider, (AuthenticationService s) => s.SignInAsync("Self-test", "self-test-password", cancellationToken), "sign in");
                var product = await Expect(provider, (CatalogService s) => s.CreateProductAsync("0000000000000", "Self-test item", 1.50m, null, cancellationToken), "create a product");
                var cart = new Cart();
                cart.Add(product, 2);
                var sale = await Expect(provider, (SaleService s) => s.PayByCardAsync(cart, cancellationToken), "pay by card (MOCK terminal)");
                await Expect(provider, (SaleService s) => s.PrintReceiptAsync(sale, cancellationToken), "write the receipt (MOCK printer)");

                var receipts = Directory.GetFiles(Path.Combine(folder, "receipts"));
                if (receipts.Length != 1) throw new InvalidOperationException($"Expected one receipt file, found {receipts.Length}.");

                await output.WriteLineAsync(string.Create(CultureInfo.InvariantCulture, $"LightPOS {System.Windows.Forms.Application.ProductVersion} self-test passed: sale {sale.Id}, total {sale.Total:0.00}, receipt written.")).ConfigureAwait(false);
                return 0;
            }
            catch (Exception ex)
            {
                // Any failure, expected or not, must end in exit code 1 with the reason on the output.
                await output.WriteLineAsync("LightPOS self-test failed: " + ex).ConfigureAwait(false);
                return 1;
            }
            finally
            {
                SqliteConnection.ClearAllPools();
                try { Directory.Delete(folder, recursive: true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        public static bool IsRequested(IEnumerable<string> args) => args.Contains(Argument, StringComparer.OrdinalIgnoreCase);

        private static async Task InScopeAsync<TService>(IServiceProvider provider, Func<TService, Task> action)
            where TService : notnull
        {
            await using var scope = provider.CreateAsyncScope();
            await action(scope.ServiceProvider.GetRequiredService<TService>()).ConfigureAwait(false);
        }

        private static async Task<T> Expect<TService, T>(IServiceProvider provider, Func<TService, Task<Result<T>>> action, string step)
            where TService : notnull
        {
            await using var scope = provider.CreateAsyncScope();
            var result = await action(scope.ServiceProvider.GetRequiredService<TService>()).ConfigureAwait(false);
            return result.IsSuccess ? result.Value : throw new InvalidOperationException($"Could not {step}: {result.Error!.Message}");
        }

        private static async Task Expect<TService>(IServiceProvider provider, Func<TService, Task<Result>> action, string step)
            where TService : notnull
        {
            await using var scope = provider.CreateAsyncScope();
            var result = await action(scope.ServiceProvider.GetRequiredService<TService>()).ConfigureAwait(false);
            if (!result.IsSuccess) throw new InvalidOperationException($"Could not {step}: {result.Error!.Message}");
        }
    }
}
