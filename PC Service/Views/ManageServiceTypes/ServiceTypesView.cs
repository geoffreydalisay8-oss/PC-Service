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
    public sealed class ServiceTypesView : ScreenBase
    {
        private readonly ServiceTypesController _controller = new ServiceTypesController();
        private readonly TabControl _tabs = new TabControl { Dock = DockStyle.Fill, Font = Theme.BodyFont };
        private readonly StatCardTile _statTotal;
        private readonly StatCardTile _statActive;
        private readonly StatCardTile _statDevices;
        private readonly FilterBar _filterBar;
        private readonly StyledGrid _grid = new StyledGrid();
        private readonly EmptyState _empty;
        private readonly ListFooter _footer = new ListFooter();
        private readonly Button _btnEdit;
        private readonly Button _btnToggle;

        // Tab 2: Device types
        private readonly FilterBar _devFilterBar;
        private readonly StyledGrid _devGrid = new StyledGrid();
        private readonly EmptyState _devEmpty;
        private readonly ListFooter _devFooter = new ListFooter();
        private readonly Button _btnAddDev;
        private readonly Button _btnEditDev;
        private readonly Button _btnToggleDev;

        public ServiceTypesView()
        {
            var header = new PageHeader(
                "Service & device types",
                "Maintain the service catalogue, standard repair fees, and supported device types.",
                "+ Add service",
                async (s, e) => await AddAsync());
            header.AddSecondaryAction("+ Add device type", (s, e) => AddOrEditDeviceType(null));
            _btnEdit = header.AddSecondaryAction("Edit selected", async (s, e) => await EditAsync());
            _btnToggle = header.AddSecondaryAction("Toggle active", async (s, e) => await ToggleActiveAsync());

            var stats = new StatCardRow();
            _statTotal = stats.AddCard("Total services", "0", Theme.Accent);
            _statActive = stats.AddCard("Active services", "0", Theme.Success);
            _statDevices = stats.AddCard("Device types", "0", Theme.PillProgressFg);

            // ---- Tab 1: Service types ----
            _filterBar = new FilterBar("Search service name, device type, description...", new[] { "All", "Active", "Inactive" });
            _filterBar.SearchChanged += (s, e) => BindFiltered();
            _filterBar.StatusFilterChanged += (s, e) => BindFiltered();
            _statTotal.SetClickAction((s, e) => { _tabs.SelectedIndex = 0; _filterBar.SelectChip("All", true); });
            _statActive.SetClickAction((s, e) => { _tabs.SelectedIndex = 0; _filterBar.SelectChip("Active", true); });
            _statDevices.SetClickAction((s, e) => { _tabs.SelectedIndex = 1; });

            _empty = new EmptyState("\u2692", "No service types configured", "Add a repair service type to standardize pricing.", "Add service", async (s, e) => await AddAsync());
            _empty.Visible = false;

            _grid.SelectionChanged += (s, e) => UpdateSelectionState();
            _grid.CellDoubleClick += async (s, e) => { if (e.RowIndex >= 0) await EditAsync(); };

            var card = new SurfaceCard();
            card.Controls.Add(_empty);
            card.Controls.Add(_grid);
            card.Controls.Add(_footer);

            var tabServices = new TabPage("Service types") { BackColor = Theme.PageBg, Padding = new Padding(Theme.Space2) };
            tabServices.Controls.Add(card);
            tabServices.Controls.Add(_filterBar);

            // ---- Tab 2: Device types ----
            _devFilterBar = new FilterBar("Search device type name or description...", new[] { "All", "Active", "Inactive" });
            _devFilterBar.SearchChanged += (s, e) => BindDeviceTypes();
            _devFilterBar.StatusFilterChanged += (s, e) => BindDeviceTypes();

            var devBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 46,
                BackColor = Theme.PageBg,
                Padding = new Padding(0, Theme.Space1, 0, Theme.Space1)
            };
            _btnAddDev = new Button { Text = "+ Add device type", AutoSize = true, Height = 34 };
            _btnEditDev = new Button { Text = "Edit device type", AutoSize = true, Height = 34 };
            _btnToggleDev = new Button { Text = "Toggle active", AutoSize = true, Height = 34 };
            Theme.ApplyPrimaryButton(_btnAddDev);
            Theme.ApplyOutlineButton(_btnEditDev);
            Theme.ApplyOutlineButton(_btnToggleDev);
            _btnAddDev.Click += (s, e) => AddOrEditDeviceType(null);
            _btnEditDev.Click += (s, e) => { if (SelectedDeviceType != null) AddOrEditDeviceType(SelectedDeviceType); };
            _btnToggleDev.Click += (s, e) =>
            {
                var dt = SelectedDeviceType;
                if (dt == null) return;
                DeviceTypeStore.ToggleActive(dt.Id);
                BindDeviceTypes();
                ToastNotification.Show(FindForm(), dt.Name + " status updated.");
            };
            devBar.Controls.Add(_btnAddDev);
            devBar.Controls.Add(_btnEditDev);
            devBar.Controls.Add(_btnToggleDev);

            _devEmpty = new EmptyState("\u25A3", "No device types configured", "Add a device type (e.g., Laptop, Desktop, Gaming PC) for intake and service pricing.", "Add device type", (s, e) => AddOrEditDeviceType(null));
            _devEmpty.Visible = false;
            _devGrid.SelectionChanged += (s, e) => UpdateDeviceSelectionState();
            _devGrid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0 && SelectedDeviceType != null) AddOrEditDeviceType(SelectedDeviceType); };

            var devCard = new SurfaceCard();
            devCard.Controls.Add(_devEmpty);
            devCard.Controls.Add(_devGrid);
            devCard.Controls.Add(_devFooter);

            var tabDevices = new TabPage("Device types") { BackColor = Theme.PageBg, Padding = new Padding(Theme.Space2) };
            tabDevices.Controls.Add(devCard);
            tabDevices.Controls.Add(devBar);
            tabDevices.Controls.Add(_devFilterBar);

            _tabs.TabPages.Add(tabServices);
            _tabs.TabPages.Add(tabDevices);

            Controls.Add(_tabs);
            Controls.Add(stats);
            Controls.Add(header);

            UpdateSelectionState();
            BindDeviceTypes();
            Disposed += (s, e) => _controller.Dispose();
        }

        public override async Task LoadScreenAsync()
        {
            try
            {
                var items = await _controller.LoadAsync();
                _statTotal.ValueText = items.Count.ToString();
                _statActive.ValueText = items.Count(x => x.IsActive).ToString();
                BindFiltered();
                BindDeviceTypes();
            }
            catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Service types", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private DeviceTypeRecord SelectedDeviceType
        {
            get
            {
                if (_devGrid.CurrentRow == null || _devGrid.CurrentRow.DataBoundItem == null) return null;
                var prop = _devGrid.CurrentRow.DataBoundItem.GetType().GetProperty("Source");
                return prop == null ? null : prop.GetValue(_devGrid.CurrentRow.DataBoundItem, null) as DeviceTypeRecord;
            }
        }

        private void BindDeviceTypes()
        {
            var all = DeviceTypeStore.GetAll();
            _statDevices.ValueText = all.Count(x => x.IsActive).ToString();
            IEnumerable<DeviceTypeRecord> q = all;
            var status = _devFilterBar.SelectedStatus;
            if (string.Equals(status, "Active", StringComparison.OrdinalIgnoreCase)) q = q.Where(x => x.IsActive);
            else if (string.Equals(status, "Inactive", StringComparison.OrdinalIgnoreCase)) q = q.Where(x => !x.IsActive);
            if (!string.IsNullOrWhiteSpace(_devFilterBar.SearchQuery))
            {
                var t = _devFilterBar.SearchQuery.Trim();
                q = q.Where(x =>
                    (!string.IsNullOrEmpty(x.Name) && x.Name.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(x.Description) && x.Description.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0));
            }

            var rows = q.Select(x => new
            {
                Source = x,
                DeviceType = x.Name,
                Description = string.IsNullOrWhiteSpace(x.Description) ? "\u2014" : x.Description,
                Status = x.IsActive ? "Active" : "Inactive"
            }).ToList();

            _devGrid.DataSource = null;
            _devGrid.DataSource = rows;
            if (_devGrid.Columns["Source"] != null) _devGrid.Columns["Source"].Visible = false;
            if (_devGrid.Columns["DeviceType"] != null) _devGrid.Columns["DeviceType"].HeaderText = "Device type";
            _devGrid.Visible = rows.Count > 0;
            _devEmpty.Visible = rows.Count == 0;
            UpdateDeviceSelectionState();
        }

        private void UpdateDeviceSelectionState()
        {
            bool has = SelectedDeviceType != null;
            _btnEditDev.Enabled = has;
            _btnToggleDev.Enabled = has;
            _devFooter.UpdateCounts(_devGrid.Rows.Count, DeviceTypeStore.GetAll().Count, has ? 1 : 0);
        }

        private void AddOrEditDeviceType(DeviceTypeRecord existing)
        {
            using (var dlg = new Form
            {
                Text = existing == null ? "Add Device Type" : "Edit Device Type",
                Size = new Size(440, 290),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Theme.CardBg,
                Font = Theme.BodyFont
            })
            {
                var txtName = new TextBox { Location = new Point(24, 46), Width = 376, Text = existing == null ? string.Empty : existing.Name };
                var txtDesc = new TextBox { Location = new Point(24, 108), Size = new Size(376, 74), Multiline = true, Text = existing == null ? string.Empty : existing.Description };
                Theme.ApplyInput(txtName);
                Theme.ApplyInput(txtDesc);

                var btnSave = new Button { Text = "Save", Location = new Point(206, 200), Size = new Size(96, 36) };
                var btnCancel = new Button { Text = "Cancel", Location = new Point(310, 200), Size = new Size(90, 36), DialogResult = DialogResult.Cancel };
                Theme.ApplyPrimaryButton(btnSave);
                Theme.ApplyOutlineButton(btnCancel);

                btnSave.Click += (s, e) =>
                {
                    try
                    {
                        if (existing == null) DeviceTypeStore.Add(txtName.Text, txtDesc.Text);
                        else DeviceTypeStore.Update(existing.Id, txtName.Text, txtDesc.Text);
                        dlg.DialogResult = DialogResult.OK;
                        dlg.Close();
                    }
                    catch (Exception ex) { MessageBox.Show(dlg, ex.Message, "Device type", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
                };

                dlg.Controls.AddRange(new Control[]
                {
                    new Label { Text = "Device type name (e.g., Gaming PC, MacBook, All-in-One)", Location = new Point(24, 24), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtName,
                    new Label { Text = "Description (optional)", Location = new Point(24, 86), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtDesc,
                    btnSave, btnCancel
                });
                dlg.AcceptButton = btnSave;
                dlg.CancelButton = btnCancel;
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                {
                    BindDeviceTypes();
                    _tabs.SelectedIndex = 1;
                    ToastNotification.Show(FindForm(), existing == null ? "Device type created." : "Device type updated.");
                }
            }
        }

        private void BindFiltered()
        {
            var filtered = _controller.Filter(_filterBar.SearchQuery, _filterBar.SelectedStatus);
            var rows = filtered.Select(x =>
            {
                var meta = ServiceTypeMetaStore.Get(x.ServiceTypeId);
                return new
                {
                    Source = x,
                    Service = x.ServiceName,
                    DeviceType = string.IsNullOrWhiteSpace(meta.DeviceType) ? "All Devices" : meta.DeviceType,
                    Description = x.Description,
                    BasePrice = x.ServiceFee,
                    Status = x.IsActive ? "Active" : "Inactive"
                };
            }).ToList();

            _grid.DataSource = null;
            _grid.DataSource = rows;
            if (_grid.Columns["Source"] != null) _grid.Columns["Source"].Visible = false;
            if (_grid.Columns["DeviceType"] != null) _grid.Columns["DeviceType"].HeaderText = "Device type";
            if (_grid.Columns["BasePrice"] != null) _grid.Columns["BasePrice"].HeaderText = "Base price";
            _grid.Visible = rows.Count > 0;
            _empty.Visible = rows.Count == 0;
            UpdateSelectionState();
        }

        private ServiceTypeItem SelectedItem
        {
            get
            {
                if (_grid.CurrentRow == null || _grid.CurrentRow.DataBoundItem == null) return null;
                var prop = _grid.CurrentRow.DataBoundItem.GetType().GetProperty("Source");
                return prop == null ? null : prop.GetValue(_grid.CurrentRow.DataBoundItem, null) as ServiceTypeItem;
            }
        }

        private void UpdateSelectionState()
        {
            bool has = SelectedItem != null;
            _btnEdit.Enabled = has;
            _btnToggle.Enabled = has;
            _footer.UpdateCounts(_grid.Rows.Count, _controller.Items.Count, has ? 1 : 0);
        }

        private async Task ToggleActiveAsync()
        {
            var item = SelectedItem;
            if (item == null) return;
            try
            {
                await _controller.UpdateAsync(item.ServiceTypeId, new ServiceTypeItem
                {
                    ServiceTypeId = item.ServiceTypeId,
                    ServiceName = item.ServiceName,
                    Description = item.Description,
                    ServiceFee = item.ServiceFee,
                    IsActive = !item.IsActive
                });
                await LoadScreenAsync();
            }
            catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Service types", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private async Task AddAsync()
        {
            using (var dlg = new SimpleServiceForm())
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                try
                {
                    await _controller.CreateAsync(dlg.Data);
                    await LoadScreenAsync();
                    var created = _controller.Items
                        .OrderByDescending(x => x.ServiceTypeId)
                        .FirstOrDefault(x => string.Equals(x.ServiceName, dlg.Data.ServiceName, StringComparison.OrdinalIgnoreCase));
                    if (created != null)
                    {
                        var meta = ServiceTypeMetaStore.Get(created.ServiceTypeId);
                        ServiceTypeMetaStore.Set(created.ServiceTypeId, meta.EstimatedMinutes, meta.IsRecurring, dlg.SelectedDeviceType);
                        BindFiltered();
                    }
                    ToastNotification.Show(FindForm(), "Service type created.");
                }
                catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Service types", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }

        private async Task EditAsync()
        {
            var item = SelectedItem;
            if (item == null) return;
            using (var dlg = new SimpleServiceForm(item))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                try
                {
                    await _controller.UpdateAsync(item.ServiceTypeId, dlg.Data);
                    var existingMeta = ServiceTypeMetaStore.Get(item.ServiceTypeId);
                    ServiceTypeMetaStore.Set(item.ServiceTypeId, existingMeta.EstimatedMinutes, existingMeta.IsRecurring, dlg.SelectedDeviceType);
                    await LoadScreenAsync();
                    ToastNotification.Show(FindForm(), "Service type updated.");
                }
                catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Service types", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }

        public override void OnShortcutSearch() { _filterBar.FocusSearch(); }
        public override void OnShortcutPrimary() { _ = AddAsync(); }
        public override void OnShortcutDetails() { _ = EditAsync(); }
    }

}
