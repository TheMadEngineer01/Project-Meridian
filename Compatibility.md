# Compatibility and known limits

Unity Console: Reforged 2.0.0 runs in the **Windows x64 Mono** edition of Pillars of Eternity II: Deadfire. The table records where Deadfire loaded **one** active Reforged host and returned input to the game after the overlay closed.

| Loader setup | GOG 5.1.0.266636 | Steam 5.1.0.266523 |
| --- | --- | --- |
| BepInEx 5.4.23.6 | Tested | Tested |
| Unity Mod Manager 0.33.4 with DoorstopProxy | Tested | Tested |
| Both, BepInEx installed first | Tested | Tested |
| Both, UMM installed first | Tested | Tested |

With both loaders, follow [the instructions for your installation order](Coexistence.md). BepInEx starts the host and UMM delegates to it. Other operating systems, modified game assemblies, other game or loader versions and arbitrary combinations of mods remain unverified.

## Controls and combat

- **Real-time with pause and turn-based play** were exercised in selected encounters. Tests used simulated controller and keyboard input and synthetic pointer events. Individual physical devices, Steam Input profiles and remapping utilities remain unverified.
- **Spell selection.** During a turn or input change, the spell menu waits for a selected caster. On both storefronts with both loaders, a simulated gamepad reached native targeting for Mind Wave after a controlled Focus refill. The test canceled before committing a target. This checks targeting and cancellation. It leaves spell damage and other spell menus unverified.
- **Health.** Injury and temporary bonuses can change the maximum. Reforged shows surplus HP and preserves it during healing. [Automatic party healing](User-Guide.md#automatic-party-healing) can continue in eligible unpaused combat after you close the overlay. Disable it explicitly to stop it in the current session.
- **Timers and rules.** Recovery and cooldown factors apply to eligible new real-time timers. Charges, resources and turn rules can govern other actions. Suppressing routine arrival saves leaves required scripted saves in place.

## Party size and saves

**Expansion is experimental.** Keep a separate manual save with five or fewer primary characters. Reforged can manage up to 14 primaries plus separately linked Ranger animals. Tests included 14 primaries with Ishiza and expanded-party save and reload in both combat modes. A new session can require raising the limit again. Avoid combining mods that change party size.

Deadfire displays up to five portraits on a save card. At 1152 × 648, Party Management can extend beyond the screen even when all portraits fit. Enlarge the game window if the confirmation buttons are out of reach. Narrow paths, scripted scenes, custom formations and long campaigns can expose other limits.

Before removing Reforged, [finish Ranger retraining and reduce the party](Save-Recovery.md#returning-to-a-standard-party). Save to a new slot and verify that it reloads. A checkpoint may be unavailable during combat, transitions or restricted game modes. Removing the mod leaves saved edits in place.

## Companion dialogue

Both options start off under [Toolkit → Banter & dialogue](User-Guide.md#banter-and-dialogue).

- **Banter Booster** raises the chance of an eligible ambient exchange. All 12 initial routes in the banter selector have destinations in both builds. Timing, party membership, relationships, earlier conversations and story conditions still matter. A successful roll can produce silence.
- **All Companion Comments** supports 100 groups in 65 conversations, with 531 possible comments. Each line still needs an eligible speaker. Supported groups return to the original destination. Competing choices by the same speaker, scripted branches and groups that no longer match the expected structure keep the game’s selection rules.

File checks found text for all 531 candidates in all ten installed game languages. Those checks establish the presence of text. They cannot predict speech, subtitle timing or every path through a campaign. Avoid competing dialogue or banter changes. Reforged’s [nine interface packs](Localization.md) cover a separate set of strings.

## Items, travel and ships

| Area | What to expect |
| --- | --- |
| Items | Source hints cover 38 item definitions. Availability depends on progress, location, inventory and edition. Enchantment changes require compatible effects and matching native identities. |
| Travel | The catalogue lists 338 eligible routes to 150 destinations, 81 with multiple routes. Two Bathhouse entrances produced distinct arrivals in play. Other entries have varying coverage. A story introduction can move the party after arrival. The Vailian Trading Company upper landing stays unavailable. |
| Ship combat | Selected boarding, recovery and Undo scenarios completed. Ship encounters also produced diagnostic exceptions, including in runs without Reforged. One turn-based shutdown exception remains unexplained. See [what the tests covered](Verification.md#boarding-and-shutdown). |

## Platform and display limits

Tests used local saves. Steam checks ran with the client closed. Online Steam, cloud synchronization and live storefront achievement delivery remain unverified. The game can display local award notifications while offline. [Achievement controls](User-Guide.md#globals-console-and-achievements) change local behavior and cannot guarantee or revoke a platform award.

Screen size and fonts affect the overlay. Frame times vary with scene, hardware, background activity and mod load. See [the measured conditions](Verification.md#frame-times) before comparing results.

[Installation](Installation.md) · [Player guide](User-Guide.md) · [Troubleshooting](Troubleshooting.md) · [Home](README.md)
