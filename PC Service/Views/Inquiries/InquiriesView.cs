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
    public sealed class InquiriesView : ScreenBase
    {
        private readonly InquiriesController _controller = new InquiriesController();
        private readonly PageHeader _header;
        private readonly StatCardTile _statTotal;
        private readonly StatCardTile _statOpen;
        private readonly StatCardTile _statResolved;
        private readonly FilterBar _filterBar;
        private readonly StyledGrid _grid = new StyledGrid();
        private readonly EmptyState _empty;
        private readonly DetailPreviewBar _preview = new DetailPreviewBar(82);
        private readonly ListFooter _footer = new ListFooter();
        private readonly Button _btnNote;
        private readonly Button _btnConvert;
        private readonly Button _btnClose;

        public InquiriesView()
        {
            _header = new PageHeader(
                "Inquiries",
                "Track online, phone, and home service customer inquiries and convert them to service requests.",
                "+ New inquiry",
                async (s, e) => await CreateInquiryAsync());
            _btnNote = _header.AddSecondaryAction("Edit / add note", async (s, e) => await AddNoteAsync());
            _btnConvert = _header.AddSecondaryAction("Convert to request", async (s, e) => await ConvertToRequestAsync());
            _btnClose = _header.AddSecondaryAction("Close", async (s, e) => await CloseInquiryAsync());

            var stats = new StatCardRow();
            _statTotal = stats.AddCard("Total inquiries", "0", Theme.Accent);
            _statOpen = stats.AddCard("Open / new", "0", Theme.Warning);
            _statResolved = stats.AddCard("Resolved", "0", Theme.Success);

            _filterBar = new FilterBar(
                "Search customer, subject, contact...",
                new[] { "All", "Open", "In Progress", "Resolved", "Closed" });
            _filterBar.SearchChanged += (s, e) => BindFiltered();
            _filterBar.StatusFilterChanged += (s, e) => BindFiltered();

            _statTotal.SetClickAction((s, e) => _filterBar.SelectChip("All", true));
            _statOpen.SetClickAction((s, e) => _filterBar.SelectChip("Open", true));
            _statResolved.SetClickAction((s, e) => _filterBar.SelectChip("Resolved", true));

            _empty = new EmptyState("\u2709", "No inquiries yet", "Record a customer inquiry to start tracking responses.", "New inquiry", async (s, e) => await CreateInquiryAsync());
            _empty.Visible = false;

            _grid.SelectionChanged += (s, e) => UpdateSelectionState();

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
                _statOpen.ValueText = items.Count(x => string.Equals(x.Status, "Open", StringComparison.OrdinalIgnoreCase) || string.Equals(x.Status, "New", StringComparison.OrdinalIgnoreCase)).ToString();
                _statResolved.ValueText = items.Count(x => string.Equals(x.Status, "Resolved", StringComparison.OrdinalIgnoreCase) || string.Equals(x.Status, "Closed", StringComparison.OrdinalIgnoreCase)).ToString();
                BindFiltered();
            }
            catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Inquiries", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private static string ParseChannel(InquiryDto x)
        {
            if (!string.IsNullOrEmpty(x.Subject))
            {
                var m = Regex.Match(x.Subject, @"^\[(Home Service|Walk-in|Phone|Online)\]\s*", RegexOptions.IgnoreCase);
                if (m.Success)
                {
                    var ch = m.Groups[1].Value;
                    return string.Equals(ch, "Walk-in", StringComparison.OrdinalIgnoreCase) ? "Home Service" : ch;
                }
            }
            return string.IsNullOrWhiteSpace(x.Email) ? (string.IsNullOrWhiteSpace(x.Phone) ? "Home Service" : "Phone") : "Online";
        }

        private void BindFiltered()
        {
            var rows = _controller.Filter(_filterBar.SearchQuery, _filterBar.SelectedStatus).Select(x => new
            {
                Source = x,
                InquiryNo = "INQ-" + x.InquiryId.ToString("D4"),
                Customer = x.FullName,
                Contact = !string.IsNullOrWhiteSpace(x.Phone) ? x.Phone : (string.IsNullOrWhiteSpace(x.Email) ? "\u2014" : x.Email),
                Subject = Regex.Replace(x.Subject ?? "", @"^\[(Home Service|Walk-in|Phone|Online)\]\s*", "", RegexOptions.IgnoreCase),
                Channel = ParseChannel(x),
                Status = x.Status,
                Date = x.InquiryDate
            }).ToList();

            _grid.DataSource = null;
            _grid.DataSource = rows;
            if (_grid.Columns["Source"] != null) _grid.Columns["Source"].Visible = false;
            if (_grid.Columns["InquiryNo"] != null) _grid.Columns["InquiryNo"].HeaderText = "Inquiry #";

            bool hasRows = rows.Count > 0;
            _grid.Visible = hasRows;
            _empty.Visible = !hasRows;
            UpdateSelectionState();
        }

        private InquiryDto SelectedItem
        {
            get
            {
                if (_grid.CurrentRow == null || _grid.CurrentRow.DataBoundItem == null) return null;
                var prop = _grid.CurrentRow.DataBoundItem.GetType().GetProperty("Source");
                return prop == null ? null : prop.GetValue(_grid.CurrentRow.DataBoundItem, null) as InquiryDto;
            }
        }

        private void UpdateSelectionState()
        {
            var item = SelectedItem;
            bool has = item != null;
            _btnNote.Enabled = has;
            _btnConvert.Enabled = has;
            _btnClose.Enabled = has && !string.Equals(item.Status, "Closed", StringComparison.OrdinalIgnoreCase);
            if (item == null)
                _preview.SetContent("Inquiry preview", "Select an inquiry to read the full customer message and contact info.");
            else
                _preview.SetContent(
                    item.Subject + "  \u2022  " + item.FullName + " (" + item.Status + ")",
                    "Phone: " + (string.IsNullOrWhiteSpace(item.Phone) ? "\u2014" : item.Phone) +
                    "  |  Email: " + (string.IsNullOrWhiteSpace(item.Email) ? "\u2014" : item.Email) +
                    "\r\nMessage: " + (string.IsNullOrWhiteSpace(item.Message) ? "\u2014" : item.Message));
            _footer.UpdateCounts(_grid.Rows.Count, _controller.Items.Count, has ? 1 : 0);
        }

        private async Task CreateInquiryAsync()
        {
            using (var dlg = new Form
            {
                Text = "New inquiry",
                Size = new Size(460, 440),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Theme.CardBg,
                Font = Theme.BodyFont
            })
            {
                var txtName = new TextBox { Location = new Point(24, 44), Width = 240 };
                var cboChannel = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(276, 44), Width = 144 };
                cboChannel.Items.AddRange(new object[] { "Online", "Phone", "Home Service" });
                cboChannel.SelectedIndex = 0;

                var txtPhone = new TextBox { Location = new Point(24, 102), Width = 190 };
                var txtEmail = new TextBox { Location = new Point(230, 102), Width = 190 };
                var txtSubject = new TextBox { Location = new Point(24, 160), Width = 396 };
                var txtMsg = new TextBox { Location = new Point(24, 218), Size = new Size(396, 92), Multiline = true };
                Theme.ApplyInput(txtName); Theme.ApplyInput(cboChannel); Theme.ApplyInput(txtPhone); Theme.ApplyInput(txtEmail); Theme.ApplyInput(txtSubject); Theme.ApplyInput(txtMsg);

                var btnSave = new Button { Text = "Save inquiry", Location = new Point(214, 336), Size = new Size(110, 36) };
                var btnCancel = new Button { Text = "Cancel", Location = new Point(332, 336), Size = new Size(88, 36), DialogResult = DialogResult.Cancel };
                Theme.ApplyPrimaryButton(btnSave);
                Theme.ApplyOutlineButton(btnCancel);

                btnSave.Click += async (s, e) =>
                {
                    if (string.IsNullOrWhiteSpace(txtName.Text) || string.IsNullOrWhiteSpace(txtSubject.Text))
                    {
                        MessageBox.Show(dlg, "Customer name and subject are required.", "Inquiries", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    try
                    {
                        string taggedSubject = "[" + cboChannel.Text + "] " + txtSubject.Text.Trim();
                        await _controller.CreateAsync(txtName.Text.Trim(), txtPhone.Text.Trim(), txtEmail.Text.Trim(), "", taggedSubject, txtMsg.Text.Trim());
                        dlg.DialogResult = DialogResult.OK;
                        dlg.Close();
                    }
                    catch (Exception ex) { MessageBox.Show(dlg, ex.Message, "Inquiries", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                };

                dlg.Controls.AddRange(new Control[]
                {
                    new Label { Text = "Customer name", Location = new Point(24, 22), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtName,
                    new Label { Text = "Channel", Location = new Point(276, 22), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, cboChannel,
                    new Label { Text = "Phone", Location = new Point(24, 80), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtPhone,
                    new Label { Text = "Email", Location = new Point(230, 80), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtEmail,
                    new Label { Text = "Subject", Location = new Point(24, 138), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtSubject,
                    new Label { Text = "Message", Location = new Point(24, 196), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtMsg,
                    btnSave, btnCancel
                });
                dlg.AcceptButton = btnSave;
                dlg.CancelButton = btnCancel;
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                {
                    ToastNotification.Show(FindForm(), "Inquiry recorded.");
                    await LoadScreenAsync();
                }
            }
        }

        private async Task AddNoteAsync()
        {
            var item = SelectedItem;
            if (item == null) return;
            using (var dlg = new Form
            {
                Text = "Edit inquiry #" + item.InquiryId,
                Size = new Size(460, 470),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Theme.CardBg,
                Font = Theme.BodyFont
            })
            {
                var txtName = new TextBox { Location = new Point(24, 42), Width = 240, Text = item.FullName ?? string.Empty };
                var cboChannel = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(276, 42), Width = 144 };
                cboChannel.Items.AddRange(new object[] { "Online", "Phone", "Home Service" });
                var currentCh = ParseChannel(item);
                cboChannel.SelectedItem = cboChannel.Items.Cast<string>().FirstOrDefault(x => string.Equals(x, currentCh, StringComparison.OrdinalIgnoreCase)) ?? "Online";

                var txtPhone = new TextBox { Location = new Point(24, 100), Width = 190, Text = item.Phone ?? string.Empty };
                var txtEmail = new TextBox { Location = new Point(230, 100), Width = 190, Text = item.Email ?? string.Empty };

                var cleanSubject = Regex.Replace(item.Subject ?? "", @"^\[(Home Service|Walk-in|Phone|Online)\]\s*", "", RegexOptions.IgnoreCase);
                var txtSubject = new TextBox { Location = new Point(24, 158), Width = 396, Text = cleanSubject };

                var cboStatus = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(24, 216), Width = 396 };
                cboStatus.Items.AddRange(new object[] { "Open", "In Progress", "Resolved", "Closed" });
                cboStatus.SelectedItem = cboStatus.Items.Cast<string>().FirstOrDefault(x => string.Equals(x, item.Status, StringComparison.OrdinalIgnoreCase)) ?? "In Progress";

                var txtNote = new TextBox { Location = new Point(24, 274), Size = new Size(396, 80), Multiline = true };

                Theme.ApplyInput(txtName); Theme.ApplyInput(cboChannel); Theme.ApplyInput(txtPhone);
                Theme.ApplyInput(txtEmail); Theme.ApplyInput(txtSubject); Theme.ApplyInput(cboStatus); Theme.ApplyInput(txtNote);

                var ok = new Button { Text = "Save changes", Location = new Point(206, 374), Size = new Size(118, 36) };
                var cancel = new Button { Text = "Cancel", Location = new Point(332, 374), Size = new Size(88, 36), DialogResult = DialogResult.Cancel };
                Theme.ApplyPrimaryButton(ok); Theme.ApplyOutlineButton(cancel);

                ok.Click += async (s, e) =>
                {
                    if (string.IsNullOrWhiteSpace(txtName.Text) || string.IsNullOrWhiteSpace(txtSubject.Text))
                    {
                        MessageBox.Show(dlg, "Customer name and subject are required.", "Inquiries", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    try
                    {
                        string taggedSubject = "[" + cboChannel.Text + "] " + txtSubject.Text.Trim();
                        await _controller.UpdateAsync(
                            item,
                            txtName.Text.Trim(),
                            txtPhone.Text.Trim(),
                            txtEmail.Text.Trim(),
                            taggedSubject,
                            cboStatus.Text,
                            string.IsNullOrWhiteSpace(txtNote.Text) ? null : txtNote.Text.Trim());
                        dlg.DialogResult = DialogResult.OK;
                        dlg.Close();
                    }
                    catch (Exception ex) { MessageBox.Show(dlg, ex.Message, "Inquiries", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                };

                dlg.Controls.AddRange(new Control[]
                {
                    new Label { Text = "Customer name", Location = new Point(24, 20), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtName,
                    new Label { Text = "Channel", Location = new Point(276, 20), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, cboChannel,
                    new Label { Text = "Phone", Location = new Point(24, 78), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtPhone,
                    new Label { Text = "Email", Location = new Point(230, 78), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtEmail,
                    new Label { Text = "Subject", Location = new Point(24, 136), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtSubject,
                    new Label { Text = "Status", Location = new Point(24, 194), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, cboStatus,
                    new Label { Text = "Follow-up note (optional)", Location = new Point(24, 252), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtNote,
                    ok, cancel
                });
                dlg.AcceptButton = ok; dlg.CancelButton = cancel;
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                {
                    ToastNotification.Show(FindForm(), "Inquiry updated.");
                    await LoadScreenAsync();
                }
            }
        }

        private async Task CloseInquiryAsync()
        {
            var item = SelectedItem;
            if (item == null) return;
            if (!ConfirmDialog.Show(FindForm(), "Close inquiry", "Mark inquiry #" + item.InquiryId + " as Closed?", "Close inquiry")) return;
            try
            {
                await _controller.UpdateStatusAsync(item, "Closed");
                ToastNotification.Show(FindForm(), "Inquiry closed.");
                await LoadScreenAsync();
            }
            catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Inquiries", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private async Task ConvertToRequestAsync()
        {
            if (SelectedItem == null) return;
            try
            {
                using (var dlg = new NewRepairRequestForm())
                {
                    if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                    using (var reqCtrl = new ServiceRequestsController())
                        await reqCtrl.CreateAsync(dlg.Request);
                }
                ToastNotification.Show(FindForm(), "Repair request created from inquiry.");
            }
            catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Inquiries", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        internal static string PromptStatus(string title, string current, string[] options)
        {
            using (var dlg = new Form
            {
                Text = title,
                Size = new Size(360, 190),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Theme.CardBg,
                Font = Theme.BodyFont
            })
            {
                var cbo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(24, 44), Width = 296 };
                cbo.Items.AddRange(options);
                cbo.SelectedItem = options.FirstOrDefault(x => string.Equals(x, current, StringComparison.OrdinalIgnoreCase)) ?? options[0];
                Theme.ApplyInput(cbo);

                var ok = new Button { Text = "Save", Location = new Point(144, 100), Size = new Size(84, 36), DialogResult = DialogResult.OK };
                var cancel = new Button { Text = "Cancel", Location = new Point(236, 100), Size = new Size(84, 36), DialogResult = DialogResult.Cancel };
                Theme.ApplyPrimaryButton(ok); Theme.ApplyOutlineButton(cancel);
                dlg.Controls.AddRange(new Control[]
                {
                    new Label { Text = "Status", Location = new Point(24, 20), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont },
                    cbo, ok, cancel
                });
                dlg.AcceptButton = ok; dlg.CancelButton = cancel;
                return dlg.ShowDialog() == DialogResult.OK ? cbo.Text : null;
            }
        }

        public override void OnShortcutSearch() { _filterBar.FocusSearch(); }
        public override void OnShortcutPrimary() { _ = CreateInquiryAsync(); }
    }

}
