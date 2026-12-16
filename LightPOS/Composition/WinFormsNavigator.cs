#nullable enable
using System;
using System.Windows.Forms;
using LightPOS.Core.Application;
using LightPOS.Presentation;
using Microsoft.Extensions.DependencyInjection;
using NickAc.LightPOS.Frontend.CurrencyImpl;
using NickAc.LightPOS.Frontend.Forms;
using NickAc.LightPOS.Frontend.Forms.POS;
using NickAc.LightPOS.Frontend.Forms.Products;
using NickAc.LightPOS.Frontend.Forms.Users;

namespace NickAc.LightPOS.Frontend.Composition
{
    /// <summary>
    /// Opens every window as a modal dialog on the UI thread, with its own DI scope, so each window
    /// has its own database context. Replaces the hand-made threads with their own message loops (A5).
    /// </summary>
    public sealed class WinFormsNavigator(IServiceProvider services) : INavigator
    {
        private static IWin32Window? Owner => Form.ActiveForm;

        public bool ShowFirstRun() => ShowUserEditor(UserEditorMode.FirstRun, null);

        public string? AskPassword(string userName, string? problem) => SecureUserLoginForm.Ask(Owner, userName, problem);

        public void ShowMainMenu() => Show(new MainMenuForm(), (sp, form) => new MainMenuPresenter(form, sp.GetRequiredService<AuthenticationService>(), this));

        public void ShowPointOfSale() => Show(new PointOfSaleForm(), (sp, form) => new PointOfSalePresenter(form,
            sp.GetRequiredService<CatalogService>(), sp.GetRequiredService<SaleService>(), this, sp.GetRequiredService<SalesOptions>()));

        public void ShowManagement() => Show(new ManagementForm(), (sp, form) => new ManagementPresenter(form, sp.GetRequiredService<AuthenticationService>(), this));

        public PaymentChoice? ChoosePayment(decimal total) =>
            Show(new CurrencyPickerForm(), (sp, form) => new PaymentPickerPresenter(form, total, sp.GetRequiredService<SalesOptions>())).Choice;

        public decimal? AskCashReceived(decimal total) =>
            Show(new MoneyCurrencyForm(), (sp, form) => new CashPaymentPresenter(form, total, sp.GetRequiredService<SalesOptions>())).Received;

        public void ShowProductEditor() => Show(new ModifyProductForm(), (sp, form) => new ProductEditorPresenter(form, sp.GetRequiredService<CatalogService>(), this));

        public void ShowCategoryEditor() => Show(new ModifyCategoryForm(), (sp, form) => new CategoryEditorPresenter(form, sp.GetRequiredService<CatalogService>()));

        public int? SelectUser() => Show(new SelectUserForm(), (sp, form) => new SelectUserPresenter(form, sp.GetRequiredService<UserService>(), this)).SelectedUserId;

        public void ShowUserEditor(int? userId) => ShowUserEditor(userId is null ? UserEditorMode.Create : UserEditorMode.Edit, userId);

        public void ShowMessage(string message) => MessageBox.Show(Owner, message, "LightPOS", MessageBoxButtons.OK, MessageBoxIcon.Information);

        public void ShowError(string message) => MessageBox.Show(Owner, message, "LightPOS", MessageBoxButtons.OK, MessageBoxIcon.Warning);

        private bool ShowUserEditor(UserEditorMode mode, int? userId) =>
            Show(new ModifyUserForm(), (sp, form) => new UserEditorPresenter(form, sp.GetRequiredService<UserService>(), sp.GetRequiredService<AuthenticationService>(), mode, userId)).Saved;

        private TPresenter Show<TForm, TPresenter>(TForm form, Func<IServiceProvider, TForm, TPresenter> attach)
            where TForm : Form
        {
            using var scope = services.CreateScope();
            using (form)
            {
                var presenter = attach(scope.ServiceProvider, form);
                form.ShowDialog(Owner);
                return presenter;
            }
        }
    }
}
