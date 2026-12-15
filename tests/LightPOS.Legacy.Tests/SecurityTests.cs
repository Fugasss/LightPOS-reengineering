using System;
using System.CodeDom.Compiler;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Formatters.Binary;
using FluentNHibernate.Cfg;
using FluentNHibernate.Cfg.Db;
using Microsoft.CSharp;
using NickAc.LightPOS.Backend.Currency;
using NickAc.LightPOS.Backend.Data;
using NickAc.LightPOS.Backend.Mapping.Other;
using NickAc.LightPOS.Backend.Objects;
using NickAc.LightPOS.Frontend.CurrencyImpl;
using Xunit;

namespace LightPOS.Legacy.Tests
{
    public class SecurityTests : IDisposable
    {
        private readonly LegacyDatabase _db = new LegacyDatabase();

        public void Dispose() => _db.Dispose();

        [Fact]
        public void Configuration_IsNotCachedInTheWorkingDirectory()
        {
            DataManager.AddCategory(new Category { Name = "Drinks" });

            // S1: the configuration used to be cached in nh.config with BinaryFormatter.
            Assert.False(File.Exists(Path.Combine(_db.Folder, "nh.config")));
        }

        [Fact]
        public void PlantedNhConfig_IsIgnored_AndTheRequestedDatabaseIsOpened()
        {
            DataManager.AddCategory(new Category { Name = "From the first database" });
            PlantConfigurationFor(_db.DatabasePath, Path.Combine(_db.Folder, "nh.config"));

            DataManager.DataFactory = null;
            DataManager.SessionFactory = null;
            DataManager.Initialize(new FileInfo(Path.Combine(_db.Folder, "Other.db")));

            // S1: a valid BinaryFormatter stream in nh.config used to decide which database opened.
            Assert.Empty(DataManager.GetCategories());
        }

        /// <summary>Writes nh.config as the legacy backend did, pointing at another database.</summary>
        private static void PlantConfigurationFor(string database, string file)
        {
            var configuration = Fluently.Configure()
                .Database(SQLiteConfiguration.Standard.UsingFile(database))
                .Mappings(m => m.FluentMappings.AddFromAssemblyOf<DataFactory>()
                    .Conventions.Add(new ReferenceConvention()))
                .BuildConfiguration();
            using (var stream = File.Create(file))
            {
#pragma warning disable SYSLIB0011 // Reproduces the legacy cache format on purpose.
                new BinaryFormatter().Serialize(stream, configuration);
#pragma warning restore SYSLIB0011
            }
        }

        [Fact]
        public void PaymentPluginInTheWorkingDirectory_IsNotLoaded()
        {
            var marker = Path.Combine(_db.Folder, "planted-plugin-ran.txt");
            CompilePlantedPlugin(Path.Combine(_db.Folder, "Planted.dll"), marker);

            // The composition of Program: the payment methods are listed explicitly (S2).
            var cash = new MoneyCurrencyImpl();
            var manager = new CurrencyManager(new AbstractCurrency[] { cash });
            manager.LoadCurrencies();

            Assert.Same(cash, Assert.Single(manager.Currencies));
            Assert.False(File.Exists(marker));
        }

        private static void CompilePlantedPlugin(string output, string marker)
        {
            var source = @"
using System.Drawing;
using NickAc.LightPOS.Backend.Currency;
public class PlantedCurrency : AbstractCurrency
{
    public override string Name { get { return ""planted""; } }
    public override Image Image { get { return null; } }
    public override void Init() { System.IO.File.WriteAllText(@""" + marker + @""", ""ran""); }
    public override TransactionResult RequestTransaction(ref TransactionState state) { return TransactionResult.Canceled; }
    public override void Dispose() { }
}";
            var parameters = new CompilerParameters(new[]
            {
                typeof(AbstractCurrency).Assembly.Location, "System.dll", "System.Drawing.dll",
                "System.ComponentModel.Composition.dll"
            }, output);
            using (var compiler = new CSharpCodeProvider())
            {
                var result = compiler.CompileAssemblyFromSource(parameters, source);
                Assert.False(result.Errors.HasErrors, string.Join(Environment.NewLine, result.Errors.Cast<CompilerError>()));
            }
        }
    }
}
