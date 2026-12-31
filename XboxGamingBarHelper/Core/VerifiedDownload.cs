using System;
using System.IO;
using System.Security.Cryptography;

namespace XboxGamingBarHelper.Core
{
    /// <summary>
    /// Checks a downloaded installer before the elevated helper runs it.
    /// </summary>
    internal static class VerifiedDownload
    {
        /// <summary>
        /// Returns the file opened read-only if its SHA-256 matches, otherwise throws. Keep the
        /// stream open until the installer has started: nobody can replace the file meanwhile.
        /// </summary>
        internal static FileStream OpenVerified(string path, string sha256)
        {
            var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            try
            {
                string actual;
                using (var sha = SHA256.Create())
                    actual = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
                if (!string.Equals(actual, sha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException($"Checksum of {Path.GetFileName(path)} is {actual}, expected {sha256}. Not running it.");
                return stream;
            }
            catch
            {
                stream.Dispose();
                throw;
            }
        }
    }
}
