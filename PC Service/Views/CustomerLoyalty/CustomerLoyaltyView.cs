using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using PCServicesSystem.Controllers;
using PCServicesSystem.Views.Components;

namespace PCServicesSystem.Views.Screens
{
    public sealed class CustomerLoyaltyView : ScreenBase
    {
        private readonly bool _isAdmin;
        private readonly CustomerLoyaltyController _controller = new CustomerLoyaltyController();
        private readonly TabControl _tabs = new TabControl { Dock = DockStyle.Fill, Font = Theme.BodyFont };
        private readonly StatCardTile _statTotal;
        private readonly StatCardTile _statReturning;
        private readonly StatCardTile _statInactive;
        private readonly StatCardTile _statPoints;

        // Tab 1: Customers
        private readonly FilterBar _filterBar;
        private readonly StyledGrid _grid = new StyledGrid();
        private readonly EmptyState _empty;
        private readonly ListFooter _footer = new ListFooter();
        private readonly Button _btnEdit;
        private readonly Button _btnAdjust;
        private readonly Button _btnHistory;

        // Tab 2: Inactive customers (Retention)
        private readonly StyledGrid _inactiveGrid = new StyledGrid { MultiSelect = true };
        private readonly EmptyState _inactiveEmpty;
        private readonly ListFooter _inactiveFooter = new ListFooter();
        private readonly Button _btnWinBack;

        // Tab 3: Promotions
        private readonly StyledGrid _promoGrid = new StyledGrid();
        private EmptyState _promoEmpty;
        private readonly DetailPreviewBar _promoPreview = new DetailPreviewBar(68);
        private readonly ListFooter _promoFooter = new ListFooter();
        private InteractiveChartPanel _promoChart;
        private InteractiveChartPanel _promoCustomerChart;
        private Button _btnEditPromo;
        private Button _btnWithdrawPromo;
        private Button _btnTogglePromo;
        private Button _btnApprovePromo;
        private Button _btnRejectPromo;
        private Button _btnNotifyPromo;
        private bool _notifiedManagerDecisions;

        // Tab 3: Settings
        private readonly NumericUpDown _numAmtPerPt = new NumericUpDown { Minimum = 1, Maximum = 10000, DecimalPlaces = 0, Width = 140 };
        private readonly NumericUpDown _numSilver = new NumericUpDown { Minimum = 10, Maximum = 100000, Width = 120 };
        private readonly NumericUpDown _numGold = new NumericUpDown { Minimum = 50, Maximum = 100000, Width = 120 };
        private readonly NumericUpDown _numPlatinum = new NumericUpDown { Minimum = 100, Maximum = 500000, Width = 120 };
        private readonly NumericUpDown _numInactivity = new NumericUpDown { Minimum = 7, Maximum = 365, Width = 140 };
        private readonly NumericUpDown _numMilestoneVisits = new NumericUpDown { Minimum = 2, Maximum = 50, Width = 120 };
        private readonly NumericUpDown _numMilestoneBonus = new NumericUpDown { Minimum = 5, Maximum = 5000, Width = 120 };
        private readonly TextBox _txtReadyTpl = new TextBox { Width = 520 };
        private readonly TextBox _txtWinBackTpl = new TextBox { Width = 520 };

        private List<CustomerDirectoryRow> _directory = new List<CustomerDirectoryRow>();

        public CustomerLoyaltyView(UserRole role = UserRole.Manager)
        {
            _isAdmin = role == UserRole.Admin;

            var header = new PageHeader(
                _isAdmin ? "Loyalty & retention" : "Customer loyalty",
                _isAdmin
                    ? "Set company-wide loyalty policy (earn rate & tier thresholds) and monitor customer retention across all branches."
                    : "Execute and approve branch-level retention: enroll customers, adjust points, and run win-back outreach.",
                _isAdmin ? null : "+ Enroll customer",
                _isAdmin ? (EventHandler)null : (async (s, e) => await EnrollAsync()));
            if (!_isAdmin)
            {
                _btnEdit = header.AddSecondaryAction("Edit customer", async (s, e) => await EditCustomerAsync());
                _btnAdjust = header.AddSecondaryAction("Adjust points", async (s, e) => await AdjustPointsAsync());
            }
            _btnHistory = header.AddSecondaryAction("View history", async (s, e) => await ShowHistoryPopupAsync());
            header.AddSecondaryAction("Export CSV", (s, e) => ReportExporter.ExportGridToCsv(FindForm(), _grid, "customer-loyalty"));

            var stats = new StatCardRow();
            _statTotal = stats.AddCard("Total customers", "0", Theme.Accent);
            _statReturning = stats.AddCard("Returning", "0", Theme.Success);
            _statInactive = stats.AddCard("Inactive", "0", Theme.Warning);
            _statPoints = stats.AddCard("Total points", "0", Theme.PillProgressFg);

            // ---- Tab 1: Customers ----
            _filterBar = new FilterBar("Search customer, phone, email, tier...", new[] { "All", "New", "Returning", "Inactive", "Bronze", "Silver", "Gold", "Platinum" });
            _filterBar.SearchChanged += (s, e) => BindCustomers();
            _filterBar.StatusFilterChanged += (s, e) => BindCustomers();
            _statTotal.SetClickAction((s, e) => _filterBar.SelectChip("All", true));
            _statReturning.SetClickAction((s, e) => _filterBar.SelectChip("Returning", true));
            _statInactive.SetClickAction((s, e) => { _tabs.SelectedIndex = 1; });

            _empty = new EmptyState("\u2605", "No customers found", "Customers added via Service requests appear here.", "Enroll customer", async (s, e) => await EnrollAsync());
            _empty.Visible = false;

            _grid.SelectionChanged += (s, e) => UpdateSelectionState();
            _grid.CellDoubleClick += async (s, e) => { if (e.RowIndex >= 0) await ShowHistoryPopupAsync(); };

            var custCard = new SurfaceCard();
            custCard.Controls.Add(_empty);
            custCard.Controls.Add(_grid);
            custCard.Controls.Add(_footer);

            var tabCustomers = new TabPage("Customers") { BackColor = Theme.PageBg, Padding = new Padding(Theme.Space2) };
            tabCustomers.Controls.Add(custCard);
            tabCustomers.Controls.Add(_filterBar);

            // ---- Tab 2: Inactive customers ----
            var inactiveBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 46,
                BackColor = Theme.PageBg,
                Padding = new Padding(0, Theme.Space1, 0, Theme.Space1)
            };
            _btnWinBack = new Button { Text = "Send win-back message", AutoSize = true, Height = 34, Visible = !_isAdmin };
            Theme.ApplyPrimaryButton(_btnWinBack);
            _btnWinBack.Click += async (s, e) => await SendWinBackMessagesAsync();
            var lblHint = new Label
            {
                Text = _isAdmin
                    ? "Company-wide inactive customer monitor (read-only). Branch managers execute win-back outreach."
                    : "Select one or more inactive customers (Ctrl/Shift+Click) to send a win-back reminder.",
                AutoSize = true,
                ForeColor = Theme.TextSecondary,
                Font = Theme.SmallFont,
                Padding = new Padding(_isAdmin ? 0 : 12, 9, 0, 0)
            };
            if (!_isAdmin) inactiveBar.Controls.Add(_btnWinBack);
            inactiveBar.Controls.Add(lblHint);

            _inactiveEmpty = new EmptyState("\u2713", "No inactive customers", "All customers have visited within your inactivity window.");
            _inactiveEmpty.Visible = false;
            _inactiveGrid.SelectionChanged += (s, e) => UpdateInactiveSelection();

            var inactiveCard = new SurfaceCard();
            inactiveCard.Controls.Add(_inactiveEmpty);
            inactiveCard.Controls.Add(_inactiveGrid);
            inactiveCard.Controls.Add(_inactiveFooter);

