# Captain’s tools

## Search

The sidebar filter finds pinned and unpinned tool pages. Turn off the favorites filter to see every match. Use **Captain’s tools → Search the Toolkit** for a wider search. Type a page name, game name or ID, then select **Search**. Leave the box empty for a directory of pages. Two or more characters also search loaded game data. Wait until the count settles before checking the last page.

- Try **stealth speed** to focus the stealth pace rule, **grimoire** to inspect equipment or **heal crew** for the crew controls. Selecting a result opens a page without applying a change. Normal availability checks still apply.
- Check the category and ID when names repeat. A character’s active effect opens **Inspect effects** on that member and instance. An effect marked **Catalogue** is reference information. A spell or ability lookup still depends on the selected character’s eligibility.
- A **Loaded** merchant opens that specific store’s stock snapshot. The number after the merchant name identifies the loaded shop. A **Catalogue** result describes a merchant without loading another area or generating stock.

**Character breakdown** shows base and effective values. Select a row for the native breakdown. It may leave some differences unexplained. Base values and temporary bonuses have different lifetimes.

## Watcher portrait and voice

In a quiet local area, select **Watcher portrait and voice → Refresh targets**. Search by portrait filename, voice label or voice ID. The list includes player portraits and voices Deadfire recognizes, including compatible installed packs. Voice eligibility follows the Watcher’s gender and game conditions. Confirm a selection to create a checkpoint before changing the Watcher. Use **Story → Restore checkpoint** for recovery or load the earlier save. Keep the same portrait and voice packs installed when loading the changed save.

## Named loadouts

1. Outside combat and shops, select the living character who owns the outfit. Export it under a new name of up to 32 letters, numbers, spaces, underscores or hyphens.
2. Keep the matching `Outfit-<name>.loadout` file in `ReforgedProfiles`. It records IDs and slots, including accessible weapon sets and quick slots. The file contains no copy of the equipment.
3. For a changed slot, put the **original item** in the stash. An identical-looking copy has a different identity. A used-up stack, a different count, or an item on another character may prevent the entire operation.
4. Enter the saved name, import and compare. Check each proposed move. The Toolkit asks Deadfire for a separate recovery save before moving equipment. Stop if recovery is incomplete and load that checkpoint.

Locked, summoned, linked, soulbound, quest, scripted and two-handed replacements have additional exclusions. Pet slots stay untouched. Reforged moves eligible owned gear with its upgrades. It does not manufacture missing equipment or change bindings.

## Session rules

Select a row to preview its next value. Confirm to apply or cancel to leave the current value alone. The ↺ row returns a single changed rule to its native value. If the next selection is already the native value, use that selection. **Reset session rules** restores the settings on this page. Review the separate saved profile in **Toolkit** if a factor still applies. Close shops before changing prices.

| Control | Scope |
| --- | --- |
| Walk, run and stealth | Selected pace in exploration. Sneaking replaces the other local pace factors. A saved profile multiplier can also apply. |
| Block hostile damage | Direct hostile combat damage to controllable party members. Injuries, scripted deaths and damage without an identified attacker can still occur. |
| Untargetable | Hostile AI target checks. Existing attacks and area effects can still resolve. |
| Damage, attack rolls and bonuses | Party and hostile combatants are evaluated separately. Attack rolls are bounded to 1–100. Native hit rules and dialogue checks remain separate. |
| Attack speed, reload and casting time | Real-time timing. A lower time means a shorter wait. Profile cooldown and recovery controls are separate. A zero cooldown does not replenish charges. |
| Enemy maximum health | Ordinary hostile combatants in local combat. Protected enemies, party members and speaking actors are excluded. Current and maximum health scale together. Reset keeps the remaining percentage. Damage and deaths persist. |
| Party and enemy attack outcomes | Choose the base hit category against the opposing side. This takes precedence over the adjusted roll for covered attacks. Immunities, graze rules and later conversions still apply. |
| Level thresholds | Adjusts the XP required for active party members to qualify for advancement. The effect tapers to the native level cap. Read the next threshold on this page. XP, crew progression and earned levels remain unchanged. |
| Keep ability charges | Stops spending eligible per-rest, per-encounter and charged uses. Start with an available use. Spells, class resources, Empower, ordinary items and action costs are separate. |
| Keep ship food and drink | Two independent settings. Requires a full ration in the queue at sea. The ration’s morale effect still applies. Short supplies, ship combat and Trial of Iron follow the game. |
| Vendor buy and sell rates | Vendor buy affects what you receive. Vendor sell affects what you pay, subject to the native price floor. Full-value items can ignore a rate. Check the final amount in the trade screen. |
| Inn room price | Changes future quotes. Close the shop before changing the rate. Free rooms stay free. |
| Summon duration | Applies to eligible newly cast, timed, non-loot summons joining the party or team in real-time play. Reset affects future casts. Existing durations can persist. |
| Keep ordinary consumables | Conserves eligible ordinary single-use quick-slot potions, scrolls and explosives for active primary characters. Turn restrictions and cooldowns remain. |
| Restore achievement eligibility | Off at startup. Until disabled, reset or game exit, eligible tracker checks may ignore the local reporting block and positive Expert, Trial of Iron or Path of the Damned requirements. This can affect other saves loaded in that run. Remaining objectives and recorded history still apply. |
| Block Deadfire analytics | A saved preference. Restart for the startup checks. Turning it off restores the game’s own behavior. It does not change the network configuration of Steam or GOG. |

