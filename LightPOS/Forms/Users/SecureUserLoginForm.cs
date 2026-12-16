//
// Copyright (c) NickAc. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
//

#nullable enable
using System;
using System.Drawing;
using System.Windows.Forms;
using NickAc.LightPOS.Backend.Translation;
using NickAc.LightPOS.Frontend.Controls;
using NickAc.LightPOS.Frontend.Utils;
using NickAc.ModernUIDoneRight.Controls;
using NickAc.ModernUIDoneRight.Forms;

namespace NickAc.LightPOS.Frontend.Forms.Users
{
    /// <summary>
    /// Asks for a password and returns it; it checks nothing itself. The login presenter signs in
    /// through AuthenticationService and calls it again with the reason when that fails.
    /// </summary>
    internal sealed class SecureUserLoginForm : ModernForm
    {
        private const int ControlPadding = 8;
        private readonly TextBoxEx _password;

        private SecureUserLoginForm(string userName, string? problem)
        {
            AutoScaleMode = AutoScaleMode.None;
            Size = new Size(345, problem is null ? 192 : 222);
            Sizable = false;
            TitlebarVisible = false;
            Opacity = 0;
            TopMost = true;
            KeyPreview = true;

            using var translation = new TranslationHelper();
            var title = AddCentered(new Label
            {
                AutoSize = true,
                BackColor = Color.Transparent,
                Text = translation.GetTranslation("user_login_simple_title"),
                Font = new Font(Font.FontFamily, 16),
                Top = ControlPadding,
            });
            var name = AddCentered(new Label
            {
                AutoSize = true,
                BackColor = Color.Transparent,
                Text = userName,
                Font = new Font(Font.FontFamily, 12),
                Top = title.Bottom + ControlPadding,
            });
            _password = AddCentered(new TextBoxEx
            {
                Font = name.Font,
                UseSystemPasswordChar = true,
                Width = 241,
                Top = name.Bottom + 2 * ControlPadding,
            });
            var bottom = _password.Bottom;
            if (problem is not null)
            {
                bottom = AddCentered(new Label
                {
                    AutoSize = true,
                    BackColor = Color.Transparent,
                    ForeColor = Color.Firebrick,
                    Text = problem,
                    Top = _password.Bottom + ControlPadding,
                }).Bottom;
            }

            var ok = AddCentered(new ModernButton
            {
                Text = translation.GetTranslation("user_login_okbutton"),
                Size = new Size(86, 38),
                Top = bottom + ControlPadding,
            });
            ok.Click += (s, e) =>
            {
                if (string.IsNullOrEmpty(_password.Text)) return;
                DialogResult = DialogResult.OK;
                Close();
            };
            AcceptButton = ok;
            Load += (s, e) =>
            {
                var from = Opacity;
                EaseAnimation.Start(400, progress => Opacity = from + (1d - from) * progress);
            };
        }

        /// <summary>The typed password, or null when the user cancelled with Escape.</summary>
        public static string? Ask(IWin32Window? owner, string userName, string? problem)
        {
            using var form = new SecureUserLoginForm(userName, problem);
            form.StartPosition = FormStartPosition.CenterScreen;
            return form.ShowDialog(owner) == DialogResult.OK ? form._password.Text : null;
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            if (e.KeyCode != Keys.Escape || e.Control || e.Alt || e.Shift) return;
            e.Handled = e.SuppressKeyPress = true;
            Close();
        }

        private T AddCentered<T>(T control)
            where T : Control
        {
            Controls.Add(control);
            control.Left = (ClientSize.Width - control.Width) / 2;
            return control;
        }
    }
}
