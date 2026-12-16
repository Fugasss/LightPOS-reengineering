#nullable enable
using System;
using System.Drawing;
using System.Windows.Forms;
using LightPOS.Presentation;
using NickAc.LightPOS.Frontend.Forms;
using NickAc.ModernUIDoneRight.Controls;

namespace NickAc.LightPOS.Frontend.CurrencyImpl
{
    /// <summary>
    /// Takes the cash handed over (passive view of <see cref="CashPaymentPresenter"/>). The legacy
    /// window had only the keypad, no amount and no button, and always cancelled the payment (F1).
    /// </summary>
    public partial class MoneyCurrencyForm : TemplateForm, ICashPaymentView
    {
        private readonly Label _total = new Label { AutoSize = true };
        private readonly TextBox _received = new TextBox { Width = 240 };
        private readonly Label _feedback = new Label { AutoSize = true, MaximumSize = new Size(420, 0) };
        private readonly ModernButton _confirm = new ModernButton { Text = "OK", Size = new Size(120, 44), Enabled = false };
        private readonly ModernButton _clear = new ModernButton { Text = "C", Size = new Size(56, 44) };

        public MoneyCurrencyForm()
        {
            InitializeComponent();
            WindowState = FormWindowState.Maximized;
            translationHelper1.Translate(this);

            var left = priceKeypadControl1.Right + 40;
            var top = priceKeypadControl1.Top;
            _total.Font = new Font(Font.FontFamily, 18);
            _received.Font = new Font(Font.FontFamily, 18);
            _feedback.Font = new Font(Font.FontFamily, 12);
            var receivedLabel = new Label { AutoSize = true, Text = "Cash received:", Font = new Font(Font.FontFamily, 12) };
            Place(_total, left, top);
            Place(receivedLabel, left, _total.Bottom + 24);
            Place(_received, left, receivedLabel.Bottom + 4);
            Place(_clear, _received.Right + 8, _received.Top);
            Place(_feedback, left, _received.Bottom + 12);
            Place(_confirm, left, _feedback.Top + 72);
            AcceptButton = _confirm;

            priceKeypadControl1.ButtonClicked += (s, key) =>
            {
                _received.AppendText(key);
                _received.Focus();
            };
            _clear.Click += (s, e) => _received.Clear();
            _received.TextChanged += (s, e) => ReceivedTextChanged?.Invoke(this, _received.Text);
            _confirm.Click += (s, e) => ConfirmChosen?.Invoke(this, EventArgs.Empty);
            Shown += (s, e) => _received.Focus();
        }

        public event EventHandler<string>? ReceivedTextChanged;

        public event EventHandler? ConfirmChosen;

        // Hides the obsolete Form.Closed on purpose; the view interface names its event Closed.
        public new event EventHandler? Closed;

        public override Size MaximumSize
        {
            get => Size.Empty;
            set => base.MaximumSize = value;
        }

        public void ShowTotal(string totalText) => _total.Text = "Total: " + totalText;

        public void ShowFeedback(string text, bool canConfirm)
        {
            _feedback.Text = text;
            _feedback.ForeColor = canConfirm ? SystemColors.ControlText : Color.Firebrick;
            _confirm.Enabled = canConfirm;
        }

        public void Accept()
        {
            DialogResult = DialogResult.OK;
            Close();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            Closed?.Invoke(this, EventArgs.Empty);
        }

        private void Place(Control control, int left, int top)
        {
            control.Location = new Point(left, top);
            Controls.Add(control);
        }
    }
}
