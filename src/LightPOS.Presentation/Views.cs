using LightPOS.Core.Domain;

namespace LightPOS.Presentation;

/// <summary>A window. Views show data and raise events; they hold no rules.</summary>
public interface IView
{
    /// <summary>Raised once when the window has closed.</summary>
    event EventHandler? Closed;

    void Close();
}

/// <summary>Formats amounts the same way in every window.</summary>
public static class MoneyText
{
    public static string Format(decimal amount, string currency) =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{amount:0.00} {currency}");
}

public sealed record UserTile(int Id, string Name, bool IsActive = true);

public interface ILoginView : IView
{
    event EventHandler? Loaded;

    event EventHandler<int>? UserChosen;

    void ShowBusy(bool busy);

    void ShowUsers(IReadOnlyList<UserTile> users);

    void HideWhileAway();

    void ShowAgain();
}

public interface IMainMenuView : IView
{
    event EventHandler? Loaded;

    event EventHandler? SellChosen;

    event EventHandler? ManageChosen;

    event EventHandler? LogOutChosen;

    void ShowUserName(string userName);

    void SetSellAvailable(bool available);

    void SetManageAvailable(bool available);
}

public interface IManagementView : IView
{
    event EventHandler? Loaded;

    event EventHandler? ProductsChosen;

    event EventHandler? CategoriesChosen;

    event EventHandler? EditUserChosen;

    event EventHandler? NewUserChosen;

    void SetAvailable(bool products, bool categories, bool editUser, bool newUser);
}

public sealed record ProductTile(int Id, string Name, string PriceText);

public sealed record CatalogueGroup(string Name, IReadOnlyList<ProductTile> Products);

public sealed record CartLineView(int ProductId, string Name, int Quantity, string UnitPriceText, string LineTotalText);

public interface IPointOfSaleView : IView
{
    event EventHandler? Loaded;

    event EventHandler<int>? ProductChosen;

    /// <summary>The cashier took one unit of a line back.</summary>
    event EventHandler<int>? LineReduced;

    event EventHandler? PayChosen;

    void ShowCatalogue(IReadOnlyList<CatalogueGroup> groups);

    void ShowCart(IReadOnlyList<CartLineView> lines, string totalText, bool canPay);

    void ShowBusy(bool busy);
}

public interface IPaymentPickerView : IView
{
    event EventHandler<PaymentChoice>? MethodChosen;

    void ShowTotal(string totalText);

    /// <summary>Shown with the card method: the card terminal is a mock.</summary>
    void ShowMockNotice(string notice);

    void Accept(PaymentChoice choice);
}

public interface ICashPaymentView : IView
{
    event EventHandler<string>? ReceivedTextChanged;

    event EventHandler? ConfirmChosen;

    void ShowTotal(string totalText);

    /// <summary>The change, or the reason why the amount cannot be accepted.</summary>
    void ShowFeedback(string text, bool canConfirm);

    void Accept();
}

public sealed record CategoryOption(int? Id, string Name);

public enum ProductField
{
    Barcode,
    Name,
    Price,
    Other,
}

public interface IProductEditorView : IView
{
    event EventHandler? Loaded;

    event EventHandler<string>? PriceTextChanged;

    event EventHandler? SaveChosen;

    event EventHandler? NewCategoryChosen;

    string Barcode { get; }

    string ProductName { get; }

    string PriceText { get; }

    int? CategoryId { get; }

    void ShowCategories(IReadOnlyList<CategoryOption> categories);

    void ShowError(ProductField field, string? message);

    void ShowSaved(string message);

    void ClearInput();

    void ShowBusy(bool busy);
}

public enum TaxPreset
{
    Six,
    Thirteen,
    TwentyThree,
    Custom,
}

public interface ICategoryEditorView : IView
{
    event EventHandler? SaveChosen;

    string CategoryName { get; }

    TaxPreset Preset { get; }

    /// <summary>The percentage of the custom rate, for example 8.5 for 8.5 %.</summary>
    decimal CustomPercent { get; }

    void ShowError(string? message);

    void ShowSaved(string message);

    void ClearInput();
}

public interface ISelectUserView : IView
{
    event EventHandler? Loaded;

    event EventHandler<int>? UserChosen;

    void ShowUsers(IReadOnlyList<UserTile> users);

    void Accept(int userId);
}

public enum UserEditorMode
{
    FirstRun,
    Create,
    Edit,
}

public interface IUserEditorView : IView
{
    event EventHandler? Loaded;

    event EventHandler? SaveChosen;

    event EventHandler? DeactivateChosen;

    string UserName { get; }

    string Password { get; }

    Permissions SelectedPermissions { get; }

    void ShowMode(UserEditorMode mode);

    void ShowUser(string userName, Permissions permissions, bool permissionsEditable);

    /// <summary>Offers to deactivate the user; only when the service would allow it (F5).</summary>
    void SetDeactivateAvailable(bool available);

    void ShowError(string? message);
}
