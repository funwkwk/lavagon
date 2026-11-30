using System;
using System.Drawing.Imaging;
using System.IO;
using System.Text;

namespace Lavagon.Core
{
    /// <summary>
    /// The page behind the Web button (http://localhost/): Document Root\index.php. Lavagon writes it
    /// when it is missing, when it is Laragon's start page (kept as index.laragon.php) or the old
    /// phpinfo() stub, and keeps its own copy up to date. A page you wrote yourself is never touched:
    /// remove the "Lavagon start page" marker line to keep your own edits.
    /// </summary>
    public static class StartPage
    {
        private const string Marker = "// Lavagon start page - generated, rewritten by Lavagon. Delete this line to keep your own version.";

        public static void Ensure()
        {
            try
            {
                var root = App.Settings.DocumentRoot;
                if (!Directory.Exists(root)) return;
                var index = Path.Combine(root, "index.php");
                var content = Build();

                if (File.Exists(index))
                {
                    var current = File.ReadAllText(index);
                    if (current == content) return;
                    bool ours = current.Contains(Marker);
                    bool laragon = current.IndexOf("<title>Laragon", StringComparison.OrdinalIgnoreCase) >= 0;
                    bool stub = current.Trim() == "<?php phpinfo();";
                    if (!ours && !laragon && !stub) return; // the user's own page
                    if (laragon)
                    {
                        var backup = Path.Combine(root, "index.laragon.php");
                        if (!File.Exists(backup)) File.Copy(index, backup);
                        Log.Info("Replaced Laragon's start page with Lavagon's (backup: " + backup + ")");
                    }
                }
                File.WriteAllText(index, content, new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                Log.Error(ex); // never block a server start because of the start page
            }
        }

        private static string LogoDataUri()
        {
            using (var bmp = UI.Logo.Render(192))
            using (var ms = new MemoryStream())
            {
                bmp.Save(ms, ImageFormat.Png);
                return "data:image/png;base64," + Convert.ToBase64String(ms.ToArray());
            }
        }

        private static string Php(string s) => (s ?? "").Replace("\\", "\\\\").Replace("'", "\\'");

        private static string Build()
        {
            var st = App.Settings;
            int mailPort = App.Mailpit.HttpPort;
            bool mailpit = App.Mailpit.Installed && App.Mailpit.Enabled;
            return Template
                .Replace("%MARKER%", Marker)
                .Replace("%VERSION%", Php(Program.Version))
                .Replace("%FORMAT%", Php(st.HostnameFormat))
                .Replace("%AUTOVHOSTS%", st.AutoVirtualHosts ? "true" : "false")
                .Replace("%MAILPIT%", mailpit ? "'http://localhost:" + mailPort + "/'" : "null")
                .Replace("%LOGO%", LogoDataUri())
                .Replace("\r\n", "\n").Replace("\n", "\r\n");
        }

        private const string Template = @"<?php
%MARKER%
$lavagonVersion = '%VERSION%';
$hostFormat = '%FORMAT%';
$autoVhosts = %AUTOVHOSTS%;
$mailpitUrl = %MAILPIT%;

$isLocal = in_array($_SERVER['REMOTE_ADDR'] ?? '', ['127.0.0.1', '::1'], true);
if (isset($_GET['q'])) {
    if ($_GET['q'] === 'info' && $isLocal) { phpinfo(); exit; }
    http_response_code($_GET['q'] === 'info' ? 403 : 404);
    exit($_GET['q'] === 'info' ? 'phpinfo() is only shown on localhost.' : 'Invalid query parameter.');
}

function lavagon_host($name, $format) {
    $host = trim(preg_replace('/[^a-z0-9\-\.]+/', '-', strtolower($name)), '-.');
    return str_replace('{name}', $host, $format);
}

$projects = [];
foreach (scandir(__DIR__) as $entry) {
    if ($entry[0] === '.' || !is_dir(__DIR__ . DIRECTORY_SEPARATOR . $entry)) continue;
    $url = $autoVhosts ? 'http://' . lavagon_host($entry, $hostFormat) . '/' : '/' . rawurlencode($entry) . '/';
    $wp = is_file(__DIR__ . DIRECTORY_SEPARATOR . $entry . DIRECTORY_SEPARATOR . 'wp-config.php');
    $projects[] = ['name' => $entry, 'url' => $url, 'wp' => $wp];
}
$e = function ($s) { return htmlspecialchars($s, ENT_QUOTES, 'UTF-8'); };
?><!DOCTYPE html>
<html lang=""en"">
<head>
<meta charset=""UTF-8"">
<meta name=""viewport"" content=""width=device-width, initial-scale=1"">
<title>Lavagon</title>
<link rel=""icon"" href=""%LOGO%"">
<style>
  :root { --accent:#1E88FF; --accent-dark:#0363E2; --text:#1a1d21; --muted:#6b7280; --line:#e5e9f0; --bg:#f4f7fb; --card:#fff; }
  * { box-sizing:border-box; }
  body { margin:0; font-family:""Segoe UI"", system-ui, -apple-system, sans-serif; background:var(--bg); color:var(--text); }
  .wrap { max-width:960px; margin:0 auto; padding:48px 20px 40px; }
  header { display:flex; align-items:center; gap:20px; margin-bottom:28px; }
  header img { width:96px; height:96px; }
  h1 { margin:0; font-size:40px; color:var(--accent-dark); letter-spacing:-0.5px; }
  .tag { margin:4px 0 0; color:var(--muted); font-size:15px; }
  .card { background:var(--card); border:1px solid var(--line); border-radius:12px; padding:20px 22px; margin-bottom:18px; }
  .info { display:grid; grid-template-columns:repeat(auto-fit,minmax(200px,1fr)); gap:14px 24px; font-size:14px; }
  .info b { display:block; font-size:12px; text-transform:uppercase; letter-spacing:.06em; color:var(--muted); font-weight:600; margin-bottom:2px; }
  .info span { word-break:break-all; }
  h2 { font-size:16px; margin:0 0 14px; display:flex; justify-content:space-between; align-items:baseline; }
  h2 small { color:var(--muted); font-weight:400; font-size:13px; }
  .grid { display:grid; grid-template-columns:repeat(auto-fill,minmax(210px,1fr)); gap:10px; }
  .grid a { display:flex; justify-content:space-between; align-items:center; gap:8px; padding:11px 14px; border:1px solid var(--line); border-radius:9px; color:var(--text); text-decoration:none; font-size:14px; transition:border-color .15s, background .15s; }
  .grid a:hover { border-color:var(--accent); background:#f0f7ff; }
  .grid a span { overflow:hidden; text-overflow:ellipsis; white-space:nowrap; }
  .badge { font-size:11px; color:var(--accent-dark); background:#e6f1ff; border-radius:999px; padding:2px 8px; flex:none; }
  .links { display:flex; flex-wrap:wrap; gap:10px; }
  .links a { color:var(--accent-dark); text-decoration:none; font-size:14px; padding:8px 14px; border:1px solid var(--line); border-radius:8px; background:var(--card); }
  .links a:hover { border-color:var(--accent); }
  .empty { color:var(--muted); font-size:14px; margin:0; }
  footer { color:var(--muted); font-size:12px; text-align:center; margin-top:26px; }
</style>
</head>
<body>
<div class=""wrap"">
  <header>
    <img src=""%LOGO%"" alt=""Lavagon"">
    <div>
      <h1>Lavagon</h1>
      <p class=""tag"">Your local development environment is up and running.</p>
    </div>
  </header>

  <div class=""card info"">
    <div><b>Web server</b><span><?= $e($_SERVER['SERVER_SOFTWARE'] ?? 'unknown') ?></span></div>
    <div><b>PHP</b><span><?= $e(PHP_VERSION) ?> (<?= PHP_ZTS ? 'TS' : 'NTS' ?>)</span></div>
    <div><b>Document root</b><span><?= $e(__DIR__) ?></span></div>
  </div>

  <div class=""card"">
    <h2>Projects <small><?= count($projects) ?> folder<?= count($projects) === 1 ? '' : 's' ?></small></h2>
    <?php if ($projects): ?>
    <div class=""grid"">
      <?php foreach ($projects as $p): ?>
      <a href=""<?= $e($p['url']) ?>"" title=""<?= $e($p['url']) ?>""><span><?= $e($p['name']) ?></span><?php if ($p['wp']): ?><em class=""badge"">WordPress</em><?php endif; ?></a>
      <?php endforeach; ?>
    </div>
    <?php else: ?>
    <p class=""empty"">No projects yet. Create a folder in <?= $e(__DIR__) ?> and it shows up here<?= $autoVhosts ? ' as http://' . $e(lavagon_host('myapp', $hostFormat)) . '/' : '' ?>.</p>
    <?php endif; ?>
  </div>

  <div class=""links"">
    <a href=""?q=info"">phpinfo()</a>
    <?php if ($mailpitUrl): ?><a href=""<?= $e($mailpitUrl) ?>"">Mailpit (e-mails)</a><?php endif; ?>
    <a href=""https://github.com/funwkwk/lavagon"">Lavagon on GitHub</a>
  </div>

  <footer>Lavagon <?= $e($lavagonVersion) ?></footer>
</div>
</body>
</html>
";
    }
}
