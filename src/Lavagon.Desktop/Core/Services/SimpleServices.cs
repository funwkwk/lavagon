using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace Lavagon.Core.Services
{
    public class PostgreSqlService : ServiceBase
    {
        public override string Key => "postgresql";
        public override string Title => "PostgreSQL";
        protected override IEnumerable<string> ExeCandidates => DebianVersions().Concat(SystemExe("postgres")).Concat(Brew("postgresql", "bin/postgres"));
        protected override int StopSignal => Proc.SigInt; // "fast" shutdown: does not wait for open connections
        protected override int StartupCheckMs => 1500;

        public int TcpPort => Port("Port", 5432);
        public override int[] Ports => new[] { TcpPort };
        public string DataDir => Path.Combine(AppPaths.Data, "postgresql-" + Version.Split('.')[0]);

        private static IEnumerable<string> DebianVersions() => Directory.Exists("/usr/lib/postgresql")
            ? Directory.GetDirectories("/usr/lib/postgresql").OrderByDescending(d => double.TryParse(Path.GetFileName(d), out var v) ? v : 0).Select(d => d + "/bin/postgres")
            : Enumerable.Empty<string>();

        protected override void Prepare()
        {
            if (File.Exists(Path.Combine(DataDir, "PG_VERSION"))) return;
            var initdb = Path.Combine(Path.GetDirectoryName(ExePath), "initdb");
            var r = Proc.Run(initdb, new[] { "-D", DataDir, "-U", "postgres", "-A", "trust", "-E", "UTF8", "--no-locale" }, null, 180000);
            if (!r.Ok) throw new LavagonException("Could not initialize the PostgreSQL data directory:\n\n" + r.Output);
        }

        // No Unix socket: the default folder (/var/run/postgresql) belongs to the system's PostgreSQL.
        protected override Process Launch() =>
            StartService("-D", DataDir, "-p", TcpPort.ToString(), "-c", "unix_socket_directories=", "-c", "logging_collector=off");
    }

    public class MongoDbService : ServiceBase
    {
        public override string Key => "mongodb";
        public override string Title => "MongoDB";
        protected override IEnumerable<string> ExeCandidates => SystemExe("mongod").Concat(Brew("mongodb-community", "bin/mongod"));

        public int TcpPort => Port("Port", 27017);
        public override int[] Ports => new[] { TcpPort };
        private string DataDir => Path.Combine(AppPaths.Data, "mongodb");

        protected override void Prepare() => Directory.CreateDirectory(DataDir);
        protected override Process Launch() =>
            StartService("--dbpath", DataDir, "--port", TcpPort.ToString(), "--bind_ip", "127.0.0.1", "--unixSocketPrefix", AppPaths.Tmp);
    }

    public class RedisService : ServiceBase
    {
        public override string Key => "redis";
        public override string Title => ExePath?.Contains("valkey") == true ? "Valkey" : "Redis";
        protected override IEnumerable<string> ExeCandidates => SystemExe("redis-server", "valkey-server").Concat(Brew("redis", "bin/redis-server"));

        public int TcpPort => Port("Port", 6379);
        public override int[] Ports => new[] { TcpPort };
        private string DataDir => Path.Combine(AppPaths.Data, "redis");

        protected override void Prepare() => Directory.CreateDirectory(DataDir);
        protected override Process Launch() => StartService("--port", TcpPort.ToString(), "--bind", "127.0.0.1", "--dir", DataDir, "--daemonize", "no");
    }

    public class MemcachedService : ServiceBase
    {
        public override string Key => "memcached";
        public override string Title => "Memcached";
        protected override IEnumerable<string> ExeCandidates => SystemExe("memcached").Concat(Brew("memcached", "bin/memcached"));
        protected override string[] VersionArgs => new[] { "-V" };

        public int TcpPort => Port("Port", 11211);
        public override int[] Ports => new[] { TcpPort };
        protected override Process Launch() => StartService("-l", "127.0.0.1", "-p", TcpPort.ToString(), "-U", "0", "-m", "64");
    }

    /// <summary>Mailpit catches every e-mail sent by your apps (SMTP) and shows them in a web UI.</summary>
    public class MailpitService : ServiceBase
    {
        public override string Key => "mailpit";
        public override string Title => "Mailpit";
        public override bool DefaultUse => true;
        protected override IEnumerable<string> ExeCandidates =>
            new[] { Path.Combine(AppPaths.Bin, "mailpit", "mailpit"), "/usr/local/bin/mailpit" }.Concat(SystemExe("mailpit")).Concat(Brew("mailpit", "bin/mailpit"));
        protected override string[] VersionArgs => new[] { "version", "--no-release-check" };

        public int SmtpPort => Port("SmtpPort", 1025);
        public int HttpPort => Port("HttpPort", 8025);
        public override int[] Ports => new[] { SmtpPort, HttpPort };
        public string WebUrl => $"http://localhost:{HttpPort}";
        private string DataDir => Path.Combine(AppPaths.Data, "mailpit");

        protected override void Prepare() => Directory.CreateDirectory(DataDir);
        protected override Process Launch() => StartService("--smtp", $"127.0.0.1:{SmtpPort}", "--listen", $"127.0.0.1:{HttpPort}",
            "--database", Path.Combine(DataDir, "mailpit.db"));
    }
}
