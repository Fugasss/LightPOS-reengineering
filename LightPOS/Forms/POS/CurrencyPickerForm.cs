#nullable enable
using System;
using System.Drawing;
using System.Windows.Forms;
using LightPOS.Presentation;
using NickAc.LightPOS.Frontend.Controls;

namespace NickAc.LightPOS.Frontend.Forms.POS
{
    /// <summary>Chooses cash or card (passive view of <see cref="PaymentPickerPresenter"/>).</summary>
    public partial class CurrencyPickerForm : TemplateForm, IPaymentPickerView
    {
        private readonly Size _buttonSize = new Size(130, 130);
        private readonly Label _notice = new Label { AutoSize = false, ForeColor = Color.Firebrick, TextAlign = ContentAlignment.MiddleCenter };

        public CurrencyPickerForm()
        {
            InitializeComponent();
            translationHelper1.Translate(this);
            AddMethod(PaymentChoice.Cash, translationHelper1.GetTranslation("curr_money") ?? "Cash", CurrencyResources.cash_usd);
            AddMethod(PaymentChoice.Card, "Card", CurrencyResources.credit_card);
            // Below the buttons, across the whole width, so that the notice is read with both methods.
            _notice.SetBounds(tableLayoutPanel1.Left, tableLayoutPanel1.Bottom + 8, tableLayoutPanel1.Width, 24);
            _notice.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(_notice);
        }

        public event EventHandler<PaymentChoice>? MethodChosen;

        // Hides the obsolete Form.Closed on purpose; the view interface names its event Closed.
        public new event EventHandler? Closed;

        public override Size MaximumSize { get; set; } = Size.Empty;

        public void ShowTotal(string totalText) => Text = $"{Text} - {totalText}";

        public void ShowMockNotice(string notice) => _notice.Text = $"Card: {notice}";

        public void Accept(PaymentChoice choice)
        {
            DialogResult = DialogResult.OK;
            Close();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            Closed?.Invoke(this, EventArgs.Empty);
        }

        private void AddMethod(PaymentChoice choice, string caption, Image image)
        {
            var button = new CurrencyButton { Caption = caption, ButtonImage = image, BackColor = Color.Transparent, Size = _buttonSize };
            button.Click += (s, e) => MethodChosen?.Invoke(this, choice);
            flowLayoutPanel1.Controls.Add(button);
        }
    }
}
