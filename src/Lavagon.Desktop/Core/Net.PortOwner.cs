using System.Text.RegularExpressions;

namespace Lavagon.Core
{
    public static partial class Net
    {
        /// <summary>PID of the process listening on a TCP port (0 if unknown, e.g. it belongs to another user).</summary>
        public static int PortOwner(int port)
        {
            try
            {
                var lsof = Platform.Which("lsof");
                if (lsof != null)
                {
                    var r = Proc.Run(lsof, new[] { "-nP", "-t", "-iTCP:" + port, "-sTCP:LISTEN" }, null, 10000);
                    var m = Regex.Match(r.Output, @"^\d+", RegexOptions.Multiline);
                    if (m.Success) return int.Parse(m.Value);
                }
                var ss = Platform.Which("ss");
                if (ss != null)
                {
                    var r = Proc.Run(ss, new[] { "-ltnpH", "sport = :" + port }, null, 10000);
                    var m = Regex.Match(r.Output, @"pid=(\d+)");
                    if (m.Success) return int.Parse(m.Groups[1].Value);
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
