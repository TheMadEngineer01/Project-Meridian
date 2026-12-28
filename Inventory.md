# Inventory, equipment and encounter loot

Open Unity Console: Reforged with **Ctrl+F8** or your chosen menu key. Load a regular playthrough and make a separate manual save before changing rare gear, a spellbook or a whole inventory. Wait until combat, conversations and area transitions finish. Checkpoint actions are unavailable in Trial of Iron.

## Find and add Wintertide Bulwark

1. Open **Inventory** and press **Clear**. This clears the search and resets the category to **All items**. Choose **Shields** if you want a shorter list.
2. Type `Wintertide`. If the game uses a translated name, try one of the identifiers below. Let **Indexing…** finish.
3. Select **Wintertide Bulwark** and set **Quantity** to **1**. Check the party stash and equipped items first. If you already have the shield, a second one can be difficult to remove.
4. Choose **Add to stash**. Review the destination, amount and any duplicate warning. Use **Cancel without changes** to back out, or choose **Save checkpoint and apply · 1** to proceed.
5. Wait for the result, then check the party stash. Make a new save to keep your change. Keep the earlier save until you are happy with the result.

| Search by | Paste this value |
| --- | --- |
| Internal name | `LAX02_Shield_Large_Soulbound_Wintertide_Bulwark` |
| Full ID | `8f620341-704f-4dbf-8ec8-dcd9d61b3411` |

The copy starts **unbound**. Earning the shield in the game can advance its story. Adding a copy skips that acquisition event and checks that the two associated story values stay unchanged. This does not complete the quest or recreate the reward encounter. The shield must be available in your installed game.

To reverse the change immediately, select the same shield and choose **Remove from stash** with a quantity of one. Special removal requires a single, unchanged copy that Reforged can identify. For a copy made in the party stash, keep its local receipt in `ReforgedProfiles/ItemCopies` beside your configuration. After reloading, removal requires the same campaign, stash, item ID and item state. Copies made in a personal inventory have only a temporary record for the original area and session. Binding, equipping, moving, duplicating or trading an item can make it ineligible. If removal is unavailable, restore the checkpoint or load your earlier save. Avoid removing an earned item to compensate for a copy.

If the local receipt cannot be saved and verified, Reforged stops the order. It tries to remove only the new special gear in that order and compares the inventories with their original state. If you see **Inventory restored**, check write access to the profile folder before retrying. If the message names a checkpoint, load that save first. Avoid repeating a partially applied order.

## When a search or action is unavailable

- The category and search text apply together. **Clear** resets both. For a broad match, enter part of the name. To distinguish similar results, choose **Details, sets & loot** and compare their full IDs. IDs work with or without hyphens.
- **Window settings → Language** changes Reforged's interface. Item names come from Deadfire. After changing the game's language, use **Inventory → Details, sets & loot → Refresh localized index**. At the bottom of this screen, **Search descriptions** includes item descriptions. **Resume indexing** continues a paused scan.
- **Advanced gear** has its own list, separate from **All items**. It includes possible NPC, test or otherwise unlisted equipment. A name or loot restriction alone cannot establish whether an item was cut or is legitimately obtainable.
- Choose **Sources and restrictions** to see available evidence from loaded shops, loot lists, recipes and equipment sets. These records are leads. They cannot guarantee an item will drop or a shop will have it later. A copy leaves the original owner's inventory alone.
- **Quest & keys** and **Artifacts** keep their ordinary Add and Remove actions disabled. Some entries support the separate recovery procedure below. Incomplete templates, unsupported rewards and unknown items remain protected even when you search by ID.

## Recover a missing key, quest item or artifact

**Use a separate manual save.** A copied key can unlock a door. An artifact can change a later sacrifice, conversation or quest even when its initial collection event is skipped. Reforged cannot tell whether you already handed an item in. Check your journal and other party members before proceeding.

