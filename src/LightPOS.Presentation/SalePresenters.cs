using LightPOS.Core.Application;
using LightPOS.Core.Domain;
using LightPOS.Core.Pricing;
using LightPOS.Core.Sales;

namespace LightPOS.Presentation;

/// <summary>
/// The point of sale: the catalogue by category, the cart and payment. The cart is changed only
/// here and only after a successful payment is it cleared.
/// </summary>
public sealed class PointOfSalePresenter : Presenter<IPointOfSaleView>
{
    public const string NoCategory = "Other";

    private readonly CatalogService _catalog;
    private readonly SaleService _sales;
    private readonly INavigator _navigator;
    private readonly SalesOptions _options;
    private readonly Cart _cart = new();
    private Dictionary<int, Product> _products = [];

    public PointOfSalePresenter(IPointOfSaleView view, CatalogService catalog, SaleService sales, INavigator navigator, SalesOptions options) : base(view)
    {
        _catalog = catalog;
        _sales = sales;
        _navigator = navigator;
        _options = options;
        On(h => View.Loaded += h, h => View.Loaded -= h, LoadAsync);
        On<int>(h => View.ProductChosen += h, h => View.ProductChosen -= h, id => { Add(id); return Task.CompletedTask; });
        On<int>(h => View.LineReduced += h, h => View.LineReduced -= h, id => { Reduce(id); return Task.CompletedTask; });
        On(h => View.PayChosen += h, h => View.PayChosen -= h, PayAsync);
    }

    public IReadOnlyList<CartLine> CartLines => _cart.Lines;

    public async Task LoadAsync()
    {
        var products = await _catalog.ListProductsAsync().ConfigureAwait(true);
        if (!products.IsSuccess)
        {
            _navigator.ShowError(products.Error!.Message);
            View.Close();
            return;
        }

        _products = products.Value.ToDictionary(p => p.Id);
        // A product without a category goes to its own group (F11: the legacy tab code threw).
        var groups = products.Value
            .GroupBy(p => p.Category?.Name ?? NoCategory)
            .OrderBy(g => g.Key == NoCategory).ThenBy(g => g.Key, StringComparer.CurrentCultureIgnoreCase)
            .Select(g => new CatalogueGroup(g.Key, g.Select(p => new ProductTile(p.Id, p.Name, Money(PriceCalculator.LineTotal(p, 1)))).ToList()))
            .ToList();
        View.ShowCatalogue(groups);
        Refresh();
    }

    public void Add(int productId)
    {
        if (!_products.TryGetValue(productId, out var product)) return;
        _cart.Add(product);
        Refresh();
    }

    public void Reduce(int productId)
    {
        var line = _cart.Lines.FirstOrDefault(l => l.ProductId == productId);
        if (line is null) return;
        if (line.Quantity > 1) _cart.SetQuantity(productId, line.Quantity - 1);
        else _cart.Remove(productId);
        Refresh();
    }

    public Task PayAsync() => RunExclusiveAsync(async () =>
    {
        if (_cart.IsEmpty) return;
        var choice = _navigator.ChoosePayment(_cart.Total);
        if (choice is null) return;

        Result<Sale> result;
        View.ShowBusy(true);
        try
        {
            if (choice == PaymentChoice.Cash)
            {
                if (_navigator.AskCashReceived(_cart.Total) is not decimal received) return;
                result = await _sales.PayCashAsync(_cart, received).ConfigureAwait(true);
            }
            else
            {
                result = await _sales.PayByCardAsync(_cart).ConfigureAwait(true);
            }
        }
        finally
        {
            View.ShowBusy(false);
        }

        if (!result.IsSuccess)
        {
            // Nothing was stored and the cart is unchanged, so the cashier can try again.
            _navigator.ShowError(result.Error!.Message);
            return;
        }

        var sale = result.Value;
        await _sales.PrintReceiptAsync(sale).ConfigureAwait(true); // Refused without PrintReceipt; the sale stands.
        _cart.Clear();
        Refresh();
        _navigator.ShowMessage(sale.Payment.Method == PaymentMethod.Cash
            ? $"Sale {sale.Id} completed. Change: {Money(sale.Payment.Change)}"
            : $"Sale {sale.Id} completed. Card reference: {sale.Payment.Reference}");
    });

    private void Refresh() => View.ShowCart(
        _cart.Lines.Select(l => new CartLineView(l.ProductId, l.Name, l.Quantity, Money(PriceCalculator.LineTotal(l.UnitPrice, l.TaxRate, 1)), Money(l.LineTotal))).ToList(),
        Money(_cart.Total),
        canPay: !_cart.IsEmpty);

    private string Money(decimal amount) => MoneyText.Format(amount, _options.Currency);
}

/// <summary>Chooses how to pay.</summary>
public sealed class PaymentPickerPresenter : Presenter<IPaymentPickerView>
{
    public const string CardMockNotice = "MOCK TERMINAL - no real payment";

    public PaymentPickerPresenter(IPaymentPickerView view, decimal total, SalesOptions options) : base(view)
    {
        ArgumentNullException.ThrowIfNull(options);
        View.ShowTotal(MoneyText.Format(total, options.Currency));
        View.ShowMockNotice(CardMockNotice);
        On<PaymentChoice>(h => View.MethodChosen += h, h => View.MethodChosen -= h, choice =>
        {
            Choice = choice;
            View.Accept(choice);
            return Task.CompletedTask;
        });
    }

    public PaymentChoice? Choice { get; private set; }
}

/// <summary>
/// Takes the cash handed over: it must be a valid amount and at least the total (F1: the legacy
/// cash window had no input and always cancelled).
/// </summary>
public sealed class CashPaymentPresenter : Presenter<ICashPaymentView>
{
    private readonly decimal _total;
    private readonly SalesOptions _options;
    private decimal? _candidate;

    public CashPaymentPresenter(ICashPaymentView view, decimal total, SalesOptions options) : base(view)
    {
        _total = total;
        _options = options;
        View.ShowTotal(MoneyText.Format(total, options.Currency));
        View.ShowFeedback("Enter the cash received.", canConfirm: false);
        On<string>(h => View.ReceivedTextChanged += h, h => View.ReceivedTextChanged -= h, text => { Check(text); return Task.CompletedTask; });
        On(h => View.ConfirmChosen += h, h => View.ConfirmChosen -= h, () => { Confirm(); return Task.CompletedTask; });
    }

    public decimal? Received { get; private set; }

    public void Check(string text)
    {
        _candidate = null;
        var parsed = PriceParser.Parse(text);
        if (!parsed.IsSuccess)
        {
            View.ShowFeedback(parsed.Error!.Message, canConfirm: false);
            return;
        }

        if (parsed.Value < _total)
        {
            View.ShowFeedback($"That is less than the total of {MoneyText.Format(_total, _options.Currency)}.", canConfirm: false);
            return;
        }

        _candidate = parsed.Value;
        View.ShowFeedback($"Change: {MoneyText.Format(parsed.Value - _total, _options.Currency)}", canConfirm: true);
    }

    public void Confirm()
    {
        if (_candidate is null) return;
        Received = _candidate;
        View.Accept();
    }
}
