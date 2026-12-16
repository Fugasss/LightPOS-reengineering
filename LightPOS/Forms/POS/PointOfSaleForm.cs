#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using LightPOS.Presentation;
using NickAc.LightPOS.Frontend.Controls;
using NickAc.LightPOS.Frontend.Controls.DrawHandler;

namespace NickAc.LightPOS.Frontend.Forms.POS
{
    /// <summary>
    /// The point of sale (passive view of <see cref="PointOfSalePresenter"/>): product tabs, the
    /// cart and the pay button. A double click on a cart line takes one unit back.
    /// </summary>
    public partial class PointOfSaleForm : TemplateForm, IPointOfSaleView
    {
        private static readonly Size ButtonSize = new Size(100, 100);
        private bool _canPay;
        private bool _busy;

        public PointOfSaleForm()
        {
            InitializeComponent();
            _ = new ProductListBoxDrawHandler(listBox1);
            translationHelper1.Translate(this);
            WindowState = FormWindowState.Maximized;
            listBox1.LostFocus += (s, e) => listBox1.SelectedIndex = -1;
            listBox1.MouseDoubleClick += (s, e) =>
            {
                var index = listBox1.IndexFromPoint(e.Location);
                if (index >= 0 && listBox1.Items[index] is ProductListBoxItem item) LineReduced?.Invoke(this, item.ProductId);
            };
        }

        public event EventHandler? Loaded;

        public event EventHandler<int>? ProductChosen;

        public event EventHandler<int>? LineReduced;

        public event EventHandler? PayChosen;

        // Hides the obsolete Form.Closed on purpose; the view interface names its event Closed.
        public new event EventHandler? Closed;

        public override Size MaximumSize
        {
            get => Size.Empty;
            set => base.MaximumSize = value;
        }

        public void ShowCatalogue(IReadOnlyList<CatalogueGroup> groups)
        {
            _nickCustomTabControl1.DrawHandler = new ModernTabDrawHandler();
            _nickCustomTabControl1.TabPages.Clear();
            foreach (var group in groups)
            {
                var page = new TabPage(group.Name) { BackColor = Color.Transparent };
                var panel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, BackColor = Color.Transparent };
                foreach (var product in group.Products)
                {
                    var button = new ModernProductButton(product.Id)
                    {
                        Text = product.Name + Environment.NewLine + "(" + product.PriceText + ")",
                        Size = ButtonSize,
                    };
                    button.Click += (s, e) => ProductChosen?.Invoke(this, product.Id);
                    panel.Controls.Add(button);
                }

                page.Controls.Add(panel);
                _nickCustomTabControl1.TabPages.Add(page);
            }
        }

        public void ShowCart(IReadOnlyList<CartLineView> lines, string totalText, bool canPay)
        {
            listBox1.BeginUpdate();
            listBox1.Items.Clear();
            foreach (var line in lines) listBox1.Items.Add(new ProductListBoxItem(line));
            listBox1.EndUpdate();
            modernButton1.Text = translationHelper1.GetTranslation("pos_screen_perform_sale") + Environment.NewLine + "(" + totalText + ")";
            _canPay = canPay;
            modernButton1.Enabled = _canPay && !_busy;
        }

        public void ShowBusy(bool busy)
        {
            _busy = busy;
            UseWaitCursor = busy;
            modernButton1.Enabled = _canPay && !busy;
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            Loaded?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            Closed?.Invoke(this, EventArgs.Empty);
        }

        private void modernButton1_Click(object? sender, EventArgs e) => PayChosen?.Invoke(this, EventArgs.Empty);

        /// <summary>A cart line as the list draws it; the "$key" parts are translated when drawn.</summary>
        public sealed class ProductListBoxItem
        {
            public ProductListBoxItem(CartLineView line)
            {
                ProductId = line.ProductId;
                TextValue = string.Join(Environment.NewLine,
                    $"$pos_list_prodName {line.Name}",
                    $"$pos_list_prodQuantity {line.Quantity}",
                    $"$pos_list_prodUnitPrice {line.UnitPriceText}",
                    $"$pos_list_prodPrice {line.LineTotalText}");
            }

            public int ProductId { get; }

            public string TextValue { get; }
        }
    }
}
