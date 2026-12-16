//
// Copyright (c) NickAc. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
//

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using LightPOS.Presentation;
using NickAc.LightPOS.Frontend.Properties;
using NickAc.ModernUIDoneRight.Controls;
using NickAc.ModernUIDoneRight.Objects;

namespace NickAc.LightPOS.Frontend.Controls
{
    /// <summary>User tiles; raises <see cref="UserClick"/> with the id of the chosen user.</summary>
    public class UserPanel : FlowLayoutPanel
    {
        public const int ControlPadding = 8;

        public event EventHandler<int> UserClick;

        /// <summary>Set by the selection form's designer; what a user may do to themselves is decided by the services.</summary>
        public bool CanSelectCurrentUser { get; set; } = true;

        public ColorScheme ColorScheme { get; set; } = DefaultColorSchemes.Blue;

        public int MaxTilesPerRow { get; set; } = 3;

        public int TileSize { get; set; } = 145;

        public void SetupUsers(IReadOnlyList<UserTile> users)
        {
            // Dispose from the end: disposing removes a control, and enumerating while removing
            // skipped every second tile (F7).
            for (var i = Controls.Count - 1; i >= 0; i--) Controls[i].Dispose();

            var tileSz = new Size(TileSize, TileSize);
            var numberOfColumns = users.Count > 0 ? Math.Min(MaxTilesPerRow, users.Count) : MaxTilesPerRow;
            var numberOfRows = users.Count / numberOfColumns + (users.Count % numberOfColumns > 0 ? 1 : 0);
            Width = ControlPadding + numberOfColumns * (ControlPadding + tileSz.Width);
            Height = ControlPadding + Math.Max(1, numberOfRows) * (ControlPadding + tileSz.Height);
            foreach (var user in users)
            {
                var tile = new TilePanelReborn
                {
                    Tag = user.Id,
                    Size = tileSz,
                    Text = user.IsActive ? user.Name : user.Name + " (inactive)",
                    Image = Resources.ic_person_white_48dp_2x,
                    CanBeHovered = true,
                    BackColor = user.IsActive ? ColorScheme.PrimaryColor : SystemColors.ControlDark,
                    ForeColor = ColorScheme.ForegroundColor,
                    Flat = true
                };
                tile.Click += (s, e) => UserClick?.Invoke(this, user.Id);
                Controls.Add(tile);
            }
        }
    }
}
