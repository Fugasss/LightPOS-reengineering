using LightPOS.Core.Domain;
using LightPOS.Presentation;

namespace LightPOS.UnitTests.Presentation;

internal abstract class FakeView : IView
{
    public event EventHandler? Closed;

    public bool IsClosed { get; private set; }

    public void Close()
    {
        if (IsClosed) return;
        IsClosed = true;
        Closed?.Invoke(this, EventArgs.Empty);
    }
}

internal sealed class FakeNavigator : INavigator
{
    public Queue<string?> Passwords { get; } = new();

    public List<string?> PasswordProblems { get; } = [];

    public Func<bool> FirstRun { get; set; } = () => false;

    public PaymentChoice? Payment { get; set; } = PaymentChoice.Cash;

    public decimal? Cash { get; set; }

    public Action? OnMainMenu { get; set; }

    public Action? OnChoosePayment { get; set; }

    public int? SelectedUser { get; set; }

    public List<string> Opened { get; } = [];

    public List<string> Messages { get; } = [];

    public List<string> Errors { get; } = [];

    public bool ShowFirstRun() => FirstRun();

    public string? AskPassword(string userName, string? problem)
    {
        PasswordProblems.Add(problem);
        return Passwords.Count > 0 ? Passwords.Dequeue() : null;
    }

    public void ShowMainMenu()
    {
        Opened.Add("menu");
        OnMainMenu?.Invoke();
    }

    public void ShowPointOfSale() => Opened.Add("pos");

    public void ShowManagement() => Opened.Add("management");

    public PaymentChoice? ChoosePayment(decimal total)
    {
        OnChoosePayment?.Invoke();
        return Payment;
    }

    public decimal? AskCashReceived(decimal total) => Cash;

    public void ShowProductEditor() => Opened.Add("products");

    public void ShowCategoryEditor() => Opened.Add("categories");

    public int? SelectUser() => SelectedUser;

    public void ShowUserEditor(int? userId) => Opened.Add($"user:{userId?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "new"}");

    public void ShowMessage(string message) => Messages.Add(message);

    public void ShowError(string message) => Errors.Add(message);
}

internal sealed class NoStartup : IApplicationStartup
{
    public int Calls { get; private set; }

    public Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        Calls++;
        return Task.CompletedTask;
    }
}

#pragma warning disable CS0067 // Events the presenters subscribe to but these tests call the presenter directly.
internal sealed class FakeLoginView : FakeView, ILoginView
{
    public event EventHandler? Loaded;

    public event EventHandler<int>? UserChosen;

    public IReadOnlyList<UserTile> Users { get; private set; } = [];

    public bool Away { get; private set; }

    public bool HasSubscribers => Loaded is not null || UserChosen is not null;

    public void ShowBusy(bool busy) { }

    public void ShowUsers(IReadOnlyList<UserTile> users) => Users = users;

    public void HideWhileAway() => Away = true;

    public void ShowAgain() => Away = false;
}

internal sealed class FakeMenuView : FakeView, IMainMenuView
{
    public event EventHandler? Loaded;

    public event EventHandler? SellChosen;

    public event EventHandler? ManageChosen;

    public event EventHandler? LogOutChosen;

    public string? UserName { get; private set; }

    public bool Sell { get; private set; }

    public bool Manage { get; private set; }

    public void ShowUserName(string userName) => UserName = userName;

    public void SetSellAvailable(bool available) => Sell = available;

    public void SetManageAvailable(bool available) => Manage = available;

    public void RaiseSell() => SellChosen?.Invoke(this, EventArgs.Empty);
}

internal sealed class FakePosView : FakeView, IPointOfSaleView
{
    public event EventHandler? Loaded;

    public event EventHandler<int>? ProductChosen;

    public event EventHandler<int>? LineReduced;

    public event EventHandler? PayChosen;

    public IReadOnlyList<CatalogueGroup> Groups { get; private set; } = [];

    public IReadOnlyList<CartLineView> Lines { get; private set; } = [];

    public string Total { get; private set; } = "";

    public bool CanPay { get; private set; }

    public void ShowCatalogue(IReadOnlyList<CatalogueGroup> groups) => Groups = groups;

    public void ShowCart(IReadOnlyList<CartLineView> lines, string totalText, bool canPay) => (Lines, Total, CanPay) = (lines, totalText, canPay);

    public void ShowBusy(bool busy) { }
}

internal sealed class FakeCashView : FakeView, ICashPaymentView
{
    public event EventHandler<string>? ReceivedTextChanged;

    public event EventHandler? ConfirmChosen;

    public string Total { get; private set; } = "";

    public string Feedback { get; private set; } = "";

    public bool CanConfirm { get; private set; }

    public bool Accepted { get; private set; }

    public void ShowTotal(string totalText) => Total = totalText;

    public void ShowFeedback(string text, bool canConfirm) => (Feedback, CanConfirm) = (text, canConfirm);

    public void Accept() => Accepted = true;
}

internal sealed class FakeProductView : FakeView, IProductEditorView
{
    public event EventHandler? Loaded;

    public event EventHandler<string>? PriceTextChanged;

    public event EventHandler? SaveChosen;

    public event EventHandler? NewCategoryChosen;

    public string Barcode { get; set; } = "";

    public string ProductName { get; set; } = "";

    public string PriceText { get; set; } = "";

    public int? CategoryId { get; set; }

    public IReadOnlyList<CategoryOption> Categories { get; private set; } = [];

    public Dictionary<ProductField, string?> ErrorsShown { get; } = [];

    public List<string> Saved { get; } = [];

    public bool Cleared { get; private set; }

    public void ShowCategories(IReadOnlyList<CategoryOption> categories) => Categories = categories;

    public void ShowError(ProductField field, string? message) => ErrorsShown[field] = message;

    public void ShowSaved(string message) => Saved.Add(message);

    public void ClearInput() => Cleared = true;

    public void ShowBusy(bool busy) { }
}

internal sealed class FakeUserEditorView : FakeView, IUserEditorView
{
    public event EventHandler? Loaded;

    public event EventHandler? SaveChosen;

    public event EventHandler? DeactivateChosen;

    public string UserName { get; set; } = "";

    public string Password { get; set; } = "";

    public Permissions SelectedPermissions { get; set; }

    public bool? DeactivateAvailable { get; private set; }

    public bool PermissionsEditable { get; private set; }

    public string? Error { get; private set; }

    public void ShowMode(UserEditorMode mode) { }

    public void ShowUser(string userName, Permissions permissions, bool permissionsEditable)
    {
        UserName = userName;
        SelectedPermissions = permissions;
        PermissionsEditable = permissionsEditable;
    }

    public void SetDeactivateAvailable(bool available) => DeactivateAvailable = available;

    public void ShowError(string? message) => Error = message;
}
#pragma warning restore CS0067
