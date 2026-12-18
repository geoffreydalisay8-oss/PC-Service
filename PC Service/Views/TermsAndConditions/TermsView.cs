using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using PCServicesSystem.Controllers;
using PCServicesSystem.Views.Components;

namespace PCServicesSystem.Views.Screens
{
    public sealed class TermsView : ScreenBase
    {
        private readonly TermsController _controller = new TermsController();
        private readonly StatCardTile _statTotal;
        private readonly StatCardTile _statActive;
        private readonly FilterBar _filterBar;
        private readonly StyledGrid _grid = new StyledGrid();
        private readonly EmptyState _empty;
        private readonly DetailPreviewBar _preview = new DetailPreviewBar(110);
        private readonly ListFooter _footer = new ListFooter();

        public TermsView()
        {
            var header = new PageHeader(
                "Terms and conditions",
                "Publish and manage versioned service terms and effective dates.",
                "+ Publish version",
                async (s, e) => await AddAsync());

            var stats = new StatCardRow();
            _statTotal = stats.AddCard("Published versions", "0", Theme.Accent);
            _statActive = stats.AddCard("Active", "0", Theme.Success);

            _filterBar = new FilterBar("Search title or content...", new[] { "All", "Active", "Inactive" });
            _filterBar.SearchChanged += (s, e) => BindFiltered();
            _filterBar.StatusFilterChanged += (s, e) => BindFiltered();
            _statTotal.SetClickAction((s, e) => _filterBar.SelectChip("All", true));
            _statActive.SetClickAction((s, e) => _filterBar.SelectChip("Active", true));

            _empty = new EmptyState("\u2630", "No terms published yet", "Publish a version of your terms and conditions.", "Publish version", async (s, e) => await AddAsync());
            _empty.Visible = false;

            _grid.SelectionChanged += (s, e) => UpdatePreview();

            var card = new SurfaceCard();
            card.Controls.Add(_empty);
            card.Controls.Add(_grid);
            card.Controls.Add(_preview);
            card.Controls.Add(_footer);

            Controls.Add(card);
            Controls.Add(_filterBar);
            Controls.Add(stats);
            Controls.Add(header);

            UpdatePreview();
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
            }
            catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Terms and conditions", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void BindFiltered()
        {
            var rows = _controller.Filter(_filterBar.SearchQuery, _filterBar.SelectedStatus).Select(x => new
            {
                Source = x,
                Title = x.Title,
                Version = "v" + x.Version,
                EffectiveDate = x.EffectiveDate,
                Status = x.IsActive ? "Active" : "Inactive"
            }).ToList();

            _grid.DataSource = null;
            _grid.DataSource = rows;
            if (_grid.Columns["Source"] != null) _grid.Columns["Source"].Visible = false;
            if (_grid.Columns["EffectiveDate"] != null) _grid.Columns["EffectiveDate"].HeaderText = "Effective date";
            _grid.Visible = rows.Count > 0;
            _empty.Visible = rows.Count == 0;
            UpdatePreview();
        }

        private void UpdatePreview()
        {
            TermsItem item = null;
            if (_grid.CurrentRow != null && _grid.CurrentRow.DataBoundItem != null)
            {
                var prop = _grid.CurrentRow.DataBoundItem.GetType().GetProperty("Source");
                if (prop != null) item = prop.GetValue(_grid.CurrentRow.DataBoundItem, null) as TermsItem;
            }
            if (item == null)
                _preview.SetContent("Terms content preview", "Select a published version to read its terms and conditions.");
            else
                _preview.SetContent(item.Title + " (v" + item.Version + ")  \u2022  Effective " + item.EffectiveDate.ToString("MMM d, yyyy"), item.Content);
            _footer.UpdateCounts(_grid.Rows.Count, _controller.Items.Count, item != null ? 1 : 0);
        }

        private async Task AddAsync()
        {
            using (var dlg = new TermsEditorForm())
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                try { await _controller.CreateAsync(dlg.Data); await LoadScreenAsync(); }
                catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Terms and conditions", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }

        public override void OnShortcutSearch() { _filterBar.FocusSearch(); }
        public override void OnShortcutPrimary() { _ = AddAsync(); }
    }

}
