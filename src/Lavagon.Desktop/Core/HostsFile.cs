using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Lavagon.Core
{
    /// <summary>Keeps a Lavagon block in /etc/hosts. Only the lines between the markers are touched.</summary>
    public static class HostsFile
    {
        private const string Begin = "# >>> Lavagon (auto virtual hosts) - do not edit this block";
        private const string End = "# <<< Lavagon";
        private const string HostsPath = "/etc/hosts";

        public static void Sync(IEnumerable<string> hostnames)
        {
            try
            {
                var current = File.ReadAllText(HostsPath);
                var updated = ReplaceBlock(current, BuildBlock(hostnames));
                if (updated == current) return;

                var tmp = Path.Combine(AppPaths.Tmp, "hosts.new");
                File.WriteAllText(tmp, updated);
                // cp keeps the owner and permissions of the existing /etc/hosts.
                var script = $"cp {Elevate.Quote(tmp)} {HostsPath}";
                if (Platform.IsMac) script += " && dscacheutil -flushcache; killall -HUP mDNSResponder; true";
                var r = Elevate.Run(script, "Lavagon wants to add your sites to the hosts file.");
                if (r == null) Log.Info("hosts update cancelled at the password dialog");
                else if (!r.Ok) Log.Error("hosts update failed: " + r.Output);
                else Log.Info("hosts file updated");
            }
            catch (Exception ex)
            {
                Log.Error(ex); // never block a server start because of the hosts file
            }
        }

        public static string BuildBlock(IEnumerable<string> hostnames)
        {
            var hosts = hostnames.Where(VirtualHosts.IsValidHostname).Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(h => h, StringComparer.Ordinal).ToList();
            if (hosts.Count == 0) return "";
            var sb = new StringBuilder(Begin + "\n");
            foreach (var h in hosts) sb.Append($"127.0.0.1      {h}\n::1            {h}\n");
            return sb.Append(End + "\n").ToString();
        }

        public static string ReplaceBlock(string content, string block)
        {
            int b = content.IndexOf(Begin, StringComparison.Ordinal);
            int e = content.IndexOf(End, StringComparison.Ordinal);
            if (b >= 0 && e > b)
            {
                int after = e + End.Length;
                while (after < content.Length && (content[after] == '\r' || content[after] == '\n')) after++;
                content = content.Substring(0, b) + content.Substring(after);
            }
            if (block.Length == 0) return content;
            if (content.Length > 0 && !content.EndsWith('\n')) content += "\n";
            return content + block;
        }

        public static void EditAsAdmin() =>
            Env.RunInTerminal($"sudo \"${{EDITOR:-nano}}\" {HostsPath}", AppPaths.Root);
    }
}
