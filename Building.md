# Building from source

The v1.0.0 Source ZIP contains the sources and build recipe for the exact qualified v0.1.0 runtime carried in this public release. The build retains the runtime's internal version metadata. [Release version notes](Release-Version.md)

Use the .NET SDK on Windows. The release build has been reproduced with SDK 11.0.100 and 11.0.101. Provide the managed directory from a supported Windows x64 Deadfire installation, BepInEx 5.4.23.6's `BepInEx/core` directory, and the Unity Mod Manager 0.33.4 manager directory containing its original Harmony assembly. [BepInEx 5.4.23.6](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.6) · [Unity Mod Manager](https://www.nexusmods.com/site/mods/21)

Run MSBuild from the extracted source directory. Replace the three example paths with your own reference directories.

```text
dotnet msbuild Build-Reforged.proj "-p:ManagedDirectory=D:/Games/Deadfire/PillarsOfEternityII_Data/Managed" "-p:BepInExCore=D:/BuildReferences/BepInEx/core" "-p:UnityModManagerDirectory=D:/BuildReferences/UnityModManager"
```

The project identifies the game build by its assembly fingerprint and checks the loader references. It writes BepInEx, direct UMM, coexistence UMM, and the bridge under `Build/GOG` or `Build/Steam`. Use `-p:Loader=BepInEx`, `UmmDirect`, `UmmCoexistence`, or `UmmBridge` to build a single loader. Set `-p:OutputDirectory=...` to choose a different output directory.

The game and loader binaries are supplied through the reference paths. Compare the output DLL hashes with the release's archive manifest to verify a reproducible build.
