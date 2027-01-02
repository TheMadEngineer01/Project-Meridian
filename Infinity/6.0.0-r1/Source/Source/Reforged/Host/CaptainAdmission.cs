using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;

namespace UnityConsole.Reforged.Host
{
    // Included in the active host and the separate UMM bridge. The managed build
    // determines the game API. It does not identify a storefront or an account.
    internal static class CaptainAdmission
    {
        internal const string VersionA = "5.1.0.266636", VersionB = "5.1.0.266523";
        internal const string DigestA = "DCF8762850826534EA4043E1964DA18AC3DCDFB9B20AD5B0D174C816D8938519";
        internal const string DigestB = "F2EFCF5FB9651FE61EBA85AAC6304883BE064C35BD76BF473CB935745D470A98";

        internal static string VersionFor(string digest)
        {
            if (String.Equals(digest, DigestA, StringComparison.OrdinalIgnoreCase)) return VersionA;
            if (String.Equals(digest, DigestB, StringComparison.OrdinalIgnoreCase)) return VersionB;
            throw new InvalidOperationException("Unsupported Deadfire managed assembly.");
        }

        internal static string ReadVersion(string path)
        {
            using (var stream = File.OpenRead(path))
            using (var sha = SHA256.Create())
                return VersionFor(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", ""));
        }

        internal static bool KnownProvider(string store)
        {
            return store == "Steam" || store == "GOG";
        }

        internal static bool Matches(string root, string store, string version, string verifiedVersion)
        {
            if (version != verifiedVersion || (version != VersionA && version != VersionB)) return false;
            string executable = Path.Combine(root, "PillarsOfEternityII.exe");
            if (!File.Exists(executable)) return false;
            return store == "Local" || (KnownProvider(store) &&
                FileVersionInfo.GetVersionInfo(executable).ProductVersion == version);
        }
    }
}
