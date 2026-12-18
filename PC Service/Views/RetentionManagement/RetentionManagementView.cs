using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using PCServicesSystem.Controllers;
using PCServicesSystem.Views.Components;

namespace PCServicesSystem.Views.Screens
{
    public sealed class RetentionManagementView : ScreenBase
    {
        private readonly DashboardController _controller = new DashboardController();
        private readonly StatCardTile _statTotal;
        private readonly StatCardTile _statPending;
        private readonly StatCardTile _statInProgress;
        private readonly StatCardTile _statCompleted;
        private readonly FilterBar _filterBar;
        private readonly StyledGrid _grid = new StyledGrid();
        private readonly EmptyState _empty;
        private readonly DetailPreviewBar _preview = new DetailPreviewBar(84);
        private readonly ListFooter _footer = new ListFooter();
        private readonly Button _btnDetails;
        private readonly Button _btnEdit;
        private readonly Button _btnDelete;
        private List<RetentionActionDto> _items = new List<RetentionActionDto>();

        public RetentionManagementView()
        {
            var header = new PageHeader(
                "Retention management",
                "Track KPI-triggered retention actions, reasons, and progress.",
                "+ Create",
                async (s, e) => await CreateAsync());
            _btnDetails = header.AddSecondaryAction("Details", (s, e) => ShowDetails());
            _btnEdit = header.AddSecondaryAction("Edit / Status", async (s, e) => await EditAsync());
            _btnDelete = header.AddSecondaryAction("Delete", async (s, e) => await DeleteAsync());
            header.AddSecondaryAction("CSV", (s, e) => ReportExporter.ExportGridToCsv(FindForm(), _grid, "retention-management"));

            var stats = new StatCardRow();
            _statTotal = stats.AddCard("Total records", "0", Theme.Accent);
            _statPending = stats.AddCard("Pending", "0", Theme.Warning);
            _statInProgress = stats.AddCard("In progress", "0", Theme.PillProgressFg);
            _statCompleted = stats.AddCard("Completed", "0", Theme.Success);

            _filterBar = new FilterBar(
                "Search title, KPI, reason, or recommended action...",
                new[] { "All", "Pending", "In Progress", "Completed" });
            _filterBar.SearchChanged += (s, e) => BindFiltered();
            _filterBar.StatusFilterChanged += (s, e) => BindFiltered();

            _statTotal.SetClickAction((s, e) => _filterBar.SelectChip("All", true));
            _statPending.SetClickAction((s, e) => _filterBar.SelectChip("Pending", true));
            _statInProgress.SetClickAction((s, e) => _filterBar.SelectChip("In Progress", true));
            _statCompleted.SetClickAction((s, e) => _filterBar.SelectChip("Completed", true));

            _empty = new EmptyState(
                "\u2605",
                "No retention records yet",
                "Create a retention record from any KPI card or graph on the Dashboard, or click + Create retention.",
                "+ Create retention",
                async (s, e) => await CreateAsync());
            _empty.Visible = false;

            _grid.SelectionChanged += (s, e) => UpdateSelectionState();
            _grid.CellClick += (s, e) => UpdateSelectionState();
            _grid.RowEnter += (s, e) => UpdateSelectionState();
            _grid.CellDoubleClick += async (s, e) => { if (e.RowIndex >= 0) await EditAsync(); };

            var card = new SurfaceCard();
            card.Controls.Add(_empty);
            card.Controls.Add(_grid);
            card.Controls.Add(_preview);
            card.Controls.Add(_footer);

            Controls.Add(card);
            Controls.Add(_filterBar);
            Controls.Add(stats);
            Controls.Add(header);

            UpdateSelectionState();
            Disposed += (s, e) => _controller.Dispose();
        }

