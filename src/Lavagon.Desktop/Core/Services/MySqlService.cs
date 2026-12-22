using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace Lavagon.Core.Services
{
    /// <summary>MySQL or MariaDB.</summary>
    public class MySqlService : ServiceBase
    {
        public override string Key => "mysql";
        public override string Title => IsMariaDb ? "MariaDB" : "MySQL";
        public override bool DefaultUse => true;
        protected override IEnumerable<string> ExeCandidates => SystemExe("mariadbd", "mysqld")
            .Concat(Brew("mysql", "bin/mysqld")).Concat(Brew("mariadb", "bin/mariadbd"));
        protected override int StartupCheckMs => 1500;
        protected override int StopTimeoutMs => 60000; // InnoDB may have a lot to write

        public int TcpPort => Port("Port", 3306);
        public override int[] Ports => new[] { TcpPort };

        public bool IsMariaDb => Probe.Output(ExePath, VersionArgs).Contains("MariaDB", StringComparison.OrdinalIgnoreCase);

        private string Client(params string[] names) =>
            names.SelectMany(n => new[] { Path.Combine(Path.GetDirectoryName(ExePath), n), Path.Combine(Dir, "bin", n) }).FirstOrDefault(File.Exists);
        public string ClientExe => Client("mariadb", "mysql");
        public string DumpExe => Client("mariadb-dump", "mysqldump");

        private string Slug => (IsMariaDb ? "mariadb-" : "mysql-") + Versions.MajorMinor(Version);
        public string IniFile => Path.Combine(AppPaths.Etc, "mysql", Slug, "my.ini");
        public override string LogFile => Path.Combine(AppPaths.Logs, "mysqld.log");

        /// <summary>Data directory: data/mysql-8.4 by default (one per major.minor, data is not portable across them).</summary>
        public string DataDir
        {
            get
            {
                var custom = App.Settings.Get(Key, "DataDir");
                return string.IsNullOrWhiteSpace(custom) ? Path.Combine(AppPaths.Data, Slug) : Path.GetFullPath(Path.Combine(AppPaths.Root, custom));
            }
            set => App.Settings.Set(Key, "DataDir", value);
        }

        public string RootPassword
        {
            get => App.Settings.GetSecret(Key, "RootPassword");
            set => App.Settings.SetSecret(Key, "RootPassword", value);
        }

        public static bool HasFiles(string dir) => Directory.Exists(dir) && Directory.EnumerateFileSystemEntries(dir).Any();

        protected override void Prepare()
        {
            if (!File.Exists(IniFile)) WriteIfChanged(IniFile, Templates.MyIni);
            if (!HasFiles(DataDir)) InitializeDataDir();
        }

        public System.Version VersionNumber =>
            global::System.Version.TryParse(Versions.MajorMinor(Version), out var v) ? v : new System.Version(8, 0);

        /// <summary>MySQL 8 defaults to caching_sha2_password, which PHP older than 7.4 cannot use.</summary>
        public bool LegacyAuthApplies => !IsMariaDb && VersionNumber >= new System.Version(8, 0);
        public bool LegacyAuthAvailable => LegacyAuthApplies && VersionNumber < new System.Version(9, 0);
        public bool LegacyAuth
        {
            get => App.Settings.GetBool(Key, "LegacyAuth", false);
            private set => App.Settings.SetBool(Key, "LegacyAuth", value);
        }

        private List<string> ServerArgs()
        {
            var args = new List<string>
            {
                "--defaults-file=" + IniFile, "--datadir=" + DataDir, "--port=" + TcpPort, "--bind-address=127.0.0.1",
                "--socket=" + Path.Combine(AppPaths.Tmp, "mysql.sock"), "--pid-file=" + Path.Combine(AppPaths.Tmp, "mysqld.pid"),
            };
            if (IsMariaDb) return args;
            args.Add("--loose-mysqlx=0"); // the X protocol would open port 33060 and its own socket
            var v84 = new System.Version(8, 4);
            if (LegacyAuthAvailable && VersionNumber >= v84) args.Add("--mysql-native-password=ON");
            if (LegacyAuth && LegacyAuthAvailable)
                args.Add(VersionNumber >= v84 ? "--authentication-policy=mysql_native_password" : "--default-authentication-plugin=mysql_native_password");
            return args;
        }

        protected override Process Launch() => StartService(ServerArgs().ToArray());

        private void InitializeDataDir()
        {
            bool existed = Directory.Exists(DataDir);
            Directory.CreateDirectory(DataDir);
            RunResult r;
            if (IsMariaDb)
            {
                var installDb = Client("mariadb-install-db", "mysql_install_db")
                    ?? throw new LavagonException("mariadb-install-db was not found. Reinstall the MariaDB server package.");
                r = Proc.Run(installDb, new[]
                {
                    "--no-defaults", "--basedir=" + Dir, "--datadir=" + DataDir, "--auth-root-authentication-method=normal", "--skip-test-db",
                }, null, 180000);
            }
            else r = Proc.Run(ExePath, ServerArgs().Append("--initialize-insecure").Append("--log-error=stderr"), null, 180000);

            if (!r.Ok)
            {
                try
                {
                    Directory.Delete(DataDir, true); // only what the failed setup left: the folder was empty before
                    if (existed) Directory.CreateDirectory(DataDir);
                }
                catch { /* ignored */ }
                var hint = Platform.IsLinux && !IsMariaDb && Directory.Exists("/etc/apparmor.d")
                    ? "\n\nHint: Ubuntu's AppArmor profile keeps its MySQL package out of your home folder. Use MariaDB (apt install mariadb-server)."
                    : "";
                throw new LavagonException($"Could not initialize the {Title} data directory:\n{DataDir}\n\n{Env.LastLines(r.Output, 15)}{hint}");
            }
            RootPassword = "";
            LegacyAuth = false;
            Log.Info($"{Title} data directory initialized: {DataDir}");
        }

        public void SetLegacyAuth(bool enable)
        {
            var plugin = enable ? "mysql_native_password" : "caching_sha2_password";
            var r = Sql($"ALTER USER 'root'@'localhost' IDENTIFIED WITH {plugin} BY '{Escape(RootPassword)}'; FLUSH PRIVILEGES;");
            if (!r.Ok) throw new LavagonException("Could not change the authentication method:\n" + r.Output);
            LegacyAuth = enable;
            Restart(); // the server's default plugin is a startup option
        }

        public void ChangeRootPassword(string password)
        {
            var with = LegacyAuth && LegacyAuthAvailable ? "WITH mysql_native_password " : "";
            var r = Sql($"ALTER USER 'root'@'localhost' IDENTIFIED {with}BY '{Escape(password)}'; FLUSH PRIVILEGES;");
            if (!r.Ok) throw new LavagonException("Could not change the root password. Reason:\n" + r.Output);
            RootPassword = password;
        }

        private static string Escape(string s) => (s ?? "").Replace("\\", "\\\\").Replace("'", "\\'");

        private string[] ClientArgs(string credentials, params string[] extra) =>
            new[] { "--defaults-file=" + credentials, "-h", "127.0.0.1", "-P", TcpPort.ToString(), "-u", "root" }.Concat(extra).ToArray();

        /// <summary>Writes the password to a private option file so it never shows up on a command line.</summary>
        private string WriteCredentials()
        {
            var file = Path.Combine(AppPaths.Tmp, $"lavagon-{Guid.NewGuid():N}.cnf");
            Files.WritePrivate(file, "[client]\npassword=\"" + RootPassword.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"\n");
            return file;
        }

        private T WithCredentials<T>(Func<string, T> work)
        {
            if (!IsRunning) throw new LavagonException($"Please start {Title} first!");
            if (ClientExe == null) throw new LavagonException($"The {Title} client program was not found.");
            var file = WriteCredentials();
            try { return work(file); }
            finally { File.Delete(file); }
        }

        /// <summary>Run SQL as root through the command line client.</summary>
        public RunResult Sql(string sql) =>
            WithCredentials(c => Proc.Run(ClientExe, ClientArgs(c, "--batch"), null, 60000, input: sql));

        public void Backup(string file)
        {
            if (DumpExe == null) throw new LavagonException("mysqldump was not found.");
            var r = WithCredentials(c => Proc.Run(DumpExe, ClientArgs(c, "--all-databases", "--routines", "--events", "--result-file=" + file), null, 3600000));
            if (!r.Ok) throw new LavagonException("Backup failed:\n" + r.Output);
        }

        /// <summary>The database client in a terminal window, logged in as root.</summary>
        public void OpenClient()
        {
            if (ClientExe == null) throw new LavagonException($"The {Title} client program was not found.");
            var credentials = WriteCredentials();
            Env.RunInTerminal($"trap 'rm -f {credentials}' EXIT\n{string.Join(" ", ClientArgs(credentials).Prepend(ClientExe).Select(Elevate.Quote))}", AppPaths.Root);
        }
    }
}
