using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Drawing.Drawing2D;
using System.Threading.Tasks;
using System.Windows.Forms;
using PCServicesSystem.Controllers;
using PCServicesSystem.Models;
using PCServicesSystem.Views.Components;

namespace PCServicesSystem.Views.Shell
{
    /// <summary>
    /// Single role-based application shell with a fixed 200px sidebar, header bar, and UserControl content host.
    /// </summary>
    public sealed class MainShell : Form
    {
        private readonly UserRole _role;
        private readonly Panel _sidebar;
        private readonly FlowLayoutPanel _menuList;
        private readonly Panel _header;
        private readonly Panel _contentHost;
        private readonly Dictionary<ScreenKey, Button> _menuButtons = new Dictionary<ScreenKey, Button>();
        private NavigationController _nav;
        private ScreenKey _currentScreen;

        public static Func<ScreenKey, UserRole, ScreenBase> ScreenFactory { get; set; }

        public MainShell(UserRole role)
        {
            _role = role;
            DoubleBuffered = true;
            Text = "PC Services System (CRM)";
            MinimumSize = new Size(1024, 700);
            ClientSize = new Size(1280, 780);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.PageBg;
            Font = Theme.BodyFont;

            // Fixed 200px dark sidebar
            _sidebar = new Panel
            {
                Dock = DockStyle.Left,
                Width = Theme.SidebarWidth,
                BackColor = Theme.SidebarBg
            };

            // Brand + gradient logo badge + role label
            var brandPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 82,
                BackColor = Theme.SidebarBg
            };
            brandPanel.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var logoRect = new Rectangle(16, 20, 38, 38);
                using (var path = Theme.RoundedRect(logoRect, 10))
                using (var grad = new LinearGradientBrush(logoRect, Theme.Accent, Theme.AccentLight, 45F))
                    e.Graphics.FillPath(grad, path);
                using (var logoFont = Theme.Font(11F, FontStyle.Bold))
                    TextRenderer.DrawText(e.Graphics, "PC", logoFont, logoRect, Color.White,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                using (var div = new Pen(Theme.SidebarDivider))
                    e.Graphics.DrawLine(div, 16, brandPanel.Height - 1, brandPanel.Width - 16, brandPanel.Height - 1);
            };
            var lblApp = new Label
            {
                Text = "PC Services",
                Font = Theme.Font(12.5F, FontStyle.Bold),
                ForeColor = Theme.TextOnDark,
                AutoSize = true,
                BackColor = Color.Transparent,
                Location = new Point(64, 20)
            };
            var lblRole = new Label
            {
                Text = RoleMenuConfig.GetRoleSubtitle(_role),
                Font = Theme.SmallFont,
                ForeColor = Theme.SidebarMuted,
                AutoSize = true,
                BackColor = Color.Transparent,
                Location = new Point(64, 42)
            };
            brandPanel.Controls.Add(lblApp);
            brandPanel.Controls.Add(lblRole);

            // Log out pinned to bottom with divider
            var bottomPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 60,
                BackColor = Theme.SidebarBg,
                Padding = new Padding(Theme.Space2, Theme.Space2, Theme.Space2, Theme.Space3)
            };
            bottomPanel.Paint += (s, e) =>
            {
                using (var pen = new Pen(Theme.SidebarDivider))
                    e.Graphics.DrawLine(pen, Theme.Space3, 0, bottomPanel.Width - Theme.Space3, 0);
            };
            var btnLogout = CreateSidebarButton("\u21A9", "Log out");
            btnLogout.Dock = DockStyle.Fill;
            btnLogout.Click += (s, e) => ConfirmLogout();
            bottomPanel.Controls.Add(btnLogout);

