using System;
using System.IO;
using System.Threading.Tasks;
using NickAc.LightPOS.Frontend.Composition;
using Xunit;

namespace LightPOS.WinForms.Tests
{
    /// <summary>The check that the release job runs on every published form before uploading it.</summary>
    public sealed class SelfTestTests
    {
        [Fact]
        public async Task SelfTest_ComposesMigratesSellsAndPasses()
        {
            using var output = new StringWriter();

            var exitCode = await SelfTest.RunAsync(output, TestContext.Current.CancellationToken);

            Assert.True(exitCode == 0, output.ToString());
            Assert.Contains("self-test passed: sale 1, total 3.00, receipt written.", output.ToString(), StringComparison.Ordinal);
        }

        [Theory]
        [InlineData(new[] { "--self-test" }, true)]
        [InlineData(new[] { "--SELF-TEST" }, true)]
        [InlineData(new[] { "--Payments:Terminal=http" }, false)]
        [InlineData(new string[0], false)]
        public void SelfTest_IsRequestedOnlyByItsArgument(string[] args, bool expected) =>
            Assert.Equal(expected, SelfTest.IsRequested(args));
    }
}
