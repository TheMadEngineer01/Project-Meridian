using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Xml;
using BepInEx;

namespace UnityConsole.Reforged.Host
{
    [BepInPlugin("unityconsole.reforged.ummbridge", "Unity Console: Reforged UMM Bridge", "2.0.0")]
    [BepInDependency("unityconsole.reforged")]
    public sealed class ReforgedUmmBridge : BaseUnityPlugin
    {
        private const string Lease = "unityconsole.reforged.owner";
        private const string EnableFile = "unityconsole.reforged.ummbridge.enabled";
        private const string Proxy = "0F39399EBA05DEA9419781187AE2A6B0555AFCDF1859F1319B6213BE7729013B";
        private const string Manager = "C5ED5617457F597D7BEFB272F9FE311D7128C647FD427A114C197BEA13475239";
        private const string Harmony = "1A21CC03424FC82C3DD1346905D16494536B9595AE4162228D99FB7C285C1031";
        private const string Dnlib = "54C7968CFBDDA0E9FDDFA0F844D2DBEF3BB3A5A4D2D7462D5413EAC3FD0614CA";
        private const string HarmonyRequest = "0Harmony, Version=2.4.3.0, Culture=neutral, PublicKeyToken=null";
        private const string GameIdentity = "Assembly-CSharp, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null";
        private const string StartingPoint = "[Assembly-CSharp.dll]Game.GameState.Awake:After";
        private const string UIStartingPoint = "[Assembly-CSharp.dll]Game.UI.UIMainMenuManager.OnyxStart:After";
        private static readonly AppDomain Domain = AppDomain.CurrentDomain;
        private Assembly manager, harmony;
        private string managerPath;
        private bool started;
        private string bridgeOwner;
        private const string BridgeLease = Lease + ".ummbridge";

