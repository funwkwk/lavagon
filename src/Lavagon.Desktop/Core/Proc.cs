using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Lavagon.Core
{
    public class RunResult
    {
        public int ExitCode;
        public string Output;
        public bool TimedOut;
        public bool Ok => ExitCode == 0 && !TimedOut;
    }

    /// <summary>Process helpers: start background services, run tools and capture output, stop processes.</summary>
    public static class Proc
    {
        public const int SigInt = 2, SigKill = 9, SigTerm = 15;

        [DllImport("libc", EntryPoint = "kill", SetLastError = true)]
        private static extern int SendSignal(int pid, int signal);

        /// <summary>Starts a server with its output appended to a log file; the process id is the server's own.</summary>
        public static Process StartService(string exe, IEnumerable<string> args, string workDir, string logFile,
            IDictionary<string, string> env = null)
        {
            var log = new FileInfo(logFile);
            if (log.Exists && log.Length > 5 * 1024 * 1024) log.Delete();

            var psi = new ProcessStartInfo("/bin/sh") { UseShellExecute = false, WorkingDirectory = workDir };
            // "exec" replaces the shell, so p.Id is the server and not a wrapper.
            foreach (var a in new[] { "-c", "log=$1; shift; exec \"$@\" >>\"$log\" 2>&1 </dev/null", "sh", logFile, exe }.Concat(args))
                psi.ArgumentList.Add(a);
            ApplyEnv(psi, env);
            Log.Info($"start: {exe} {string.Join(" ", args)}");
            return Process.Start(psi);
        }

        public static RunResult Run(string exe, IEnumerable<string> args, string workDir = null, int timeoutMs = 60000,
            IDictionary<string, string> env = null, string input = null, Action<string> onLine = null)
        {
            var psi = new ProcessStartInfo(exe)
            {
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                WorkingDirectory = workDir ?? AppPaths.Root,
            };
            foreach (var a in args) psi.ArgumentList.Add(a);
            ApplyEnv(psi, env);

            var output = new StringBuilder();
            void Collect(string line)
            {
                if (line == null) return;
                lock (output) output.AppendLine(line);
                onLine?.Invoke(line);
            }

            using var p = new Process { StartInfo = psi };
            p.OutputDataReceived += (s, e) => Collect(e.Data);
            p.ErrorDataReceived += (s, e) => Collect(e.Data);
            p.Start();
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            try
            {
                if (input != null) p.StandardInput.Write(input);
                p.StandardInput.Close();
            }
            catch (IOException) { /* the program ended without reading its input */ }

            if (!p.WaitForExit(timeoutMs))
            {
                try { p.Kill(true); } catch { /* already gone */ }
                lock (output) return new RunResult { ExitCode = -1, TimedOut = true, Output = output.ToString() };
            }
            p.WaitForExit(); // flush async readers
            return new RunResult { ExitCode = p.ExitCode, Output = output.ToString().Trim() };
        }

        private static void ApplyEnv(ProcessStartInfo psi, IDictionary<string, string> env)
        {
            if (env == null) return;
            foreach (var kv in env) psi.Environment[kv.Key] = kv.Value;
        }

        [DllImport("libproc", EntryPoint = "proc_pidpath")]
        private static extern int ProcPidPath(int pid, byte[] buffer, uint size);

        /// <summary>
        /// The program file a process runs, from the kernel, or null. Process.ProcessName is no use here:
        /// Nginx and Redis overwrite their command line, which .NET takes the name from.
        /// </summary>
        private static string ProgramOf(int pid)
        {
            if (Platform.IsLinux)
            {
                var path = new FileInfo($"/proc/{pid}/exe").LinkTarget;
                const string deleted = " (deleted)"; // the package was upgraded meanwhile
                return path != null && path.EndsWith(deleted) ? path[..^deleted.Length] : path;
            }
            if (!Platform.IsMac) return null;
            var buffer = new byte[4096];
            int length = ProcPidPath(pid, buffer, (uint)buffer.Length);
            return length > 0 ? Encoding.UTF8.GetString(buffer, 0, length) : null;
        }

        /// <summary>Is this process alive and (still) the program at exe? Process ids are reused after a reboot.</summary>
        public static bool IsAlive(int pid, string exe = null)
        {
            if (pid <= 0) return false;
            try
            {
                using var p = Process.GetProcessById(pid);
                if (p.HasExited) return false;
                if (exe == null) return true;
                // A link name (mysqld -> mariadbd) and its target both count.
                var name = Path.GetFileName(ProgramOf(pid)) ?? p.ProcessName;
                return name == Path.GetFileName(exe) || name == Path.GetFileName(Platform.RealPath(exe));
            }
            catch
            {
                return false;
            }
        }

        public static bool WaitForExit(int pid, int timeoutMs)
        {
            var until = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (DateTime.UtcNow < until)
            {
                if (!IsAlive(pid)) return true;
                Thread.Sleep(100);
            }
            return !IsAlive(pid);
        }

        /// <summary>Asks a server to shut down; kills it with its children when it does not within the timeout.</summary>
        public static void Stop(int pid, string exe, int signal = SigTerm, int timeoutMs = 15000)
        {
            if (!IsAlive(pid, exe)) return;
            SendSignal(pid, signal);
            if (WaitForExit(pid, timeoutMs)) return;
            Log.Error($"{Path.GetFileName(exe)} (PID {pid}) did not stop in time and was killed");
            try
            {
                using var p = Process.GetProcessById(pid);
                p.Kill(true);
                p.WaitForExit(5000);
            }
            catch { /* it just ended */ }
        }

        public static string NameOf(int pid)
        {
            try
            {
                using var p = Process.GetProcessById(pid);
                return p.ProcessName;
            }
            catch
            {
                return "PID " + pid;
            }
        }

        // ---- Desktop helpers ------------------------------------------------------------

        private static void Open(params string[] args)
        {
            var opener = Platform.IsMac ? "/usr/bin/open" : Platform.Which("xdg-open");
            if (opener == null) throw new LavagonException($"xdg-open was not found (package xdg-utils).\n\nOpen this yourself:\n{args.Last()}");
            try
            {
                var psi = new ProcessStartInfo(opener) { UseShellExecute = false };
                foreach (var a in args) psi.ArgumentList.Add(a);
                Process.Start(psi)?.Dispose();
            }
            catch (Exception ex)
            {
                throw new LavagonException($"Could not open {args.Last()}\n{ex.Message}");
            }
        }

        public static void OpenUrl(string url) => Open(url);

        public static void Explore(string dir)
        {
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            Open(dir);
        }

        /// <summary>Open a text file in the configured editor, else in the desktop's text editor.</summary>
        public static void Edit(string file)
        {
            if (!File.Exists(file))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllText(file, "");
            }
            var configured = App.Settings.Editor;
            if (!string.IsNullOrWhiteSpace(configured))
            {
                if (Platform.IsMac && configured.EndsWith(".app")) { Open("-a", configured, file); return; }
                var exe = File.Exists(configured) ? configured : Platform.Which(configured);
                if (exe != null) { Process.Start(new ProcessStartInfo(exe) { ArgumentList = { file } })?.Dispose(); return; }
            }
            if (Platform.IsMac) { Open("-t", file); return; }
            var editor = Platform.Which("gnome-text-editor", "gedit", "kate", "kwrite", "mousepad", "xed", "pluma", "code");
            if (editor != null) Process.Start(new ProcessStartInfo(editor) { ArgumentList = { file } })?.Dispose();
            else Open(file);
        }
    }
}
