using System;
using System.Text.RegularExpressions;

namespace Lavagon.Core
{
    public static partial class Net
    {
        /// <summary>PID of the process listening on a TCP port (0 if unknown).</summary>
        public static int PortOwner(int port)
        {
            try
            {
                var r = Proc.Run("netstat.exe", "-ano -p TCP", Environment.SystemDirectory, 10000);
                foreach (var line in r.Output.Split('\n'))
                {
                    var m = Regex.Match(line, @"^\s*TCP\s+\S+:(\d+)\s+\S+\s+LISTENING\s+(\d+)", RegexOptions.IgnoreCase);
                    if (m.Success && int.Parse(m.Groups[1].Value) == port) return int.Parse(m.Groups[2].Value);
                }
            }
            catch
            {
                // ignored
            }
            return 0;
        }
    }
}
