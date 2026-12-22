// Packs a published Lavagon.Desktop (used by build-desktop.ps1). Works on any system: file modes and
// links are written straight into the archives, so macOS and Linux packages can be made on Windows.
//   dotnet run tools/Pack.cs -- <repository> <published folder> <runtime id> <version> <output folder>
using System.Buffers.Binary;
using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

var (repo, published, rid, version, outDir) = (args[0], args[1], args[2], args[3], args[4]);
var logo = File.ReadAllBytes(Path.Combine(repo, "src/Lavagon/Resources/lavagon.png"));
var license = Encoding.UTF8.GetBytes((File.ReadAllText(Path.Combine(repo, "LICENSE")) + "\n----------\n\n" +
    File.ReadAllText(Path.Combine(repo, "src/Lavagon.Desktop/THIRD-PARTY.txt"))).Replace("\r\n", "\n"));
var arch = rid.Split('-')[1];

if (rid.StartsWith("osx-"))
{
    var name = $"Lavagon-v{version}-macos-{arch}.tar.gz";
    var temp = Directory.CreateTempSubdirectory("lavagon-pack");
    try
    {
        var app = Path.Combine(temp.FullName, "Lavagon.app");
        var contents = Path.Combine(app, "Contents");
        Directory.CreateDirectory(Path.Combine(contents, "MacOS"));
        Directory.CreateDirectory(Path.Combine(contents, "Resources"));
        foreach (var file in Directory.GetFiles(published)) File.Copy(file, Path.Combine(contents, "MacOS", Path.GetFileName(file)));
        File.WriteAllText(Path.Combine(contents, "Info.plist"), InfoPlist().Replace("\r\n", "\n"));
        File.WriteAllBytes(Path.Combine(contents, "Resources", "lavagon.icns"), Icns());
        Sign(app);
        WriteTarGz(name, tar =>
        {
            AddFolder(tar, app, "Lavagon.app/");
            AddFile(tar, "LICENSE", license);
        });
    }
    finally { temp.Delete(true); }
}
else
{
    WriteTarGz($"Lavagon-v{version}-linux-{arch}.tar.gz", tar =>
    {
        AddFolder(tar, published, "lavagon/");
        AddFile(tar, "lavagon/lavagon.png", logo);
        AddFile(tar, "lavagon/LICENSE", license);
    });
    WriteDeb();
}

// Ad-hoc signature over the whole bundle; without it macOS calls a downloaded app damaged. Only macOS has codesign.
// Everything in Contents/MacOS must be a Mach-O file (hence PublishSingleFile): codesign keeps the signature of
// other files in extended attributes, which the tar.gz does not carry.
void Sign(string app)
{
    if (!OperatingSystem.IsMacOS())
    {
        Console.WriteLine($"Warning: {rid} is not signed, macOS will call the downloaded app damaged. Build it on a Mac for a valid signature.");
        return;
    }
    using var p = Process.Start("/usr/bin/codesign", ["--force", "--deep", "--preserve-metadata=entitlements", "--sign", "-", app]);
    p.WaitForExit();
    if (p.ExitCode != 0) throw new Exception($"codesign failed with exit code {p.ExitCode}");
}

void WriteTarGz(string name, Action<TarWriter> fill)
{
    var path = Path.Combine(outDir, name);
    File.WriteAllBytes(path, TarGz(fill));
    Finish(path);
}

void Finish(string path)
{
    var hash = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));
    File.WriteAllText(path + ".sha256", $"{hash}  {Path.GetFileName(path)}");
    Console.WriteLine($"{Path.GetFileName(path)}  {new FileInfo(path).Length / 1048576.0:0.0} MB");
}

byte[] TarGz(Action<TarWriter> fill)
{
    using var ms = new MemoryStream();
    using (var gz = new GZipStream(ms, CompressionLevel.Optimal))
    using (var tar = new TarWriter(gz, TarEntryFormat.Ustar)) // dpkg does not read pax headers
        fill(tar);
    return ms.ToArray();
}

void AddFile(TarWriter tar, string name, byte[] data, bool executable = false)
{
    var mode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead;
    if (executable) mode |= UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;
    tar.WriteEntry(new UstarTarEntry(TarEntryType.RegularFile, name) { Mode = mode, DataStream = new MemoryStream(data), ModificationTime = DateTimeOffset.UtcNow });
}

void AddText(TarWriter tar, string name, string text) => AddFile(tar, name, Encoding.UTF8.GetBytes(text.Replace("\r\n", "\n")));

void AddDirectory(TarWriter tar, string name) =>
    tar.WriteEntry(new UstarTarEntry(TarEntryType.Directory, name) { Mode = (UnixFileMode)0b111_101_101, ModificationTime = DateTimeOffset.UtcNow });

