using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;

namespace Lavagon.Core.Services
{
    /// <summary>
    /// A server (Apache, MySQL, Redis...) installed by the package manager and run by Lavagon as the
    /// current user, with its own configuration in etc/ and data in data/. The system's own instance and
    /// configuration are never touched. The process id is kept in tmp/pids so Lavagon finds its services
    /// again after a restart.
    /// </summary>
    public abstract class ServiceBase
    {
        public abstract string Key { get; }
        public abstract string Title { get; }
        public virtual string Tool => Key;
        public virtual bool DefaultUse => false;

        /// <summary>Paths where the server program can be, best first.</summary>
        protected abstract IEnumerable<string> ExeCandidates { get; }
        protected virtual string[] VersionArgs => new[] { "--version" };

        public abstract int[] Ports { get; }
        public virtual string PortLabel => string.Join("/", Ports);

        public virtual string ActionLabel => null;
        public virtual void Action() { }

        /// <summary>How long to watch a freshly started process before declaring success.</summary>
        protected virtual int StartupCheckMs => 1000;
        protected virtual int StopSignal => Proc.SigTerm;
        protected virtual int StopTimeoutMs => 15000;

        /// <summary>Installed server programs, best first.</summary>
        public List<string> AllVersions
        {
            get
            {
                var seen = new HashSet<string>();
                return ExeCandidates.Where(File.Exists).Where(e => seen.Add(Platform.RealPath(e))).ToList();
            }
        }

        public string ExePath
        {
            get
            {
                var chosen = App.Settings.Get(Key, "Version");
                return chosen.Length > 0 && File.Exists(chosen) ? chosen : ExeCandidates.FirstOrDefault(File.Exists);
            }
        }

        public bool Installed => ExePath != null;

        /// <summary>Installation prefix: /usr or Homebrew's opt/{formula}.</summary>
        public virtual string Dir => Path.GetDirectoryName(Path.GetDirectoryName(ExePath));
        public string Version => VersionOf(ExePath);
        public string VersionOf(string exe) => Probe.Version(exe, VersionArgs);

        public bool Enabled
        {
            get => App.Settings.GetBool(Key, "Use", DefaultUse);
            set => App.Settings.SetBool(Key, "Use", value);
        }

        public void SelectVersion(string exe) => App.Settings.Set(Key, "Version", exe);

        protected int Port(string name, int def) => App.Settings.GetInt(Key, name, def);

        /// <summary>Everything the server prints; most servers also log here.</summary>
        public virtual string LogFile => Path.Combine(AppPaths.Logs, Key + ".log");

        // ---- Process tracking -----------------------------------------------------------

        private string PidFile => Path.Combine(AppPaths.PidDir, Key + ".pid");

        private int ReadPid()
        {
            try { return File.Exists(PidFile) ? int.Parse(File.ReadAllText(PidFile).Trim()) : 0; }
            catch { return 0; }
        }

        public bool IsRunning => ExePath != null && Proc.IsAlive(ReadPid(), ExePath);

        // ---- Lifecycle -----------------------------------------------------------------

        public void Start()
        {
            if (!Installed) throw new LavagonException($"{Title} is not installed.\n\nTick it in Menu > Preferences > Services & Ports to install it.");
            if (IsRunning) return;

            CheckPorts();
            Prepare();
            var p = Launch();
            File.WriteAllText(PidFile, p.Id.ToString());

            // Watch at least StartupCheckMs: some servers die a moment after binding their port.
            var start = DateTime.UtcNow;
            while (!p.HasExited)
            {
                var elapsed = (DateTime.UtcNow - start).TotalMilliseconds;
                if (elapsed >= StartupCheckMs && Ports.All(Net.IsListening)) { Log.Info($"{Title} started"); return; }
                if (elapsed > 30000)
                {
                    Stop();
                    throw new LavagonException($"{Title} did not answer on port {PortLabel} within 30 seconds.\n\n{Tail(LogFile)}".TrimEnd());
                }
                Thread.Sleep(150);
            }
            File.Delete(PidFile);
            OnStopped();
            throw new LavagonException($"{Title} could not start (exit code {p.ExitCode}).\n\n{Tail(LogFile)}".TrimEnd());
        }

        public void Stop()
        {
            Proc.Stop(ReadPid(), ExePath, StopSignal, StopTimeoutMs);
            File.Delete(PidFile);
            OnStopped();
            Log.Info($"{Title} stopped");
        }

        public void Restart()
        {
            Stop();
            Start();
        }

        /// <summary>Write configuration, initialize data directories, etc.</summary>
        protected virtual void Prepare() { }
        protected abstract Process Launch();
        protected virtual void OnStopped() { }

        protected Process StartService(params string[] args) =>
            Proc.StartService(ExePath, args, AppPaths.Root, LogFile, Env.Variables());

        private void CheckPorts()
        {
            foreach (var port in Ports)
            {
                if (port < Platform.FirstFreePort)
                    throw new LavagonException($"Linux only lets administrators use port {port} ({Title}).\n\n" +
                        "Use a port from 1024 up in Menu > Preferences > Services & Ports, or allow low ports for everyone:\n\n" +
                        $"sudo sysctl -w net.ipv4.ip_unprivileged_port_start={port}");
                if (!Net.IsListening(port)) continue;
                int owner = Net.PortOwner(port);
                throw new LavagonException($"Port {port} needed by {Title} is already in use by " +
                    (owner > 0 ? $"{Proc.NameOf(owner)} (PID {owner})." : "another program, maybe a system service.") +
                    "\n\nStop that program or change the port in Menu > Preferences > Services & Ports.");
            }
        }

        public static string Tail(string file, int lines = 15)
        {
            try
            {
                return File.Exists(file) ? string.Join("\n", File.ReadAllText(file).Split('\n').TakeLast(lines)).Trim() : "";
            }
            catch
            {
                return "";
            }
        }

        protected static void WriteIfChanged(string path, string content)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            if (!File.Exists(path) || File.ReadAllText(path) != content) File.WriteAllText(path, content);
        }

        protected static IEnumerable<string> Brew(string formula, string relative) => Platform.BrewKegs(formula).Select(k => Path.Combine(k, relative));

        protected static IEnumerable<string> SystemExe(params string[] names) =>
            Platform.IsLinux ? names.SelectMany(n => new[] { "/usr/sbin/" + n, "/usr/bin/" + n, "/usr/libexec/" + n }) : Enumerable.Empty<string>();
    }
}
