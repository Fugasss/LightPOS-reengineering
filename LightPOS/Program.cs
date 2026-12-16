//
// Copyright (c) NickAc. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
//

using System;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using LightPOS.Core.Application;
using LightPOS.Data;
using LightPOS.Presentation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NickAc.LightPOS.Frontend.Composition;
using NickAc.LightPOS.Frontend.Forms.Users;

namespace NickAc.LightPOS.Frontend
{
    internal static class Program
    {
        /// <summary>
        ///     The main entry point for the application.
        /// </summary>
        // Async only for the self-test. The window path has no await before Application.Run, so it
        // runs synchronously on this STA thread, as the message loop requires.
        [STAThread]
        private static async Task<int> Main(string[] args)
        {
            if (SelfTest.IsRequested(args)) return await SelfTest.RunAsync(Console.Out).ConfigureAwait(false);

            // Keep the layout of .NET Framework 4.8, which the forms were designed for: no DPI
            // awareness (the application had no manifest) and Microsoft Sans Serif 8.25 as the
            // default font. .NET 10 would otherwise use system DPI awareness and Segoe UI 9, which
            // changes the size of every control that does not set its own font.
            Application.SetHighDpiMode(HighDpiMode.DpiUnaware);
            Application.SetDefaultFont(new Font(new FontFamily("Microsoft Sans Serif"), 8.25f));
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // Settings come from appsettings.json next to the executable, then
            // environment variables such as Payments__Terminal, then the command line, for example
            // "LightPOS.exe --Payments:Terminal=http" to use the terminal of docker-compose.yml.
            var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
            {
                Args = args,
                ContentRootPath = AppContext.BaseDirectory,
            });
            var databasePath = DatabaseLocation.Resolve(
                builder.Configuration[DatabaseLocation.ConfigurationKey],
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
            ErrorReporting.Install(Path.Combine(Path.GetDirectoryName(databasePath)!, "logs"));
            builder.Services.AddLightPos(databasePath, builder.Configuration);
            using var host = builder.Build();

            // One message loop on this thread; every other window is a modal dialog (A5).
            using var scope = host.Services.CreateScope();
            using var login = new UserLoginForm();
            var services = scope.ServiceProvider;
            _ = new LoginPresenter(login, services.GetRequiredService<UserService>(), services.GetRequiredService<AuthenticationService>(),
                services.GetRequiredService<INavigator>(), services.GetRequiredService<IApplicationStartup>());
            Application.Run(login);
            return 0;
        }
    }
}
