using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Avalonia.Controls;
using Lavagon.Core;
using Lavagon.Core.Services;
using State = Lavagon.Core.App;

namespace Lavagon.UI
{
    /// <summary>The Lavagon menu; rebuilt every time it opens so it always shows what is installed.</summary>
    public class AppMenu
    {
        private readonly MainWindow _w;

        private AppMenu(MainWindow window) => _w = window;

        public static IEnumerable<Control> Build(MainWindow window) => new AppMenu(window).Items();

        private IEnumerable<Control> Items()
        {
            yield return Www();
            if (State.Apache.Installed) yield return ApacheMenu();
            if (Php.Installed) yield return PhpMenu();
            if (State.MySql.Installed) yield return MySqlMenu();
            if (State.Nginx.Installed) yield return NginxMenu();
            foreach (var svc in new ServiceBase[] { State.PostgreSql, State.MongoDb, State.Redis, State.Memcached })
                if (svc.Installed) yield return Sub(svc.Title, VersionMenu(svc), Item("Log", () => Proc.Edit(svc.LogFile)));
            if (State.Mailpit.Installed) yield return MailpitMenu();
            yield return Tools();
            yield return QuickAppMenu();
            yield return new Separator();
            if (Packages.Missing().Count > 0) yield return Item("Install missing components...", _w.ShowSetup);
            yield return Item("Preferences...", () => _w.Safe(_w.ShowPreferences));
            yield return Item("Check for updates...", () => _w.CheckForUpdates(true));
            yield return Item("Quit", _w.ExitApp);
        }

        // ---- helpers --------------------------------------------------------------------

        private static string Esc(string text) => text.Replace("_", "__"); // "_" marks the access key

        private MenuItem Item(string text, Action click, bool enabled = true, bool? check = null, bool radio = false)
        {
            var mi = new MenuItem { Header = Esc(text), IsEnabled = enabled };
            if (check != null)
            {
                mi.ToggleType = radio ? MenuItemToggleType.Radio : MenuItemToggleType.CheckBox;
                mi.IsChecked = check.Value;
            }
            if (click != null) mi.Click += (s, e) => _w.Safe(click);
            return mi;
        }

        private MenuItem Ask(string text, Func<Task> click, bool enabled = true)
        {
            var mi = new MenuItem { Header = Esc(text), IsEnabled = enabled };
            mi.Click += (s, e) => _w.Safe(click);
            return mi;
        }

        private static MenuItem Sub(string text, params Control[] children)
        {
            var mi = new MenuItem { Header = Esc(text) };
            foreach (var c in children.Where(c => c != null)) mi.Items.Add(c);
            return mi;
        }

        private MenuItem Dir(string label, string path) => Item("dir: " + label, () => Proc.Explore(path));

        private MenuItem VersionMenu(ServiceBase svc)
        {
            var current = svc.ExePath;
            return Sub("Version", svc.AllVersions.Select(exe => (Control)Item($"{svc.VersionOf(exe)}  ({exe})", () => SwitchVersion(svc, exe), check: exe == current, radio: true)).ToArray());
        }

        private void SwitchVersion(ServiceBase svc, string exe)
        {
            bool wasRunning = svc.IsRunning;
            _ = _w.RunAsync("Switching...", () =>
            {
                if (wasRunning) svc.Stop();
                svc.SelectVersion(exe);
                if (wasRunning) svc.Start();
            });
        }

        // ---- www ------------------------------------------------------------------------

        private MenuItem Www()
        {
            var mi = new MenuItem { Header = "www" };
            foreach (var p in VirtualHosts.Projects())
            {
                var url = VirtualHosts.Url(p);
                mi.Items.Add(Sub(p.Name,
                    Item($"Visit site  ({url})", () => Proc.OpenUrl(url)),
                    Item("Show in file manager", () => Proc.Explore(p.Dir)),
                    Item("Terminal", () => Env.OpenTerminal(p.Dir))));
            }
            if (mi.Items.Count > 0) mi.Items.Add(new Separator());
            var root = State.Settings.DocumentRoot;
            mi.Items.Add(Item($"Document Root  ({root})", () => Proc.Explore(root)));
            mi.Items.Add(Ask("Change Document Root...", async () =>
            {
                var dir = await Dialogs.PickFolder(_w, "Select the new Document Root", root);
                if (dir == null) return;
                State.Settings.DocumentRoot = dir;
                _w.RestartWebServers();
            }));
            return mi;
        }

        // ---- Web servers and PHP --------------------------------------------------------

