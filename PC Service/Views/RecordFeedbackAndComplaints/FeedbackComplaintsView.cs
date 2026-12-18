using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Printing;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using PCServicesSystem.Controllers;
using PCServicesSystem.Views.Components;

namespace PCServicesSystem.Views.Screens
{
    public sealed class FeedbackComplaintsView : ScreenBase
    {
        private readonly FeedbackComplaintsController _controller = new FeedbackComplaintsController();
        private readonly PageHeader _header;
        private readonly StatCardTile _statTotal;
        private readonly StatCardTile _statComplaints;
        private readonly StatCardTile _statFeedback;
        private readonly FilterBar _filterBar;
        private readonly StyledGrid _grid = new StyledGrid();
        private readonly EmptyState _empty;
        private readonly DetailPreviewBar _preview = new DetailPreviewBar(82);
        private readonly ListFooter _footer = new ListFooter();
        private readonly Button _btnResolve;

        public FeedbackComplaintsView()
        {
            _header = new PageHeader(
                "Feedback and complaints",
                "Record customer ratings and complaints, track review status, and log resolutions.",
                "+ Record feedback",
                async (s, e) => await CreateEntryAsync("Feedback"));
            _header.AddSecondaryAction("Record complaint", async (s, e) => await CreateEntryAsync("Complaint"));
            _btnResolve = _header.AddSecondaryAction("Resolve", async (s, e) => await ResolveAsync());

            var stats = new StatCardRow();
            _statTotal = stats.AddCard("Total entries", "0", Theme.Accent);
            _statComplaints = stats.AddCard("Complaints", "0", Theme.Danger);
            _statFeedback = stats.AddCard("Feedback", "0", Theme.Success);

            _filterBar = new FilterBar(
                "Search type, rating, or message...",
                new[] { "All", "Complaint", "Feedback", "Pending", "Open", "Under review", "Resolved" });
            _filterBar.SearchChanged += (s, e) => BindFiltered();
            _filterBar.StatusFilterChanged += (s, e) => BindFiltered();

            _statTotal.SetClickAction((s, e) => _filterBar.SelectChip("All", true));
            _statComplaints.SetClickAction((s, e) => _filterBar.SelectChip("Complaint", true));
            _statFeedback.SetClickAction((s, e) => _filterBar.SelectChip("Feedback", true));

            _empty = new EmptyState("\u2691", "No feedback or complaints recorded", "Record customer feedback or log a complaint to begin tracking.", "Record feedback", async (s, e) => await CreateEntryAsync("Feedback"));
            _empty.Visible = false;

            _grid.SelectionChanged += (s, e) => UpdateSelectionState();
            _grid.CellClick += (s, e) => UpdateSelectionState();
            _grid.RowEnter += (s, e) => UpdateSelectionState();
            _grid.CellDoubleClick += async (s, e) => { if (e.RowIndex >= 0) await ResolveAsync(); };

            var card = new SurfaceCard();
            card.Controls.Add(_empty);
            card.Controls.Add(_grid);
            card.Controls.Add(_preview);
            card.Controls.Add(_footer);

            Controls.Add(card);
            Controls.Add(_filterBar);
            Controls.Add(stats);
            Controls.Add(_header);

            UpdateSelectionState();
            Disposed += (s, e) => _controller.Dispose();
        }