            var tabInactive = new TabPage("Inactive customers") { BackColor = Theme.PageBg, Padding = new Padding(Theme.Space2) };
            tabInactive.Controls.Add(inactiveCard);
            tabInactive.Controls.Add(inactiveBar);

            // ---- Tab 3: Promotions ----
            var tabPromotions = BuildPromotionsTab();

            // ---- Tab 4: Settings ----
            var tabSettings = BuildSettingsTab();

            _tabs.TabPages.Add(tabCustomers);
            _tabs.TabPages.Add(tabInactive);
            _tabs.TabPages.Add(tabPromotions);
            _tabs.TabPages.Add(tabSettings);

            Controls.Add(_tabs);
            Controls.Add(stats);
            Controls.Add(header);

            LoadSettingsIntoForm();
            UpdateSelectionState();
            Disposed += (s, e) => _controller.Dispose();
        }

        private TabPage BuildPromotionsTab()
        {
            var bar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 46,
                BackColor = Theme.PageBg,
                Padding = new Padding(0, Theme.Space1, 0, Theme.Space1)
            };

            if (_isAdmin)
            {
                var btnAdd = new Button { Text = "+ Add promotion", AutoSize = true, Height = 34 };
                Theme.ApplyPrimaryButton(btnAdd);
                btnAdd.Click += async (s, e) => await ShowPromotionEditorAsync(null);

                _btnApprovePromo = new Button { Text = "Approve", AutoSize = true, Height = 34, Margin = new Padding(8, 0, 0, 0), Enabled = false };
                Theme.ApplyPrimaryButton(_btnApprovePromo);
                _btnApprovePromo.BackColor = Theme.Success;
                _btnApprovePromo.Click += async (s, e) => await DecidePromotionAsync(true);

                _btnRejectPromo = new Button { Text = "Reject", AutoSize = true, Height = 34, Margin = new Padding(8, 0, 0, 0), Enabled = false };
                Theme.ApplyDangerOutlineButton(_btnRejectPromo);
                _btnRejectPromo.Click += async (s, e) => await DecidePromotionAsync(false);

                _btnEditPromo = new Button { Text = "Edit", AutoSize = true, Height = 34, Margin = new Padding(8, 0, 0, 0), Enabled = false };
                Theme.ApplyOutlineButton(_btnEditPromo);
                _btnEditPromo.Click += async (s, e) => { if (SelectedPromotion != null) await ShowPromotionEditorAsync(SelectedPromotion); };

                _btnTogglePromo = new Button { Text = "Deactivate", AutoSize = true, Height = 34, Margin = new Padding(8, 0, 0, 0), Enabled = false };
                Theme.ApplyOutlineButton(_btnTogglePromo);
                _btnTogglePromo.Click += async (s, e) => await TogglePromotionActiveAsync();

                bar.Controls.Add(btnAdd);
                bar.Controls.Add(_btnApprovePromo);
                bar.Controls.Add(_btnRejectPromo);
                bar.Controls.Add(_btnEditPromo);
                bar.Controls.Add(_btnTogglePromo);
            }
            else
            {
                var btnRequest = new Button { Text = "+ Request promotion", AutoSize = true, Height = 34 };
                Theme.ApplyPrimaryButton(btnRequest);
                btnRequest.Click += async (s, e) => await ShowPromotionEditorAsync(null);

                _btnEditPromo = new Button { Text = "Edit / Revise", AutoSize = true, Height = 34, Margin = new Padding(8, 0, 0, 0), Enabled = false };
                Theme.ApplyOutlineButton(_btnEditPromo);
                _btnEditPromo.Click += async (s, e) =>
                {
                    var sp = SelectedPromotion;
                    if (sp != null && !string.Equals(sp.ApprovalStatus, "Approved", StringComparison.OrdinalIgnoreCase))
                        await ShowPromotionEditorAsync(sp);
                };

                _btnWithdrawPromo = new Button { Text = "Withdraw", AutoSize = true, Height = 34, Margin = new Padding(8, 0, 0, 0), Enabled = false };
                Theme.ApplyDangerOutlineButton(_btnWithdrawPromo);
                _btnWithdrawPromo.Click += async (s, e) => await WithdrawPromotionAsync();

                bar.Controls.Add(btnRequest);
                bar.Controls.Add(_btnEditPromo);
                bar.Controls.Add(_btnWithdrawPromo);
            }
            _btnNotifyPromo = new Button { Text = "Notify customers", AutoSize = true, Height = 34, Margin = new Padding(8, 0, 0, 0), Enabled = false };
            Theme.ApplyOutlineButton(_btnNotifyPromo);
            _btnNotifyPromo.Click += async (s, e) => await NotifyPromotionCustomersAsync();
            bar.Controls.Add(_btnNotifyPromo);

            var btnEmailHistory = new Button { Text = "Email history", AutoSize = true, Height = 34, Margin = new Padding(8, 0, 0, 0) };
            Theme.ApplyOutlineButton(btnEmailHistory);
            btnEmailHistory.Click += async (s, e) => await ShowEmailHistoryAsync();
            bar.Controls.Add(btnEmailHistory);

            bar.Controls.Add(new Label
            {
                Text = _isAdmin
                    ? "Approve or reject manager promotion requests, or create promos directly."
                    : "Request a branch promotion with a BI reason. Admin must approve before Staff can apply it.",
                AutoSize = true,
                ForeColor = Theme.TextSecondary,
                Font = Theme.SmallFont,
                Padding = new Padding(12, 9, 0, 0)
            });

            _promoEmpty = new EmptyState("\u2605", "No promotions yet", _isAdmin ? "Click '+ Add promotion' to create your first discount or loyalty promo." : "No promotions have been created by Admin yet.");
            _promoEmpty.Visible = false;
            _promoGrid.SelectionChanged += (s, e) => UpdatePromoSelection();
            _promoGrid.CellDoubleClick += async (s, e) =>
            {
                if (e.RowIndex < 0 || SelectedPromotion == null) return;
                if (_isAdmin || !string.Equals(SelectedPromotion.ApprovalStatus, "Approved", StringComparison.OrdinalIgnoreCase))
                    await ShowPromotionEditorAsync(SelectedPromotion);
            };

            _promoChart = new InteractiveChartPanel(
                _isAdmin ? "Branch sales analysis (₱)" : "My branch: Revenue by service (₱)",
                _isAdmin ? "Spot low-income branches needing a promo" : "Spot low-earning services needing a promo",
                ChartKind.HorizontalBar,
                true)
            {
                Dock = DockStyle.Fill
            };

            _promoCustomerChart = new InteractiveChartPanel(
                "Customer activity (Low / Inactive)",
                "Spot inactive or one-time customers needing win-back",
                ChartKind.Donut,
                false)
            {
                Dock = DockStyle.Fill
            };

