#nullable enable
using System;
using System.Drawing;
using System.Windows.Forms;
using LightPOS.Presentation;

namespace NickAc.LightPOS.Frontend.Forms
{
    /// <summary>The management window (passive view of <see cref="ManagementPresenter"/>).</summary>
    public partial class ManagementForm : TemplateForm, IManagementView
    {
        public ManagementForm()
        {
            InitializeComponent();
            translationHelper1.Translate(this);
        }

        public event EventHandler? Loaded;

        public event EventHandler? ProductsChosen;

        public event EventHandler? CategoriesChosen;

        public event EventHandler? EditUserChosen;

        public event EventHandler? NewUserChosen;

        // Hides the obsolete Form.Closed on purpose; the view interface names its event Closed.
        public new event EventHandler? Closed;

        public override Size MaximumSize
        {
            get => Size.Empty;
            set => base.MaximumSize = value;
        }

        public void SetAvailable(bool products, bool categories, bool editUser, bool newUser)
        {
            tilePanelReborn1.Visible = products;
            tilePanelReborn4.Visible = categories;
            tilePanelReborn2.Visible = editUser;
            tilePanelReborn3.Visible = newUser;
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

        private void TilePanelReborn1_Click(object? sender, EventArgs e) => ProductsChosen?.Invoke(this, EventArgs.Empty);

        private void TilePanelReborn2_Click(object? sender, EventArgs e) => EditUserChosen?.Invoke(this, EventArgs.Empty);

        private void TilePanelReborn3_Click(object? sender, EventArgs e) => NewUserChosen?.Invoke(this, EventArgs.Empty);

        private void TilePanelReborn4_Click(object? sender, EventArgs e) => CategoriesChosen?.Invoke(this, EventArgs.Empty);
    }
}
