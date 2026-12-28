# Protecting and recovering a save

[User guide](User-Guide.md) · [Installation and removal](Installation.md) · [Troubleshooting](Troubleshooting.md)

**If something went wrong, stop before making another edit.** Keep your last known good save. If the game still permits saving and you want to preserve your current playthrough, use a different slot before loading an earlier one.

## Choose the least disruptive recovery

| What happened | What to do |
| --- | --- |
| A preview is still open | Choose **Cancel**. If a target changed while you were reading, select it again and review a fresh preview. |
| You just applied an edit | Look on the same page for **Undo**, **Undo live edit** or a named undo. Check the target and result. A changed item, score or character can invalidate the undo. |
| An edit created a checkpoint | Use **Restore checkpoint** on the relevant page, check the destination and confirm. **This replaces your current game with the earlier save. All later progress is lost.** |
| There is no restore button, or the session changed | Use Deadfire’s **Load Game**. Match the playthrough, action, area and time. An older checkpoint can still appear here. |
| The checkpoint is missing, damaged or too recent | Return to an independent save from before the change. Keep both copies until the recovered game loads and the expected state is present. |
| You changed settings or exported an item | Review [settings and exported files](#settings-and-exported-files). These can survive a save reload. |

Undo has a limited scope. For example, an inventory undo can reverse a supported stash change while the same copies still match. It cannot rewind a quest, a battle or a completed purchase. Removing Reforged leaves edits already written to saves in place.

## Make an independent backup

1. Save in a new named slot before changing progression, party size, formations, travel, quests or rules. Wait for saving to finish. For a branching quest, keep a save from **before meeting the prerequisites**.
2. Exit Deadfire. In Windows, open **Saved Games → Pillars of Eternity II** in your user folder, or the equivalent redirected location. Copy the save folder to a separate location outside the game and cloud sync folders. Keep the original in place. Back up profiles and configuration separately.
3. Work from a different slot. After a change, save in another slot, reload and check the actual roster, character, item quantity or journal entry. Keep your earlier backup.

To recover from the external copy, close Deadfire and preserve the entire current save folder separately first. Copy the required `.savegame` file back to the active save folder. If the same filename is already present, keep that version safely backed up before replacing it. Relaunch and select the restored entry in **Load Game**. If a cloud client reports a conflict, verify the files and dates before choosing a copy. Storefront synchronization is outside the tested scope.

## Checkpoint limits

Reforged writes a separate Deadfire user save for actions that say they create a checkpoint. Wait for completion. A checkpoint can be unavailable while loading, saving, travelling, in combat, in a cutscene or conversation, or under Trial of Iron. Wait for ordinary gameplay to resume. Keep Trial of Iron’s single-save restrictions in mind when deciding whether to make an edit.

If a checkpoint cannot be verified, check the playthrough and save location. Avoid moving or editing the file. If a verified restore fails, use **Load Game** to select a known good save. When you have several checkpoints, identify the intended action and time carefully.

### Ranger retraining

Cancelling the Reforged preview leaves the character unchanged. After applying a Ranger change, Deadfire opens its own progression draft and saving pauses. Complete the draft or let cancellation restore the pre-edit checkpoint. If recovery stalls or saving stays paused, restore the pre-edit save through **Party → Edit Character → Restore checkpoint** where available, or use **Load Game**. Verify the class, subclass and companion before continuing.

### Returning to a standard party

Keep Reforged installed for these steps. Ranger animals use separate slots.

1. Use Deadfire’s party manager to bench companions until the Watcher and other primary members total five or fewer. Accept the roster.
2. Close party management. In **Toolkit → Party size**, select **Choose five → Preview party limit → Confirm**.
3. Check the formation. Save in a new slot and reload it with Reforged still present. Verify the roster in game. Save cards display only five portraits even with more members.
4. Once the standard party loads correctly, exit and follow the [removal instructions](Installation.md). If the roster or formation cannot be recovered, return to your independent backup from before expansion.

### Boarding, travel and story

- **Boarding** — While safely sailing, select **Ship → Save Pre-Boarding Checkpoint**. Return through **Load Game** if the battle goes wrong. In port, **Heal Entire Crew** acts immediately on the displayed preview.
- **Travel** — Let any arrival scene finish. If you ended up at the wrong entrance or the transition could not be confirmed, use the pre-travel checkpoint.
- **Story** — Deadfire can evaluate quest conditions again during a reload. If an outcome repeats, choose an earlier save from before those conditions were met. Disabling dialogue adjustments affects future checks. Reporting changes cannot revoke recorded achievements.

## Settings and exported files

- **Gameplay settings** — Use **Toolkit → Gameplay profiles → Preview native defaults** and review the differences before **Apply & save**. This changes rules going forward. Previously awarded XP, items and choices remain. Keep a copy of custom profiles before removing files.
- **Automatic party healing** — Closing the overlay keeps healing active. To stop it, choose **Party → Edit Character → Automatic party healing → Disable automatic healing → Preview Edit → Apply**.
- **Exported items** — An unchanged template can be removed with the available inventory **Undo**. Otherwise exit Deadfire, back up and move only the matching `Item-<ID>.gamedatabundle` out of `PillarsOfEternityII_Data/override/UnityConsoleReforged/`, then relaunch. Keep other overrides in place.

[Controls and examples](User-Guide.md) · [Known limits](Compatibility.md) · [Using both loaders](Coexistence.md)

## Session changes and irreversible actions

Check the text on each confirmation. A native save can protect an inventory or loadout change. An action in active combat cannot create that save. Return to a pre-combat save if you need to undo enemy deaths. Clearing eligible merchandise can permanently remove the option to buy it back. Turning cleanup off only affects future sales. A local save cannot undo a storefront award.

Keep the .loadout files and character drafts you export with the correct playthrough. An outfit refers to the exact owned items in that save. Back up ReforgedProfiles before changing loader arrangements.
