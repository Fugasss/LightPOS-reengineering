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
    /// <summary>The login window (passive view of <see cref="LoginPresenter"/>).</summary>
    public partial class UserLoginForm : TemplateForm, ILoginView
    {
        public UserLoginForm()
        {
            InitializeComponent();
            WindowState = FormWindowState.Maximized;
            translationHelper1.Translate(this);
            // The release version (major.minor.build), the same as in the assembly and the release tag.
            Text = $"{Text} ({Application.ProductVersion})";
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

        public void ShowBusy(bool busy)
        {
            label1.Visible = busy;
            panel1.Visible = !busy;
            UseWaitCursor = busy;
            Recenter(busy ? label1 : panel1);
        }

        public void ShowUsers(IReadOnlyList<UserTile> users)
        {
            panel1.SetupUsers(users);
            Recenter(panel1);
        }

        // The menu opens as a dialog owned by this window, so this window stays behind it.
        public void HideWhileAway()
        {
        }

        public void ShowAgain() => Activate();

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

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (panel1 != null) Recenter(panel1);
            if (label1 != null) Recenter(label1);
        }

        private static void Recenter(Control c)
        {
            if (c?.Parent == null) return;
            c.Left = (c.Parent.ClientSize.Width - c.Width) / 2;
            c.Top = (c.Parent.ClientSize.Height - c.Height) / 2;
        }
    }
}