void AddFolder(TarWriter tar, string folder, string prefix)
{
    foreach (var file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
    {
        var relative = Path.GetRelativePath(folder, file).Replace('\\', '/');
        AddFile(tar, prefix + relative, File.ReadAllBytes(file), executable: Path.GetFileName(relative) is "lavagon" or "createdump");
    }
}

string InfoPlist() => $"""
    <?xml version="1.0" encoding="UTF-8"?>
    <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
    <plist version="1.0">
    <dict>
      <key>CFBundleName</key><string>Lavagon</string>
      <key>CFBundleDisplayName</key><string>Lavagon</string>
      <key>CFBundleIdentifier</key><string>io.github.funwkwk.lavagon</string>
      <key>CFBundleExecutable</key><string>lavagon</string>
      <key>CFBundleIconFile</key><string>lavagon</string>
      <key>CFBundlePackageType</key><string>APPL</string>
      <key>CFBundleShortVersionString</key><string>{version}</string>
      <key>CFBundleVersion</key><string>{version}</string>
      <key>LSMinimumSystemVersion</key><string>14.0</string>
      <key>LSApplicationCategoryType</key><string>public.app-category.developer-tools</string>
      <key>NSHighResolutionCapable</key><true/>
    </dict>
    </plist>

    """;

// An .icns is a list of PNG files; macOS scales the 1024 px one down for smaller sizes. The macOS icon has its own
// white tile: macOS puts icons without one on a gray tile.
byte[] Icns()
{
    var icon = File.ReadAllBytes(Path.Combine(repo, "src/Lavagon.Desktop/Resources/lavagon-macos.png"));
    var data = new byte[16 + icon.Length];
    Encoding.ASCII.GetBytes("icns", data);
    BinaryPrimitives.WriteInt32BigEndian(data.AsSpan(4), data.Length);
    Encoding.ASCII.GetBytes("ic10", data.AsSpan(8));
    BinaryPrimitives.WriteInt32BigEndian(data.AsSpan(12), 8 + icon.Length);
    icon.CopyTo(data, 16);
    return data;
}

void WriteDeb()
{
    var debArch = arch == "x64" ? "amd64" : arch;
    long size = Directory.GetFiles(published, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length) / 1024;
    var control = TarGz(tar => AddText(tar, "./control", $"""
        Package: lavagon
        Version: {version}
        Architecture: {debArch}
        Maintainer: Lavagon contributors <funwkwk@users.noreply.github.com>
        Installed-Size: {size}
        Depends: libc6, libstdc++6, libssl3t64 | libssl3 | libssl1.1, libx11-6, libice6, libsm6, libfontconfig1, xdg-utils
        Recommends: pkexec | policykit-1
        Section: devel
        Priority: optional
        Homepage: https://github.com/funwkwk/lavagon
        Description: Local development environment for PHP
         Runs Apache or Nginx, PHP, MariaDB, PostgreSQL, Redis and Mailpit
         as your own user, with one hostname per project.

        """));
    var data = TarGz(tar =>
    {
        foreach (var d in new[] { "./", "./opt/", "./opt/lavagon/", "./usr/", "./usr/bin/", "./usr/share/", "./usr/share/applications/", "./usr/share/icons/",
                     "./usr/share/icons/hicolor/", "./usr/share/icons/hicolor/512x512/", "./usr/share/icons/hicolor/512x512/apps/", "./usr/share/doc/", "./usr/share/doc/lavagon/" })
            AddDirectory(tar, d);
        AddFolder(tar, published, "./opt/lavagon/");
        tar.WriteEntry(new UstarTarEntry(TarEntryType.SymbolicLink, "./usr/bin/lavagon") { LinkName = "/opt/lavagon/lavagon", Mode = (UnixFileMode)0b111_111_111 });
        AddText(tar, "./usr/share/applications/lavagon.desktop",
            "[Desktop Entry]\nType=Application\nName=Lavagon\nComment=Local development environment for PHP\nExec=/opt/lavagon/lavagon\nIcon=lavagon\nTerminal=false\nCategories=Development;WebDevelopment;\n");
        AddFile(tar, "./usr/share/icons/hicolor/512x512/apps/lavagon.png", logo);
        AddFile(tar, "./usr/share/doc/lavagon/copyright", license);
    });

    // A .deb is an "ar" archive with these three members in this order.
    var path = Path.Combine(outDir, $"lavagon_{version}_{debArch}.deb");
    using (var ar = File.Create(path))
    {
        ar.Write("!<arch>\n"u8);
        foreach (var (member, bytes) in new[] { ("debian-binary", "2.0\n"u8.ToArray()), ("control.tar.gz", control), ("data.tar.gz", data) })
        {
            ar.Write(Encoding.ASCII.GetBytes($"{member,-16}{DateTimeOffset.UtcNow.ToUnixTimeSeconds(),-12}{0,-6}{0,-6}{"100644",-8}{bytes.Length,-10}`\n"));
            ar.Write(bytes);
            if (bytes.Length % 2 == 1) ar.WriteByte((byte)'\n');
        }
    }
    Finish(path);
}
