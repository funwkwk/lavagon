namespace Lavagon.Core
{
    /// <summary>Runs a shell script as administrator with the system's own password dialog.</summary>
    public static class Elevate
    {
        /// <summary>Returns null when the user cancelled the password dialog.</summary>
        public static RunResult Run(string script, string reason, int timeoutMs = 600000, System.Action<string> onLine = null)
        {
            RunResult r;
            if (Platform.IsMac)
            {
                var source = $"do shell script {AppleString(script)} with prompt {AppleString(reason)} with administrator privileges";
                r = Proc.Run("/usr/bin/osascript", new[] { "-e", source }, null, timeoutMs, onLine: onLine);
                return !r.Ok && r.Output.Contains("(-128)") ? null : r;
            }

            var pkexec = Platform.Which("pkexec");
            if (pkexec == null)
                throw new LavagonException("Administrator rights are needed, but pkexec (polkit) is not installed.\n\nRun this in a terminal instead:\n\nsudo sh -c " + Quote(script));
            r = Proc.Run(pkexec, new[] { "/bin/sh", "-c", script }, null, timeoutMs, onLine: onLine);
            if (r.ExitCode == 126) return null; // dialog dismissed
            if (r.ExitCode == 127)
                throw new LavagonException("Administrator rights were not granted (no polkit agent, or not authorized).\n\nRun this in a terminal instead:\n\nsudo sh -c " + Quote(script));
            return r;
        }

        /// <summary>Quote for /bin/sh.</summary>
        public static string Quote(string s) => "'" + s.Replace("'", "'\\''") + "'";

        private static string AppleString(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
    }
}
