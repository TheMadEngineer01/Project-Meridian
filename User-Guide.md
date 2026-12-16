# Using Unity Console: Reforged

Press **Ctrl+F8** to open or close Reforged. On a controller, press both stick buttons together. Drag the title bar with the mouse or select **Move Window** with the controller. Position and opacity settings work on the main menu and during play. Hover or focus a control for help.

Close Reforged and release the buttons to return control to Deadfire. In turn-based combat, wait for one character to be selected before opening a spell menu. During a turn or input change, the menu can briefly wait for a caster. Select the spell again once the character is ready.

| Menu | What you can do |
| --- | --- |
| Party | Edit character stats, skills, abilities, appearance, class, subclass, party roster, and Ranger companions. Manage health, afflictions, resources, and optional party healing. |
| Inventory and Enchantments | Search by item name or category, choose the exact item, and enter a quantity or use the quantity steps. Manage currency, reputation, crafting and equipment. Inspect modifiers, enchantment choices, Soulbound progress, and grimoire spells. |
| Ship | Manage vessels, gear, provisions, crew health, Sailor Tales, training, ranks and supply capacity. Useful crew and supply actions are available in port and at sea. Boarding recovery previews eligible allies, crew, and neutral characters in the current battle. |
| Travel | Browse areas by developer ID and display name. Select the named entrance on maps with multiple destinations. Manage map visibility, movement, time, and navigation. |
| Toolkit | Choose a language, resize the window, browse items and abilities, or configure the optional gameplay, dialogue and party controls. |
| Story | Inspect quest state and authored endings, browse eligible dialogue, edit globals and game rules, or run a console command. Cheats and achievement reporting have separate controls. |

## Preview and recovery

The preview shows the affected target, planned changes, and the available recovery. Use **Cancel** to keep the starting state. **Undo** reverses supported live edits while the affected state still matches. **Restore checkpoint** loads the earlier native save and discards progress made after it. If the target changes while a preview is open, return to the action and review the new preview.

## Finding the Toolkit

Select **Toolkit** in the left column. Click a page or press Right to enter the list. Use Up and Down to focus controls and Accept to use the highlighted control. Back returns to the previous page. In a text field, Left and Right move the caret. Return or Escape ends editing. Scroll the page to reach controls below the visible area.

**Appearance & language** follows the game language or uses your selected pack. Choose English, French, German, Spanish (Spain), Polish, Russian, Italian, Brazilian Portuguese or Simplified Chinese. The game continues to supply names and dialogue in its own language. Missing entries and damaged files fall back to English. Some tooltips and warnings remain in English. Change the interface and text sizes independently. Drag the lower-right grip or adjust width and height in the panel. Reset size and scaling restores the starting dimensions.

### Items, upgrades and abilities

Under **Search catalogues**, type part of a name or a native ID, page through results, choose a row and check the ID before **Review selection**. Items also accept debug names and a category filter. Choose the relevant party member for abilities or passive talents. The list respects native eligibility. Removing an ability is limited to an eligible scripted grant. A missing result can mean that the character fails a prerequisite.

**Item sources** covers 38 verified definitions, including vendors, quest rewards and conditional stock. Try Port Maje or Tikawara. Searching by item name also finds entries with no known source. The list does not track live stock. Under **Enchantments**, select an installed upgrade for **Preview branch removal**. Removal requires another independent compatible branch to remain. You receive no ingredient refund. Check the result before applying. Undo is available while the original item and applied state still match.

### Party size

**Expanded parties are experimental.** The default limit is five primary characters. The Watcher, companions and sidekicks each use one slot. Ranger animals have their own slots. For a party of 14 including Ishiza, choose **13** primary characters and include Maia. With 14 primary characters and Ishiza, you have 15 actors.

