# Installing Unity Console: Reforged

Choose the archive for your loader setup. Use Windows x64 BepInEx 5.4.23.6, Unity Mod Manager 0.33.4, or the coexistence setup with both. The game reference builds are Deadfire 5.1.0.266636 on GOG and 5.1.0.266523 on Steam. Check **Compatibility.md** for the live-tested combinations.

Use **one** installation archive. Copy the Reforged files and the included Languages folder together. Check that the loader entry and window title both show **2.0.0**. [Choose a package](Release-Version.md)

Close Deadfire before copying or removing files. Back up existing loader files and mods before changing your loader setup. Use **Ctrl+F8** or press both controller stick buttons together to check that Reforged opens once.

## BepInEx

1. Set up BepInEx using its Windows x64 Mono installation instructions.
2. Copy the contents of `BepInEx/plugins` from this archive into the matching folder in the game. Leave the nine files in `BepInEx/plugins/Languages` beside the Reforged DLL. Back up any conflicting language files before copying.
3. Launch the game, open Reforged, then relaunch once to check the installation.

To remove Reforged, exit the game and remove `BepInEx/plugins/UnityConsole.Reforged.dll` and only those language files you copied. Restore any files you backed up.

## Unity Mod Manager

1. Select your existing Deadfire installation in Unity Mod Manager. Choose **DoorstopProxy**.
2. Copy `Mods/UnityConsoleReforged` from this archive into the matching folder in the game.
3. Launch the game and confirm Unity Console: Reforged appears in the manager and opens in Deadfire.

To remove Reforged, exit the game and remove `Mods/UnityConsoleReforged`.

## Both loaders

Choose the **Coexistence** archive and follow its **Coexistence.md** for the steps that match your installation order. The final setup uses BepInEx's native proxy and a shared HarmonyX assembly. The Reforged bridge starts Unity Mod Manager from that setup. Copy the bridge's opt-in file last.

## Changing your setup

Close Deadfire. Back up the current mod files, profiles and loader configuration outside the game directory. Replace the Reforged files as a set, including all nine language packs. When switching loaders, remove the installed Reforged files for the outgoing configuration before copying the package for the new one. Keep the backup until you have confirmed the game opens a single Reforged window.

## Migrating from the original Unity Console

1. Back up your saves, settings and mod files outside the game and any synced folders.
2. Follow Unity Console’s removal instructions. Check for an IPA-modified game assembly, console plugins and IronPython scripts. Restore the unmodified game files from a clean backup or use your store client’s file verification feature.
3. Confirm that Deadfire starts cleanly. Install your chosen loader and one Reforged package. Reforged keeps its own settings. Use a copied save for your first session.

## Before removing Reforged

Finish any Ranger retraining. If you expanded the party, use the native party manager to bench extras until there are five or fewer primary characters. Make a separate save, reload it and check the roster before removing Reforged. Keep a backup with a standard party and formations. Without the expansion code, Deadfire can reject extra members during load. Recover from your independent backup if necessary. Back up custom profiles before removing the mod directory.

## Protecting an existing playthrough

Keep an independent native save from before persistent edits. Use **Preview** to review the action and its recovery option, then use **Cancel**, **Undo**, or the named checkpoint when appropriate. Removing Reforged files leaves changes already written to your saves. Reverting those changes requires loading the backup save or checkpoint. See the [user guide](User-Guide.md) for the recovery controls and the order in which to use them.
