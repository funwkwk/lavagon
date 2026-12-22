using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Lavagon.Core
{
    /// <summary>What differs between macOS and Linux: folders, PATH, Homebrew, low ports.</summary>
    public static class Platform
    {
        public static bool IsMac => OperatingSystem.IsMacOS();
        public static bool IsLinux => OperatingSystem.IsLinux();
        public static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        public static string DefaultRoot => Path.Combine(Home, "lavagon");

        private static readonly string[] BrewPrefixes = { "/opt/homebrew", "/usr/local", "/home/linuxbrew/.linuxbrew" };

        /// <summary>Homebrew's prefix, or null without Homebrew.</summary>
        public static string BrewPrefix => BrewPrefixes.FirstOrDefault(p => File.Exists(p + "/bin/brew"));

        /// <summary>Apps started from Finder or a desktop menu get a minimal PATH: always add the usual folders.</summary>
        public static List<string> SearchPath()
        {
            var brew = BrewPrefix;
            var dirs = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator)
                .Concat(brew == null ? Array.Empty<string>() : new[] { brew + "/bin", brew + "/sbin" })
                .Concat(new[] { "/usr/local/bin", "/usr/local/sbin", "/usr/bin", "/bin", "/usr/sbin", "/sbin" });
            return dirs.Where(d => d.Length > 0).Distinct().ToList();
        }

        /// <summary>Full path of the first program found on the search path, or null.</summary>
        public static string Which(params string[] names) =>
            names.SelectMany(n => SearchPath().Select(d => Path.Combine(d, n))).FirstOrDefault(File.Exists);

        /// <summary>{brew}/opt/{formula} and {brew}/opt/{formula}@{version}: stable paths that survive upgrades.</summary>
        public static IEnumerable<string> BrewKegs(string formula)
        {
            var opt = BrewPrefix == null ? null : BrewPrefix + "/opt";
            if (opt == null || !Directory.Exists(opt)) return Enumerable.Empty<string>();
            return Directory.GetDirectories(opt, formula + "@*").OrderByDescending(d => d, StringComparer.Ordinal)
                .Prepend(Path.Combine(opt, formula)).Where(Directory.Exists);
        }

        /// <summary>The file a chain of symbolic links ends at.</summary>
        public static string RealPath(string path)
        {
            try
            {
                var parent = Path.GetDirectoryName(path);
                if (string.IsNullOrEmpty(parent)) return path;
                var full = Path.Combine(RealPath(parent), Path.GetFileName(path));
                FileSystemInfo info = Directory.Exists(full) ? new DirectoryInfo(full) : new FileInfo(full);
                var target = info.LinkTarget;
                return target == null ? full : RealPath(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(full), target)));
            }
            catch
            {
                return path;
            }
        }

        /// <summary>macOS lets every user listen on port 80; Linux only from ip_unprivileged_port_start (normally 1024).</summary>
        public static int FirstFreePort
        {
            get
            {
                if (!IsLinux) return 1;
                try { return int.Parse(File.ReadAllText("/proc/sys/net/ipv4/ip_unprivileged_port_start").Trim()); }
                catch { return 1024; }
            }
        }

        public static int DefaultHttpPort => FirstFreePort <= 80 ? 80 : 8080;
        public static int DefaultHttpsPort => FirstFreePort <= 443 ? 443 : 8443;

        /// <summary>The program to start Lavagon with (for autostart).</summary>
        public static string Executable
        {
            get
            {
                // An AppImage runs from a temporary mount (APPDIR); the file the user starts is APPIMAGE.
                var image = Environment.GetEnvironmentVariable("APPIMAGE");
                var mount = Environment.GetEnvironmentVariable("APPDIR");
                bool inImage = IsLinux && !string.IsNullOrEmpty(image) && !string.IsNullOrEmpty(mount) && Environment.ProcessPath.StartsWith(mount.TrimEnd('/') + "/");
                return inImage ? image : Environment.ProcessPath;
            }
        }
    }
}
