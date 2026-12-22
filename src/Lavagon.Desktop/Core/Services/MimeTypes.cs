using System.IO;
using System.Linq;

namespace Lavagon.Core.Services
{
    /// <summary>The system's MIME type lists, or a small own one when the package does not bring any.</summary>
    public static class MimeTypes
    {
        private const string Common =
@"text/html html htm
text/css css
text/plain txt
text/xml xml
text/csv csv
text/javascript js mjs
application/json json map
application/wasm wasm
application/pdf pdf
application/zip zip
image/png png
image/jpeg jpg jpeg
image/gif gif
image/webp webp
image/avif avif
image/svg+xml svg
image/x-icon ico
font/woff woff
font/woff2 woff2
font/ttf ttf
audio/mpeg mp3
video/mp4 mp4
video/webm webm
";

        public static string ApacheFile() =>
            new[] { "/etc/mime.types", "/etc/httpd/conf/mime.types", Platform.BrewPrefix + "/etc/httpd/mime.types" }.FirstOrDefault(File.Exists)
            ?? Own("mime.types", Common);

        public static string NginxFile() =>
            new[] { "/etc/nginx/mime.types", Platform.BrewPrefix + "/etc/nginx/mime.types" }.FirstOrDefault(File.Exists)
            ?? Own("mime.types.nginx", "types {\n" + Common.Trim().Replace("\r", "").Replace("\n", ";\n") + ";\n}\n");

        private static string Own(string name, string content)
        {
            var file = Path.Combine(AppPaths.Etc, name);
            File.WriteAllText(file, content);
            return file;
        }
    }
}
