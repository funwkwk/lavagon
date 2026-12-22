# Changelog

All notable changes to this project are documented here.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project uses [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Added

- Lavagon for macOS and Linux (`src/Lavagon.Desktop`, .NET 10 and Avalonia), sharing the portable Core files with the Windows app. Components come from Homebrew, apt, dnf or pacman; PHP runs through php-fpm for both Apache and Nginx. `build-desktop.ps1` makes the packages (`.dmg` and tar.gz for macOS; AppImage, `.deb` and tar.gz for Linux).
- macOS and Linux: the Database button opens HeidiSQL, connected to Lavagon's database server. On Apple silicon with macOS 15 or newer Lavagon offers to download it; without HeidiSQL the button opens the database client in a terminal.
- macOS: app icon on a white tile, a one-color menu bar icon that follows the menu bar, and an ad-hoc signature over the whole `Lavagon.app`.
- macOS and Linux: macOS-style icons (Framework7 Icons, MIT) and a clearer panel for installing components.

### Fixed

- Start page: project links include the port when the web server does not use port 80.

## [1.3.0] - 2026-11-30

### Added

- Web button: a Lavagon start page at http://localhost/ (logo, web server, PHP, document root, every project as a link to its own hostname with a WordPress badge, phpinfo and Mailpit links). It replaces Laragon's start page, which is kept as `index.laragon.php`; a start page of your own is never touched.
- Database button: opens HeidiSQL with a saved *Lavagon.MySQL* session, connected straight to the database list. HeidiSQL portable is downloaded into `bin\heidisql` the first time (existing sessions are kept), and MySQL is started first when needed.

## [1.2.0] - 2026-11-30

### Added

- Preferences > Services & Ports: every service can be ticked. Ticking one that is not installed (Nginx, PostgreSQL, MongoDB, Redis, Memcached) downloads it from its official source on OK, with progress, and it then appears in the main window. Ticking Nginx next to Apache moves Nginx to port 8080; two ticked services on the same port are refused with a clear message.
- Preferences > General: *Change...* buttons for Document Root and Data Directory. Changing the MySQL data directory now takes effect right away (MySQL restarts) and can copy the current databases into an empty folder (the old folder stays as a backup).

## [1.1.2] - 2026-11-27

### Added

- Click the profile name (e.g. `[default]`) at the top of the main window to see the version folder in use for every installed tool (Apache, MySQL, PHP, Mailpit, Node.js, ...), like `lavagon.ini`. The text can be copied.

### Fixed

- Update dialog: `*italic*` markers from the release notes are no longer shown.

## [1.1.1] - 2026-11-27

### Added

- In-app updates: Lavagon checks the GitHub releases (shortly after start, then every 12 hours) and shows *Update to X.Y.Z* in the window, the tray and the menu. *Update now* downloads the new setup, verifies its SHA-256 checksum, closes Lavagon and reopens the new version; running services keep running and `bin`, `data`, `etc`, `usr`, `www` are never touched. *Menu > Check for updates*, *Skip this version*, and *Preferences > Updates* (check automatically, install automatically).
- `Lavagon-Setup.exe --update <pid> --dir <folder>`: waits for that Lavagon to exit, updates in place (a portable copy stays portable, existing shortcuts are kept) and restarts Lavagon.

### Changed

- The rhino icon fills more of its square, so it looks bigger in the taskbar and tray.

## [1.1.0] - 2026-11-27

### Added

- Automatic setup: on the first start (and whenever `bin\` has no usable service) Lavagon downloads Apache 2.4, PHP (Thread Safe x64), MySQL 8.4 LTS and Mailpit from their official websites into `bin\`, and installs or updates the Visual C++ runtime when needed. Progress is shown per component in the main window, with *Retry* on failure. No manual downloads any more.

### Changed

- The welcome panel with download links is replaced by the setup progress panel.

## [1.0.1] - 2026-11-26

### Added

- Installer `Lavagon-Setup.exe` (per-user, no admin): install folder of your choice, Start menu / desktop shortcuts, *Settings > Apps* entry, silent mode (`--silent --dir`), upgrade that keeps user files and an uninstaller that keeps projects and databases. `build.ps1` and `release.ps1` build and publish it.

### Changed

- First start: instead of "No services found", a welcome panel lists Apache, PHP, MySQL and Mailpit with their status, official download links, the target folder in `bin\` and links to open the bin folder and the guide.
- Components extracted into `bin\` are detected while Lavagon runs (no restart needed).
- Releases are published from a local machine with the new `release.ps1` (build, zip + SHA256, tag, push, GitHub release); GitHub Actions workflows only run when started manually.
- README: release badge instead of the CI badge, release instructions.
- Branches: `main` is the default, stable branch; development happens on `dev`, which is merged into `main` by hand. `release.ps1` only releases from `main`.

## [1.0.0] - 2026-11-26

### Added

- First public version of Lavagon.
- Main window with per-service switches, *Start All / Stop*, Web, Database, Terminal and Root buttons; tray icon; native menu.
- Services: Apache 2.4 (mod_php), Nginx (php-cgi), MySQL / MariaDB, PostgreSQL, MongoDB, Redis, Memcached, Mailpit.
- PHP 5.6 – 8.6 side by side: per-version `php.ini`, extension toggles, quick settings, DLL preloading, Visual C++ runtime / architecture / NTS checks, Windows time zone.
- Auto virtual hosts (`{name}.test`), hosts file sync through a one-off UAC prompt, local CA with per-site HTTPS.
- MySQL: automatic data directory initialization, graceful shutdown limited to the server Lavagon started, create database, change / copy root password, backup, legacy authentication for PHP < 7.4.
- Quick app recipes (Blank, WordPress, Laravel, Symfony, CodeIgniter, Slim, CakePHP).
- Preferences: run at startup, run minimized, start all automatically, document root, data directory, hostname format, ports.
- GitHub Actions build and release workflows.

[Unreleased]: https://github.com/funwkwk/lavagon/compare/v1.3.0...HEAD
[1.3.0]: https://github.com/funwkwk/lavagon/compare/v1.2.0...v1.3.0
[1.2.0]: https://github.com/funwkwk/lavagon/compare/v1.1.2...v1.2.0
[1.1.2]: https://github.com/funwkwk/lavagon/compare/v1.1.1...v1.1.2
[1.1.1]: https://github.com/funwkwk/lavagon/compare/v1.1.0...v1.1.1
[1.1.0]: https://github.com/funwkwk/lavagon/compare/v1.0.1...v1.1.0
[1.0.1]: https://github.com/funwkwk/lavagon/compare/v1.0.0...v1.0.1
[1.0.0]: https://github.com/funwkwk/lavagon/releases/tag/v1.0.0
