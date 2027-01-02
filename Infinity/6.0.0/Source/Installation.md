# Deadfire installation

Close Deadfire and back up the existing mod files, language packs, loader settings, exported profiles and saves. Use one complete Windows x64 package matching your loader setup. Copy the package tree relative to the game root, keeping the shared InfinityToolkit directory and all notices. Avoid Assembly mode and leave Assembly-CSharp.dll unchanged.

| Choice | Build output | Destination |
| --- | --- | --- |
| BepInEx 5.4.23.6 | BepInEx host and nine language XML files | `BepInEx/plugins` with its `Languages` folder |
| Unity Mod Manager 0.33.4 | UmmDirect DLL, Info.json and nine language XML files | `Mods/UnityConsoleReforged` with its `Languages` folder. Use DoorstopProxy with the original UMM 0Harmony.dll. |
| Coexistence | BepInEx host and languages, UmmBridge, UmmCoexistence DLL and Info.json | Put the host, languages and bridge in `BepInEx/plugins`. Put only the UMM status DLL and Info.json in `Mods/UnityConsoleReforged`. |

Coexistence uses BepInEx for startup and gameplay. Keep its winhttp.dll, doorstop_config.ini and .doorstop_version at the game root. Keep the UMM DoorstopProxy runtime and its generated Deadfire Config.xml. Keep BepInEx/core/0Harmony.dll active and store the original UMM copy of 0Harmony.dll in your backup outside the game. Install the distribution’s `BepInEx/config/unityconsole.reforged.ummbridge.enabled` marker last. Remove that marker first when rolling back, then restore the previous loader, mod, language and configuration files together.

At the main menu, open one Toolkit window with Ctrl + F7, Ctrl + F8 or both stick buttons. Press Down to reach Infinity features, Right to enter the selected page and Left to return. Check your profile before loading a save. Restore a backup save to undo changes already saved in the game.
