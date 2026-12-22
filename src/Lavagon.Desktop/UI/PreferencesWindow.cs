using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Lavagon.Core;
using Lavagon.Core.Services;
using State = Lavagon.Core.App;

namespace Lavagon.UI
{
    /// <summary>Menu > Preferences: General + Services &amp; Ports. ShowDialog returns true after OK.</summary>
    public class PreferencesWindow : Window
    {
        private readonly CheckBox _atLogin, _minimized, _startAll, _vhosts, _updates, _ssl;
        private readonly TextBox _hostname;
        private readonly Dictionary<ServiceBase, CheckBox> _use = new Dictionary<ServiceBase, CheckBox>();
        private readonly Dictionary<(string Section, string Key), NumericUpDown> _ports = new Dictionary<(string, string), NumericUpDown>();
        private string _docRoot, _dataDir;

        public bool WebConfigChanged { get; private set; }

        /// <summary>Ticked services that are not installed yet; the caller installs them.</summary>
        public List<string> ToInstall { get; } = new List<string>();

        /// <summary>New MySQL data directory (null = unchanged); the caller applies it.</summary>
        public string NewDataDir { get; private set; }

        public PreferencesWindow()
        {
            Title = "Preferences";
            Width = 590;
            SizeToContent = SizeToContent.Height;
            CanResize = false;
            ShowInTaskbar = false;
            FontSize = 13;
            Background = Palette.Background;
            Icon = Logo.Icon(64);
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            var st = State.Settings;
            _atLogin = Check("Run Lavagon when I log in", st.RunAtStartup);
            _minimized = Check("Run minimized (open the window from the tray icon)", st.RunMinimized);
            _startAll = Check("Start All automatically when Lavagon runs", st.StartAllAutomatically);
            _updates = Check("Check for new Lavagon versions automatically (on GitHub)", Updater.CheckAutomatically);
            _vhosts = Check("Auto-create Virtual Hosts", st.AutoVirtualHosts);
            _hostname = new TextBox { Text = st.HostnameFormat, Width = 200 };
            _docRoot = st.DocumentRoot;
            _dataDir = State.MySql.Installed ? State.MySql.DataDir : null;

            var general = new StackPanel
            {
                Spacing = 6, Margin = new Thickness(4, 12),
                Children =
                {
                    _atLogin, _minimized, _startAll, _updates,
                    PathRow("Document Root", () => _docRoot, d => _docRoot = d),
                    PathRow("Data Directory", () => _dataDir, d => _dataDir = d),
                    _vhosts,
                    new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Margin = new Thickness(28, 0, 0, 0), Children = { Make.Text("Hostname"), _hostname, Make.Text("ex: {name}.test", Palette.MutedText) } },
                    Hint("Every folder in the Document Root gets its own hostname, written to /etc/hosts (asks for your password).\nWith {name}.localhost no hosts file and no password is needed."),
                },
            };

            var services = new StackPanel { Spacing = 4, Margin = new Thickness(4, 12) };
            _ssl = Check("SSL", State.Apache.SslEnabled);
            AddService(services, State.Apache, ("Port", "", State.Apache.HttpPort), ("SSLPort", "SSL", State.Apache.SslPort));
            AddService(services, State.Nginx, ("Port", "", State.Nginx.HttpPort));
            AddService(services, State.MySql, ("Port", "", State.MySql.TcpPort));
            AddService(services, State.PostgreSql, ("Port", "", State.PostgreSql.TcpPort));
            AddService(services, State.MongoDb, ("Port", "", State.MongoDb.TcpPort));
            AddService(services, State.Redis, ("Port", "", State.Redis.TcpPort));
            AddService(services, State.Memcached, ("Port", "", State.Memcached.TcpPort));
            AddService(services, State.Mailpit, ("SmtpPort", "SMTP", State.Mailpit.SmtpPort), ("HttpPort", "Web", State.Mailpit.HttpPort));
            services.Children.Add(Hint(Packages.ManagerName == null
                ? "Services that are not installed cannot be ticked: no supported package manager was found."
                : $"Tick a service that is not installed yet and Lavagon installs it with {Packages.ManagerName} when you click OK."));

            // Both web servers default to the same port: move Nginx when it is ticked next to Apache.
            _use[State.Nginx].IsCheckedChanged += (s, e) =>
            {
                var nginx = _ports[("nginx", "Port")];
                var apache = _ports[("apache", "Port")];
                if (On(_use[State.Nginx]) && On(_use[State.Apache]) && nginx.Value == apache.Value) nginx.Value = apache.Value == 8080 ? 8081 : 8080;
            };

            var buttons = Dialogs.ButtonRow(new[] { "OK", "Cancel" }, async b =>
            {
                if (b == "Cancel") { Close(false); return; }
                var problem = Problem();
                if (problem != null) { await Dialogs.Show(this, problem); return; }
                try { Save(); }
                catch (Exception ex) { await Dialogs.Error(this, ex); return; }
                Close(true);
            });
            Content = new StackPanel
            {
                Margin = new Thickness(16), Spacing = 12,
                Children =
                {
                    new TabControl { Height = 450, Items = { Tab("General", general), Tab("Services & Ports", services) } },
                    buttons,
                },
            };
        }

