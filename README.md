# Unity Console: Reforged — The Captain’s Toolkit 6.0.0

**The Mad Engineer** · Windows x64 Mono · [Download 6.0.0 Revision 1](https://github.com/TheMadEngineer01/Project-Meridian/releases/tag/v6.0.0-r1)

**Revision 1** · [Release notes](Infinity/6.0.0-r1/Release.md) · [Changes](Infinity/6.0.0-r1/CHANGELOG.md)

Open the Toolkit from the main menu or the Escape menu, including the controller equivalent. The launcher stays hidden during ordinary gameplay and tactical pause. Close the Toolkit to return input to the game.

Choose your game and one loader layout. Each game has its own download. **Keep the original ZIP outside your game folder.** The files at the root of the archive are alternatives. Use the installation guide to select the right files.

| Game and download | Guide | BepInEx / UMM | Open the Toolkit |
|---|---|---|---|
| [Pillars of Eternity II: Deadfire](https://github.com/TheMadEngineer01/Project-Meridian/releases/download/v6.0.0-r1/Infinity-Toolkit-6.0.0-Deadfire.zip) | [Setup](https://github.com/TheMadEngineer01/Project-Meridian/blob/v6.0.0-r1/Infinity/6.0.0-r1/Guides/Deadfire.md) | 5.4.23.6 / 0.33.4 | Ctrl + F7 · Ctrl + F8 · both stick buttons |

### The Captain’s Toolkit

Review the crew, party and ship, manage profiles and inspect imports. Search, pin and browse pages or open the shared Infinity tools. Nine language files travel with the active host.

The Captain runs under BepInEx in coexistence. The UMM companion reports status. Use the correct variant to prevent two active hosts.

## Install or upgrade

1. Make a separate save, exit the game and back up existing mod files, settings, profiles and loader configuration.
2. Download the game's ZIP and [SHA256SUMS.txt](https://github.com/TheMadEngineer01/Project-Meridian/releases/download/v6.0.0-r1/SHA256SUMS.txt). Compare the ZIP with its entry using Get-FileHash -Algorithm SHA256 in PowerShell.
3. Read START-HERE.md. Supply the listed external loaders separately. Choose BepInEx, Unity Mod Manager (UMM) or Coexistence. Keep one active host and one Harmony provider.
4. Use Install.tsv for manual placement or use the [optional offline staging helper](https://github.com/TheMadEngineer01/Project-Meridian/releases/download/v6.0.0-r1/Stage-Infinity.py) with Python 3.10 or newer. For Pillars of Eternity II: Deadfire, a fresh BepInEx stage uses the following command.

    python Stage-Infinity.py Infinity-Toolkit-6.0.0-Deadfire.zip BepInEx NewStage

The helper creates a new folder. Apply the guide’s setup steps separately, preserve personal settings and add any pairing marker last. Confirm that one Toolkit opens before loading a save. For rollback, remove the marker first and restore the prior files, settings and pre-edit save together.

## Shared controls

Use Ctrl + F7 for Infinity. Press Down to reach Infinity features, Right to enter the selected page and Left to return. Use Ctrl + Shift + Home for recovery. The narration controls use Windows voices. Support for store services depends on the running game and account.

## Source and notices

- [Pillars of Eternity II: Deadfire · corresponding source](https://github.com/TheMadEngineer01/Project-Meridian/releases/download/v6.0.0-r1/Infinity-Toolkit-6.0.0-Deadfire-Source.zip)

Use the named distribution ZIP for installation. GitHub’s automatic source snapshots contain repository files. Each title retains its own license, third-party notices and credits.

## Earlier versions

The original 6.0.0 material is under [Infinity/6.0.0](https://github.com/TheMadEngineer01/Project-Meridian/tree/v6.0.0/Infinity/6.0.0). The original project tree documents the [5.1.0 release](https://github.com/TheMadEngineer01/Project-Meridian/tree/v5.1.0).
