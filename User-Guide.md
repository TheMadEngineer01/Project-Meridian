# Using Unity Console: Reforged

Press **Ctrl+F8** to open or close Reforged. On a controller, press both stick buttons together. Drag the title bar with the mouse or select **Move Window** with the controller. The position and opacity settings work on the main menu and during play. Hover or focus a control for help. Closing with the **X** returns input to Deadfire.

| Menu | What you can do |
| --- | --- |
| Party | Edit character stats, skills, abilities, appearance, class, subclass, party roster, and Ranger companions. Manage health, afflictions, resources, and optional party healing. |
| Inventory and Enchantments | Search by item name or category, choose the exact item, and enter a quantity or use the quantity steps. Manage currency, reputation, crafting and equipment. Inspect modifiers, enchantment choices, Soulbound progress, and grimoire spells. |
| Ship | Manage vessels, gear, provisions, crew health, Sailor Tales, training, ranks and supply capacity. Useful crew and supply actions are available in port and at sea. Boarding recovery previews eligible allies, crew, and neutral characters in the current battle. |
| Travel | Browse areas by developer ID and display name. Select the named entrance on maps with multiple destinations. Manage map visibility, movement, time, and navigation. |
| Story | Inspect quest state and authored endings, browse eligible dialogue, edit globals and game rules, or run a console command. Cheats and achievement reporting have separate controls. |

## Preview and recovery

The preview shows the affected target, planned changes, and the available recovery. Use **Cancel** to keep the starting state. **Undo** reverses supported live edits while the affected state still matches. **Restore checkpoint** loads the earlier native save and discards progress made after it. If the target changes while a preview is open, return to the action and review the new preview.

## Character and equipment

An eligible Watcher can use **Party → Edit → Change class** after earning level 2 on a settled local map. When adding Ranger, select the companion along with the class and subclass, then finish Deadfire's Level Up draft. Reforged pauses saving during the draft. Cancelling reloads the pre-edit checkpoint. Ghost Heart receives its companion as an ability to cast in combat.

Use **Party → Edit Character → Automatic party healing**, select **Preview Edit**, and choose **Apply** to enable periodic healing for injured, conscious members of the active primary party during eligible, unpaused combat. Closing Reforged leaves healing enabled for the current game session. To stop it, reopen Reforged, return to **Automatic party healing**, and apply the preview that changes **Enabled** to **Disabled**. Replacing the player session also clears the setting. Healing waits during loading, cutscenes, and conversations.

The item browser combines text search with item selection and category filters. You can type a quantity or step it by 1, 100, or 1,000. Check the selected item and resulting stash count before applying an addition or removal. **Add both branches** appears where Reforged can preview two compatible enchantment branches on the selected item. The preview lists the exact item and modifier changes. **Export item template** writes a game-data override based on the original item definition, for Deadfire to read on startup.

## Ships and travel

**Heal Entire Crew** shows the injured living crew, including reserves. In port, click that button to apply the displayed crew preview. At sea, confirm in the preview window. Training includes the selected sailor and whole-crew actions. Supply limits can be raised or lowered for ammunition, medicine, and repair supplies. The minimum is the quantity already aboard.

Before choosing **Close to Board**, use **Save Pre-Boarding Checkpoint** while sailing safely. During the battle, **Restore Allies & Neutrals** previews eligible unconscious, hurt, and afflicted characters according to Deadfire's current relationships. Use Deadfire's **Load Game** menu to return to the pre-boarding checkpoint if needed.

Travel shows both the developer area ID and the map's display name where available. Check the entrance label before confirming. For example, the two Hanging Sepulchers entrances lead to distinct arrival points.

An authored scene can move the party after the game selects an entrance. On the first Queen's Berth visit, Deadfire's dock introduction can bring the party to Kaoha. If Reforged reports that it could not confirm the entrance, you can load the pre-travel checkpoint. The Vailian Trading Company ground entrance and the named house entrance were verified after the introduction. The Vailian Trading Company upper entrance is unavailable in the travel picker.

## Story and rules

Use **Story → Achievements** to set cheat mode and achievement reporting separately. **IRoll20s** controls cheat mode. Deadfire's achievement service retains awards it already recorded. New Game contains the initial Expert Mode, Trial of Iron, Magran's Fires and Berath's Blessings settings. In session, the Rules tab can show Trial of Iron status and offers applicable Expert and Wael controls alongside difficulty and scaling.

The quest editor uses endings and addenda authored for the selected quest. An ending tied to a quest node uses Deadfire's transition and scripts when that node is the only eligible next state. If the game has several possible transitions or the ending's prerequisites have yet to be met, use **Evaluate quest** or finish the prerequisites in play. Deadfire can evaluate completed prerequisites again during load and repeat an ending's effects. To return to a point before such an outcome, keep a save from before meeting its prerequisites.

The dialogue browser offers a native greeting or an eligible authored replay entry. Availability depends on the actor, conversation and current save. In the command preview, read the listed effects and recovery information before running a console command.
