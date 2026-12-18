# Build Unity Console: Reforged 2.0.0

To play the game, [install one of the three prebuilt packages](Installation.md). The following procedure builds the managed libraries locally on Windows.

## Gather the inputs

Start from the [2.0.0 source ZIP](https://github.com/TheMadEngineer01/Project-Meridian/releases/download/v2.0.0/Unity-Console-Reforged-2.0.0-Source.zip). Check its [SHA-256](Release-Version.md) and extract the entire folder. It contains the exact release sources, [MSBuild project](Build-Reforged.proj), [UMM manifest](Reforged.UMM.Info.json), language packs and license files. The default branch can receive documentation edits independently of the archived source.

Use **.NET SDK 11.0.101** to reproduce the release comparison. From the extracted folder, check `dotnet --version`. For all four targets, supply these three local reference directories.

| Property | Required directory |
| --- | --- |
| `ManagedDirectory` | `PillarsOfEternityII_Data/Managed` from an unmodified Windows x64 Mono installation of GOG 5.1.0.266636 or Steam 5.1.0.266523 |
| `BepInExCore` | `BepInEx/core` from [BepInEx 5.4.23.6](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.6), including HarmonyX |
| `UnityModManagerDirectory` | [Unity Mod Manager](https://www.nexusmods.com/site/mods/21) 0.33.4 directory containing `UnityModManager.dll` and its original `0Harmony.dll` |

Keep a clean copy of UMM for compiling. A working [two-loader installation](Coexistence.md) keeps UMM’s own Harmony library out of the game’s active paths. That copy alone can therefore be missing a reference required by the standalone UMM target. Keep game and loader assemblies outside the source tree.

## Compile

Run this command from the folder that contains `Build-Reforged.proj`. Replace the example paths with the directories above.

```text
dotnet msbuild Build-Reforged.proj "-p:ManagedDirectory=D:/Games/Deadfire/PillarsOfEternityII_Data/Managed" "-p:BepInExCore=D:/BuildReferences/BepInEx/core" "-p:UnityModManagerDirectory=D:/BuildReferences/UnityModManager"
```

The project checks the game assembly fingerprint and the relevant loader references. If a check fails, confirm the version and source of the file named by MSBuild. Keep the fingerprint checks intact.

Outputs go under `Build/GOG` or `Build/Steam`. Append `-p:OutputDirectory=...` to change the output root. To build one target, append `-p:Loader=BepInEx` or substitute another target name from this table.

| Target directory | Output DLL | Compare with |
| --- | --- | --- |
| `BepInEx` | `UnityConsole.Reforged.dll` | BepInEx or Coexistence |
| `UmmDirect` | `UnityConsole.Reforged.UMM.dll` | UMM only |
| `UmmCoexistence` | `UnityConsole.Reforged.UMM.dll` | Coexistence only |
| `UmmBridge` | `UnityConsole.Reforged.UmmBridge.dll` | Coexistence only |

## Check the result

1. Verify the matching [release ZIP](Release-Version.md) before extracting it to a separate location.
2. Use the generated `SHA256SUMS.txt` in each target directory to compare the local DLL’s SHA-256 with its counterpart **inside** that ZIP. The two UMM builds share a filename and serve different roles. Compare each against the correct archive.
3. Check the nine XML files beside the host and the `Info.json` file for the UMM entries. The build produces component folders. Use the release archive as the installation reference, including the `unityconsole.reforged.ummbridge.enabled` opt-in file for coexistence. Keep generated `Compile.rsp` files private because they contain local paths.

All four targets reproduced the corresponding release DLLs with each of the two game reference sets. This comparison checks the compiled files. See [compatibility](Compatibility.md) for the configurations exercised in Deadfire.

[Credits and notices](NOTICE.md) · [Release notes](CHANGELOG.md) · [Home](README.md)
