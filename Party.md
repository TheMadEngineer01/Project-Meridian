# Party, conversations and exploration

## Protect your playthrough

Keep a separate manual save before changing the roster, rebuilding a character or trying a dialogue option. A Reforged checkpoint is a save of the entire game. **Restoring it discards everything that happened after it was made.** Give Deadfire time to finish saving. If the save cannot be verified, the protected edit stops.

For a character change, open **Party → Edit Character**. Use the first pair of arrows to select the active character, then the field arrows to find the setting. For a list, enter part of the name and use the choice arrows. Clear your filter and use an arrow to browse all available choices. Check the character and the new value under **Preview Edit**, then choose **Confirm** or **Cancel**.

**Undo last edit** is available for some changes while the affected value still matches. **Restore checkpoint** loads the pre-edit save. If you have reloaded or switched sessions, use Deadfire’s Load menu to find the earlier save by label and time.

## Party size and reserves

1. In ordinary gameplay, open **Toolkit → Party size**. Choose a primary limit from five through fourteen. Preview and confirm.
2. Open Deadfire’s party manager. You can also reach it through **Party → Edit Character → Manage party roster**. Choose available recruits there. Capacity alone does not recruit a companion.
3. Check the lower row of portraits before accepting the roster. Animal companions such as Ishiza have a separate bond and do not consume a primary slot.
4. To return to a smaller party, bench the extra members first. Before removing Reforged, return to five or fewer primaries, reset the limit to five, save separately and reload that save.

Expanded parties are experimental. Keep your original five-member save. Scripted rosters, challenges, small screens, crowded formations and transitions can constrain larger parties.

Select the Watcher and **Reserve experience** to let each inactive primary receive the game’s own percentage of the same future XP award. A higher-level reserve may receive a different percentage. The switch lasts for the session and grants no back pay.

## Changing or saving a build

- **Change class** replaces one class. **Change subclass** offers compatible alternatives for an existing class. The character must be active, conscious and have earned enough XP for level 2. Wait until combat ends and close other game windows. A duplicate class or an incompatible or hidden subclass is excluded.
- A custom class or subclass on an eligible companion, sidekick or hire switches that actor to manual advancement. A bonded companion must retain the Ranger class and original animal. Only compatible changes outside that bond are offered. The Watcher has separate Ranger options. **Retrain current class** keeps the character’s current class path.
- Complete the native level-up screens. For guarded changes, saving pauses until the draft is accepted or its checkpoint is restored. Canceling a guarded draft can reload the entire checkpoint. Before continuing, review the original character, abilities, skills, proficiencies and equipment. Keep the manual save until you have reloaded and checked the new build. Custom rebuilds are experimental, especially for multiclass and story companions.
- On a supported creation or level-up page, **Party → Edit points** edits the current draft. Release an active or passive skill selection before spending that point elsewhere. Ability and proficiency choices stay within the current page’s allocation. Finish the draft in Deadfire.
- **Learn ability** offers eligible progression abilities. **Remove learned ability** is limited to grants made here in this session and excludes protected or dependent abilities. For a complete redistribution, use the native retraining screens.
- **Portable build → Export current build** records base attributes, skill ranks, class choices and eligible ability references in a `Build-*.ucrbuild` file under `ReforgedProfiles` beside your configuration. Leave its filename intact. For another compatible playthrough, place it in that configuration’s `ReforgedProfiles` folder. Select the recipient and look for **Import** under **Portable build**. Review each difference before confirming.
- Imports require compatible game build, level, race, subrace, culture, background and skill catalogue. A supported class or subclass change is a separate step. Finish native retraining and open the file again to review ranks and available abilities one at a time. Attribute, active skill and passive skill totals must match separately. An entry marked **×** explains why a recognized file has no applicable change. It cannot be applied. Keep the original filename and use a regular file, up to 32 KiB. The list checks up to 128 matching files. Templates grant no equipment, story progress or identity changes. Ability references must still meet the recipient’s conditions.

For a missing subclass, enter its exact name in **Change subclass** and use an arrow. If Deadfire rejects the pairing, read the reason below the editor. A named companion retains their Ranger bond. Close active abilities before trying to retrain.

## Health, effects and equipment