1. Choose **Inventory → Quest & keys** or **Artifacts** and select the missing item. Try `Key_PK_Entrance` or `ITEM_QUEST_Iron_Lockbox_Key` if the name differs in your language.
2. Open **Details, sets & loot**. For a supported entry, choose **Advanced · preview one missing copy in the stash**. This always requests one copy in shared storage, regardless of the destination or quantity shown elsewhere.
3. Review the name, ID and skipped count. **Cancel without changes** abandons the request. **Accept story risk and save before adding** creates a checkpoint before the copy is placed.
4. Check the stash and journal. The copy bypasses the initial reward event. No quest completion, reward, tutorial or achievement is granted by that event. Later uses still follow the game's own rules. Restore the checkpoint to reverse a mistake. Quest copies cannot be deleted through bulk or special removal.

**Advanced · preview missing artifacts in the stash** offers the installed, supported artifacts as a separate set. Prefer the individual action for a single missing item. The set skips detected duplicates. It cannot check past sacrifices or guarantee that adding an artifact is appropriate for your current quest stage. Neither recovery action is part of ordinary equipment sets.

## Choose recipients, sets and quality

For a simple stash edit, select the item and quantity, then **Add to stash** or **Remove from stash**. Review the preview and apply or cancel. Use **Undo** where available, before making other changes. Checkpoint edits use the recovery instructions below.

For a custom order, set the quantity on **Inventory**, open **Details, sets & loot**, then select **Destination** repeatedly until the desired recipient appears.

| Destination | What happens when adding |
| --- | --- |
| Party stash | The requested goods go to shared storage. |
| A named active member | The selected member receives what fits. |
| Active party · one shared set | The party splits one order across accessible inventories. |
| Active party · one set each | Each eligible recipient receives a separate order. Check the multiplied total before confirming. |

If two active characters share a name, use their class, level and temporary **#** number to tell them apart. The number stays with the character when you reorder the party and can change on reload. The preview shows a separate total for each selected inventory, including a zero for a member receiving nothing. Reopen the tools if the party changes.

Reserve or unavailable members are excluded. **Send excess to party stash** routes overflow on additions only. Review the number planned and skipped, even when this setting is on. Removals do not follow overflow into the stash. Select the stash separately to remove items there.

- **Type** selects the class for quality and bulk removal. Choose **Quality on new ordinary gear** for a compatible weapon, armor or shield. **Native** keeps each new item's original properties. A chosen rank applies only to the matching type and never upgrades equipment you already own.
- To create one specific item, select its **Preview adding** row. For a set, use **Preview ordinary** or **Preview unique** for the desired class. Each equipment set requests one copy per eligible definition. The consumables and ingredients sets use the entered quantity for **each** eligible item.
- **Preview unbound soulbound gear** excludes scripted rewards. Special items require a single copy per definition. They cannot be multiplied with **one set each**. Leave unique or story-sensitive gear alone if you are unsure how a duplicate will affect play.
- **Preview removing all eligible** uses the selected type and destination. A selected quality narrows the removal. **Native** permits any eligible rank. Equipped, protected and special items stay out of ordinary bulk removal. Use the single-item preview for an eligible special copy.

**Read the preview before applying.** Check the totals, the named recipients, and the individual changes using **Next changes**. An unexpectedly small total may reflect protected items or limited space. **Cancel without changes** discards the order. If you change party or inventory while reviewing, reopen the tools and prepare a fresh preview.

### Recover from an interrupted edit

If an edit stops partway through, do not apply it a second time. Read how many units were verified. Open **Details, sets & loot**, choose **Recover from** followed by the save name, then **Restore checkpoint**. If that choice is unavailable, use Deadfire's load menu to open the named save or your independent backup. **Restoring a save discards all later progress**, including unrelated changes.

## Inspect and upgrade an existing item

Open **Enchantments → Equipment inspector**. Use the arrows to check the item, its location and the displayed identifier. Select an action, then choose **Preview edit** and read the full review before **Confirm**. **Restore checkpoint** reloads the pre-edit save.

