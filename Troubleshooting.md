# Troubleshooting Unity Console: Reforged 5.1.0

Start at the main menu with **Ctrl+F8**. If startup fails or an expected feature is unavailable, keep your main save closed. Copy the latest logs before relaunching. A restart can replace them.

## Check the latest launch

Look under the game folder containing `PillarsOfEternityII.exe`. Use the log for your loader.

| Log | Location |
| --- | --- |
| BepInEx | `BepInEx/LogOutput.log` |
| Unity Mod Manager (UMM) | `PillarsOfEternityII_Data/Managed/UnityModManager/Log.txt` |

Search for the following text in the current launch. The activation identifier after a message changes each time the host starts.

| Installation | What confirms startup |
| --- | --- |
| BepInEx alone | The BepInEx log contains `REFORGED_HOST_READY loader=BepInEx`. |
| UMM alone | The UMM log contains `REFORGED_HOST_READY loader=Umm`. |
| Both loaders | The BepInEx log contains `REFORGED_HOST_READY loader=BepInEx` and `REFORGED_UMM_BRIDGE_READY proxy=BepInEx harmony_instances=1`. The active UMM entry reports `REFORGED_UMM_DELEGATED host=BepInEx` with the same host identifier. |

A fresh launch should have one active host. `REFORGED_HOST_ADMITTED` appears before the window is ready. Wait for the main menu and look for `REFORGED_HOST_READY`. `REFORGED_HOST_STOPPED` during normal shutdown is expected.

## Deadfire fails to start or the overlay is missing

- **No current loader log.** Check that you launched the copy of Deadfire you modified. Confirm the loader installation and logging settings. Verify the [archive layout](Installation.md) for an extra folder such as `Mods/Mods/`. With UMM alone, check **DoorstopProxy** and enable the Reforged entry.
- **`Reforged host refused:` or `Reforged UMM host refused:`.** Read the reason immediately after the message. Compare the executable’s product version, the loader and the game edition with [compatibility](Compatibility.md). For `The Deadfire game assembly differs from the pinned product build.`, back up your mods and settings and restore the original game files for that storefront. Follow the [migration steps](Installation.md#migrating-from-the-original-unity-console) if you used the original console.
- **`REFORGED_UMM_PRODUCT_DUPLICATE` or multiple windows.** Close the game. Check for extra copies in plugin folders, including backup folders left under a loader. Move backups outside the game and install one complete archive. If you need both loaders, use the [coexistence package](Coexistence.md).
- **The game still fails before the menu.** Restore your known working loader and mod backup with Deadfire closed. Once the menu opens again, compare that layout with the [installation guide](Installation.md) before reintroducing Reforged. Keep a standard party save available throughout.

## Reforged opens but UMM does not start

In coexistence the BepInEx host can open even if UMM never starts. Check both logs and the [shared setup](Coexistence.md#shared-setup).

| What you see | What to check with the game closed |
| --- | --- |
| No bridge message | Confirm `UnityConsole.Reforged.UmmBridge.dll` is in `BepInEx/plugins/`. Without `BepInEx/config/unityconsole.reforged.ummbridge.enabled` the bridge stays inactive. |
| `The explicit UMM bridge opt-in file is invalid.` | Restore the supplied marker file. Its content is the lowercase word `enabled`. Check for a hidden extra `.txt` extension. |
| `Reforged UMM bridge refused:` | Read the rest of the line. Verify BepInEx’s root startup files, one shared `BepInEx/core/0Harmony.dll` and the three UMM `Config.xml` fields. Check for a second UMM startup or a manager-local `0Harmony.dll` after a loader reinstall. |
| `The loader file differs from the pinned build:` | Check the filename in the message. Restore the matching game or loader file from its original distribution. Keep the game and both loaders within the documented versions. |
| `The coexistence package requires the matching BepInEx bridge and host.` | Restore the full coexistence package. The UMM files in the two archives have the same filename but different jobs. |
| `REFORGED_UMM_STATUS_OFF` | The UMM status entry has been turned off. BepInEx still owns the overlay. Follow [rollback instructions](Coexistence.md#return-to-a-single-loader) to remove the bridge. |

## Input, window size and language

- **The shortcut appears unresponsive.** Close the manager window, focus Deadfire and wait for loading to finish. Hold Ctrl, tap F8, then release both keys. For the controller shortcut, press both stick buttons together and release them. Try the keyboard to isolate a controller mapping issue. Physical devices and Steam Input profiles were outside the simulated input tests.
- **Input after closing.** Release the keys or buttons before issuing the next game command. In a turn-based battle, wait for one caster to be selected before opening a spell submenu. If the log contains `Reforged input released after`, keep the full line and the preceding error for your report.
- **Controls are off-screen.** Enlarge the game window. Drag the Reforged title bar or use **Move Window**. Adjust the interface size under **Toolkit**. Deadfire’s own Party Management screen can extend beyond a small window even when all portraits fit.
- **Text falls back to English.** Check the selected language and [XML file placement](Localization.md). Restore all nine files beside the active host in its `Languages/` folder and restart. Some controls use English and game text follows Deadfire’s language.

## Protect a save when a feature is unavailable

- **`Reforged party expansion unavailable.`** Use a backup with five or fewer primary characters until the problem is resolved. Deadfire’s save card shows at most five portraits. Confirm the actual roster in Party Management before saving.
- **UMM will not disable Reforged.** With UMM alone, wait for loading or a transition to finish. Bench extra companions and complete Ranger retraining or restore its checkpoint. Follow [safe removal](Installation.md#changing-or-removing-reforged).
- **`Reforged ship capacity is unavailable:` or `Reforged gameplay overrides unavailable.`** A window can still open after a feature fails to start. Preserve the warning and its reason. Avoid relying on that feature until you have restored the supported setup.
- **An edit persisted after removal.** Follow [save recovery](Save-Recovery.md) to load a backup or checkpoint. Keep a copy of your current save before reverting. Loading an earlier save discards later progress.

## What to include in a report

Give the storefront and game product version, chosen archive, loader versions, installation order if using both, other relevant mods, and the shortest steps that reproduce the issue. Include the expected and observed results, whether the problem occurs at the main menu or in a save, combat mode, and input device where relevant.

Share only the relevant log lines around the **first** error and any startup messages above. Remove personal paths, account names, identifiers and other private details from excerpts and screenshots. Keep full logs, profiles and saves private.

[Overview](README.md) · [User guide](User-Guide.md) · [Compatibility](Compatibility.md)

## A shield or unique item is missing

Open [the inventory walkthrough](Inventory.md), clear the category filter, wait for indexing and try the internal identifier. **Shields** is a separate filter. If the item is visible but unavailable, read the restriction and confirm that you own and have enabled the required content. Leave story items and uncertain templates alone. If a checkpoint fails, check the native Save button and available space before trying again.

## The menu key has changed

Follow [menu recovery](Window-and-Keys.md) with the game closed. Back up your settings first. Change only Reforged’s binding when it conflicts with another mod.
