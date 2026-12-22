using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace Lavagon.Core
{
    /// <summary>
    /// The Database button: HeidiSQL, opened with a connection to Lavagon's MySQL / MariaDB. On Apple silicon Lavagon can
    /// download it into bin/heidisql; on Linux it is used when it is installed. There is no build for Intel Macs or macOS 14.
    /// </summary>
    public static class HeidiSql
    {
        public const string Version = "12.23";
        public const string Size = "22 MB";
        public const string SessionName = "Lavagon.MySQL";
        private const string Url = "https://github.com/HeidiSQL/HeidiSQL/releases/download/v12.23/heidisql_12.23_macos_app.zip";
        private const string Sha256 = "ed80ff307b18c1b272efb7cf1d654da41be439630be87611f9ce562f2fa9df2d";

        private static string Folder => Path.Combine(AppPaths.Bin, "heidisql");

        public static bool CanDownload => OperatingSystem.IsMacOSVersionAtLeast(15) && RuntimeInformation.OSArchitecture == Architecture.Arm64;

        /// <summary>The .app on macOS (the user's own first), the program on Linux, or null.</summary>
        public static string Program
        {
            get
            {
                if (!Platform.IsMac) return Platform.Which("heidisql");
                return new[] { "/Applications", Path.Combine(Platform.Home, "Applications"), Folder }.Where(Directory.Exists)
                    .SelectMany(d => Directory.GetDirectories(d, "*.app"))
                    .FirstOrDefault(a => Path.GetFileName(a).StartsWith("heidisql", StringComparison.OrdinalIgnoreCase));
            }
        }

        public static void Download()
        {
            var bytes = Archives.Http.GetByteArrayAsync(Url).GetAwaiter().GetResult();
            if (!Sha256.Equals(Convert.ToHexString(SHA256.HashData(bytes)), StringComparison.OrdinalIgnoreCase))
                throw new LavagonException("The HeidiSQL download is damaged (SHA-256 mismatch). Please try again.");
            var zip = Path.Combine(AppPaths.Tmp, "heidisql.zip");
            File.WriteAllBytes(zip, bytes);
            try
            {
                // ditto keeps the links, file modes and signature of an .app.
                var r = Proc.Run("/usr/bin/ditto", new[] { "-x", "-k", zip, Folder });
                if (!r.Ok) throw new LavagonException("Could not extract HeidiSQL:\n" + r.Output);
            }
            finally { File.Delete(zip); }
            if (Program == null) throw new LavagonException("HeidiSQL was not found in " + Folder);
        }

        /// <summary>
        /// Opens HeidiSQL connected as root. When it is already open, macOS only brings it to the front.
        /// HeidiSQL takes a password only on its command line, as in Lavagon for Windows.
        /// </summary>
        public static void Open(int port, string password)
        {
            var args = new List<string> { "--description=" + SessionName, "--host=127.0.0.1", "--port=" + port, "--user=root" };
            if (!string.IsNullOrEmpty(password)) args.Add("--password=" + password);

            var psi = new ProcessStartInfo(Platform.IsMac ? "/usr/bin/open" : Program) { UseShellExecute = false };
            if (Platform.IsMac) args.InsertRange(0, new[] { Program, "--args" });
            foreach (var a in args) psi.ArgumentList.Add(a);
            Process.Start(psi)?.Dispose();
        }
    }
}
