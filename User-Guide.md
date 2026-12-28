# Using Unity Console: Reforged 5.1.0

[Overview](README.md) · [Installation](Installation.md) · [Save recovery](Save-Recovery.md) · [Troubleshooting](Troubleshooting.md)

By default, press **Ctrl+F8** or press both controller sticks in together to open and close Reforged. At the main menu, set up the window and language. Load a game to work with your party, equipment and story. Hover over a control or focus it to see its help.

**Before editing a playthrough you care about, make a separate manual save.** Some actions change the world immediately. Keep that save until you have checked the result after a reload.

| I want to… | Where to start |
| --- | --- |
| Change a stat, heal the party or retrain a Ranger | [Party → Edit Character](#character-and-equipment) |
| Bring more companions | [Toolkit → Party size](#party-size) |
| Add items, move gear, change copper or adjust reputation | [Inventory](#inventory-and-reputation) |
| Combine upgrades, check a Soulbound item or edit a grimoire | [Enchantments](#enchantments) |
| Heal crew in port, train sailors or prepare to board | [Ship](#ships-and-travel) |
| Choose a specific entrance, reveal the map or change time | [Travel](#travel-by-entrance) |
| Hear more companion dialogue or ease a skill check | [Toolkit → Banter & dialogue](#banter-and-dialogue) |
| Change the language, find an item source or set shortcuts | [Toolkit](#finding-the-toolkit) |
| Review quests, revisit a conversation or change game rules | [Story](#story-and-rules) |

## Quick links

- [Window settings, input and movement](Window-and-Keys.md)
- [Inventory, quality, equipment and loot](Inventory.md)
- [Party, progression, dialogue and discovery](Party.md)
- [Captain’s tools, loadouts, combat, provisions and trade](Captain.md)

## Moving around the overlay

Drag the title bar with a mouse or select **Move Window** with a controller. Position and opacity controls work both at the main menu and in a game. Drag the lower-right grip to resize. Scroll to reach controls below the visible area.

With directional navigation, press **Right** to enter a list, **Up** or **Down** to move, **Accept** to use a control and **Back** to return. In a text field, Left and Right move the caret. Return or Escape ends editing. Close Reforged and release the buttons to return input to Deadfire.

In turn-based combat, wait for one caster to be selected before opening a spell menu. During a turn or input change, the menu can briefly wait for a valid selection. Select the spell again once the caster is ready. See [compatibility](Compatibility.md) for input and display limitations.

## Preview and recovery

Read the **target**, **before and after values**, and **recovery method** in the preview. If the target changed, cancel and select it again. Use **Apply** or **Confirm** only when the details match. Some controls work directly, including crew healing in port.

- **Cancel** dismisses a pending preview. Cancelling Deadfire’s own Ranger retraining draft after applying the change has a different effect. It restores the checkpoint.
- **Undo** reverses a supported live edit while the target and result still match. Use it before changing the same item or continuing play.
- **Restore checkpoint** loads an earlier Deadfire save. You lose later progress. For an earlier checkpoint, use Deadfire’s **Load Game** menu.

See [Protecting and recovering a save](Save-Recovery.md) for actions that need a backup, including changes outside the save.

## Character and equipment

Open **Party → Edit Character**. The top arrows select an active character. The next pair selects a field. Enter a value or cycle the choices, then choose **Preview Edit**. Check the character’s name and both values before **Apply**. If **Undo live edit** appears, use it while the result still matches.

- **Character creation** — On a supported creation page, choose **Party → Edit points**. The game keeps its creation draft open. Check the points before advancing.
- **Progression** — Review attributes, skills, experience, level, culture and background. Use **Learn ability** or **Remove learned ability** for eligible grants. **Remove effect** targets a standalone ailment. Linked effects from gear or class features stay intact.
- **Appearance and roster** — Browse the available ancestry, body, hair, stance and customization choices. **Manage party roster** creates a checkpoint and opens party management when permitted. Check the active party again after accepting changes.
- **Recovery** — Choose **Restore health**, **Wake unconscious member**, **Heal wounds and afflictions**, **Restore ability resources** or **Recover active party** according to the target. Check the preview for who qualifies. **Targetability** and **Damage protection** are separate controls.

### Reading health and restoring resources

The Party panel and editor show current HP and the effective maximum. Opening the panel leaves HP unchanged. Deadfire can recalculate the maximum when an injury or temporary bonus changes.

| Example | What it means |
| --- | --- |
| **54.6 HP · max 43.7 · +10.9 over max** | A surplus is already present. Healing preserves it. |
| **48.5 HP · max 48.5 · uninjured 57** | The character is at the injury-adjusted maximum. Healing HP alone cannot restore the uninjured limit. |
| **max —** | Deadfire has no usable maximum to display. |

Use **Restore ability resources** at a safe moment outside combat. A Cipher can only refill to starting Focus outside combat. If the Cipher already has that amount, there may be nothing to restore.

### Automatic party healing

1. Under **Toolkit → Combat & recovery**, set **Auto-heal below** and choose **Apply & save**. At 75%, a character below three-quarters of the effective maximum heals to full. At or above 75%, HP stays as it is.
2. Open **Party → Edit Character → Automatic party healing**. When the current value is **Disabled**, check for **Enable automatic healing**, then select **Preview Edit → Apply**. Setting a threshold alone leaves the switch unchanged.
3. Close the window and resume play. During unpaused combat, healing checks once per second for conscious, controllable primary party members. It waits through loading, cutscenes and conversations.

**Closing Reforged leaves automatic healing on.** To turn it off, return to **Automatic party healing**, check for **Disable automatic healing**, then choose **Preview Edit → Apply**. Confirm the current value reads **Disabled**. Replacing the active player session also clears the switch.

### Class changes and Ranger companions

Once an eligible character has earned level 2, **Retrain current class** lets you reallocate progression. For an eligible Watcher, **Change class** replaces one class and **Change subclass** offers compatible subclasses.

1. On a local map, wait for loading and any conversations to finish. Make a separate save outside combat.
2. In **Party → Edit Character**, select the Watcher and the class action. Check both classes when multiclassing. When adding Ranger, choose the animal along with the class and subclass.
3. Check what the preview says will happen to the companion. Apply, then complete Deadfire’s **Level Up** draft. Saving pauses during Ranger retraining. Cancelling the native draft restores the pre-edit checkpoint.
4. Check the companion and abilities after completion. Ghost Heart uses a companion ability you cast in combat. If saving remains paused or the result is wrong, [recover from the pre-edit checkpoint](Save-Recovery.md#ranger-retraining).

For an existing Ranger, look for **Animal companion name**, companion attributes, **Teach companion ability** and **Remove companion ability**. Starting abilities stay available. Attribute edits to a current animal can revert to native defaults on a fresh summon.

## Inventory and reputation

### Add, remove or move items

Open **Inventory → Clear**, choose a category, and enter part of a name, internal ID or GUID. Let the index finish. Select a result and check its quantity, destination and restrictions. The catalogue can include entries you cannot safely create. For worked examples, including Wintertide Bulwark, see [Inventory](Inventory.md). Start with a single copy.

**Add copper** and **Remove copper** use the same quantity field. Confirm the new balance, especially after using large item steps.

### Crafting, reputation and templates

- **Free recipes** applies to the running game. Deadfire still checks visibility and item compatibility. For eligible recipes, the option skips costs, skill checks and creation conditions. Turning it off leaves completed items in place.
- **Reputation** covers the Watcher’s dispositions, faction scores and relationships between active companions. Check the direction of a relationship before editing. Changing a score does not run threshold scripts or grant awards.
- **Export item template** writes the shipped definition to a game-data override. Deadfire reads it on startup. Use this when you want a file to edit. For another copy of an item, use **Add to stash**. See [removing an export](Save-Recovery.md#settings-and-exported-files).

## Enchantments

Use **Refresh**, then select the item by **name and location**. Two copies of the same weapon can have different upgrades.

- Choose a branch for **Add Branch**. If a compatible pair is available, cycle the partner and choose **Add Both Branches**. Inspect the additions, replacements and retained effects before applying to that copy.
- To remove an upgrade, go to **Toolkit → Search catalogues → Enchantments**. Select an installed upgrade marked **✓** and choose **Preview branch removal**. Another independent compatible branch must remain. Removal gives no ingredient refund.
- **Undo** can restore the last enchantment change while the same item still has the expected effects. Check it before moving or altering the item.
- **Equipment inspector** browses the stash, personal inventories and equipped items. Inspect an exact item or preview supported modifier, Soulbind stage and grimoire spell changes. Read the checkpoint information before applying.

## Ships and travel

### In port and at sea

Open **Ship** to see the actions for your current situation. Check crew injuries, the selected sailor and the amount aboard before making a change.

**In port, Heal Entire Crew applies the displayed preview with one click.** At sea, confirm in the preview window. The action treats injured living crew members, including reserves. Check the injury count afterward. Use **Undo** immediately if needed and available.

| Goal | Controls and limits |
| --- | --- |
| Reach the next job rank | Select a sailor. **Next rank** previews the Sailor Tales needed in their assigned job. **Train to cap** respects the remaining shared rank limit. **Add 10 Sailor Tales** adds a fixed amount. |
| Maximize training | **Max All Jobs** trains one sailor in every working job beyond the normal shared limit. **Max Entire Crew** includes reserves and unassigned sailors. **Reset Training** returns a sailor to starting proficiencies and Tales. |
| Increase experience | **Add 100 Crew XP** creates a checkpoint. Deadfire can advance the sailor’s level. Job training and crew XP are separate. |
| Manage provisions | Adjust morale or choose **Feed and Water Crew** to clear hunger and thirst for the active crew. |
| Adjust storage | Under **Supply capacity**, select ammunition, medicine or repair supplies. Change the maximum in steps of 1 or 10. The limit cannot drop below the amount aboard. **Refill Supplies** fills all three to their current limits. |
| Maintain the fleet | **Repair Hull and Sails** restores the vessel. In a suitable port, **Acquire Ship** creates a checkpoint before adding the selected ship. For ship gear, choose **Add to Stash**, then equip it through Deadfire’s ship management screen. |

### Duels and boarding

While sailing safely, use **Save Pre-Boarding Checkpoint** before engaging or choosing **Close to Board**. Wait for the save to finish. Return to that point through Deadfire’s **Load Game** if needed. See [naval limitations](Compatibility.md) before relying on these actions.

- **Scripted ship duel** — Between decisions, check the available repair, ammunition and crew healing controls. **Prevent Damage to Both Ships** affects both vessels, including the opposing one. **Resume Damage to Both Ships** restores damage.
- **Boarding battle** — **Restore Allies & Neutrals** previews eligible unconscious, wounded and afflicted characters using Deadfire’s current relationships. It excludes enemies. The combined action can revive unconscious characters, clear ordinary injuries and timed combat afflictions, and restore HP.
- **Individual actions** — Choose **Heal Wounded** for HP, **Revive Fallen** to bring unconscious characters back with 1 HP, or **Clear Afflictions** for qualifying combat effects on conscious characters. Check the preview before applying. Further battle damage can invalidate a health undo.

### Travel by entrance

1. Open **Travel → Locations**. Choose a map by developer ID and display name where available.
2. Cycle **Arrival point**. For example, the main doors and cliffside route into the Hanging Sepulchers lead to different places. Choose **Preview travel** and review the entrance before confirming.
3. Wait for the transition and any introduction to finish. A scripted scene can move you again. On a first visit to Queen’s Berth, the dock introduction can bring you to Kaoha. If the entrance cannot be confirmed, restore the pre-travel checkpoint. The Vailian Trading Company upper entrance is excluded.

For a move within the current area, select the party in Deadfire and issue a ground movement order. Use **Preview movement** to check the destinations before committing.

**Travel → Map** covers world-map movement, radii, fog reveal and available actor checks or respawns. Check the affected count and recovery method. **Travel → Time** offers half, normal and double speed, quarter-step adjustments and pause or resume where Deadfire permits. Changing speed respects an existing pause.

## Finding the Toolkit

Select **Toolkit** in the left column. Click a page or press Right to enter the list. Use **Appearance & language** to follow Deadfire’s language or choose English, French, German, Spanish (Spain), Polish, Russian, Italian, Brazilian Portuguese or Simplified Chinese. Game names and dialogue follow Deadfire. Missing entries and damaged packs fall back to English. Some warnings and tooltips remain in English.

Change interface and text size independently. Adjust width and height in the panel or drag the window grip. Reset size and scaling to restore the starting dimensions. See [language packs](Localization.md).

### Items, upgrades and abilities

Under **Search catalogues**, type part of a name or a native ID, page through matches, select a row and check the ID before **Review selection**. Items also accept debug names and a category filter. For abilities or passive talents, select the right party member. Missing results can indicate an unmet prerequisite. Removal is limited to eligible scripted grants.

**Item sources** covers 38 item definitions, including vendors, rewards and conditional stock. Try Port Maje or Tikawara. A search by item name can also return an item with no known source. Use the leads to decide where to look. Live stock can vary. For upgrades, see [Enchantments](#enchantments).

### Party size

**Expanded parties are experimental.** The usual limit is five primary characters. The Watcher, companions and sidekicks each count as one. Ranger animals have separate slots. For **14 actors including Ishiza**, choose **13 primaries** with Maia in the party. Fourteen primaries plus Ishiza gives 15 actors.

1. Save with five or fewer primary characters before expanding or editing formations. Close Deadfire’s party manager. Wait until you are outside combat, travel and dialogue. Expansion requires a game without Trial of Iron.
2. Open **Toolkit → Party size**. Choose 5 to 14 primaries. Select **Preview party limit**, review the change and choose **Confirm**. Raising the limit creates a recovery checkpoint. Your current roster stays in place.
3. Use Deadfire’s party manager to add or bench available characters. Recruitment requirements still apply. If the window cuts off the confirmation buttons, enlarge the game window.
4. Check the roster after loading. Save cards show up to five portraits. If you can only bench companions, raise the limit again before adding anyone.

Keep Reforged installed while a save has more than five primaries. Before removal, [return to five or fewer and verify the save](Save-Recovery.md#returning-to-a-standard-party). Narrow spaces, scripted groups, challenge rules, formations and long campaigns can expose native limits. Try expansion on a separate playthrough.

### Banter and dialogue

Open **Toolkit → Banter & dialogue**. Both companion options start off. Enable either or both for the current session.

- **Banter Booster** adds chances for ambient exchanges when Deadfire checks for banter. **Additional ready rolls** counts extra opportunities. The game controls timing. Party, location and story conditions can still produce silence.
- **All Companion Comments** lets eligible companions speak in written order in supported scenes. When only one companion qualifies, the option adds no extra lines. Deadfire keeps its selection rules for alternate lines by one speaker, scripted branches and choices with different outcomes. Turning it off lets the current line finish.
- **Dialogue checks** can lower selected positive skill or attribute targets by one to three points. Choose **Preview changes → Save and enable** before the conversation. Story flags, negative or complex expressions and scripted interactions keep their original rules. **Disable check changes** affects future checks. Use **Preview recovery → Reload checkpoint** to return to the earlier save and discard later choices.

### Remember walking or running

Open **Captain’s tools → Exploration and camera** and enable **Remember Walk Toggle**. It starts off. Select the party members you want to change and use Deadfire’s usual **Walk Toggle**. After loading, the Toolkit restores each member’s last choice outside combat. It never forces walking during combat.

The Toolkit keeps these choices on this PC, separately for each campaign and party member. A later choice also applies when you load an older save from the same campaign. Save files and key assignments stay unchanged.

### Profiles, shortcuts and rules

On pages with a draft, **Apply & save** commits settings and **Cancel** discards pending changes. Keep a manual save before adjusting rules that change future progress.

| Page | What changes |
| --- | --- |
| **Exploration & XP** | Adjust local walking and running, reduce new suspicion and extend camera limits. Zoom again after changing the limits. Sailing and world travel keep their own speeds. |
| **Exploration & XP** | Loot distance and interaction reach govern different checks. Reach covers permitted area loot outside combat. Maximum trap detection still requires sight and range. Disarm traps normally. |
| **Exploration & XP** | Routine arrival autosaves can be suppressed. Trial of Iron, active challenges and scripted saves retain native behavior. Party XP scaling affects new positive awards before Deadfire’s adjustments. Past XP and crew training stay unchanged. |
| **Combat & recovery** | Adjust direct friendly health loss between controllable party members. Self damage and ongoing effects are excluded. Change new real-time recovery and timed cooldowns, or suppress disengagement against the party. Turn order and per-rest resources keep their normal rules. |
| **Combat & recovery** | Jump to **Restore ability resources** or **Auto-heal settings**. [Automatic healing](#automatic-party-healing) has a separate session switch. |

**Gameplay profiles** lets you preview Scout (half suspicion and maximum trap detection), Fast travel on foot (150% local speed) or native defaults. To share settings, enter a new name and choose **Export current**. Existing exports are protected. Copy the resulting `Profile-Name.xml` to the other installation’s `BepInEx/config/ReforgedProfiles` or `Mods/UnityConsoleReforged/ReforgedProfiles`. Enter the same name, choose **Preview import**, check the differences and apply. Profiles carry gameplay rules and shortcut digits. Language, session toggles, shortcut enablement and save edits remain separate.

Under **Shortcut keys**, enable **Gameplay shortcuts** to use **Ctrl+Alt** plus a digit. Default digits 1–3 select slow, normal and fast, 4–5 adjust speed, 6 controls pause, 7 previews local travel, 8 opens party recovery and 9 opens resource restoration. Check the preview. Choosing an occupied digit swaps assignments. An exclamation mark indicates a Deadfire conflict. Choose another digit for the affected action.

## Story and rules

**Save before meeting a quest prerequisite** if you may want to revisit the outcome. Deadfire can re-evaluate completed conditions during load and repeat an ending’s effects. A save taken just before editing can already contain those conditions.

### Quests and conversations

1. In **Story → Quests**, switch between **Journal quests** and **All quests**. Search by title, developer name or quest ID. Review the current objectives.
2. Use **Evaluate quest** to let Deadfire check the conditions. To request an available ending or addendum, cycle the authored actions and choose **Preview state**. Check the outcome before applying.
3. A quest-node ending uses Deadfire’s scripts when that node is the only eligible next state. If several transitions qualify or prerequisites are missing, evaluate the quest or complete the prerequisites in play.
4. To revisit a conversation, bring the Watcher within talking range. In **Story → Dialogue**, choose **Refresh nearby**, select the speaker and cycle the native greeting or eligible replay entries. Choose **Preview conversation**. Replay depends on the actor, the current save and the line’s conditions. Choices can have lasting consequences.

### Globals, console and achievements

- **Globals** — Search by variable name. Check the stored value and description. Enter a signed integer, then choose **Preview Edit**. A preset flag can take effect when the relevant content initializes. Restoring a variable’s initial value cannot undo scripts that already ran.
- **Console** — Enter one Deadfire command and its arguments. Choose **Preview Command** and check the effects and recovery scope. **IRoll20s** previews a cheat toggle. Other commands use a save checkpoint.
- **Achievements** — **Enable Cheats** and **Disable Cheats** control command access. **Enable Reporting** and **Disable Reporting** change achievement reporting separately. Deadfire can record local progress while reporting is off and may sync it later. Undo changes the setting. It cannot revoke awards. Storefront delivery remains unverified.
- **Rules** — Check difficulty, scaling, upward scaling and Trial of Iron status. Eligible sessions offer controls for switching Expert Mode in either direction and adjusting Wael’s Challenge. Pause achievement reporting before enabling Expert Mode here. Use **New Game** for initial Expert Mode, Trial of Iron, Magran’s Fires and Berath’s Blessings choices.

[Save recovery](Save-Recovery.md) · [Troubleshooting](Troubleshooting.md) · [Compatibility and limits](Compatibility.md) · [Using both loaders](Coexistence.md)
