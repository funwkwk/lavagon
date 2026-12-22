using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Notifications;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Lavagon.Core;
using Lavagon.Core.Services;

namespace Lavagon.UI
{
    /// <summary>
    /// Main window, laid out like the Windows one: logo + Menu at the top, one row per service
    /// (switch, name/version, port, action) and the buttons at the bottom.
    /// </summary>
    public class MainWindow : Window
    {
        private class Row
        {
            public ServiceBase Service;
            public Switch Toggle;
            public TextBlock Name, Port;
            public Button Extra, Action;
            public bool? Ssl;
        }

        private readonly Action _shutdown;
        private readonly StackPanel _rowsPanel = new StackPanel { Margin = new Thickness(116, 18, 20, 0), Spacing = 14 };
        private readonly List<Row> _rows = new List<Row>();
        private readonly SetupPanel _setup;
        private readonly Button _startAll, _update;
        private readonly WindowNotificationManager _notifications;
        private readonly DispatcherTimer _timer;
        private string _signature, _busyText;
        private int _busy;
        private DateTime _nextUpdateCheck = DateTime.UtcNow.AddSeconds(15);
        private Updater.Release _release;

        public bool Exiting { get; private set; }

        public MainWindow(Action shutdown)
        {
            _shutdown = shutdown;
            Title = Program.Name;
            Width = 760;
            Height = 470;
            MinWidth = 600;
            MinHeight = 380;
            FontSize = 13;
            Background = Palette.Background;
            Icon = Logo.Icon(128);
            WindowStartupLocation = WindowStartupLocation.CenterScreen;

            var logo = Make.Link(new Image { Source = Logo.Render(192), Width = 54, Height = 54 }, "Lavagon on GitHub", () => Safe(() => Proc.OpenUrl(Program.HomePage)));
            var menu = Make.Link("Menu", null, () => { });
            menu.Click += (s, e) => ShowMenu(menu, PlacementMode.BottomEdgeAlignedLeft);
            _update = Make.Link("", "Open the download page", () => Safe(() => Proc.OpenUrl(_release.PageUrl)), Palette.Accent);
            _update.IsVisible = false;

            var left = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Children = { logo, menu } };
            menu.VerticalAlignment = VerticalAlignment.Top;
            menu.Margin = new Thickness(0, 6, 0, 0);
            var right = new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 6, 8, 0),
                Children =
                {
                    _update,
                    Make.Link($"[{Core.App.Settings.Profile}]", "Installed versions", () => Safe(() => Dialogs.Show(this, InstalledVersions()))),
                    Make.Link(new TextBlock { Text = "h", TextDecorations = TextDecorations.Underline }, "Edit the hosts file as administrator", () => Safe(HostsFile.EditAsAdmin), Palette.Red),
                    Make.Link(Icons.Create(Icons.Help, 20, Palette.Text), "Help", () => Safe(() => Proc.OpenUrl(Program.HomePage))),
                    Make.Link(Icons.Create(Icons.Gear, 20, Palette.Text), "Preferences", () => Safe(ShowPreferences)),
                },
            };
            var top = new DockPanel { Children = { left, right } };
            DockPanel.SetDock(left, Dock.Left);
            right.HorizontalAlignment = HorizontalAlignment.Right;
            DockPanel.SetDock(top, Dock.Top);

            _startAll = BottomButton("Start All", Icons.Start, "Start or stop all services", () => { if (AnyRunning) StopAll(); else StartAll(); });
            var bottom = new UniformGrid
            {
                Rows = 1, Margin = new Thickness(52, 0, 52, 28),
                Children =
                {
                    _startAll,
                    BottomButton("Web", Icons.Globe, "Start page", OpenWeb),
                    BottomButton("Database", Icons.Database, "Open HeidiSQL, logged in as root", () => Safe(OpenDatabase)),
                    BottomButton("Terminal", Icons.Terminal, "Open a terminal", () => Safe(() => Env.OpenTerminal())),
                    BottomButton("Root", Icons.Folder, "Document Root", () => Safe(() => Proc.Explore(Core.App.Settings.DocumentRoot))),
                },
            };
            DockPanel.SetDock(bottom, Dock.Bottom);

            _setup = new SetupPanel(this) { IsVisible = false };
            var center = new ScrollViewer { Content = new StackPanel { Children = { _rowsPanel, _setup } } };
            Content = new DockPanel { Children = { top, bottom, center } };
            center.PointerReleased += (s, e) =>
            {
                if (e.InitialPressMouseButton == Avalonia.Input.MouseButton.Right) ShowMenu(center, PlacementMode.Pointer);
            };

            _notifications = new WindowNotificationManager(this) { Position = NotificationPosition.BottomRight, MaxItems = 2 };
            _timer = new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, (s, e) => Tick());
            Rebuild();
            _timer.Start();
            if (Packages.Missing().Count > 0) _setup.IsVisible = true;
            else if (Core.App.Settings.StartAllAutomatically) Dispatcher.UIThread.Post(StartAll);
        }

        private static Button BottomButton(string text, string icon, string tip, Action click)
        {
            var b = new Button
            {
                Margin = new Thickness(4, 0), Padding = new Thickness(4, 5), HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Center, Background = Palette.ButtonFace, BorderBrush = Palette.ButtonBorder,
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(7), Content = IconText(icon, text),
            };
            ToolTip.SetTip(b, tip);
            b.Click += (s, e) => click();
            return b;
        }

        private static StackPanel IconText(string icon, string text) => new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 6,
            Children = { Icons.Create(icon, 17, icon is Icons.Start or Icons.Stop ? Palette.Accent : Palette.Text), Make.Text(text) },
        };

        private void ShowMenu(Control target, PlacementMode placement)
        {
            var menu = new ContextMenu { Placement = placement, PlacementTarget = target };
            foreach (var item in AppMenu.Build(this)) menu.Items.Add(item);
            menu.Open(target);
        }

        // ---- Window and lifetime --------------------------------------------------------

        public void ShowMain()
        {
            Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
        }

        protected override void OnClosing(WindowClosingEventArgs e)
        {
            if (!Exiting)
            {
                e.Cancel = true;
                if (e.CloseReason != WindowCloseReason.WindowClosing) ExitApp();
                else if (HasTray()) Hide();
                else WindowState = WindowState.Minimized; // GNOME has no tray: a hidden window could not be found again
            }
            base.OnClosing(e);
        }

        private static bool HasTray()
        {
            if (!Platform.IsLinux) return true;
            var gdbus = Platform.Which("gdbus");
            return gdbus != null && Proc.Run(gdbus, new[]
            {
                "call", "--session", "--dest", "org.freedesktop.DBus", "--object-path", "/org/freedesktop/DBus",
                "--method", "org.freedesktop.DBus.NameHasOwner", "org.kde.StatusNotifierWatcher",
            }, null, 3000).Output.Contains("true");
        }

        public async void ExitApp()
        {
            if (Exiting) return;
            Exiting = true;
            await RunAsync("Stopping...", StopServices);
            _timer.Stop();
            _shutdown();
        }

        private void Tick()
        {
            if (File.Exists(Program.ShowFile))
            {
                File.Delete(Program.ShowFile);
                ShowMain();
            }
            if (_busy == 0 && !_setup.Running && Signature() != _signature) Rebuild();
            else Refresh();
            if (DateTime.UtcNow >= _nextUpdateCheck)
            {
                _nextUpdateCheck = DateTime.UtcNow.AddHours(12);
                if (Updater.CheckAutomatically) CheckForUpdates(false);
            }
        }

        public void Notify(string text) =>
            _notifications.Show(new Notification(Program.Name, text, NotificationType.Information, TimeSpan.FromSeconds(5)));

        // ---- Rows -----------------------------------------------------------------------

        /// <summary>Changes when a component is installed, removed, enabled or switched.</summary>
        private static string Signature() =>
            string.Join("|", Core.App.Services.Select(s => s.Enabled ? s.ExePath : null)) + "|" + Php.PhpExe;

        public void Rebuild()
        {
            _signature = Signature();
            _rows.Clear();
            _rowsPanel.Children.Clear();
            foreach (var svc in Core.App.ActiveServices)
            {
                var row = new Row { Service = svc, Toggle = new Switch(), Name = Make.Text(""), Port = Make.Text("") };
                ToolTip.SetTip(row.Toggle, "Start / Stop " + svc.Title);
                Avalonia.Automation.AutomationProperties.SetName(row.Toggle, "Start / Stop " + svc.Title);
                row.Toggle.Clicked += () =>
                {
                    if (_busy > 0) return;
                    if (svc.IsRunning) _ = RunAsync("Stopping...", svc.Stop);
                    else _ = RunAsync("Starting...", svc.Start);
                };
                row.Action = Make.Link(svc.ActionLabel ?? "", null, () => _ = RunAsync(svc.ActionLabel + "...", svc.Action), Palette.AccentDark);
                if (svc is ApacheService) row.Extra = Make.Link(null, "SSL", ToggleSsl);
                if (svc is MailpitService mp)
                    row.Extra = Make.Link(Icons.Create(Icons.Mail, 17, Palette.AccentDark), $"Open Mailpit ({mp.WebUrl})", () => Safe(() => Proc.OpenUrl(mp.WebUrl)));

                var name = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Children = { row.Toggle, row.Name } };
                if (row.Extra != null) name.Children.Add(row.Extra);
                var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("270,110,*"), Height = 26, Children = { name, row.Port, row.Action } };
                Grid.SetColumn(row.Port, 1);
                Grid.SetColumn(row.Action, 2);
                _rowsPanel.Children.Add(grid);
                _rows.Add(row);
            }
            _setup.Refresh();
            Refresh();
        }

        private bool AnyRunning => _rows.Any(r => r.Service.IsRunning);

        public void Refresh()
        {
            foreach (var r in _rows)
            {
                bool running = r.Service.IsRunning;
                r.Toggle.On = running;
                r.Toggle.IsEnabled = _busy == 0;
                r.Name.Text = $"{r.Service.Title} {r.Service.Version}";
                r.Port.Text = r.Service.PortLabel;
                r.Action.IsVisible = running && r.Service.ActionLabel != null;
                r.Action.IsEnabled = _busy == 0;
                if (r.Service is ApacheService apache && r.Ssl != apache.SslEnabled)
                {
                    r.Ssl = apache.SslEnabled;
                    r.Extra.Content = Icons.Create(apache.SslEnabled ? Icons.LockClosed : Icons.LockOpen, 17, apache.SslEnabled ? Palette.Green : Palette.MutedText);
                    ToolTip.SetTip(r.Extra, apache.SslEnabled ? "SSL is enabled. Click to disable" : "SSL is disabled. Click to enable");
                }
            }

            bool any = AnyRunning;
            var label = _busy > 0 ? _busyText ?? "Working..." : any ? "Stop" : "Start All";
            if (!Equals(_startAll.Tag, label))
            {
                _startAll.Tag = label;
                _startAll.Content = _busy > 0 ? Make.Text(label) : IconText(any ? Icons.Stop : Icons.Start, label);
            }
            _startAll.IsEnabled = _busy == 0 && _rows.Count > 0;
            _startAll.Opacity = _rows.Count > 0 ? 1 : 0.5; // the icon keeps its color when the button is disabled
            Title = $"{Program.Name} v{Program.Version} [{Core.App.Settings.Profile}]{(Php.Installed ? " php-" + Php.Version : "")}  {AppPaths.Root}";
        }

        // ---- Actions --------------------------------------------------------------------

        /// <summary>Runs work in the background, shows errors, then refreshes. True when it succeeded.</summary>
        public async Task<bool> RunAsync(string busyText, Action work)
        {
            _busy++;
            _busyText = busyText;
            Refresh();
            Exception error = null;
            try { await Task.Run(work); }
            catch (Exception ex) { error = ex; }
            _busy--;
            Refresh();
            if (error == null) return true;
            if (Exiting) Log.Error(error);
            else await ShowError(error);
            return false;
        }

        private Task ShowError(Exception ex)
        {
            ShowMain(); // a dialog needs a visible owner
            return Dialogs.Error(this, ex);
        }

        public async void Safe(Action action)
        {
            try { action(); }
            catch (Exception ex) { await ShowError(ex); }
        }

        public async void Safe(Func<Task> action)
        {
            try { await action(); }
            catch (Exception ex) { await ShowError(ex); }
        }

        public void StartAll()
        {
            var services = Core.App.ActiveServices.ToList();
            if (_busy > 0 || services.Count == 0) return;
            _ = RunAsync("Starting...", () =>
            {
                var errors = new List<string>();
                foreach (var svc in services)
                {
                    try { svc.Start(); }
                    catch (LavagonException ex) { errors.Add(ex.Message); }
                    catch (Exception ex) { Log.Error(ex); errors.Add($"{svc.Title}: {ex.Message}"); }
                }
                if (errors.Count > 0) throw new LavagonException(string.Join("\n\n----------\n\n", errors));
            });
        }

        public void StopAll()
        {
            if (_busy == 0) _ = RunAsync("Stopping...", StopServices);
        }

        private static void StopServices()
        {
            foreach (var svc in Enumerable.Reverse(Core.App.Services).Where(s => s.IsRunning))
                try { svc.Stop(); } catch (Exception ex) { Log.Error(ex); }
        }

        public void RestartWebServers() => _ = RunAsync("Reloading...", RestartWebServersNow);

        public static void RestartWebServersNow()
        {
            if (Core.App.Apache.IsRunning) Core.App.Apache.Restart();
            if (Core.App.Nginx.IsRunning) Core.App.Nginx.Restart();
        }

        public void ToggleSsl()
        {
            var apache = Core.App.Apache;
            apache.SslEnabled = !apache.SslEnabled;
            if (apache.IsRunning) _ = RunAsync("Reloading...", apache.Restart);
            else Refresh();
        }

        public void OpenWeb() => Safe(() =>
        {
            StartPage.Ensure();
            int port = Core.App.Apache.Enabled && Core.App.Apache.Installed ? Core.App.Apache.HttpPort : Core.App.Nginx.HttpPort;
            Proc.OpenUrl("http://localhost" + (port == 80 ? "" : ":" + port) + "/");
        });

        private async Task OpenDatabase()
        {
            var mysql = Core.App.MySql;
            if (!mysql.Installed) throw new LavagonException("MySQL is not installed. Tick it in Menu > Preferences > Services & Ports.");
            bool terminal = HeidiSql.Program == null && !HeidiSql.CanDownload;
            if (HeidiSql.Program == null && HeidiSql.CanDownload)
            {
                var answer = await Dialogs.Show(this, $"HeidiSQL is not installed yet.\n\nDownload HeidiSQL {HeidiSql.Version} ({HeidiSql.Size}) from github.com/HeidiSQL?", "Download", "Use terminal", "Cancel");
                if (answer is null or "Cancel") return;
                terminal = answer == "Use terminal";
                if (!terminal && !await RunAsync("Downloading...", HeidiSql.Download)) return;
            }
            if (!mysql.IsRunning && !await RunAsync($"Starting {mysql.Title}...", mysql.Start)) return;
            if (terminal) mysql.OpenClient();
            else HeidiSql.Open(mysql.TcpPort, mysql.RootPassword);
        }

        public async Task ShowPreferences()
        {
            ShowMain();
            var dlg = new PreferencesWindow();
            if (!await dlg.ShowDialog<bool>(this)) return;
            Rebuild();
            if (dlg.NewDataDir != null) await ChangeDataDir(dlg.NewDataDir);
            if (dlg.ToInstall.Count > 0) await _setup.Install(dlg.ToInstall);
            if (dlg.WebConfigChanged) await RunAsync("Reloading...", RestartWebServersNow);
        }

        /// <summary>Switches MySQL to another data directory, optionally with a copy of the databases (the old folder stays).</summary>
        private async Task ChangeDataDir(string newDir)
        {
            var mysql = Core.App.MySql;
            var oldDir = mysql.DataDir;
            bool copy = false;
            if (MySqlService.HasFiles(oldDir) && !MySqlService.HasFiles(newDir))
            {
                var answer = await Dialogs.Show(this, $"Copy your current databases to the new folder?\n\n{newDir}\n\nThe old folder stays as a backup.", "Copy", "Start empty", "Cancel");
                if (answer is null or "Cancel") return;
                copy = answer == "Copy";
            }
            bool wasRunning = mysql.IsRunning;
            bool ok = await RunAsync(copy ? "Copying..." : "Switching...", () =>
            {
                if (wasRunning) mysql.Stop();
                try
                {
                    if (copy) Archives.CopyDirectory(oldDir, newDir);
                    mysql.DataDir = newDir;
                }
                finally
                {
                    if (wasRunning) mysql.Start();
                }
            });
            if (ok) Notify($"{mysql.Title} now uses {newDir}");
        }

        public void ShowSetup()
        {
            _setup.IsVisible = true;
            _setup.Refresh();
        }

        public async void CheckForUpdates(bool manual)
        {
            try
            {
                _release = await Updater.CheckAsync();
                _update.IsVisible = _release != null;
                if (_release != null) _update.Content = $"Lavagon {_release.Version} is available";
                else if (manual) await Dialogs.Show(this, $"You have the latest version of Lavagon ({Program.Version}).");
            }
            catch (Exception ex)
            {
                Log.Error(ex);
                if (manual) await Dialogs.Show(this, "Could not check for updates:\n\n" + ex.Message);
            }
        }

        private static string InstalledVersions()
        {
            var lines = Core.App.Services.Where(s => s.Installed).Select(s => $"{s.Title} {s.Version}\n{s.ExePath}").ToList();
            if (Php.Installed) lines.Insert(0, $"PHP {Php.Version}\n{Php.PhpExe}");
            return lines.Count == 0 ? "Nothing is installed yet." : string.Join("\n\n", lines);
        }
    }
}