        private MenuItem ApacheMenu()
        {
            var apache = State.Apache;
            return Sub("Apache",
                VersionMenu(apache),
                new Separator(),
                Item("httpd.conf (generated, read only)", () => Proc.Edit(apache.ConfFile), File.Exists(apache.ConfFile)),
                Item("custom.conf", () => Proc.Edit(apache.CustomConf)),
                Dir("sites-enabled", apache.SitesDir),
                Dir("logs", AppPaths.Logs),
                new Separator(),
                Sub("SSL",
                    Item("Enabled", _w.ToggleSsl, check: apache.SslEnabled),
                    Ask("Trust the Lavagon CA...", async () =>
                    {
                        string note = null;
                        if (await _w.RunAsync("Working...", () => note = Certificates.TrustCa()) && note != null) await Dialogs.Show(_w, note);
                    }),
                    Dir("ssl", Certificates.Dir)),
                Item("Reload", () => _ = _w.RunAsync("Reloading...", apache.Restart), apache.IsRunning));
        }

        private MenuItem NginxMenu()
        {
            var nginx = State.Nginx;
            return Sub("Nginx",
                VersionMenu(nginx),
                new Separator(),
                Item("nginx.conf (generated, read only)", () => Proc.Edit(nginx.ConfFile), File.Exists(nginx.ConfFile)),
                Item("custom.conf", () => Proc.Edit(nginx.CustomConf)),
                Dir("sites-enabled", nginx.SitesDir),
                Dir("logs", AppPaths.Logs),
                Item("Reload", () => _ = _w.RunAsync("Reloading...", nginx.Restart), nginx.IsRunning));
        }

        private MenuItem PhpMenu()
        {
            var versions = Php.All.Select(cli => (Control)Item(Php.Label(cli), () => _ = _w.RunAsync("Switching...", () =>
            {
                Php.Select(cli);
                Php.EnsureIni();
                MainWindow.RestartWebServersNow();
            }), check: cli == Php.PhpExe, radio: true));

            return Sub("PHP",
                Sub("Version", versions.ToArray()),
                new Separator(),
                Item("php.ini", () => { Php.EnsureIni(); Proc.Edit(Php.IniPath); }),
                ExtensionsMenu(),
                Sub("Quick settings",
                    QuickSetting("memory_limit", "128M", "256M", "512M", "1G", "-1"),
                    QuickSetting("upload_max_filesize", "8M", "64M", "256M", "1G", "2G"),
                    QuickSetting("post_max_size", "8M", "64M", "256M", "1G", "2G"),
                    QuickSetting("max_execution_time", "30", "120", "300", "600", "0"),
                    QuickSetting("display_errors", "On", "Off"),
                    QuickSetting("short_open_tag", "On", "Off")),
                Item("php-fpm log", () => Proc.Edit(Path.Combine(AppPaths.Logs, "php-fpm.log"))));
        }

        /// <summary>Filled when it opens: finding the extensions runs PHP.</summary>
        private MenuItem ExtensionsMenu()
        {
            var menu = Sub("Extensions", Item("Loading...", null, false));
            bool loaded = false;
            menu.SubmenuOpened += async (s, e) =>
            {
                if (loaded) return;
                loaded = true;
                List<(string Name, bool On, bool Locked)> list;
                try { list = await Task.Run(Php.Extensions); }
                catch (Exception ex) { Log.Error(ex); return; }
                menu.Items.Clear();
                foreach (var (name, on, locked) in list)
                    menu.Items.Add(Item(locked ? name + "  (enabled by the system)" : name, () => _ = _w.RunAsync("Working...", () =>
                    {
                        var problem = Php.SetExtension(name, !on);
                        if (problem != null)
                        {
                            Php.SetExtension(name, false);
                            throw new LavagonException(problem + "\n\nThe extension was left disabled.");
                        }
                        MainWindow.RestartWebServersNow();
                    }), !locked, check: on));
                if (list.Count == 0) menu.Items.Add(Item("All extensions are built in", null, false));
            };
            return menu;
        }

        private MenuItem QuickSetting(string key, params string[] values)
        {
            var current = Php.GetDirective(key);
            return Sub(key + (current.Length > 0 ? $"  [{current}]" : ""), values.Select(v => (Control)Item(v, () =>
            {
                Php.UpdateDirective(key, v);
                _w.RestartWebServers();
            }, check: v.Equals(current, StringComparison.OrdinalIgnoreCase), radio: true)).ToArray());
        }

        // ---- MySQL ----------------------------------------------------------------------

