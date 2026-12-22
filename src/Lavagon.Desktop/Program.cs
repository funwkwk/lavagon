using System;
using System.IO;
using System.Reflection;
using Avalonia;
using Lavagon.Core;
using Lavagon.UI;

namespace Lavagon
{
    internal static class Program
    {
        public const string Name = "Lavagon";
        public const string HomePage = "https://github.com/funwkwk/lavagon";
        public static readonly string Version = typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>().InformationalVersion;

        /// <summary>A second start writes this file; the running Lavagon then shows its window.</summary>
        public static string ShowFile => Path.Combine(AppPaths.Tmp, "show");

        [STAThread]
        private static int Main(string[] args)
        {
            string root = null;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--root" && i + 1 < args.Length) root = args[++i];
                else if (args[i] == "--version") { Console.WriteLine($"{Name} {Version}"); return 0; }
            }
            if (!OperatingSystem.IsWindows() && Environment.IsPrivilegedProcess)
            {
                Console.Error.WriteLine("Do not run Lavagon as root: MySQL, PostgreSQL and php-fpm refuse to start. Lavagon asks for your password when it needs it.");
                return 1;
            }

            root ??= Environment.GetEnvironmentVariable("LAVAGON_ROOT") ?? Platform.DefaultRoot;
            AppPaths.Init(Path.GetFullPath(root));

            FileStream instance;
            try { instance = new FileStream(Path.Combine(AppPaths.Tmp, "lavagon.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
            catch (IOException)
            {
                File.WriteAllText(ShowFile, "");
                return 0;
            }

            using (instance)
            {
                File.Delete(ShowFile);
                Core.App.Init();
                AppDomain.CurrentDomain.UnhandledException += (s, e) => Log.Error(e.ExceptionObject as Exception);
                return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args, Avalonia.Controls.ShutdownMode.OnExplicitShutdown);
            }
        }

        public static AppBuilder BuildAvaloniaApp() =>
            AppBuilder.Configure<DesktopApp>().UsePlatformDetect().WithInterFont().With(new MacOSPlatformOptions { ShowInDock = true });
    }
}
