namespace LightPOS.Presentation;

public enum PaymentChoice
{
    Cash,
    Card,
}

/// <summary>
/// Opens windows. Every window is a modal dialog on the one UI thread, so each call returns when
/// the window has closed, with its result.
/// </summary>
public interface INavigator
{
    /// <summary>The first-run window that creates the administrator; true if one was created.</summary>
    bool ShowFirstRun();

    /// <summary>Asks for the password of <paramref name="userName"/>; null when cancelled.</summary>
    string? AskPassword(string userName, string? problem);

    void ShowMainMenu();

    void ShowPointOfSale();

    void ShowManagement();

    PaymentChoice? ChoosePayment(decimal total);

    /// <summary>The cash handed over, at least <paramref name="total"/>; null when cancelled.</summary>
    decimal? AskCashReceived(decimal total);

    void ShowProductEditor();

    void ShowCategoryEditor();

    int? SelectUser();

    void ShowUserEditor(int? userId);

    void ShowMessage(string message);

    void ShowError(string message);
}

/// <summary>Work to do before the first window shows data, such as migrating the database.</summary>
public interface IApplicationStartup
{
    Task InitializeAsync(CancellationToken cancellationToken = default);
}
