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
    public sealed class PaymentsView : ScreenBase
    {
        private sealed class PaymentRow
        {
            [Browsable(false)] public PaymentItem Source { get; set; }
            [Browsable(false)] public int ServiceRequestId { get; set; }
            public string PaymentNo { get; set; }
            public string RequestNo { get; set; }
            public string Customer { get; set; }
            public decimal AmountDue { get; set; }
            public decimal AmountPaid { get; set; }
            public string Method { get; set; }
            public string Status { get; set; }
            public DateTime? Date { get; set; }
        }

        private readonly bool _readOnly;
        private readonly PaymentsController _controller = new PaymentsController();
        private readonly PageHeader _header;
        private readonly StatCardTile _statPaidToday;
        private readonly StatCardTile _statUnpaid;
        private readonly StatCardTile _statPartial;
        private readonly FilterBar _filterBar;
        private readonly StyledGrid _grid = new StyledGrid();
        private readonly EmptyState _empty;
        private readonly ListFooter _footer = new ListFooter();
        private readonly Button _btnPrintReceipt;
        private readonly Button _btnVoid;

        public PaymentsView(UserRole role = UserRole.Staff)
        {
            _readOnly = role == UserRole.Manager;
            _header = new PageHeader(
                "Manage payments",
                _readOnly ? "Read-only view of branch payment transactions." : "Click any Unpaid row to record a full payment, or select a Paid row to void.",
                _readOnly ? null : "+ Record payment",
                _readOnly ? (EventHandler)null : (async (s, e) => await RecordPaymentDialogAsync()));
            if (!_readOnly)
                _btnVoid = _header.AddSecondaryAction("Void payment", async (s, e) => await VoidPaymentAsync());

            var stats = new StatCardRow();
            _statPaidToday = stats.AddCard("Paid today", "\u20B10.00", Theme.Success);
            _statUnpaid = stats.AddCard("Unpaid", "\u20B10.00", Theme.Danger);
            _statPartial = stats.AddCard("Paid transactions", "0", Theme.Accent);

            _filterBar = new FilterBar(
                "Search request #, customer, method, reference...",
                new[] { "All", "Paid", "Voided", "Unpaid" });
            _filterBar.SearchChanged += (s, e) => BindFiltered();
            _filterBar.StatusFilterChanged += (s, e) => BindFiltered();
            _statPaidToday.SetClickAction((s, e) => _filterBar.SelectChip("Paid", true));
            _statUnpaid.SetClickAction((s, e) => _filterBar.SelectChip("Unpaid", true));
            _statPartial.SetClickAction((s, e) => _filterBar.SelectChip("Paid", true));

            _empty = new EmptyState(
                "\u2696",
                "No payment records yet",
                _readOnly ? "No payments recorded yet." : "Record a payment when a repair is ready for pickup or completed.",
                _readOnly ? null : "Record payment",
                _readOnly ? (EventHandler)null : (async (s, e) => await RecordPaymentDialogAsync()));
            _empty.Visible = false;

            _grid.SelectionChanged += (s, e) => UpdateSelectionState();
            _grid.CellClick += async (s, e) =>
            {
                if (_readOnly || e.RowIndex < 0) return;
                var row = _grid.Rows[e.RowIndex].DataBoundItem as PaymentRow;
                if (row != null && row.ServiceRequestId > 0 &&
                    string.Equals(row.Status, "Unpaid", StringComparison.OrdinalIgnoreCase))
                {
                    await RecordPaymentDialogAsync(row.ServiceRequestId, row.Customer);
                }
            };

            var card = new SurfaceCard();
            card.Controls.Add(_empty);
            card.Controls.Add(_grid);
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
                await _controller.LoadAsync();
                decimal paidToday = _controller.Payments
                    .Where(x => string.Equals(x.PaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase) && x.PaymentDate.HasValue && x.PaymentDate.Value.ToLocalTime().Date == DateTime.Today)
                    .Sum(x => x.Amount);
                decimal unpaidTotal = _controller.UnpaidRequests.Sum(x => x.BalanceDue);
                int paidCount = _controller.Payments.Count(x => string.Equals(x.PaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase));

                _statPaidToday.ValueText = Theme.FormatCompactCurrency(paidToday);
                _statUnpaid.ValueText = Theme.FormatCompactCurrency(unpaidTotal);
                _statPartial.ValueText = paidCount.ToString();
                BindFiltered();
            }
            catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Payments", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void BindFiltered()
        {
            var paidByReq = _controller.Payments
                .Where(p => string.Equals(p.PaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase))
                .GroupBy(p => p.ServiceRequestId)
                .ToDictionary(g => g.Key, g => g.Sum(p => p.Amount));

            var unpaidMap = _controller.UnpaidRequests
                .GroupBy(u => u.ServiceRequestId)
                .ToDictionary(g => g.Key, g => g.First());

            var allRows = new List<PaymentRow>();

            // 1. Recorded payment transactions (compute true cumulative balance & Paid/Partial status)
            foreach (var x in _controller.Payments)
            {
                decimal totalPaidForReq = paidByReq.ContainsKey(x.ServiceRequestId) ? paidByReq[x.ServiceRequestId] : 0m;
                PaymentRequestItem unpaidInfo;
                unpaidMap.TryGetValue(x.ServiceRequestId, out unpaidInfo);

                decimal due = x.AmountDue > 0m ? x.AmountDue : (unpaidInfo != null ? unpaidInfo.TotalCost : x.Amount);
                decimal balance = Math.Max(0m, due - totalPaidForReq);
                bool isVoided = string.Equals(x.PaymentStatus, "Voided", StringComparison.OrdinalIgnoreCase);
                string computedStatus = isVoided
                    ? "Voided"
                    : (totalPaidForReq > 0m ? "Paid" : "Unpaid");

                string customerName = !string.IsNullOrWhiteSpace(x.CustomerName)
                    ? x.CustomerName
                    : (unpaidInfo != null && !string.IsNullOrWhiteSpace(unpaidInfo.CustomerName) ? unpaidInfo.CustomerName : "Customer");

                allRows.Add(new PaymentRow
                {
                    Source = x,
                    ServiceRequestId = x.ServiceRequestId,
                    PaymentNo = "PAY-" + x.PaymentId.ToString("D5"),
                    RequestNo = x.RequestNumber,
                    Customer = customerName,
                    AmountDue = due,
                    AmountPaid = x.Amount,
                    Method = x.PaymentMethod,
                    Status = computedStatus,
                    Date = x.PaymentDate
                });
            }

            // 2. Unpaid completed/ready requests with no payments yet
            foreach (var u in _controller.UnpaidRequests.Where(u => u.PaidAmount <= 0m && u.BalanceDue > 0m))
            {
                allRows.Add(new PaymentRow
                {
                    Source = null,
                    ServiceRequestId = u.ServiceRequestId,
                    PaymentNo = "\u2014",
                    RequestNo = u.RequestNumber,
                    Customer = string.IsNullOrWhiteSpace(u.CustomerName) ? "Customer" : u.CustomerName,
                    AmountDue = u.TotalCost,
                    AmountPaid = 0m,
                    Method = "\u2014",
                    Status = "Unpaid",
                    Date = null
                });
            }

            IEnumerable<PaymentRow> q = allRows;
            var statusChip = _filterBar.SelectedStatus;
            if (!string.IsNullOrWhiteSpace(statusChip) && !string.Equals(statusChip, "All", StringComparison.OrdinalIgnoreCase))
                q = q.Where(r => string.Equals(r.Status, statusChip, StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrWhiteSpace(_filterBar.SearchQuery))
            {
                var t = _filterBar.SearchQuery.Trim();
                q = q.Where(r =>
                    (!string.IsNullOrEmpty(r.PaymentNo) && r.PaymentNo.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(r.RequestNo) && r.RequestNo.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(r.Customer) && r.Customer.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(r.Method) && r.Method.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(r.Status) && r.Status.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0));
            }

            var rows = q
                .OrderBy(r => string.Equals(r.Status, "Unpaid", StringComparison.OrdinalIgnoreCase) ? 0
                    : string.Equals(r.Status, "Partial", StringComparison.OrdinalIgnoreCase) ? 1
                    : string.Equals(r.Status, "Paid", StringComparison.OrdinalIgnoreCase) ? 2 : 3)
                .ToList();
            _grid.DataSource = null;
            _grid.DataSource = rows;
            if (_grid.Columns["PaymentNo"] != null) _grid.Columns["PaymentNo"].HeaderText = "Payment #";
            if (_grid.Columns["RequestNo"] != null) _grid.Columns["RequestNo"].HeaderText = "Request #";
            if (_grid.Columns["AmountDue"] != null) _grid.Columns["AmountDue"].HeaderText = "Amount due";
            if (_grid.Columns["AmountPaid"] != null) _grid.Columns["AmountPaid"].HeaderText = "Amount received";

            bool hasRows = rows.Count > 0;
            _grid.Visible = hasRows;
            _empty.Visible = !hasRows;
            UpdateSelectionState();
        }

        private PaymentItem SelectedPayment
        {
            get
            {
                var row = _grid.CurrentRow == null ? null : _grid.CurrentRow.DataBoundItem as PaymentRow;
                return row == null ? null : row.Source;
            }
        }

        private void UpdateSelectionState()
        {
            var sel = SelectedPayment;
            bool has = sel != null;
            if (_btnPrintReceipt != null) _btnPrintReceipt.Enabled = has;
            if (_btnVoid != null) _btnVoid.Enabled = has && string.Equals(sel.PaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase);
            _footer.UpdateCounts(_grid.Rows.Count, _controller.Payments.Count, has ? 1 : 0);
        }

        private async Task VoidPaymentAsync()
        {
            var payment = SelectedPayment;
            if (payment == null || _readOnly) return;
            if (!string.Equals(payment.PaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show(FindForm(), "Only Paid payments can be voided.", "Void payment", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            using (var dlg = new Form
            {
                Text = "Void payment — PAY-" + payment.PaymentId.ToString("D5"),
                Size = new Size(440, 290),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Theme.CardBg,
                Font = Theme.BodyFont
            })
            {
                var cboReason = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(24, 44), Width = 376 };
                cboReason.Items.AddRange(new object[]
                {
                    "Wrong amount entered",
                    "Duplicate payment",
                    "Customer refund",
                    "Wrong payment method",
                    "Other (specify below)"
                });
                cboReason.SelectedIndex = 0;
                Theme.ApplyInput(cboReason);

                var txtReason = new TextBox { Location = new Point(24, 106), Size = new Size(376, 72), Multiline = true, Text = cboReason.Text };
                Theme.ApplyInput(txtReason);
                cboReason.SelectedIndexChanged += (s, e) =>
                {
                    if (!cboReason.Text.StartsWith("Other", StringComparison.OrdinalIgnoreCase))
                        txtReason.Text = cboReason.Text;
                    else
                        txtReason.Clear();
                };

                var btnVoid = new Button { Text = "Void payment", Location = new Point(196, 198), Size = new Size(110, 36) };
                var btnCancel = new Button { Text = "Cancel", Location = new Point(314, 198), Size = new Size(86, 36), DialogResult = DialogResult.Cancel };
                Theme.ApplyPrimaryButton(btnVoid);
                Theme.ApplyOutlineButton(btnCancel);

                btnVoid.Click += async (s, e) =>
                {
                    if (string.IsNullOrWhiteSpace(txtReason.Text))
                    {
                        MessageBox.Show(dlg, "A reason is required to void a payment.", "Reason required", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        txtReason.Focus();
                        return;
                    }
                    btnVoid.Enabled = false;
                    try
                    {
                        await _controller.VoidPaymentAsync(payment.PaymentId, txtReason.Text.Trim());
                        dlg.DialogResult = DialogResult.OK;
                        dlg.Close();
                    }
                    catch (Exception ex)
                    {
                        btnVoid.Enabled = true;
                        MessageBox.Show(dlg, ex.Message, "Void payment", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                };

                dlg.Controls.AddRange(new Control[]
                {
                    new Label { Text = "Void reason category", Location = new Point(24, 20), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont },
                    cboReason,
                    new Label { Text = "Reason details (required)", Location = new Point(24, 82), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont },
                    txtReason,
                    btnVoid, btnCancel
                });
                dlg.AcceptButton = btnVoid;
                dlg.CancelButton = btnCancel;
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                {
                    ToastNotification.Show(FindForm(), "Payment voided and balance restored.");
                    await LoadScreenAsync();
                }
            }
        }

        private async Task RecordPaymentDialogAsync(int? preselectRequestId = null, string filterCustomerName = null)
        {
            if (_readOnly) return;
            if (_controller.UnpaidRequests.Count == 0)
            {
                MessageBox.Show(FindForm(), "There are no active repairs with an unpaid balance.", "Payments", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var requestsForDialog = _controller.UnpaidRequests;
            if (!string.IsNullOrWhiteSpace(filterCustomerName))
            {
                var customerReqs = _controller.UnpaidRequests
                    .Where(r => string.Equals((r.CustomerName ?? "").Trim(), filterCustomerName.Trim(), StringComparison.OrdinalIgnoreCase))
                    .ToList();
                if (customerReqs.Count > 0)
                    requestsForDialog = customerReqs;
            }

            using (var dlg = new Form
            {
                Text = string.IsNullOrWhiteSpace(filterCustomerName) ? "Record payment" : ("Record payment — " + filterCustomerName),
                Size = new Size(450, 455),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Theme.CardBg,
                Font = Theme.BodyFont
            })
            {
                var cboReq = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(24, 44), Width = 386 };
                cboReq.DisplayMember = "DisplayName";
                cboReq.ValueMember = "ServiceRequestId";
                cboReq.DataSource = requestsForDialog;
                if (preselectRequestId.HasValue && requestsForDialog.Any(r => r.ServiceRequestId == preselectRequestId.Value))
                    cboReq.SelectedValue = preselectRequestId.Value;
                Theme.ApplyInput(cboReq);

                var infoCard = new Panel
                {
                    Location = new Point(24, 82),
                    Size = new Size(386, 56),
                    BackColor = Color.FromArgb(238, 244, 255),
                    Padding = new Padding(10, 6, 10, 6)
                };
                var lblCustomerTier = new Label { Location = new Point(10, 7), Size = new Size(366, 20), ForeColor = Theme.Accent, Font = Theme.SmallBoldFont };
                var lblSummary = new Label { Location = new Point(10, 29), Size = new Size(366, 20), ForeColor = Theme.TextPrimary, Font = Theme.SmallFont };
                infoCard.Controls.Add(lblCustomerTier);
                infoCard.Controls.Add(lblSummary);

                var txtDue = new TextBox { Location = new Point(24, 174), Width = 182, ReadOnly = true };
                Theme.ApplyInput(txtDue);

                var cboMethod = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(222, 174), Width = 188 };
                cboMethod.Items.AddRange(new object[] { "Cash", "Card", "E-Wallet", "Bank Transfer" });
                cboMethod.SelectedIndex = 0;
                Theme.ApplyInput(cboMethod);

                // Row 3: Cash tendered + Change (shown for Cash) OR Reference # (shown for non-Cash)
                var lblTendered = new Label { Text = "Cash tendered", Location = new Point(24, 214), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont };
                var txtTendered = new TextBox { Location = new Point(24, 236), Width = 182 };
                Theme.ApplyInput(txtTendered);
                var lblChange = new Label { Text = "Change: \u20B10.00", Location = new Point(222, 240), Size = new Size(188, 24), ForeColor = Theme.Success, Font = Theme.SmallBoldFont };

                var lblRef = new Label { Text = "Reference # (optional)", Location = new Point(24, 214), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont, Visible = false };
                var txtRef = new TextBox { Location = new Point(24, 236), Width = 386, Visible = false };
                Theme.ApplyInput(txtRef);

                var promoOptions = new List<PromotionItem> { new PromotionItem { PromotionId = 0, PromoName = "No promotion" } };
                if (_controller.ActivePromotions != null) promoOptions.AddRange(_controller.ActivePromotions);
                var cboPromo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(24, 300), Width = 386 };
                cboPromo.DisplayMember = "DropdownLabel";
                cboPromo.ValueMember = "PromotionId";
                cboPromo.DataSource = promoOptions;
                Theme.ApplyInput(cboPromo);

                decimal currentNetDue = 0m;
                decimal computedChange = 0m;
                Func<decimal> getPayAmount = () =>
                {
                    decimal val;
                    return decimal.TryParse(txtDue.Text.Trim(), NumberStyles.Number, CultureInfo.CurrentCulture, out val) ? val : 0m;
                };
                Action updateChange = () =>
                {
                    var req = cboReq.SelectedItem as PaymentRequestItem;
                    bool isCash = string.Equals(cboMethod.Text, "Cash", StringComparison.OrdinalIgnoreCase);
                    lblTendered.Visible = isCash;
                    txtTendered.Visible = isCash;
                    lblChange.Visible = isCash;
                    lblRef.Visible = !isCash;
                    txtRef.Visible = !isCash;
                    if (!isCash || req == null) { computedChange = 0m; return; }

                    decimal payAmt = getPayAmount();
                    decimal tendered;
                    if (decimal.TryParse(txtTendered.Text.Trim(), NumberStyles.Number, CultureInfo.CurrentCulture, out tendered))
                    {
                        computedChange = tendered - payAmt;
                        lblChange.ForeColor = computedChange >= 0m ? Theme.Success : Theme.Danger;
                        lblChange.Text = (computedChange >= 0m ? "Change: " : "Short by: ") + Math.Abs(computedChange).ToString("C2", CultureInfo.CurrentCulture);
                    }
                    else
                    {
                        computedChange = -1m;
                        lblChange.ForeColor = Theme.TextSecondary;
                        lblChange.Text = "Enter cash amount";
                    }
                };

                EventHandler sync = (s, e) =>
                {
                    var req = cboReq.SelectedItem as PaymentRequestItem;
                    if (req == null) return;
                    var promo = cboPromo.SelectedItem as PromotionItem;
                    var loyalty = _controller.LoyaltyAccounts.FirstOrDefault(x =>
                        !string.IsNullOrWhiteSpace(x.CustomerName) &&
                        string.Equals(x.CustomerName.Trim(), (req.CustomerName ?? "").Trim(), StringComparison.OrdinalIgnoreCase));

                    string tierName = loyalty == null || string.IsNullOrWhiteSpace(loyalty.MembershipLevel) ? "Bronze" : loyalty.MembershipLevel;
                    decimal tierPct = req.PaidAmount > 0m ? 0m
                        : (string.Equals(tierName, "Platinum", StringComparison.OrdinalIgnoreCase) ? 15m
                        : (string.Equals(tierName, "Gold", StringComparison.OrdinalIgnoreCase) ? 10m
                        : (string.Equals(tierName, "Silver", StringComparison.OrdinalIgnoreCase) ? 5m : 0m)));

                    decimal tierDiscount = 0m;
                    if (tierPct > 0m)
                    {
                        tierDiscount = Math.Round(req.BalanceDue * (tierPct / 100m), 2, MidpointRounding.AwayFromZero);
                        if (tierDiscount >= req.BalanceDue) tierDiscount = Math.Max(0m, req.BalanceDue - 0.01m);
                    }
                    decimal afterTier = Math.Max(0.01m, req.BalanceDue - tierDiscount);

                    decimal promoDiscount = 0m;
                    if (promo != null && promo.PromotionId > 0)
                    {
                        promoDiscount = Math.Round(afterTier * (promo.DiscountValue / 100m), 2, MidpointRounding.AwayFromZero);
                        if (promoDiscount >= afterTier) promoDiscount = Math.Max(0m, afterTier - 0.01m);
                    }

                    currentNetDue = Math.Round(Math.Max(0.01m, afterTier - promoDiscount), 2, MidpointRounding.AwayFromZero);
                    txtDue.Text = currentNetDue.ToString("0.00", CultureInfo.CurrentCulture);
                    txtTendered.Text = currentNetDue.ToString("0.00", CultureInfo.CurrentCulture);

                    string tierBadge = loyalty == null
                        ? "Standard (not enrolled)"
                        : (tierPct > 0m ? string.Format("{0} ({1:0}% auto-off)", tierName, tierPct) : tierName);
                    lblCustomerTier.Text = req.CustomerName + "  \u2022  " + tierBadge;

                    decimal totalDisc = tierDiscount + promoDiscount;
                    lblSummary.Text = totalDisc > 0m
                        ? string.Format("Original: {0}  |  Discount: -{1}  |  Due: {2}", req.BalanceDue.ToString("C2"), totalDisc.ToString("C2"), currentNetDue.ToString("C2"))
                        : string.Format("Total: {0}  |  Balance due: {1}", req.TotalCost.ToString("C2"), currentNetDue.ToString("C2"));
                    updateChange();
                };
                cboReq.SelectedIndexChanged += sync;
                cboPromo.SelectedIndexChanged += sync;
                cboMethod.SelectedIndexChanged += (s, e) => updateChange();
                txtDue.TextChanged += (s, e) => updateChange();
                txtTendered.TextChanged += (s, e) => updateChange();
                sync(null, EventArgs.Empty);

                var btnSave = new Button { Text = "Save payment", Location = new Point(194, 356), Size = new Size(120, 36) };
                var btnCancel = new Button { Text = "Cancel", Location = new Point(322, 356), Size = new Size(88, 36), DialogResult = DialogResult.Cancel };
                Theme.ApplyPrimaryButton(btnSave);
                Theme.ApplyOutlineButton(btnCancel);

                btnSave.Click += async (s, e) =>
                {
                    var req = cboReq.SelectedItem as PaymentRequestItem;
                    if (req == null) return;
                    var promo = cboPromo.SelectedItem as PromotionItem;

                    decimal payAmount;
                    string payErr;
                    if (!Theme.ValidateMoney(txtDue.Text, out payAmount, out payErr) || payAmount <= 0m)
                    {
                        MessageBox.Show(dlg, "Enter a valid payment amount greater than 0.", "Invalid amount", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    if (payAmount > currentNetDue + 0.01m)
                    {
                        MessageBox.Show(dlg, "Payment amount cannot exceed the remaining balance (" + currentNetDue.ToString("C2") + ").", "Amount too high", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }

                    bool isCash = string.Equals(cboMethod.Text, "Cash", StringComparison.OrdinalIgnoreCase);
                    if (isCash)
                    {
                        decimal tendered;
                        string err;
                        if (!Theme.ValidateMoney(txtTendered.Text, out tendered, out err))
                        {
                            MessageBox.Show(dlg, err, "Invalid cash amount", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            return;
                        }
                        if (tendered < payAmount)
                        {
                            MessageBox.Show(dlg, "Cash tendered must be at least the payment amount (" + payAmount.ToString("C2") + ").", "Insufficient cash", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            return;
                        }
                        computedChange = tendered - payAmount;
                    }

                    try
                    {
                        await _controller.RecordPaymentAsync(new CreatePaymentItem
                        {
                            ServiceRequestId = req.ServiceRequestId,
                            RecordedByUserId = CurrentSession.UserId,
                            Amount = Math.Min(payAmount, currentNetDue),
                            PaymentMethod = cboMethod.Text,
                            PaymentStatus = "Paid",
                            ReferenceNumber = isCash ? null : txtRef.Text.Trim(),
                            PromotionId = promo != null && promo.PromotionId > 0 ? (int?)promo.PromotionId : null
                        });
                        dlg.DialogResult = DialogResult.OK;
                        dlg.Close();
                    }
                    catch (Exception ex) { MessageBox.Show(dlg, ex.Message, "Payments", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                };

                dlg.Controls.AddRange(new Control[]
                {
                    new Label { Text = "Repair request", Location = new Point(24, 22), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, cboReq,
                    infoCard,
                    new Label { Text = "Amount to pay (or partial)", Location = new Point(24, 152), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtDue,
                    new Label { Text = "Method", Location = new Point(222, 152), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, cboMethod,
                    lblTendered, txtTendered, lblChange,
                    lblRef, txtRef,
                    new Label { Text = "Promotion (optional)", Location = new Point(24, 278), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, cboPromo,
                    btnSave, btnCancel
                });
                dlg.AcceptButton = btnSave;
                dlg.CancelButton = btnCancel;
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                {
                    string changeMsg = computedChange > 0m ? "  Change: " + computedChange.ToString("C2", CultureInfo.CurrentCulture) : "";
                    ToastNotification.Show(FindForm(), "Payment recorded & loyalty points awarded." + changeMsg);
                    await LoadScreenAsync();
                }
            }
        }

        private void ShowReceipt(bool printDirectly)
        {
            var payment = SelectedPayment;
            if (payment == null) return;
            using (var doc = new PrintDocument())
            {
                doc.DocumentName = "Receipt - " + payment.RequestNumber;
                doc.PrintPage += (s, e) =>
                {
                    float y = 40;
                    decimal due = payment.AmountDue > 0 ? payment.AmountDue : payment.Amount;
                    decimal bal = Math.Max(0m, due - payment.Amount);
                    using (var h1 = Theme.Font(15F, FontStyle.Bold))
                    using (var body = Theme.Font(10F))
                    using (var bold = Theme.Font(10F, FontStyle.Bold))
                    {
                        e.Graphics.DrawString("PC SERVICES SYSTEM — OFFICIAL RECEIPT", h1, Brushes.Black, 40, y); y += 34;
                        if (!string.IsNullOrWhiteSpace(payment.BranchName)) { e.Graphics.DrawString("Branch: " + payment.BranchName, body, Brushes.DimGray, 40, y); y += 20; }
                        e.Graphics.DrawLine(Pens.Gray, 40, y, 540, y); y += 16;
                        e.Graphics.DrawString("Receipt #: PAY-" + payment.PaymentId.ToString("D5"), bold, Brushes.Black, 40, y); y += 22;
                        e.Graphics.DrawString("Request #: " + payment.RequestNumber, body, Brushes.Black, 40, y); y += 22;
                        e.Graphics.DrawString("Customer: " + (string.IsNullOrWhiteSpace(payment.CustomerName) ? "\u2014" : payment.CustomerName), body, Brushes.Black, 40, y); y += 22;
                        e.Graphics.DrawString("Amount Due: " + due.ToString("C2", CultureInfo.CurrentCulture), body, Brushes.Black, 40, y); y += 22;
                        e.Graphics.DrawString("Amount Paid: " + payment.Amount.ToString("C2", CultureInfo.CurrentCulture), bold, Brushes.Black, 40, y); y += 22;
                        e.Graphics.DrawString("Remaining Balance: " + bal.ToString("C2", CultureInfo.CurrentCulture), body, Brushes.Black, 40, y); y += 22;
                        e.Graphics.DrawString("Method: " + payment.PaymentMethod + (string.IsNullOrWhiteSpace(payment.ReferenceNumber) ? "" : "  (Ref: " + payment.ReferenceNumber + ")"), body, Brushes.Black, 40, y); y += 22;
                        e.Graphics.DrawString("Date: " + (payment.PaymentDate.HasValue ? payment.PaymentDate.Value.ToLocalTime().ToString("MMM d, yyyy h:mm tt") : DateTime.Now.ToString("MMM d, yyyy")), body, Brushes.Black, 40, y); y += 22;
                        e.Graphics.DrawString("Cashier: " + CurrentSession.Username, body, Brushes.Black, 40, y); y += 30;
                        e.Graphics.DrawLine(Pens.Gray, 40, y, 540, y); y += 12;
                        e.Graphics.DrawString("Thank you for choosing PC Services System.", body, Brushes.DimGray, 40, y);
                    }
                };
                if (printDirectly)
                {
                    using (var pd = new PrintDialog { Document = doc })
                        if (pd.ShowDialog(FindForm()) == DialogResult.OK) doc.Print();
                }
                else
                {
                    using (var preview = new PrintPreviewDialog { Document = doc, Width = 780, Height = 560 })
                        preview.ShowDialog(FindForm());
                }
            }
        }

        public override void OnShortcutSearch() { _filterBar.FocusSearch(); }
        public override void OnShortcutPrimary() { if (!_readOnly) _ = RecordPaymentDialogAsync(); }
        public override void OnShortcutDetails() { ShowReceipt(false); }
    }

}
