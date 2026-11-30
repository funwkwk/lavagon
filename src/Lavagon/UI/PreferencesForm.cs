using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Lavagon.Core;
using Lavagon.Core.Services;

namespace Lavagon.UI
{
    /// <summary>Menu > Preferences: General + Services &amp; Ports.</summary>
    public class PreferencesForm : Form
    {
        private readonly float _s;
        private readonly CheckBox _runAtStartup, _runMinimized, _startAll, _autoVhosts, _apacheSsl, _checkUpdates, _autoUpdate;
        private readonly TextBox _hostname;
        private readonly TextLink _docRoot, _dataDir;
        private readonly Dictionary<ServiceBase, CheckBox> _use = new Dictionary<ServiceBase, CheckBox>();
        private readonly Dictionary<string, NumericUpDown> _ports = new Dictionary<string, NumericUpDown>();
        private string _newDocRoot, _newDataDir;

        public bool WebConfigChanged { get; private set; }

        /// <summary>Services ticked on OK that are not in bin\ yet (bin folder names); the caller downloads them.</summary>
        public List<string> ToDownload { get; } = new List<string>();

        /// <summary>New MySQL data directory chosen on OK (null = unchanged); the caller applies it.</summary>
        public string NewDataDir { get; private set; }

        private int S(float v) => (int)Math.Round(v * _s);

