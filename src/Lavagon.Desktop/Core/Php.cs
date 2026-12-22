using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Lavagon.Core
{
    /// <summary>
    /// PHP versions installed by the package manager. A version is usable when it has php-fpm. Each one
    /// gets its own etc/php/{major.minor}/php.ini, a copy of the system's php.ini that Lavagon may change;
    /// the package manager's conf.d files (extensions) are still read by PHP itself.
    /// </summary>
    public static class Php
    {
        /// <summary>Enabled in a fresh php.ini when installed but not loaded by the system (Arch Linux).</summary>
        private static readonly string[] DefaultExtensions =
        {
            "bcmath", "bz2", "curl", "exif", "fileinfo", "gd", "gettext", "iconv", "intl", "mbstring", "mysqli", "openssl",
            "pdo_mysql", "pdo_pgsql", "pdo_sqlite", "pgsql", "sqlite3", "sodium", "zip", "xsl",
        };

        private static List<(string Cli, string Fpm)> _found;
        private static DateTime _foundAt;
        private static readonly object Sync = new object();

        private static List<(string Cli, string Fpm)> Found()
        {
            lock (Sync)
            {
                if (_found != null && (DateTime.UtcNow - _foundAt).TotalSeconds < 2) return _found;
                var list = new List<(string Cli, string Fpm)>();
                void Add(string cli, string fpm)
                {
                    if (!File.Exists(cli) || !File.Exists(fpm)) return;
                    var real = Platform.RealPath(fpm);
                    if (list.All(x => Platform.RealPath(x.Fpm) != real)) list.Add((cli, fpm));
                }

                if (Platform.IsLinux)
                {
                    foreach (var sbin in new[] { "/usr/sbin", "/usr/bin" }.Where(Directory.Exists))
                        foreach (var fpm in Directory.GetFiles(sbin, "php-fpm*"))
                        {
                            var m = Regex.Match(Path.GetFileName(fpm), @"^php-fpm(\d+\.\d+|-legacy)?$");
                            if (m.Success) Add("/usr/bin/php" + m.Groups[1].Value, fpm);
                        }
                    if (Directory.Exists("/opt/remi"))
                        foreach (var d in Directory.GetDirectories("/opt/remi", "php*"))
                            Add(d + "/root/usr/bin/php", d + "/root/usr/sbin/php-fpm");
                }
                foreach (var keg in Platform.BrewKegs("php")) Add(keg + "/bin/php", keg + "/sbin/php-fpm");

                _foundAt = DateTime.UtcNow;
                return _found = list.OrderBy(x => VersionOf(x.Cli)).ToList();
            }
        }

        private static System.Version VersionOf(string cli) =>
            System.Version.TryParse(Probe.Version(cli, "-n", "-v"), out var v) ? v : new System.Version(0, 0);

        private static (string Cli, string Fpm) Current
        {
            get
            {
                var all = Found();
                var chosen = App.Settings.Get("php", "Version");
                var match = all.FirstOrDefault(x => x.Cli == chosen);
                return match.Cli != null ? match : all.LastOrDefault();
            }
        }

        /// <summary>Paths of the php programs, oldest version first.</summary>
        public static List<string> All => Found().Select(x => x.Cli).ToList();
        public static string Folder => PhpExe;
        public static string PhpExe => Current.Cli;
        public static string FpmExe => Current.Fpm;
        public static bool Installed => PhpExe != null;
        public static string Dir => Path.GetDirectoryName(PhpExe);
        public static string Version => Probe.Version(PhpExe, "-n", "-v");
        public static System.Version VersionNumber => VersionOf(PhpExe);
        public static string Label(string cli) => $"PHP {Probe.Version(cli, "-n", "-v")}  ({cli})";

        public static string IniDir => Path.Combine(AppPaths.Etc, "php", Versions.MajorMinor(Version) is { Length: > 0 } v ? v : "none");
        public static string IniPath => Path.Combine(IniDir, "php.ini");

        public static void Select(string cli)
        {
            App.Settings.Set("php", "Version", cli);
            Env.UpdateShims();
        }

        public static void CheckRuntime()
        {
            if (!Installed) throw new LavagonException("PHP (with php-fpm) is not installed.\n\nUse Menu > Install missing components.");
            if (Version.Length == 0) throw new LavagonException($"{PhpExe} cannot run on this computer.\n\n" + Probe.Output(PhpExe, "-n", "-v"));
        }

        // ---- php.ini ------------------------------------------------------------------------

        public static void EnsureIni()
        {
            if (!Installed) return;
            if (File.Exists(IniPath)) { UpdateMail(); return; }
            Directory.CreateDirectory(IniDir);

            // PHPRC would point at the file we are about to create.
            var source = Proc.Run(PhpExe, new[] { "-r", "echo php_ini_loaded_file();" }, null, 15000,
                new Dictionary<string, string> { ["PHPRC"] = "" }).Output;
            var lines = new List<string> { "; PHP settings used by Lavagon (Menu > PHP > php.ini)." };
            if (File.Exists(source)) lines.AddRange(File.ReadAllLines(source));

            foreach (var d in new[] { "upload", "sessions" }) Directory.CreateDirectory(Path.Combine(AppPaths.Tmp, d));
            SetDirective(lines, "memory_limit", "512M");
            SetDirective(lines, "post_max_size", "2G");
            SetDirective(lines, "upload_max_filesize", "2G");
            SetDirective(lines, "max_execution_time", "600");
            SetDirective(lines, "max_input_time", "600");
            SetDirective(lines, "max_input_vars", "5000");
            SetDirective(lines, "display_errors", "On");
            SetDirective(lines, "date.timezone", Quote(LocalTimeZone()));
            SetDirective(lines, "upload_tmp_dir", Quote(Path.Combine(AppPaths.Tmp, "upload")));
            SetDirective(lines, "session.save_path", Quote(Path.Combine(AppPaths.Tmp, "sessions")));
            File.WriteAllLines(IniPath, lines);
            UpdateMail();

            var loaded = LoadedExtensions();
            var missing = AvailableExtensions().Where(e => DefaultExtensions.Contains(e) && !loaded.Contains(e)).ToList();
            if (missing.Count == 0) return;
            foreach (var e in missing) SetExtensionInLines(lines = File.ReadAllLines(IniPath).ToList(), e, true, save: true);
            // A fresh php.ini must start cleanly: switch off what cannot load here.
            foreach (var e in FailingExtensions())
            {
                SetExtensionInLines(File.ReadAllLines(IniPath).ToList(), e, false, save: true);
                Log.Info($"PHP {Version}: {e} cannot load, left disabled");
            }
        }

        /// <summary>mail() goes to Mailpit.</summary>
        private static void UpdateMail()
        {
            var mailpit = App.Mailpit.ExePath;
            if (mailpit == null) return;
            var value = Quote($"{mailpit} sendmail --smtp-addr 127.0.0.1:{App.Mailpit.SmtpPort}");
            if (GetDirective("sendmail_path") == value.Trim('"')) return;
            var lines = File.ReadAllLines(IniPath).ToList();
            SetDirective(lines, "sendmail_path", value);
            File.WriteAllLines(IniPath, lines);
        }

        private static RunResult Modules() =>
            Proc.Run(PhpExe, new[] { "-c", IniPath, "-d", "display_startup_errors=1", "-d", "error_reporting=-1", "-m" }, null, 30000);

        private static HashSet<string> LoadedExtensions()
        {
            var set = Modules().Output.Split('\n').Select(l => l.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (set.Contains("Zend OPcache")) set.Add("opcache");
            return set;
        }

        public static List<string> FailingExtensions() =>
            Regex.Matches(Modules().Output, @"(?:Unable to load dynamic library|Failed loading) '?([^'\s:]+)", RegexOptions.IgnoreCase)
                .Select(m => Path.GetFileNameWithoutExtension(m.Groups[1].Value)).Distinct().ToList();

        private static string ExtensionDir =>
            Proc.Run(PhpExe, new[] { "-r", "echo ini_get('extension_dir');" }, null, 15000).Output;

        private static List<string> AvailableExtensions()
        {
            var dir = ExtensionDir;
            if (!Directory.Exists(dir)) return new List<string>();
            return Directory.GetFiles(dir, "*.so").Select(Path.GetFileNameWithoutExtension).OrderBy(e => e, StringComparer.Ordinal).ToList();
        }

        /// <summary>Installed extension modules. Locked: enabled by the package manager's own configuration.</summary>
        public static List<(string Name, bool On, bool Locked)> Extensions()
        {
            EnsureIni();
            var loaded = LoadedExtensions();
            var lines = File.ReadAllLines(IniPath);
            return AvailableExtensions().Select(e =>
            {
                bool ours = lines.Any(l => { var m = ExtensionRegex(e).Match(l); return m.Success && m.Groups[1].Value.Length == 0; });
                bool on = loaded.Contains(e);
                return (e, on, on && !ours);
            }).ToList();
        }

        /// <summary>Enable/disable an extension. Returns an error text when it was enabled but cannot load.</summary>
        public static string SetExtension(string name, bool enable)
        {
            EnsureIni();
            SetExtensionInLines(File.ReadAllLines(IniPath).ToList(), name, enable, save: true);
            return enable && FailingExtensions().Contains(name, StringComparer.OrdinalIgnoreCase)
                ? $"PHP {Version} could not load the extension '{name}'."
                : null;
        }

        private static Regex ExtensionRegex(string name) =>
            new Regex(@"^\s*(;?)\s*(zend_)?extension\s*=\s*""?(?:[^""]*/)?" + Regex.Escape(name) + @"(?:\.so)?""?\s*(;.*)?$", RegexOptions.IgnoreCase);

        private static void SetExtensionInLines(List<string> lines, string name, bool enable, bool save)
        {
            bool zend = name == "opcache" || name.StartsWith("xdebug");
            var line = (zend ? "zend_extension=" : "extension=") + name;
            var rx = ExtensionRegex(name);
            bool done = false;
            for (int i = 0; i < lines.Count; i++)
            {
                var m = rx.Match(lines[i]);
                if (!m.Success) continue;
                if (enable && !done) { lines[i] = line; done = true; }
                else if (m.Groups[1].Value.Length == 0) lines[i] = ";" + lines[i].TrimStart();
            }
            if (enable && !done) lines.Add(line);
            if (save) File.WriteAllLines(IniPath, lines);
        }

        /// <summary>Set "key = value": replace the active line, else the last commented one, else append.</summary>
        private static void SetDirective(List<string> lines, string key, string value)
        {
            int idx = lines.FindIndex(l => Regex.IsMatch(l, @"^\s*" + Regex.Escape(key) + @"\s*=", RegexOptions.IgnoreCase));
            if (idx < 0) idx = lines.FindLastIndex(l => Regex.IsMatch(l, @"^\s*;\s*" + Regex.Escape(key) + @"\s*=", RegexOptions.IgnoreCase));
            var line = $"{key} = {value}";
            if (idx >= 0) lines[idx] = line; else lines.Add(line);
        }

        public static string GetDirective(string key)
        {
            if (!File.Exists(IniPath)) return "";
            foreach (var l in File.ReadAllLines(IniPath))
            {
                var m = Regex.Match(l, @"^\s*" + Regex.Escape(key) + @"\s*=\s*(.*)$", RegexOptions.IgnoreCase);
                if (m.Success) return m.Groups[1].Value.Trim().Trim('"');
            }
            return "";
        }

        public static void UpdateDirective(string key, string value)
        {
            EnsureIni();
            var lines = File.ReadAllLines(IniPath).ToList();
            SetDirective(lines, key, value);
            File.WriteAllLines(IniPath, lines);
        }

        private static string Quote(string s) => "\"" + s + "\"";

        public static string LocalTimeZone()
        {
            var id = TimeZoneInfo.Local.Id;
            return Regex.IsMatch(id, @"^[A-Za-z_]+(/[A-Za-z0-9_\-+]+)+$") ? id : "UTC";
        }
    }
}
