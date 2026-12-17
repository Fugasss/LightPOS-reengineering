using System;
using System.Linq;
using System.Windows.Forms;
using NickAc.LightPOS.Frontend.CurrencyImpl;
using NickAc.LightPOS.Frontend.Forms;
using NickAc.LightPOS.Frontend.Forms.POS;
using NickAc.LightPOS.Frontend.Forms.Products;
using NickAc.LightPOS.Frontend.Forms.Users;
using Xunit;

namespace LightPOS.WinForms.Tests
{
    /// <summary>
    /// The windows of the application. The defects F1, F3, F5 and F6 were pinned here through the
    /// legacy form code until phase 6 moved that logic into presenters; their tests now live with
    /// the presenters (tests/LightPOS.UnitTests/Presentation).
    /// </summary>
    public sealed class FormTests
    {
        public static TheoryData<string> Forms =>
        [
            nameof(UserLoginForm), nameof(SelectUserForm), nameof(ModifyUserForm), nameof(MainMenuForm), nameof(ManagementForm),
            nameof(PointOfSaleForm), nameof(CurrencyPickerForm), nameof(MoneyCurrencyForm), nameof(ModifyProductForm), nameof(ModifyCategoryForm),
        ];

        [Theory]
        [MemberData(nameof(Forms))]
        public void EveryForm_CanBeCreatedShownAndDisposed(string name)
        {
            Sta.Run(() =>
            {
                using var form = Create(name);
                form.Opacity = 0;
                form.Show();
                Application.DoEvents();
                form.Close();
            });
        }

        // The windows are full-screen without a title bar, so without this arrow the only way back
        // to the previous screen was Alt+F4.
        [Theory]
        [MemberData(nameof(Forms))]
        public void EveryForm_HasABackArrowInTheTopLeftCorner_ThatClosesIt(string name)
        {
            Sta.Run(() =>
            {
                using var owner = new Form { Opacity = 0, ShowInTaskbar = false };
                owner.Show();
                using var form = Create(name);
                form.Opacity = 0;
                form.Show(owner);
                Application.DoEvents();

                var back = Assert.Single(form.Controls.Find("backButton", searchAllChildren: true));
                var bar = ((TemplateForm)form).appBar1;
                Assert.Same(bar, back.Parent);
                Assert.True(back.Visible, "The back arrow is hidden.");
                Assert.True(back.Left < 20 && back.Top >= 0 && back.Bottom <= bar.Height, $"The back arrow is not in the top-left corner: {back.Bounds}.");
                Assert.True(bar.TextRectangle.Left >= back.Right, $"The title starts at {bar.TextRectangle.Left} and covers the arrow ending at {back.Right}.");

                ((IButtonControl)back).PerformClick();
                Application.DoEvents();
                Assert.False(form.Visible, "The back arrow did not close the window.");
            });
        }

        private static TemplateForm Create(string name) => name switch
        {
            nameof(UserLoginForm) => new UserLoginForm(),
            nameof(SelectUserForm) => new SelectUserForm(),
            nameof(ModifyUserForm) => new ModifyUserForm(),
            nameof(MainMenuForm) => new MainMenuForm(),
            nameof(ManagementForm) => new ManagementForm(),
            nameof(PointOfSaleForm) => new PointOfSaleForm(),
            nameof(CurrencyPickerForm) => new CurrencyPickerForm(),
            nameof(MoneyCurrencyForm) => new MoneyCurrencyForm(),
            nameof(ModifyProductForm) => new ModifyProductForm(),
            _ => new ModifyCategoryForm(),
        };

        [Fact]
        public void PaymentButton_AwayFromTheLeftEdge_StaysInsideItself()
        {
            System.Drawing.Rectangle bounds = default, button = default;
            Sta.Run(() =>
            {
                using var control = new NickAc.LightPOS.Frontend.Controls.CurrencyButton { Size = new System.Drawing.Size(130, 130), Location = new System.Drawing.Point(139, 3) };
                bounds = control.ClientRectangle;
                button = control.ButtonRectangle;
            });

            // The second payment button was cut off: its rectangle was built from its position in the panel.
            Assert.True(bounds.Contains(button), $"{button} is not inside {bounds}");
        }

        [Fact]
        public void CashWindow_HasAnInputAndAConfirmButton()
        {
            var inputs = -1;
            Sta.Run(() =>
            {
                using var form = new MoneyCurrencyForm();
                inputs = All(form).Count(c => c is TextBoxBase || c is NickAc.ModernUIDoneRight.Controls.ModernButton);
            });

            // F1: the legacy cash window had the keypad only.
            Assert.True(inputs >= 2);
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

        private static System.Collections.Generic.IEnumerable<Control> All(Control root) =>
            root.Controls.Cast<Control>().SelectMany(c => new[] { c }.Concat(All(c)));
    }
}
