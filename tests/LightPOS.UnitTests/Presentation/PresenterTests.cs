using LightPOS.Core.Abstractions;
using LightPOS.Core.Application;
using LightPOS.Core.Domain;
using LightPOS.Presentation;
using LightPOS.UnitTests.Fakes;
using Xunit;

namespace LightPOS.UnitTests.Presentation;

public sealed class PresenterTests
{
    private readonly ServiceFixture _f = new();
    private readonly FakeNavigator _nav = new();
    private readonly FakeReceiptPrinter _printer = new();
    private static readonly SalesOptions Eur = new("EUR");

    private CatalogService Catalog => new(_f.Store, _f.Store, _f.Authorizer, _f.Audit, _f.Store);

    private SaleService Sales(CardPaymentStatus card = CardPaymentStatus.Approved) =>
        new(_f.Store, _f.Authorizer, _f.Audit, _f.Store, _f.Clock, new FakeGateway(card), _printer, Eur);

    private void SeedCatalogue()
    {
        var drinks = new Category(1, "Drinks", 0.23m);
        _f.Store.Categories.Add(drinks);
        _f.Store.Products.Add(new Product(10, "111", "Water", 1.50m, drinks));
        _f.Store.Products.Add(new Product(11, "555", "Gift bag", 2.00m, null));
    }

    [Fact]
    public async Task Login_FirstRunWithoutAdministrator_ClosesTheWindow()
    {
        var view = new FakeLoginView();

        await new LoginPresenter(view, _f.Users, _f.Authentication, _nav, new NoStartup()).LoadAsync();

        Assert.True(view.IsClosed);
    }

    [Fact]
    public async Task Login_ListsUsersAfterStartup_AndSignsInOnTheRightPassword()
    {
        _f.Seed(1, "Admin", Permissions.All);
        var view = new FakeLoginView();
        var startup = new NoStartup();
        var presenter = new LoginPresenter(view, _f.Users, _f.Authentication, _nav, startup);
        int? signedInDuringMenu = null;
        _nav.OnMainMenu = () => signedInDuringMenu = _f.CurrentUser.UserId;
        _nav.Passwords.Enqueue("wrong");
        _nav.Passwords.Enqueue("secret");

        await presenter.LoadAsync();
        await presenter.SignInAsync(1);

        Assert.Equal(1, startup.Calls);
        Assert.Equal(["Admin"], view.Users.Select(u => u.Name));
        Assert.Equal([null, "The user name or the password is wrong."], _nav.PasswordProblems);
        Assert.Equal(1, signedInDuringMenu);
        Assert.Null(_f.CurrentUser.UserId); // signed out when the menu closed
        Assert.False(view.Away);
    }

    [Fact]
    public async Task Login_CancelledPassword_OpensNothing()
    {
        _f.Seed(1, "Admin", Permissions.All);
        var presenter = new LoginPresenter(new FakeLoginView(), _f.Users, _f.Authentication, _nav, new NoStartup());

        await presenter.SignInAsync(1);

        Assert.Empty(_nav.Opened);
    }

    [Fact]
    public void ClosedView_LosesItsSubscriptions()
    {
        var view = new FakeLoginView();
        _ = new LoginPresenter(view, _f.Users, _f.Authentication, _nav, new NoStartup());
        Assert.True(view.HasSubscribers);

        view.Close();

        Assert.False(view.HasSubscribers);
    }

    [Fact]
    public async Task MainMenu_OffersOnlyWhatTheUserMayDo()
    {
        _f.SignInAs(Permissions.DoSale, name: "Cashier");
        var view = new FakeMenuView();
        var presenter = new MainMenuPresenter(view, _f.Authentication, _nav);

        await presenter.LoadAsync();
        view.RaiseSell();

        Assert.Equal(("Cashier", true, false), (view.UserName, view.Sell, view.Manage));
        Assert.Equal(["pos"], _nav.Opened);
    }

    [Fact]
    public async Task PointOfSale_GroupsProductsWithoutCategory_AndShowsGrossPrices()
    {
        SeedCatalogue();
        _f.SignInAs(Permissions.DoSale);
        var view = new FakePosView();

        await new PointOfSalePresenter(view, Catalog, Sales(), _nav, Eur).LoadAsync();

        // F11: the legacy tab code threw on a product without a category.
        Assert.Equal(["Drinks", PointOfSalePresenter.NoCategory], view.Groups.Select(g => g.Name));
        Assert.Equal("1.85 EUR", view.Groups[0].Products.Single().PriceText);
        Assert.Equal("2.00 EUR", view.Groups[1].Products.Single().PriceText);
        Assert.False(view.CanPay);
    }

