using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Lavagon.Core
{
    /// <summary>
    /// Local HTTPS: one "Lavagon Local CA" (etc/ssl/lavagon-ca.crt) signs a certificate per hostname.
    /// Trust the CA once (Menu > Apache > SSL) and every https://project.test works without warnings.
    /// </summary>
    public static class Certificates
    {
        public static string Dir => Path.Combine(AppPaths.Etc, "ssl");
        public static string CaCert => Path.Combine(Dir, "lavagon-ca.crt");
        private static string CaKey => Path.Combine(Dir, "lavagon-ca.key");
        private static readonly X500DistinguishedName CaName = new X500DistinguishedName("CN=Lavagon Local CA, O=Lavagon");
        private static readonly object Sync = new object();

        public static void EnsureCa()
        {
            lock (Sync)
            {
                if (File.Exists(CaCert) && File.Exists(CaKey)) return;
                using var rsa = RSA.Create(2048);
                var req = Request(CaName, rsa);
                req.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, true, 0, true));
                req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
                Sign(req, rsa, rsa, DateTimeOffset.UtcNow.AddYears(10), CaCert, CaKey);
            }
        }

        public static void EnsureFor(string hostname)
        {
            var crt = Path.Combine(Dir, hostname + ".crt");
            var key = Path.Combine(Dir, hostname + ".key");
            if (File.Exists(crt) && File.Exists(key)) return;
            EnsureCa();

            lock (Sync)
            {
                using var ca = X509CertificateLoader.LoadCertificateFromFile(CaCert);
                using var caKey = RSA.Create();
                caKey.ImportFromPem(File.ReadAllText(CaKey));
                using var rsa = RSA.Create(2048);

                var req = Request(new X500DistinguishedName("CN=" + hostname), rsa);
                req.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, false));
                req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, true));
                req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new OidCollection { new Oid("1.3.6.1.5.5.7.3.1") }, false));
                var san = new SubjectAlternativeNameBuilder();
                san.AddDnsName(hostname);
                if (hostname == "localhost")
                {
                    san.AddIpAddress(IPAddress.Loopback);
                    san.AddIpAddress(IPAddress.IPv6Loopback);
                }
                else san.AddDnsName("*." + hostname);
                req.CertificateExtensions.Add(san.Build());

                var notAfter = DateTimeOffset.UtcNow.AddDays(820); // Apple refuses more than 825 days
                if (notAfter > ca.NotAfter) notAfter = ca.NotAfter.AddDays(-1);
                Sign(req, rsa, caKey, notAfter, crt, key);
            }
        }

        private static CertificateRequest Request(X500DistinguishedName name, RSA key)
        {
            var req = new CertificateRequest(name, key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            req.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(req.PublicKey, false));
            return req;
        }

        private static void Sign(CertificateRequest req, RSA key, RSA issuerKey, DateTimeOffset notAfter, string crtPath, string keyPath)
        {
            var serial = RandomNumberGenerator.GetBytes(16);
            serial[0] = (byte)((serial[0] & 0x7F) | 0x01);
            var generator = X509SignatureGenerator.CreateForRSA(issuerKey, RSASignaturePadding.Pkcs1);
            using var cert = req.Create(CaName, generator, DateTimeOffset.UtcNow.AddDays(-1), notAfter, serial);
            Directory.CreateDirectory(Dir);
            Files.WritePrivate(keyPath, key.ExportPkcs8PrivateKeyPem() + "\n");
            File.WriteAllText(crtPath, cert.ExportCertificatePem() + "\n");
        }

        /// <summary>Adds the Lavagon CA to the trusted roots. Returns a note for the user, or null when cancelled.</summary>
        public static string TrustCa()
        {
            EnsureCa();
            if (Platform.IsMac)
            {
                var keychain = Path.Combine(Platform.Home, "Library/Keychains/login.keychain-db");
                var r = Proc.Run("/usr/bin/security", new[] { "add-trusted-cert", "-r", "trustRoot", "-k", keychain, CaCert }, null, 300000);
                if (!r.Ok) throw new LavagonException("The certificate was not trusted:\n" + r.Output);
                return "Lavagon Local CA is now trusted on this Mac.\nRestart your browser.";
            }

            var (dir, update) = new[]
            {
                ("/usr/local/share/ca-certificates", "update-ca-certificates"),
                ("/etc/pki/ca-trust/source/anchors", "update-ca-trust"),
                ("/etc/ca-certificates/trust-source/anchors", "update-ca-trust"),
            }.FirstOrDefault(x => Directory.Exists(x.Item1) && Platform.Which(x.Item2) != null);
            if (dir == null) throw new LavagonException("Unknown certificate store. Add this file to your trusted certificates yourself:\n" + CaCert);
            var result = Elevate.Run($"cp {Elevate.Quote(CaCert)} {dir}/lavagon-ca.crt && chmod 644 {dir}/lavagon-ca.crt && {update}", "Trust the Lavagon Local CA");
            if (result == null) return null;
            if (!result.Ok) throw new LavagonException("The certificate was not trusted:\n" + result.Output);

            // Chrome and Chromium use their own per-user store.
            var certutil = Platform.Which("certutil");
            var nss = Path.Combine(Platform.Home, ".pki/nssdb");
            bool chrome = certutil != null && Directory.Exists(nss) &&
                          Proc.Run(certutil, new[] { "-d", "sql:" + nss, "-A", "-t", "C,,", "-n", "Lavagon Local CA", "-i", CaCert }).Ok;
            return "Lavagon Local CA is now trusted by the system" + (chrome ? " and Chrome" : "") + ".\nRestart your browser.\n\n" +
                   "A browser that still warns has its own certificate store: import this file in its settings:\n" + CaCert;
        }
    }
}
