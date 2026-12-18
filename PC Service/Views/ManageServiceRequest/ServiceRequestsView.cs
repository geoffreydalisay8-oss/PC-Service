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
    public sealed class ServiceRequestsView : ScreenBase
    {
        private sealed class RequestRow
        {
            [Browsable(false)] public ServiceRequestItem Source { get; set; }
            public string RequestNo { get; set; }
            public string Customer { get; set; }
            public string Device { get; set; }
            public string Issue { get; set; }
            public string Status { get; set; }
            public string Technician { get; set; }
            public DateTime? TargetDate { get; set; }
            public decimal Estimate { get; set; }
        }

        private readonly bool _readOnly;
        private readonly ServiceRequestsController _controller = new ServiceRequestsController();
        private readonly PageHeader _header;
        private readonly StatCardTile _statOpen;
        private readonly StatCardTile _statUnassigned;
        private readonly StatCardTile _statDueSoon;
        private readonly StatCardTile _statEstimate;
        private readonly FilterBar _filterBar;
        private readonly StyledGrid _grid = new StyledGrid();
        private readonly EmptyState _empty;
        private readonly DetailPreviewBar _preview = new DetailPreviewBar(84);
        private readonly ListFooter _footer = new ListFooter();
        private readonly Button _btnDetails;
        private readonly Button _btnEdit;
        private readonly Button _btnAssign;
        private readonly Button _btnRelease;
        private readonly Button _btnCancel;
        private readonly Button _btnPrint;  

        public ServiceRequestsView(UserRole role = UserRole.Staff)
        {
            _readOnly = role == UserRole.Manager;
            _header = new PageHeader(
                "Service requests",
                _readOnly
                    ? "Read-only overview of branch service requests. Select a row and click View details to inspect."
                    : "Manage customer intake, technician assignments, and device release.",
                _readOnly ? null : "+ New request",
                _readOnly ? (EventHandler)null : (async (s, e) => await CreateRequestAsync()));

            _btnDetails = _header.AddSecondaryAction("View details", (s, e) => OpenDetails());
            _btnEdit = _header.AddSecondaryAction("Edit request", async (s, e) => await EditRequestAsync());
            _btnAssign = _header.AddSecondaryAction("Assign technician", async (s, e) => await AssignTechnicianAsync());
            _btnRelease = _header.AddSecondaryAction("Release device", async (s, e) => await ReleaseDeviceAsync());
            _btnCancel = _header.AddSecondaryAction("Cancel", async (s, e) => await CancelRequestAsync());

            if (_readOnly)
            {
                _btnEdit.Visible = false;
                _btnAssign.Visible = false;
                _btnRelease.Visible = false;
                _btnCancel.Visible = false;
            }

            var stats = new StatCardRow();
            _statOpen = stats.AddCard("Open", "0", Theme.Accent);
            _statUnassigned = stats.AddCard("Unassigned", "0", Theme.Warning);
            _statDueSoon = stats.AddCard("Due soon", "0", Theme.Danger);
            _statEstimate = stats.AddCard("Estimate total", "\u20B10.00", Theme.Success);

            _filterBar = new FilterBar(
                "Search request #, customer, device, issue, technician...",
                new[] { "All", "Pending", "In Progress", "Ready for Pickup", "Unassigned", "Overdue", "Completed", "Cancelled" });
            _filterBar.SearchChanged += (s, e) => BindFiltered();
            _filterBar.StatusFilterChanged += (s, e) => BindFiltered();

            _statOpen.SetClickAction((s, e) => _filterBar.SelectChip("All", true));
            _statUnassigned.SetClickAction((s, e) => _filterBar.SelectChip("Unassigned", true));
            _statDueSoon.SetClickAction((s, e) => _filterBar.SelectChip("Overdue", true));
            _statEstimate.SetClickAction((s, e) => _filterBar.SelectChip("All", true));

            _empty = new EmptyState(
                "\u2692",
                "No service requests found",
                _readOnly ? "No requests match the current filter." : "Create a new repair request or adjust your search filters.",
                _readOnly ? null : "New request",
                _readOnly ? (EventHandler)null : (async (s, e) => await CreateRequestAsync()));
            _empty.Visible = false;

            _grid.IsLowStockRow = row =>
            {
                var r = row.DataBoundItem as RequestRow;
                return r != null && r.Source != null && r.Source.IsOverdue;
            };
            _grid.SelectionChanged += (s, e) => UpdateSelectionState();
            _grid.CellClick += async (s, e) =>
            {
                if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && _grid.Columns[e.ColumnIndex].Name == "Customer")
                {
                    var row = _grid.Rows[e.RowIndex].DataBoundItem as RequestRow;
                    if (row != null && row.Source != null)
                        await OpenCustomerPopupAsync(row.Source.CustomerId, row.Source.CustomerName);
                }
            };
            _grid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) OpenDetails(); };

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
                var all = await _controller.LoadAsync();
                var open = all.Where(x => !x.IsClosed).ToList();
                _statOpen.ValueText = open.Count.ToString();
                _statUnassigned.ValueText = open.Count(x => string.IsNullOrWhiteSpace(x.AssignedTechnicians)).ToString();
                _statDueSoon.ValueText = open.Count(x => x.ExpectedCompletionDate.HasValue && x.ExpectedCompletionDate.Value.ToLocalTime().Date <= DateTime.Today.AddDays(2)).ToString();
                _statEstimate.ValueText = Theme.FormatCompactCurrency(open.Sum(x => x.FinalCost ?? x.EstimatedCost));
                BindFiltered();
            }
            catch (Exception ex)
            {
                MessageBox.Show(FindForm(), ex.Message, "Service requests", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void RefreshFollowUpBadge() { }

        private void BindFiltered()
        {
            var filtered = _controller.Filter(_filterBar.SearchQuery, _filterBar.SelectedStatus);
            var rows = filtered.Select(x => new RequestRow
            {
                Source = x,
                RequestNo = x.RequestNumber,
                Customer = x.CustomerName,
                Device = (x.DeviceBrand + " " + x.DeviceModel).Trim(),
                Issue = x.ProblemDescription,
                Status = x.Status,
                Technician = x.AssignedTechnicians,
                TargetDate = x.ExpectedCompletionDate,
                Estimate = x.FinalCost ?? x.EstimatedCost
            }).ToList();

            _grid.DataSource = null;
            _grid.DataSource = rows;
            if (_grid.Columns["RequestNo"] != null) _grid.Columns["RequestNo"].HeaderText = "Request #";
            if (_grid.Columns["TargetDate"] != null) _grid.Columns["TargetDate"].HeaderText = "Target date";

            bool hasRows = rows.Count > 0;
            _grid.Visible = hasRows;
            _empty.Visible = !hasRows;
            UpdateSelectionState();
        }

        private ServiceRequestItem SelectedRequest
        {
            get
            {
                var row = _grid.CurrentRow == null ? null : _grid.CurrentRow.DataBoundItem as RequestRow;
                return row == null ? null : row.Source;
            }
        }

        private void UpdateSelectionState()
        {
            var item = SelectedRequest;
            bool has = item != null;
            _btnDetails.Enabled = has;
            _btnEdit.Enabled = has && !item.IsClosed;
            _btnAssign.Enabled = has && !item.IsClosed;
            _btnRelease.Enabled = has && string.Equals(item.Status, "Ready for Pickup", StringComparison.OrdinalIgnoreCase);
            _btnCancel.Enabled = has && (string.Equals(item.Status, "Pending", StringComparison.OrdinalIgnoreCase) || string.Equals(item.Status, "In Progress", StringComparison.OrdinalIgnoreCase));
            if (_btnPrint != null) _btnPrint.Enabled = has;

            if (item == null)
            {
                _preview.SetContent("Request preview", "Select a row to preview details, or double-click to open full request details.");
            }
            else
            {
                var overdueTag = item.IsOverdue ? "  [OVERDUE]" : "";
                _preview.SetContent(
                    item.RequestNumber + "  \u2022  " + item.CustomerName + "  (" + item.Status + ")" + overdueTag,
                    "Device: " + (item.DeviceType + " " + item.DeviceBrand + " " + item.DeviceModel).Trim() +
                    (string.IsNullOrWhiteSpace(item.SerialNumber) ? "" : "  |  SN: " + item.SerialNumber) +
                    "  |  Balance: " + item.BalanceDue.ToString("C2", CultureInfo.CurrentCulture) +
                    "\r\nIssue: " + (string.IsNullOrWhiteSpace(item.ProblemDescription) ? "\u2014" : item.ProblemDescription));
            }
            _footer.UpdateCounts(_grid.Rows.Count, _controller.AllItems.Count, has ? 1 : 0);
        }

        private async Task OpenCustomerPopupAsync(int customerId, string customerName)
        {
            using (var popup = await _controller.BuildCustomerPopupAsync(customerId, customerName))
                popup.ShowDialog(FindForm());
        }

        private async Task CreateRequestAsync()
        {
            if (_readOnly) return;
            try
            {
                using (var dlg = new NewRepairRequestForm())
                {
                    if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                    await _controller.CreateAsync(dlg.Request);
                }
                ToastNotification.Show(FindForm(), "Service request created.");
                await LoadScreenAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(FindForm(), "Could not save repair request:\r\n\r\n" + ex.Message, "Service requests", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OpenDetails()
        {
            var item = SelectedRequest;
            if (item == null) return;
            using (var dlg = new ServiceRequestDetailsForm(item.ServiceRequestId))
                dlg.ShowDialog(FindForm());
            _ = LoadScreenAsync();
        }

        private async Task EditRequestAsync()
        {
            var item = SelectedRequest;
            if (item == null || _readOnly) return;
            if (item.IsClosed)
            {
                MessageBox.Show(FindForm(), "Completed or cancelled service requests cannot be edited.", "Edit request", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            decimal totalCost = item.FinalCost ?? item.EstimatedCost;
            bool hasPayment = totalCost > 0m && item.BalanceDue < totalCost;
            List<ServiceTypeItem> activeServices = new List<ServiceTypeItem>();
            try { activeServices = await _controller.LoadActiveServiceTypesAsync(); } catch { }

            CustomerDirectoryRow custRow = null;
            try
            {
                using (var lc = new CustomerLoyaltyController())
                {
                    var dir = await lc.LoadDirectoryAsync();
                    custRow = dir.FirstOrDefault(x => x.CustomerId == item.CustomerId);
                }
            }
            catch { }

            using (var dlg = new Form
            {
                Text = "Edit service request & customer — " + item.RequestNumber,
                Size = new Size(510, 740),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Theme.CardBg,
                Font = Theme.BodyFont
            })
            {
                var lblMeta = new Label
                {
                    Location = new Point(24, 14),
                    Size = new Size(446, 22),
                    ForeColor = Theme.Accent,
                    Font = Theme.SmallBoldFont,
                    Text = item.RequestNumber + "  \u2022  " + item.Status
                };

                var txtCustName = new TextBox { Location = new Point(24, 62), Width = 212, Text = custRow != null ? custRow.FullName : (item.CustomerName ?? string.Empty) };
                var txtCustPhone = new TextBox { Location = new Point(252, 62), Width = 218, Text = custRow != null ? custRow.Phone : string.Empty };
                var txtCustEmail = new TextBox { Location = new Point(24, 120), Width = 212, Text = custRow != null ? custRow.Email : string.Empty };
                var txtCustAddress = new TextBox { Location = new Point(252, 120), Width = 218, Text = custRow != null ? custRow.Address : string.Empty };
                Theme.ApplyInput(txtCustName);
                Theme.ApplyInput(txtCustPhone);
                Theme.ApplyInput(txtCustEmail);
                Theme.ApplyInput(txtCustAddress);

                var cboService = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(24, 182), Width = 446, Enabled = !hasPayment };
                var svcOptions = new List<ServiceTypeItem>
                {
                    new ServiceTypeItem { ServiceTypeId = 0, ServiceName = hasPayment ? "(Locked — payment already recorded)" : "(Keep current service type)", ServiceFee = totalCost }
                };
                svcOptions.AddRange(activeServices);
                cboService.DataSource = svcOptions;
                cboService.DisplayMember = "ServiceName";
                cboService.ValueMember = "ServiceTypeId";
                Theme.ApplyInput(cboService);

                var cboDeviceType = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(24, 242), Width = 212 };
                foreach (var dt in ServiceTypeMetaStore.GetAllDeviceTypes()) cboDeviceType.Items.Add(dt);
                if (!string.IsNullOrWhiteSpace(item.DeviceType) && !cboDeviceType.Items.Contains(item.DeviceType))
                    cboDeviceType.Items.Add(item.DeviceType);
                cboDeviceType.SelectedItem = !string.IsNullOrWhiteSpace(item.DeviceType) ? item.DeviceType : (cboDeviceType.Items.Count > 0 ? cboDeviceType.Items[0] : null);
                Theme.ApplyInput(cboDeviceType);

                var txtSerial = new TextBox { Location = new Point(252, 242), Width = 218, Text = item.SerialNumber ?? string.Empty };
                Theme.ApplyInput(txtSerial);

                var txtBrand = new TextBox { Location = new Point(24, 302), Width = 212, Text = item.DeviceBrand ?? string.Empty };
                var txtModel = new TextBox { Location = new Point(252, 302), Width = 218, Text = item.DeviceModel ?? string.Empty };
                Theme.ApplyInput(txtBrand);
                Theme.ApplyInput(txtModel);

                var txtProblem = new TextBox
                {
                    Location = new Point(24, 362),
                    Size = new Size(446, 74),
                    Multiline = true,
                    ScrollBars = ScrollBars.Vertical,
                    Text = item.ProblemDescription ?? string.Empty
                };
                Theme.ApplyInput(txtProblem);

                var dtpExpected = new DateTimePicker
                {
                    Location = new Point(24, 466),
                    Width = 212,
                    Format = DateTimePickerFormat.Short,
                    ShowCheckBox = true,
                    Value = item.ExpectedCompletionDate.HasValue ? item.ExpectedCompletionDate.Value.ToLocalTime() : DateTime.Today.AddDays(3),
                    Checked = item.ExpectedCompletionDate.HasValue
                };

                var txtCost = new TextBox
                {
                    Location = new Point(252, 466),
                    Width = 218,
                    Text = totalCost.ToString("C2", CultureInfo.CurrentCulture),
                    ReadOnly = true,
                    BackColor = Theme.PageBg,
                    ForeColor = Theme.TextSecondary
                };
                Theme.ApplyInput(txtCost);

                cboService.SelectedIndexChanged += (s, e) =>
                {
                    var picked = cboService.SelectedItem as ServiceTypeItem;
                    if (picked != null)
                        txtCost.Text = (picked.ServiceTypeId > 0 ? picked.ServiceFee : totalCost).ToString("C2", CultureInfo.CurrentCulture);
                };

                var lblCostHint = new Label
                {
                    Location = new Point(252, 494),
                    Size = new Size(218, 18),
                    ForeColor = Theme.TextSecondary,
                    Font = Theme.SmallFont,
                    Text = "Auto-calculated from Service Type"
                };

                var txtRemarks = new TextBox
                {
                    Location = new Point(24, 540),
                    Size = new Size(446, 68),
                    Multiline = true,
                    ScrollBars = ScrollBars.Vertical,
                    Text = item.Remarks ?? string.Empty
                };
                Theme.ApplyInput(txtRemarks);

                var btnSave = new Button { Text = "Save changes", Location = new Point(248, 636), Size = new Size(124, 36) };
                var btnCancel = new Button { Text = "Cancel", Location = new Point(380, 636), Size = new Size(90, 36), DialogResult = DialogResult.Cancel };
                Theme.ApplyPrimaryButton(btnSave);
                Theme.ApplyOutlineButton(btnCancel);

                btnSave.Click += async (s, e) =>
                {
                    if (string.IsNullOrWhiteSpace(txtCustName.Text))
                    {
                        MessageBox.Show(dlg, "Customer name is required.", "Edit request", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    if (string.IsNullOrWhiteSpace(txtProblem.Text))
                    {
                        MessageBox.Show(dlg, "Problem description is required.", "Edit request", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    try
                    {
                        if (item.CustomerId > 0)
                        {
                            using (var lc = new CustomerLoyaltyController())
                            {
                                await lc.UpdateCustomerAsync(
                                    item.CustomerId,
                                    txtCustName.Text.Trim(),
                                    txtCustPhone.Text.Trim(),
                                    txtCustEmail.Text.Trim(),
                                    txtCustAddress.Text.Trim());
                            }
                        }

                        var pickedSvc = cboService.SelectedItem as ServiceTypeItem;
                        int? newSvcId = (!hasPayment && pickedSvc != null && pickedSvc.ServiceTypeId > 0)
                            ? (int?)pickedSvc.ServiceTypeId
                            : null;
                        await _controller.UpdateAsync(
                            item.ServiceRequestId,
                            newSvcId,
                            cboDeviceType.Text,
                            txtBrand.Text.Trim(),
                            txtModel.Text.Trim(),
                            txtSerial.Text.Trim(),
                            txtProblem.Text.Trim(),
                            dtpExpected.Checked ? (DateTime?)dtpExpected.Value.Date : null,
                            txtRemarks.Text.Trim());
                        dlg.DialogResult = DialogResult.OK;
                        dlg.Close();
                    }
                    catch (Exception ex) { MessageBox.Show(dlg, ex.Message, "Edit request", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                };

                dlg.Controls.AddRange(new Control[]
                {
                    lblMeta,
                    new Label { Text = "Customer name", Location = new Point(24, 40), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtCustName,
                    new Label { Text = "Phone number", Location = new Point(252, 40), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtCustPhone,
                    new Label { Text = "Email address", Location = new Point(24, 98), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtCustEmail,
                    new Label { Text = "Address", Location = new Point(252, 98), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtCustAddress,
                    new Label { Text = "Service type (auto-updates estimated cost)", Location = new Point(24, 160), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, cboService,
                    new Label { Text = "Device type", Location = new Point(24, 220), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, cboDeviceType,
                    new Label { Text = "Serial number (optional)", Location = new Point(252, 220), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtSerial,
                    new Label { Text = "Brand", Location = new Point(24, 280), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtBrand,
                    new Label { Text = "Model", Location = new Point(252, 280), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtModel,
                    new Label { Text = "Problem description", Location = new Point(24, 340), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtProblem,
                    new Label { Text = "Expected completion", Location = new Point(24, 444), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, dtpExpected,
                    new Label { Text = "Estimated cost (read-only)", Location = new Point(252, 444), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtCost, lblCostHint,
                    new Label { Text = "Remarks (optional)", Location = new Point(24, 518), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtRemarks,
                    btnSave, btnCancel
                });
                dlg.AcceptButton = btnSave;
                dlg.CancelButton = btnCancel;
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                {
                    ToastNotification.Show(FindForm(), "Service request " + item.RequestNumber + " updated.");
                    await LoadScreenAsync();
                }
            }
        }

        private async Task AssignTechnicianAsync()
        {
            var item = SelectedRequest;
            if (item == null || _readOnly) return;
            using (var dlg = new AssignTechnicianForm(item.ServiceRequestId))
            {
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                {
                    ToastNotification.Show(FindForm(), "Technician assigned to " + item.RequestNumber + ".");
                    await LoadScreenAsync();
                }
            }
        }

        private async Task ReleaseDeviceAsync()
        {
            var item = SelectedRequest;
            if (item == null || _readOnly) return;

            bool hasUnpaid = item.BalanceDue > 0m;
            using (var dlg = new Form
            {
                Text = "Release device — " + item.RequestNumber,
                Size = new Size(460, hasUnpaid ? 390 : 300),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Theme.CardBg,
                Font = Theme.BodyFont
            })
            {
                var lblInfo = new Label
                {
                    Location = new Point(24, 18),
                    Size = new Size(396, 38),
                    ForeColor = hasUnpaid ? Theme.Danger : Theme.Success,
                    Font = Theme.SmallBoldFont,
                    Text = hasUnpaid
                        ? "Unpaid balance of " + item.BalanceDue.ToString("C2") + ". Collect payment first or enter a Manager override reason below."
                        : "Balance is settled ($0.00). Confirm customer identity to release device."
                };

                var txtReceiver = new TextBox { Location = new Point(24, 86), Width = 396, Text = item.CustomerName };
                var txtSignature = new TextBox { Location = new Point(24, 148), Width = 396 };
                Theme.ApplyInput(txtReceiver);
                Theme.ApplyInput(txtSignature);

                TextBox txtOverride = null;
                if (hasUnpaid)
                {
                    txtOverride = new TextBox { Location = new Point(24, 212), Size = new Size(396, 56), Multiline = true };
                    Theme.ApplyInput(txtOverride);
                    dlg.Controls.Add(new Label { Text = "Manager override reason (required for unpaid release)", Location = new Point(24, 188), AutoSize = true, ForeColor = Theme.Danger, Font = Theme.SmallBoldFont });
                    dlg.Controls.Add(txtOverride);
                }

                int btnTop = hasUnpaid ? 290 : 204;
                var btnConfirm = new Button { Text = "Confirm release", Location = new Point(198, btnTop), Size = new Size(128, 36) };
                var btnCancel = new Button { Text = "Cancel", Location = new Point(334, btnTop), Size = new Size(86, 36), DialogResult = DialogResult.Cancel };
                Theme.ApplyPrimaryButton(btnConfirm);
                Theme.ApplyOutlineButton(btnCancel);

                btnConfirm.Click += async (s, e) =>
                {
                    if (string.IsNullOrWhiteSpace(txtReceiver.Text))
                    {
                        MessageBox.Show(dlg, "Enter the name of the person receiving the device.", "Release device", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    if (hasUnpaid && string.IsNullOrWhiteSpace(txtOverride.Text))
                    {
                        MessageBox.Show(dlg, "Release is blocked while there is an unpaid balance unless a Manager override reason is recorded.", "Unpaid balance", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    try
                    {
                        string remarks = "Released to: " + txtReceiver.Text.Trim() +
                            " on " + DateTime.Now.ToString("MMM d, yyyy h:mm tt") +
                            (string.IsNullOrWhiteSpace(txtSignature.Text) ? "" : " | Ref/Sig: " + txtSignature.Text.Trim()) +
                            (hasUnpaid ? " | Manager override: " + txtOverride.Text.Trim() : "");
                        await _controller.UpdateStatusAsync(item.ServiceRequestId, "Completed", remarks);
                        dlg.DialogResult = DialogResult.OK;
                        dlg.Close();
                    }
                    catch (Exception ex) { MessageBox.Show(dlg, ex.Message, "Release device", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                };

                dlg.Controls.AddRange(new Control[]
                {
                    lblInfo,
                    new Label { Text = "Received by (customer name / ID)", Location = new Point(24, 62), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtReceiver,
                    new Label { Text = "Signature / ID reference (optional)", Location = new Point(24, 124), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtSignature,
                    btnConfirm, btnCancel
                });
                dlg.AcceptButton = btnConfirm;
                dlg.CancelButton = btnCancel;
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                {
                    ToastNotification.Show(FindForm(), "Device released.");
                    await LoadScreenAsync();
                }
            }
        }

        private async Task CancelRequestAsync()
        {
            var item = SelectedRequest;
            if (item == null || _readOnly) return;
            if (!ConfirmDialog.Show(FindForm(), "Cancel service request", "Cancel repair request " + item.RequestNumber + " for " + item.CustomerName + "?", "Cancel request", true))
                return;
            try
            {
                await _controller.UpdateStatusAsync(item.ServiceRequestId, "Cancelled", "Cancelled by staff (" + CurrentSession.Username + ")");
                ToastNotification.Show(FindForm(), "Request " + item.RequestNumber + " cancelled.");
                await LoadScreenAsync();
            }
            catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Cancel request", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private async Task OpenFollowUpsAsync()
        {
            var settings = LoyaltySettingsStore.Load();
            using (var dlg = new Form
            {
                Text = "Follow-ups — Pickup reminders & post-repair check-ins",
                Size = new Size(780, 520),
                StartPosition = FormStartPosition.CenterParent,
                BackColor = Theme.PageBg,
                Font = Theme.BodyFont,
                Padding = new Padding(Theme.Space4)
            })
            {
                var g = new StyledGrid();
                var card = new SurfaceCard();
                card.Controls.Add(g);

                var tplPanel = new Panel { Dock = DockStyle.Bottom, Height = 86, BackColor = Theme.PageBg, Padding = new Padding(0, Theme.Space2, 0, 0) };
                var lblTpl = new Label { Text = "Message template (ready to copy for SMS / Email)", Dock = DockStyle.Top, Height = 20, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont };
                var txtTpl = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, BackColor = Theme.CardBg, ForeColor = Theme.TextPrimary, BorderStyle = BorderStyle.FixedSingle };
                tplPanel.Controls.Add(txtTpl);
                tplPanel.Controls.Add(lblTpl);

                var footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 52, FlowDirection = FlowDirection.RightToLeft, BackColor = Theme.PageBg, Padding = new Padding(0, Theme.Space2, 0, 0) };
                var btnClose = new Button { Text = "Close", Width = 84, Height = 36, DialogResult = DialogResult.Cancel };
                var btnDone = new Button { Text = "Mark contacted / log", Width = 166, Height = 36 };
                var btnCopy = new Button { Text = "Copy message", Width = 116, Height = 36 };
                Theme.ApplyOutlineButton(btnClose);
                Theme.ApplyPrimaryButton(btnDone);
                Theme.ApplyOutlineButton(btnCopy);

                Action bindPending = () =>
                {
                    var pending = FollowUpTaskStore.GetPending();
                    g.DataSource = null;
                    g.DataSource = pending.Select(x => new
                    {
                        x.Id,
                        RequestNo = x.RequestNumber,
                        Customer = x.CustomerName,
                        Task = x.TaskType,
                        DueDate = x.DueDate
                    }).ToList();
                    if (g.Columns["Id"] != null) g.Columns["Id"].Visible = false;
                    if (g.Columns["RequestNo"] != null) g.Columns["RequestNo"].HeaderText = "Request #";
                    if (g.Columns["DueDate"] != null) g.Columns["DueDate"].HeaderText = "Due date";

                    bool has = pending.Count > 0;
                    btnDone.Enabled = has;
                    btnCopy.Enabled = has;
                    if (!has) txtTpl.Text = "No pending follow-ups right now.";
                };

                Action syncTemplate = () =>
                {
                    if (g.CurrentRow == null) { txtTpl.Text = "Select a follow-up row to preview the message."; return; }
                    string cust = Convert.ToString(g.CurrentRow.Cells["Customer"].Value);
                    string req = Convert.ToString(g.CurrentRow.Cells["RequestNo"].Value);
                    string task = Convert.ToString(g.CurrentRow.Cells["Task"].Value);
                    bool isPickup = task != null && task.IndexOf("Ready for Pickup", StringComparison.OrdinalIgnoreCase) >= 0;
                    string raw = isPickup ? settings.ReadyTemplate : settings.FollowUpTemplate;
                    txtTpl.Text = (raw ?? "")
                        .Replace("{Customer}", cust)
                        .Replace("{name}", cust)
                        .Replace("{RequestNo}", req);
                    btnDone.Text = isPickup ? "Mark notified" : "Complete & log";
                };

                g.SelectionChanged += (s, e) => syncTemplate();

                btnCopy.Click += (s, e) =>
                {
                    if (string.IsNullOrWhiteSpace(txtTpl.Text)) return;
                    Clipboard.SetText(txtTpl.Text);
                    ToastNotification.Show(FindForm(), "Message copied to clipboard.");
                };

                btnDone.Click += async (s, e) =>
                {
                    if (g.CurrentRow == null) return;
                    int id = (int)g.CurrentRow.Cells["Id"].Value;
                    string cust = Convert.ToString(g.CurrentRow.Cells["Customer"].Value);
                    string req = Convert.ToString(g.CurrentRow.Cells["RequestNo"].Value);
                    string task = Convert.ToString(g.CurrentRow.Cells["Task"].Value);
                    bool isPickup = task != null && task.IndexOf("Ready for Pickup", StringComparison.OrdinalIgnoreCase) >= 0;

                    if (isPickup)
                    {
                        try { await _controller.LogNotificationAsync(req, "ReadyForPickup", txtTpl.Text.Trim()); } catch { }
                        FollowUpTaskStore.MarkDone(id);
                        bindPending();
                        syncTemplate();
                        RefreshFollowUpBadge();
                        ToastNotification.Show(FindForm(), "Customer notified and logged in CustomerNotifications (" + req + ").");
                        return;
                    }

                    // Post-repair / Complaint follow-up outcome dialog
                    using (var outcome = new Form
                    {
                        Text = "Log follow-up outcome — " + cust,
                        Size = new Size(440, 330),
                        FormBorderStyle = FormBorderStyle.FixedDialog,
                        StartPosition = FormStartPosition.CenterParent,
                        MaximizeBox = false,
                        MinimizeBox = false,
                        BackColor = Theme.CardBg,
                        Font = Theme.BodyFont
                    })
                    {
                        var cboOutcome = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(24, 44), Width = 220 };
                        cboOutcome.Items.AddRange(new object[] { "Satisfied (Feedback)", "Has an issue (Complaint)" });
                        cboOutcome.SelectedIndex = 0;
                        Theme.ApplyInput(cboOutcome);

                        var lblRate = new Label { Text = "Rating (1-5)", Location = new Point(260, 20), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont };
                        var cboRate = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(260, 44), Width = 140 };
                        cboRate.Items.AddRange(new object[] { "5 - Excellent", "4 - Good", "3 - Average", "2 - Poor", "1 - Very poor" });
                        cboRate.SelectedIndex = 0;
                        Theme.ApplyInput(cboRate);

                        cboOutcome.SelectedIndexChanged += (os, oe) =>
                        {
                            bool isFb = cboOutcome.SelectedIndex == 0;
                            lblRate.Visible = isFb;
                            cboRate.Visible = isFb;
                            cboOutcome.Width = isFb ? 220 : 376;
                        };

                        var txtNote = new TextBox
                        {
                            Location = new Point(24, 108),
                            Size = new Size(376, 96),
                            Multiline = true,
                            Text = "Customer contacted; device is working smoothly."
                        };
                        Theme.ApplyInput(txtNote);

                        var btnSaveOut = new Button { Text = "Save outcome", Location = new Point(190, 228), Size = new Size(116, 36), DialogResult = DialogResult.OK };
                        var btnCancelOut = new Button { Text = "Cancel", Location = new Point(314, 228), Size = new Size(86, 36), DialogResult = DialogResult.Cancel };
                        Theme.ApplyPrimaryButton(btnSaveOut);
                        Theme.ApplyOutlineButton(btnCancelOut);

                        outcome.Controls.AddRange(new Control[]
                        {
                            new Label { Text = "Outcome", Location = new Point(24, 20), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, cboOutcome,
                            lblRate, cboRate,
                            new Label { Text = "Customer response", Location = new Point(24, 84), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtNote,
                            btnSaveOut, btnCancelOut
                        });
                        outcome.AcceptButton = btnSaveOut;
                        outcome.CancelButton = btnCancelOut;

                        if (outcome.ShowDialog(dlg) != DialogResult.OK) return;

                        bool isFbOut = cboOutcome.SelectedIndex == 0;
                        string type = isFbOut ? "Feedback" : "Complaint";
                        string body = string.IsNullOrWhiteSpace(txtNote.Text) ? "Customer contacted." : txtNote.Text.Trim();
                        string msg = isFbOut
                            ? "[Rating: " + cboRate.Text.Substring(0, 1) + "/5] [Follow-up " + req + " - " + cust + "] " + body
                            : "[Follow-up " + req + " - " + cust + "] " + body;

                        FollowUpTaskStore.MarkDone(id);
                        try { await _controller.LogNotificationAsync(req, "FollowUp", txtTpl.Text.Trim()); } catch { }
                        try
                        {
                            using (var fb = new FeedbackComplaintsController())
                                await fb.CreateAsync(type, msg);
                        }
                        catch { }

                        bindPending();
                        syncTemplate();
                        RefreshFollowUpBadge();
                        ToastNotification.Show(FindForm(), "Follow-up completed and logged as " + type + ".");
                    }
                };

                footer.Controls.Add(btnClose);
                footer.Controls.Add(btnDone);
                footer.Controls.Add(btnCopy);

                dlg.Controls.Add(card);
                dlg.Controls.Add(tplPanel);
                dlg.Controls.Add(footer);
                dlg.CancelButton = btnClose;

                bindPending();
                syncTemplate();
                dlg.ShowDialog(FindForm());
            }
            await Task.CompletedTask;
        }

        private void PrintClaimStub()
        {
            var item = SelectedRequest;
            if (item == null) return;
            using (var doc = new PrintDocument())
            {
                doc.DocumentName = "Claim Stub - " + item.RequestNumber;
                doc.PrintPage += (s, e) =>
                {
                    float y = 40;
                    using (var h1 = Theme.Font(15F, FontStyle.Bold))
                    using (var body = Theme.Font(10F))
                    using (var bold = Theme.Font(10F, FontStyle.Bold))
                    {
                        e.Graphics.DrawString("PC SERVICES SYSTEM — REPAIR CLAIM STUB", h1, Brushes.Black, 40, y); y += 34;
                        e.Graphics.DrawLine(Pens.Gray, 40, y, 540, y); y += 16;
                        e.Graphics.DrawString("Request No.: " + item.RequestNumber, bold, Brushes.Black, 40, y); y += 22;
                        e.Graphics.DrawString("Customer: " + item.CustomerName, body, Brushes.Black, 40, y); y += 22;
                        e.Graphics.DrawString("Device: " + (item.DeviceType + " " + item.DeviceBrand + " " + item.DeviceModel).Trim(), body, Brushes.Black, 40, y); y += 22;
                        if (!string.IsNullOrWhiteSpace(item.SerialNumber)) { e.Graphics.DrawString("Serial No.: " + item.SerialNumber, body, Brushes.Black, 40, y); y += 22; }
                        e.Graphics.DrawString("Reported Issue: " + item.ProblemDescription, body, Brushes.Black, new RectangleF(40, y, 500, 60)); y += 64;
                        e.Graphics.DrawString("Estimated Cost: " + (item.FinalCost ?? item.EstimatedCost).ToString("C2", CultureInfo.CurrentCulture), bold, Brushes.Black, 40, y); y += 22;
                        e.Graphics.DrawString("Drop-off Date: " + item.RequestDate.ToLocalTime().ToString("MMM d, yyyy"), body, Brushes.Black, 40, y); y += 22;
                        e.Graphics.DrawString("Target Date: " + (item.ExpectedCompletionDate.HasValue ? item.ExpectedCompletionDate.Value.ToLocalTime().ToString("MMM d, yyyy") : "\u2014"), body, Brushes.Black, 40, y); y += 32;
                        e.Graphics.DrawLine(Pens.Gray, 40, y, 540, y); y += 12;
                        e.Graphics.DrawString("Please present this claim stub when picking up your device.", body, Brushes.DimGray, 40, y);
                    }
                };
                using (var preview = new PrintPreviewDialog { Document = doc, Width = 780, Height = 560 })
                    preview.ShowDialog(FindForm());
            }
        }

        public override void OnShortcutSearch() { _filterBar.FocusSearch(); }
        public override void OnShortcutPrimary() { if (!_readOnly) _ = CreateRequestAsync(); }
        public override void OnShortcutDetails() { OpenDetails(); }
    }

}
