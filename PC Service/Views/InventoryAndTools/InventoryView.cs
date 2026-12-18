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
    public class InventoryView : ScreenBase
    {
        private sealed class InventoryRow
        {
            [Browsable(false)] public InventoryItem Source { get; set; }
            public string SKU { get; set; }
            public string Item { get; set; }
            public string Type { get; set; }
            public string Category { get; set; }
            public decimal Price { get; set; }
            public int InStock { get; set; }
            public int Borrowed { get; set; }
            public int Available { get; set; }
            public string Status { get; set; }
            [Browsable(false)] public bool IsLow { get; set; }
        }

        private sealed class LoanRow
        {
            [Browsable(false)] public EquipmentLoanDto Source { get; set; }
            public string Item { get; set; }
            public string Employee { get; set; }
            public int Qty { get; set; }
            public string Status { get; set; }
            public DateTime CheckedOut { get; set; }
            public DateTime? Closed { get; set; }
            public string HandledBy { get; set; }
            public string Remarks { get; set; }
        }

        private readonly bool _isTech;
        private readonly InventoryController _controller = new InventoryController();
        private readonly TabControl _tabs = new TabControl { Dock = DockStyle.Fill, Font = Theme.BodyFont };
        private readonly StatCardTile _statTotal;
        private readonly StatCardTile _statLow;
        private readonly StatCardTile _statOut;
        private readonly StatCardTile _statBorrowed;

        // Tab 1: Inventory items
        private readonly FilterBar _filterBar;
        private readonly StyledGrid _grid = new StyledGrid();
        private readonly EmptyState _empty;
        private readonly ListFooter _footer = new ListFooter();
        private readonly Button _btnEditItem;
        private readonly Button _btnToggleItem;
        private readonly Button _btnMovement;
        private readonly Button _btnCheckOut;
        private readonly Button _btnUseSupply;
        private readonly Button _btnHistory;

        // Tab 2: Employee tool check-outs
        private readonly FilterBar _loanFilterBar;
        private readonly StyledGrid _loanGrid = new StyledGrid();
        private readonly EmptyState _loanEmpty;
        private readonly ListFooter _loanFooter = new ListFooter();
        private readonly Button _btnReturn;
        private readonly Button _btnIssueReport;

        public InventoryView(UserRole role = UserRole.Manager)
        {
            _isTech = role == UserRole.Technician;

            var header = new PageHeader(
                _isTech ? "Tools & supplies" : "Inventory",
                _isTech
                    ? "View your borrowed workshop tools and log consumable supplies you use."
                    : "Internal shop supplies and tools used by employees — stock control, issuance, and tool check-outs.",
                _isTech ? null : "+ Add item",
                _isTech ? (EventHandler)null : (async (s, e) => await AddItemAsync()));
            if (_isTech)
            {
                _btnUseSupply = header.AddSecondaryAction("Use supply", async (s, e) => await UseSupplyAsync());
            }
            else
            {
                _btnEditItem = header.AddSecondaryAction("Edit item", async (s, e) => await EditItemAsync());
                _btnToggleItem = header.AddSecondaryAction("Deactivate", async (s, e) => await ToggleItemActiveAsync());
                _btnMovement = header.AddSecondaryAction("Stock in / Issue", async (s, e) => await RecordMovementAsync());
                _btnCheckOut = header.AddSecondaryAction("Check out tool", async (s, e) => await CheckOutToolAsync());
            }
            _btnHistory = header.AddSecondaryAction("View movement log", async (s, e) => await ShowStockHistoryAsync());

            var stats = new StatCardRow();
            _statTotal = stats.AddCard("Total items", "0", Theme.Accent);
            _statLow = stats.AddCard("Low stock", "0", Theme.Warning);
            _statOut = stats.AddCard("Out of stock", "0", Theme.Danger);
            _statBorrowed = stats.AddCard(_isTech ? "My borrowed tools" : "Checked out", "0", Theme.PillProgressFg);

            // ---- Tab 1: Inventory items ----
            _filterBar = new FilterBar(
                "Search SKU, item name, type, category...",
                _isTech
                    ? new[] { "All", "Consumable", "Equipment", "Low stock", "Out of stock" }
                    : new[] { "All", "Consumable", "Equipment", "Low stock", "Out of stock", "Inactive" });
            _filterBar.SearchChanged += (s, e) => BindFiltered();
            _filterBar.StatusFilterChanged += (s, e) => BindFiltered();
            _statTotal.SetClickAction((s, e) => { _tabs.SelectedIndex = 0; _filterBar.SelectChip("All", true); });
            _statLow.SetClickAction((s, e) => { _tabs.SelectedIndex = 0; _filterBar.SelectChip("Low stock", true); });
            _statOut.SetClickAction((s, e) => { _tabs.SelectedIndex = 0; _filterBar.SelectChip("Out of stock", true); });
            _statBorrowed.SetClickAction((s, e) => { _tabs.SelectedIndex = 1; _loanFilterBar.SelectChip("Borrowed", true); });

            _empty = new EmptyState(
                "\u25A6",
                "No inventory items found",
                _isTech ? "Shop supplies and tools will appear here." : "Add supplies or tools used by employees to track stock and check-outs.",
                _isTech ? null : "Add item",
                _isTech ? (EventHandler)null : (async (s, e) => await AddItemAsync()));
            _empty.Visible = false;

            _grid.IsLowStockRow = row =>
            {
                var item = row.DataBoundItem as InventoryRow;
                return item != null && item.IsLow;
            };
            _grid.SelectionChanged += (s, e) => UpdateSelectionState();

            var card = new SurfaceCard();
            card.Controls.Add(_empty);
            card.Controls.Add(_grid);
            card.Controls.Add(_footer);

            var tabItems = new TabPage("Inventory items") { BackColor = Theme.PageBg, Padding = new Padding(Theme.Space2) };
            tabItems.Controls.Add(card);
            tabItems.Controls.Add(_filterBar);

            // ---- Tab 2: Employee tool check-outs ----
            _loanFilterBar = new FilterBar("Search tool, employee, remarks...", new[] { "All", "Borrowed", "Returned", "Damaged", "Missing" });
            _loanFilterBar.SearchChanged += (s, e) => BindLoans();
            _loanFilterBar.StatusFilterChanged += (s, e) => BindLoans();

            var loanActionBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 46,
                BackColor = Theme.PageBg,
                Padding = new Padding(0, Theme.Space1, 0, Theme.Space1)
            };
            _btnReturn = new Button { Text = "Mark returned", AutoSize = true, Height = 34 };
            Theme.ApplyPrimaryButton(_btnReturn);
            _btnReturn.Click += async (s, e) => await CloseSelectedLoanAsync("Returned");

            _btnIssueReport = new Button { Text = "Mark damaged / missing", AutoSize = true, Height = 34 };
            Theme.ApplyDangerOutlineButton(_btnIssueReport);
            _btnIssueReport.Click += async (s, e) => await ReportLoanProblemAsync();

            var loanHint = new Label
            {
                Text = _isTech
                    ? "Tools checked out to you by the Manager. Return them to the Manager when finished."
                    : "Track reusable tools borrowed by technicians and staff. Check out equipment from Tab 1.",
                AutoSize = true,
                ForeColor = Theme.TextSecondary,
                Font = Theme.SmallFont,
                Padding = new Padding(_isTech ? 0 : 12, 9, 0, 0)
            };
            if (!_isTech)
            {
                loanActionBar.Controls.Add(_btnReturn);
                loanActionBar.Controls.Add(_btnIssueReport);
            }
            loanActionBar.Controls.Add(loanHint);

            _loanEmpty = new EmptyState(
                "\u2692",
                _isTech ? "No tools checked out to you" : "No employee check-outs",
                _isTech ? "Ask your Manager to check out workshop tools when you need them." : "Select an Equipment item on the Inventory items tab and click 'Check out tool' to assign it to an employee.");
            _loanEmpty.Visible = false;
            _loanGrid.SelectionChanged += (s, e) => UpdateLoanSelectionState();

            var loanCard = new SurfaceCard();
            loanCard.Controls.Add(_loanEmpty);
            loanCard.Controls.Add(_loanGrid);
            loanCard.Controls.Add(_loanFooter);

            var tabLoans = new TabPage(_isTech ? "My borrowed tools" : "Employee check-outs") { BackColor = Theme.PageBg, Padding = new Padding(Theme.Space2) };
            tabLoans.Controls.Add(loanCard);
            tabLoans.Controls.Add(loanActionBar);
            tabLoans.Controls.Add(_loanFilterBar);

            _tabs.TabPages.Add(tabItems);
            _tabs.TabPages.Add(tabLoans);

            Controls.Add(_tabs);
            Controls.Add(stats);
            Controls.Add(header);

            UpdateSelectionState();
            UpdateLoanSelectionState();
            Disposed += (s, e) => _controller.Dispose();
        }

        public override async Task LoadScreenAsync()
        {
            try
            {
                var items = await _controller.LoadAsync();
                _statTotal.ValueText = items.Count.ToString();
                _statLow.ValueText = items.Count(x => x.QuantityInStock > 0 && x.QuantityInStock <= x.ReorderLevel).ToString();
                _statOut.ValueText = items.Count(x => x.QuantityInStock <= 0).ToString();
                _statBorrowed.ValueText = _isTech
                    ? _controller.Loans.Where(x => string.Equals(x.Status, "Borrowed", StringComparison.OrdinalIgnoreCase)).Sum(x => x.Quantity).ToString()
                    : items.Sum(x => x.BorrowedQuantity).ToString();
                BindFiltered();
                BindLoans();
            }
            catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Inventory", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void BindFiltered()
        {
            var rows = _controller.Filter(_filterBar.SearchQuery, _filterBar.SelectedStatus).Select(x =>
            {
                bool isEquip = string.Equals(x.ItemType, "Equipment", StringComparison.OrdinalIgnoreCase);
                int avail = isEquip ? x.AvailableQuantity : x.QuantityInStock;
                bool isOut = avail <= 0;
                bool isLow = avail <= x.ReorderLevel;
                return new InventoryRow
                {
                    Source = x,
                    SKU = string.IsNullOrWhiteSpace(x.SKU) ? "\u2014" : x.SKU,
                    Item = x.ItemName,
                    Type = isEquip ? "Equipment" : "Consumable",
                    Category = string.IsNullOrWhiteSpace(x.Category) ? "\u2014" : x.Category,
                    Price = x.UnitPrice,
                    InStock = x.QuantityInStock,
                    Borrowed = x.BorrowedQuantity,
                    Available = avail,
                    Status = isOut ? "Out of stock" : (isLow ? "Low stock" : "In stock"),
                    IsLow = isLow
                };
            }).ToList();

            _grid.DataSource = null;
            _grid.DataSource = rows;
            if (_grid.Columns["InStock"] != null) _grid.Columns["InStock"].HeaderText = "In stock";
            if (_grid.Columns["Price"] != null) _grid.Columns["Price"].DefaultCellStyle.Format = "C2";

            _grid.Visible = rows.Count > 0;
            _empty.Visible = rows.Count == 0;
            UpdateSelectionState();
        }

        private void BindLoans()
        {
            IEnumerable<EquipmentLoanDto> q = _controller.Loans;
            var status = _loanFilterBar.SelectedStatus;
            if (!string.IsNullOrWhiteSpace(status) && !string.Equals(status, "All", StringComparison.OrdinalIgnoreCase))
                q = q.Where(x => string.Equals(x.Status, status, StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrWhiteSpace(_loanFilterBar.SearchQuery))
            {
                var t = _loanFilterBar.SearchQuery.Trim();
                q = q.Where(x =>
                    (!string.IsNullOrEmpty(x.ItemName) && x.ItemName.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(x.BorrowerName) && x.BorrowerName.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(x.Remarks) && x.Remarks.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0));
            }

            var rows = q.Select(x => new LoanRow
            {
                Source = x,
                Item = x.ItemName,
                Employee = x.BorrowerName,
                Qty = x.Quantity,
                Status = x.Status,
                CheckedOut = x.CheckedOutAt.ToLocalTime(),
                Closed = x.ClosedAt.HasValue ? (DateTime?)x.ClosedAt.Value.ToLocalTime() : null,
                HandledBy = x.PerformedByName,
                Remarks = string.IsNullOrWhiteSpace(x.Remarks) ? "\u2014" : x.Remarks
            }).ToList();

            _loanGrid.DataSource = null;
            _loanGrid.DataSource = rows;
            if (_loanGrid.Columns["CheckedOut"] != null) _loanGrid.Columns["CheckedOut"].HeaderText = "Checked out";
            if (_loanGrid.Columns["HandledBy"] != null) _loanGrid.Columns["HandledBy"].HeaderText = "Handled by";

            _loanGrid.Visible = rows.Count > 0;
            _loanEmpty.Visible = rows.Count == 0;
            UpdateLoanSelectionState();
        }

        private InventoryItem SelectedItem
        {
            get
            {
                var row = _grid.CurrentRow == null ? null : _grid.CurrentRow.DataBoundItem as InventoryRow;
                return row == null ? null : row.Source;
            }
        }

        private EquipmentLoanDto SelectedLoan
        {
            get
            {
                var row = _loanGrid.CurrentRow == null ? null : _loanGrid.CurrentRow.DataBoundItem as LoanRow;
                return row == null ? null : row.Source;
            }
        }

        private void UpdateSelectionState()
        {
            var item = SelectedItem;
            bool has = item != null;
            bool isEquip = has && string.Equals(item.ItemType, "Equipment", StringComparison.OrdinalIgnoreCase);
            if (_btnEditItem != null) _btnEditItem.Enabled = has;
            if (_btnToggleItem != null)
            {
                _btnToggleItem.Enabled = has;
                _btnToggleItem.Text = has && !item.IsActive ? "Restore" : "Deactivate";
            }
            if (_btnMovement != null) _btnMovement.Enabled = has && item.IsActive;
            if (_btnCheckOut != null) _btnCheckOut.Enabled = isEquip && item.IsActive && item.AvailableQuantity > 0;
            if (_btnUseSupply != null) _btnUseSupply.Enabled = has && !isEquip && item.IsActive && item.QuantityInStock > 0;
            if (_btnHistory != null) _btnHistory.Enabled = has;
            _footer.UpdateCounts(_grid.Rows.Count, _controller.Items.Count(x => x.IsActive), has ? 1 : 0);
        }

        private async Task UseSupplyAsync()
        {
            var item = SelectedItem;
            if (item == null) return;
            if (string.Equals(item.ItemType, "Equipment", StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show(FindForm(), "Reusable tools must be checked out through your Manager.", "Use supply", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (item.QuantityInStock <= 0)
            {
                MessageBox.Show(FindForm(), item.ItemName + " is currently out of stock.", "Use supply", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var assignments = await _controller.LoadMyActiveAssignmentsAsync();
            var reqOptions = new List<object> { new { Id = 0, Label = "(None — internal shop use)" } };
            foreach (var a in assignments)
                reqOptions.Add(new { Id = a.ServiceRequestId, Label = a.RequestNumber + " — " + a.CustomerName + " (" + a.DeviceBrand + " " + a.DeviceModel + ")" });

            using (var dlg = new Form
            {
                Text = "Use supply — " + item.ItemName,
                Size = new Size(440, 340),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Theme.CardBg,
                Font = Theme.BodyFont
            })
            {
                var cboReq = new ComboBox
                {
                    DropDownStyle = ComboBoxStyle.DropDownList,
                    Location = new Point(24, 46),
                    Width = 376,
                    DisplayMember = "Label",
                    ValueMember = "Id",
                    DataSource = reqOptions
                };
                Theme.ApplyInput(cboReq);

                var numQty = new NumericUpDown
                {
                    Location = new Point(24, 110),
                    Width = 120,
                    Minimum = 1,
                    Maximum = Math.Max(1, item.QuantityInStock),
                    Value = 1
                };
                var lblStock = new Label
                {
                    Text = "In stock: " + item.QuantityInStock + "  |  Unit price: " + item.UnitPrice.ToString("C2"),
                    Location = new Point(156, 114),
                    AutoSize = true,
                    ForeColor = Theme.TextSecondary,
                    Font = Theme.SmallFont
                };
                var lblCostImpact = new Label
                {
                    Location = new Point(24, 144),
                    Size = new Size(376, 20),
                    ForeColor = Theme.Accent,
                    Font = Theme.SmallBoldFont
                };

                Action updateCostPreview = () =>
                {
                    int reqId = cboReq.SelectedValue is int ? (int)cboReq.SelectedValue : 0;
                    decimal added = item.UnitPrice * numQty.Value;
                    lblCostImpact.Text = reqId > 0 && added > 0m
                        ? "Will add " + added.ToString("C2") + " to the selected service request."
                        : (reqId > 0 ? "Unit price is ₱0.00 (no cost added to service)." : "Internal shop use — not billed to a service request.");
                };
                cboReq.SelectedIndexChanged += (s, e) => updateCostPreview();
                numQty.ValueChanged += (s, e) => updateCostPreview();
                updateCostPreview();

                var txtRemarks = new TextBox { Location = new Point(24, 194), Width = 376 };
                Theme.ApplyInput(txtRemarks);

                var btnOk = new Button { Text = "Log usage", Location = new Point(200, 246), Size = new Size(104, 36) };
                var btnCancel = new Button { Text = "Cancel", Location = new Point(312, 246), Size = new Size(88, 36), DialogResult = DialogResult.Cancel };
                Theme.ApplyPrimaryButton(btnOk);
                Theme.ApplyOutlineButton(btnCancel);

                btnOk.Click += async (s, e) =>
                {
                    int reqId = cboReq.SelectedValue is int ? (int)cboReq.SelectedValue : 0;
                    try
                    {
                        await _controller.RecordMovementAsync(new CreateInventoryTransactionData
                        {
                            InventoryItemId = item.InventoryItemId,
                            PerformedByUserId = CurrentSession.UserId,
                            ServiceRequestId = reqId > 0 ? (int?)reqId : null,
                            TransactionType = "Used",
                            Quantity = (int)numQty.Value,
                            Remarks = string.IsNullOrWhiteSpace(txtRemarks.Text)
                                ? "Used by " + CurrentSession.Username
                                : txtRemarks.Text.Trim()
                        });
                        dlg.DialogResult = DialogResult.OK;
                        dlg.Close();
                    }
                    catch (Exception ex) { MessageBox.Show(dlg, ex.Message, "Use supply", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                };

                dlg.Controls.AddRange(new Control[]
                {
                    new Label { Text = "Service request (adds item price to bill)", Location = new Point(24, 24), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, cboReq,
                    new Label { Text = "Quantity used", Location = new Point(24, 88), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, numQty, lblStock, lblCostImpact,
                    new Label { Text = "Notes / remarks (optional)", Location = new Point(24, 172), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtRemarks,
                    btnOk, btnCancel
                });
                dlg.AcceptButton = btnOk;
                dlg.CancelButton = btnCancel;
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                {
                    int reqId = cboReq.SelectedValue is int ? (int)cboReq.SelectedValue : 0;
                    decimal added = reqId > 0 ? item.UnitPrice * numQty.Value : 0m;
                    string msg = "Logged " + (int)numQty.Value + "x " + item.ItemName + " used.";
                    if (added > 0m) msg += " Added " + added.ToString("C2") + " to service.";
                    ToastNotification.Show(FindForm(), msg);
                    await LoadScreenAsync();
                }
            }
        }

        private void UpdateLoanSelectionState()
        {
            var loan = SelectedLoan;
            bool isBorrowed = loan != null && string.Equals(loan.Status, "Borrowed", StringComparison.OrdinalIgnoreCase);
            _btnReturn.Enabled = isBorrowed;
            _btnIssueReport.Enabled = isBorrowed;
            _loanFooter.UpdateCounts(_loanGrid.Rows.Count, _controller.Loans.Count, loan != null ? 1 : 0);
        }

        private async Task CheckOutToolAsync()
        {
            var item = SelectedItem;
            if (item == null || !string.Equals(item.ItemType, "Equipment", StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show(FindForm(), "Select an Equipment item to check out to an employee.", "Check out tool", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (_controller.Employees.Count == 0)
            {
                MessageBox.Show(FindForm(), "No active employees found to assign this tool to.", "Check out tool", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            using (var dlg = new Form
            {
                Text = "Check out tool — " + item.ItemName,
                Size = new Size(440, 320),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Theme.CardBg,
                Font = Theme.BodyFont
            })
            {
                var cboEmp = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(24, 48), Width = 376 };
                cboEmp.DataSource = _controller.Employees.ToList();
                cboEmp.DisplayMember = "FullName";
                cboEmp.ValueMember = "UserId";
                Theme.ApplyInput(cboEmp);

                var numQty = new NumericUpDown
                {
                    Location = new Point(24, 110),
                    Width = 140,
                    Minimum = 1,
                    Maximum = Math.Max(1, item.AvailableQuantity),
                    Value = 1
                };
                var lblAvail = new Label
                {
                    Text = "Available: " + item.AvailableQuantity + " of " + item.QuantityInStock,
                    Location = new Point(180, 114),
                    AutoSize = true,
                    ForeColor = Theme.TextSecondary,
                    Font = Theme.SmallFont
                };

                var txtRemarks = new TextBox { Location = new Point(24, 172), Width = 376 };
                Theme.ApplyInput(txtRemarks);

                var btnOk = new Button { Text = "Check out", Location = new Point(196, 224), Size = new Size(108, 36) };
                var btnCancel = new Button { Text = "Cancel", Location = new Point(312, 224), Size = new Size(88, 36), DialogResult = DialogResult.Cancel };
                Theme.ApplyPrimaryButton(btnOk);
                Theme.ApplyOutlineButton(btnCancel);

                btnOk.Click += async (s, e) =>
                {
                    var emp = cboEmp.SelectedItem as UserItem;
                    if (emp == null) return;
                    try
                    {
                        await _controller.CheckOutEquipmentAsync(item.InventoryItemId, emp.UserId, (int)numQty.Value, txtRemarks.Text.Trim());
                        dlg.DialogResult = DialogResult.OK;
                        dlg.Close();
                    }
                    catch (Exception ex) { MessageBox.Show(dlg, ex.Message, "Check out tool", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                };

                dlg.Controls.AddRange(new Control[]
                {
                    new Label { Text = "Employee (Technician / Staff)", Location = new Point(24, 26), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, cboEmp,
                    new Label { Text = "Quantity", Location = new Point(24, 88), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, numQty, lblAvail,
                    new Label { Text = "Purpose / remarks (optional)", Location = new Point(24, 150), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtRemarks,
                    btnOk, btnCancel
                });
                dlg.AcceptButton = btnOk;
                dlg.CancelButton = btnCancel;
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                {
                    ToastNotification.Show(FindForm(), item.ItemName + " checked out.");
                    await LoadScreenAsync();
                }
            }
        }

        private async Task CloseSelectedLoanAsync(string status, string remarks = null)
        {
            var loan = SelectedLoan;
            if (loan == null) return;
            try
            {
                await _controller.CloseLoanAsync(loan.EquipmentLoanId, status, remarks);
                ToastNotification.Show(FindForm(), loan.ItemName + " marked " + status.ToLowerInvariant() + ".");
                await LoadScreenAsync();
            }
            catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Employee check-outs", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private async Task ReportLoanProblemAsync()
        {
            var loan = SelectedLoan;
            if (loan == null) return;
            using (var dlg = new Form
            {
                Text = "Report tool issue — " + loan.ItemName,
                Size = new Size(420, 250),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Theme.CardBg,
                Font = Theme.BodyFont
            })
            {
                var cboStatus = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(24, 46), Width = 356 };
                cboStatus.Items.AddRange(new object[] { "Damaged", "Missing" });
                cboStatus.SelectedIndex = 0;
                Theme.ApplyInput(cboStatus);

                var txtNote = new TextBox { Location = new Point(24, 108), Width = 356 };
                Theme.ApplyInput(txtNote);

                var btnSave = new Button { Text = "Save", Location = new Point(188, 158), Size = new Size(96, 36), DialogResult = DialogResult.OK };
                var btnCancel = new Button { Text = "Cancel", Location = new Point(292, 158), Size = new Size(88, 36), DialogResult = DialogResult.Cancel };
                Theme.ApplyDangerOutlineButton(btnSave);
                Theme.ApplyOutlineButton(btnCancel);

                dlg.Controls.AddRange(new Control[]
                {
                    new Label { Text = "Condition", Location = new Point(24, 24), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, cboStatus,
                    new Label { Text = "Notes", Location = new Point(24, 86), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtNote,
                    btnSave, btnCancel
                });
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                    await CloseSelectedLoanAsync(cboStatus.Text, txtNote.Text.Trim());
            }
        }

        private async Task ShowStockHistoryAsync()
        {
            var item = SelectedItem;
            if (item == null) return;
            try
            {
                var tx = await _controller.LoadTransactionsAsync(item.InventoryItemId);
                using (var dlg = new Form
                {
                    Text = "Stock history — " + item.ItemName,
                    Size = new Size(760, 460),
                    StartPosition = FormStartPosition.CenterParent,
                    BackColor = Theme.PageBg,
                    Font = Theme.BodyFont
                })
                {
                    var g = new StyledGrid();
                    g.DataSource = tx.Select(x => new
                    {
                        Type = x.TransactionType,
                        x.Quantity,
                        PerformedBy = x.PerformedBy,
                        Date = x.TransactionDate,
                        x.Remarks
                    }).ToList();
                    var card = new SurfaceCard();
                    card.Controls.Add(g);
                    dlg.Padding = new Padding(Theme.Space4);
                    dlg.Controls.Add(card);
                    dlg.ShowDialog(FindForm());
                }
            }
            catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Stock history", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private async Task AddItemAsync()
        {
            using (var dlg = new InventoryItemEditorForm())
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                try { await _controller.AddItemAsync(dlg.Data); await LoadScreenAsync(); }
                catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Inventory", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }

        private async Task EditItemAsync()
        {
            var item = SelectedItem;
            if (item == null || _isTech) return;
            using (var dlg = new InventoryItemEditorForm(item))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                try
                {
                    await _controller.UpdateItemAsync(item.InventoryItemId, dlg.Data);
                    ToastNotification.Show(FindForm(), "Inventory item updated.");
                    await LoadScreenAsync();
                }
                catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Edit item", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }

        private async Task ToggleItemActiveAsync()
        {
            var item = SelectedItem;
            if (item == null || _isTech) return;
            bool deactivating = item.IsActive;
            if (!ConfirmDialog.Show(
                FindForm(),
                deactivating ? "Deactivate inventory item" : "Restore inventory item",
                deactivating
                    ? "Deactivate '" + item.ItemName + "'? It will be removed from active inventory while keeping past logs intact."
                    : "Restore '" + item.ItemName + "' back to active inventory?",
                deactivating ? "Deactivate" : "Restore",
                deactivating))
                return;

            try
            {
                await _controller.UpdateItemAsync(item.InventoryItemId, new CreateInventoryItemData
                {
                    ItemName = item.ItemName,
                    ItemType = item.ItemType,
                    Category = item.Category,
                    Description = item.Description,
                    SKU = item.SKU,
                    QuantityInStock = item.QuantityInStock,
                    ReorderLevel = item.ReorderLevel,
                    UnitPrice = item.UnitPrice,
                    IsActive = !item.IsActive
                });
                ToastNotification.Show(FindForm(), deactivating ? "Item deactivated (moved to Inactive)." : "Item restored.");
                await LoadScreenAsync();
            }
            catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Inventory", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private async Task RecordMovementAsync()
        {
            var item = SelectedItem;
            if (item == null) return;
            var users = new List<UserItem> { new UserItem { UserId = CurrentSession.UserId, FullName = CurrentSession.Username } };
            using (var dlg = new InventoryMovementForm(item, users))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                try { await _controller.RecordMovementAsync(dlg.Data); await LoadScreenAsync(); }
                catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Inventory", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }

        public override void OnShortcutSearch() { _filterBar.FocusSearch(); }
        public override void OnShortcutPrimary() { if (_isTech) _ = UseSupplyAsync(); else _ = AddItemAsync(); }
    }

}
