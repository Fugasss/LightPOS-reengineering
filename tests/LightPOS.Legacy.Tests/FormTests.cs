using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using NickAc.LightPOS.Backend.Currency;
using NickAc.LightPOS.Backend.Data;
using NickAc.LightPOS.Backend.Objects;
using NickAc.LightPOS.Backend.Utils;
using NickAc.LightPOS.Frontend.CurrencyImpl;
using NickAc.LightPOS.Frontend.Forms.Products;
using NickAc.LightPOS.Frontend.Forms.Users;
using NickAc.ModernUIDoneRight.Controls;
using NickAc.ModernUIDoneRight.Objects.MenuItems;
using Xunit;

namespace LightPOS.Legacy.Tests
{
    /// <summary>
    /// Findings in the forms, reproduced by calling the form code as the UI would.
    /// </summary>
    public sealed class FormTests : IDisposable
    {
        private readonly LegacyDatabase _db = new LegacyDatabase();
        private readonly User _admin;

        public FormTests()
        {
            _admin = User.CreateUser("Administrator", "password", UserPermission.All);
            DataManager.AddUser(_admin);
            GlobalStorage.CurrentUser = _admin;
        }

        public void Dispose()
        {
            GlobalStorage.CurrentUser = null;
            _db.Dispose();
        }

        [Fact]
        public void Legacy_CashPayment_IsAlwaysCanceled()
        {
            TransactionResult result = TransactionResult.Completed;
            var inputControls = -1;

            Sta.Run(() =>
            {
                // Close the cash window as soon as it is shown, as a cashier who has entered
                // nothing; the window has no input and no confirm button anyway.
                Application.Idle += CloseCashWindow;
                var state = new TransactionState { Products = new List<Product>(), PaidPrice = 10m };
                result = new MoneyCurrencyImpl().RequestTransaction(ref state);
                Application.Idle -= CloseCashWindow;
            });

            Assert.Equal(TransactionResult.Canceled, result);
            Assert.Equal(0, inputControls);

            void CloseCashWindow(object? sender, EventArgs e)
            {
                var window = Application.OpenForms.OfType<MoneyCurrencyForm>().FirstOrDefault();
                if (window == null) return;
                inputControls = All(window).Count(c => c is TextBoxBase || c is ButtonBase || c is ModernButton);
                window.Close();
            }
        }

        [Fact]
        public void Legacy_ProductForm_StoresPriceWithCommaAsHundredfold_AndLogsAnEmptyName()
        {
            DataManager.AddCategory(new Category { Name = "Drinks", Tax = 0.23m });
            var priceAccepted = false;

            Sta.Run(() =>
            {
                using (var form = new ModifyProductForm())
                {
                    form.Show();
                    Sta.Field<TextBox>(form, "textBox1").Text = "Water";
                    Sta.Field<Control>(form, "textBoxEx1").Text = "111";
                    Sta.Field<Control>(form, "textBoxEx2").Text = "1,50";
                    // The warning icon next to the price stays hidden: "1,50" passes validation.
                    priceAccepted = !Sta.Field<PictureBox>(form, "pictureBox2").Visible;
                    Sta.Field<ComboBox>(form, "comboBox2").SelectedIndex = 0;

                    Sta.Invoke(form, "MetroButton1_Click", form, EventArgs.Empty);

                    Assert.True(Sta.PumpUntil(() => _db.Scalar("SELECT COUNT(*) FROM UserActions") > 0));
                }
            });

            Assert.True(priceAccepted);
            // F3: validation replaced the comma, saving parsed it as a thousands separator.
            Assert.Equal(150m, DataManager.GetProducts().Single().UnitPrice);
            // F6: the audit record reads the name box after the form has cleared it.
            var action = DataManager.GetUserWithActions(_admin.UserId).Actions.Single();
            Assert.Equal(UserAction.Action.CreateProduct, action.Event);
            Assert.Equal(string.Empty, action.Description);
        }

        [Fact]
        public void Legacy_UserForm_NeverOffersToDeleteAnotherUser()
        {
            var other = User.CreateUser("Cashier", "password", UserPermission.DoSale);
            DataManager.AddUser(other);
            string[]? menu = null;

            Sta.Run(() =>
            {
                // The path of ManagementForm: create the editor, then attach the selected user.
                using (var form = new ModifyUserForm(UserAction.Action.ModifyUser).WithUser(other))
                {
                    menu = Sta.Field<AppBar>(form, "appBar1").MenuItems
                        .OfType<AppBarMenuTextItem>().Select(i => i.Text).ToArray();
                }
            });

            // The administrator may remove users and the user is someone else, but the item is
            // decided in the constructor, before WithUser sets BaseUser (finding F5).
            Assert.True(_admin.CanRemoveUsers());
            Assert.NotNull(menu);
            Assert.DoesNotContain("Delete user", menu);
        }

        [Fact]
        public void Legacy_DisposingControlsWhileEnumerating_SkipsHalfOfThem()
        {
            var survivors = -1;

            Sta.Run(() =>
            {
                using (var panel = new Panel())
                {
                    var children = Enumerable.Range(0, 6).Select(_ => new Label()).ToArray();
                    panel.Controls.AddRange(children);

                    // The pattern of UserLoginForm.OnLoad and SelectUserForm.OnLoad (finding F7).
                    foreach (Control control in panel.Controls) control.Dispose();
                    panel.Controls.Clear();

                    survivors = children.Count(c => !c.IsDisposed);
                }
            });

            Assert.Equal(3, survivors);
        }

        private static IEnumerable<Control> All(Control root) =>
            root.Controls.Cast<Control>().SelectMany(c => new[] { c }.Concat(All(c)));
    }
}
