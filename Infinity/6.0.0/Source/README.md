# Infinity Toolkit 6.0.0 · The Captain’s Toolkit

The Mad Engineer

This folder contains the complete Deadfire host, loader adapters, embedded ship illustration, nine language files and build project. The shared Infinity code used by this host is already in `Source/Reforged`. You can build this folder independently. The separate runtime package supplies the shared data and narration components. For a normal game installation, use one complete distribution as described in [Installation](Installation.md).

## Build on Windows x64

Use a short working path, the .NET SDK 11.0.101 and a local Windows Mono copy of Pillars of Eternity II: Deadfire. The project checks the supported GOG 5.1.0.266636 and Steam 5.1.0.266523 managed assembly hashes. Obtain BepInEx 5.4.23.6 x64 Mono and Unity Mod Manager 0.33.4 separately. Keep the original 0Harmony.dll in each build reference folder alongside its corresponding loader DLL. In a coexistence installation the UMM reference folder for compilation must come from a separate, unmodified UMM copy.

Replace the three sample directories below with your local paths. Run this PowerShell command in the same directory as `Build-Reforged.proj`.

```powershell
$managed = 'D:\Games\Deadfire\PillarsOfEternityII_Data\Managed'
$bep = 'D:\References\BepInEx\core'
$umm = 'D:\References\UnityModManager'
dotnet msbuild .\Build-Reforged.proj "-p:ManagedDirectory=$managed" "-p:BepInExCore=$bep" "-p:UnityModManagerDirectory=$umm" /nologo /verbosity:minimal /nodeReuse:false
```

The project checks the loader reference hashes, compiles all four assemblies and emits SHA256SUMS.txt in each variant directory under `Build/<store>`. The GOG and Steam inputs yield matching outputs for each corresponding variant. To build one variant, add `-p:Loader=BepInEx`, `-p:Loader=UmmDirect`, `-p:Loader=UmmCoexistence` or `-p:Loader=UmmBridge`. The two UMM assemblies have the same filename and different purposes. Use [the installation table](Installation.md) to choose the correct one.

Preserve the [license](LICENSE), [original notices](NOTICE.md) and the files in `LICENSES` with redistributions. The game and external loader files remain separate.
