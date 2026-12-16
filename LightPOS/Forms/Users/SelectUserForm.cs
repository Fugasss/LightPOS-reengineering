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

namespace NickAc.LightPOS.Frontend.Forms.Users
{
    /// <summary>Chooses a user to edit (passive view of <see cref="SelectUserPresenter"/>).</summary>
    public partial class SelectUserForm : TemplateForm, ISelectUserView
    {
        private const int TileSize = 150;

        public SelectUserForm()
        {
            InitializeComponent();
            panel1.TileSize = TileSize;
            WindowState = FormWindowState.Maximized;
            translationHelper1.Translate(this);
            panel1.UserClick += (s, id) => UserChosen?.Invoke(this, id);
        }

        public event EventHandler? Loaded;

        public event EventHandler<int>? UserChosen;

        // Hides the obsolete Form.Closed on purpose; the view interface names its event Closed.
        public new event EventHandler? Closed;

        public override Size MaximumSize
        {
            get => Size.Empty;
            set => base.MaximumSize = value;
        }

        public void ShowUsers(IReadOnlyList<UserTile> users)
        {
            panel1.SetupUsers(users);
            label1.Hide();
            panel1.Show();
            Recenter(panel1);
        }

        public void Accept(int userId)
        {
            DialogResult = DialogResult.OK;
            Close();
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            panel1.Hide();
            Recenter(label1);
            Loaded?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            Closed?.Invoke(this, EventArgs.Empty);
        }

        private static void Recenter(Control c)
        {
            if (c?.Parent == null) return;
            c.Left = (c.Parent.ClientSize.Width - c.Width) / 2;
            c.Top = (c.Parent.ClientSize.Height - c.Height) / 2;
        }
    }
}
