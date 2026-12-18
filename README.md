# Unity Console: Reforged

**Pillars of Eternity II: Deadfire** · Windows x64 · [Version 2.0.0](https://github.com/TheMadEngineer01/Project-Meridian/releases/tag/v2.0.0) · Maintained by **The Mad Engineer**

Edit a party member, find a particular weapon, tend to your crew or choose a dungeon entrance by name. Reforged puts those tools inside Deadfire. Hover over a control or focus it to read the help, then review the proposed change before applying it.

## Choose one download

Install your loader separately. Use the same Reforged download for **GOG 5.1.0.266636** and **Steam 5.1.0.266523** on Windows x64 Mono.

| Your setup | Download | Setup guide |
| --- | --- | --- |
| BepInEx 5.4.23.6 only | [BepInEx ZIP](https://github.com/TheMadEngineer01/Project-Meridian/releases/download/v2.0.0/Unity-Console-Reforged-2.0.0-BepInEx.zip) | [Install the plugin](Installation.md#bepinex-alone) |
| Unity Mod Manager 0.33.4 only | [UMM ZIP](https://github.com/TheMadEngineer01/Project-Meridian/releases/download/v2.0.0/Unity-Console-Reforged-2.0.0-UMM.zip) | [Install with DoorstopProxy](Installation.md#umm-alone) |
| Both loaders | [Coexistence ZIP](https://github.com/TheMadEngineer01/Project-Meridian/releases/download/v2.0.0/Unity-Console-Reforged-2.0.0-Coexistence.zip) | [Configure a single host](Coexistence.md) |

**Using both loaders?** The combined download includes a different UMM entry. Stacking the two standalone downloads can load conflicting components.

[Player guide](User-Guide.md) · [Check your download](Release-Version.md) · [Release notes](CHANGELOG.md) · [Compatibility and known limits](Compatibility.md) · [Troubleshooting](Troubleshooting.md)

## First session

1. Back up your saves. Open Reforged with **Ctrl+F8** or press **both controller stick buttons together**. At the main menu, use **Toolkit → Appearance & language** to adjust the window or choose a language.
2. Load a copy of a save. Open **Inventory**, search for an item and preview a quantity change. Check the target and quantity, then choose **Cancel** to leave the inventory untouched.
3. Before applying any edit, check what recovery is available. **Undo** depends on the action and current state. Loading a checkpoint discards progress made since that save. [Read the save and recovery guide](Save-Recovery.md).

![The Reforged Toolkit during play, with appearance, catalogue, party, dialogue, exploration, combat, profile and shortcut controls](docs/images/01-Reforged-Toolkit.png)

## Find a tool

| I want to… | Start here |
| --- | --- |
| Edit an attribute, compare current and maximum HP or stop automatic healing | [Character and equipment](User-Guide.md#character-and-equipment) |
| Take a larger party into the field | [Experimental party size](User-Guide.md#party-size) |
| Find an item, change an enchantment or restore resources | [Inventory](User-Guide.md#inventory-and-reputation) · [Enchantments](User-Guide.md#enchantments) · [Resources](User-Guide.md#reading-health-and-restoring-resources) |
| Manage the crew or choose between two entrances to the same area | [Ships and travel](User-Guide.md#ships-and-travel) |
| Preview changes to quests, dialogue, global values or local achievement reporting | [Story and rules](User-Guide.md#story-and-rules) |
| Use a preset or set up shortcut keys | [Profiles and shortcuts](User-Guide.md#profiles-shortcuts-and-rules) |
| Hear more from companions without skipping story conditions | [Banter and companion comments](Compatibility.md#companion-dialogue) |
| Adjust the interface or check an XML translation | [Languages and translation](Localization.md) |
| Switch loaders or safely remove Reforged | [Installation and removal](Installation.md#bepinex-alone) |

**Before expanding a party**, keep a separate save with five or fewer primary characters. The experimental cap is 14 primaries. Ranger animals use separate slots. For 14 actors including Ishiza, choose 13 primaries including Maia. Bench extra characters and verify a new save before removing Reforged.

## Source and credits

[Download the release source](https://github.com/TheMadEngineer01/Project-Meridian/releases/download/v2.0.0/Unity-Console-Reforged-2.0.0-Source.zip) · [Build instructions](Building.md) · [License](LICENSE) · [Credits and notices](NOTICE.md)

TheHologram created Unity Console and its Deadfire edition. shadowglaze uploaded the original Deadfire release. Reforged is an independent modernization by The Mad Engineer. Reforged contributions use the BSD 3-Clause license. Historical material retains its original terms. OpenAI Codex assisted with development, verification, localization and documentation.
