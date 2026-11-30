using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Lavagon.Core;

namespace Lavagon.UI
{
    /// <summary>
    /// Downloads services that were switched on in Preferences but are not in bin\ yet
    /// (Nginx, PostgreSQL, MongoDB, Redis, Memcached...), with the same progress rows as the first-start setup.
    /// </summary>
    public class InstallDialog : Form
    {
        private readonly SetupPanel _panel;
        private readonly Button _close;

        /// <summary>True when every requested tool is installed at the end.</summary>
        public bool Succeeded { get; private set; }

        public InstallDialog(IList<string> tools)
        {
            float s = DeviceDpi / 96f;
            int S(float v) => (int)Math.Round(v * s);

            Text = "Lavagon - installing services";
            Font = Theme.UiFont();
            BackColor = Theme.Background;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Icon = Logo.ToIcon(S(32));
            ClientSize = new Size(S(640), S(170) + S(34) * (tools.Count + 1));

            _panel = new SetupPanel(s) { Bounds = new Rectangle(S(20), S(16), ClientSize.Width - S(40), ClientSize.Height - S(70)) };
            _close = new Button { Text = "Cancel", Size = new Size(S(90), S(28)), Location = new Point(ClientSize.Width - S(110), ClientSize.Height - S(44)) };
            _close.Click += (o, e) => Close();
            Controls.Add(_panel);
            Controls.Add(_close);
            CancelButton = _close;

            var names = string.Join(", ", tools.Select(t => Components.Downloadable.TryGetValue(t, out var n) ? n : t));
            _panel.Finished += ok =>
            {
                Succeeded = ok;
                _close.Text = "Close";
                if (ok) _close.Focus();
            };
            Shown += (o, e) => _panel.Start(() => Components.PlanFor(tools),
                $"Lavagon is downloading {names} from the official websites into bin\\.\nLarge downloads (PostgreSQL, MongoDB) can take several minutes.",
                "Installing services", "Services installed",
                "They appear in the main window as soon as they are ready.");
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_panel.Running)
            {
                if (!Ui.Confirm("Stop the download? Services that are already installed stay installed.")) { e.Cancel = true; return; }
                _panel.Cancel();
            }
            base.OnFormClosing(e);
        }
    }
}
