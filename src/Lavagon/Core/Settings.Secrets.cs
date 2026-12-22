using System;
using System.Security.Cryptography;
using System.Text;

namespace Lavagon.Core
{
    public partial class Settings
    {
        /// <summary>Secret stored encrypted with Windows DPAPI (only this Windows user can read it).</summary>
        public string GetSecret(string section, string key)
        {
            var v = _ini.Get(section, key, "");
            if (v.Length == 0) return "";
            try
            {
                var bytes = ProtectedData.Unprotect(Convert.FromBase64String(v), null, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(bytes);
            }
            catch { return ""; }
        }

        public void SetSecret(string section, string key, string value)
        {
            if (string.IsNullOrEmpty(value)) { Set(section, key, ""); return; }
            var bytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(value), null, DataProtectionScope.CurrentUser);
            Set(section, key, Convert.ToBase64String(bytes));
        }
    }
}
