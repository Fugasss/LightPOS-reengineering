using System.Globalization;
using System.Text;
using LightPOS.Core.Abstractions;
using LightPOS.Core.Sales;

namespace LightPOS.Infrastructure.Receipts;

public sealed class ReceiptOptions
{
    /// <summary>Folder of the receipt files; the application sets %LOCALAPPDATA%\LightPOS\receipts.</summary>
    public required string Folder { get; set; }

    public string ShopName { get; set; } = "LightPOS";

    public string Currency { get; set; } = "EUR";
}

/// <summary>
/// MOCK printer: writes each receipt as a text file instead of printing it. A receipt is not a
/// fiscal document, and says so in its first line.
/// </summary>
public sealed class FileReceiptPrinter(ReceiptOptions options) : IReceiptPrinter
{
    public const string MockNotice = "MOCK RECEIPT - not a fiscal document";
    private const int Width = 44;

    public async Task PrintAsync(Sale sale, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sale);
        Directory.CreateDirectory(options.Folder);
        var path = Path.Combine(options.Folder, string.Create(CultureInfo.InvariantCulture,
            $"receipt-{sale.Id:000000}-{sale.CreatedAtUtc:yyyyMMddHHmmss}.txt"));
        var temporary = path + ".tmp";
        await File.WriteAllTextAsync(temporary, Render(sale), new UTF8Encoding(false), cancellationToken).ConfigureAwait(false);
        File.Move(temporary, path, overwrite: true);
    }

    /// <summary>The text of a receipt; amounts use a dot and two decimals.</summary>
    public string Render(Sale sale)
    {
        ArgumentNullException.ThrowIfNull(sale);
        var c = CultureInfo.InvariantCulture;
        var text = new StringBuilder();
        text.AppendLine(MockNotice);
        text.AppendLine(options.ShopName);
        text.AppendLine(string.Create(c, $"Sale {sale.Id}  {sale.CreatedAtUtc:yyyy-MM-dd HH:mm} UTC"));
        text.AppendLine(string.Create(c, $"Cashier: {sale.CashierName}"));
        text.AppendLine(new string('-', Width));
        foreach (var line in sale.Lines)
        {
            text.AppendLine(line.ProductName.Length > Width ? line.ProductName[..Width] : line.ProductName);
            Row(text, string.Create(c, $"  {line.Quantity} x {line.UnitPrice:0.00} + {line.TaxRate * 100m:0.##} % tax"), line.LineTotal);
        }

        text.AppendLine(new string('-', Width));
        Row(text, $"TOTAL {options.Currency}", sale.Total);
        Row(text, $"Paid ({sale.Payment.Method})", sale.Payment.Received);
        if (sale.Payment.Method == PaymentMethod.Cash) Row(text, "Change", sale.Payment.Change);
        if (sale.Payment.Reference is not null) text.AppendLine(string.Create(c, $"Card reference: {sale.Payment.Reference}"));
        return text.ToString();
    }

    private static void Row(StringBuilder text, string label, decimal amount)
    {
        var value = amount.ToString("0.00", CultureInfo.InvariantCulture);
        text.AppendLine(label.PadRight(Math.Max(label.Length + 1, Width - value.Length)) + value);
    }
}
