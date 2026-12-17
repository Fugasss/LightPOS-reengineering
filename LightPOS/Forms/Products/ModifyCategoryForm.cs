#nullable enable
using System;
using System.ComponentModel;
using System.Windows.Forms;
using LightPOS.Presentation;

namespace NickAc.LightPOS.Frontend.Forms.Products
{
    /// <summary>Creates categories (passive view of <see cref="CategoryEditorPresenter"/>).</summary>
    public partial class ModifyCategoryForm : TemplateForm, ICategoryEditorView
    {
        private readonly ToolTip _tips = new ToolTip();

        public ModifyCategoryForm()
        {
            InitializeComponent();
            errorImage.Hide();
            simpleSelectionControl1.OptionEnum = typeof(TaxChoice);
            simpleSelectionControl1.SelectedEnumValue = TaxChoice.TwentyThree;
            percentageUpDown1.Visible = false;
            simpleSelectionControl1.SelectionChanged += (s, e) => percentageUpDown1.Visible = Equals(e.NewEnumItem, TaxChoice.Custom);
            translationHelper1.Translate(this);
        }

        public event EventHandler? SaveChosen;

        // Hides the obsolete Form.Closed on purpose; the view interface names its event Closed.
        public new event EventHandler? Closed;

        public string CategoryName => textBox1.Text;

        public TaxPreset Preset => (TaxChoice)simpleSelectionControl1.SelectedEnumValue switch
        {
            TaxChoice.Six => TaxPreset.Six,
            TaxChoice.Thirteen => TaxPreset.Thirteen,
            TaxChoice.TwentyThree => TaxPreset.TwentyThree,
            _ => TaxPreset.Custom,
        };

        // The control's Value is a fraction; the view reports the percentage it shows.
        public decimal CustomPercent => percentageUpDown1.Value * 100m;

        public void ShowError(string? message)
        {
            errorImage.Visible = message != null;
            _tips.SetToolTip(errorImage, message ?? string.Empty);
            if (message != null) MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        public void ShowSaved(string message) => MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);

        public void ClearInput()
        {
            textBox1.Clear();
            simpleSelectionControl1.SelectedEnumValue = TaxChoice.TwentyThree;
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            Closed?.Invoke(this, EventArgs.Empty);
        }

        private void MetroButton1_Click(object? sender, EventArgs e) => SaveChosen?.Invoke(this, EventArgs.Empty);

        // The presets of the legacy form; the selection control shows their descriptions.
        private enum TaxChoice
        {
            [Description("6%")] Six,
            [Description("13%")] Thirteen,
            [Description("23%")] TwentyThree,
            Custom,
        }
    }
}