Most session rules expire when the player session changes. A persistent in-game consequence such as a death, purchase or change in supplies can remain in the save after the rule expires.

## Achievements

Search by localized title, description or platform ID. Selecting a result opens a review. **Request this award** requires the exact case-sensitive ID and an enabled tracker. The action can be irreversible. The local request does not confirm delivery. Check the platform account. A save backup cannot reverse a platform award.

## Combat and map

**Preview hostile targets** lists eligible combatants in the current encounter. Allies, neutral actors, speakers and protected or scripted actors are filtered. The list is rechecked on confirmation. The game processes deaths and their consequences. Combat prevents creation of a recovery save, so make one before the fight. If a result is partial, check survivors before any further action.

**Preview local map reveal** routes to the map preview for the current local scene. It excludes the world and sea charts. Review travel separately, including the arrival point and any time-sensitive story effects.

## Fleet provisions

Select **Fleet provisions** to compare your ships, inspect daily consumption and remaining whole days, and move an existing food or drink stack to the front of its queue. Check the active ship marked ◆. A ration change can affect morale. Ordinary repairs, healing, supply limits and injuries are on **Ship**.

**One automatic restock** arms one refill of ammunition, medicine and repair supplies when any falls below half at sea. A ship or session change cancels it. Check the quantities before saving. **Keep ship stores stocked** repeats this check until disabled or the ship or session changes. The two settings replace one another. Added stock can be saved. Neither orders food or drink. For ration conservation use **Session rules**.

## Merchants and buyback

Leave removal off to keep ordinary buyback behavior. **Keep uniques** starts on. Turning it off can permanently remove unique gear if cleanup is enabled. Keep an earlier save. Cleanup is limited to attributable new sales confirmed by the balance change and the exact item identity. Mixed transactions, merged stacks, quest items and scripted or soulbound goods are protected. It never purges old stock.

Open **Captain’s tools → Merchants and buyback**. Enter an item, merchant, location, definition ID or instance ID. Choose **Refresh merchant stock** to scan all loaded stores, or **Recent sold items** to compare the last 512 tracked sale lines with current stock. Search for **↩** to see exact matches only.

The arrow requires the same store, item instance, definition and quantity. An identical replacement after restocking gets no arrow. When the game provides a quote, the two numbers give the purchase price and your available copper. Make purchases through the merchant’s own trade screen. Deadfire determines the final price and whether the transaction can proceed.

**Merchant unavailable** means the original shop is no longer loaded. **No current match** can mean a purchase, a changed stack or a restock. **Removed by cleanup** means that copy cannot be bought back. Leave cleanup off to keep normal buyback. Only confirmed direct sales with an intact item and matched payment enter the list. Mixed trades and merged stacks may be absent. Refresh after trading or restocking. History belongs to the current player session and clears when session rules reset.

## Waypoints

Use **Captain’s tools → Waypoints** in a quiet local area. Mark the Watcher’s position to keep up to eight points on this visit. Leaving or reloading the area clears the list. To remove a point, select **Forget waypoint** and confirm.