        private void Awake()
        {
            string marker = Path.Combine(Paths.ConfigPath, EnableFile);
            if (!File.Exists(marker))
                return;

            try
            {
                if (File.ReadAllText(marker).Trim() != "enabled")
                    throw new InvalidOperationException("The explicit UMM bridge opt-in file is invalid.");
                string root = Paths.GameRootPath;
                string managed = Path.Combine(root, "PillarsOfEternityII_Data", "Managed");
                string vendor = Path.Combine(managed, "UnityModManager");
                managerPath = Path.Combine(vendor, "UnityModManager.dll");
                RequireGameProfile(managed);
                RequireHash(Path.Combine(root, "winhttp.dll"), Proxy);
                RequireHash(managerPath, Manager);
                RequireHash(Path.Combine(vendor, "dnlib.dll"), Dnlib);
                RequireConfig(Path.Combine(vendor, "Config.xml"), root);
                if (File.Exists(Path.Combine(vendor, "0Harmony.dll")) || Loaded("UnityModManager").Length != 0)
                    throw new InvalidOperationException("Remove the competing UMM startup or manager-local Harmony before using the bridge.");
                if (!(Domain.GetData(Lease) is string activeOwner) || activeOwner.Length == 0)
                    throw new InvalidOperationException("The Reforged BepInEx host has not acquired the runtime lease.");

                string harmonyPath = Path.Combine(Paths.BepInExAssemblyDirectory, "0Harmony.dll");
                RequireHash(harmonyPath, Harmony);
                Assembly[] harmonyCandidates = Loaded("0Harmony");
                if (harmonyCandidates.Length != 1 ||
                    harmonyCandidates[0].GetName().Version != new Version(2, 9, 0, 0) ||
                    !string.Equals(harmonyCandidates[0].Location, harmonyPath, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("The bridge requires exactly one pinned BepInEx HarmonyX assembly.");
                harmony = harmonyCandidates[0];

                Assembly[] game = Loaded("Assembly-CSharp");
                if (game.Length > 1)
                    throw new InvalidOperationException("Multiple Deadfire assemblies are present.");
                if (game.Length == 1)
                    StartManager(game[0]);
                else
                    Domain.AssemblyLoad += OnAssemblyLoad;
            }
            catch (Exception error)
            {
                StopListening();
                Logger.LogError("Reforged UMM bridge refused: " + error.GetBaseException().Message);
            }
        }

        private void OnAssemblyLoad(object sender, AssemblyLoadEventArgs args)
        {
            if (args.LoadedAssembly.GetName().Name == "Assembly-CSharp")
                StartManager(args.LoadedAssembly);
        }

        private void StartManager(Assembly game)
        {
            Domain.AssemblyLoad -= OnAssemblyLoad;
            if (started)
                return;
            started = true;
            try
            {
                if (game.FullName != GameIdentity || Loaded("Assembly-CSharp").Length != 1 ||
                    Loaded("UnityModManager").Length != 0 || Loaded("0Harmony").Length != 1)
                    throw new InvalidOperationException("The loaded game and loader identities are not unique.");
                Type state = game.GetType("Game.GameState", true);
                FieldInfo instance = state.GetField("s_instance", BindingFlags.NonPublic | BindingFlags.Static);
                if (instance == null || instance.FieldType != state || instance.GetValue(null) != null)
                    throw new InvalidOperationException("The bridge missed the native GameState startup boundary.");

                Domain.AssemblyResolve += ResolveManagerHarmony;
                manager = Assembly.LoadFrom(managerPath);
                Type injector = manager.GetType("UnityModManagerNet.Injector", true);
                MethodInfo run = injector.GetMethod("Run", BindingFlags.Public | BindingFlags.Static,
                    null, new[] { typeof(bool) }, null);
                if (run == null || run.ReturnType != typeof(void))
                    throw new InvalidOperationException("The pinned UMM manager startup contract was not found.");
                bridgeOwner = Domain.GetData(Lease) as string;
                if (string.IsNullOrEmpty(bridgeOwner) || Domain.GetData(BridgeLease) != null)
                    throw new InvalidOperationException("Reforged requires a single active BepInEx owner before UMM starts.");
                Domain.SetData(BridgeLease, bridgeOwner);
                run.Invoke(null, new object[] { true });
                if (Loaded("0Harmony").Length != 1 || Loaded("UnityModManager").Length != 1)
                    throw new InvalidOperationException("UMM startup loaded a competing runtime assembly.");
                Logger.LogInfo("REFORGED_UMM_BRIDGE_READY proxy=BepInEx harmony_instances=1");
            }
            catch (Exception error)
            {
                StopListening();
                Logger.LogError("Reforged UMM bridge refused: " + error.GetBaseException().Message);
            }
        }

        private Assembly ResolveManagerHarmony(object sender, ResolveEventArgs args) =>
            args.RequestingAssembly == manager && args.Name == HarmonyRequest && Loaded("0Harmony").Length == 1 ? harmony : null;

        private void OnDestroy() => StopListening();

        private void StopListening()
        {
            Domain.AssemblyLoad -= OnAssemblyLoad;
            if (bridgeOwner != null && string.Equals(Domain.GetData(BridgeLease) as string, bridgeOwner, StringComparison.Ordinal))
                Domain.SetData(BridgeLease, null);
            bridgeOwner = null;
            Domain.AssemblyResolve -= ResolveManagerHarmony;
        }

        private static Assembly[] Loaded(string name) =>
            Domain.GetAssemblies().Where(assembly => assembly.GetName().Name == name).ToArray();

        private static void RequireGameProfile(string managed)
        {
            string version = FileVersionInfo.GetVersionInfo(Paths.ExecutablePath).ProductVersion;
            string expected;
            if (version == "5.1.0.266636")
                expected = "DCF8762850826534EA4043E1964DA18AC3DCDFB9B20AD5B0D174C816D8938519";
            else if (version == "5.1.0.266523")
                expected = "F2EFCF5FB9651FE61EBA85AAC6304883BE064C35BD76BF473CB935745D470A98";
            else
                throw new InvalidOperationException("The Deadfire executable falls outside the pinned support matrix.");
            RequireHash(Path.Combine(managed, "Assembly-CSharp.dll"), expected);
        }

        private static void RequireConfig(string path, string root)
        {
            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                MaxCharactersInDocument = 16384,
            };
            var config = new XmlDocument { XmlResolver = null };
            using (XmlReader reader = XmlReader.Create(path, settings))
                config.Load(reader);
            string mods = config.SelectSingleNode("/Config/ModsDirectory")?.InnerText;
            string expected = Path.Combine(root, "Mods");
            if (string.IsNullOrWhiteSpace(mods) || !string.Equals(Path.GetFullPath(Path.Combine(root, mods)),
                expected, StringComparison.OrdinalIgnoreCase) ||
                config.SelectSingleNode("/Config/StartingPoint")?.InnerText != StartingPoint ||
                config.SelectSingleNode("/Config/UIStartingPoint")?.InnerText != UIStartingPoint)
                throw new InvalidOperationException("The UMM profile must use the original Deadfire hooks and the installation's Mods folder.");
        }

        private static void RequireHash(string path, string expected)
        {
            using (var file = File.OpenRead(path))
            using (var sha = SHA256.Create())
            {
                if (BitConverter.ToString(sha.ComputeHash(file)).Replace("-", string.Empty) != expected)
                    throw new InvalidOperationException("The loader file differs from the pinned build: " + Path.GetFileName(path));
            }
        }
    }
}
