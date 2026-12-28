# Installing Unity Console: Reforged 5.1.0

Choose **one** Reforged archive for your loader setup. The game and loaders are separate downloads. Both storefronts use the same archives. [Download links and checksums](Release-Version.md)

| Your loader setup | Download | Instructions |
| --- | --- | --- |
| BepInEx 5.4.23.6 for Windows x64 Mono | `Unity-Console-Reforged-5.1.0-BepInEx.zip` | [BepInEx alone](#bepinex-alone) |
| Unity Mod Manager (UMM) 0.33.4 with DoorstopProxy | `Unity-Console-Reforged-5.1.0-UMM.zip` | [UMM alone](#umm-alone) |
| Both loaders | `Unity-Console-Reforged-5.1.0-Coexistence.zip` | [Both installation orders](Coexistence.md) |

The [source archive and build instructions](Building.md) are for developers. Combining the single-loader archives can cause a startup conflict.

## Before copying files

1. Find the **game root**, the folder containing `PillarsOfEternityII.exe`. Check its **Properties → Details → Product version**. The supported Windows x64 Mono builds are **5.1.0.266636 on GOG** and **5.1.0.266523 on Steam**. Check [compatibility](Compatibility.md) before changing a setup that uses other mods.
2. Make a separate manual save. Close Deadfire and the loader installer. Back up your saves, settings, mods, loader files and profiles outside the game and any synchronized folders. If you already use Reforged, read [Changing or removing Reforged](#changing-or-removing-reforged) first.
3. Compare the ZIP’s SHA-256 digest with the matching entry in the [release checksums](Release-Version.md). Extract it to a temporary folder. Use the paths below relative to the game root. Keep the included documentation for reference. Copy only the specified files and folders, without an extra archive-name folder.

## BepInEx alone

1. Set up BepInEx 5.4.23.6 using its Windows x64 Mono instructions. Confirm that BepInEx starts with Deadfire, then exit the game.
2. Copy `BepInEx/plugins/UnityConsole.Reforged.dll` to the matching path in the game.
3. Copy all nine XML files from `BepInEx/plugins/Languages/` to the same path in the game. Other plugins can share this folder. Check for matching names and back up conflicting files before copying. Leave unrelated files in place.
4. Follow [First launch](#first-launch).

## UMM alone

1. In UMM 0.33.4 select your existing Pillars of Eternity II: Deadfire folder. Choose **DoorstopProxy** as the installation method. Install the manager and close the installer. The Assembly method falls outside this setup.
2. Copy the archive’s `Mods/UnityConsoleReforged/` folder into the game’s `Mods/` folder. Open `Mods/UnityConsoleReforged/`. You should see `Info.json`, `UnityConsole.Reforged.UMM.dll` and a `Languages/` folder with nine XML files.
3. Launch Deadfire and check that **Unity Console: Reforged 5.1.0** is active in UMM. Close the manager window and continue with [First launch](#first-launch).

## First launch

At the main menu, press **Ctrl+F8**. One Reforged window should open and show **5.1.0**. Open **Toolkit**, check the language and close Reforged with **Ctrl+F8**. Release the keys and confirm that Deadfire responds again. The controller shortcut is a simultaneous press of both stick buttons. See [input coverage](Compatibility.md) for the limits of controller testing.

Exit and relaunch once. If the window is missing, appears twice or shows an error, [check the loader logs](Troubleshooting.md) before loading a save. Start with a copy of your save and try **Preview** followed by **Cancel**. The [user guide](User-Guide.md) explains the controls.

## Update an existing installation

Back up the loader configuration, exported profiles, edited language files and your saves. Close Deadfire. Use the archive for the current loader arrangement. Move the installed Reforged files aside using the removal table below, then copy the complete replacement set. Keep the same mod ID. Replace all nine language packs together. Do not mix loader variants. Check **Window settings**, **Toolkit** and **Captain’s tools** at the title screen before loading a save. Restore custom settings individually. If you switch loaders, read [the coexistence instructions](Coexistence.md) first.

To roll back, close the game and restore the backed-up files as a set. Use a save made before any changes you no longer want. Removing a DLL does not reverse a change already saved by Deadfire.

## Migrating from the original Unity Console

Back up your saves, settings and mod files first. Follow the original console’s removal instructions. Check for its console plugins, IronPython scripts and any game assemblies modified by IPA. Restore original game files from a clean backup or use your storefront’s file verification feature. Check loader files again after verification.

Confirm that Deadfire reaches the main menu cleanly before installing a loader and the matching Reforged package. Reforged keeps its own settings. Keep the old configuration in your backup and start with a copied save.

## Changing or removing Reforged

**Prepare your save while Reforged is still active.** Complete any Ranger retraining or restore its checkpoint. If you expanded the party, use Deadfire’s Party Management screen to bench extras until you have five or fewer primary characters. Return the limit to five in **Toolkit → Party size**. Save in a new slot, reload it and check the roster and formation. Keep that save. Deadfire can reject extra members during loading without Reforged.

Close the game. Back up any exported profiles from `BepInEx/config/ReforgedProfiles/` for BepInEx or coexistence, or `Mods/UnityConsoleReforged/ReforgedProfiles/` for UMM alone. Then follow the row for your **current** installation.

| Current setup | Files to remove or move to your backup |
| --- | --- |
| BepInEx alone | `BepInEx/plugins/UnityConsole.Reforged.dll` and only the XML files you copied from the archive. Restore any files you replaced. |
| UMM alone | Move `Mods/UnityConsoleReforged/` out of the game. Keep its settings and profiles in your backup. |
| Both loaders | Follow [Return to a single loader](Coexistence.md#return-to-a-single-loader) to undo the bridge and restore the appropriate startup files. |

Keep the full profile directory, especially ItemCopies and BookSlots. Both contain local records for individual items. Before uninstalling or moving to a setup without those records, trim the extra spells at each extended grimoire level, return to the ordinary party size and save to a separate slot. Check the [equipment instructions](Inventory.md) first.

When changing loaders, install the new archive as a complete set and repeat the first-launch checks. Keep your backups until the game and your standard party load correctly.

**Removing files leaves saved edits in place.** To reverse a persistent change, [load the appropriate checkpoint or independent backup](Save-Recovery.md). You lose progress made after that save.

[Overview](README.md) · [Compatibility](Compatibility.md) · [Language packs](Localization.md) · [Troubleshooting](Troubleshooting.md)