            var promoChartsPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Right,
                Width = 380,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = Theme.PageBg
            };
            promoChartsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            promoChartsPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 52F));
            promoChartsPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 48F));
            _promoChart.Margin = new Padding(0, 0, 0, Theme.Space2);
            promoChartsPanel.Controls.Add(_promoChart, 0, 0);
            promoChartsPanel.Controls.Add(_promoCustomerChart, 0, 1);

            var card = new SurfaceCard();
            card.Controls.Add(_promoEmpty);
            card.Controls.Add(_promoGrid);
            card.Controls.Add(_promoPreview);
            card.Controls.Add(_promoFooter);

            var promoBody = new Panel { Dock = DockStyle.Fill, BackColor = Theme.PageBg };
            promoBody.Controls.Add(card);
            promoBody.Controls.Add(new Panel { Dock = DockStyle.Right, Width = Theme.Space3, BackColor = Theme.PageBg });
            promoBody.Controls.Add(promoChartsPanel);

            var page = new TabPage("Promotions") { BackColor = Theme.PageBg, Padding = new Padding(Theme.Space2) };
            page.Controls.Add(promoBody);
            page.Controls.Add(bar);
            return page;
        }

        private PromotionItem SelectedPromotion
        {
            get
            {
                if (_promoGrid.CurrentRow == null || _promoGrid.CurrentRow.DataBoundItem == null) return null;
                var prop = _promoGrid.CurrentRow.DataBoundItem.GetType().GetProperty("Source");
                return prop == null ? null : prop.GetValue(_promoGrid.CurrentRow.DataBoundItem, null) as PromotionItem;
            }
        }

        private void BindPromotions()
        {
            var today = DateTime.Today;
            var rows = _controller.Promotions.Select(p =>
            {
                string approval = string.IsNullOrWhiteSpace(p.ApprovalStatus) ? "Approved" : p.ApprovalStatus;
                string status = string.Equals(approval, "Pending Approval", StringComparison.OrdinalIgnoreCase)
                    ? "Pending Approval"
                    : (string.Equals(approval, "Rejected", StringComparison.OrdinalIgnoreCase)
                        ? "Rejected"
                        : (!p.IsActive ? "Inactive"
                            : (today > p.EndDate.Date ? "Expired"
                            : (today < p.StartDate.Date ? "Scheduled" : "Active"))));
                return new
                {
                    Source = p,
                    Promotion = p.PromoName,
                    Discount = p.DiscountDisplay,
                    Target = p.TargetGroup,
                    ValidUntil = p.EndDate.ToString("MMM d, yyyy"),
                    Status = status,
                    ProposedBy = string.IsNullOrWhiteSpace(p.ProposedByName) ? "\u2014" : p.ProposedByName
                };
            }).ToList();

            _promoGrid.DataSource = null;
            _promoGrid.DataSource = rows;
            if (_promoGrid.Columns["Source"] != null) _promoGrid.Columns["Source"].Visible = false;
            if (_promoGrid.Columns["ValidUntil"] != null) _promoGrid.Columns["ValidUntil"].HeaderText = "Valid until";
            if (_promoGrid.Columns["ProposedBy"] != null) _promoGrid.Columns["ProposedBy"].HeaderText = "Proposed by";

            if (!_isAdmin && !_notifiedManagerDecisions)
            {
                _notifiedManagerDecisions = true;
                int rej = _controller.Promotions.Count(x => string.Equals(x.ApprovalStatus, "Rejected", StringComparison.OrdinalIgnoreCase));
                int app = _controller.Promotions.Count(x => string.Equals(x.ApprovalStatus, "Approved", StringComparison.OrdinalIgnoreCase) && x.ReviewedAtUtc.HasValue);
                if (rej > 0 || app > 0)
                {
                    ToastNotification.Show(FindForm(), string.Format("Promotion updates: {0} approved, {1} rejected (click a row to view reason).", app, rej));
                }
            }

            _promoGrid.Visible = rows.Count > 0;
            _promoEmpty.Visible = rows.Count == 0;
            if (_promoChart != null)
            {
                _promoChart.SetData((_controller.PromotionBranchSales ?? new List<KpiChartPointDto>())
                    .Select(x => new ChartDatum { Key = x.Key, Label = x.Label, Value = x.Value }));
            }
            if (_promoCustomerChart != null)
            {
                _promoCustomerChart.SetData(new[]
                {
                    new ChartDatum { Key = "Returning", Label = "Returning", Value = _directory.Count(x => string.Equals(x.Status, "Returning", StringComparison.OrdinalIgnoreCase)) },
                    new ChartDatum { Key = "New", Label = "New (1 visit)", Value = _directory.Count(x => string.Equals(x.Status, "New", StringComparison.OrdinalIgnoreCase)) },
                    new ChartDatum { Key = "Inactive", Label = "Inactive", Value = _directory.Count(x => string.Equals(x.Status, "Inactive", StringComparison.OrdinalIgnoreCase)) }
                });
            }
            UpdatePromoSelection();
        }

        private void UpdatePromoSelection()
        {
            var p = SelectedPromotion;
            bool has = p != null;
            bool isPending = has && string.Equals(p.ApprovalStatus, "Pending Approval", StringComparison.OrdinalIgnoreCase);
            bool isApproved = has && string.Equals(p.ApprovalStatus, "Approved", StringComparison.OrdinalIgnoreCase);
            bool isRejected = has && string.Equals(p.ApprovalStatus, "Rejected", StringComparison.OrdinalIgnoreCase);
            if (_btnApprovePromo != null) _btnApprovePromo.Enabled = isPending;
            if (_btnRejectPromo != null) _btnRejectPromo.Enabled = isPending;
            if (_btnEditPromo != null) _btnEditPromo.Enabled = has && (_isAdmin || !isApproved);
            if (_btnWithdrawPromo != null) _btnWithdrawPromo.Enabled = isPending;
            if (_btnTogglePromo != null)
            {
                _btnTogglePromo.Enabled = has && isApproved;
                _btnTogglePromo.Text = has && !p.IsActive ? "Activate" : "Deactivate";
            }
            if (_btnNotifyPromo != null)
                _btnNotifyPromo.Enabled = has && isApproved && p.IsActive;
            if (has)
            {
                string reason = string.IsNullOrWhiteSpace(p.ReasonCategory) ? "General" : p.ReasonCategory;
                string dates = p.StartDate.ToString("MMM d, yyyy") + " \u2013 " + p.EndDate.ToString("MMM d, yyyy");
                string notes = string.IsNullOrWhiteSpace(p.Notes) ? "No additional notes." : p.Notes;
                string extra = isRejected && !string.IsNullOrWhiteSpace(p.RejectionReason)
                    ? ("  |  REJECTED: " + p.RejectionReason + (string.IsNullOrWhiteSpace(p.ReviewedByName) ? "" : " (by " + p.ReviewedByName + ")"))
                    : (isApproved && !string.IsNullOrWhiteSpace(p.ReviewedByName) ? "  |  Approved by: " + p.ReviewedByName : "");
                _promoPreview.SetContent(p.PromoName + " (" + dates + ")", "Reason: " + reason + "  |  " + notes + extra);
            }
            else
            {
                _promoPreview.SetContent("Promotion details", "Select a promotion row to view its reason, valid dates, and justification.");
            }
            _promoFooter.UpdateCounts(_promoGrid.Rows.Count, _controller.Promotions.Count, has ? 1 : 0);
        }

        private async Task DecidePromotionAsync(bool approve)
        {
            var p = SelectedPromotion;
            if (p == null) return;
            string rejectionReason = null;

            if (approve)
            {
                if (!ConfirmDialog.Show(
                    FindForm(),
                    "Approve promotion",
                    "Approve \"" + p.PromoName + "\" (" + p.DiscountDisplay + ")?\r\n\r\nReason: " + (string.IsNullOrWhiteSpace(p.ReasonCategory) ? "General" : p.ReasonCategory) + " — " + (p.Notes ?? ""),
                    "Approve"))
                    return;
            }
            else
            {
                using (var rd = new Form
                {
                    Text = "Reject promotion proposal",
                    Size = new Size(440, 260),
                    FormBorderStyle = FormBorderStyle.FixedDialog,
                    StartPosition = FormStartPosition.CenterParent,
                    MaximizeBox = false,
                    MinimizeBox = false,
                    BackColor = Theme.CardBg,
                    Font = Theme.BodyFont
                })
                {
                    var txtRej = new TextBox { Location = new Point(20, 48), Width = 384, Height = 96, Multiline = true };
                    Theme.ApplyInput(txtRej);
                    var btnOk = new Button { Text = "Reject proposal", Location = new Point(196, 162), Size = new Size(118, 34) };
                    var btnCancel = new Button { Text = "Cancel", Location = new Point(322, 162), Size = new Size(82, 34), DialogResult = DialogResult.Cancel };
                    Theme.ApplyDangerOutlineButton(btnOk);
                    Theme.ApplyOutlineButton(btnCancel);
                    btnOk.Click += (s, e) =>
                    {
                        if (string.IsNullOrWhiteSpace(txtRej.Text))
                        {
                            MessageBox.Show(rd, "Please enter a rejection reason so the Manager knows what to revise.", "Reason required", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            return;
                        }
                        rejectionReason = txtRej.Text.Trim();
                        rd.DialogResult = DialogResult.OK;
                        rd.Close();
                    };
                    rd.Controls.AddRange(new Control[]
                    {
                        new Label { Text = "Rejection reason for \"" + p.PromoName + "\" (required):", Location = new Point(20, 20), AutoSize = true, Font = Theme.SmallBoldFont },
                        txtRej, btnOk, btnCancel
                    });
                    rd.AcceptButton = btnOk;
                    rd.CancelButton = btnCancel;
                    if (rd.ShowDialog(FindForm()) != DialogResult.OK) return;
                }
            }

            try
            {
                await _controller.DecidePromotionAsync(p.PromotionId, approve, rejectionReason);
                await LoadScreenAsync();
                ToastNotification.Show(FindForm(), approve ? "Promotion approved." : "Promotion proposal rejected with reason.");
            }
            catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Promotions", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private async Task WithdrawPromotionAsync()
        {
            var p = SelectedPromotion;
            if (p == null) return;
            if (!ConfirmDialog.Show(FindForm(), "Withdraw proposal", "Withdraw pending promotion proposal \"" + p.PromoName + "\"?", "Withdraw"))
                return;
            try
            {
                await _controller.DeletePromotionAsync(p.PromotionId);
                await LoadScreenAsync();
                ToastNotification.Show(FindForm(), "Promotion proposal withdrawn.");
            }
            catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Promotions", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private async Task TogglePromotionActiveAsync()
        {
            var p = SelectedPromotion;
            if (p == null) return;
            try
            {
                var updated = new PromotionItem
                {
                    PromotionId = p.PromotionId,
                    PromoName = p.PromoName,
                    DiscountType = p.DiscountType,
                    DiscountValue = p.DiscountValue,
                    TargetGroup = p.TargetGroup,
                    StartDate = p.StartDate,
                    EndDate = p.EndDate,
                    IsActive = !p.IsActive,
                    Notes = p.Notes
                };
                await _controller.UpdatePromotionAsync(p.PromotionId, updated);
                await LoadScreenAsync();
                ToastNotification.Show(FindForm(), updated.IsActive ? "Promotion activated." : "Promotion deactivated.");
            }
            catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Promotions", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private async Task ShowEmailHistoryAsync()
        {
            try
            {
                var list = await _controller.LoadAllNotificationsAsync();
                using (var dlg = new Form
                {
                    Text = "Promotion & Win-Back Email History",
                    Size = new Size(820, 480),
                    FormBorderStyle = FormBorderStyle.FixedDialog,
                    StartPosition = FormStartPosition.CenterParent,
                    MaximizeBox = false,
                    MinimizeBox = false,
                    BackColor = Theme.CardBg,
                    Font = Theme.BodyFont
                })
                {
                    var grid = new StyledGrid { Dock = DockStyle.Fill };
                    grid.DataSource = list.Select(n => new
                    {
                        SentAt = n.SentAtUtc.ToLocalTime().ToString("MMM d, yyyy h:mm tt"),
                        Customer = string.IsNullOrWhiteSpace(n.CustomerName) ? "\u2014" : n.CustomerName,
                        Email = string.IsNullOrWhiteSpace(n.CustomerEmail) ? "\u2014" : n.CustomerEmail,
                        Type = string.Equals(n.TemplateKey, "PromoNotify", StringComparison.OrdinalIgnoreCase) ? "Promotion"
                            : (string.Equals(n.TemplateKey, "WinBack", StringComparison.OrdinalIgnoreCase) ? "Win-Back" : n.TemplateKey),
                        Details = n.Message
                    }).ToList();

                    var empty = new EmptyState("\u2709", "No emails sent yet", "Select an active promotion and click 'Notify customers' to email eligible customers.");
                    empty.Visible = list.Count == 0;
                    grid.Visible = list.Count > 0;

                    var footer = new Panel { Dock = DockStyle.Bottom, Height = 52, Padding = new Padding(12, 8, 12, 8), BackColor = Theme.CardBg };
                    var btnClose = new Button { Text = "Close", Width = 90, Height = 34, Dock = DockStyle.Right, DialogResult = DialogResult.OK };
                    Theme.ApplyOutlineButton(btnClose);
                    footer.Controls.Add(btnClose);

                    var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16) };
                    body.Controls.Add(empty);
                    body.Controls.Add(grid);
                    dlg.Controls.Add(body);
                    dlg.Controls.Add(footer);
                    dlg.AcceptButton = btnClose;
                    dlg.ShowDialog(FindForm());
                }
            }
            catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Email history", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private async Task NotifyPromotionCustomersAsync()
        {
            var promo = SelectedPromotion;
            if (promo == null || !promo.IsActive) return;

            var emailable = (_directory ?? new List<CustomerDirectoryRow>())
                .Where(c => !string.IsNullOrWhiteSpace(c.Email) && c.Email.Contains("@"))
                .OrderBy(c => c.FullName)
                .ToList();

            List<int> selectedCustomerIds = null;
            using (var dlg = new Form
            {
                Text = "Send promotion email",
                Size = new Size(460, 420),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Theme.CardBg,
                Font = Theme.BodyFont
            })
            {
                var lblPromo = new Label
                {
                    Text = promo.PromoName + " (" + promo.DiscountDisplay + ")",
                    Location = new Point(20, 16),
                    Width = 404,
                    Font = Theme.SectionTitleFont,
                    ForeColor = Theme.TextPrimary
                };

                var radAll = new RadioButton
                {
                    Text = "All eligible \"" + promo.TargetGroup + "\" customers",
                    Location = new Point(20, 48),
                    Width = 404,
                    Checked = true
                };
                var radSpecific = new RadioButton
                {
                    Text = "Specific customer(s)",
                    Location = new Point(20, 76),
                    Width = 404
                };

                var txtSearch = new TextBox { Location = new Point(20, 106), Width = 404, Enabled = false };
                Theme.ApplyInput(txtSearch);

                var chkList = new CheckedListBox
                {
                    Location = new Point(20, 140),
                    Size = new Size(404, 180),
                    CheckOnClick = true,
                    Enabled = false,
                    BorderStyle = BorderStyle.FixedSingle
                };

                var checkedIds = new HashSet<int>();
                Action populateList = () =>
                {
                    string q = (txtSearch.Text ?? "").Trim().ToLowerInvariant();
                    chkList.Items.Clear();
                    foreach (var c in emailable)
                    {
                        if (!string.IsNullOrEmpty(q) &&
                            (c.FullName ?? "").ToLowerInvariant().IndexOf(q) < 0 &&
                            (c.Email ?? "").ToLowerInvariant().IndexOf(q) < 0)
                            continue;
                        int idx = chkList.Items.Add(new CustomerChoiceItem(c));
                        if (checkedIds.Contains(c.CustomerId))
                            chkList.SetItemChecked(idx, true);
                    }
                };
                populateList();

                chkList.ItemCheck += (s, e) =>
                {
                    var item = chkList.Items[e.Index] as CustomerChoiceItem;
                    if (item == null) return;
                    if (e.NewValue == CheckState.Checked) checkedIds.Add(item.Customer.CustomerId);
                    else checkedIds.Remove(item.Customer.CustomerId);
                };
                txtSearch.TextChanged += (s, e) => populateList();

                EventHandler toggleMode = (s, e) =>
                {
                    bool specific = radSpecific.Checked;
                    txtSearch.Enabled = specific;
                    chkList.Enabled = specific;
                };
                radAll.CheckedChanged += toggleMode;
                radSpecific.CheckedChanged += toggleMode;

                var btnSend = new Button { Text = "Send email", Location = new Point(216, 334), Size = new Size(116, 34) };
                var btnCancel = new Button { Text = "Cancel", Location = new Point(340, 334), Size = new Size(84, 34), DialogResult = DialogResult.Cancel };
                Theme.ApplyPrimaryButton(btnSend);
                Theme.ApplyOutlineButton(btnCancel);

                btnSend.Click += (s, e) =>
                {
                    if (radSpecific.Checked)
                    {
                        if (checkedIds.Count == 0)
                        {
                            MessageBox.Show(dlg, "Select at least one customer with an email address.", "Send email", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            return;
                        }
                        selectedCustomerIds = checkedIds.ToList();
                    }
                    dlg.DialogResult = DialogResult.OK;
                    dlg.Close();
                };

                dlg.AcceptButton = btnSend;
                dlg.CancelButton = btnCancel;
                dlg.Controls.AddRange(new Control[] { lblPromo, radAll, radSpecific, txtSearch, chkList, btnSend, btnCancel });
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
            }

            try
            {
                var res = await _controller.NotifyPromotionAsync(promo.PromotionId, selectedCustomerIds);
                MessageBox.Show(FindForm(), res != null && !string.IsNullOrWhiteSpace(res.Message) ? res.Message : "Promotion notifications processed.", "Notify customers", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Notify customers", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private sealed class CustomerChoiceItem
        {
            public CustomerDirectoryRow Customer { get; private set; }
            public CustomerChoiceItem(CustomerDirectoryRow customer) { Customer = customer; }
            public override string ToString() { return Customer.FullName + " (" + Customer.Email + ")"; }
        }

        private async Task ShowPromotionEditorAsync(PromotionItem existing)
        {
            bool isEdit = existing != null;
            using (var dlg = new Form
            {
                Text = isEdit ? "Edit promotion" : "Add promotion",
                Size = new Size(460, 445),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Theme.CardBg,
                Font = Theme.BodyFont
            })
            {
                var txtName = new TextBox { Location = new Point(24, 42), Width = 396, Text = existing?.PromoName ?? "" };
                Theme.ApplyInput(txtName);

                var numVal = new NumericUpDown
                {
                    Location = new Point(24, 102),
                    Width = 186,
                    DecimalPlaces = 0,
                    Minimum = 1,
                    Maximum = 90,
                    Value = existing != null && existing.DiscountValue >= 1 ? Math.Min(90m, Math.Round(existing.DiscountValue)) : 10m
                };

                var cboTarget = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(230, 102), Width = 190 };
                cboTarget.Items.AddRange(new object[]
                {
                    "All Customers",
                    "New Customers",
                    "Returning Customers",
                    "Win-Back (Inactive)",
                    "Home Service / On-Site",
                    "Corporate / Business"
                });
                if (existing != null && !string.IsNullOrWhiteSpace(existing.TargetGroup) && cboTarget.Items.Contains(existing.TargetGroup))
                    cboTarget.SelectedItem = existing.TargetGroup;
                else
                    cboTarget.SelectedIndex = 0;
                Theme.ApplyInput(cboTarget);

                var analyticsList = (_controller.PromotionBranchSales ?? new List<KpiChartPointDto>())
                    .OrderBy(x => x.Value)
                    .ToList();
                var lowestItem = analyticsList.FirstOrDefault();

                var cboBranch = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(24, 162), Width = 396 };
                cboBranch.Items.Add(_isAdmin ? "All branches" : "My branch (All services)");
                foreach (var item in analyticsList) cboBranch.Items.Add(item.Label);
                cboBranch.SelectedIndex = (!isEdit && lowestItem != null) ? 1 : 0;
                Theme.ApplyInput(cboBranch);

                var dtStart = new DateTimePicker { Format = DateTimePickerFormat.Short, Location = new Point(24, 222), Width = 186, Value = existing != null ? existing.StartDate : DateTime.Today };
                var dtEnd = new DateTimePicker { Format = DateTimePickerFormat.Short, Location = new Point(230, 222), Width = 190, Value = existing != null ? existing.EndDate : DateTime.Today.AddMonths(3) };

                // Compute live analytics summary from loaded CRM directory
                int totalCust = _directory.Count;
                int returningCust = _directory.Count(x => string.Equals(x.Status, "Returning", StringComparison.OrdinalIgnoreCase));
                int inactiveCust = _directory.Count(x => string.Equals(x.Status, "Inactive", StringComparison.OrdinalIgnoreCase));
                decimal retentionRate = totalCust > 0 ? (returningCust * 100m) / totalCust : 0m;
                decimal totalSpend = _directory.Sum(x => x.TotalSpent);

                Func<string, string, string> buildJustification = (selectedName, reasonCat) =>
                {
                    if (string.Equals(reasonCat, "Low Returning Customers / Win-Back", StringComparison.OrdinalIgnoreCase))
                    {
                        int newCust = _directory.Count(x => string.Equals(x.Status, "New", StringComparison.OrdinalIgnoreCase));
                        return string.Format(
                            "Low Customer Activity: {0} inactive and {1} one-time customer(s) out of {2} total ({3:N1}% returning). Requesting a Win-Back promotion to bring low-activity customers back.",
                            inactiveCust, newCust, totalCust, retentionRate);
                    }
                    var item = analyticsList.FirstOrDefault(x => string.Equals(x.Label, selectedName, StringComparison.OrdinalIgnoreCase));
                    if (item != null)
                    {
                        return _isAdmin
                            ? string.Format(
                                "Branch: {0} (paid sales ₱{1:#,##0.00}). Customer retention: {2:N1}% ({3} inactive). Creating this promotion to boost {0} revenue and repeat visits.",
                                item.Label, item.Value, retentionRate, inactiveCust)
                            : string.Format(
                                "Service: {0} (branch service revenue ₱{1:#,##0.00}). Customer retention: {2:N1}% ({3} inactive). Requesting this promotion to boost bookings for {0}.",
                                item.Label, item.Value, retentionRate, inactiveCust);
                    }
                    return string.Format(
                        "{0} ({1} total customers, {2:N1}% returning, {3} inactive, total spend ₱{4:#,##0.00}). Promotion to boost repeat visits and revenue.",
                        _isAdmin ? "All branches" : "My branch", totalCust, retentionRate, inactiveCust, totalSpend);
                };

                string suggestedCategory = inactiveCust >= 2 || retentionRate < 40m
                    ? "Low Returning Customers / Win-Back"
                    : (lowestItem != null ? (_isAdmin ? "Low Branch Sales" : "Boost Low-Earning Service") : "Low Branch Sales");
                string suggestedJustification = buildJustification(cboBranch.Text, suggestedCategory);

                var cboReason = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(24, 282), Width = 396 };
                cboReason.Items.AddRange(new object[]
                {
                    "Low Branch Sales",
                    "Low Returning Customers / Win-Back",
                    "Slow Seasonal Period",
                    "Boost Low-Earning Service",
                    "Other"
                });
                if (existing != null && !string.IsNullOrWhiteSpace(existing.ReasonCategory) && cboReason.Items.Contains(existing.ReasonCategory))
                    cboReason.SelectedItem = existing.ReasonCategory;
                else
                    cboReason.SelectedItem = suggestedCategory;
                Theme.ApplyInput(cboReason);

                var txtNotes = new TextBox
                {
                    Location = new Point(24, 342),
                    Width = 396,
                    Height = 64,
                    Multiline = true,
                    Text = existing != null ? (existing.Notes ?? "") : suggestedJustification
                };
                Theme.ApplyInput(txtNotes);

                cboBranch.SelectedIndexChanged += (s, e) =>
                {
                    if (!isEdit) txtNotes.Text = buildJustification(cboBranch.Text, cboReason.Text);
                };
                cboReason.SelectedIndexChanged += (s, e) =>
                {
                    if (!isEdit)
                    {
                        if (string.Equals(cboReason.Text, "Low Returning Customers / Win-Back", StringComparison.OrdinalIgnoreCase))
                            cboTarget.SelectedItem = "Win-Back (Inactive)";
                        txtNotes.Text = buildJustification(cboBranch.Text, cboReason.Text);
                    }
                };

                string saveLabel = isEdit ? "Save changes" : (_isAdmin ? "Create promotion" : "Submit request");
                var btnSave = new Button { Text = saveLabel, Location = new Point(192, 420), Size = new Size(134, 36) };
                var btnCancel = new Button { Text = "Cancel", Location = new Point(334, 420), Size = new Size(86, 36), DialogResult = DialogResult.Cancel };
                Theme.ApplyPrimaryButton(btnSave);
                Theme.ApplyOutlineButton(btnCancel);

                btnSave.Click += async (s, e) =>
                {
                    if (string.IsNullOrWhiteSpace(txtName.Text))
                    {
                        MessageBox.Show(dlg, "Promotion name is required.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    if (!_isAdmin && string.IsNullOrWhiteSpace(txtNotes.Text))
                    {
                        MessageBox.Show(dlg, "Please enter a business reason / justification for Admin approval.", "Reason required", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    if (dtEnd.Value.Date < dtStart.Value.Date)
                    {
                        MessageBox.Show(dlg, "End date cannot be earlier than start date.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }

                    var payload = new PromotionItem
                    {
                        PromoName = txtName.Text.Trim(),
                        DiscountType = "Percent",
                        DiscountValue = numVal.Value,
                        TargetGroup = cboTarget.Text,
                        StartDate = dtStart.Value.Date,
                        EndDate = dtEnd.Value.Date,
                        IsActive = _isAdmin && (existing == null || existing.IsActive),
                        ReasonCategory = cboReason.Text,
                        Notes = txtNotes.Text.Trim()
                    };
                    try
                    {
                        if (isEdit) await _controller.UpdatePromotionAsync(existing.PromotionId, payload);
                        else await _controller.CreatePromotionAsync(payload);
                        dlg.DialogResult = DialogResult.OK;
                        dlg.Close();
                    }
                    catch (Exception ex) { MessageBox.Show(dlg, ex.Message, "Promotions", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                };

                dlg.Text = isEdit ? "Edit promotion" : (_isAdmin ? "Add promotion" : "Request promotion (Admin approval)");
                dlg.Size = new Size(460, 512);
                dlg.Controls.AddRange(new Control[]
                {
                    new Label { Text = "Promotion name *", Location = new Point(24, 20), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtName,
                    new Label { Text = "Discount (%)", Location = new Point(24, 80), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, numVal,
                    new Label { Text = "Target customers", Location = new Point(230, 80), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, cboTarget,
                    new Label { Text = _isAdmin ? "Target branch (from Branch Sales Analysis)" : "Target service (from Branch Service Revenue)", Location = new Point(24, 140), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, cboBranch,
                    new Label { Text = "Valid from", Location = new Point(24, 200), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, dtStart,
                    new Label { Text = "Valid until", Location = new Point(230, 200), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, dtEnd,
                    new Label { Text = "Reason category *", Location = new Point(24, 260), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, cboReason,
                    new Label { Text = _isAdmin ? "Justification / notes" : "Justification / reason (required) *", Location = new Point(24, 320), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtNotes,
                    btnSave, btnCancel
                });
                dlg.AcceptButton = btnSave;
                dlg.CancelButton = btnCancel;
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                {
                    await LoadScreenAsync();
                    ToastNotification.Show(FindForm(), isEdit ? "Promotion updated." : "Promotion created.");
                }
            }
        }

        private TabPage BuildSettingsTab()
        {
            var page = new TabPage(_isAdmin ? "Loyalty policy" : "Loyalty policy (read-only)") { BackColor = Theme.PageBg, Padding = new Padding(Theme.Space3), AutoScroll = true };
            var card = new SurfaceCard { Dock = DockStyle.Top, Height = _isAdmin ? 414 : 384, Padding = new Padding(Theme.Space6) };
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoSize = false };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 210));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            Theme.ApplyInput(_txtReadyTpl);
            Theme.ApplyInput(_txtWinBackTpl);

            if (!_isAdmin)
            {
                int nr = layout.RowCount++;
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
                var notice = new Label
                {
                    Text = "Company-wide loyalty policy (earn rate & tier thresholds) is set by Admin. Managers execute branch-level points and win-back outreach.",
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleLeft,
                    ForeColor = Theme.Accent,
                    BackColor = Color.FromArgb(235, 244, 255),
                    Font = Theme.SmallBoldFont,
                    Padding = new Padding(Theme.Space3, 0, Theme.Space3, 0)
                };
                layout.Controls.Add(notice, 0, nr);
                layout.SetColumnSpan(notice, 2);
            }

            Action<string, Control> addRow = (label, ctrl) =>
            {
                int r = layout.RowCount++;
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
                layout.Controls.Add(new Label { Text = label, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, 0, r);
                ctrl.Margin = new Padding(0, 4, 0, 4);
                layout.Controls.Add(ctrl, 1, r);
            };

            addRow("Spend per 1 loyalty point", _numAmtPerPt);
            var tierRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            tierRow.Controls.Add(new Label { Text = "Silver:", AutoSize = true, Padding = new Padding(0, 5, 4, 0) }); tierRow.Controls.Add(_numSilver);
            tierRow.Controls.Add(new Label { Text = "Gold:", AutoSize = true, Padding = new Padding(10, 5, 4, 0) }); tierRow.Controls.Add(_numGold);
            tierRow.Controls.Add(new Label { Text = "Platinum:", AutoSize = true, Padding = new Padding(10, 5, 4, 0) }); tierRow.Controls.Add(_numPlatinum);
            addRow("Tier point thresholds", tierRow);

            addRow("Inactivity window (days)", _numInactivity);

            var mileRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            mileRow.Controls.Add(new Label { Text = "Every", AutoSize = true, Padding = new Padding(0, 5, 4, 0) }); mileRow.Controls.Add(_numMilestoneVisits);
            mileRow.Controls.Add(new Label { Text = "visits, award", AutoSize = true, Padding = new Padding(6, 5, 4, 0) }); mileRow.Controls.Add(_numMilestoneBonus);
            mileRow.Controls.Add(new Label { Text = "bonus pts", AutoSize = true, Padding = new Padding(6, 5, 0, 0) });
            addRow("Milestone rule", mileRow);

            addRow("Ready-for-pickup template", _txtReadyTpl);
            addRow("Win-back message template", _txtWinBackTpl);

            if (_isAdmin)
            {
                var btnSave = new Button { Text = "Save policy", Size = new Size(132, 36) };
                Theme.ApplyPrimaryButton(btnSave);
                btnSave.Click += async (s, e) =>
                {
                    try
                    {
                        await _controller.SavePolicyAsync(new LoyaltyCrmSettings
                        {
                            AmountPerPoint = _numAmtPerPt.Value,
                            SilverThreshold = (int)_numSilver.Value,
                            GoldThreshold = (int)_numGold.Value,
                            PlatinumThreshold = (int)_numPlatinum.Value,
                            InactivityDays = (int)_numInactivity.Value,
                            MilestoneVisits = (int)_numMilestoneVisits.Value,
                            MilestoneBonusPoints = (int)_numMilestoneBonus.Value,
                            ReadyTemplate = _txtReadyTpl.Text.Trim(),
                            WinBackTemplate = _txtWinBackTpl.Text.Trim(),
                            FollowUpTemplate = LoyaltySettingsStore.Load().FollowUpTemplate
                        });
                        ToastNotification.Show(FindForm(), "Company-wide loyalty policy saved to database.");
                        await LoadScreenAsync();
                    }
                    catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Loyalty policy", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                };
                addRow("", btnSave);
            }
            else
            {
                _numAmtPerPt.Enabled = false;
                _numSilver.Enabled = false;
                _numGold.Enabled = false;
                _numPlatinum.Enabled = false;
                _numInactivity.Enabled = false;
                _numMilestoneVisits.Enabled = false;
                _numMilestoneBonus.Enabled = false;
                _txtReadyTpl.ReadOnly = true;
                _txtWinBackTpl.ReadOnly = true;
            }

            card.Controls.Add(layout);
            page.Controls.Add(card);
            return page;
        }

        private void LoadSettingsIntoForm()
        {
            var s = LoyaltySettingsStore.Load();
            _numAmtPerPt.Value = Math.Max(_numAmtPerPt.Minimum, Math.Min(_numAmtPerPt.Maximum, s.AmountPerPoint));
            _numSilver.Value = Math.Max(_numSilver.Minimum, Math.Min(_numSilver.Maximum, s.SilverThreshold));
            _numGold.Value = Math.Max(_numGold.Minimum, Math.Min(_numGold.Maximum, s.GoldThreshold));
            _numPlatinum.Value = Math.Max(_numPlatinum.Minimum, Math.Min(_numPlatinum.Maximum, s.PlatinumThreshold));
            _numInactivity.Value = Math.Max(_numInactivity.Minimum, Math.Min(_numInactivity.Maximum, s.InactivityDays));
            _numMilestoneVisits.Value = Math.Max(_numMilestoneVisits.Minimum, Math.Min(_numMilestoneVisits.Maximum, s.MilestoneVisits));
            _numMilestoneBonus.Value = Math.Max(_numMilestoneBonus.Minimum, Math.Min(_numMilestoneBonus.Maximum, s.MilestoneBonusPoints));
            _txtReadyTpl.Text = s.ReadyTemplate;
            _txtWinBackTpl.Text = s.WinBackTemplate;
        }

        public override async Task LoadScreenAsync()
        {
            try
            {
                _directory = await _controller.LoadDirectoryAsync();
                await _controller.LoadPromotionsAsync();
                await _controller.LoadPromotionAnalyticsAsync();
                if (IsDisposed || Disposing) return;
                LoadSettingsIntoForm();
                _statTotal.ValueText = _directory.Count.ToString();
                _statReturning.ValueText = _directory.Count(x => string.Equals(x.Status, "Returning", StringComparison.OrdinalIgnoreCase)).ToString();
                _statInactive.ValueText = _directory.Count(x => string.Equals(x.Status, "Inactive", StringComparison.OrdinalIgnoreCase)).ToString();
                _statPoints.ValueText = _directory.Sum(x => x.Points).ToString("N0", CultureInfo.CurrentCulture);

                BindCustomers();
                BindInactive();
                BindPromotions();
            }
            catch (OperationCanceledException) { }
            catch (ObjectDisposedException) { }
            catch (Exception ex) { if (!IsDisposed && !Disposing) MessageBox.Show(FindForm(), ex.Message, "Customer loyalty", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void BindCustomers()
        {
            IEnumerable<CustomerDirectoryRow> q = _directory;
            var chip = _filterBar.SelectedStatus;
            if (!string.IsNullOrWhiteSpace(chip) && !string.Equals(chip, "All", StringComparison.OrdinalIgnoreCase))
            {
                if (chip == "New" || chip == "Returning" || chip == "Inactive")
                    q = q.Where(x => string.Equals(x.Status, chip, StringComparison.OrdinalIgnoreCase));
                else
                    q = q.Where(x => string.Equals(x.Tier, chip, StringComparison.OrdinalIgnoreCase));
            }
            if (!string.IsNullOrWhiteSpace(_filterBar.SearchQuery))
            {
                var t = _filterBar.SearchQuery.Trim();
                q = q.Where(x =>
                    x.FullName.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    x.Phone.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    x.Email.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    x.Tier.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0);
            }

            var rows = q.Select(x => new
            {
                Source = x,
                Customer = x.FullName,
                Phone = x.Phone,
                Email = x.Email,
                Visits = x.Visits,
                TotalSpent = x.TotalSpent,
                Points = x.Points,
                Tier = x.Tier,
                Status = x.Status
            }).ToList();

            _grid.DataSource = null;
            _grid.DataSource = rows;
            if (_grid.Columns["Source"] != null) _grid.Columns["Source"].Visible = false;
            if (_grid.Columns["TotalSpent"] != null) _grid.Columns["TotalSpent"].HeaderText = "Total spent";

            _grid.Visible = rows.Count > 0;
            _empty.Visible = rows.Count == 0;
            UpdateSelectionState();
        }

        private void BindInactive()
        {
            var inactive = _directory
                .Where(x => string.Equals(x.Status, "Inactive", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(x => x.DaysInactive)
                .Select(x => new
                {
                    Source = x,
                    Customer = x.FullName,
                    Phone = x.Phone,
                    Email = x.Email,
                    LastVisit = x.LastVisit,
                    DaysInactive = x.DaysInactive + " days",
                    TotalSpent = x.TotalSpent,
                    Tier = x.Tier
                }).ToList();

            _inactiveGrid.DataSource = null;
            _inactiveGrid.DataSource = inactive;
            if (_inactiveGrid.Columns["Source"] != null) _inactiveGrid.Columns["Source"].Visible = false;
            if (_inactiveGrid.Columns["LastVisit"] != null) _inactiveGrid.Columns["LastVisit"].HeaderText = "Last visit";
            if (_inactiveGrid.Columns["DaysInactive"] != null) _inactiveGrid.Columns["DaysInactive"].HeaderText = "Inactive";
            if (_inactiveGrid.Columns["TotalSpent"] != null) _inactiveGrid.Columns["TotalSpent"].HeaderText = "Total spent";

            _inactiveGrid.Visible = inactive.Count > 0;
            _inactiveEmpty.Visible = inactive.Count == 0;
            UpdateInactiveSelection();
        }

        private CustomerDirectoryRow SelectedRow
        {
            get
            {
                if (_grid.CurrentRow == null || _grid.CurrentRow.DataBoundItem == null) return null;
                var prop = _grid.CurrentRow.DataBoundItem.GetType().GetProperty("Source");
                return prop == null ? null : prop.GetValue(_grid.CurrentRow.DataBoundItem, null) as CustomerDirectoryRow;
            }
        }

        private void UpdateSelectionState()
        {
            var row = SelectedRow;
            bool has = row != null;
            if (_btnEdit != null) _btnEdit.Enabled = has;
            if (_btnAdjust != null) _btnAdjust.Enabled = has;
            if (_btnHistory != null) _btnHistory.Enabled = has;
            _footer.UpdateCounts(_grid.Rows.Count, _directory.Count, has ? 1 : 0);
        }

        private void UpdateInactiveSelection()
        {
            int selected = _inactiveGrid.SelectedRows.Count;
            if (_btnWinBack != null) _btnWinBack.Enabled = !_isAdmin && selected > 0;
            _inactiveFooter.UpdateCounts(_inactiveGrid.Rows.Count, _directory.Count(x => x.Status == "Inactive"), selected);
        }

        private async Task SendWinBackMessagesAsync()
        {
            var targets = new List<CustomerDirectoryRow>();
            foreach (DataGridViewRow r in _inactiveGrid.SelectedRows)
            {
                var prop = r.DataBoundItem?.GetType().GetProperty("Source");
                var row = prop?.GetValue(r.DataBoundItem, null) as CustomerDirectoryRow;
                if (row != null) targets.Add(row);
            }
            if (targets.Count == 0) return;

            var tpl = LoyaltySettingsStore.Load().WinBackTemplate;
            var today = DateTime.Today;
            var winBackPromo = _controller.Promotions.FirstOrDefault(p =>
                p.IsActive && today >= p.StartDate.Date && today <= p.EndDate.Date &&
                !string.IsNullOrWhiteSpace(p.TargetGroup) &&
                p.TargetGroup.IndexOf("Win-Back", StringComparison.OrdinalIgnoreCase) >= 0)
                ?? _controller.Promotions.FirstOrDefault(p => p.IsActive && today >= p.StartDate.Date && today <= p.EndDate.Date);
            if (winBackPromo != null)
                tpl = tpl.TrimEnd() + " Mention promo \"" + winBackPromo.PromoName + "\" (" + winBackPromo.DiscountDisplay + ") on your next visit!";
            if (!ConfirmDialog.Show(
                FindForm(),
                "Send win-back message",
                "Send and log win-back outreach to " + targets.Count + " inactive customer(s)?\r\n\r\nTemplate: \"" + tpl + "\"",
                "Send messages"))
                return;

            try
            {
                await _controller.SendWinBackAsync(targets.Select(x => x.CustomerId).ToList(), tpl);
                ToastNotification.Show(FindForm(), "Win-back message logged for " + targets.Count + " inactive customer(s).");
            }
            catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Win-back outreach", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private async Task EditCustomerAsync()
        {
            var row = SelectedRow;
            if (row == null) return;
            using (var dlg = new Form
            {
                Text = "Edit customer — " + row.FullName,
                Size = new Size(440, 350),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Theme.CardBg,
                Font = Theme.BodyFont
            })
            {
                var txtName = new TextBox { Location = new Point(24, 42), Width = 376, Text = row.FullName };
                var txtPhone = new TextBox { Location = new Point(24, 102), Width = 376, Text = row.Phone };
                var txtEmail = new TextBox { Location = new Point(24, 162), Width = 376, Text = row.Email };
                var txtAddr = new TextBox { Location = new Point(24, 222), Width = 376, Text = row.Address };
                Theme.ApplyInput(txtName); Theme.ApplyInput(txtPhone); Theme.ApplyInput(txtEmail); Theme.ApplyInput(txtAddr);

                var ok = new Button { Text = "Save", Location = new Point(210, 268), Size = new Size(94, 34) };
                var cancel = new Button { Text = "Cancel", Location = new Point(312, 268), Size = new Size(88, 34), DialogResult = DialogResult.Cancel };
                Theme.ApplyPrimaryButton(ok); Theme.ApplyOutlineButton(cancel);

                ok.Click += async (s, e) =>
                {
                    if (string.IsNullOrWhiteSpace(txtName.Text) || string.IsNullOrWhiteSpace(txtPhone.Text) || string.IsNullOrWhiteSpace(txtEmail.Text))
                    {
                        MessageBox.Show(dlg, "Name, phone, and email are required.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    try
                    {
                        await _controller.UpdateCustomerAsync(row.CustomerId, txtName.Text.Trim(), txtPhone.Text.Trim(), txtEmail.Text.Trim(), txtAddr.Text.Trim());
                        dlg.DialogResult = DialogResult.OK;
                        dlg.Close();
                    }
                    catch (Exception ex) { MessageBox.Show(dlg, ex.Message, "Edit customer", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                };

                dlg.Controls.AddRange(new Control[]
                {
                    new Label { Text = "Full name", Location = new Point(24, 20), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtName,
                    new Label { Text = "Phone number", Location = new Point(24, 80), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtPhone,
                    new Label { Text = "Email address", Location = new Point(24, 140), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtEmail,
                    new Label { Text = "Address", Location = new Point(24, 200), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtAddr,
                    ok, cancel
                });
                dlg.AcceptButton = ok; dlg.CancelButton = cancel;
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                {
                    await LoadScreenAsync();
                    ToastNotification.Show(FindForm(), "Customer updated.");
                }
            }
        }

        private async Task AdjustPointsAsync()
        {
            var row = SelectedRow;
            if (row == null) return;
            if (row.LoyaltyAccount == null)
            {
                if (!ConfirmDialog.Show(FindForm(), "Enroll customer", row.FullName + " is not enrolled in loyalty yet. Enroll them now?", "Enroll"))
                    return;
                await _controller.EnrollAsync(row.CustomerId);
                await LoadScreenAsync();
                row = _directory.FirstOrDefault(x => x.CustomerId == row.CustomerId);
                if (row == null || row.LoyaltyAccount == null) return;
            }

            using (var dlg = new Form
            {
                Text = "Adjust loyalty points — " + row.FullName,
                Size = new Size(420, 300),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Theme.CardBg,
                Font = Theme.BodyFont
            })
            {
                var cboDir = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(24, 42), Width = 170 };
                cboDir.Items.AddRange(new object[] { "Add (+)", "Deduct (-)" });
                cboDir.SelectedIndex = 0;
                Theme.ApplyInput(cboDir);

                var numPts = new NumericUpDown { Location = new Point(210, 42), Width = 170, Minimum = 1, Maximum = 100000, Value = 10 };
                var txtReason = new TextBox { Location = new Point(24, 108), Width = 356, Height = 72, Multiline = true };
                Theme.ApplyInput(txtReason);

                var ok = new Button { Text = "Apply adjustment", Location = new Point(146, 202), Size = new Size(136, 36) };
                var cancel = new Button { Text = "Cancel", Location = new Point(290, 202), Size = new Size(90, 36), DialogResult = DialogResult.Cancel };
                Theme.ApplyPrimaryButton(ok); Theme.ApplyOutlineButton(cancel);

                ok.Click += async (s, e) =>
                {
                    if (string.IsNullOrWhiteSpace(txtReason.Text))
                    {
                        MessageBox.Show(dlg, "A reason is required for all manual point adjustments.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    try
                    {
                        await _controller.ApplyPointsAsync(new LoyaltyTransactionData
                        {
                            CustomerLoyaltyId = row.LoyaltyAccount.CustomerLoyaltyId,
                            PerformedByUserId = CurrentSession.UserId,
                            Points = (int)numPts.Value,
                            TransactionType = "Adjustment",
                            AdjustmentDirection = cboDir.SelectedIndex == 0 ? "Add" : "Deduct",
                            Description = txtReason.Text.Trim()
                        });
                        dlg.DialogResult = DialogResult.OK;
                        dlg.Close();
                    }
                    catch (Exception ex) { MessageBox.Show(dlg, ex.Message, "Adjust points", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                };

                dlg.Controls.AddRange(new Control[]
                {
                    new Label { Text = "Adjustment", Location = new Point(24, 20), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, cboDir,
                    new Label { Text = "Points (Current: " + row.Points + ")", Location = new Point(210, 20), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, numPts,
                    new Label { Text = "Reason (required)", Location = new Point(24, 84), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtReason,
                    ok, cancel
                });
                dlg.AcceptButton = ok; dlg.CancelButton = cancel;
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                {
                    await LoadScreenAsync();
                    ToastNotification.Show(FindForm(), "Points adjusted for " + row.FullName + ".");
                }
            }
        }

        private async Task ShowHistoryPopupAsync()
        {
            var row = SelectedRow;
            if (row == null) return;
            try
            {
                using (var popup = await _controller.BuildCustomerPopupAsync(row))
                    popup.ShowDialog(FindForm());
            }
            catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Customer history", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private async Task EnrollAsync()
        {
            try
            {
                var customers = await _controller.LoadCustomersAsync() ?? new List<CustomerItem>();
                var available = customers.Where(c => !_controller.Accounts.Any(a => a.CustomerId == c.CustomerId)).ToList();
                if (available.Count == 0)
                {
                    MessageBox.Show(FindForm(), "All customers are already enrolled.", "Customer loyalty", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                using (var dlg = new LoyaltyEnrollmentForm(available))
                {
                    if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                    await _controller.EnrollAsync(dlg.CustomerId);
                    await LoadScreenAsync();
                    ToastNotification.Show(FindForm(), "Customer enrolled in loyalty program.");
                }
            }
            catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Customer loyalty", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        public override void OnShortcutSearch() { _filterBar.FocusSearch(); }
        public override void OnShortcutPrimary() { _ = EnrollAsync(); }
        public override void OnShortcutDetails() { _ = ShowHistoryPopupAsync(); }
    }

}