        public PreferencesForm()
        {
            _s = DeviceDpi / 96f;
            Text = "Preferences";
            Font = Theme.UiFont(9f);
            BackColor = Theme.Background;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(S(520), S(430));
            Icon = Logo.ToIcon(S(32));

            var tabs = new TabControl { Location = new Point(S(10), S(10)), Size = new Size(S(500), S(370)) };
            var general = new TabPage("General") { BackColor = Theme.Background };
            var services = new TabPage("Services && Ports") { BackColor = Theme.Background };
            var updates = new TabPage("Updates") { BackColor = Theme.Background };
            tabs.TabPages.Add(general);
            tabs.TabPages.Add(services);
            tabs.TabPages.Add(updates);
            Controls.Add(tabs);

            // ---- Updates ----
            int uy = S(14);
            AddLabel(updates, $"Installed version: Lavagon {Program.Version}", S(16), uy);
            uy += S(30);
            _checkUpdates = Check(updates, "Check for new Lavagon versions automatically (on GitHub)", Updater.CheckAutomatically, ref uy);
            _autoUpdate = Check(updates, "Install new versions automatically, without asking", Updater.InstallAutomatically, ref uy);
            _autoUpdate.Location = new Point(S(34), _autoUpdate.Top);
            _autoUpdate.Enabled = _checkUpdates.Checked;
            _checkUpdates.CheckedChanged += (o, e) => _autoUpdate.Enabled = _checkUpdates.Checked;
            AddLabel(updates, "Updating replaces Lavagon.exe only and restarts Lavagon. Your services keep\nrunning; bin, data, etc, usr and www are never touched. Check now: Menu > Check for updates.", S(16), uy + S(6))
                .ForeColor = Theme.MutedText;

            // ---- General ----
            var st = App.Settings;
            int y = S(14);
            _runAtStartup = Check(general, "Run Lavagon when Windows starts", st.RunAtStartup, ref y);
            _runMinimized = Check(general, "Run minimized (left click the tray icon to show Lavagon)", st.RunMinimized, ref y);
            _startAll = Check(general, "Start All automatically when Lavagon runs", st.StartAllAutomatically, ref y);
            y += S(10);

            AddLabel(general, "Document Root", S(16), y);
            _docRoot = PathLink(general, st.DocumentRoot, y);
            Action pickRoot = () =>
            {
                var dir = Ui.PickFolder("Select the Document Root (the folder that holds your projects)", _newDocRoot ?? st.DocumentRoot, this);
                if (dir != null) { _newDocRoot = dir; _docRoot.Text = dir; _tips.SetToolTip(_docRoot, dir); }
            };
            _docRoot.Click += (o, e) => pickRoot();
            ChangeButton(general, y, pickRoot);
            y += S(30);

            AddLabel(general, "Data Directory", S(16), y);
            _dataDir = PathLink(general, App.MySql.Installed ? App.MySql.DataDir : "(MySQL is not installed)", y);
            Action pickData = () =>
            {
                if (!App.MySql.Installed) return;
                var dir = Ui.PickFolder("Select the folder for MySQL's databases", _newDataDir ?? App.MySql.DataDir, this);
                if (dir != null) { _newDataDir = dir; _dataDir.Text = dir; _tips.SetToolTip(_dataDir, dir); }
            };
            _dataDir.Click += (o, e) => pickData();
            ChangeButton(general, y, pickData).Enabled = App.MySql.Installed;
            y += S(36);

            _autoVhosts = Check(general, "Auto-create Virtual Hosts", st.AutoVirtualHosts, ref y);
            var hint = new Label
            {
                Text = "Just put a folder in the Document Root && reload, Lavagon creates the matching\nhostname in the hosts file and the web server's virtual hosts.\nTip: use {name}.localhost to avoid editing the hosts file (no admin prompt).",
                ForeColor = Theme.MutedText, AutoSize = true, Location = new Point(S(34), y - S(4)), UseMnemonic = false,
            };
            hint.Text = hint.Text.Replace("&&", "&");
            general.Controls.Add(hint);
            y += S(56);
            AddLabel(general, "Hostname", S(34), y + S(3));
            _hostname = new TextBox { Text = st.HostnameFormat, Location = new Point(S(140), y), Width = S(180) };
            general.Controls.Add(_hostname);
            AddLabel(general, "ex: {name}.test", S(330), y + S(3)).ForeColor = Theme.MutedText;

            // ---- Services & Ports ----
            y = S(16);
            AddService(services, App.Apache, ref y, ("Port", "Port", App.Apache.HttpPort));
            _apacheSsl = new CheckBox { Text = "SSL", Checked = App.Apache.SslEnabled, AutoSize = true, Location = new Point(S(250), y - S(30)) };
            services.Controls.Add(_apacheSsl);
            AddPort(services, "apache.SSLPort", App.Apache.SslPort, S(310), y - S(31));
            AddService(services, App.Nginx, ref y, ("Port", "Port", App.Nginx.HttpPort));
            AddService(services, App.MySql, ref y, ("Port", "Port", App.MySql.TcpPort));
            AddService(services, App.PostgreSql, ref y, ("Port", "Port", App.PostgreSql.TcpPort));
            AddService(services, App.MongoDb, ref y, ("Port", "Port", App.MongoDb.TcpPort));
            AddService(services, App.Redis, ref y, ("Port", "Port", App.Redis.TcpPort));
            AddService(services, App.Memcached, ref y, ("Port", "Port", App.Memcached.TcpPort));
            AddService(services, App.Mailpit, ref y, ("SmtpPort", "SMTP", App.Mailpit.SmtpPort), ("HttpPort", "Web", App.Mailpit.HttpPort));

            // Apache and Nginx both default to port 80: ticking Nginx next to Apache moves it to 8080.
            _use[App.Nginx].CheckedChanged += (o, e) =>
            {
                if (_use[App.Nginx].Checked && _use[App.Apache].Checked && _ports["nginx.Port"].Value == _ports["apache.Port"].Value)
                    _ports["nginx.Port"].Value = _ports["apache.Port"].Value == 8080 ? 8081 : 8080;
            };
            var note = new Label
            {
                Text = "Tick a service that is not installed yet and Lavagon downloads it when you click OK.\nTicked services appear in the main window.",
                ForeColor = Theme.MutedText, AutoSize = true, Location = new Point(S(16), y + S(4)),
            };
            services.Controls.Add(note);

            // ---- Buttons ----
            var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Size = new Size(S(84), S(28)), Location = new Point(S(330), S(392)) };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Size = new Size(S(84), S(28)), Location = new Point(S(424), S(392)) };
            ok.Click += (o, e) => Save();
            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
        }

        private readonly ToolTip _tips = new ToolTip();

        private TextLink PathLink(Control parent, string path, int y)
        {
            var link = new TextLink
            {
                Text = path, ForeColor = Theme.Link, AutoSize = false, AutoEllipsis = true,
                Location = new Point(S(140), y), Size = new Size(S(250), S(20)),
            };
            _tips.SetToolTip(link, path);
            parent.Controls.Add(link);
            return link;
        }

        private Button ChangeButton(Control parent, int y, Action click)
        {
            var b = new Button { Text = "Change...", Location = new Point(S(396), y - S(4)), Size = new Size(S(80), S(26)) };
            b.Click += (o, e) => click();
            parent.Controls.Add(b);
            return b;
        }

        private CheckBox Check(Control parent, string text, bool value, ref int y)
        {
            var cb = new CheckBox { Text = text, Checked = value, AutoSize = true, Location = new Point(S(16), y) };
            parent.Controls.Add(cb);
            y += S(28);
            return cb;
        }

        private Label AddLabel(Control parent, string text, int x, int y)
        {
            var l = new Label { Text = text, AutoSize = true, Location = new Point(x, y) };
            parent.Controls.Add(l);
            return l;
        }

        private void AddService(Control parent, ServiceBase svc, ref int y, params (string key, string label, int value)[] ports)
        {
            bool canDownload = Components.Downloadable.ContainsKey(svc.Tool);
            var cb = new CheckBox
            {
                Text = svc.Installed ? $"{svc.Title} {svc.Version}" : svc.Title,
                Checked = svc.Enabled && svc.Installed,
                Enabled = svc.Installed || canDownload,
                AutoSize = true,
                Location = new Point(S(16), y + S(2)),
            };
            if (!svc.Installed)
            {
                cb.ForeColor = Theme.MutedText;
                _tips.SetToolTip(cb, canDownload
                    ? $"{svc.Title} is not installed yet: tick it and click OK to download it."
                    : $"Put {svc.Title} into bin\\{svc.Tool}\\ to use it.");
                cb.CheckedChanged += (o, e) => cb.ForeColor = cb.Checked ? Theme.Text : Theme.MutedText;
            }
            parent.Controls.Add(cb);
            _use[svc] = cb;
            int x = S(170);
            foreach (var (key, label, value) in ports)
            {
                if (ports.Length > 1)
                {
                    AddLabel(parent, label, x, y + S(4));
                    x += S(40);
                }
                AddPort(parent, svc.Key + "." + key, value, x, y);
                x += S(90);
            }
            y += S(34);
        }

        private void AddPort(Control parent, string id, int value, int x, int y)
        {
            var n = new NumericUpDown { Minimum = 1, Maximum = 65535, Value = Math.Max(1, Math.Min(65535, value)), Location = new Point(x, y), Width = S(76) };
            parent.Controls.Add(n);
            _ports[id] = n;
        }

        private static bool SamePath(string a, string b) =>
            string.Equals(Path.GetFullPath(a).TrimEnd('\\'), Path.GetFullPath(b).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

        /// <summary>Two ticked services on the same port can't both start: say which, or null.</summary>
        private string PortConflict()
        {
            var used = new List<(int Port, string Who)>();
            foreach (var kv in _use.Where(kv => kv.Value.Checked))
            {
                var svc = kv.Key;
                foreach (var p in _ports.Where(p => p.Key.StartsWith(svc.Key + ".")))
                {
                    if (p.Key == "apache.SSLPort" && !_apacheSsl.Checked) continue;
                    used.Add(((int)p.Value.Value, svc.Title + (p.Key.EndsWith("SSLPort") ? " (SSL)" : "")));
                }
            }
            var clash = used.GroupBy(u => u.Port).FirstOrDefault(g => g.Count() > 1);
            return clash == null ? null
                : $"{string.Join(" and ", clash.Select(c => c.Who))} both use port {clash.Key}.\n\nChange one of the ports, or untick one of them.";
        }

        private void Save()
        {
            var st = App.Settings;
            if (!VirtualHosts.IsValidHostname(_hostname.Text.Replace("{name}", "x")) || !_hostname.Text.Contains("{name}"))
            {
                Ui.Info("Wrong format! Must have project name pattern {name}.xxx!");
                DialogResult = DialogResult.None;
                return;
            }

            var conflict = PortConflict();
            if (conflict != null)
            {
                Ui.Info(conflict);
                DialogResult = DialogResult.None;
                return;
            }

            if (_runAtStartup.Checked != st.RunAtStartup)
            {
                Env.SetRunAtStartup(_runAtStartup.Checked, Application.ExecutablePath);
                st.RunAtStartup = _runAtStartup.Checked;
            }
            st.RunMinimized = _runMinimized.Checked;
            st.StartAllAutomatically = _startAll.Checked;
            Updater.CheckAutomatically = _checkUpdates.Checked;
            Updater.InstallAutomatically = _checkUpdates.Checked && _autoUpdate.Checked;

            if (_autoVhosts.Checked != st.AutoVirtualHosts || _hostname.Text != st.HostnameFormat) WebConfigChanged = true;
            st.AutoVirtualHosts = _autoVhosts.Checked;
            st.HostnameFormat = _hostname.Text.Trim();

            if (_newDocRoot != null && !string.Equals(_newDocRoot, st.DocumentRoot, StringComparison.OrdinalIgnoreCase))
            {
                AppMenu.SetDocumentRoot(_newDocRoot);
            }
            if (_newDataDir != null && !SamePath(_newDataDir, App.MySql.DataDir)) NewDataDir = _newDataDir;

            foreach (var kv in _use)
            {
                kv.Key.Enabled = kv.Value.Checked;
                if (kv.Value.Checked && !kv.Key.Installed && Components.Downloadable.ContainsKey(kv.Key.Tool)) ToDownload.Add(kv.Key.Tool);
            }

            foreach (var kv in _ports)
            {
                var parts = kv.Key.Split('.');
                int value = (int)kv.Value.Value;
                if (st.GetInt(parts[0], parts[1], -1) != value)
                {
                    bool isDefault = parts[0] == "apache" || parts[0] == "nginx";
                    if (isDefault) WebConfigChanged = true;
                    st.SetInt(parts[0], parts[1], value);
                }
            }

            if (_apacheSsl.Checked != App.Apache.SslEnabled)
            {
                App.Apache.SslEnabled = _apacheSsl.Checked;
                WebConfigChanged = true;
            }
        }
    }
}
