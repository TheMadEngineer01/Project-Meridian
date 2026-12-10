# Installing Unity Console: Reforged

Choose the archive for your loader setup. Use Windows x64 BepInEx 5.4.23.6, Unity Mod Manager 0.33.4, or the coexistence setup with both. The game reference builds are Deadfire 5.1.0.266636 on GOG and 5.1.0.266523 on Steam. Check **Compatibility.md** for the live-tested combinations.

Download the **v1.0.0** distribution. The loader displays **0.1.0** for the qualified internal runtime included in it. That is the expected version after installation. [Release version notes](Release-Version.md)

Close Deadfire before copying or removing files. Back up existing loader files and mods before changing your loader setup. Use **Ctrl+F8** or press both controller stick buttons together to check that Reforged opens once.

## BepInEx

1. Set up BepInEx using its Windows x64 Mono installation instructions.
2. Copy `BepInEx/plugins/UnityConsole.Reforged.dll` from this archive to the matching folder in the game.
3. Launch the game, open Reforged, then relaunch once to check the installation.

To remove Reforged, exit the game and remove `BepInEx/plugins/UnityConsole.Reforged.dll`.

## Unity Mod Manager

1. Select your existing Deadfire installation in Unity Mod Manager. Choose **DoorstopProxy**.
2. Copy `Mods/UnityConsoleReforged` from this archive into the matching folder in the game.
3. Launch the game and confirm Unity Console: Reforged appears in the manager and opens in Deadfire.

To remove Reforged, exit the game and remove `Mods/UnityConsoleReforged`.

## Both loaders

Choose the **Coexistence** archive and follow its **Coexistence.md** for the migration that matches your installation order. The final setup uses BepInEx's native proxy and a shared HarmonyX assembly. The Reforged bridge starts Unity Mod Manager from that setup. Copy the bridge's opt-in file last.

For an update, exit Deadfire and replace the Reforged files from the same package family. If changing families, remove the previous Reforged payload using its uninstall instructions before following the new setup. Keep your prior loader backup for rollback.

## Migrating from the original Unity Console

1. Close the game and back up your saves, settings, the old mod files, and the files its installer changed. Store the backup outside the game and any synced folders.
2. Follow the original version's uninstall or rollback instructions. Historical Unity Console installations can include an IPA-modified game assembly, a console plugin, IronPython files, and separate configuration. Establish a clean game launch before adding Reforged. If the game still has patched files and you lack a clean backup, use your store client's normal repair or verification option after making a backup. Test a clean launch before reinstalling other mods.
3. Choose one Reforged package and set up the matching loader. Keep legacy Unity Console plugins and IronPython scripts out of the active setup. Reforged starts with its own settings. Use a copied save for your first session.

## Protecting an existing playthrough

Keep an independent native save from before persistent edits. Use **Preview** to review the action and its recovery option, then use **Cancel**, **Undo**, or the named checkpoint when appropriate. Removing Reforged files leaves changes already written to your saves. Reverting those changes requires loading the earlier save or checkpoint. See the [user guide](User-Guide.md) for the recovery controls and the order in which to use them.
