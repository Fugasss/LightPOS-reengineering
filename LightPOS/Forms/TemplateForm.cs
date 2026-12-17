//
// Copyright (c) NickAc. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
//

using System;
using System.Drawing;
using System.Windows.Forms;
using NickAc.LightPOS.Frontend.Controls;
using NickAc.ModernUIDoneRight.Forms;
using NickAc.ModernUIDoneRight.Objects;

namespace NickAc.LightPOS.Frontend.Forms
{
    public partial class TemplateForm : ModernForm
    {
        // The windows are full-screen without a title bar. The arrow closes this window, which
        // returns to the window that opened it; on the first window it ends the application.
        private readonly BackButton _back = new BackButton { Size = new Size(40, 40), Location = new Point(5, 5) };

        public new void CenterToParent()
        {
            base.CenterToParent();
        }
        public new void CenterToScreen()
        {
            base.CenterToScreen();
        }

        public TemplateForm()
        {
            InitializeComponent();
            appBar1.MouseClick += (s, e) =>
            {
                if (appBar1.TextRectangle.Contains(e.Location) && Owner != null)
                    Close();
            };
            AutoScaleMode = AutoScaleMode.None;
            _back.Click += (s, e) => Close();
            // Some windows change the colours of the bar after loading; the arrow follows the bar.
            appBar1.Paint += (s, e) => _back.ApplyColors(appBar1.ColorScheme);
            appBar1.Controls.Add(_back);
            appBar1.TextLeftInset = _back.Right;
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            ColorScheme = DefaultColorSchemes.Blue;
            _back.AccessibleName = Owner != null ? "Back" : "Exit";
        }

        protected override void WndProc(ref Message m)
        {
            // Suppress the WM_UPDATEUISTATE message
            if (m.Msg == 0x128) return;
            base.WndProc(ref m);
        }
    }
}
