//
// Copyright (c) NickAc. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
//

using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using LightPOS.Data;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NickAc.LightPOS.Backend.Data;
using NickAc.LightPOS.Backend.Utils;
using NickAc.LightPOS.Frontend.Composition;
using NickAc.LightPOS.Frontend.Forms.Users;
using CurrencyManager = NickAc.LightPOS.Backend.Currency.CurrencyManager;

namespace NickAc.LightPOS.Frontend
{
    internal static class Program
    {
        /// <summary>
        ///     The main entry point for the application.
        /// </summary>
        [STAThread]
        private static void Main()
        {
            // Keep the layout of .NET Framework 4.8, which the forms were designed for: no DPI
            // awareness (the application had no manifest) and Microsoft Sans Serif 8.25 as the
            // default font. .NET 10 would otherwise use system DPI awareness and Segoe UI 9, which
            // changes the size of every control that does not set its own font.
            Application.SetHighDpiMode(HighDpiMode.DpiUnaware);
            Application.SetDefaultFont(new Font(new FontFamily("Microsoft Sans Serif"), 8.25f));

            var builder = Host.CreateApplicationBuilder();
            var databasePath = DatabaseLocation.Resolve(
                builder.Configuration[DatabaseLocation.ConfigurationKey],
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
            builder.Services.AddLightPos(databasePath);
            using var host = builder.Build();

            // The legacy forms still read the payment methods from GlobalStorage; they get the
            // ones composed in ServiceRegistration until they move to presenters (phase 6).
            GlobalStorage.CurrencyManager = host.Services.GetRequiredService<CurrencyManager>();
            GlobalStorage.CurrencyManager.LoadCurrencies();

            //Do winforms stuff
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new UserLoginForm());

            // Disposing the host disposes the payment methods it created.
        }

        public static void CreateGenericProducts()
        {
#if NDB
            var catgories = new[] {"Drink", "General"};
            var barcode = 0;
            foreach (var prodName in catgories)
            {
                var cat = new Category
                {
                    Name = prodName,
                    Tax = 0.23m
                };
                DataManager.AddCategory(cat);
                const decimal incrementPrice = 0.1m;
                var basePrice = 0.5m;
                for (var i = 1; i <= 5; i++)
                {
                    DataManager.AddProduct(new Product
                    {
                        Barcode = barcode.ToString(),
                        Category = cat,
                        Name = $"{prodName} #{i}",
                        Price = basePrice,
                        UnitPrice = basePrice
                    });

                    basePrice += incrementPrice;
                    barcode++;
                }
            }
#endif
        }

        public static void InitializeDatabase()
        {
            DataManager.Initialize(new FileInfo("POS.db"));
            CreateGenericProducts();
        }
    }
}
