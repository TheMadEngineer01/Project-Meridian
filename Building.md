# Building from source

These sources build Unity Console: Reforged 2.0.0. The game, BepInEx and Unity Mod Manager are external references. Supply local, unmodified copies.

Use the .NET SDK on Windows. Use SDK 11.0.101 for a byte comparison. Provide the managed directory from a supported Windows x64 Deadfire installation, BepInEx 5.4.23.6's `BepInEx/core` directory, and the Unity Mod Manager 0.33.4 manager directory containing its original Harmony assembly. [BepInEx 5.4.23.6](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.6) · [Unity Mod Manager](https://www.nexusmods.com/site/mods/21)

Run MSBuild from the extracted source directory. Replace the three example paths with your own reference directories.

```text
dotnet msbuild Build-Reforged.proj "-p:ManagedDirectory=D:/Games/Deadfire/PillarsOfEternityII_Data/Managed" "-p:BepInExCore=D:/BuildReferences/BepInEx/core" "-p:UnityModManagerDirectory=D:/BuildReferences/UnityModManager"
```

The project identifies the game build by its assembly fingerprint and checks the loader references. It writes BepInEx, direct UMM, coexistence UMM, and the bridge under `Build/GOG` or `Build/Steam`. Use `-p:Loader=BepInEx`, `UmmDirect`, `UmmCoexistence`, or `UmmBridge` to build a single loader. Set `-p:OutputDirectory=...` to choose a different output directory.

The host projects also copy the nine UTF-8 language packs into the Languages directory beside the DLL. Use the UMM Direct binary only with the standalone UMM configuration. The coexistence configuration uses its own UMM entry, the BepInEx host and the bridge. To verify the build, match the downloaded installation ZIP to its published SHA-256 checksum. Extract it and compare each installed DLL with its corresponding build output. The standalone and combined UMM entries have different jobs. Compare each with the matching package.