**Inspect effects** searches active effects by name or source. Review the source when known, duration at inspection, stack count and protection. Confirming toggles a favorite for the session. Use **Effect duration** to shorten or lengthen an eligible running timer by six seconds. Keep the timer between one second and ten minutes. Undo depends on the same live timer. Stacked, permanent or source-bound effects have additional restrictions. Use the separate **Remove effect** field for eligible standalone ailments. Equipment and linked effects remain tied to their source. Base attributes and allocated skill ranks can differ from the values shown with modifiers.

**Godlike headgear** enables the selected Godlike’s unlocked head slot for the session. Equip the item through Deadfire. Some helmets can clip. **Remove the helmet before disabling the option or uninstalling.**

Select the Watcher for **Rest and lodging** or the independent **After combat** switches. Rest uses the game’s own choices, costs and location rules. At an eligible inn, view the rooms, close the shop and stay nearby. Review a previously seen room, its bonus and price before booking. The inn still checks availability and charges for the stay. Enable recovery before a fight. After an observed fight ends, resume play in the same area. Eligible conscious party members can recover new ordinary damage injuries, per-encounter ability charges, spell casts, Empower or class resources. Existing wounds, scripted effects, item charges and timed cooldowns are excluded. A scene change or prolonged interruption can skip the recovery.

**Companion recovery** can create a whole-party checkpoint while a companion is alive. For a narrow experimental alternative, select **Save and watch this companion** before a fight. After a witnessed permanent combat death, select the Watcher on that map without touching the body. Recovery requires the original actor and roster identity, unchanged equipment, XP and quests, an intact pre-loss save and no unrelated global changes. Bond loss, missing bodies and scripted or ambiguous deaths are excluded. No companion is cloned and no quest is replayed.

If individual recovery cannot be verified, allow checkpoint restoration to finish. If blocked or uncertain, load the **pre-loss** save in Deadfire. This restores the earlier state of the entire party and discards later progress. Never rely on individual recovery as your only backup.

## Conversations

Open **Captain’s tools → Conversation rules**. Enable **Show response requirements** before talking. The list reflects the game’s most recently observed conditional responses. **Available** means the game listed and accepted the check, **Disabled** means a listed response failed, and **Not listed** means a checked response was absent from the list. **Authored condition** indicates that the editor cannot summarize it reliably. A missing observation says nothing about whether another branch exists.

**Preview direct effects (spoilers)** is off by default. Turn it on separately, then open Conversation rules while the game is offering dialogue responses. Match the numbers to the game’s choices. An arrow points from the companion whose opinion can change to the person they judge. “Both in active party” marks a participation requirement. A topic may draw different reactions from different companions.

The numbers show the base points written into a response for approval, disposition or faction reputation. They do not guarantee a final score, rank or available response. **Unknown effect** means a result could not be established from the response alone. A known result can appear alongside an unknown one. The preview never runs scripts, checks conditions, follows later branches or selects a response.

Leave the other switches off for observation alone. The independent pass switches cover individual positive Watcher skill, attribute, class, subclass, race and background checks. They leave the Watcher’s identity intact. Mixed conditions, payments, required items, speakers and quest gates still apply. **Adjusted** identifies a supported check affected by a rule. The separate **Toolkit → Banter & dialogue** settings can lower eligible numeric targets by one to three points. Reset each group where you enabled it. Disabling a switch leaves the consequences of dialogue choices already made in place.

**Banter Booster** and **All Companion Comments** depend on eligible speakers and authored conditions. **Include nearby reserve companions in eligible comments** permits a recruited, conscious and nonhostile reserve actor who is physically present to contribute a permitted script-free line. Other story checks still apply. The after-rest switch improves one eligible roll after resting. A conversation can still be silent. **Recover missing text from one local match** uses an unambiguous matching entry in the installed game language. It cannot create missing audio or replay a scene.

## Discovery and locks

In **Captain’s tools → Discovery and locks**, enable an extra pause for traps or for other hidden objects. Deadfire’s own pauses remain active. If both events still pause play, check the game’s auto-pause settings. **Match the slowest party pace outside combat** limits exploration movement while the switch is active.

Use **Inspect nearby locks and ownership** near a visible, detected object. The results show the party’s native trap-avoidance preference and nearby ownership warnings or lock requirements for the Watcher. A warning does not predict witnesses or scripted consequences. Inspecting leaves the object untouched. Use the game directly or check the [eligible field actions](Captain.md#field-actions-and-camera). **Open the native stash** requires ordinary access to the inventory window.

[User guide](User-Guide.md) · [Save recovery](Save-Recovery.md) · [Contents](README.md)
