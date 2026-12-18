using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace PCServicesSystem
{
    public class RecordEntryForm : Form
    {
        private readonly TextBox txtMessage;

        public string Message { get; private set; }

        public RecordEntryForm(string type)
        {
            Text = "Add " + type;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new System.Drawing.Size(520, 390);
            BackColor = System.Drawing.Color.FromArgb(245, 247, 251);
            Font = new System.Drawing.Font("Segoe UI", 9F);

            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 82,
                BackColor = System.Drawing.Color.White
            };
            var title = new Label
            {
                Text = "New " + type,
                Font = new System.Drawing.Font("Segoe UI", 17F, System.Drawing.FontStyle.Bold),
                ForeColor = System.Drawing.Color.FromArgb(25, 40, 70),
                Location = new System.Drawing.Point(24, 12),
                Size = new System.Drawing.Size(450, 32)
            };
            var subtitle = new Label
            {
                Text = "Enter the feedback or complaint details.",
                ForeColor = System.Drawing.Color.FromArgb(105, 115, 130),
                Location = new System.Drawing.Point(26, 47),
                Size = new System.Drawing.Size(460, 22)
            };
            header.Controls.Add(title);
            header.Controls.Add(subtitle);

            var content = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(26, 18, 26, 12),
                BackColor = System.Drawing.Color.FromArgb(245, 247, 251)
            };
            const int messageTop = 18;
            var lblMessage = new Label
            {
                Text = "Message",
                Location = new System.Drawing.Point(26, messageTop),
                Size = new System.Drawing.Size(440, 22),
                ForeColor = System.Drawing.Color.FromArgb(50, 60, 75),
                Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold)
            };
            txtMessage = new TextBox
            {
                Location = new System.Drawing.Point(26, messageTop + 24),
                Size = new System.Drawing.Size(440, 105),
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                Font = new System.Drawing.Font("Segoe UI", 10F)
            };

            var buttonPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 64,
                BackColor = System.Drawing.Color.White
            };
            var btnOk = new Button
            {
                Text = "Save",
                DialogResult = DialogResult.OK,
                Size = new System.Drawing.Size(110, 38),
                Location = new System.Drawing.Point(274, 13),
                BackColor = System.Drawing.Color.FromArgb(42, 91, 160),
                ForeColor = System.Drawing.Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnOk.FlatAppearance.BorderSize = 0;
            var btnCancel = new Button
            {
                Text = "Cancel",
                DialogResult = DialogResult.Cancel,
                Size = new System.Drawing.Size(110, 38),
                Location = new System.Drawing.Point(392, 13),
                BackColor = System.Drawing.Color.White,
                ForeColor = System.Drawing.Color.FromArgb(60, 70, 85),
                FlatStyle = FlatStyle.Flat,
                Font = new System.Drawing.Font("Segoe UI", 9F),
                Cursor = Cursors.Hand
            };
            btnCancel.FlatAppearance.BorderColor = System.Drawing.Color.FromArgb(210, 220, 235);

            AcceptButton = btnOk;
            CancelButton = btnCancel;
            buttonPanel.Controls.Add(btnOk);
            buttonPanel.Controls.Add(btnCancel);
            content.Controls.Add(lblMessage);
            content.Controls.Add(txtMessage);
            Controls.Add(content);
            Controls.Add(buttonPanel);
            Controls.Add(header);

            FormClosing += RecordEntryForm_FormClosing;
        }

        private void RecordEntryForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (DialogResult != DialogResult.OK)
                return;

            if (string.IsNullOrWhiteSpace(txtMessage.Text))
            {
                MessageBox.Show(this, "Message is required.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtMessage.Focus();
                e.Cancel = true;
                return;
            }

            Message = txtMessage.Text.Trim();
        }
    }
}
