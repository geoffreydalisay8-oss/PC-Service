using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using PCServicesSystem.Controllers;
using PCServicesSystem.Views.Components;

namespace PCServicesSystem.Views.Screens
{
    public sealed class MySubscriptionView : ScreenBase
    {
        private readonly SubscriptionsController _controller = new SubscriptionsController();
        private readonly Panel _warningBanner;
        private readonly Label _warningLabel;
        private readonly StatCardTile _statPlan;
        private readonly StatCardTile _statStatus;
        private readonly StatCardTile _statExpiry;
        private readonly StyledGrid _grid = new StyledGrid();
        private readonly EmptyState _empty;
        private readonly ListFooter _footer = new ListFooter();

        public MySubscriptionView()
        {
            var header = new PageHeader("My subscription", "Read-only overview of your company's current plan and expiry.");

            _warningBanner = new Panel { Dock = DockStyle.Top, Height = 42, BackColor = Theme.PillPendingBg, Padding = new Padding(Theme.Space4, 0, Theme.Space4, 0), Visible = false };
            _warningLabel = new Label { Dock = DockStyle.Fill, ForeColor = Theme.PillPendingFg, Font = Theme.SmallBoldFont, TextAlign = System.Drawing.ContentAlignment.MiddleLeft };
            _warningBanner.Controls.Add(_warningLabel);

            var stats = new StatCardRow();
            _statPlan = stats.AddCard("Active plan", "\u2014", Theme.Accent);
            _statStatus = stats.AddCard("Status", "\u2014", Theme.Success);
            _statExpiry = stats.AddCard("Expires on", "\u2014", Theme.Warning);

            _empty = new EmptyState("\u2605", "No subscription found", "Contact your Super admin to assign a company subscription plan.");
            _empty.Visible = false;

            var card = new SurfaceCard();
            card.Controls.Add(_empty);
            card.Controls.Add(_grid);
            card.Controls.Add(_footer);

            Controls.Add(card);
            Controls.Add(stats);
            Controls.Add(_warningBanner);
            Controls.Add(header);

            Disposed += (s, e) => _controller.Dispose();
        }

        public override async Task LoadScreenAsync()
        {
            try
            {
                var items = await _controller.LoadForCompanyAsync();
                var active = items.OrderByDescending(x => x.EndDate).FirstOrDefault();
                if (active != null)
                {
                    _statPlan.ValueText = active.PlanName;
                    _statStatus.ValueText = active.Status;
                    _statExpiry.ValueText = active.EndDate.ToString("MMM d, yyyy");
                    int daysLeft = (active.EndDate.Date - DateTime.Today).Days;
                    _warningBanner.Visible = daysLeft <= 14;
                    if (daysLeft < 0) _warningLabel.Text = "Warning: Your subscription expired " + Math.Abs(daysLeft) + " day(s) ago. Contact your Super admin to renew.";
                    else if (daysLeft <= 14) _warningLabel.Text = "Notice: Your subscription expires in " + daysLeft + " day(s) (" + active.EndDate.ToString("MMM d, yyyy") + ").";
                }
                _grid.DataSource = null;
                _grid.DataSource = items.Select(x => new { Plan = x.PlanName, x.Price, StartDate = x.StartDate, EndDate = x.EndDate, x.Status }).ToList();
                _grid.Visible = items.Count > 0;
                _empty.Visible = items.Count == 0;
                _footer.UpdateCounts(items.Count, items.Count, 0);
            }
            catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "My subscription", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }
    }
}
