using System;
using System.IO;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;

namespace MEPPanel.Licensing
{
    internal enum LicenseFileStatus
    {
        Valid,
        /// <summary>The file does not exist or the share did not answer in time.</summary>
        NotFound,
        /// <summary>The file exists but could not be read.</summary>
        ReadError,
        /// <summary>The content does not match.</summary>
        Invalid
    }

    /// <summary>
    /// General checks for "inside the company network" use: a license file on a network share and the Windows domain of
    /// the current user. Nothing product-specific lives here: path, expected value and domain are passed in
    /// (see <see cref="LicensePolicy"/>).
    /// </summary>
    internal static class InternalCheck
    {
        /// <summary>
        /// Reads the file and compares the SHA-256 of its trimmed text with <paramref name="expectedSha256Hex"/>
        /// (so the secret itself is never stored in the DLL). A share that does not answer within
        /// <paramref name="timeout"/> counts as NotFound instead of freezing Revit's startup.
        /// </summary>
        public static LicenseFileStatus CheckLicenseFile(string path, string expectedSha256Hex, TimeSpan timeout)
        {
            Task<LicenseFileStatus> task = Task.Run(() => CheckLicenseFileCore(path, expectedSha256Hex));
            return task.Wait(timeout) ? task.Result : LicenseFileStatus.NotFound;
        }

        /// <summary>Domain part of "DOMAIN\user" for the current Windows user.</summary>
        public static string GetCurrentDomain()
        {
            string fullUserName = WindowsIdentity.GetCurrent().Name;
            return fullUserName.Split('\\')[0];
        }

        public static bool IsInDomain(string expectedDomain)
        {
            return string.Equals(GetCurrentDomain(), expectedDomain, StringComparison.OrdinalIgnoreCase);
        }

        private static LicenseFileStatus CheckLicenseFileCore(string path, string expectedSha256Hex)
        {
            try
            {
                if (!File.Exists(path))
                    return LicenseFileStatus.NotFound;

                string content = File.ReadAllText(path).Trim();
                bool matches = string.Equals(Sha256Hex(content), expectedSha256Hex, StringComparison.OrdinalIgnoreCase);
                return matches ? LicenseFileStatus.Valid : LicenseFileStatus.Invalid;
            }
            catch (Exception)
            {
                return LicenseFileStatus.ReadError;
            }
        }

        private static string Sha256Hex(string text)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                var builder = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash)
                    builder.Append(b.ToString("x2"));
                return builder.ToString();
            }
        }
    }
}
