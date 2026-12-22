using System;
using System.Collections.Concurrent;
using System.IO;
using System.Text.RegularExpressions;

namespace Lavagon.Core
{
    /// <summary>Asks programs for their version, once per file (package upgrades are noticed).</summary>
    public static class Probe
    {
        private static readonly ConcurrentDictionary<string, string> Cache = new ConcurrentDictionary<string, string>();

        /// <summary>First line block printed by e.g. "httpd -v"; "" when the program cannot run.</summary>
        public static string Output(string exe, params string[] args)
        {
            if (exe == null) return "";
            var real = Platform.RealPath(exe);
            var key = $"{exe}|{real}|{File.GetLastWriteTimeUtc(real).Ticks}|{string.Join(" ", args)}";
            return Cache.GetOrAdd(key, _ =>
            {
                try { return Proc.Run(exe, args, null, 15000).Output; }
                catch (Exception ex) { Log.Error(ex); return ""; }
            });
        }

        public static string Version(string exe, params string[] args)
        {
            if (exe == null) return "";
            // Paths in the output can contain other numbers (/opt/homebrew/opt/mysql@8.4/bin/mysqld).
            var text = Regex.Replace(Output(exe, args), @"/\S*/\S*", " ");
            return Regex.Match(text, @"\d+(\.\d+)+").Value;
        }
    }
}
