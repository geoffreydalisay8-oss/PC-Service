using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PCServicesSystem
{

    public class TermsEditorForm : Form
    {
        private readonly TextBox _title = new TextBox(); private readonly TextBox _content = new TextBox { Multiline = true, ScrollBars = ScrollBars.Vertical }; private readonly TextBox _version = new TextBox(); private readonly DateTimePicker _effective = new DateTimePicker();
        public TermsItem Data { get; private set; }
        public TermsEditorForm()
        {
            Text = "Publish Terms and Conditions"; Size = new Size(600, 500); StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog; UiTheme.ApplyForm(this);
            SimpleServiceForm.AddField(this, "Title", _title, 16); SimpleServiceForm.AddField(this, "Version number", _version, 62);
            Controls.Add(new Label { Text = "Terms content", Location = new Point(30, 108), Size = new Size(480, 20) }); _content.Location = new Point(30, 130); _content.Size = new Size(500, 205); UiTheme.StyleInput(_content); Controls.Add(_content);
            Controls.Add(new Label { Text = "Effective date", Location = new Point(30, 345), Size = new Size(200, 20) }); _effective.Location = new Point(30, 367); _effective.Size = new Size(220, 28); Controls.Add(_effective);
            var save = new Button { Text = "Publish", Location = new Point(320, 400), Size = new Size(95, 36) }; var cancel = new Button { Text = "Cancel", Location = new Point(425, 400), Size = new Size(95, 36) };
            UiTheme.StylePrimary(save); UiTheme.StyleSecondary(cancel); save.Click += (s, e) => Save(); cancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); }; Controls.Add(save); Controls.Add(cancel);
        }
        private void Save()
        {
            int version; if (string.IsNullOrWhiteSpace(_title.Text) || string.IsNullOrWhiteSpace(_content.Text) || !int.TryParse(_version.Text, out version) || version <= 0) { MessageBox.Show(this, "Enter a title, content, and positive version number.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            Data = new TermsItem { Title = _title.Text.Trim(), Content = _content.Text.Trim(), Version = version, IsActive = true, EffectiveDate = _effective.Value }; DialogResult = DialogResult.OK; Close();
        }
    }

}
