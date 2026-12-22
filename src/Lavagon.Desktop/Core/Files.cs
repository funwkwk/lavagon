using System;
using System.Formats.Tar;
using System.IO;
using System.IO.Compression;
using System.Net.Http;

namespace Lavagon.Core
{
    public static class Files
    {
        public const UnixFileMode Private = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        public const UnixFileMode PrivateExecutable = Private | UnixFileMode.UserExecute;

        /// <summary>Writes a file only this user can read; the mode is set before any content is written.</summary>
        public static void WritePrivate(string path, string content, UnixFileMode mode = Private)
        {
            File.Delete(path);
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
            if (!OperatingSystem.IsWindows()) options.UnixCreateMode = mode;
            using var writer = new StreamWriter(path, options);
            writer.Write(content);
        }
    }

    public static class Archives
    {
        public static readonly HttpClient Http = CreateClient();

        private static HttpClient CreateClient()
        {
            var c = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
            c.DefaultRequestHeaders.UserAgent.ParseAdd("Lavagon/" + Program.Version);
            return c;
        }

        public static void DownloadAndExtract(string url, string file, string outDir)
        {
            using (var source = Http.GetStreamAsync(url).GetAwaiter().GetResult())
            using (var target = File.Create(file))
                source.CopyTo(target);
            Extract(file, outDir);
        }

        public static void Extract(string file, string outDir)
        {
            Directory.CreateDirectory(outDir);
            if (file.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".tgz", StringComparison.OrdinalIgnoreCase))
            {
                using var gz = new GZipStream(File.OpenRead(file), CompressionMode.Decompress);
                TarFile.ExtractToDirectory(gz, outDir, true);
            }
            else ZipFile.ExtractToDirectory(file, outDir);
        }

        /// <summary>Moves a folder, also to another file system (Directory.Move cannot).</summary>
        public static void Move(string source, string target)
        {
            var r = Proc.Run("/bin/mv", new[] { source, target }, null, 600000);
            if (!r.Ok) throw new LavagonException($"Could not create {target}:\n{r.Output}");
        }

        /// <summary>Copies a folder with permissions and links.</summary>
        public static void CopyDirectory(string from, string to)
        {
            Directory.CreateDirectory(to);
            var r = Proc.Run("/bin/cp", new[] { "-pR", from + "/.", to }, null, 3600000);
            if (!r.Ok) throw new LavagonException($"Could not copy {from}:\n{r.Output}");
        }
    }
}
