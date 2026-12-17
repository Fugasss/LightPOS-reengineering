//
// Copyright (c) NickAc. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
//

#nullable enable
using System;
using System.Drawing;
using System.Windows.Forms;
using LightPOS.Presentation;

namespace NickAc.LightPOS.Frontend.Forms
{
    /// <summary>
    /// The main menu (passive view of <see cref="MainMenuPresenter"/>). Closing it, with the title,
    /// signs the user out.
    /// </summary>
    public partial class MainMenuForm : TemplateForm, IMainMenuView
    {
        public MainMenuForm()
        {
            InitializeComponent();
            translationHelper1.Translate(this);
        }

        public event EventHandler? Loaded;

        public event EventHandler? SellChosen;

        public event EventHandler? ManageChosen;

        public event EventHandler? LogOutChosen;

        // Hides the obsolete Form.Closed on purpose; the view interface names its event Closed.
        public new event EventHandler? Closed;

        public override Size MaximumSize
        {
            get => Size.Empty;
            set => base.MaximumSize = value;
        }

        public void ShowUserName(string userName) => Text = $"{Text} - {userName}";

        public void SetSellAvailable(bool available) => tilePanelReborn1.Visible = label1.Visible = available;

        public void SetManageAvailable(bool available) => tilePanelReborn2.Visible = label2.Visible = available;

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            LogOutChosen?.Invoke(this, EventArgs.Empty);
            Closed?.Invoke(this, EventArgs.Empty);
        }

        private void MainMenuForm_Load(object? sender, EventArgs e) => Loaded?.Invoke(this, EventArgs.Empty);

        private void tilePanelReborn1_Click(object? sender, EventArgs e) => SellChosen?.Invoke(this, EventArgs.Empty);

        private void TilePanelReborn2_Click_1(object? sender, EventArgs e) => ManageChosen?.Invoke(this, EventArgs.Empty);
    }
}
