using LightPOS.Core.Application;
using LightPOS.Core.Domain;
using LightPOS.Core.Pricing;

namespace LightPOS.Presentation;

/// <summary>
/// Creates products. The price is read by <see cref="PriceParser"/> both while typing and when
/// saving (F3); the service refuses duplicate barcodes before writing (F8) and audits the saved
/// name (F6).
/// </summary>
public sealed class ProductEditorPresenter : Presenter<IProductEditorView>
{
    public const string NoCategory = "(no category)";

    private readonly CatalogService _catalog;
    private readonly INavigator _navigator;

    public ProductEditorPresenter(IProductEditorView view, CatalogService catalog, INavigator navigator) : base(view)
    {
        _catalog = catalog;
        _navigator = navigator;
        On(h => View.Loaded += h, h => View.Loaded -= h, LoadCategoriesAsync);
        On<string>(h => View.PriceTextChanged += h, h => View.PriceTextChanged -= h, text => { CheckPrice(text); return Task.CompletedTask; });
        On(h => View.SaveChosen += h, h => View.SaveChosen -= h, SaveAsync);
        On(h => View.NewCategoryChosen += h, h => View.NewCategoryChosen -= h, async () =>
        {
            _navigator.ShowCategoryEditor();
            await LoadCategoriesAsync().ConfigureAwait(true);
        });
    }

    public async Task LoadCategoriesAsync()
    {
        var categories = await _catalog.ListCategoriesAsync().ConfigureAwait(true);
        if (!categories.IsSuccess)
        {
            _navigator.ShowError(categories.Error!.Message);
            View.Close();
            return;
        }

        View.ShowCategories([new CategoryOption(null, NoCategory), .. categories.Value.Select(c => new CategoryOption(c.Id, c.Name))]);
    }

    public void CheckPrice(string text)
    {
        var parsed = PriceParser.Parse(text);
        View.ShowError(ProductField.Price, string.IsNullOrWhiteSpace(text) || parsed.IsSuccess ? null : parsed.Error!.Message);
    }

    public Task SaveAsync() => RunExclusiveAsync(async () =>
    {
        View.ShowError(ProductField.Other, null);
        var price = PriceParser.Parse(View.PriceText);
        if (!price.IsSuccess)
        {
            View.ShowError(ProductField.Price, price.Error!.Message);
            return;
        }

        View.ShowBusy(true);
        Result<Product> result;
        try
        {
            result = await _catalog.CreateProductAsync(View.Barcode, View.ProductName, price.Value, View.CategoryId).ConfigureAwait(true);
        }
        finally
        {
            View.ShowBusy(false);
        }

        if (!result.IsSuccess)
        {
            View.ShowError(result.Error!.Code == ErrorCode.DuplicateBarcode ? ProductField.Barcode : ProductField.Other, result.Error.Message);
            return;
        }

        View.ClearInput();
        View.ShowSaved($"Saved {result.Value.Name} ({result.Value.Barcode}) at {PriceParser.Format(result.Value.UnitPrice)}.");
    });
}

/// <summary>Creates categories with a preset or a custom tax rate.</summary>
public sealed class CategoryEditorPresenter : Presenter<ICategoryEditorView>
{
    private readonly CatalogService _catalog;

    public CategoryEditorPresenter(ICategoryEditorView view, CatalogService catalog) : base(view)
    {
        _catalog = catalog;
        On(h => View.SaveChosen += h, h => View.SaveChosen -= h, SaveAsync);
    }

    public static decimal TaxRate(TaxPreset preset, decimal customPercent) => preset switch
    {
        TaxPreset.Six => 0.06m,
        TaxPreset.Thirteen => 0.13m,
        TaxPreset.TwentyThree => 0.23m,
        _ => customPercent / 100m,
    };

    public Task SaveAsync() => RunExclusiveAsync(async () =>
    {
        var result = await _catalog.CreateCategoryAsync(View.CategoryName, TaxRate(View.Preset, View.CustomPercent)).ConfigureAwait(true);
        if (!result.IsSuccess)
        {
            View.ShowError(result.Error!.Message);
            return;
        }

        View.ShowError(null);
        View.ClearInput();
        View.ShowSaved($"Saved {result.Value.Name} ({result.Value.TaxRate * 100m:0.##} %).");
    });
}

/// <summary>Chooses a user to edit.</summary>
public sealed class SelectUserPresenter : Presenter<ISelectUserView>
{
    private readonly UserService _users;
    private readonly INavigator _navigator;

