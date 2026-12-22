using System;
using System.IO;
using System.Text;

namespace Lavagon.Core
{
    public partial class Settings
    {
        // There is no DPAPI here: secrets go to their own file that only this user can read (mode 600).
        private static string SecretsFile => Path.Combine(AppPaths.Usr, "secrets.ini");

        public string GetSecret(string section, string key)
        {
            try { return Encoding.UTF8.GetString(Convert.FromBase64String(new IniFile(SecretsFile).Get(section, key))); }
            catch (FormatException) { return ""; }
        }

        public void SetSecret(string section, string key, string value)
        {
            if (!File.Exists(SecretsFile)) Files.WritePrivate(SecretsFile, "");
            var ini = new IniFile(SecretsFile);
            ini.Set(section, key, Convert.ToBase64String(Encoding.UTF8.GetBytes(value ?? "")));
            ini.Save();
        }
    }
}
