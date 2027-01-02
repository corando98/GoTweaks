using System;
using System.IO;
using System.Linq;

namespace XboxGamingBarHelper.Services
{
    internal static class GoTweaksUpdateRules
    {
        internal static bool IsAllowedDownloadUrl(string url)
        {
            return Uri.TryCreate(url, UriKind.Absolute, out var uri)
                && uri.Scheme == Uri.UriSchemeHttps
                && (MatchesDomain(uri.Host, "github.com") || MatchesDomain(uri.Host, "githubusercontent.com"));
        }

        /// <summary>
        /// The package inside an extracted release, or null. Release zips name it .appxbundle,
        /// because updaters up to V15.2 close the helper when they find a .msixbundle they
        /// cannot install. It is the same format, so it gets its usual name back here.
        /// </summary>
        internal static string FindBundle(string folder)
        {
            string bundle = Directory.GetFiles(folder, "*.msixbundle", SearchOption.AllDirectories).FirstOrDefault();
            if (bundle != null) return bundle;
            string renamed = Directory.GetFiles(folder, "*.appxbundle", SearchOption.AllDirectories).FirstOrDefault();
            if (renamed == null) return null;
            bundle = Path.ChangeExtension(renamed, ".msixbundle");
            File.Move(renamed, bundle);
            return bundle;
        }

        private static bool MatchesDomain(string host, string domain)
        {
            return host.Equals(domain, StringComparison.OrdinalIgnoreCase)
                || host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Strips the leading "v" GitHub tags often carry ("v0.3.2" → "0.3.2").</summary>
        internal static string NormaliseVersion(string tag)
        {
            if (string.IsNullOrWhiteSpace(tag)) return "";
            var t = tag.Trim();
            if (t.Length > 1 && (t[0] == 'v' || t[0] == 'V')) t = t.Substring(1);
            return t;
        }

        /// <summary>
        /// Dotted-numeric compare; returns true if <paramref name="candidate"/>
        /// is strictly newer than <paramref name="current"/>. Anything
        /// unparsable falls back to a case-insensitive not-equal check so we
        /// don't offer an "update" that's just a rename.
        /// </summary>
        internal static bool IsNewer(string candidate, string current)
        {
            if (string.IsNullOrWhiteSpace(candidate) || string.IsNullOrWhiteSpace(current)) return false;
            var c = ParseVersion(candidate);
            var i = ParseVersion(current);
            if (c == null || i == null)
                return !string.Equals(candidate, current, StringComparison.OrdinalIgnoreCase);
            int len = Math.Max(c.Length, i.Length);
            for (int k = 0; k < len; k++)
            {
                long a = k < c.Length ? c[k] : 0;
                long b = k < i.Length ? i[k] : 0;
                if (a > b) return true;
                if (a < b) return false;
            }
            return false;
        }

        private static long[] ParseVersion(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            var parts = s.Split('.');
            var r = new long[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                var digits = new string(parts[i].TakeWhile(char.IsDigit).ToArray());
                if (digits.Length == 0) return null;
                if (!long.TryParse(digits, out r[i])) return null;
            }
            return r;
        }
    }
}