1. Make a separate manual save with five or fewer primary characters. Outside combat, travel, dialogue and Trial of Iron, close Deadfire’s party manager and open **Toolkit → Party size**.
2. Choose a limit from 5 to 14. Select **Preview party limit**, review the change and choose **Confirm**. Raising the limit creates a recovery checkpoint and leaves your current roster in place.
3. Use Deadfire’s party manager to add or bench available characters. Recruitment conditions still apply.
4. After loading a save, check your roster. The save list shows up to five portraits. If you can only bench characters, choose the larger limit again before adding anyone.

Keep Reforged installed while the save has more than five primaries. To go back, bench enough companions, choose five and save in a new slot. If an old checkpoint belongs to a previous session, use Deadfire’s Load Game menu. Keep a backup from before any custom formation edits. Narrow spaces, script-controlled groups, challenge rules and long campaigns can expose native limits. Try this on a separate playthrough.

### Banter and dialogue

Open **Toolkit → Banter & dialogue**. Both companion options start off. You can enable either one or both for the current session.

- **Banter Booster** increases the chance of ambient conversation when Deadfire checks for banter. **Additional ready rolls** shows how many extra opportunities the option created. A roll can still produce silence if the party, location or story conditions rule out an exchange. The game sets the timing.
- **All Companion Comments** lets eligible companions speak in the order written for a supported scene. If only one companion qualifies, the option adds no extra lines. Deadfire keeps its original selection rules for alternate lines from the same speaker, scripted branches and choices that send the story in different directions. Switching the option off lets the current line finish.
- **Dialogue checks** can reduce selected positive skill or attribute targets by one to three points. Review the change and checkpoint before activation. Story flags, negative or complex expressions and scripted interactions retain their normal rules. Disabling affects future checks. Load the earlier checkpoint to reverse the consequences of a choice.

### Profiles, shortcuts and rules

Changes to a draft take effect through **Apply & save**. **Cancel** discards the draft. Use **Gameplay profiles** to preview Scout (half suspicion and maximum trap detection), Fast travel on foot (150% local speed), or native defaults. Export the current settings under a new name. Existing exports are protected from replacement. To transfer a profile, copy its Profile-Name.xml into ReforgedProfiles under BepInEx/config or Mods/UnityConsoleReforged, enter the same name, preview the import and check the differences. Profiles carry gameplay rules and shortcut digits. Language, session toggles, shortcut enablement and save edits are separate.

**Shortcut keys** lets you enable gameplay shortcuts and remap the nine actions to Ctrl+Alt plus a digit. Selecting an occupied digit swaps assignments. An exclamation mark flags a native input conflict. Choose another digit to use that action. Keep a manual save when changing rules that affect future progress.

| Page | Scope |
| --- | --- |
| Exploration & XP | Adjust local walking and running without changing sea or world travel. Reduce new suspicion while exploring. Extend local camera limits, then zoom again. Loot distance and interaction reach apply to different checks. Reach covers permitted area loot outside combat. Maximum trap detection retains native sight and distance limits. Disarm traps normally. |
| Exploration & XP | Suppress routine arrival saves only. Trial of Iron, active challenges and scripted saves retain native behavior. A party XP factor applies to new positive awards before Deadfire applies its own adjustments. It does not reverse earlier XP or train the crew. |
| Combat & recovery | Change direct friendly health loss between controllable party members. Self and ongoing effects are excluded. Change new real-time recovery and timed cooldowns, or suppress disengagement against the party. Turn order and per-rest resources keep native rules. |
| Combat & recovery | Open the existing character editor to restore resources or enable auto-heal. The threshold changes when healing triggers. Enablement is a separate session choice. |

## Character and equipment

The Party panel and character editor show current HP and the effective maximum. Opening the panel leaves HP unchanged.

| Example | Meaning |
| --- | --- |
| **54.6 HP · max 43.7 · +10.9 over max** | The character already has 10.9 HP above the current limit. Healing leaves that surplus in place. |
| **48.5 HP · max 48.5 · uninjured 57** | The character is at the injury-adjusted maximum. Healing alone cannot restore the uninjured limit. |
| **max —** | The game has no usable maximum available for display. |

