# Using BepInEx and Unity Mod Manager together

Use `Unity-Console-Reforged-2.0.0-Coexistence.zip` with BepInEx 5.4.23.6 for Windows x64 Mono and Unity Mod Manager (UMM) 0.33.4. BepInEx handles startup and hosts Reforged. The Reforged bridge starts UMM using BepInEx’s copy of HarmonyX. UMM displays the status of that same Reforged window.

**Use all Reforged files from the coexistence archive.** Both UMM packages contain a file named `UnityConsole.Reforged.UMM.dll`. The standalone file starts its own host. The coexistence file reports the running BepInEx host. Mixing them can cause activation to fail.

## Prepare a rollback copy

Read the [installation precautions](Installation.md#before-copying-files) and [compatibility limits](Compatibility.md) first. The game root contains `PillarsOfEternityII.exe`. The **manager folder** in these instructions is `PillarsOfEternityII_Data/Managed/UnityModManager/`.

1. If you use Reforged already, [prepare your save](Installation.md#changing-or-removing-reforged). Close Deadfire and the loader installer. Keep the game closed until you finish the shared setup.
2. Back up the game root’s `winhttp.dll`, `doorstop_config.ini` and `.doorstop_version` where present. Keep the files together and label the backup with the loader that supplied them. Back up `BepInEx/`, `Mods/` and the manager folder outside the game as well.
3. If you already have a standalone Reforged installation, follow [the removal steps for that package](Installation.md#changing-or-removing-reforged) before switching. Keep the loader installed. Follow **one** of the next two sections, then continue to the shared setup.

## BepInEx was installed first

1. Confirm you have the BepInEx startup files in your backup. In UMM, select your existing Deadfire installation and install with **DoorstopProxy**. Close the installer.
2. Keep the UMM runtime and the generated Deadfire `Config.xml` in the manager folder. Preserve the UMM startup files in a separate backup if you plan to return to UMM alone.
3. Restore the BepInEx copies of `winhttp.dll`, `doorstop_config.ini` and `.doorstop_version` at the game root. Continue to [Shared setup](#shared-setup).

## UMM was installed first

1. Confirm that UMM used **DoorstopProxy** and that you backed up its startup files, manager folder and `Mods/`. An Assembly installation is outside the tested configuration.
2. Install the BepInEx 5.4.23.6 Windows x64 Mono files. Use BepInEx’s startup files at the game root. Keep UMM’s runtime and generated Deadfire `Config.xml` in the manager folder.
3. Continue to [Shared setup](#shared-setup).

## Shared setup

1. Keep `BepInEx/core/0Harmony.dll` in place. Move only `PillarsOfEternityII_Data/Managed/UnityModManager/0Harmony.dll` into your UMM backup outside the game. UMM needs its own copy again if you return to UMM alone.
2. Check the manager folder’s `Config.xml` against the table below. If it differs, check the selected game and DoorstopProxy installation before continuing. Recheck the root files and Harmony after running the installer again.
3. Copy the contents of the archive’s `BepInEx/plugins/` into the matching folder. You should have `UnityConsole.Reforged.dll`, `UnityConsole.Reforged.UmmBridge.dll` and all nine XML files in `Languages/`. Back up any language files with matching names before copying.
4. Copy `Mods/UnityConsoleReforged/` into the game’s `Mods/` folder. It contains `Info.json` and `UnityConsole.Reforged.UMM.dll`. The language files belong with the BepInEx host.
5. **Copy `BepInEx/config/unityconsole.reforged.ummbridge.enabled` last.** This file opts into UMM startup. Use the file supplied in the ZIP.

| UMM profile field | Expected value |
| --- | --- |
| `ModsDirectory` | `Mods` in the game root |
| `StartingPoint` | `[Assembly-CSharp.dll]Game.GameState.Awake:After` |
| `UIStartingPoint` | `[Assembly-CSharp.dll]Game.UI.UIMainMenuManager.OnyxStart:After` |

## Verify both loaders

Launch Deadfire and confirm that UMM shows **Unity Console: Reforged 2.0.0** with BepInEx as its host. Close the manager window and press **Ctrl+F8**. One overlay should open. Close it, verify that input returns to Deadfire and relaunch once.

An open overlay confirms only that the host started. Check the [startup messages](Troubleshooting.md#check-the-latest-launch) for **both** the bridge and the UMM entry. If the manager reports a failed activation, resolve it before loading a save.

The toggle in UMM controls its status entry. Turning it off leaves the BepInEx overlay running. Other UMM mods may require a different Harmony version. Check their requirements separately. Rerunning a loader installer can replace the proxy or restore a second Harmony file, so repeat the file checks before launching.

## Return to a single loader

1. [Prepare a safe save and back up your profiles](Installation.md#changing-or-removing-reforged). Close the game and loader installer.
2. Move `BepInEx/config/unityconsole.reforged.ummbridge.enabled` out of the game first. Remove `UnityConsole.Reforged.UmmBridge.dll` and `UnityConsole.Reforged.dll` from `BepInEx/plugins/`. Remove only the language files that you installed and restore any that you replaced. Move `Mods/UnityConsoleReforged/` to your backup.
3. Choose **one** loader to restore.
   - **BepInEx alone** — Restore the BepInEx startup files as a set. Leave `BepInEx/core/0Harmony.dll` in place. The bridge no longer starts UMM.
   - **UMM alone** — Restore UMM’s DoorstopProxy files as a set and return its original `0Harmony.dll` to the manager folder. Verify that UMM starts directly.
4. If keeping Reforged, [install the matching single-loader archive](Installation.md). Otherwise leave Reforged out and verify that your chosen loader starts cleanly. Preserve unrelated mods and keep the rollback copy until the standard party save loads correctly.

[Installation](Installation.md) · [Troubleshooting](Troubleshooting.md) · [Save recovery](Save-Recovery.md)
