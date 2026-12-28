using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using UnityEngine;

namespace UnityConsole.Reforged.Host
{
    internal enum ReforgedLoader { BepInEx, Umm }

    internal static class HostCompatibility
    {
        private const string UnityVersion = "2019.4.41f1";
        private const string GameAssemblyIdentity = "Assembly-CSharp, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null";
        private const string GogVersion = "5.1.0.266636";
        private const string SteamVersion = "5.1.0.266523";
        private const string GogAssembly = "DCF8762850826534EA4043E1964DA18AC3DCDFB9B20AD5B0D174C816D8938519";
        private const string SteamAssembly = "F2EFCF5FB9651FE61EBA85AAC6304883BE064C35BD76BF473CB935745D470A98";
        private const string BepHarmony = "1A21CC03424FC82C3DD1346905D16494536B9595AE4162228D99FB7C285C1031";
        private const string UmmHarmony = "9611251F080E4855CD9D5FA54B5E56034DF25B70B374C49BA09550B08A1BF875";
        private const string UmmManager = "C5ED5617457F597D7BEFB272F9FE311D7128C647FD427A114C197BEA13475239";

        internal static string Verify(ReforgedLoader loader)
        {
            if (Application.platform != RuntimePlatform.WindowsPlayer || IntPtr.Size != 8 ||
                Type.GetType("Mono.Runtime") == null || Application.unityVersion != UnityVersion)
                throw new InvalidOperationException("Runtime mismatch. Requires Windows x64 Mono and Unity " + UnityVersion +
                    ". Detected " + Application.platform + " / Unity " + Application.unityVersion + ".");

            string gameRoot = Path.GetDirectoryName(Application.dataPath);
            string executable = Path.Combine(gameRoot, "PillarsOfEternityII.exe");
            string assembly = Path.Combine(Application.dataPath, "Managed", "Assembly-CSharp.dll");
            string gameVersion = FileVersionInfo.GetVersionInfo(executable).ProductVersion;
            CheckGameBuild(gameVersion, Hash(assembly), AssemblyName.GetAssemblyName(assembly).FullName, typeof(Game.GameInput).Assembly.FullName);
            VerifyLoader(loader);
            return gameVersion;
        }

        internal static void CheckGameBuild(string gameVersion, string digest, string diskIdentity, string loadedIdentity)
        {
            string expectedAssembly;
            if (gameVersion == GogVersion)
                expectedAssembly = GogAssembly;
            else if (gameVersion == SteamVersion)
                expectedAssembly = SteamAssembly;
            else
                throw new InvalidOperationException("Unsupported Deadfire build " + (gameVersion ?? "unknown") +
                    ". Expected GOG " + GogVersion + " or Steam " + SteamVersion + ".");

            if (diskIdentity != GameAssemblyIdentity || loadedIdentity != GameAssemblyIdentity ||
                !string.Equals(digest, expectedAssembly, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Assembly-CSharp.dll mismatch for Deadfire " + gameVersion +
                    ". Verify the installation and check for assembly patchers. SHA-256 " + digest + ".");
        }

        private static void VerifyLoader(ReforgedLoader loader)
        {
            Assembly harmony = OnlyLoaded("0Harmony");
            if (!ReferenceEquals(harmony, typeof(HarmonyLib.Harmony).Assembly) || string.IsNullOrEmpty(harmony.Location))
                throw new InvalidOperationException("The Reforged host could not bind to the one loaded Harmony provider.");
            string harmonyDigest = Hash(harmony.Location);
            Version harmonyVersion = harmony.GetName().Version;
            bool isBepHarmony = harmonyVersion == new Version(2, 9, 0, 0) && harmonyDigest == BepHarmony;

            if (loader == ReforgedLoader.BepInEx)
            {
                if (!isBepHarmony)
                    throw new InvalidOperationException("The Reforged BepInEx host requires the pinned BepInEx HarmonyX provider.");
                return;
            }

            Assembly manager = OnlyLoaded("UnityModManager");
            if (manager.GetName().Version != new Version(0, 33, 4, 0) ||
                string.IsNullOrEmpty(manager.Location) || Hash(manager.Location) != UmmManager)
                throw new InvalidOperationException("The Reforged UMM host requires the pinned Unity Mod Manager runtime.");

            if (isBepHarmony)
            {
                OnlyLoaded("BepInEx");
                return;
            }
            if (harmonyVersion != new Version(2, 2, 2, 0) || harmonyDigest != UmmHarmony ||
                !string.Equals(Path.GetDirectoryName(Path.GetFullPath(manager.Location)),
                    Path.GetDirectoryName(Path.GetFullPath(harmony.Location)), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("The Reforged UMM host requires the pinned vendor Harmony or shared BepInEx HarmonyX.");
        }

        private static Assembly OnlyLoaded(string name)
        {
            Assembly found = null;
            foreach (Assembly candidate in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (candidate.GetName().Name != name)
                    continue;
                if (found != null)
                    throw new InvalidOperationException("Reforged requires exactly one loaded " + name + " assembly.");
                found = candidate;
            }
            return found ?? throw new InvalidOperationException("Reforged could not locate the loaded " + name + " assembly.");
        }

        private static string Hash(string file)
        {
            using (var source = File.OpenRead(file))
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(source)).Replace("-", string.Empty);
        }
    }
}