    [Fact]
    public async Task PointOfSale_CashSale_StoresTheSaleAndClearsTheCart()
    {
        SeedCatalogue();
        _f.SignInAs(Permissions.DoSale | Permissions.PrintReceipt);
        var view = new FakePosView();
        var presenter = new PointOfSalePresenter(view, Catalog, Sales(), _nav, Eur);
        await presenter.LoadAsync();
        presenter.Add(10);
        presenter.Add(10);
        presenter.Add(11);
        Assert.Equal(("5.69 EUR", true), (view.Total, view.CanPay));
        _nav.Payment = PaymentChoice.Cash;
        _nav.Cash = 10m;

        await presenter.PayAsync();

        var sale = Assert.Single(_f.Store.Sales);
        Assert.Equal((5.69m, 10m, 4.31m), (sale.Payment.Amount, sale.Payment.Received, sale.Payment.Change));
        Assert.Single(_printer.Printed);
        Assert.Empty(view.Lines);
        Assert.Contains("Change: 4.31 EUR", Assert.Single(_nav.Messages), StringComparison.Ordinal);
    }

    [Fact]
    public async Task PointOfSale_DeclinedCard_KeepsTheCartAndStoresNothing()
    {
        SeedCatalogue();
        _f.SignInAs(Permissions.DoSale);
        var view = new FakePosView();
        var presenter = new PointOfSalePresenter(view, Catalog, Sales(CardPaymentStatus.Declined), _nav, Eur);
        await presenter.LoadAsync();
        presenter.Add(10);
        _nav.Payment = PaymentChoice.Card;

        await presenter.PayAsync();

        Assert.Empty(_f.Store.Sales);
        Assert.Single(view.Lines);
        Assert.Single(_nav.Errors);
    }

    [Fact]
    public async Task PointOfSale_SecondPayClick_WhileTheFirstRuns_IsIgnored()
    {
        SeedCatalogue();
        _f.SignInAs(Permissions.DoSale);
        var presenter = new PointOfSalePresenter(new FakePosView(), Catalog, Sales(), _nav, Eur);
        await presenter.LoadAsync();
        presenter.Add(10);
        _nav.Cash = 5m;
        Task? second = null;
        _nav.OnChoosePayment = () => second ??= presenter.PayAsync();

        await presenter.PayAsync();
        await second!;

        Assert.Single(_f.Store.Sales);
    }

    [Fact]
    public async Task PointOfSale_ReduceTakesOneUnitBack()
    {
        SeedCatalogue();
        _f.SignInAs(Permissions.DoSale);
        var presenter = new PointOfSalePresenter(new FakePosView(), Catalog, Sales(), _nav, Eur);
        await presenter.LoadAsync();
        presenter.Add(10);
        presenter.Add(10);

        presenter.Reduce(10);
        Assert.Equal(1, presenter.CartLines.Single().Quantity);
        presenter.Reduce(10);
        Assert.Empty(presenter.CartLines);
    }

    [Theory]
    [InlineData("", false, "Enter a price.")]
    [InlineData("5", false, "less than the total")]
    [InlineData("1,000.00", false, "digits")]
    [InlineData("10", true, "Change: 4.31 EUR")]
    [InlineData("10,00", true, "Change: 4.31 EUR")]
    public void CashPayment_ValidatesTheAmountAndShowsTheChange(string text, bool canConfirm, string feedback)
    {
        // F1: the legacy cash window had no input and always cancelled the payment.
        var view = new FakeCashView();
        var presenter = new CashPaymentPresenter(view, 5.69m, Eur);

        presenter.Check(text);
        presenter.Confirm();

        Assert.Equal("5.69 EUR", view.Total);
        Assert.Equal(canConfirm, view.CanConfirm);
        Assert.Contains(feedback, view.Feedback, StringComparison.Ordinal);
        Assert.Equal(canConfirm, view.Accepted);
        Assert.Equal(canConfirm ? 10m : null, presenter.Received);
    }

