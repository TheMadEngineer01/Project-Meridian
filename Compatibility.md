# Compatibility and known limits

Unity Console: Reforged 5.1.0 targets **Windows x64 Mono** installations of Pillars of Eternity II: Deadfire. Use the same download for GOG **5.1.0.266636** and Steam **5.1.0.266523**.

| Package | Loader prerequisites | Active overlay |
| --- | --- | --- |
| BepInEx | BepInEx 5.4.23.6 for Windows x64 Mono | BepInEx |
| UMM | Unity Mod Manager 0.33.4 with DoorstopProxy | UMM |
| Coexistence | Both of the above, with [one startup path](Coexistence.md) | BepInEx, with UMM delegating |

Use only one installation package. Other platforms, modified game assemblies, other loader versions and arbitrary mod combinations remain unverified. Do not stack startup proxies or duplicate files. Install the loaders yourself. See [verification scope](Verification.md) before mixing mods that affect input, shopping, party size, camera settings or sessions.

## Controls and combat

- The default toggle is **Ctrl+F8** or both stick buttons together. Testing included automated interface calls and simulated input. Physical devices, Steam Input profiles, third-party remappers and complete gamepad traversal remain unverified.
- The display distinguishes surplus health from a character’s maximum. [Automatic party healing](User-Guide.md#automatic-party-healing) can continue in eligible, unpaused gameplay after closing the overlay. Turn it off explicitly or change the player session to stop it.
- Local timer controls affect eligible new real-time actions. Ability charges have a separate conservation switch. Action costs and turn-based rules still apply. Direct damage protection leaves some scripted events, injuries and area effects intact. No control guarantees the survival of a story character.

## What needs extra care

- **Checkpoints.** Keep an independent manual save. Trial of Iron, combat and transitions can block recovery. Restoring a checkpoint discards everything you did after that save. Check identity before confirming.
- **Loot and trade.** Keep cleanup off if you want ordinary buyback. Merged stacks, ambiguous sales, forced exits and scripted drops may be skipped. Large inventories and unique-item trading have limited coverage. No feature promises to recover an unavailable drop.
- **Story and equipment.** Most quest items remain view-only. See the [limited recovery list](Inventory.md) before adding a key or artifact. Some scripted and unique items are inspectable only. A missing source does not establish cut content. Companion recovery uses an intact checkpoint. It cannot undo every narrative consequence separately. Binding, retraining and dialogue changes need particular care.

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
| Items | The source guide includes 38 curated definitions. A searchable definition may have no known acquisition route. Availability depends on progress, location, inventory and edition. Enchantment changes require compatible effects and matching native identities. |
| Travel | The catalogue lists 338 eligible routes to 150 destinations, 81 with multiple routes. The two tested Bathhouse entrances have distinct arrivals. Other entries have varying coverage. A story introduction can move the party after arrival. The Vailian Trading Company upper landing stays unavailable. |
| Ship combat | Boarding, recovery and Undo have limited scenario coverage. Ship encounters also produced diagnostic exceptions, including in runs without Reforged. One turn-based shutdown exception remains unexplained. See [what the tests covered](Verification.md#boarding-and-shutdown). |

## Platform and display limits

Tests used local saves. Steam checks ran with the client closed. Online Steam, cloud synchronization and live storefront achievement delivery remain unverified. The game can display local award notifications while offline. [Achievement controls](User-Guide.md#globals-console-and-achievements) change local behavior and cannot guarantee or revoke a platform award.

Screen size and fonts affect the overlay. Frame times vary with scene, hardware, background activity and mod load. See [the measured conditions](Verification.md#frame-times) before comparing results.

[Installation](Installation.md) · [Player guide](User-Guide.md) · [Troubleshooting](Troubleshooting.md) · [Home](README.md)
