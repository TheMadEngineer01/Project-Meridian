# The Captain’s Toolkit

**Infinity Toolkit 6.0.0** · Pillars of Eternity II: Deadfire · Windows x64 Mono · The Mad Engineer

Review the crew, party and ship, manage profiles and inspect imports. Search, pin and browse pages or open the shared Infinity tools. Nine language files travel with the active host.

Reference builds include GOG 5.1.0.266636 · Steam 5.1.0.266523. Builds.json includes the exact reference hashes. Other storefronts with compatible game code may work locally. Store services, Linux, Proton, Steam Deck and other untested environments have no release qualification.

## Before installing

1. Make an independent manual save before closing the game. Exit fully before modifying any files. Back up the current mod files, loader configuration, root proxy, settings, language overrides, profiles and any recovery ledger outside the game. Keep a list of existing files and their hashes. Do not copy an entire retail installation.
2. Compare the original ZIP with the release checksum list using Get-FileHash -Algorithm SHA256. Extract it to a separate folder. **Never copy the flat download directly into the game.** Choose one loader layout. Supply the matching external loaders separately. Use x64 Mono and one startup proxy. BepInEx uses HarmonyX 2.9.0.0. Avoid UMM Assembly mode. Leave Assembly-CSharp.dll intact.
3. Choose the instructions below for your game. On upgrade, move the old Toolkit files and its pairing marker to your backup first. Keep files belonging to other mods. Preserve custom settings and merge only the new values you want. Stop if you cannot identify the previous host or a conflicting file.

## Select one installation

Use the folder containing PillarsOfEternityII.exe.

- **BepInEx** 5.4.23.6 loads UnityConsole.Reforged.dll under BepInEx/plugins. Keep all nine Languages XML files together. Back up conflicting language files individually.
- **UMM** 0.33.4 uses DoorstopProxy with its own 2.2.2.0 Harmony. The standalone DLL, Info.json and Languages belong under Mods/UnityConsoleReforged.
- **Coexistence** retains BepInEx winhttp.dll, doorstop_config.ini and .doorstop_version. Keep the UMM runtime and Deadfire Config.xml under PillarsOfEternityII_Data/Managed/UnityModManager. Back up the UMM Harmony outside the game. The BepInEx host owns gameplay and loads the bridge. The UMM DLL is status-only. The two UMM variants have the same destination and different hashes. Install the selected version only. Add unityconsole.reforged.ummbridge.enabled last.

## Restore the directory structure

**Manual method.** Open Install.tsv, filter Layout to your single choice and include all rows marked All. Torment also needs the four Standard rows. For a new Torment profile you can substitute First for Standard. In a new staging folder create the Destination folders and copy each listed File to its exact Destination including the final name. Verify the file hash in each row. Standalone setup templates require the separate steps above where supplied. SHA256SUMS.txt covers every root file except itself.

**Optional GitHub helper.** With Python 3.10 or newer and the matching Stage-Infinity.py beside the original ZIP, run the following from that directory. Replace BepInEx with UMM or Coexistence as appropriate. Use a new output folder each time.

    python Stage-Infinity.py Infinity-Toolkit-6.0.0-Deadfire.zip BepInEx Stage-Deadfire

Add --game-root followed by your quoted game folder to compare reference hashes without modifying it. This checks game identity only. The helper stages the Toolkit files. Supply the loader and merge any required setup templates separately.

Copy the selected staged tree relative to the game launch directory. Install any .enabled marker last. Review every conflict, especially edited configuration and translated XML. Keep LocalVoice.exe with the InfinityToolkit files. It uses Windows speech for optional narration. Never run an unidentified replacement.

## First launch

Press Ctrl + F7, Ctrl + F8 or both stick buttons. Check that the Captain appears once and that the active language loads. In coexistence the UMM entry reports status. Use D-pad Up or Down to browse through Infinity features. Right enters the highlighted page and Left returns. Confirm only one window appears. Test on a separate save. Stop if the loader reports duplicate providers or an unexpected game version. Local rewards and inventory tools do not change account ownership.

## Removal and recovery

Exit the game. Remove any selected pairing marker first. Compare the Install.tsv rows with your recorded staging list. Remove only files added for this layout that still match their installed hashes. Preserve edits separately. Restore the previous files, loader proxy, settings, language packs, profiles and matching backups together. Verify the original hashes and reopen the pre-edit save. Removing a mod cannot undo changes already written to a save.

## Compatibility and credits

The Captain runs under BepInEx in coexistence. The UMM companion reports status. Use the correct variant to prevent two active hosts. The Windows GOG and Steam builds in Builds.json are the reference versions. Individual account services, hardware and late-game scenarios depend on your installation. Keep the included credits, licenses and notices. Historical 5.1.0 notices identify the components adapted for this release.

## January 2027 correction

The coexistence guide and optional read-only check distinguish the BepInEx gameplay host from the UMM status companion. Keep only the selected UMM variant.

Read `Loader-Recovery.md` in the game ZIP before changing loaders. The optional matching Stage-Infinity.py can check an existing installation with --diagnose. It never installs or repairs a loader. Check the release hashes, since multiple packages carry version 6.0.0.
