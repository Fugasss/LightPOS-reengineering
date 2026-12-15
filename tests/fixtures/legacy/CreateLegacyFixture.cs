// Creates a synthetic legacy database (POS.db) through the legacy backend, using the same
// DataManager calls as the forms of the application. Compiled and run by
// scripts/create-legacy-fixture.ps1; it is not part of the solution.
//
// All data is synthetic. Passwords are listed in tests/fixtures/legacy/README.md.

using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using System.IO;
using System.Linq;
using NickAc.LightPOS.Backend.Data;
using NickAc.LightPOS.Backend.Objects;

internal static class CreateLegacyFixture
{
    private static int Main(string[] args)
    {
        // Stable, English output whatever the regional settings of the machine.
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

        var dbPath = Path.GetFullPath(args.Length > 0 ? args[0] : "POS.db");
        if (File.Exists(dbPath))
        {
            Console.Error.WriteLine("Refusing to overwrite an existing file: " + Path.GetFileName(dbPath));
            return 2;
        }

        DataManager.Initialize(new FileInfo(dbPath));
        Console.WriteLine("schema created");

        var admin = User.CreateUser("Administrator", "admin-fixture-1", UserPermission.All);
        var cashier = User.CreateUser("Cashier", "cashier-fixture-1",
            UserPermission.DoSale | UserPermission.PrintReceipt);
        var clerk = User.CreateUser("Stock clerk", "clerk-fixture-1",
            UserPermission.CreateProducts | UserPermission.ModifyProducts | UserPermission.RemoveProducts);
        foreach (var u in new[] { admin, cashier, clerk })
        {
            DataManager.AddUser(u);
            Console.WriteLine("user: " + u.UserName + " id=" + u.UserId + " permissions=" + u.Permissions);
        }

        DataManager.LogAction(admin, UserAction.Action.Login, "");
        DataManager.LogAction(admin, UserAction.Action.CreateUser, cashier.UserName);
        DataManager.LogAction(admin, UserAction.Action.CreateUser, clerk.UserName);

        var drinks = new Category { Name = "Drinks", Tax = 0.23m };
        var bakery = new Category { Name = "Bakery", Tax = 0.06m };
        foreach (var c in new[] { drinks, bakery })
        {
            DataManager.AddCategory(c);
            DataManager.LogAction(admin, UserAction.Action.CreateCategory, c.Name);
            Console.WriteLine("category: " + c.Name + " id=" + c.Id + " tax=" + c.Tax);
        }

        var products = new List<Product>
        {
            new Product { Barcode = "5900000000011", Name = "Still water 0.5 l", Category = drinks, UnitPrice = 1.50m, Price = 1.50m },
            new Product { Barcode = "5900000000028", Name = "Orange juice 1 l", Category = drinks, UnitPrice = 3.99m, Price = 3.99m },
            new Product { Barcode = "5900000000035", Name = "Bread roll", Category = bakery, UnitPrice = 0.45m, Price = 0.45m },
            new Product { Barcode = "5900000000042", Name = "Croissant", Category = bakery, UnitPrice = 1.25m, Price = 1.25m },
            // No category: the legacy price calculation returns 1 for it (finding F4).
            new Product { Barcode = "5900000000059", Name = "Gift bag", Category = null, UnitPrice = 2.00m, Price = 2.00m }
        };
        foreach (var p in products)
        {
            if (p.Category == null)
                AddProductWithoutCategory(p);
            else
                DataManager.AddProduct(p);
            DataManager.LogAction(clerk, UserAction.Action.CreateProduct, p.Name);
            Console.WriteLine("product: " + p.Name + " id=" + p.Id + " unit price=" + p.UnitPrice);
        }

        DataManager.LogAction(admin, UserAction.Action.LogOut, "");
        DataManager.LogAction(cashier, UserAction.Action.Login, "");

        // 1: the application path. The login form takes the user from GetUsers(), whose Sales
        //    collection is lazy, and the sale form uses GlobalStorage.DefaultCustomer.
        TrySale("1 application path: user from GetUsers(), default customer",
            () => DataManager.GetUsers().First(u => u.UserId == cashier.UserId),
            () => new Customer { Id = -1, Name = "generic_customer" });
        // 2: the same, but with the user's sales loaded, to isolate the default customer (F2).
        TrySale("2 user from GetUserWithSales(), default customer",
            () => DataManager.GetUserWithSales(cashier.UserId),
            () => new Customer { Id = -1, Name = "generic_customer" });
        // 3: both worked around: a new customer with an initialised Sales list.
        TrySale("3 user from GetUserWithSales(), new customer with a Sales list",
            () => DataManager.GetUserWithSales(cashier.UserId),
            () => new Customer { Name = "generic_customer", Sales = new List<Sale>() });

        PrintCounts(dbPath);
        return 0;
    }

    // DataManager.AddProduct saves p.Category first and throws for a product without one,
    // so the uncategorised product is saved directly, as an edit in a later version could do.
    private static void AddProductWithoutCategory(Product p)
    {
        using (DataManager.SessionFactory.OpenSessionWithTransaction(out var session))
        {
            session.SaveOrUpdate(p);
        }
    }

    private static void TrySale(string label, Func<User> loadUser, Func<Customer> customer)
    {
        try
        {
            // The point of sale form loads the catalogue with GetProducts(), which fetches the
            // categories eagerly; GetProduct(barcode) does not, and pricing its result fails.
            var catalogue = DataManager.GetProducts();
            var water = catalogue.First(p => p.Barcode == "5900000000011");
            var roll = catalogue.First(p => p.Barcode == "5900000000035");
            water.Quantity = 2;
            roll.Quantity = 3;
            var user = loadUser();
            var total = DataManager.CalculateTotal(new[] { water, roll });
            var sale = DataManager.CreateSale(customer(), user, Math.Ceiling(total), water, roll);
            DataManager.AddSale(sale);
            DataManager.LogAction(user, UserAction.Action.UserSale, "");
            Console.WriteLine("sale stored: " + label + " id=" + sale.Id + " total=" + sale.TotalPrice +
                              " paid=" + sale.PaidPrice + " change=" + sale.ChangePrice);
        }
        catch (Exception ex)
        {
            Console.WriteLine("sale failed: " + label);
            for (var e = ex; e != null; e = e.InnerException)
                Console.WriteLine("  " + e.GetType().FullName + ": " + e.Message);
        }
    }

    private static void PrintCounts(string dbPath)
    {
        using (var conn = new SQLiteConnection("Data Source=" + dbPath + ";Read Only=True"))
        {
            conn.Open();
            var tables = new List<string>();
            using (var cmd = new SQLiteCommand("SELECT name FROM sqlite_master WHERE type='table' ORDER BY name", conn))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) tables.Add(r.GetString(0));
            foreach (var t in tables)
                using (var cmd = new SQLiteCommand("SELECT COUNT(*) FROM \"" + t + "\"", conn))
                    Console.WriteLine("rows: " + t + " = " + cmd.ExecuteScalar());
        }
    }
}
