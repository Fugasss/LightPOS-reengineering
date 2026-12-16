//
// Copyright (c) NickAc. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
//

#nullable enable
using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using LightPOS.Core.Domain;
using LightPOS.Presentation;
using NickAc.ModernUIDoneRight.Objects.MenuItems;

namespace NickAc.LightPOS.Frontend.Forms.Users
{
    /// <summary>
    /// Creates the first administrator, creates users or edits one (passive view of
    /// <see cref="UserEditorPresenter"/>). The permission checks are in UserService.
    /// </summary>
    public partial class ModifyUserForm : TemplateForm, IUserEditorView
    {
        // Translation keys of the legacy permission descriptions, in the order they are listed.
        private static readonly (Permissions Flag, string Key)[] PermissionTexts =
        [
            (Permissions.DoSale, "permissions_do_sale"),
            (Permissions.PrintReceipt, "permissions_print_receipt"),
            (Permissions.CreateUser, "permissions_create_user"),
            (Permissions.RemoveUser, "permissions_remove_user"),
            (Permissions.ModifyUser, "permissions_modify_user"),
            (Permissions.ApplyDiscount, "permissions_apply_discounts"),
            (Permissions.CreateProducts, "permissions_create_product"),
            (Permissions.ModifyProducts, "permissions_modify_product"),
            (Permissions.RemoveProducts, "permissions_remove_product"),
        ];

        private AppBarMenuTextItem? _deactivateItem;

        public ModifyUserForm()
        {
            InitializeComponent();
            WindowState = FormWindowState.Maximized;
            checkedListBox1.CheckOnClick = true;
            foreach (var (flag, key) in PermissionTexts)
                checkedListBox1.Items.Add(new PermissionItem(flag, translationHelper1.GetTranslation(key) ?? flag.ToString()));
        }

        public event EventHandler? Loaded;

        public event EventHandler? SaveChosen;

        public event EventHandler? DeactivateChosen;

        // Hides the obsolete Form.Closed on purpose; the view interface names its event Closed.
        public new event EventHandler? Closed;

        public override Size MaximumSize
        {
            get => Size.Empty;
            set => base.MaximumSize = value;
        }

        public string UserName => textBox1.Text;

        public string Password => textBoxEx1.Text;

        public Permissions SelectedPermissions => checkedListBox1.CheckedItems.OfType<PermissionItem>()
            .Aggregate(Permissions.None, (all, item) => all | item.Flag);

        public void ShowMode(UserEditorMode mode)
        {
            if (mode == UserEditorMode.Edit)
                translationHelper1.SetTranslationLocation(metroButton1, "edit_user_okbutton");
            translationHelper1.Translate(this);
        }

        public void ShowUser(string userName, Permissions permissions, bool permissionsEditable)
        {
            textBox1.Text = userName;
            for (var i = 0; i < checkedListBox1.Items.Count; i++)
                checkedListBox1.SetItemChecked(i, permissions.HasFlag(((PermissionItem)checkedListBox1.Items[i]).Flag));
            checkedListBox1.Enabled = permissionsEditable;
        }

        public void SetDeactivateAvailable(bool available)
        {
            if (available && _deactivateItem == null)
            {
                _deactivateItem = new AppBarMenuTextItem(translationHelper1.GetTranslation("edit_user_delete"));
                _deactivateItem.Click += (s, e) =>
                {
                    if (MessageBox.Show(this, $"Deactivate {textBox1.Text}? The user keeps their sales and audit records but can no longer sign in.",
                            Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                        DeactivateChosen?.Invoke(this, EventArgs.Empty);
                };
                appBar1.MenuItems.Add(_deactivateItem);
            }
            else if (!available && _deactivateItem != null)
            {
                appBar1.MenuItems.Remove(_deactivateItem);
                _deactivateItem = null;
            }

            appBar1.Invalidate();
        }

        public void ShowError(string? message)
        {
            if (message != null) MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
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

        private void MetroButton1_Click(object? sender, EventArgs e) => SaveChosen?.Invoke(this, EventArgs.Empty);

        private sealed record PermissionItem(Permissions Flag, string Text)
        {
            public override string ToString() => Text;
        }
    }
}