        private MenuItem MySqlMenu()
        {
            var my = State.MySql;
            var backup = Path.Combine(AppPaths.Root, "backup");
            return Sub(my.Title,
                VersionMenu(my),
                new Separator(),
                Item("my.ini", () => Proc.Edit(my.IniFile)),
                Ask("Create database...", async () =>
                {
                    var name = await Dialogs.Prompt(_w, "Create database", "Database name");
                    if (string.IsNullOrEmpty(name)) return;
                    if (!Regex.IsMatch(name, @"^[A-Za-z0-9_\-\$]+$")) throw new LavagonException("The name is not valid!");
                    var r = my.Sql($"CREATE DATABASE `{name}` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;");
                    if (!r.Ok) throw new LavagonException($"Could not create database {name}. Reason:\n{r.Output}");
                    _w.Notify("Created database " + name);
                }, my.IsRunning),
                Ask("Change root password...", async () =>
                {
                    var pwd = await Dialogs.Prompt(_w, "Change root password", "New password (leave empty for no password)", password: true);
                    if (pwd == null) return;
                    my.ChangeRootPassword(pwd);
                    _w.Notify("Changed the root password");
                }, my.IsRunning),
                Ask("Copy root password", async () =>
                {
                    if (my.RootPassword.Length > 0) await _w.Clipboard.SetTextAsync(my.RootPassword);
                    _w.Notify(my.RootPassword.Length > 0 ? "The root password has been copied to the clipboard" : "The root password is empty");
                }),
                Ask("Backup all databases", async () =>
                {
                    Directory.CreateDirectory(backup);
                    var file = Path.Combine(backup, $"all-databases-{DateTime.Now:yyyyMMdd-HHmmss}.sql");
                    if (await _w.RunAsync("Backing up...", () => my.Backup(file))) _w.Notify("All databases have been backed up to " + file);
                }, my.IsRunning),
                my.LegacyAuthApplies
                    ? Item("Legacy authentication (for PHP < 7.4)", () => _ = _w.RunAsync("Restarting...", () => my.SetLegacyAuth(!my.LegacyAuth)),
                        my.LegacyAuthAvailable && my.IsRunning, check: my.LegacyAuth)
                    : null,
                new Separator(),
                Dir("data", my.DataDir),
                Dir("backup", backup));
        }

        // ---- Others ---------------------------------------------------------------------

        private MenuItem MailpitMenu()
        {
            var mp = State.Mailpit;
            return Sub("Mailpit",
                Item($"Web UI  ({mp.WebUrl})", () => Proc.OpenUrl(mp.WebUrl), mp.IsRunning),
                Item($"SMTP: 127.0.0.1:{mp.SmtpPort} (PHP's mail() already uses it)", null, false),
                VersionMenu(mp));
        }

        private MenuItem Tools() => Sub("Tools",
            Sub("Path",
                Ask("Add Lavagon's PHP to PATH", () => Dialogs.Show(_w, $"Changed {Env.AddToUserPath()}.\n\nNew terminals use the PHP version selected in Lavagon.")),
                Ask("Remove it from PATH", () => Dialogs.Show(_w, $"Changed {Env.RemoveFromUserPath()}."))),
            Item("Edit hosts file (administrator)", HostsFile.EditAsAdmin),
            Item("Terminal", () => Env.OpenTerminal()),
            new Separator(),
            Item("lavagon.ini", () => Proc.Edit(AppPaths.ConfigFile)),
            Item("lavagon.log", () => Proc.Edit(Path.Combine(AppPaths.Logs, "lavagon.log"))),
            Dir("lavagon", AppPaths.Root),
            Dir("etc", AppPaths.Etc),
            Dir("logs", AppPaths.Logs));

        private MenuItem QuickAppMenu()
        {
            var mi = new MenuItem { Header = "Quick app" };
            foreach (var r in QuickApp.Recipes()) mi.Items.Add(Ask(r.Name, () => CreateQuickApp(r)));
            mi.Items.Add(new Separator());
            mi.Items.Add(Item("Configuration", () => Proc.Edit(AppPaths.SitesFile)));
            return mi;
        }

        private async Task CreateQuickApp(QuickApp.Recipe recipe)
        {
            var name = await Dialogs.Prompt(_w, "Quick app: " + recipe.Name, "Project name", recipe.Name.ToLowerInvariant().Replace(" ", "") + "1");
            if (string.IsNullOrEmpty(name)) return;
            if (!QuickApp.IsValidName(name)) throw new LavagonException("The name is not valid!");
            string created = null;
            bool ok = await _w.RunAsync("Creating...", () =>
            {
                created = QuickApp.Create(recipe, name);
                MainWindow.RestartWebServersNow();
            });
            if (!ok) return;
            var project = VirtualHosts.Projects().FirstOrDefault(p => p.Name == name);
            if (project == null) return;
            var url = VirtualHosts.Url(project);
            if (await Dialogs.Show(_w, $"Created {name}!\n\n{created}\n\n{url}", "Visit site", "Close") == "Visit site") Proc.OpenUrl(url);
        }
    }
}
