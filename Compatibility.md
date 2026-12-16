# Compatibility and limitations

Unity Console: Reforged 2.0.0 was tested on the Windows x64 Mono edition of Pillars of Eternity II: Deadfire with **GOG 5.1.0.266636** and **Steam 5.1.0.266523**.

Both game builds loaded one Reforged host in each of these configurations.

- BepInEx 5.4.23.6 alone.
- Unity Mod Manager 0.33.4 alone, installed with **DoorstopProxy**.
- Both loaders together, with either installed first. Follow the [coexistence instructions](Coexistence.md) so BepInEx starts Reforged and Unity Mod Manager delegates to it.

The checks covered opening and closing the overlay, navigating the Toolkit and returning input to Deadfire. Gameplay tests covered selected scenarios across these configurations. Other operating systems, game builds, loader versions, modified game assemblies and arbitrary mod combinations remain untested.

## Before using an existing save

Keep a separate manual save and back up your settings. Game changes can persist after you remove the mod. Review the target and recovery method before applying a change. Loading a checkpoint discards later progress.

## Party, health and combat

- **Expanded parties are experimental.** Tests covered combat with 14 primary characters plus Ishiza. The expanded roster survived saving and reloading in both real-time with pause and turn-based modes. A new session can require you to raise the limit again. Keep a backup with five or fewer primaries and [reduce the party before removing Reforged](User-Guide.md#party-size). Crowded walkways, scripted positioning, custom formations and long playthroughs can expose other limits. Avoid combining party-size mods.
- **Party screen size.** Deadfire shows up to five portraits on a save card. At 1152 × 648, its Party Management window can extend beyond the screen even when all 14 portraits fit. Enlarge the game window if you cannot see the confirmation buttons.
- **Health.** Reforged displays the current maximum and any HP above it. Healing preserves a surplus. Deadfire can change the maximum when injuries or temporary bonuses change. The [health examples](User-Guide.md#character-and-equipment) explain these values and how to stop automatic healing.
- **Turn-based input.** During a turn or device change, the spell submenu waits for a selected caster. On both game builds, simulated controller input selected and canceled Mind Wave without spending Focus, then advanced a turn. Keyboard input advanced the next turn. Physical controller models, Steam Input profiles and remapping tools were outside these checks.

## Companion dialogue

**Banter Booster** increases the chance of an eligible ambient exchange. All 12 initial routes in the game's banter selector have destinations in both builds. The game still controls timing and checks party membership, relationships, prior conversations and story progress.

**All Companion Comments** supports 100 groups across 65 conversations, with 531 possible comments. The game checks each speaker and line. The option preserves the original destination after each supported group. Groups that no longer match the expected structure retain the game's selection rules.

Offline checks found text for all 531 comments in each of the ten installed game languages. These checks cover the conversation files and text tables. Actual speech, subtitle timing and the route taken depend on your game. Avoid overlapping changes to companion dialogue or banter scheduling.

## Other limits

- **Item and upgrade coverage is partial.** The source list describes 38 definitions. Item availability still depends on story progress, location, inventory and edition. Upgrade actions require matching native identities and compatible effects. Unsupported changes stay unavailable.
- **Rules have boundaries.** Recovery and cooldown factors affect eligible new real-time timers. Some skills use charges, resources or round rules. Suppressing routine arrival saves does not affect required scripted saves. Keep backups and use manual saves. Checkpoint operations may be unavailable during combat, transitions and restricted game modes.
- **Travel follows the story.** A native introduction can move the party after arrival. The Vailian Trading Company upper landing remains excluded. Read the [travel and recovery notes](User-Guide.md#ships-and-travel).
- **Language and display.** Nine interface packs cover the Toolkit and selected existing controls. Some messages use English. Game content follows Deadfire’s language. Fonts affect which characters appear, and screen size limits scaling.
- **Storefront services.** Testing uses local saves and the installed Steam executable with the client closed. Online play, synchronization, and platform achievement delivery remain unverified. The game may show local award notifications while offline. Local achievement settings do not guarantee a storefront award.

Rebuilding with each reference set verifies compilation. Gameplay coverage is representative. A successful launch does not establish every encounter, quest route, equipment combination or save migration. Performance depends on the scene, resolution, mod set and party size.
