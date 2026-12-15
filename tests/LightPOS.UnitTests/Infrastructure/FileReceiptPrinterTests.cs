using LightPOS.Core.Domain;
using LightPOS.Core.Sales;
using LightPOS.Infrastructure.Receipts;
using Xunit;

namespace LightPOS.UnitTests.Infrastructure;

public sealed class FileReceiptPrinterTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "lightpos-receipts", Guid.NewGuid().ToString("N"));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    private static Sale CashSale()
    {
        var cart = new Cart();
        cart.Add(new Product(1, "111", "Water", 1.50m, new Category(1, "Drinks", 0.23m)), 2);
        cart.Add(new Product(5, "555", "Gift bag", 2.00m, null));
        return Sale.Complete(cart, new DateTimeOffset(2026, 12, 16, 9, 5, 0, TimeSpan.Zero), new User(2, "Cashier", "h", Permissions.DoSale), Payment.Cash(cart.Total, 10m))
            .WithId(42);
    }

    [Fact]
    public async Task Print_WritesAMockReceiptFile()
    {
        var printer = new FileReceiptPrinter(new ReceiptOptions { Folder = _folder });

        await printer.PrintAsync(CashSale(), Ct);

        var file = Assert.Single(Directory.GetFiles(_folder));
        Assert.Equal("receipt-000042-20261216090500.txt", Path.GetFileName(file));
        var lines = await File.ReadAllLinesAsync(file, Ct);
        Assert.Equal(FileReceiptPrinter.MockNotice, lines[0]);
        Assert.Contains(lines, l => l.StartsWith("TOTAL EUR", StringComparison.Ordinal) && l.EndsWith("5.69", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.StartsWith("Change", StringComparison.Ordinal) && l.EndsWith("4.31", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.Contains("2 x 1.50 + 23 % tax", StringComparison.Ordinal) && l.EndsWith("3.69", StringComparison.Ordinal));
        Assert.Contains("Cashier: Cashier", lines);
    }

    [Fact]
    public void Render_ForACardPayment_ShowsTheReferenceAndNoChange()
    {
        var cart = new Cart();
        cart.Add(new Product(1, "111", "Water", 1.50m, null));
        var sale = Sale.Complete(cart, new DateTimeOffset(2026, 12, 16, 9, 5, 0, TimeSpan.Zero), new User(2, "Cashier", "h", Permissions.DoSale), Payment.Card(1.50m, "MOCK-123"));

        var text = new FileReceiptPrinter(new ReceiptOptions { Folder = _folder }).Render(sale);

        Assert.Contains("Card reference: MOCK-123", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Change", text, StringComparison.Ordinal);
    }
}
