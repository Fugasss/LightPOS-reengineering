using System;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NickAc.LightPOS.Backend.Currency;
using NickAc.LightPOS.Backend.Data;
using NickAc.LightPOS.Backend.Objects;
using Xunit;

namespace LightPOS.Legacy.Tests
{
    public sealed class SecurityTests : IDisposable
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
            // .NET 10 has no BinaryFormatter, so the file only carries the header of such a stream;
            // the test that planted a real configuration ran on .NET Framework in phase 2.1
            // (docs/evidence/phase2/s1-failing-tests.txt).
            var planted = Path.Combine(_db.Folder, "nh.config");
            File.WriteAllBytes(planted, new byte[] { 0x00, 0x01, 0x00, 0x00, 0x00, 0xFF, 0xFF, 0xFF, 0xFF, 0x01 });

            DataManager.DataFactory = null;
            DataManager.SessionFactory = null;
            DataManager.Initialize(new FileInfo(Path.Combine(_db.Folder, "Other.db")));

            Assert.Empty(DataManager.GetCategories());
            Assert.Equal(10, new FileInfo(planted).Length);
        }

        [Fact]
        public void PaymentPluginInTheWorkingDirectory_IsNotLoaded()
        {
            var marker = Path.Combine(_db.Folder, "planted-plugin-ran.txt");
            CompilePlantedPlugin(Path.Combine(_db.Folder, "Planted.dll"), marker);

            // The composition of Program: the payment methods are listed explicitly (S2).
            var cash = new ListedCurrency();
            var manager = new CurrencyManager(new AbstractCurrency[] { cash });
            manager.LoadCurrencies();

            Assert.Same(cash, Assert.Single(manager.Currencies));
            Assert.False(File.Exists(marker));
        }

        private sealed class ListedCurrency : AbstractCurrency
        {
            public override string Name => "listed";

            public override System.Drawing.Image Image => null!;

            public override void Init()
            {
            }

            public override TransactionResult RequestTransaction(ref TransactionState state) => TransactionResult.Canceled;

            public override void Dispose()
            {
            }
        }

        private static void CompilePlantedPlugin(string output, string marker)
        {
            var source = @"
using System.Drawing;
using NickAc.LightPOS.Backend.Currency;
public class PlantedCurrency : AbstractCurrency
{
    public override string Name => ""planted"";
    public override Image Image => null;
    public override void Init() => System.IO.File.WriteAllText(@""" + marker + @""", ""ran"");
    public override TransactionResult RequestTransaction(ref TransactionState state) => TransactionResult.Canceled;
    public override void Dispose() { }
}";
            var trusted = (AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string ?? string.Empty).Split(Path.PathSeparator);
            var references = trusted.Append(typeof(AbstractCurrency).Assembly.Location)
                .Select(path => MetadataReference.CreateFromFile(path));
            var compilation = CSharpCompilation.Create("Planted", new[] { CSharpSyntaxTree.ParseText(source) },
                references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            var result = compilation.Emit(output);
            Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics));
        }
    }
}
