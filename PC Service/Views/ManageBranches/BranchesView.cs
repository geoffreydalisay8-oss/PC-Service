using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using PCServicesSystem.Controllers;
using PCServicesSystem.Views.Components;

namespace PCServicesSystem.Views.Screens
{
    public sealed class BranchesView : ScreenBase
    {
        private readonly BranchesController _controller = new BranchesController();
        private readonly StatCardTile _statTotal;
        private readonly StatCardTile _statActive;
        private readonly FilterBar _filterBar;
        private readonly StyledGrid _grid = new StyledGrid();
        private readonly EmptyState _empty;
        private readonly ListFooter _footer = new ListFooter();
        private readonly Button _btnEdit;
        private readonly Button _btnAssignManager;
        private readonly Button _btnToggle;
        private List<UserItem> _users = new List<UserItem>();

        public BranchesView()
        {
            var header = new PageHeader(
                "Branches",
                "Manage service shop locations, assigned branch managers, and status.",
                "+ Add branch",
                async (s, e) => await AddAsync());
            _btnEdit = header.AddSecondaryAction("Edit", async (s, e) => await EditAsync());
            _btnAssignManager = header.AddSecondaryAction("Assign manager", async (s, e) => await AssignManagerAsync());
            _btnToggle = header.AddSecondaryAction("Deactivate / activate", async (s, e) => await ToggleActiveAsync());

            var stats = new StatCardRow();
            _statTotal = stats.AddCard("Total branches", "0", Theme.Accent);
            _statActive = stats.AddCard("Active", "0", Theme.Success);

            _filterBar = new FilterBar("Search branch name, address, contact...", new[] { "All", "Active", "Inactive" });
            _filterBar.SearchChanged += (s, e) => BindFiltered();
            _filterBar.StatusFilterChanged += (s, e) => BindFiltered();
            _statTotal.SetClickAction((s, e) => _filterBar.SelectChip("All", true));
            _statActive.SetClickAction((s, e) => _filterBar.SelectChip("Active", true));

            _empty = new EmptyState("\u2302", "No branches configured", "Add your first service branch location.", "Add branch", async (s, e) => await AddAsync());
            _empty.Visible = false;

            _grid.SelectionChanged += (s, e) => UpdateSelectionState();
            _grid.CellDoubleClick += async (s, e) => { if (e.RowIndex >= 0) await EditAsync(); };

            var card = new SurfaceCard();
            card.Controls.Add(_empty);
            card.Controls.Add(_grid);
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
                var items = await _controller.LoadAsync();
                _users = await _controller.LoadUsersAsync();
                _statTotal.ValueText = items.Count.ToString();
                _statActive.ValueText = items.Count(x => x.IsActive).ToString();
                BindFiltered();
            }
            catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Branches", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void BindFiltered()
        {
            var rows = _controller.Filter(_filterBar.SearchQuery, _filterBar.SelectedStatus).Select(x =>
            {
                var mgr = _users.FirstOrDefault(u => u.BranchId == x.BranchId && u.IsActive &&
                    string.Equals(u.RoleName, "Manager", StringComparison.OrdinalIgnoreCase));
                return new
                {
                    Source = x,
                    Branch = x.BranchName,
                    Manager = mgr != null ? mgr.FullName : "Unassigned",
                    Address = x.Address,
                    Contact = x.ContactNumber,
                    Status = x.IsActive ? "Active" : "Inactive"
                };
            }).ToList();

            _grid.DataSource = null;
            _grid.DataSource = rows;
            if (_grid.Columns["Source"] != null) _grid.Columns["Source"].Visible = false;
            _grid.Visible = rows.Count > 0;
            _empty.Visible = rows.Count == 0;
            UpdateSelectionState();
        }

        private BranchItem SelectedBranch
        {
            get
            {
                if (_grid.CurrentRow == null || _grid.CurrentRow.DataBoundItem == null) return null;
                var prop = _grid.CurrentRow.DataBoundItem.GetType().GetProperty("Source");
                return prop == null ? null : prop.GetValue(_grid.CurrentRow.DataBoundItem, null) as BranchItem;
            }
        }

