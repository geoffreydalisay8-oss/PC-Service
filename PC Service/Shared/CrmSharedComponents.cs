using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace PCServicesSystem.Views.Components
{
    public sealed class TimelineEvent
    {
        public DateTime Timestamp { get; set; }
        public string Title { get; set; }
        public string Detail { get; set; }
        public string Category { get; set; }
    }

    /// <summary>Vertical list of dated events with accent markers and connecting rail.</summary>
    public sealed class TimelineView : Panel
    {
        private readonly Panel _list;

        public TimelineView()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            AutoScroll = true;
            BackColor = Theme.CardBg;
            Padding = new Padding(Theme.Space4, Theme.Space3, Theme.Space4, Theme.Space3);

            _list = new Panel { Dock = DockStyle.Top, AutoSize = true, BackColor = Theme.CardBg };
            Controls.Add(_list);
        }

        public void SetEvents(IEnumerable<TimelineEvent> events)
        {
            _list.SuspendLayout();
            _list.Controls.Clear();
            int y = 0;
            int count = 0;
            if (events != null)
            {
                foreach (var ev in events)
                {
                    var row = new Panel { Location = new Point(0, y), Width = Math.Max(360, Width - 36), Height = 58, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, BackColor = Theme.CardBg };
                    var cat = ev.Category ?? "Event";
                    row.Paint += (s, e) =>
                    {
                        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                        Color bg, fg;
                        Theme.GetStatusPillColors(cat, out bg, out fg);
                        using (var rail = new Pen(Theme.Border, 2F))
                            e.Graphics.DrawLine(rail, 9, 14, 9, row.Height);
                        using (var dot = new SolidBrush(fg))
                            e.Graphics.FillEllipse(dot, 4, 6, 10, 10);
                    };

                    var lblTitle = new Label
                    {
                        Text = ev.Title ?? "",
                        Font = Theme.BodyBoldFont,
                        ForeColor = Theme.TextPrimary,
                        Location = new Point(24, 2),
                        AutoSize = true
                    };
                    var lblDate = new Label
                    {
                        Text = ev.Timestamp.ToLocalTime().ToString("MMM d, yyyy  h:mm tt", CultureInfo.CurrentCulture),
                        Font = Theme.SmallFont,
                        ForeColor = Theme.TextSecondary,
                        Dock = DockStyle.Right,
                        Width = 150,
                        TextAlign = ContentAlignment.TopRight
                    };
                    var lblDetail = new Label
                    {
                        Text = ev.Detail ?? "",
                        Font = Theme.SmallFont,
                        ForeColor = Theme.TextSecondary,
                        Location = new Point(24, 24),
                        Size = new Size(Math.Max(260, row.Width - 36), 30)
                    };
                    row.Controls.Add(lblDate);
                    row.Controls.Add(lblTitle);
                    row.Controls.Add(lblDetail);
                    _list.Controls.Add(row);
                    y += 60;
                    count++;
                }
            }

            if (count == 0)
            {
                _list.Controls.Add(new Label
                {
                    Text = "No timeline events recorded yet.",
                    Font = Theme.BodyFont,
                    ForeColor = Theme.TextSecondary,
                    Location = new Point(0, Theme.Space2),
                    AutoSize = true
                });
                y = 40;
            }
            _list.Height = y;
            _list.ResumeLayout(true);
        }
    }

    /// <summary>Reusable customer detail popup with status pill, tier, points, and full timeline.</summary>
    public sealed class CustomerPopup : Form
    {
        public CustomerPopup(
            string customerName,
            string phone,
            string email,
            string customerStatus,
            string tier,
            int points,
            IEnumerable<TimelineEvent> timeline)
        {
            DoubleBuffered = true;
            Text = "Customer — " + customerName;
            Size = new Size(640, 560);
            MinimumSize = new Size(520, 440);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.PageBg;
            Font = Theme.BodyFont;

            var header = new Panel { Dock = DockStyle.Top, Height = 104, BackColor = Theme.CardBg, Padding = new Padding(Theme.Space4) };
            header.Paint += (s, e) => { using (var p = new Pen(Theme.Border)) e.Graphics.DrawLine(p, 0, header.Height - 1, header.Width, header.Height - 1); };

            var lblName = new Label { Text = customerName, Font = Theme.PageTitleFont, ForeColor = Theme.TextPrimary, Location = new Point(Theme.Space4, Theme.Space3), AutoSize = true };
            var lblContact = new Label
            {
                Text = "Phone: " + (string.IsNullOrWhiteSpace(phone) ? "\u2014" : phone) +
                       "   \u2022   Email: " + (string.IsNullOrWhiteSpace(email) ? "\u2014" : email),
                Font = Theme.SmallFont,
                ForeColor = Theme.TextSecondary,
                Location = new Point(Theme.Space4, 48),
                AutoSize = true
            };
            var lblMeta = new Label
            {
                Text = "Status: " + (string.IsNullOrWhiteSpace(customerStatus) ? "New" : customerStatus) +
                       "   \u2022   Tier: " + (string.IsNullOrWhiteSpace(tier) ? "Standard" : tier) +
                       "   \u2022   Points: " + points.ToString("N0", CultureInfo.CurrentCulture),
                Font = Theme.SmallBoldFont,
                ForeColor = Theme.Accent,
                Location = new Point(Theme.Space4, 72),
                AutoSize = true
            };
            header.Controls.AddRange(new Control[] { lblName, lblContact, lblMeta });

            var tl = new TimelineView();
            tl.SetEvents(timeline);

            var card = new SurfaceCard();
            card.Controls.Add(tl);

            var host = new Panel { Dock = DockStyle.Fill, Padding = new Padding(Theme.Space4), BackColor = Theme.PageBg };
            host.Controls.Add(card);

            var footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 54, FlowDirection = FlowDirection.RightToLeft, BackColor = Theme.CardBg, Padding = new Padding(Theme.Space4, 9, Theme.Space4, 9) };
            var btnClose = new Button { Text = "Close", Width = 92, Height = 36, DialogResult = DialogResult.Cancel };
            Theme.ApplyOutlineButton(btnClose);
            footer.Controls.Add(btnClose);
            CancelButton = btnClose;

            Controls.Add(host);
            Controls.Add(footer);
            Controls.Add(header);
        }
    }

    /// <summary>Themed confirmation dialog supporting Esc to cancel.</summary>
    public static class ConfirmDialog
    {
        public static bool Show(IWin32Window owner, string title, string message, string confirmText = "Confirm", bool danger = false)
        {
            using (var dlg = new Form
            {
                Text = title,
                Size = new Size(420, 200),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Theme.CardBg,
                Font = Theme.BodyFont
            })
            {
                var lbl = new Label { Text = message, Location = new Point(24, 24), Size = new Size(356, 68), ForeColor = Theme.TextPrimary };
                var ok = new Button { Text = confirmText, Location = new Point(182, 108), Size = new Size(104, 36), DialogResult = DialogResult.OK };
                var cancel = new Button { Text = "Cancel", Location = new Point(294, 108), Size = new Size(86, 36), DialogResult = DialogResult.Cancel };
                if (danger) Theme.ApplyDangerOutlineButton(ok); else Theme.ApplyPrimaryButton(ok);
                Theme.ApplyOutlineButton(cancel);
                dlg.Controls.AddRange(new Control[] { lbl, ok, cancel });
                dlg.AcceptButton = ok;
                dlg.CancelButton = cancel;
                return dlg.ShowDialog(owner) == DialogResult.OK;
            }
        }
    }

    /// <summary>Non-blocking toast notification anchored to the bottom-right of a parent form.</summary>
    public static class ToastNotification
    {
        public static void Show(Form host, string message, bool isError = false)
        {
            if (host == null || host.IsDisposed) return;
            var toast = new Panel
            {
                Size = new Size(320, 44),
                BackColor = isError ? Theme.Danger : Theme.SidebarBg,
                Anchor = AnchorStyles.Bottom | AnchorStyles.Right
            };
            toast.Location = new Point(Math.Max(16, host.ClientSize.Width - toast.Width - 24), Math.Max(16, host.ClientSize.Height - toast.Height - 24));
            var lbl = new Label
            {
                Text = message,
                Dock = DockStyle.Fill,
                ForeColor = Theme.TextOnDark,
                Font = Theme.SmallBoldFont,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(Theme.Space3, 0, Theme.Space3, 0)
            };
            toast.Controls.Add(lbl);
            host.Controls.Add(toast);
            toast.BringToFront();

            var timer = new Timer { Interval = 2800 };
            timer.Tick += (s, e) =>
            {
                timer.Stop();
                timer.Dispose();
                if (!host.IsDisposed && host.Controls.Contains(toast))
                {
                    host.Controls.Remove(toast);
                    toast.Dispose();
                }
            };
            timer.Start();
        }
    }
}