To preview a destination under the pointer, move the Toolkit aside first. Start the four-second preview and hover over open ground outside the window. No click is needed. Selecting a saved point also opens a preview. Check the map, position and party count before confirming. Cancel leaves everyone in place.

The whole active party must be idle. Each member needs room to keep their position in the formation, visible ground and a complete route clear of exits. On uneven ground, bring the party together and try a different spot. World and sea maps, combat, conversations and Trial of Iron block this action. Moving can trigger events or skip events along the way. Keep an independent save.

The Toolkit verifies a checkpoint and checks the formation again before moving. If movement is interrupted, **Travel → Restore checkpoint** returns to the pre-move save. Use the game’s Load menu after a session change. Do not continue a partial transfer.

[Contents](README.md) · [Compatibility](Compatibility.md) · [Recovery](Save-Recovery.md)

## Field actions and camera

Open Reforged with **Ctrl+F8** by default, then choose **Captain’s tools → Field actions and camera**. The field switches and measurements last for the current player session. Closing Reforged leaves them active. A new player session clears them.

### Give one nearby order

1. Outside combat, select **one idle character**. Use the mouse in an unpaused local area. Finish conversations, targeting and other orders first. These actions are unavailable on the world map, at sea and in Trial of Iron.
2. Choose an action below. Reforged looks for the nearest eligible object within four metres on the same level. It must already be detected, visible and in sight.
3. Review the order and distance. Cancel to leave the game unchanged. **Confirm change** makes a recovery save, closes Reforged and requests one normal interaction. Keep the same character selected. If a safety check fails, move closer or finish any pending action and try again. An order can still fail in game.

| Action | What it does |
|---|---|
| Disarm nearest eligible trap | Looks for a visible, standalone trap within the character’s assisted Mechanics skill. Hidden traps and traps attached to other objects are excluded. |
| Pick nearest unowned lock · 0 picks | Requests a lock the character can pick without spending lockpicks. Excludes owned, trapped, sealed and key-required locks, plus locks for which the party has a key. |
| Inspect unwatched private container | Requires stealth and a clear witness check. Opens a private container for inspection. You decide whether to take anything. Witnesses can move and the game still applies theft consequences. |

Keep an independent save. Normal movement and scripted events can follow a confirmed order. To undo an outcome, choose **Restore checkpoint** while the reference is available, or load the **Before field action** save from the game. Reloading discards later progress.

**Route around known traps** asks the party to prefer safer paths. It cannot detect traps or guarantee a safe path. Turn it off to release the routing changes. **Block container clicks** cycles through **Off**, **Witness risk** and **All owned**. This guard covers ordinary local container clicks. It cannot prevent theft through other interfaces or stop a witness arriving after you open a container.

### Adjust the camera

Click **Pan smoothing** or **Zoom smoothing** to cycle through Native, 70, 130 and 200 ms. Higher values ease changes more gradually. Select **Native** separately for each control to return to the game’s settings. Smoothing applies to manual camera control. It leaves zoom limits and scripted movement alone. For a comparison, open **Exploration and camera → Measure camera motion for 10 seconds**, close Reforged and repeat the same pan or zoom. Compare the frame intervals as well as the motion. An intentional change of direction can register as a reversal.

### Check dialogue timing

Turn on **Measure dialogue delay**, close Reforged and play a conversation. Return to the panel to compare the latest 64 samples per voice state. The reading runs from choice selection to a later frame with an active text panel. Voice activity comes from the game. The figures do not measure audible speech or the time pixels reach your display. The panel shows the 95th percentile, maximum and number over 50 ms. Interrupted or unmatched choices count separately. No dialogue text is collected.

**Skip slow duplicate focus scrolls** targets repeated focus on the same answer within one frame after a costly scroll. Turn it off to restore ordinary scrolling. **Clear dialogue measurements** resets the counters. Neither control changes dialogue choices, conditions or voice timing.

### Limits

Checks covered the control logic and the game interfaces on Steam and GOG. They do not establish every trap, quest lock, witness situation, conversation, controller setup or scripted camera transition. A timing sample alone cannot establish a performance gain.
