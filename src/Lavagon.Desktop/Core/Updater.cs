using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;

namespace Lavagon.Core
{
    /// <summary>Tells the user about a newer GitHub release that has a package for this system.</summary>
    public static class Updater
    {
        public class Release
        {
            public Version Version;
            public string PageUrl;
        }

        public static bool CheckAutomatically
        {
            get => App.Settings.GetBool("updates", "CheckAutomatically", true);
            set => App.Settings.SetBool("updates", "CheckAutomatically", value);
        }

        /// <summary>The newer release, or null when Lavagon is up to date.</summary>
        public static async Task<Release> CheckAsync()
        {
            using var r = await Archives.Http.GetAsync("https://api.github.com/repos/funwkwk/lavagon/releases/latest");
            if (!r.IsSuccessStatusCode) throw new LavagonException($"GitHub answered {(int)r.StatusCode} {r.ReasonPhrase}.");
            using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
            var root = doc.RootElement;
            if (!Version.TryParse((root.GetProperty("tag_name").GetString() ?? "").TrimStart('v'), out var version)) return null;
            if (version <= Version.Parse(Program.Version)) return null;

            // Names as written by build-desktop.ps1, e.g. Lavagon-v1.4.0-macos-arm64.tar.gz.
            var arch = RuntimeInformation.OSArchitecture == Architecture.Arm64 ? "arm64" : "x64";
            var system = (Platform.IsMac ? "-macos-" : "-linux-") + arch;
            bool hasPackage = root.GetProperty("assets").EnumerateArray().Any(a => a.GetProperty("name").GetString().Contains(system));
            return hasPackage ? new Release { Version = version, PageUrl = root.GetProperty("html_url").GetString() } : null;
        }
    }
}
