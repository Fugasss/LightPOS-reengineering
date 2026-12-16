//
// Copyright (c) NickAc. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
//

#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using LightPOS.Presentation;

namespace NickAc.LightPOS.Frontend.Forms.Products
{
    /// <summary>
    /// Creates products (passive view of <see cref="ProductEditorPresenter"/>). The price is read by
    /// the presenter, not here; the legacy form validated one way and saved another (F3).
    /// </summary>
    public partial class ModifyProductForm : TemplateForm, IProductEditorView
    {
        private readonly ToolTip _tips = new ToolTip();

        public ModifyProductForm()
        {
            InitializeComponent();
            CenterToScreen();
            TitlebarVisible = true;
            translationHelper1.Translate(this);
            comboBox2.DropDownStyle = ComboBoxStyle.DropDownList;
            comboBox2.DisplayMember = nameof(CategoryOption.Name);
            pictureBox1.Hide();
            pictureBox2.Hide();
            AdaptToErrorImage(textBoxEx1, pictureBox1);
            AdaptToErrorImage(textBoxEx2, pictureBox2);
            textBoxEx2.TextChanged += (s, e) => PriceTextChanged?.Invoke(this, textBoxEx2.Text);
        }

        public event EventHandler? Loaded;

        public event EventHandler<string>? PriceTextChanged;

        public event EventHandler? SaveChosen;

        public event EventHandler? NewCategoryChosen;

        // Hides the obsolete Form.Closed on purpose; the view interface names its event Closed.
        public new event EventHandler? Closed;

        public override Size MaximumSize
        {
            get => Size.Empty;
            set => base.MaximumSize = value;
        }

        public string Barcode => textBoxEx1.Text;

        // Hides Control.ProductName (the assembly product name), which the editor does not use.
        public new string ProductName => textBox1.Text;

        public string PriceText => textBoxEx2.Text;

        public int? CategoryId => (comboBox2.SelectedItem as CategoryOption)?.Id;

        public void ShowCategories(IReadOnlyList<CategoryOption> categories)
        {
            var selected = CategoryId;
            comboBox2.Items.Clear();
            foreach (var category in categories) comboBox2.Items.Add(category);
            comboBox2.SelectedIndex = 0;
            for (var i = 0; i < comboBox2.Items.Count; i++)
                if (comboBox2.Items[i] is CategoryOption option && option.Id == selected) comboBox2.SelectedIndex = i;
        }

        public void ShowError(ProductField field, string? message)
        {
            switch (field)
            {
                case ProductField.Price:
                    ShowFieldError(textBoxEx2, pictureBox2, message);
                    break;
                case ProductField.Barcode:
                    ShowFieldError(textBoxEx1, pictureBox1, message);
                    if (message != null) MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    break;
                default:
                    if (message != null) MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    break;
            }
        }

        public void ShowSaved(string message) => MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);

        public void ClearInput()
        {
            textBox1.Clear();
            textBoxEx1.Clear();
            textBoxEx2.Clear();
            comboBox2.SelectedIndex = comboBox2.Items.Count > 0 ? 0 : -1;
            ShowFieldError(textBoxEx1, pictureBox1, null);
            ShowFieldError(textBoxEx2, pictureBox2, null);
            textBox1.Focus();
        }

        public void ShowBusy(bool busy)
        {
            metroButton1.Enabled = !busy;
            UseWaitCursor = busy;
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

        private static void AdaptToErrorImage(Control target, Control errorImage) =>
            target.Width = (errorImage.Visible ? errorImage.Left - 8 : errorImage.Right) - target.Left;

        private void ShowFieldError(Control field, PictureBox icon, string? message)
        {
            icon.Visible = message != null;
            _tips.SetToolTip(icon, message ?? string.Empty);
            AdaptToErrorImage(field, icon);
        }

        private void MetroButton1_Click(object? sender, EventArgs e) => SaveChosen?.Invoke(this, EventArgs.Empty);

        private void ModernButton2_Click(object? sender, EventArgs e) => NewCategoryChosen?.Invoke(this, EventArgs.Empty);
    }
}