        public override async Task LoadScreenAsync()
        {
            try
            {
                _items = await _controller.LoadRetentionActionsAsync() ?? new List<RetentionActionDto>();
                _statTotal.ValueText = _items.Count.ToString("N0");
                _statPending.ValueText = _items.Count(x => IsPendingStatus(x.Status)).ToString("N0");
                _statInProgress.ValueText = _items.Count(x => string.Equals(x.Status, "In Progress", StringComparison.OrdinalIgnoreCase)).ToString("N0");
                _statCompleted.ValueText = _items.Count(x => string.Equals(x.Status, "Completed", StringComparison.OrdinalIgnoreCase)).ToString("N0");
                BindFiltered();
            }
            catch (Exception ex)
            {
                MessageBox.Show(FindForm(), ex.Message, "Retention management", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public override void OnShortcutPrimary() { _ = CreateAsync(); }
        public override void OnShortcutDetails() { ShowDetails(); }

        private static bool IsPendingStatus(string status)
        {
            return string.Equals(status, "Pending", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(status, "Open", StringComparison.OrdinalIgnoreCase);
        }

        private RetentionActionDto SelectedItem
        {
            get
            {
                object bound = null;
                if (_grid.CurrentRow != null && _grid.CurrentRow.DataBoundItem != null)
                    bound = _grid.CurrentRow.DataBoundItem;
                else if (_grid.SelectedRows.Count > 0 && _grid.SelectedRows[0].DataBoundItem != null)
                    bound = _grid.SelectedRows[0].DataBoundItem;
                if (bound == null) return null;
                var prop = bound.GetType().GetProperty("Source");
                return prop != null ? prop.GetValue(bound, null) as RetentionActionDto : null;
            }
        }

        private void BindFiltered()
        {
            string q = (_filterBar.SearchQuery ?? "").Trim().ToLowerInvariant();
            string st = _filterBar.SelectedStatus ?? "All";

            var filtered = _items.Where(x =>
            {
                if (!string.Equals(st, "All", StringComparison.OrdinalIgnoreCase))
                {
                    if (string.Equals(st, "Pending", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!IsPendingStatus(x.Status)) return false;
                    }
                    else if (!string.Equals(x.Status, st, StringComparison.OrdinalIgnoreCase))
                    {
                        return false;
                    }
                }
                if (!string.IsNullOrEmpty(q))
                {
                    string hay = string.Format("{0} {1} {2} {3} {4}",
                        x.RetentionTitle ?? "",
                        x.KpiTitle ?? "",
                        x.ChartName ?? "",
                        x.Reason ?? "",
                        x.ActionPlan ?? "").ToLowerInvariant();
                    if (!hay.Contains(q)) return false;
                }
                return true;
            }).ToList();

            var rows = filtered.Select(x => new
            {
                Source = x,
                Title = string.IsNullOrWhiteSpace(x.RetentionTitle) ? (x.KpiTitle + " Action") : x.RetentionTitle,
                RelatedKPI = string.IsNullOrWhiteSpace(x.ChartName) ? x.KpiTitle : (x.KpiTitle + " (" + x.ChartName + ")"),
                KpiValue = x.MetricValue,
                x.Reason,
                RecommendedAction = x.ActionPlan,
                Status = IsPendingStatus(x.Status) ? "Pending" : x.Status,
                DateCreated = x.CreatedAtUtc.ToLocalTime().ToString("MMM d, yyyy h:mm tt")
            }).ToList();

            _grid.DataSource = null;
            _grid.DataSource = rows;
            if (_grid.Columns["Source"] != null) _grid.Columns["Source"].Visible = false;
            if (_grid.Columns["RelatedKPI"] != null) _grid.Columns["RelatedKPI"].HeaderText = "Related KPI / Graph";
            if (_grid.Columns["KpiValue"] != null) _grid.Columns["KpiValue"].HeaderText = "KPI Value";
            if (_grid.Columns["RecommendedAction"] != null) _grid.Columns["RecommendedAction"].HeaderText = "Recommended Action";
            if (_grid.Columns["DateCreated"] != null) _grid.Columns["DateCreated"].HeaderText = "Date Created";

            bool hasRows = rows.Count > 0;
            _grid.Visible = hasRows;
            _empty.Visible = !hasRows;
            if (hasRows && _grid.Rows.Count > 0)
            {
                _grid.ClearSelection();
                _grid.Rows[0].Selected = true;
                if (_grid.Columns["Title"] != null && _grid.Columns["Title"].Visible)
                    _grid.CurrentCell = _grid.Rows[0].Cells["Title"];
            }
            _footer.UpdateCounts(rows.Count, _items.Count, hasRows ? 1 : 0);
            UpdateSelectionState();
        }

        private void UpdateSelectionState()
        {
            var item = SelectedItem;
            bool has = item != null;
            _btnDetails.Enabled = has;
            _btnEdit.Enabled = has;
            _btnDelete.Enabled = has;
            if (!has)
            {
                _preview.SetContent("Retention record details", "Select a retention record above to inspect its linked KPI, reason, recommended action, and status.");
                return;
            }
            string title = string.IsNullOrWhiteSpace(item.RetentionTitle) ? (item.KpiTitle + " Action") : item.RetentionTitle;
            _preview.SetContent(
                string.Format("{0}  \u2022  {1} ({2})  \u2022  Status: {3}", title, item.KpiTitle, item.MetricValue, IsPendingStatus(item.Status) ? "Pending" : item.Status),
                string.Format("Reason: {0}\r\nRecommended action: {1}", item.Reason, item.ActionPlan));
        }

        private void ShowDetails()
        {
            var item = SelectedItem;
            if (item == null) return;
            string title = string.IsNullOrWhiteSpace(item.RetentionTitle) ? (item.KpiTitle + " Action") : item.RetentionTitle;
            string msg = string.Format(
                "Retention Title: {0}\r\n" +
                "Status: {1}\r\n" +
                "Date Created: {2:MMM d, yyyy h:mm tt}\r\n" +
                "Created By: {3}\r\n\r\n" +
                "--- Triggered by KPI / Graph ---\r\n" +
                "KPI: {4}\r\n" +
                "Graph: {5}\r\n" +
                "KPI Value at Creation: {6}\r\n" +
                "Reporting Period: {7}\r\n" +
                "Target Goal: {8}\r\n\r\n" +
                "Reason:\r\n{9}\r\n\r\n" +
                "Recommended Action / Solution:\r\n{10}\r\n\r\n" +
                "Outcome / Improvement Notes:\r\n{11}",
                title,
                IsPendingStatus(item.Status) ? "Pending" : item.Status,
                item.CreatedAtUtc.ToLocalTime(),
                item.CreatedByName,
                item.KpiTitle,
                string.IsNullOrWhiteSpace(item.ChartName) ? "—" : item.ChartName,
                item.MetricValue,
                item.ReportingPeriod,
                string.IsNullOrWhiteSpace(item.TargetMetric) ? "—" : item.TargetMetric,
                item.Reason,
                item.ActionPlan,
                string.IsNullOrWhiteSpace(item.OutcomeNotes) ? "No outcome notes recorded yet." : item.OutcomeNotes);
            MessageBox.Show(FindForm(), msg, "Retention Record #" + item.RetentionActionId, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private async Task CreateAsync()
        {
            var kpiOptions = new[]
            {
                new { Key = "retention-rate", Title = "Retention Rate", Chart = "5. New vs returning customers" },
                new { Key = "total-revenue", Title = "Total Revenue", Chart = "1. Sales over time (\u20B1)" },
                new { Key = "open-requests", Title = "Open Requests", Chart = "2. Requests by status" },
                new { Key = "low-stock-items", Title = "Low Stock Items", Chart = "4. Inventory stock status" },
                new { Key = "branch-sales", Title = "Branch Sales Comparison", Chart = "6. Branch sales comparison (\u20B1)" },
                new { Key = "new-vs-returning", Title = "New vs. Returning Customer Revenue", Chart = "5. New vs. Returning Customer Revenue (\u20B1)" },
                new { Key = "promo-vs-regular", Title = "Promo vs. Regular Sales", Chart = "4. Promo vs. Regular sales (\u20B1)" },
                new { Key = "services-revenue", Title = "Best vs. Lowest-Earning Services", Chart = "3. Best vs. lowest-earning services (\u20B1)" }
            };

            using (var dlg = new Form
            {
                Text = "Create retention record",
                Size = new Size(520, 560),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Theme.CardBg,
                Font = Theme.BodyFont
            })
            {
                var txtTitle = new TextBox { Location = new Point(24, 42), Width = 456 };
                var cboKpi = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(24, 102), Width = 280 };
                foreach (var opt in kpiOptions) cboKpi.Items.Add(opt.Title);
                cboKpi.SelectedIndex = 0;

                var txtMetric = new TextBox { Location = new Point(316, 102), Width = 164, Text = "—" };
                var txtTarget = new TextBox { Location = new Point(24, 162), Width = 220 };
                var txtPeriod = new TextBox { Location = new Point(260, 162), Width = 220, Text = DateTime.Today.AddDays(-30).ToString("MMM dd, yyyy") + " – " + DateTime.Today.ToString("MMM dd, yyyy") };
                var txtReason = new TextBox { Location = new Point(24, 222), Width = 456, Height = 76, Multiline = true };
                var txtPlan = new TextBox { Location = new Point(24, 326), Width = 456, Height = 84, Multiline = true };

                Theme.ApplyInput(txtTitle);
                Theme.ApplyInput(cboKpi);
                Theme.ApplyInput(txtMetric);
                Theme.ApplyInput(txtTarget);
                Theme.ApplyInput(txtPeriod);
                Theme.ApplyInput(txtReason);
                Theme.ApplyInput(txtPlan);

                var btnSave = new Button { Text = "Save retention record", Location = new Point(226, 466), Size = new Size(160, 36) };
                var btnCancel = new Button { Text = "Cancel", Location = new Point(394, 466), Size = new Size(86, 36), DialogResult = DialogResult.Cancel };
                Theme.ApplyPrimaryButton(btnSave);
                Theme.ApplyOutlineButton(btnCancel);

                btnSave.Click += async (s, e) =>
                {
                    if (string.IsNullOrWhiteSpace(txtTitle.Text) || string.IsNullOrWhiteSpace(txtReason.Text) || string.IsNullOrWhiteSpace(txtPlan.Text))
                    {
                        MessageBox.Show(dlg, "Retention title, reason, and recommended action are required.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    var chosen = kpiOptions[Math.Max(0, cboKpi.SelectedIndex)];
                    try
                    {
                        btnSave.Enabled = false;
                        await _controller.CreateRetentionActionAsync(new
                        {
                            RetentionTitle = txtTitle.Text.Trim(),
                            KpiKey = chosen.Key,
                            KpiTitle = chosen.Title,
                            ChartName = chosen.Chart,
                            MetricValue = txtMetric.Text.Trim(),
                            TargetMetric = txtTarget.Text.Trim(),
                            ReportingPeriod = txtPeriod.Text.Trim(),
                            Reason = txtReason.Text.Trim(),
                            ActionPlan = txtPlan.Text.Trim(),
                            Status = "Pending"
                        });
                        dlg.DialogResult = DialogResult.OK;
                        dlg.Close();
                    }
                    catch (Exception ex)
                    {
                        btnSave.Enabled = true;
                        MessageBox.Show(dlg, ex.Message, "Retention management", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                };

                dlg.Controls.AddRange(new Control[]
                {
                    new Label { Text = "Retention Title", Location = new Point(24, 20), AutoSize = true, Font = Theme.SmallBoldFont }, txtTitle,
                    new Label { Text = "Related KPI / Graph", Location = new Point(24, 80), AutoSize = true, Font = Theme.SmallBoldFont }, cboKpi,
                    new Label { Text = "KPI Value", Location = new Point(316, 80), AutoSize = true, Font = Theme.SmallBoldFont }, txtMetric,
                    new Label { Text = "Target Goal (optional)", Location = new Point(24, 140), AutoSize = true, Font = Theme.SmallBoldFont }, txtTarget,
                    new Label { Text = "Reporting Period", Location = new Point(260, 140), AutoSize = true, Font = Theme.SmallBoldFont }, txtPeriod,
                    new Label { Text = "Reason (based on KPI result)", Location = new Point(24, 200), AutoSize = true, Font = Theme.SmallBoldFont }, txtReason,
                    new Label { Text = "Recommended Action / Solution", Location = new Point(24, 304), AutoSize = true, Font = Theme.SmallBoldFont }, txtPlan,
                    btnSave, btnCancel
                });
                dlg.AcceptButton = btnSave;
                dlg.CancelButton = btnCancel;
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                {
                    await LoadScreenAsync();
                    MessageBox.Show(FindForm(), "Retention record saved successfully and added to Retention Management.", "Saved", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
        }

        private async Task EditAsync()
        {
            var item = SelectedItem;
            if (item == null) return;

            using (var ed = new Form
            {
                Text = "Edit / Update retention #" + item.RetentionActionId,
                Size = new Size(500, 520),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Theme.CardBg,
                Font = Theme.BodyFont
            })
            {
                var txtTitle = new TextBox { Location = new Point(24, 42), Width = 436, Text = string.IsNullOrWhiteSpace(item.RetentionTitle) ? (item.KpiTitle + " Action") : item.RetentionTitle };
                var cboSt = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(24, 102), Width = 210 };
                cboSt.Items.AddRange(new object[] { "Pending", "In Progress", "Completed" });
                string curSt = IsPendingStatus(item.Status) ? "Pending" : item.Status;
                cboSt.SelectedItem = cboSt.Items.Contains(curSt) ? curSt : "Pending";

                var txtTarget = new TextBox { Location = new Point(250, 102), Width = 210, Text = item.TargetMetric ?? "" };
                var txtReason = new TextBox { Location = new Point(24, 162), Width = 436, Height = 72, Multiline = true, Text = item.Reason ?? "" };
                var txtPlan = new TextBox { Location = new Point(24, 260), Width = 436, Height = 72, Multiline = true, Text = item.ActionPlan ?? "" };
                var txtOutcome = new TextBox { Location = new Point(24, 358), Width = 436, Height = 64, Multiline = true, Text = item.OutcomeNotes ?? "" };

                Theme.ApplyInput(txtTitle);
                Theme.ApplyInput(cboSt);
                Theme.ApplyInput(txtTarget);
                Theme.ApplyInput(txtReason);
                Theme.ApplyInput(txtPlan);
                Theme.ApplyInput(txtOutcome);

                var btnOk = new Button { Text = "Save changes", Location = new Point(244, 438), Size = new Size(124, 34) };
                var btnCancel = new Button { Text = "Cancel", Location = new Point(376, 438), Size = new Size(84, 34), DialogResult = DialogResult.Cancel };
                Theme.ApplyPrimaryButton(btnOk);
                Theme.ApplyOutlineButton(btnCancel);

                btnOk.Click += async (s, e) =>
                {
                    if (string.IsNullOrWhiteSpace(txtTitle.Text) || string.IsNullOrWhiteSpace(txtReason.Text) || string.IsNullOrWhiteSpace(txtPlan.Text))
                    {
                        MessageBox.Show(ed, "Title, reason, and recommended action are required.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    try
                    {
                        await _controller.UpdateRetentionActionAsync(item.RetentionActionId, new
                        {
                            RetentionTitle = txtTitle.Text.Trim(),
                            Reason = txtReason.Text.Trim(),
                            ActionPlan = txtPlan.Text.Trim(),
                            TargetMetric = txtTarget.Text.Trim(),
                            Status = cboSt.Text,
                            OutcomeNotes = txtOutcome.Text.Trim()
                        });
                        ed.DialogResult = DialogResult.OK;
                        ed.Close();
                    }
                    catch (Exception ex) { MessageBox.Show(ed, ex.Message, "Update", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                };

                ed.Controls.AddRange(new Control[]
                {
                    new Label { Text = "Retention Title", Location = new Point(24, 20), AutoSize = true, Font = Theme.SmallBoldFont }, txtTitle,
                    new Label { Text = "Status", Location = new Point(24, 80), AutoSize = true, Font = Theme.SmallBoldFont }, cboSt,
                    new Label { Text = "Target Goal", Location = new Point(250, 80), AutoSize = true, Font = Theme.SmallBoldFont }, txtTarget,
                    new Label { Text = "Reason", Location = new Point(24, 140), AutoSize = true, Font = Theme.SmallBoldFont }, txtReason,
                    new Label { Text = "Recommended Action / Solution", Location = new Point(24, 238), AutoSize = true, Font = Theme.SmallBoldFont }, txtPlan,
                    new Label { Text = "Outcome / KPI Improvement Notes", Location = new Point(24, 336), AutoSize = true, Font = Theme.SmallBoldFont }, txtOutcome,
                    btnOk, btnCancel
                });
                if (ed.ShowDialog(FindForm()) == DialogResult.OK)
                {
                    await LoadScreenAsync();
                    ToastNotification.Show(FindForm(), "Retention record updated.");
                }
            }
        }

        private async Task DeleteAsync()
        {
            var item = SelectedItem;
            if (item == null) return;
            string title = string.IsNullOrWhiteSpace(item.RetentionTitle) ? (item.KpiTitle + " Action") : item.RetentionTitle;
            if (!ConfirmDialog.Show(FindForm(), "Delete retention record", "Delete retention record \"" + title + "\"?", "Delete"))
                return;

            try
            {
                await _controller.DeleteRetentionActionAsync(item.RetentionActionId);
                await LoadScreenAsync();
                ToastNotification.Show(FindForm(), "Retention record deleted.");
            }
            catch (Exception ex)
            {
                MessageBox.Show(FindForm(), ex.Message, "Delete", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