- **Inspect or remove a modifier** distinguishes intrinsic and added properties. **Remove added transferable modifiers** preserves intrinsic traits. It does not reset binding or reverse quest decisions.
- **Advance Soulbind** requests one eligible stage on an item already bound to its bearer. **Complete safe Soulbind stages** checks the remaining progression. Read the preview for the class and modifier changes. Completing a binding can affect achievement tracking. The inspector requires reporting to be disabled before completing it. To keep reporting active, finish the binding through ordinary gameplay.
- **Gear only** in a preview means a stage has authored scripts. Store the item, keep its bearer in the active party and check the warning. The inspector can advance reviewed equipment stages without running their world or dialogue scripts. **Skipping these scripts can block quests, dialogue or locations on the map.** Advance the item normally if the story matters. Restore the checkpoint if you change your mind.
- **Unbind and reset** works on eligible stored equipment with an active bearer. It clears binding progress and restores the original modifiers. It leaves story events in place. Native prohibitions and items with special unbinding scripts remain protected.

### Add and remove grimoire slots

**Edit grimoire spells** changes a normal slot at the chosen level. Use **Remove spell** to empty an occupied slot. Choose a spell of the correct level that is not already present.

1. Unequip the grimoire. Fill its ordinary slots at the desired level.
2. Choose **Append an extra spell**, select that level and a spell, then preview and confirm. A level can hold up to two additional spells. Only that grimoire changes.
3. Keep `ReforgedProfiles/BookSlots` alongside your configuration. Extra spells are saved with the book. Reforged uses this local record to recognize them when loading.
4. **Before disabling or uninstalling Reforged, moving saves to another computer, or changing loaders without your profile**, use **Trim extra spells at this level** on every extended level of each book. Check the names in the preview before confirming, then make a fresh save. Trimming keeps the ordinary slots. Loading without the mod or its records can drop extra spells. Keep the pre-edit save until you have checked the book after reloading.

**Inventory → Free recipes** affects the game's crafting checks for the running game process, including costs, skills and creation conditions. Recipe visibility and item compatibility still apply. Turn it off to return to normal crafting. In the character controls, **Show helmet**, **Show cape** and **Show pet** affect visibility only. Remove any equipped pet or helmet before disabling **Companion pet slot** or **Godlike headgear**, or before uninstalling.

## Collect encounter loot

Open **Inventory → Details, sets & loot → Encounter loot**. **Track new encounter drops** starts off. Enable it before the fight. Choose **Profile · land battles** or **Profile · boarding battles** to edit that profile. Settings are remembered separately.

1. Keep **Ask before collecting** on for manual approval. Keep **Show item preview** on to see item names and quantities. Turning off the preview alone leaves confirmation enabled. Turning off confirmation allows automatic collection on enabled triggers.
2. Choose **At combat end**, **Before cinematics** or **Before area exit** as needed. **Combat-end delay** applies to the first trigger only. Set the range, item type, minimum unit value and currency or unique-item choices. **Currency only** excludes other items.
3. Choose the party stash or the Watcher. With the Watcher selected, excess stays at the source. Currency goes to the party purse and ingredients go to shared storage.
4. After combat, select **Review pending collection** and choose **Collect eligible reviewed drops** or **Decline and leave at source**. Use **Check tracked drops now** for a manual check. Check both the number of drops awaiting approval and the number of units they contain. Tracked but unreviewed units have not yet reached an enabled collection trigger.

Use **Summary after control returns** to choose **Off**, **3**, **5** or **8 seconds** separately for land and boarding. Once the toolkit closes and normal play resumes, a brief summary shows the current session totals and the items still awaiting review. The timer waits during pauses, combat, conversations and transitions. Turning the summary off leaves tracking and approval unchanged. Scroll down in **Encounter loot** for recent item names, destinations and reasons for missed drops.

Only eligible enemy drops tracked while enabled can be collected. Unrelated containers, theft, ship cargo, boarding rewards, food and drink, quest items, soulbound equipment and scripted loot are excluded. If a new drop merges into an existing stack in a separate container, the combined stack stays there. A forced exit can remove the source before collection. Approve pending items before leaving the area. Loading, disabling tracking or leaving the map expires pending drops. The toolkit never recreates expired loot. Check the original containers yourself when items remain behind.

[User guide](User-Guide.md) · [Save recovery](Save-Recovery.md) · [Contents](README.md)
