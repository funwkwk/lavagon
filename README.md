<div align="center">

<img src="docs/logo.png" width="120" alt="Lavagon logo">

# Lavagon

**A portable, open source local development environment for Windows.**
Apache / Nginx · PHP 5.6 – 8.6 · MySQL / MariaDB · PostgreSQL · Redis · Mailpit — in one tiny window.

[![Release](https://img.shields.io/github/v/release/funwkwk/lavagon?color=1E88FF)](https://github.com/funwkwk/lavagon/releases/latest)
[![License: MIT](https://img.shields.io/badge/license-MIT-1E88FF.svg)](LICENSE)
![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-1E88FF.svg)
![PHP](https://img.shields.io/badge/PHP-5.6%20%E2%80%93%208.6-1E88FF.svg)
![.NET Framework](https://img.shields.io/badge/.NET%20Framework-4.8-1E88FF.svg)

<img src="docs/screenshot.png" alt="Lavagon main window" width="760">

</div>

---

## Contents

- [Why Lavagon](#why-lavagon)
- [Features](#features)
- [Quick start](#quick-start)
- [Getting the components](#getting-the-components)
- [PHP compatibility](#php-compatibility)
- [Folder layout](#folder-layout)
- [Configuration](#configuration)
- [Building from source](#building-from-source)
- [macOS and Linux](#macos-and-linux)
- [Project structure](#project-structure)
- [Branches](#branches)
- [Contributing](#contributing)
- [License](#license)
- [Bahasa Indonesia](#bahasa-indonesia)

## Why Lavagon

- **Portable** — one folder, no installer, no Windows services. Copy it to another PC and it keeps working.
- **Tiny** — a ~370 KB executable on .NET Framework 4.8, which ships with every Windows 10/11.
- **Never touches your binaries** — Apache, PHP, MySQL… stay pristine in `bin\`; everything Lavagon generates lives in `etc\`.
- **Every PHP version** — from 5.6 to 8.6 side by side, switch with two clicks.

## Features

| | |
| --- | --- |
| **One click** | *Start All / Stop* for every enabled service, plus a switch per service. Lavagon finds its services again after a restart. |
| **Web servers** | Apache 2.4 with mod_php (Thread Safe PHP), or Nginx with php-cgi (works with NTS builds too). |
| **Databases** | MySQL / MariaDB (data directory initialized automatically, graceful shutdown, create database, change / copy root password, backup all databases), PostgreSQL, MongoDB. |
| **Pretty URLs** | Every folder in `www` becomes `http://<folder>.test`. Laravel/Symfony `public/` folders are detected. Use `{name}.localhost` to never need the hosts file. |
| **HTTPS** | A *Lavagon Local CA* signs one certificate per site (Windows crypto API, no openssl.exe needed). Trust it once from *Menu > Apache > SSL*. |
| **PHP** | Per-version `php.ini`, extension toggles, quick settings (memory_limit, upload size…), `mail()` goes to Mailpit, `date.timezone` from your Windows location. |
| **Quick app** | Create Blank, WordPress, Laravel, Symfony, CodeIgniter, Slim, CakePHP projects. Recipes are plain text in `usr\sites.conf`. |
| **Tools** | Terminal with every tool on `PATH` (Cmder if present), Database button opening HeidiSQL (downloaded automatically) with a *Lavagon.MySQL* session, Lavagon start page at `http://localhost/`, Redis, Memcached, Mailpit web UI, Node.js and Python version switching, *Add Lavagon to Path*. |
| **Updates** | Lavagon checks GitHub for new versions and updates itself in a few seconds (*Menu > Check for updates*); services keep running. Optional fully automatic updates in *Preferences > Updates*. |
| **Comfort** | Tray icon, run at Windows startup, run minimized, start all automatically, clear error messages (port in use, missing VC++ runtime, wrong architecture…). |

<details>
<summary>Menu</summary>

<img src="docs/menu.png" alt="Lavagon menu">

</details>

## Quick start

1. Download from the [latest release](https://github.com/funwkwk/lavagon/releases/latest):
   - **`Lavagon-Setup-vX.Y.Z.exe`** — installer: pick a folder (default `C:\lavagon`), adds Start menu / desktop shortcuts and an entry in *Settings > Apps*. No admin rights needed; uninstalling keeps your projects and databases.
   - or **`Lavagon-vX.Y.Z-portable.zip`** — extract it anywhere, e.g. `C:\lavagon`.
   - or [build it yourself](#building-from-source).
2. Run `Lavagon.exe`. On the first start it downloads **Apache**, **PHP (Thread Safe x64)**, **MySQL** and **Mailpit** from their official websites into `bin\` and installs the Visual C++ runtime if needed (one Windows prompt) — see [Getting the components](#getting-the-components).
3. Click **Start All**.
4. Create `C:\lavagon\www\myapp\index.php` and open **http://myapp.test** (Lavagon asks once for admin rights to update the hosts file).

> [!TIP]
> Run several independent environments with `Lavagon.exe --root D:\other-lavagon` or the `LAVAGON_ROOT` environment variable.

## Getting the components

**Automatic.** On the first start Lavagon sets everything up by itself, showing the progress in the main window:

| Component | Source | Version picked |
| --- | --- | --- |
| Apache 2.4 (Win64) | [Apache Lounge](https://www.apachelounge.com/download/) | the current build |
| PHP (Thread Safe, x64) | [windows.php.net](https://windows.php.net/download/) `releases.json` | newest branch with at least two bug-fix releases (SHA-256 verified) |
| MySQL (ZIP archive) | [cdn.mysql.com](https://dev.mysql.com/downloads/mysql/) | newest 8.4 LTS |
| Mailpit | [axllent/mailpit](https://github.com/axllent/mailpit/releases/latest) | latest release |
| Nginx, PostgreSQL, MongoDB, Redis, Memcached | nginx.org, EDB binaries, downloads.mongodb.org, tporadowski/redis, jefyt/memcached-windows | downloaded when you tick them in *Preferences > Services & Ports* (newest stable / LTS-style release) |
| Visual C++ 2015-2026 runtime (x64) | [Microsoft](https://aka.ms/vc14/vc_redist.x64.exe) | installed or updated only when older than the current one (one UAC prompt) |

The setup runs again automatically whenever `bin\` has no usable service (and from the welcome screen's *Download missing components* link). If a download fails, click *Retry*; details are in `logs\lavagon.log`.

**More versions / other tools.** Each tool lives in `bin\<tool>\<version>\`. Extract the official Windows zip into a new sub folder and it appears in the menu — keep as many versions as you like.

| Component | Folder example | Download |
| --- | --- | --- |
| Apache 2.4 | `bin\apache\httpd-2.4.xx-Win64-VS17` | [Apache Lounge](https://www.apachelounge.com/download/) |
| PHP (Thread Safe, x64) | `bin\php\php-8.4.xx-Win32-vs17-x64` | [windows.php.net](https://windows.php.net/download/) |
| MySQL (ZIP archive) | `bin\mysql\mysql-8.4.x-winx64` | [dev.mysql.com](https://dev.mysql.com/downloads/mysql/) |
| MariaDB (ZIP) | `bin\mysql\mariadb-11.x-winx64` | [mariadb.org](https://mariadb.org/download/) |
| Nginx | `bin\nginx\nginx-1.2x.x` | [nginx.org](https://nginx.org/en/download.html) |
| Redis | `bin\redis\redis-x64-5.0.14.1` | [tporadowski/redis](https://github.com/tporadowski/redis/releases) |
| Mailpit | `bin\mailpit\1.2x.x` | [axllent/mailpit](https://github.com/axllent/mailpit/releases) |
| PostgreSQL | `bin\postgresql\postgresql-17` | [EDB binaries](https://www.enterprisedb.com/download-postgresql-binaries) |
| Node.js / Python | `bin\nodejs\node-v22`, `bin\python\python-3.13` | [nodejs.org](https://nodejs.org/), [python.org](https://www.python.org/downloads/windows/) |
| Composer, HeidiSQL, Git, Cmder, Notepad++ | `bin\composer\composer.phar`, `bin\heidisql\`, … | optional |

PHP, Apache and MySQL need the [Microsoft Visual C++ Redistributable (x64)](https://aka.ms/vc14/vc_redist.x64.exe) (the automatic setup installs it); PHP 5.6 also needs the [2012 version](https://www.microsoft.com/download/details.aspx?id=30679). Lavagon tells you if one is missing.

## PHP compatibility

Tested with the official Windows builds (Thread Safe, x64) on Apache 2.4 (mod_php, HTTP and HTTPS), Nginx (php-cgi) and the CLI:

| PHP | Apache | Nginx | CLI | MySQL 8.4 login |
| --- | :-: | :-: | :-: | --- |
| 5.6, 7.0 | ✅ | ✅ | ✅ | ❌ impossible with MySQL 8.4+ — use MariaDB or MySQL 5.7 / 8.0 |
| 7.1 – 7.3 | ✅ | ✅ | ✅ | ✅ with *Menu > MySQL > Legacy authentication* |
| 7.4 – 8.6 | ✅ | ✅ | ✅ | ✅ |

How Lavagon makes every version work:

- **php.ini per version**, generated from `php.ini-development`: `extension=php_x.dll` for PHP < 7.2 and `extension=x` for newer versions, `gd2` vs `gd`, `zend_extension` with a full path on old builds. Default extensions that cannot load are switched off automatically.
- **No DLL hell**: Apache preloads PHP's own DLLs (`php8ts.dll`, OpenSSL 1.1 / 3 / 4, libssh2, ICU…) in dependency order, so same-named DLLs of another version (for example copied into Apache's `bin` by another stack) are never used.
- **Health checks** before starting: missing or old Visual C++ runtime, x86 vs x64, NTS build with Apache — with a message telling you exactly what to install.
- **MySQL 8 and old PHP**: *Legacy authentication* switches `root` to `mysql_native_password` and starts MySQL with it as the default plugin.

## Folder layout

```text
Lavagon\
├─ Lavagon.exe
├─ bin\      third-party binaries: bin\<tool>\<version>\   (never modified)
├─ etc\      generated configuration: apache2, nginx, php, mysql, ssl
├─ data\     database data: mysql-8.4, postgresql-17, redis, mailpit…
├─ www\      document root – every folder is a site
├─ usr\      lavagon.ini, sites.conf, usr\bin (your scripts, on PATH)
├─ logs\     service logs and lavagon.log
└─ tmp\      pid files, sessions, uploads
```

## Configuration

| What | Where |
| --- | --- |
| Lavagon settings | `usr\lavagon.ini` (or *Menu > Preferences*) |
| Apache main config — regenerated on every start | `etc\apache2\httpd.conf` |
| Your own Apache directives | `etc\apache2\custom.conf` |
| Virtual hosts | `etc\apache2\sites-enabled\` — files named `auto.*` are generated; rename one to drop `auto.` and Lavagon keeps your version |
| Nginx | `etc\nginx\nginx.conf`, `custom.conf`, `sites-enabled\` |
| PHP | `etc\php\<php folder>\php.ini` (the CLI uses it too, via `PHPRC`) |
| MySQL | `etc\mysql\<mysql folder>\my.ini` |
| Certificates | `etc\ssl\` |
| Quick app recipes | `usr\sites.conf` |

## Building from source

Requirements: Windows and the [.NET SDK](https://dotnet.microsoft.com/download) 6 or newer. The project targets .NET Framework 4.8 through reference assemblies, so Visual Studio is not needed.

```powershell
git clone https://github.com/funwkwk/lavagon.git
cd lavagon
powershell -ExecutionPolicy Bypass -File build.ps1
```

The portable folder is written to `dist\Lavagon` and the installer to `dist\Lavagon-Setup.exe`. For development use `dotnet build src\Lavagon -c Debug` and run it with `--root <some test folder>`.

### Publishing a release

Releases are built and published from a local machine on the `main` branch, no CI service required:

```powershell
gh auth login                                              # once
git checkout main; git merge --no-ff dev; git push         # bring dev into main
powershell -ExecutionPolicy Bypass -File release.ps1 -Version 1.0.1 -DryRun   # build + zip only
powershell -ExecutionPolicy Bypass -File release.ps1 -Version 1.0.1           # tag, push, publish
```

`release.ps1` bumps the version, builds `dist\Lavagon`, creates `Lavagon-Setup-v1.0.1.exe` and `Lavagon-v1.0.1-portable.zip` with SHA256 files, tags `v1.0.1`, pushes and creates the GitHub release. The workflows in `.github/workflows` do the same on GitHub's runners but only when started manually.

## macOS and Linux

`src/Lavagon.Desktop` is Lavagon for macOS 14+ and Linux (x64 and arm64), with the same window, menu and folder layout. **It is experimental: tested on Debian 13 (x64) and macOS 27 (Apple silicon), not yet on other Linux distributions.** What is different:

| | macOS | Linux |
| --- | --- | --- |
| Components from | [Homebrew](https://brew.sh) | apt, dnf or pacman (Mailpit from its GitHub releases) |
| Default folder | `~/lavagon` | `~/lavagon` |
| Default web ports | 80 / 443 | 8080 / 8443 (Linux reserves ports below 1024 for root) |
| MySQL | MySQL 8.4 | MariaDB |

- Lavagon shows the install command and asks before it installs anything. On Debian and Ubuntu it switches off the system services of the packages it just installed (`systemctl disable --now`), because it runs its own instances as your user, with configuration in `etc/` and data in `data/`.
- PHP runs through php-fpm for Apache and Nginx. Versions are the ones your package manager offers.
- The Database button opens [HeidiSQL](https://www.heidisql.com), connected to Lavagon's database server. On Apple silicon with macOS 15 or newer Lavagon offers to download it into `bin/heidisql`; on Linux install its package yourself. Without HeidiSQL (there is no build for Intel Macs or macOS 14) the button opens the database client in a terminal.
- New versions are announced, but you download and install them yourself.

Install:

- **macOS**: open `Lavagon-vX.Y.Z-macos-arm64.dmg` (Apple silicon) or `-x64` (Intel) and drag Lavagon to Applications. The app is not notarized by Apple; if macOS refuses to open it, run `xattr -dr com.apple.quarantine /Applications/Lavagon.app`.
- **Debian / Ubuntu**: `sudo apt install ./lavagon_X.Y.Z_amd64.deb`
- **Other Linux**: make `Lavagon-vX.Y.Z-linux-x64.AppImage` executable (`chmod +x`) and start it, or extract the `.tar.gz` and run `lavagon/lavagon`.

Run from source on macOS or Linux (needs the .NET SDK 10):

```sh
git checkout dev && git pull
dotnet run --project src/Lavagon.Desktop
```

Build the packages (on Windows, macOS or Linux; needs the .NET SDK 10); they are written to `dist/desktop`. Build the macOS packages on a Mac: only macOS can sign `Lavagon.app`, and an unsigned download is reported as damaged. On macOS and Linux use PowerShell 7, `pwsh build-desktop.ps1`. The .dmg is made on macOS only; the AppImage needs `mksquashfs` (package `squashfs-tools`, or `squashfs` in Homebrew) and downloads the official AppImage runtime:

```powershell
powershell -ExecutionPolicy Bypass -File build-desktop.ps1
```

## Project structure

```text
src/Lavagon/
├─ Program.cs            entry point, single instance, --root / --apply-hosts / --export-icon
├─ Core/                 everything except UI
│  ├─ App.cs, AppPaths.cs, Settings.cs, IniFile.cs
│  ├─ Services/          Apache, Nginx, MySQL/MariaDB, PostgreSQL, MongoDB, Redis, Memcached, Mailpit
│  ├─ Php.cs             versions, php.ini, extensions, runtime checks
│  ├─ PeFile.cs          PE reader: architecture + DLL dependency order
│  └─ VirtualHosts.cs, HostsFile.cs, Certificates.cs, QuickApp.cs, Env.cs
├─ UI/                   WinForms: MainForm, AppMenu, PreferencesForm, controls, glyphs, logo
└─ Resources/            lavagon.png (master logo), lavagon.ico
src/Lavagon.Setup/       installer (Lavagon-Setup.exe): embeds the portable folder, shortcuts, Settings > Apps entry, uninstaller
src/Lavagon.Desktop/     macOS and Linux app (.NET 10, Avalonia); links the portable files of src/Lavagon/Core
tools/Pack.cs            makes the .app, .tar.gz and .deb packages for build-desktop.ps1
```

## Branches

| Branch | Purpose |
| --- | --- |
| `main` | Default, stable branch. Releases are tagged from here. Changes arrive only by merging `dev`. |
| `dev` | Development branch. Every change and every pull request goes here first. |

`dev` is merged into `main` by hand when it is ready for a release:

```powershell
git checkout main
git merge --no-ff dev
git push
git checkout dev        # keep working on dev
```

After `release.ps1` (which commits the version bump on `main`), merge `main` back into `dev`.

## Contributing

Issues and pull requests are welcome — please read [CONTRIBUTING.md](CONTRIBUTING.md) and the [Code of Conduct](CODE_OF_CONDUCT.md). Security problems: see [SECURITY.md](SECURITY.md). Changes are listed in [CHANGELOG.md](CHANGELOG.md).

## Credits

Lavagon is an independent project inspired by the workflow of tools like Laragon, XAMPP and WAMP; it contains none of their code or assets. Apache, PHP, MySQL and the other components belong to their respective projects and are downloaded separately under their own licenses.

## License

[MIT](LICENSE) © Lavagon contributors

---

## Bahasa Indonesia

**Lavagon** adalah lingkungan pengembangan lokal untuk Windows yang portabel dan open source — mirip Laragon, tanpa installer.

1. Unduh dari [Releases](https://github.com/funwkwk/lavagon/releases/latest): jalankan **`Lavagon-Setup-vX.Y.Z.exe`** (installer, default `C:\lavagon`, tanpa admin), atau ekstrak zip portabel ke folder kosong.
2. Jalankan `Lavagon.exe`. Saat pertama kali dibuka, Lavagon otomatis mengunduh Apache, PHP (Thread Safe x64), MySQL dan Mailpit dari situs resminya ke `bin\`, serta memasang Visual C++ runtime bila perlu (satu kali konfirmasi Windows). Tidak perlu download manual.
3. Klik **Start All**.
4. Setiap folder di `www` otomatis menjadi `http://namafolder.test`.

Mendukung PHP 5.6 sampai 8.6 secara berdampingan; ganti versi lewat *Menu > PHP > Version*. Build dari source dengan `build.ps1`, hasilnya ada di `dist\Lavagon`. Versi macOS dan Linux (baru) ada di `src/Lavagon.Desktop`, lihat [macOS and Linux](#macos-and-linux). Kontribusi sangat diterima — lihat [CONTRIBUTING.md](CONTRIBUTING.md).