Deadfire can recalculate HP when an injury or temporary effect changes.

In turn-based combat the game can briefly have no single character selected. Reforged waits for a valid selection before opening that character’s spell menu. Select one caster to view their spells.

An eligible Watcher can use **Party → Edit → Change class** after earning level 2 on a settled local map. When adding Ranger, select the companion along with the class and subclass, then finish Deadfire's Level Up draft. Reforged pauses saving during the draft. Cancelling reloads the pre-edit checkpoint. Ghost Heart receives its companion as an ability to cast in combat.

**Restore ability resources** requires a safe moment outside combat. For Ciphers, Deadfire allows only starting Focus outside combat. A character already at that amount may have nothing to refill even when the combat maximum is higher.

Set **Auto-heal below** under **Toolkit → Combat & recovery**. For example, at 75% a character below three-quarters of their effective maximum heals to full. A character at or above 75% keeps their current HP.

Enable healing separately under **Party → Edit Character → Automatic party healing**. Select **Preview Edit**, then **Apply**. During unpaused combat, healing checks conscious, controllable primary party members. It waits during loading, cutscenes and conversations.

**Closing Reforged leaves automatic healing on.** To stop it, return to **Automatic party healing**, preview the change from **Enabled** to **Disabled** and apply it. A new player session also clears the setting.

The item browser combines text search with item selection and category filters. You can type a quantity or step it by 1, 100, or 1,000. Check the selected item and resulting stash count before applying an addition or removal. **Add both branches** appears where Reforged can preview two compatible enchantment branches on the selected item. The preview lists the exact item and modifier changes. **Export item template** writes a game-data override based on the original item definition, for Deadfire to read on startup.

## Ships and travel

**Heal Entire Crew** shows the injured living crew, including reserves. In port, click that button to apply the displayed crew preview. At sea, confirm in the preview window. Training includes the selected sailor and whole-crew actions. Supply limits can be raised or lowered for ammunition, medicine, and repair supplies. The minimum is the quantity already aboard.

Before choosing **Close to Board**, use **Save Pre-Boarding Checkpoint** while sailing safely. During the battle, **Restore Allies & Neutrals** previews eligible unconscious, hurt, and afflicted characters according to Deadfire's current relationships. Use Deadfire's **Load Game** menu to return to the pre-boarding checkpoint if needed.

Travel shows both the developer area ID and the map's display name where available. Check the entrance label before confirming. For example, the two Hanging Sepulchers entrances lead to distinct arrival points.

An authored scene can move the party after the game selects an entrance. On the first Queen's Berth visit, Deadfire's dock introduction can bring the party to Kaoha. If Reforged cannot confirm the entrance, load the pre-travel checkpoint. The Vailian Trading Company upper entrance is unavailable in the travel picker.

## Story and rules

Use **Story → Achievements** to set cheat mode and achievement reporting separately. **IRoll20s** controls cheat mode. Deadfire's achievement service retains awards it already recorded. New Game contains the initial Expert Mode, Trial of Iron, Magran's Fires and Berath's Blessings settings. In session, the Rules tab can show Trial of Iron status and offers applicable Expert and Wael controls alongside difficulty and scaling.

The quest editor uses endings and addenda authored for the selected quest. An ending tied to a quest node uses Deadfire's transition and scripts when that node is the only eligible next state. If the game has several possible transitions or the ending's prerequisites have yet to be met, use **Evaluate quest** or finish the prerequisites in play. Deadfire can evaluate completed prerequisites again during load and repeat an ending's effects. To return to a point before such an outcome, keep a save from before meeting its prerequisites.

The dialogue browser offers a native greeting or an eligible authored replay entry. Availability depends on the actor, conversation and current save. In the command preview, read the listed effects and recovery information before running a console command.
