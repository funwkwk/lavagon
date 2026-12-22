using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Lavagon.Core
{
    /// <summary>
    /// Installs components with the system's package manager: Homebrew on macOS, apt / dnf / pacman on
    /// Linux. Mailpit is not packaged by Linux distributions and comes from its GitHub releases.
    /// </summary>
    public static class Packages
    {
        /// <summary>What a fresh Lavagon needs.</summary>
        public static readonly string[] BaseTools = { "apache", "php", "mysql", "mailpit", "composer" };

        private const string Download = "(download)";

        private class Manager
        {
            public string Name, Program;
            public Dictionary<string, string> Packages;
        }

        private static readonly Manager Brew = new Manager
        {
            Name = "Homebrew", Program = "brew",
            Packages = new Dictionary<string, string>
            {
                ["apache"] = "httpd", ["php"] = "php", ["mysql"] = "mysql@8.4", ["nginx"] = "nginx", ["postgresql"] = "postgresql@17",
                ["mongodb"] = "mongodb/brew/mongodb-community", ["redis"] = "redis", ["memcached"] = "memcached", ["mailpit"] = "mailpit",
                ["composer"] = "composer",
            },
        };

        private static readonly Manager[] LinuxManagers =
        {
            new Manager
            {
                Name = "apt", Program = "apt-get",
                Packages = new Dictionary<string, string>
                {
                    ["apache"] = "apache2",
                    ["php"] = "php-fpm php-cli php-mysql php-sqlite3 php-pgsql php-curl php-gd php-intl php-mbstring php-xml php-zip php-bcmath",
                    // MariaDB: Ubuntu's AppArmor profile keeps its MySQL package out of the home folder.
                    ["mysql"] = "mariadb-server", ["nginx"] = "nginx", ["postgresql"] = "postgresql", ["redis"] = "redis-server",
                    ["memcached"] = "memcached", ["mailpit"] = Download, ["composer"] = "composer",
                },
            },
            new Manager
            {
                Name = "dnf", Program = "dnf",
                Packages = new Dictionary<string, string>
                {
                    ["apache"] = "httpd mod_ssl",
                    ["php"] = "php-fpm php-cli php-mysqlnd php-pdo php-pgsql php-gd php-intl php-mbstring php-xml php-bcmath php-opcache",
                    ["mysql"] = "mariadb-server", ["nginx"] = "nginx", ["postgresql"] = "postgresql-server", ["redis"] = "redis",
                    ["memcached"] = "memcached", ["mailpit"] = Download, ["composer"] = "composer",
                },
            },
            new Manager
            {
                Name = "pacman", Program = "pacman",
                Packages = new Dictionary<string, string>
                {
                    ["apache"] = "apache", ["php"] = "php php-fpm php-gd php-sqlite php-pgsql", ["mysql"] = "mariadb", ["nginx"] = "nginx",
                    ["postgresql"] = "postgresql", ["redis"] = "valkey", ["memcached"] = "memcached", ["mailpit"] = Download,
                    ["composer"] = "composer",
                },
            },
        };

        private static Manager Current => Platform.IsLinux
            ? LinuxManagers.FirstOrDefault(m => Platform.Which(m.Program) != null)
            : Platform.BrewPrefix != null ? Brew : null;

        /// <summary>"Homebrew", "apt"... or null when there is no supported package manager.</summary>
        public static string ManagerName => Current?.Name;

        public static bool CanInstall(string tool) => Current?.Packages.ContainsKey(tool) == true;

        public static bool IsInstalled(string tool)
        {
            if (tool == "php") return Php.Installed;
            if (tool == "composer") return Platform.Which("composer") != null;
            return App.Services.Any(s => s.Tool == tool && s.Installed);
        }

        /// <summary>Base components that are missing; Nginx instead of Apache is fine too.</summary>
        public static List<string> Missing() =>
            BaseTools.Where(t => !IsInstalled(t) && !(t == "apache" && App.Nginx.Installed)).ToList();

        private static List<string> PackageNames(IEnumerable<string> tools) =>
            tools.Select(t => Current.Packages[t]).Where(p => p != Download).SelectMany(p => p.Split(' ')).ToList();

        /// <summary>The package a tool comes from, in short: "mysql@8.4", "php-fpm"...</summary>
        public static string PackageName(string tool) =>
            Current?.Packages.TryGetValue(tool, out var names) != true ? "" : names == Download ? "GitHub" : names.Split(' ')[0];

        /// <summary>The command that Install() runs, to show before the user agrees.</summary>
        public static string Describe(IEnumerable<string> tools)
        {
            if (Current == null) return "";
            var list = tools.Where(CanInstall).ToList();
            var names = string.Join(" ", PackageNames(list));
            var lines = new List<string>();
            if (names.Length > 0)
                lines.Add(Current == Brew ? "brew install " + names : Current.Name == "pacman" ? "pacman -S " + names : Current.Program + " install " + names);
            if (list.Any(t => Current.Packages[t] == Download)) lines.Add("Mailpit from github.com/axllent/mailpit");
            return string.Join("\n", lines);
        }

        /// <summary>Installs the tools; returns false when the user cancelled the password dialog.</summary>
        public static bool Install(IEnumerable<string> tools, Action<string> progress)
        {
            var manager = Current ?? throw new LavagonException(NoManagerText);
            var list = tools.Where(t => CanInstall(t) && !IsInstalled(t)).ToList();
            var names = PackageNames(list);
            if (names.Count > 0)
            {
                progress($"Installing with {manager.Name}...");
                RunResult r;
                if (manager == Brew)
                {
                    r = Proc.Run(Platform.BrewPrefix + "/bin/brew", names.Prepend("install"), Platform.Home, 3600000,
                        new Dictionary<string, string>
                        {
                            ["PATH"] = string.Join(":", Platform.SearchPath()), ["NONINTERACTIVE"] = "1", ["HOMEBREW_NO_ENV_HINTS"] = "1",
                        }, onLine: progress);
                }
                else
                {
                    r = Elevate.Run(LinuxScript(manager, list, names), "Install " + string.Join(", ", list), 3600000, progress);
                    if (r == null) return false;
                }
                Log.Info(r.Output);
                if (!r.Ok) throw new LavagonException($"{manager.Name} could not install the components:\n\n{Env.LastLines(r.Output, 15)}");
            }
            if (list.Any(t => manager.Packages[t] == Download)) DownloadMailpit(progress);
            return true;
        }

        public static string NoManagerText => Platform.IsMac
            ? "Lavagon installs its components with Homebrew, which is not installed yet.\n\nInstall it from https://brew.sh and try again."
            : "No supported package manager (apt, dnf or pacman) was found.\n\nInstall Apache or Nginx, PHP with php-fpm, and MariaDB yourself; Lavagon finds them.";

        private static string LinuxScript(Manager manager, List<string> tools, List<string> names)
        {
            var packages = string.Join(" ", names);
            switch (manager.Name)
            {
                case "dnf":
                    // Newer Fedora and RHEL ship Valkey instead of Redis.
                    var others = string.Join(" ", names.Where(n => n != "redis"));
                    var script = others.Length > 0 ? $"dnf install -y {others}" : "true";
                    return names.Contains("redis") ? script + " && (dnf install -y valkey || dnf install -y redis)" : script;
                case "pacman":
                    return $"pacman -S --needed --noconfirm {packages}";
                default:
                    // Debian starts every server right after installing it, on the ports Lavagon wants to use.
                    // Only the packages installed here are switched off; Lavagon runs its own instances.
                    var units = tools.Select(t => t switch
                    {
                        "apache" => "apache2 apache-htcacheclean", "mysql" => "mariadb", "nginx" => "nginx", "postgresql" => "postgresql",
                        "redis" => "redis-server", "memcached" => "memcached", "php" => "$(ls /lib/systemd/system | grep '^php.*-fpm.service$')", _ => null,
                    }).Where(u => u != null);
                    return "export DEBIAN_FRONTEND=noninteractive; apt-get update; apt-get install -y " + packages +
                           " || exit 1; for u in " + string.Join(" ", units) + "; do systemctl disable --now \"$u\" || true; done";
            }
        }

        private static void DownloadMailpit(Action<string> progress)
        {
            progress("Downloading Mailpit...");
            var arch = RuntimeInformation.OSArchitecture == Architecture.Arm64 ? "arm64" : "amd64";
            var json = Archives.Http.GetStringAsync("https://api.github.com/repos/axllent/mailpit/releases/latest").GetAwaiter().GetResult();
            using var doc = JsonDocument.Parse(json);
            var asset = doc.RootElement.GetProperty("assets").EnumerateArray()
                .First(a => a.GetProperty("name").GetString() == $"mailpit-linux-{arch}.tar.gz");
            var bytes = Archives.Http.GetByteArrayAsync(asset.GetProperty("browser_download_url").GetString()).GetAwaiter().GetResult();

            var expected = asset.TryGetProperty("digest", out var d) ? Regex.Match(d.GetString() ?? "", "[0-9a-f]{64}").Value : "";
            if (expected.Length > 0 && !expected.Equals(Convert.ToHexString(SHA256.HashData(bytes)), StringComparison.OrdinalIgnoreCase))
                throw new LavagonException("The Mailpit download is damaged (SHA-256 mismatch). Please try again.");

            var file = Path.Combine(AppPaths.Tmp, "mailpit.tar.gz");
            File.WriteAllBytes(file, bytes);
            Archives.Extract(file, Path.Combine(AppPaths.Bin, "mailpit"));
            File.Delete(file);
        }
    }
}