    public SelectUserPresenter(ISelectUserView view, UserService users, INavigator navigator) : base(view)
    {
        _users = users;
        _navigator = navigator;
        On(h => View.Loaded += h, h => View.Loaded -= h, LoadAsync);
        On<int>(h => View.UserChosen += h, h => View.UserChosen -= h, id =>
        {
            SelectedUserId = id;
            View.Accept(id);
            return Task.CompletedTask;
        });
    }

    public int? SelectedUserId { get; private set; }

    public async Task LoadAsync()
    {
        var users = await _users.ListUsersAsync().ConfigureAwait(true);
        if (!users.IsSuccess)
        {
            _navigator.ShowError(users.Error!.Message);
            View.Close();
            return;
        }

        View.ShowUsers(users.Value.Select(u => new UserTile(u.Id, u.UserName, u.IsActive)).ToList());
    }
}

/// <summary>
/// Creates the first administrator, creates users, or edits one. Whether "deactivate" is offered is
/// decided once the user is known (F5: the legacy window decided it before the user was set).
/// </summary>
public sealed class UserEditorPresenter : Presenter<IUserEditorView>
{
    public const string DefaultAdministratorName = "Administrator";

    private readonly UserService _users;
    private readonly AuthenticationService _authentication;
    private readonly UserEditorMode _mode;
    private readonly int? _userId;

    public UserEditorPresenter(IUserEditorView view, UserService users, AuthenticationService authentication, UserEditorMode mode, int? userId) : base(view)
    {
        if (mode == UserEditorMode.Edit && userId is null) throw new ArgumentException("Editing needs a user id.", nameof(userId));
        _users = users;
        _authentication = authentication;
        _mode = mode;
        _userId = userId;
        On(h => View.Loaded += h, h => View.Loaded -= h, LoadAsync);
        On(h => View.SaveChosen += h, h => View.SaveChosen -= h, SaveAsync);
        On(h => View.DeactivateChosen += h, h => View.DeactivateChosen -= h, DeactivateAsync);
    }

    /// <summary>True once a user was created or changed.</summary>
    public bool Saved { get; private set; }

    public async Task LoadAsync()
    {
        View.ShowMode(_mode);
        switch (_mode)
        {
            case UserEditorMode.FirstRun:
                View.ShowUser(DefaultAdministratorName, Permissions.All, permissionsEditable: false);
                View.SetDeactivateAvailable(false);
                break;
            case UserEditorMode.Create:
                View.ShowUser(string.Empty, Permissions.DoSale, permissionsEditable: true);
                View.SetDeactivateAvailable(false);
                break;
            default:
                var all = await _users.ListUsersAsync().ConfigureAwait(true);
                var user = all.IsSuccess ? all.Value.FirstOrDefault(u => u.Id == _userId) : null;
                if (user is null)
                {
                    View.ShowError(all.Error?.Message ?? "The user does not exist.");
                    return;
                }

                var actor = await _authentication.GetSignedInUserAsync().ConfigureAwait(true);
                View.ShowUser(user.UserName, user.Permissions, permissionsEditable: actor?.Id != user.Id);
                View.SetDeactivateAvailable(actor is not null && actor.Has(Permissions.RemoveUser) && actor.Id != user.Id && user.IsActive);
                break;
        }
    }

    public Task SaveAsync() => RunExclusiveAsync(async () =>
    {
        Result result = _mode switch
        {
            UserEditorMode.FirstRun => await _users.CreateFirstAdministratorAsync(View.UserName, View.Password).ConfigureAwait(true),
            UserEditorMode.Create => await _users.CreateUserAsync(View.UserName, View.Password, View.SelectedPermissions).ConfigureAwait(true),
            _ => await _users.UpdateUserAsync(_userId!.Value, View.UserName, View.SelectedPermissions, string.IsNullOrEmpty(View.Password) ? null : View.Password).ConfigureAwait(true),
        };
        if (!result.IsSuccess)
        {
            View.ShowError(result.Error!.Message);
            return;
        }

        Saved = true;
        View.Close();
    });

    public Task DeactivateAsync() => RunExclusiveAsync(async () =>
    {
        if (_userId is not int id) return;
        var result = await _users.DeactivateUserAsync(id).ConfigureAwait(true);
        if (!result.IsSuccess)
        {
            View.ShowError(result.Error!.Message);
            return;
        }

        Saved = true;
        View.Close();
    });
}