            // Scrollable menu list generated from RoleMenuConfig
            _menuList = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                BackColor = Theme.SidebarBg,
                Padding = new Padding(10, 12, 10, 10)
            };

            var lblNavSection = new Label
            {
                Text = "MENU",
                Font = Theme.Font(7.5F, FontStyle.Bold),
                ForeColor = Theme.SidebarMuted,
                AutoSize = true,
                Margin = new Padding(10, 0, 0, 8),
                BackColor = Color.Transparent
            };
            _menuList.Controls.Add(lblNavSection);

            foreach (var item in RoleMenuConfig.GetMenuForRole(_role))
            {
                var btn = CreateSidebarButton(item.Icon, item.Label);
                var target = item.Screen;
                btn.Click += async (s, e) => await NavigateToAsync(target);
                _menuButtons[target] = btn;
                _menuList.Controls.Add(btn);
            }

            _sidebar.Controls.Add(_menuList);
            _sidebar.Controls.Add(bottomPanel);
            _sidebar.Controls.Add(brandPanel);

            // Modern top header bar with date and circular user avatar pill
            _header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 56,
                BackColor = Theme.CardBg,
                Padding = new Padding(Theme.Space6, 0, Theme.Space6, 0)
            };
            _header.Paint += (s, e) =>
            {
                using (var pen = new Pen(Theme.Border))
                    e.Graphics.DrawLine(pen, 0, _header.Height - 1, _header.Width, _header.Height - 1);
            };

            var lblDate = new Label
            {
                Text = "\uD83D\uDCC5  " + DateTime.Now.ToString("dddd, MMM d, yyyy"),
                Font = Theme.SmallFont,
                ForeColor = Theme.TextSecondary,
                AutoSize = true,
                Location = new Point(Theme.Space6, 19)
            };

            var displayUser = string.IsNullOrWhiteSpace(CurrentSession.Username) ? "User" : CurrentSession.Username;
            var displayRole = RoleMenuConfig.GetRoleSubtitle(_role);
            var initials = displayUser.Length >= 2
                ? displayUser.Substring(0, 2).ToUpperInvariant()
                : displayUser.ToUpperInvariant();

            var userBadge = new Panel
            {
                Dock = DockStyle.Right,
                Width = 280,
                BackColor = Theme.CardBg
            };
            userBadge.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var avRect = new Rectangle(userBadge.Width - 36, 11, 34, 34);
                Color avBg, avFg;
                Theme.GetAvatarColors(displayUser, out avBg, out avFg);
                using (var b = new SolidBrush(avBg))
                    e.Graphics.FillEllipse(b, avRect);
                using (var f = Theme.Font(9F, FontStyle.Bold))
                    TextRenderer.DrawText(e.Graphics, initials, f, avRect, avFg,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

                var nameRect = new Rectangle(0, 10, userBadge.Width - 46, 18);
                using (var nf = Theme.Font(9.5F, FontStyle.Bold))
                    TextRenderer.DrawText(e.Graphics, displayUser, nf, nameRect, Theme.TextPrimary,
                        TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

                var roleRect = new Rectangle(0, 28, userBadge.Width - 46, 16);
                using (var rf = Theme.Font(8F, FontStyle.Regular))
                    TextRenderer.DrawText(e.Graphics, displayRole, rf, roleRect, Theme.TextSecondary,
                        TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            };
            _header.Controls.Add(lblDate);
            _header.Controls.Add(userBadge);

            // Content host
            _contentHost = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.PageBg
            };

            var rightContainer = new Panel { Dock = DockStyle.Fill, BackColor = Theme.PageBg };
            rightContainer.Controls.Add(_contentHost);
            rightContainer.Controls.Add(_header);

            Controls.Add(rightContainer);
            Controls.Add(_sidebar);

            _nav = new NavigationController(
                _role,
                _contentHost,
                (key, r) => ScreenFactory != null ? ScreenFactory(key, r) : new PlaceholderScreen(key),
                UpdateActiveMenu);

            Shown += async (s, e) =>
            {
                await CheckTermsAcceptanceAsync();
                await _nav.NavigateDefaultAsync();
            };
        }

        private async Task CheckTermsAcceptanceAsync()
        {
            if (_role == UserRole.SuperAdmin || CurrentSession.UserId <= 0) return;
            try
            {
                using (var client = new ApiClient())
                {
                    var terms = await client.GetAsync<List<TermsItem>>("api/terms-and-conditions");
                    var latest = terms == null ? null : terms
                        .Where(x => x.IsActive)
                        .OrderByDescending(x => x.Version)
                        .FirstOrDefault();
                    if (latest == null) return;
                    if (TermsAcceptanceStore.GetAcceptedVersion(CurrentSession.UserId) >= latest.Version) return;

                    using (var dlg = new Form
                    {
                        Text = "Updated Terms and Conditions (v" + latest.Version + ")",
                        Size = new Size(560, 420),
                        FormBorderStyle = FormBorderStyle.FixedDialog,
                        StartPosition = FormStartPosition.CenterParent,
                        ControlBox = false,
                        BackColor = Theme.CardBg,
                        Font = Theme.BodyFont
                    })
                    {
                        var lblTitle = new Label
                        {
                            Text = latest.Title + " — Effective " + latest.EffectiveDate.ToString("MMM d, yyyy"),
                            Location = new Point(24, 20),
                            Size = new Size(496, 26),
                            Font = Theme.SectionTitleFont,
                            ForeColor = Theme.TextPrimary
                        };
                        var txtBody = new TextBox
                        {
                            Location = new Point(24, 54),
                            Size = new Size(496, 250),
                            Multiline = true,
                            ReadOnly = true,
                            ScrollBars = ScrollBars.Vertical,
                            BackColor = Theme.PageBg,
                            ForeColor = Theme.TextPrimary,
                            Text = latest.Content ?? string.Empty
                        };
                        var btnAccept = new Button { Text = "I accept", Location = new Point(316, 322), Size = new Size(100, 36), DialogResult = DialogResult.OK };
                        var btnDecline = new Button { Text = "Log out", Location = new Point(424, 322), Size = new Size(96, 36), DialogResult = DialogResult.Cancel };
                        Theme.ApplyPrimaryButton(btnAccept);
                        Theme.ApplyOutlineButton(btnDecline);
                        dlg.Controls.AddRange(new Control[] { lblTitle, txtBody, btnAccept, btnDecline });
                        dlg.AcceptButton = btnAccept;
                        dlg.CancelButton = btnDecline;

                        if (dlg.ShowDialog(this) == DialogResult.OK)
                            TermsAcceptanceStore.MarkAccepted(CurrentSession.UserId, latest.Version);
                        else
                            Close();
                    }
                }
            }
            catch { }
        }

        public Task<bool> NavigateToAsync(ScreenKey screen)
        {
            return _nav.NavigateAsync(screen);
        }

        private void UpdateActiveMenu(ScreenKey active)
        {
            _currentScreen = active;
            foreach (var pair in _menuButtons)
            {
                bool isActive = pair.Key == active;
                var btn = pair.Value;
                btn.BackColor = isActive ? Theme.Accent : Theme.SidebarBg;
                btn.ForeColor = isActive ? Theme.TextOnDark : Theme.SidebarText;
                btn.Font = isActive ? Theme.Font(9.5F, FontStyle.Bold) : Theme.Font(9.5F, FontStyle.Regular);
                btn.FlatAppearance.MouseOverBackColor = isActive ? Theme.AccentHover : Theme.SidebarHover;
                btn.FlatAppearance.MouseDownBackColor = isActive ? Theme.AccentPressed : Theme.SidebarHover;
            }
        }

        private static Button CreateSidebarButton(string icon, string label)
        {
            var btn = new Button
            {
                Text = " " + icon + "   " + label,
                Width = Theme.SidebarWidth - 20,
                Height = 40,
                Margin = new Padding(0, 0, 0, 4),
                FlatStyle = FlatStyle.Flat,
                UseVisualStyleBackColor = false,
                BackColor = Theme.SidebarBg,
                ForeColor = Theme.SidebarText,
                Font = Theme.Font(9.5F, FontStyle.Regular),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(10, 0, 8, 0),
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.FlatAppearance.MouseOverBackColor = Theme.SidebarHover;
            btn.FlatAppearance.MouseDownBackColor = Theme.SidebarHover;
            Theme.AttachRoundedRegion(btn, 8);
            return btn;
        }

        private void ConfirmLogout()
        {
            if (MessageBox.Show(this, "Are you sure you want to log out?", "Log out",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                Close();
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (_nav != null && _nav.ActiveScreen != null)
            {
                if (keyData == (Keys.Control | Keys.F))
                {
                    _nav.ActiveScreen.OnShortcutSearch();
                    return true;
                }
                if (keyData == (Keys.Control | Keys.N))
                {
                    _nav.ActiveScreen.OnShortcutPrimary();
                    return true;
                }
                if (keyData == Keys.Enter && ActiveControl is DataGridView)
                {
                    _nav.ActiveScreen.OnShortcutDetails();
                    return true;
                }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private sealed class PlaceholderScreen : ScreenBase
        {
            public PlaceholderScreen(ScreenKey key)
            {
                Controls.Add(new EmptyState("\u2692", key.ToString(), "Screen loading..."));
            }
        }
    }
}