        private void UpdateSelectionState()
        {
            bool has = SelectedBranch != null;
            _btnEdit.Enabled = has;
            _btnAssignManager.Enabled = has;
            _btnToggle.Enabled = has;
            _footer.UpdateCounts(_grid.Rows.Count, _controller.Items.Count, has ? 1 : 0);
        }

        private async Task AssignManagerAsync()
        {
            var branch = SelectedBranch;
            if (branch == null) return;
            var managers = _users.Where(u => u.IsActive && string.Equals(u.RoleName, "Manager", StringComparison.OrdinalIgnoreCase)).ToList();
            if (managers.Count == 0)
            {
                MessageBox.Show(FindForm(), "No active Manager accounts exist yet. Create one in Manager accounts first.", "Assign manager", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (var dlg = new Form
            {
                Text = "Assign manager — " + branch.BranchName,
                Size = new System.Drawing.Size(400, 200),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Theme.CardBg,
                Font = Theme.BodyFont
            })
            {
                var cbo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new System.Drawing.Point(24, 48), Width = 336 };
                cbo.DisplayMember = "FullName";
                cbo.ValueMember = "UserId";
                cbo.DataSource = managers;
                Theme.ApplyInput(cbo);

                var ok = new Button { Text = "Assign", Location = new System.Drawing.Point(170, 104), Size = new System.Drawing.Size(92, 34), DialogResult = DialogResult.OK };
                var cancel = new Button { Text = "Cancel", Location = new System.Drawing.Point(270, 104), Size = new System.Drawing.Size(90, 34), DialogResult = DialogResult.Cancel };
                Theme.ApplyPrimaryButton(ok); Theme.ApplyOutlineButton(cancel);

                dlg.Controls.AddRange(new Control[]
                {
                    new Label { Text = "Select active manager", Location = new System.Drawing.Point(24, 24), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont },
                    cbo, ok, cancel
                });
                dlg.AcceptButton = ok; dlg.CancelButton = cancel;
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                var selectedMgr = cbo.SelectedItem as UserItem;
                if (selectedMgr == null) return;
                try
                {
                    await _controller.AssignManagerToBranchAsync(selectedMgr, branch.BranchId);
                    await LoadScreenAsync();
                    ToastNotification.Show(FindForm(), selectedMgr.FullName + " assigned to " + branch.BranchName + ".");
                }
                catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Assign manager", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }

        private async Task ToggleActiveAsync()
        {
            var branch = SelectedBranch;
            if (branch == null) return;
            var verb = branch.IsActive ? "Deactivate" : "Activate";
            if (!ConfirmDialog.Show(FindForm(), verb + " branch", verb + " branch '" + branch.BranchName + "'?", verb, branch.IsActive))
                return;
            try
            {
                await _controller.UpdateAsync(branch.BranchId, new BranchItem
                {
                    BranchId = branch.BranchId,
                    BranchName = branch.BranchName,
                    Address = branch.Address,
                    ContactNumber = branch.ContactNumber,
                    IsActive = !branch.IsActive
                });
                await LoadScreenAsync();
                ToastNotification.Show(FindForm(), "Branch " + (branch.IsActive ? "deactivated" : "activated") + ".");
            }
            catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Branches", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private async Task AddAsync()
        {
            using (var dlg = new SimpleBranchForm())
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                try { await _controller.CreateAsync(dlg.Data); await LoadScreenAsync(); }
                catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Branches", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }

        private async Task EditAsync()
        {
            var item = SelectedBranch;
            if (item == null) return;
            using (var dlg = new SimpleBranchForm(item))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                try { await _controller.UpdateAsync(item.BranchId, dlg.Data); await LoadScreenAsync(); }
                catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Branches", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }

        public override void OnShortcutSearch() { _filterBar.FocusSearch(); }
        public override void OnShortcutPrimary() { _ = AddAsync(); }
        public override void OnShortcutDetails() { _ = EditAsync(); }
    }

}
