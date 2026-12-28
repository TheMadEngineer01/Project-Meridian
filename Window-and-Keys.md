# Window, keys and exploration

## Open and navigate

Press **Ctrl+F8** or both controller stick buttons together. The on-screen launcher also opens Reforged. Close the window to return control to Deadfire. Minimize keeps the current page and pending edits in the header. Use **+** to reopen it. Maximize fits the current game view. Double-click the title bar to switch between maximized and restored bounds.

Use the sidebar to filter sections. Press Enter or the arrow beside the search box for a toolkit search. Escape clears the search.

Open a section or a page within **Captain’s tools** or **Toolkit**. Select **+** beside **Favorites** or press **Insert** to pin the page. Repeat with **−** or Insert to unpin it. Wide windows also have a pin on each section row. **Favorites** hides unpinned sections except the current one. **Home** focuses the first visible pinned tool. Use the arrows to move and Enter to open a page. These shortcuts are inactive while typing or editing keys. Pins remember which page to open across restarts and language changes. They never store a target, a search term or a pending action.

The bottom panel shows help for the hovered or focused control. Scroll inside that panel for longer explanations.

**Window settings** contains language, window size, text and interface scales, the native game interface control and key assignments. The **English** button changes only the toolkit language. **Reset window layout** restores the toolkit size, position and scales. **Restore native interface** returns Deadfire’s panels to their original scale. Native interface presets last for this session. Small screens may limit the effective scale. Independent controls let you increase toolkit text without changing the whole game.

## Change or recover the menu shortcut

Open **Window settings** and select **Open or close Reforged**. Press the new combination, then confirm. Use F1 through F12, or a letter or top-row digit with Ctrl, Alt or Shift. Match the configured modifiers exactly. Escape cancels capture. Another mod or the operating system may reserve a combination even if Deadfire has no conflict. **Reset menu key to Ctrl+F8** changes the menu shortcut alone.

To recover the menu with the game closed, open the file under the game directory.

| Loader | File |
| --- | --- |
| BepInEx standalone | `BepInEx/config/ReforgedProfiles/CaptainKeys.xml` |
| Unity Mod Manager standalone | `Mods/UnityConsoleReforged/ReforgedProfiles/CaptainKeys.xml` |
| Coexistence | `BepInEx/config/ReforgedProfiles/CaptainKeys.xml` |

Back up the file. Edit **only** the `Menu` attribute on the existing `CaptainKeys` element, for example `Menu="Ctrl+Shift+F9"`. For a menu-only reset use `Menu="Ctrl+F8"` or remove just that attribute. Keep all other attributes intact. After saving, launch the game again. If the file does not exist, the default is Ctrl+F8. A minimal new file for a different key looks like this.

```xml
<CaptainKeys format="1" Menu="Ctrl+Shift+F9" />
```

Unknown or malformed key values fall back to defaults. Correct a malformed XML document with the game closed. The toolkit preserves unreadable files so you can recover their other settings. In coexistence, BepInEx hosts the toolkit.

## Gameplay shortcuts

Gameplay shortcuts are separate from the menu binding. Turn them on in **Window settings**. Unless overridden, the first nine actions use Ctrl+Alt and the digit from the active gameplay profile. For each action you can record a replacement, clear it or return to the profile digit. Fog and Combat start unbound. A custom binding applies across profiles. Conflicts may disable a shortcut. Finish text entry before using shortcuts. Existing review steps still apply.

## Exploration and camera

Open **Captain’s tools → Exploration and camera**. These options start off or at native values. Select free party members in a local area outside battle. Close Reforged and unpause. Keyboard and area-map walking are unavailable during dialogue, scripted scenes, Trial of Iron or active controller input.

- **Remember Walk Toggle** starts off. When enabled, it remembers each selected member’s last use of Deadfire’s **Walk Toggle** and restores walking or running after loading, outside combat. The choice stays on this PC and applies even to older saves in the same campaign. It changes neither your saves nor your key bindings.
- **Walk** uses either Ctrl+Alt+WASD or Ctrl+Alt+IJKL relative to the camera. Release the keys to stop. An exclamation mark indicates unavailable keys. Select another layout or change a conflicting binding.
- **Area map** uses Ctrl+Shift+right click on visible, reachable ground at the current level. A valid click closes the map and requests ordinary selected-party pathfinding. Blocked and unsupported routes may be declined. This command does not teleport the party or initiate map travel.
- **Follow selected walkers** uses Deadfire’s own camera follow for these walking commands. Manual camera movement returns control to you. A camera already following before the command remains under the game’s control.
- **World map speed** adjusts player travel speed. Weather and terrain still matter. A shorter journey may consume fewer supplies.
- **Turn-based stride** changes the party’s stride for subsequent turn-based encounters. Set it outside combat.
- **Measure camera motion** records a short sample while the toolkit is closed. Frame intervals, movement and zoom steps help distinguish long frames from camera motion. A direction reversal may be intentional. This tool does not tune camera springs or zoom limits.

Reset these session controls separately from game time and gameplay-profile speed preferences.

## What was checked

The toolkit pages were opened on Windows using both GOG and Steam installations. Geometry calculations covered small and wide displays, including high text and interface scales. Physical controller models, Steam Input profiles, every language and every display size have not each been tested together. The game remains responsible for camera tracking and pathfinding. The walking commands, transitions, world-map rates and turn-based movement were checked against the game’s code. Their behavior across all areas and party formations remains unverified. Use a separate save when trying new travel settings.

The camera sample measures frame intervals and camera movement. It cannot determine how long a voiced conversation takes to respond, or whether a long frame came from the camera itself. Dialogue rules, controller focus and response order are still subject to the current conversation and the game’s own input handling.

[User guide](User-Guide.md) · [Save recovery](Save-Recovery.md) · [Contents](README.md)