    [Fact]
    public async Task ProductEditor_CommaPrice_IsStoredAsOneFifty_AndAuditedWithTheName()
    {
        _f.SignInAs(Permissions.CreateProducts);
        _f.Store.Categories.Add(new Category(1, "Drinks", 0.23m));
        var view = new FakeProductView { Barcode = "111", ProductName = "Water", PriceText = "1,50", CategoryId = 1 };
        var presenter = new ProductEditorPresenter(view, Catalog, _nav);
        await presenter.LoadCategoriesAsync();

        presenter.CheckPrice("1,50");
        await presenter.SaveAsync();

        // F3: the legacy form stored 150; F6: the audit carries the saved name.
        Assert.Null(view.ErrorsShown[ProductField.Price]);
        Assert.Equal(1.50m, _f.Store.Products.Single().UnitPrice);
        Assert.Equal("Water (111)", _f.Store.Audit.Single().Description);
        Assert.True(view.Cleared);
        Assert.Equal([ProductEditorPresenter.NoCategory, "Drinks"], view.Categories.Select(c => c.Name));
    }

    [Fact]
    public async Task ProductEditor_DuplicateBarcode_IsShownOnTheBarcode()
    {
        _f.SignInAs(Permissions.CreateProducts);
        _f.Store.Products.Add(new Product(10, "111", "Water", 1.50m, null));
        var view = new FakeProductView { Barcode = "111", ProductName = "Other", PriceText = "2" };

        await new ProductEditorPresenter(view, Catalog, _nav).SaveAsync();

        // F8: the legacy form only showed an icon, and the save then failed on a background thread.
        Assert.Contains("Water", view.ErrorsShown[ProductField.Barcode], StringComparison.Ordinal);
        Assert.Single(_f.Store.Products);
    }

    [Fact]
    public async Task ProductEditor_InvalidPrice_IsNotSent()
    {
        _f.SignInAs(Permissions.CreateProducts);
        var view = new FakeProductView { Barcode = "111", ProductName = "Water", PriceText = "1.555" };

        await new ProductEditorPresenter(view, Catalog, _nav).SaveAsync();

        Assert.NotNull(view.ErrorsShown[ProductField.Price]);
        Assert.Empty(_f.Store.Products);
    }

    [Fact]
    public async Task UserEditor_OffersDeactivate_ForAnotherUserOnce_ItIsKnown()
    {
        // F5: the legacy window decided before the user was set and never offered it.
        _f.SignInAs(Permissions.All);
        _f.Seed(2, "Cashier", Permissions.DoSale);
        var view = new FakeUserEditorView();

        await new UserEditorPresenter(view, _f.Users, _f.Authentication, UserEditorMode.Edit, 2).LoadAsync();

        Assert.True(view.DeactivateAvailable);
        Assert.Equal(("Cashier", Permissions.DoSale), (view.UserName, view.SelectedPermissions));
    }

    [Fact]
    public async Task UserEditor_ForOneself_OffersNoDeactivate_AndLocksThePermissions()
    {
        _f.SignInAs(Permissions.All);
        var view = new FakeUserEditorView();

        await new UserEditorPresenter(view, _f.Users, _f.Authentication, UserEditorMode.Edit, 1).LoadAsync();

        Assert.False(view.DeactivateAvailable);
        Assert.False(view.PermissionsEditable);
    }

    [Fact]
    public async Task UserEditor_FirstRun_CreatesTheAdministrator()
    {
        var view = new FakeUserEditorView();
        var presenter = new UserEditorPresenter(view, _f.Users, _f.Authentication, UserEditorMode.FirstRun, null);
        await presenter.LoadAsync();
        view.Password = "correct-horse-1";

        await presenter.SaveAsync();

        Assert.True(presenter.Saved);
        Assert.True(view.IsClosed);
        Assert.Equal(("Administrator", Permissions.All), (_f.Store.Users.Single().UserName, _f.Store.Users.Single().Permissions));
    }

    [Fact]
    public async Task UserEditor_ServiceRefusal_IsShownAndTheWindowStaysOpen()
    {
        _f.SignInAs(Permissions.DoSale);
        var view = new FakeUserEditorView { UserName = "New", Password = "correct-horse-1" };

        await new UserEditorPresenter(view, _f.Users, _f.Authentication, UserEditorMode.Create, null).SaveAsync();

        Assert.NotNull(view.Error);
        Assert.False(view.IsClosed);
    }

    [Theory]
    [InlineData(TaxPreset.Six, 0, 0.06)]
    [InlineData(TaxPreset.TwentyThree, 50, 0.23)]
    [InlineData(TaxPreset.Custom, 8.5, 0.085)]
    public void CategoryEditor_TurnsPresetsIntoFractions(TaxPreset preset, decimal custom, decimal expected)
    {
        Assert.Equal(expected, CategoryEditorPresenter.TaxRate(preset, custom));
    }
}
