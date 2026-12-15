namespace LightPOS.Presentation;

/// <summary>
/// Base of the presenters. Subscriptions to the view are registered with <see cref="On"/> and
/// removed when the view closes, so a closed window never calls back into its presenter.
/// </summary>
public abstract class Presenter<TView>
    where TView : IView
{
    private readonly List<Action> _unsubscribe = [];

    protected Presenter(TView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        View = view;
        View.Closed += OnClosed;
    }

    public TView View { get; }

    /// <summary>True while an operation runs; the second click on "save" or "pay" is ignored.</summary>
    protected bool IsBusy { get; private set; }

    protected void On(Action<EventHandler> subscribe, Action<EventHandler> unsubscribe, Func<Task> handler)
    {
        ArgumentNullException.ThrowIfNull(subscribe);
        ArgumentNullException.ThrowIfNull(unsubscribe);
        EventHandler wrapped = async (_, _) => await handler().ConfigureAwait(true);
        subscribe(wrapped);
        _unsubscribe.Add(() => unsubscribe(wrapped));
    }

    protected void On<T>(Action<EventHandler<T>> subscribe, Action<EventHandler<T>> unsubscribe, Func<T, Task> handler)
    {
        ArgumentNullException.ThrowIfNull(subscribe);
        ArgumentNullException.ThrowIfNull(unsubscribe);
        EventHandler<T> wrapped = async (_, value) => await handler(value).ConfigureAwait(true);
        subscribe(wrapped);
        _unsubscribe.Add(() => unsubscribe(wrapped));
    }

    /// <summary>Runs <paramref name="operation"/> unless another one is running.</summary>
    protected async Task RunExclusiveAsync(Func<Task> operation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            await operation().ConfigureAwait(true);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        View.Closed -= OnClosed;
        foreach (var unsubscribe in _unsubscribe) unsubscribe();
        _unsubscribe.Clear();
    }
}

/// <summary>The signed-in user of this terminal; replaces the static GlobalStorage.CurrentUser.</summary>
public sealed class CurrentUserSession : LightPOS.Core.Abstractions.ICurrentUser
{
    public int? UserId { get; private set; }

    public void SignIn(LightPOS.Core.Domain.User user)
    {
        ArgumentNullException.ThrowIfNull(user);
        UserId = user.Id;
    }

    public void SignOut() => UserId = null;
}
