using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace Lavagon.Core
{
    /// <summary>
    /// The Database button: HeidiSQL (portable, bin\heidisql) with a saved "Lavagon.MySQL" session that
    /// points at Lavagon's MySQL / MariaDB, opened straight into the server's database list.
    /// </summary>
    public static class HeidiSql
    {
        public const string SessionName = "Lavagon.MySQL";

        public static string Exe => Components.HeidiSqlExe;
        public static bool Installed => File.Exists(Exe);
        private static string SettingsFile => Path.Combine(Path.GetDirectoryName(Exe), "portable_settings.txt");

        /// <summary>
        /// Adds or updates the Lavagon.MySQL session in HeidiSQL's portable_settings.txt
        /// ("key&lt;|||&gt;type&lt;|||&gt;value" lines; type 1 = text, 3 = number). Other sessions stay as they are.
        /// The password is not stored here: it is passed on the command line when HeidiSQL starts.
        /// </summary>
        public static void EnsureSession(int port)
        {
            var prefix = $"Servers\\{SessionName}\\";
            var values = new List<(string Key, int Type, string Value)>
            {
                ("Host", 1, "127.0.0.1"),
                ("User", 1, "root"),
                ("Port", 1, port.ToString()),
                ("NetType", 3, "0"),            // MariaDB or MySQL (TCP/IP)
                ("Library", 1, "libmariadb.dll"),
                ("WindowsAuth", 3, "0"),
                ("LoginPrompt", 3, "0"),
                ("Compressed", 3, "0"),
                ("Databases", 1, ""),
                ("Comment", 1, "Created by Lavagon"),
            };

            var lines = File.Exists(SettingsFile) ? File.ReadAllLines(SettingsFile, Encoding.UTF8).ToList() : new List<string>();
            bool Is(string line, string key) => line.StartsWith(key + "<|||>", StringComparison.OrdinalIgnoreCase);

            if (!lines.Any(l => Is(l, prefix + "SessionCreated")))
                lines.Add($"{prefix}SessionCreated<|||>1<|||>{DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            foreach (var (key, type, value) in values)
            {
                var line = $"{prefix}{key}<|||>{type}<|||>{value}";
                int i = lines.FindIndex(l => Is(l, prefix + key));
                if (i >= 0) lines[i] = line; else lines.Add(line);
            }
            int last = lines.FindIndex(l => Is(l, "LastActiveSession"));
            var active = $"LastActiveSession<|||>1<|||>{SessionName}";
            if (last >= 0) lines[last] = active; else lines.Insert(0, active);

            File.WriteAllLines(SettingsFile, lines, new UTF8Encoding(false));
        }

        /// <summary>Opens HeidiSQL connected to the Lavagon.MySQL session.</summary>
        public static void Open(int port, string password)
        {
            if (!Installed) throw new LavagonException("HeidiSQL is not installed in " + Path.GetDirectoryName(Exe));
            // HeidiSQL rewrites its settings file when it closes: only edit it while no copy is running.
            if (!IsRunning) EnsureSession(port);
            var args = $"-d=\"{SessionName}\" -h=127.0.0.1 -u=root -P={port}";
            if (!string.IsNullOrEmpty(password)) args += $" -p=\"{password.Replace("\"", "\\\"")}\"";
            Process.Start(new ProcessStartInfo(Exe, args) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(Exe) })?.Dispose();
        }

        private static bool IsRunning
        {
            get
            {
                foreach (var p in Process.GetProcessesByName("heidisql"))
                {
                    try
                    {
                        if (string.Equals(p.MainModule?.FileName, Exe, StringComparison.OrdinalIgnoreCase)) return true;
                    }
                    catch { /* other user */ }
                    finally { p.Dispose(); }
                }
                return false;
            }
        }
    }
}
