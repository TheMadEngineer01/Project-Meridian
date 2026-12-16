# Using BepInEx and Unity Mod Manager together

These steps use BepInEx 5.4.23.6 for native startup, the Unity Mod Manager 0.33.4 DoorstopProxy installation to stage the manager, and the Reforged bridge to start that manager. Close Deadfire and its loader installer before changing files. Keep a copy of the files you replace, separate from the game directory.

## BepInEx was installed first

1. Back up `winhttp.dll`, `doorstop_config.ini`, `.doorstop_version`, the `BepInEx` configuration, and any existing `Mods` and `PillarsOfEternityII_Data/Managed/UnityModManager` directories.
2. Select the existing Deadfire installation in Unity Mod Manager, install with **DoorstopProxy**, and close the installer before starting the game. Keep the manager runtime and the generated Deadfire `Config.xml` under `PillarsOfEternityII_Data/Managed/UnityModManager`.
3. Restore the BepInEx copies of `winhttp.dll`, `doorstop_config.ini`, and `.doorstop_version` at the game root.
4. Follow the shared setup below.

## Unity Mod Manager was installed first

1. Check that the UMM installer used **DoorstopProxy**. Back up the game root's proxy and Doorstop configuration, the manager directory, and `Mods`.
2. Install the official BepInEx 5.4.23.6 Windows x64 Mono files. Keep the UMM runtime and generated Deadfire `Config.xml` in the manager directory.
3. Follow the shared setup below.

## Shared setup

1. Keep BepInEx's HarmonyX in `BepInEx/core`. Move `PillarsOfEternityII_Data/Managed/UnityModManager/0Harmony.dll` into your backup outside the game directory so the bridge can use the shared HarmonyX.
2. Check the manager's generated `Config.xml`. `ModsDirectory` should be `Mods` for the game-root `Mods` directory. The tested `StartingPoint` was `[Assembly-CSharp.dll]Game.GameState.Awake:After`, and `UIStartingPoint` was `[Assembly-CSharp.dll]Game.UI.UIMainMenuManager.OnyxStart:After`.
3. Copy the archive's `BepInEx/plugins` and `Mods/UnityConsoleReforged` payloads into their matching locations. Copy `BepInEx/config/unityconsole.reforged.ummbridge.enabled` last.
4. Launch Deadfire. Press **Ctrl+F8** or both controller stick buttons, and confirm that one Reforged window opens. Relaunch once to verify the setup. Each additional UMM mod has its own compatibility with the shared HarmonyX.

In the combined package, the Reforged row in UMM reports the BepInEx host. Its toggle controls that manager entry. The overlay runs under BepInEx. To turn the mod off completely, follow the rollback guidance below with Deadfire closed. If the manager reports a failed activation, verify the bridge, opt-in file and matching 2.0.0 package before loading a save.

If you rerun the loader installer for this game, verify the native proxy and Harmony files again before launching it. A loader update can replace files used by this setup.

## Return to a single loader

Follow [the rollback precautions](Installation.md), then close the game and remove the Reforged bridge opt-in file. Remove the Reforged language files, coexistence Reforged binaries and `Mods/UnityConsoleReforged`. Restore the chosen loader's backed-up Doorstop files and, for UMM Direct, the manager's backed-up `0Harmony.dll`. Use **Compatibility.md** to pick the supported single-loader archive for your game build. Preserve unrelated mods and save files.
