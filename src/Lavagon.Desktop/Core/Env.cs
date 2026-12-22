using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Lavagon.Core
{
    /// <summary>Environment (PATH etc.) that Lavagon gives to terminals, services and tools.</summary>
    public static class Env
    {
        private static string UserBin => Path.Combine(AppPaths.Usr, "bin");

        /// <summary>usr/bin/php always is the PHP version selected in the menu.</summary>
        public static void UpdateShims()
        {
            if (!Php.Installed) return;
            var link = new FileInfo(Path.Combine(UserBin, "php"));
            if (link.LinkTarget == Php.PhpExe) return;
            if (link.Exists && link.LinkTarget == null) return; // the user's own script
            link.Delete();
            File.CreateSymbolicLink(link.FullName, Php.PhpExe);
        }

        public static Dictionary<string, string> Variables()
        {
            try { UpdateShims(); } catch (Exception ex) { Log.Error(ex); }
            var path = new[] { UserBin }
                .Concat(new[] { App.MySql.ExePath, App.PostgreSql.ExePath, App.Mailpit.ExePath }.Where(e => e != null).Select(Path.GetDirectoryName)
                    .Where(d => !d.StartsWith("/usr/")))
                .Concat(Platform.SearchPath()).Distinct();
            var env = new Dictionary<string, string>
            {
                ["PATH"] = string.Join(":", path),
                ["LAVAGON_ROOT"] = AppPaths.Root,
                ["DOCUMENT_ROOT"] = App.Settings.DocumentRoot,
            };
            if (Php.Installed)
            {
                Php.EnsureIni();
                env["PHPRC"] = Php.IniDir;
            }
            return env;
        }

        // ---- Terminal -----------------------------------------------------------------------

        public static void OpenTerminal(string workDir = null) =>
            RunInTerminal("echo 'Lavagon terminal - PHP and the other tools are on PATH'\nexec \"${SHELL:-/bin/sh}\"", workDir ?? App.Settings.DocumentRoot);

        /// <summary>Runs a shell script in a new terminal window (terminals do not pass on our environment).</summary>
        public static void RunInTerminal(string script, string workDir)
        {
            var sb = new StringBuilder("#!/bin/sh\nrm -f \"$0\"\n");
            foreach (var kv in Variables()) sb.Append($"export {kv.Key}={Elevate.Quote(kv.Value)}\n");
            sb.Append($"cd {Elevate.Quote(workDir)}\nclear\n{script}\n");
            var file = Path.Combine(AppPaths.Tmp, $"terminal-{Guid.NewGuid():N}.command");
            Files.WritePrivate(file, sb.ToString(), Files.PrivateExecutable);

            if (Platform.IsMac) { Start("/usr/bin/open", "-a", "Terminal", file); return; }
            foreach (var (name, args) in new[]
            {
                ("x-terminal-emulator", new[] { "-e" }), ("ptyxis", new[] { "--" }), ("gnome-terminal", new[] { "--" }), ("kgx", new[] { "-e" }),
                ("konsole", new[] { "-e" }), ("xfce4-terminal", new[] { "-x" }), ("mate-terminal", new[] { "-x" }), ("tilix", new[] { "-e" }),
                ("kitty", Array.Empty<string>()), ("alacritty", new[] { "-e" }), ("foot", Array.Empty<string>()), ("xterm", new[] { "-e" }),
            })
            {
                var exe = Platform.Which(name);
                if (exe == null) continue;
                Start(exe, args.Append(file).ToArray());
                return;
            }
            File.Delete(file);
            throw new LavagonException("No terminal program was found. Install for example gnome-terminal, konsole or xterm.");
        }

        private static void Start(string exe, params string[] args)
        {
            var psi = new ProcessStartInfo(exe) { UseShellExecute = false };
            foreach (var a in args) psi.ArgumentList.Add(a);
            Process.Start(psi)?.Dispose();
        }

        /// <summary>Runs a command line (Quick app: composer, npm...) and reports its last lines when it fails.</summary>
        public static int RunVisible(string commandLine, string workDir, string title)
        {
            Log.Info(title + ": " + commandLine);
            var env = Variables();
            env["COMPOSER_NO_INTERACTION"] = "1";
            var r = Proc.Run("/bin/sh", new[] { "-c", commandLine }, workDir, 1800000, env);
            Log.Info(r.Output);
            if (!r.Ok) throw new LavagonException($"The command failed (exit code {r.ExitCode}):\n{commandLine}\n\n{LastLines(r.Output, 15)}");
            return r.ExitCode;
        }

        public static string LastLines(string text, int count) => string.Join("\n", text.Split('\n').TakeLast(count)).Trim();

        // ---- Shell profile (Tools > Path) ---------------------------------------------------

        private const string Begin = "# >>> Lavagon";
        private const string End = "# <<< Lavagon";

        private static string ProfileFile
        {
            get
            {
                var shell = Path.GetFileName(Environment.GetEnvironmentVariable("SHELL") ?? (Platform.IsMac ? "zsh" : "bash"));
                if (shell == "zsh") return Path.Combine(Platform.Home, ".zshrc");
                if (shell == "bash") return Path.Combine(Platform.Home, Platform.IsMac ? ".bash_profile" : ".bashrc");
                return Path.Combine(Platform.Home, ".profile");
            }
        }

        /// <summary>Puts usr/bin on PATH in the shell profile; returns the changed file.</summary>
        public static string AddToUserPath()
        {
            UpdateShims();
            var text = WithoutBlock(out var file);
            if (text.Length > 0 && !text.EndsWith('\n')) text += "\n";
            File.WriteAllText(file, text + $"{Begin}\nexport PATH={Elevate.Quote(UserBin)}:\"$PATH\"\n{End}\n");
            return file;
        }

        public static string RemoveFromUserPath()
        {
            var text = WithoutBlock(out var file);
            if (File.Exists(file)) File.WriteAllText(file, text);
            return file;
        }

        private static string WithoutBlock(out string file)
        {
            file = ProfileFile;
            var text = File.Exists(file) ? File.ReadAllText(file) : "";
            return Regex.Replace(text, Regex.Escape(Begin) + @"\n.*?" + Regex.Escape(End) + @"\n?", "", RegexOptions.Singleline);
        }

        // ---- Run at login ---------------------------------------------------------------------

        public static void SetRunAtStartup(bool enable)
        {
            var file = Platform.IsMac
                ? Path.Combine(Platform.Home, "Library/LaunchAgents/io.github.funwkwk.lavagon.plist")
                : Path.Combine(Platform.Home, ".config/autostart/lavagon.desktop");
            if (!enable) { File.Delete(file); return; }
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string Xml(string s) => System.Security.SecurityElement.Escape(s);
            string Desktop(string s) => "\"" + Regex.Replace(s, @"([""`$\\])", @"\$1").Replace("%", "%%") + "\"";
            File.WriteAllText(file, Platform.IsMac
                ? $@"<?xml version=""1.0"" encoding=""UTF-8""?>
<!DOCTYPE plist PUBLIC ""-//Apple//DTD PLIST 1.0//EN"" ""http://www.apple.com/DTDs/PropertyList-1.0.dtd"">
<plist version=""1.0"">
<dict>
  <key>Label</key><string>io.github.funwkwk.lavagon</string>
  <key>ProgramArguments</key>
  <array><string>{Xml(Platform.Executable)}</string><string>--root</string><string>{Xml(AppPaths.Root)}</string></array>
  <key>RunAtLoad</key><true/>
</dict>
</plist>
"
                : $"[Desktop Entry]\nType=Application\nName=Lavagon\nExec={Desktop(Platform.Executable)} --root {Desktop(AppPaths.Root)}\nIcon=lavagon\nTerminal=false\n");
        }
    }
}
