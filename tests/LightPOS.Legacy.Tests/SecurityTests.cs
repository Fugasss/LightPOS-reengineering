using System;
using System.CodeDom.Compiler;
using System.IO;
using System.Linq;
using Microsoft.CSharp;
using NickAc.LightPOS.Backend.Currency;
using NickAc.LightPOS.Backend.Data;
using NickAc.LightPOS.Backend.Objects;
using Xunit;

namespace LightPOS.Legacy.Tests
{
    public class SecurityTests : IDisposable
    {
        private readonly LegacyDatabase _db = new LegacyDatabase();

        public void Dispose() => _db.Dispose();

        [Fact]
        public void Legacy_NhConfig_IsABinaryFormatterStreamInTheWorkingDirectory()
        {
            var file = Path.Combine(_db.Folder, "nh.config");

            Assert.True(File.Exists(file));
            // Header of a BinaryFormatter stream: SerializedStreamHeader record (finding S1).
            var header = File.ReadAllBytes(file).Take(9).ToArray();
            Assert.Equal(new byte[] { 0x00, 0x01, 0x00, 0x00, 0x00, 0xFF, 0xFF, 0xFF, 0xFF }, header);
        }

        [Fact]
        public void Legacy_NhConfig_DecidesWhichDatabaseIsOpened()
        {
            DataManager.AddCategory(new Category { Name = "From the first database" });

            // Ask for another file in the same working directory: the cached nh.config is
            // deserialised and trusted, so the first database is opened instead.
            DataManager.DataFactory = null;
            DataManager.SessionFactory = null;
            DataManager.Initialize(new FileInfo(Path.Combine(_db.Folder, "Other.db")));

            Assert.Equal("From the first database", DataManager.GetCategories().Single().Name);
        }

        [Fact]
        public void Legacy_PaymentPlugins_AreLoadedAndRunFromTheWorkingDirectory()
        {
            var marker = Path.Combine(_db.Folder, "planted-plugin-ran.txt");
            CompilePlantedPlugin(Path.Combine(_db.Folder, "Planted.dll"), marker);

            var manager = new CurrencyManager();
            manager.LoadCurrencies();

            // Any assembly in the working directory with an AbstractCurrency subclass is loaded and
            // its Init() runs (finding S2).
            Assert.Contains(manager.Currencies, c => c.Name == "planted");
            Assert.True(File.Exists(marker));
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