        public override async Task LoadScreenAsync()
        {
            try
            {
                var items = await _controller.LoadAsync();
                _statTotal.ValueText = items.Count.ToString();
                _statComplaints.ValueText = items.Count(x => string.Equals(x.Type, "Complaint", StringComparison.OrdinalIgnoreCase)).ToString();
                _statFeedback.ValueText = items.Count(x => string.Equals(x.Type, "Feedback", StringComparison.OrdinalIgnoreCase)).ToString();
                BindFiltered();
            }
            catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Feedback and complaints", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private static string ParseRating(string message)
        {
            var m = Regex.Match(message ?? "", @"\[Rating:\s*([1-5])/5\]", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value + " / 5" : "\u2014";
        }

        private void BindFiltered()
        {
            var rows = _controller.Filter(_filterBar.SearchQuery, _filterBar.SelectedStatus).Select(x => new
            {
                Source = x,
                ID = "FB-" + x.FeedbackComplaintId.ToString("D4"),
                x.Type,
                Rating = ParseRating(x.Message),
                Details = Regex.Replace(x.Message ?? "", @"^\[Rating:\s*[1-5]/5\]\s*", "", RegexOptions.IgnoreCase),
                x.Status,
                Date = x.SubmittedAt
            }).ToList();

            _grid.DataSource = null;
            _grid.DataSource = rows;
            if (_grid.Columns["Source"] != null) _grid.Columns["Source"].Visible = false;

            bool hasRows = rows.Count > 0;
            _grid.Visible = hasRows;
            _empty.Visible = !hasRows;
            if (hasRows && _grid.Rows.Count > 0)
            {
                _grid.ClearSelection();
                _grid.Rows[0].Selected = true;
                if (_grid.Columns["ID"] != null && _grid.Columns["ID"].Visible)
                    _grid.CurrentCell = _grid.Rows[0].Cells["ID"];
            }
            UpdateSelectionState();
        }

        private FeedbackComplaintDto SelectedItem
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
                return prop == null ? null : prop.GetValue(bound, null) as FeedbackComplaintDto;
            }
        }

        private void UpdateSelectionState()
        {
            var item = SelectedItem;
            bool has = item != null;
            _btnResolve.Enabled = has;
            if (item == null)
                _preview.SetContent("Entry preview", "Select an entry to view full details and resolution notes.");
            else
                _preview.SetContent(
                    item.Type + "  (" + item.Status + ")  \u2022  " + item.SubmittedAt.ToLocalTime().ToString("MMM d, yyyy"),
                    "Message: " + (string.IsNullOrWhiteSpace(item.Message) ? "\u2014" : item.Message) +
                    "\r\nResolution: " + (string.IsNullOrWhiteSpace(item.Resolution) ? "No resolution recorded yet." : item.Resolution));
            _footer.UpdateCounts(_grid.Rows.Count, _controller.Items.Count, has ? 1 : 0);
        }

        private async Task CreateEntryAsync(string defaultType)
        {
            using (var dlg = new Form
            {
                Text = "Record " + defaultType.ToLowerInvariant(),
                Size = new Size(440, 350),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Theme.CardBg,
                Font = Theme.BodyFont
            })
            {
                var cboType = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(24, 44), Width = 220 };
                cboType.Items.AddRange(new object[] { "Feedback", "Complaint" });
                cboType.SelectedItem = defaultType;
                Theme.ApplyInput(cboType);

                var lblRating = new Label { Text = "Rating (1-5)", Location = new Point(260, 20), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont };
                var cboRating = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(260, 44), Width = 140 };
                cboRating.Items.AddRange(new object[] { "5 - Excellent", "4 - Good", "3 - Average", "2 - Poor", "1 - Very poor" });
                cboRating.SelectedIndex = 0;
                Theme.ApplyInput(cboRating);

                Action syncTypeUi = () =>
                {
                    bool isFeedback = string.Equals(cboType.Text, "Feedback", StringComparison.OrdinalIgnoreCase);
                    lblRating.Visible = isFeedback;
                    cboRating.Visible = isFeedback;
                    cboType.Width = isFeedback ? 220 : 376;
                    dlg.Text = "Record " + cboType.Text.ToLowerInvariant();
                };
                cboType.SelectedIndexChanged += (s, e) => syncTypeUi();
                syncTypeUi();

                var txtMsg = new TextBox { Location = new Point(24, 108), Size = new Size(376, 116), Multiline = true };
                Theme.ApplyInput(txtMsg);