        private static TabItem Tab(string title, Control content) =>
            new TabItem { Header = new TextBlock { Text = title, FontSize = 15 }, Content = new ScrollViewer { Content = content } };

        private static bool On(CheckBox c) => c.IsChecked == true;
        private static CheckBox Check(string text, bool value) => new CheckBox { Content = text, IsChecked = value, MinHeight = 28 };
        private static TextBlock Hint(string text)
        {
            var t = Make.Text(text, Palette.MutedText, 12);
            t.Margin = new Thickness(0, 6, 0, 0);
            return t;
        }

        private DockPanel PathRow(string label, Func<string> get, Action<string> set)
        {
            var name = Make.Text(label);
            name.Width = 110;
            var path = new TextBlock { Text = get() ?? "(MySQL is not installed)", Foreground = Palette.AccentDark, TextTrimming = TextTrimming.PathSegmentEllipsis, VerticalAlignment = VerticalAlignment.Center };
            ToolTip.SetTip(path, path.Text);
            var change = new Button { Content = "Change...", IsEnabled = get() != null };
            change.Click += async (s, e) =>
            {
                var dir = await Dialogs.PickFolder(this, label, get());
                if (dir == null) return;
                set(dir);
                path.Text = dir;
                ToolTip.SetTip(path, dir);
            };
            DockPanel.SetDock(name, Dock.Left);
            DockPanel.SetDock(change, Dock.Right);
            return new DockPanel { Children = { name, change, path } };
        }

        private void AddService(StackPanel parent, ServiceBase svc, params (string Key, string Label, int Value)[] ports)
        {
            bool canInstall = Packages.CanInstall(svc.Tool);
            var use = Check(svc.Installed ? $"{svc.Title} {svc.Version}" : svc.Title + "  (not installed)", svc.Enabled && svc.Installed);
            use.IsEnabled = svc.Installed || canInstall;
            use.Width = 215;
            _use[svc] = use;
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { use } };
            foreach (var (key, label, value) in ports)
            {
                if (key == "SSLPort") row.Children.Add(_ssl);
                else if (label.Length > 0) row.Children.Add(Make.Text(label));
                var box = new NumericUpDown { Minimum = 1, Maximum = 65535, Value = value, Width = 92, FormatString = "0", ShowButtonSpinner = false };
                _ports[(svc.Key, key)] = box;
                row.Children.Add(box);
            }
            parent.Children.Add(row);
        }

        private string Problem()
        {
            var host = _hostname.Text?.Trim() ?? "";
            if (!host.Contains("{name}") || !VirtualHosts.IsValidHostname(host.Replace("{name}", "x")))
                return "The hostname needs the pattern {name}, for example {name}.test";
            if (_ports.Values.Any(p => p.Value == null)) return "Please fill in every port.";

            var used = from u in _use
                       where On(u.Value)
                       from p in _ports
                       where p.Key.Section == u.Key.Key && (p.Key.Key != "SSLPort" || On(_ssl))
                       select (Port: (int)p.Value.Value, Who: u.Key.Title + (p.Key.Key == "SSLPort" ? " (SSL)" : ""));
            var clash = used.GroupBy(x => x.Port).FirstOrDefault(g => g.Count() > 1);
            return clash == null ? null : $"{string.Join(" and ", clash.Select(c => c.Who))} both use port {clash.Key}.\n\nChange one of the ports, or untick one of them.";
        }

        private void Save()
        {
            var st = State.Settings;
            if (On(_atLogin) != st.RunAtStartup)
            {
                Env.SetRunAtStartup(On(_atLogin));
                st.RunAtStartup = On(_atLogin);
            }
            st.RunMinimized = On(_minimized);
            st.StartAllAutomatically = On(_startAll);
            Updater.CheckAutomatically = On(_updates);

            var host = _hostname.Text.Trim();
            WebConfigChanged = On(_vhosts) != st.AutoVirtualHosts || host != st.HostnameFormat || _docRoot != st.DocumentRoot || On(_ssl) != State.Apache.SslEnabled;
            st.AutoVirtualHosts = On(_vhosts);
            st.HostnameFormat = host;
            if (_docRoot != st.DocumentRoot) st.DocumentRoot = _docRoot;
            State.Apache.SslEnabled = On(_ssl);
            if (_dataDir != null && Path.TrimEndingDirectorySeparator(_dataDir) != Path.TrimEndingDirectorySeparator(State.MySql.DataDir)) NewDataDir = _dataDir;

            foreach (var (svc, box) in _use)
            {
                // Not installed and not ticked: keep its default, so it is on once it gets installed.
                if (svc.Installed || On(box)) svc.Enabled = On(box);
                if (On(box) && !svc.Installed) ToInstall.Add(svc.Tool);
            }
            foreach (var ((section, key), box) in _ports)
            {
                int value = (int)box.Value;
                var svc = _use.Keys.First(s => s.Key == section);
                bool unset = st.Get(section, key).Length == 0;
                if (st.GetInt(section, key, -1) == value || (unset && svc.Ports.Contains(value))) continue; // keep defaults out of the file
                if (section is "apache" or "nginx") WebConfigChanged = true;
                st.SetInt(section, key, value);
            }
        }
    }
}
