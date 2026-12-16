using LightPOS.Core.Application;
using LightPOS.Core.Domain;

namespace LightPOS.Presentation;

/// <summary>The login window: lists the users, asks for a password, opens the main menu.</summary>
public sealed class LoginPresenter : Presenter<ILoginView>
{
    private readonly UserService _users;
    private readonly AuthenticationService _authentication;
    private readonly INavigator _navigator;
    private readonly IApplicationStartup _startup;

    public LoginPresenter(ILoginView view, UserService users, AuthenticationService authentication, INavigator navigator, IApplicationStartup startup)
        : base(view)
    {
        _users = users;
        _authentication = authentication;
        _navigator = navigator;
        _startup = startup;
        On(h => View.Loaded += h, h => View.Loaded -= h, LoadAsync);
        On<int>(h => View.UserChosen += h, h => View.UserChosen -= h, SignInAsync);
    }

    public async Task LoadAsync()
    {
        View.ShowBusy(true);
        await _startup.InitializeAsync().ConfigureAwait(true);
        if (await _users.IsFirstRunAsync().ConfigureAwait(true) && !_navigator.ShowFirstRun())
        {
            // Without an administrator nobody can work; the legacy application closed as well.
            View.Close();
            return;
        }

        await ShowUsersAsync().ConfigureAwait(true);
    }

    public Task SignInAsync(int userId) => RunExclusiveAsync(async () =>
    {
        var user = (await _users.ListActiveUsersAsync().ConfigureAwait(true)).FirstOrDefault(u => u.Id == userId);
        if (user is null) return;
        string? error = null;
        while (true)
        {
            var password = _navigator.AskPassword(user.UserName, error);
            if (password is null) return;
            var result = await _authentication.SignInAsync(user.UserName, password).ConfigureAwait(true);
            if (result.IsSuccess) break;
            error = result.Error!.Message;
        }

        View.HideWhileAway();
        try
        {
            _navigator.ShowMainMenu();
        }
        finally
        {
            await _authentication.SignOutAsync().ConfigureAwait(true);
            View.ShowAgain();
            await ShowUsersAsync().ConfigureAwait(true);
        }
    });

    private async Task ShowUsersAsync()
    {
        var users = await _users.ListActiveUsersAsync().ConfigureAwait(true);
        View.ShowUsers(users.Select(u => new UserTile(u.Id, u.UserName)).ToList());
        View.ShowBusy(false);
    }
}

/// <summary>The main menu: selling and management, offered only to users who may use them.</summary>
public sealed class MainMenuPresenter : Presenter<IMainMenuView>
{
    private readonly AuthenticationService _authentication;
    private readonly INavigator _navigator;

    public MainMenuPresenter(IMainMenuView view, AuthenticationService authentication, INavigator navigator) : base(view)
    {
        _authentication = authentication;
        _navigator = navigator;
        On(h => View.Loaded += h, h => View.Loaded -= h, LoadAsync);
        On(h => View.SellChosen += h, h => View.SellChosen -= h, () => { _navigator.ShowPointOfSale(); return Task.CompletedTask; });
        On(h => View.ManageChosen += h, h => View.ManageChosen -= h, () => { _navigator.ShowManagement(); return Task.CompletedTask; });
        On(h => View.LogOutChosen += h, h => View.LogOutChosen -= h, () => { View.Close(); return Task.CompletedTask; });
    }

    public async Task LoadAsync()
    {
        var user = await _authentication.GetSignedInUserAsync().ConfigureAwait(true);
        if (user is null)
        {
            View.Close();
            return;
        }

        View.ShowUserName(user.UserName);
        View.SetSellAvailable(user.Has(Permissions.DoSale));
        View.SetManageAvailable(ManagementPresenter.CanManageAnything(user));
    }
}

/// <summary>The management window: product, category and user editors.</summary>
public sealed class ManagementPresenter : Presenter<IManagementView>
{
    private readonly AuthenticationService _authentication;

    public ManagementPresenter(IManagementView view, AuthenticationService authentication, INavigator navigator) : base(view)
    {
        ArgumentNullException.ThrowIfNull(navigator);
        _authentication = authentication;
        On(h => View.Loaded += h, h => View.Loaded -= h, LoadAsync);
        On(h => View.ProductsChosen += h, h => View.ProductsChosen -= h, () => { navigator.ShowProductEditor(); return Task.CompletedTask; });
        On(h => View.CategoriesChosen += h, h => View.CategoriesChosen -= h, () => { navigator.ShowCategoryEditor(); return Task.CompletedTask; });
        On(h => View.NewUserChosen += h, h => View.NewUserChosen -= h, () => { navigator.ShowUserEditor(null); return Task.CompletedTask; });
        On(h => View.EditUserChosen += h, h => View.EditUserChosen -= h, () =>
        {
            if (navigator.SelectUser() is int userId) navigator.ShowUserEditor(userId);
            return Task.CompletedTask;
        });
    }

    public static bool CanManageAnything(User user)
    {
        ArgumentNullException.ThrowIfNull(user);
        return user.Has(Permissions.CreateProducts) || user.Has(Permissions.ModifyUser) || user.Has(Permissions.CreateUser);
    }

    public async Task LoadAsync()
    {
        var user = await _authentication.GetSignedInUserAsync().ConfigureAwait(true);
        if (user is null)
        {
            View.Close();
            return;
        }

        // The windows behind these entries check the same permissions in the services.
        View.SetAvailable(
            products: user.Has(Permissions.CreateProducts),
            categories: user.Has(Permissions.CreateProducts),
            editUser: user.Has(Permissions.ModifyUser),
            newUser: user.Has(Permissions.CreateUser));
    }
}