                var btnSave = new Button { Text = "Save entry", Location = new Point(196, 250), Size = new Size(108, 36) };
                var btnCancel = new Button { Text = "Cancel", Location = new Point(312, 250), Size = new Size(88, 36), DialogResult = DialogResult.Cancel };
                Theme.ApplyPrimaryButton(btnSave); Theme.ApplyOutlineButton(btnCancel);

                btnSave.Click += async (s, e) =>
                {
                    if (string.IsNullOrWhiteSpace(txtMsg.Text))
                    {
                        MessageBox.Show(dlg, "Please enter details.", "Feedback and complaints", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    try
                    {
                        bool isFeedback = string.Equals(cboType.Text, "Feedback", StringComparison.OrdinalIgnoreCase);
                        string payload = isFeedback
                            ? "[Rating: " + cboRating.Text.Substring(0, 1) + "/5] " + txtMsg.Text.Trim()
                            : txtMsg.Text.Trim();
                        await _controller.CreateAsync(cboType.Text, payload);
                        dlg.DialogResult = DialogResult.OK;
                        dlg.Close();
                    }
                    catch (Exception ex) { MessageBox.Show(dlg, ex.Message, "Feedback and complaints", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                };

                dlg.Controls.AddRange(new Control[]
                {
                    new Label { Text = "Type", Location = new Point(24, 20), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, cboType,
                    lblRating, cboRating,
                    new Label { Text = "Details", Location = new Point(24, 84), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtMsg,
                    btnSave, btnCancel
                });
                dlg.AcceptButton = btnSave;
                dlg.CancelButton = btnCancel;
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                {
                    ToastNotification.Show(FindForm(), defaultType + " recorded.");
                    await LoadScreenAsync();
                }
            }
        }

        private async Task ResolveAsync()
        {
            var item = SelectedItem;
            if (item == null) return;
            using (var dlg = new Form
            {
                Text = "Resolve " + item.Type.ToLowerInvariant(),
                Size = new Size(420, 290),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Theme.CardBg,
                Font = Theme.BodyFont
            })
            {
                var options = new[] { "Open", "Under review", "Resolved" };
                var cbo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(24, 44), Width = 356 };
                cbo.Items.AddRange(options);
                cbo.SelectedItem = "Resolved";
                Theme.ApplyInput(cbo);

                var txtRes = new TextBox { Location = new Point(24, 106), Size = new Size(356, 76), Multiline = true, Text = item.Resolution ?? string.Empty };
                Theme.ApplyInput(txtRes);

                var ok = new Button { Text = "Save", Location = new Point(204, 200), Size = new Size(84, 36) };
                var cancel = new Button { Text = "Cancel", Location = new Point(296, 200), Size = new Size(84, 36), DialogResult = DialogResult.Cancel };
                Theme.ApplyPrimaryButton(ok); Theme.ApplyOutlineButton(cancel);

                ok.Click += async (s, e) =>
                {
                    if (string.Equals(cbo.Text, "Resolved", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(txtRes.Text))
                    {
                        MessageBox.Show(dlg, "Action-taken resolution notes are required to mark as Resolved.", "Resolution required", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    try
                    {
                        await _controller.UpdateAsync(item.FeedbackComplaintId, item.Type, item.Message, cbo.Text, txtRes.Text.Trim());
                        dlg.DialogResult = DialogResult.OK;
                        dlg.Close();
                    }
                    catch (Exception ex) { MessageBox.Show(dlg, ex.Message, "Feedback and complaints", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                };

                dlg.Controls.AddRange(new Control[]
                {
                    new Label { Text = "Status", Location = new Point(24, 20), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, cbo,
                    new Label { Text = "Action taken / resolution notes", Location = new Point(24, 82), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtRes,
                    ok, cancel
                });
                dlg.AcceptButton = ok; dlg.CancelButton = cancel;
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                {
                    ToastNotification.Show(FindForm(), "Entry updated.");
                    await LoadScreenAsync();
                }
            }
        }

        public override void OnShortcutSearch() { _filterBar.FocusSearch(); }
        public override void OnShortcutPrimary() { _ = CreateEntryAsync("Feedback"); }
    }
}
