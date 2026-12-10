# Unity Console: Reforged

Unity Console: Reforged is a single-player mod for Pillars of Eternity II: Deadfire. Its in-game overlay provides character and party edits, item and equipment management, ship and crew controls, named travel entrances, and quest and dialogue tools. Gameplay changes use previews and offer Undo or native save checkpoints where applicable.

**v1.0.0 is the initial public release.** It ships the exact runtime and loader metadata qualified under the internal v0.1.0 designation. BepInEx and Unity Mod Manager therefore report Reforged as `0.1.0`. The [release version notes](Release-Version.md) explain the remaining version displays.

Use the release asset for your loader setup. The Windows x64 builds tested were GOG 5.1.0.266636 and Steam 5.1.0.266523. The supported loaders are BepInEx 5.4.23.6 and Unity Mod Manager 0.33.4 DoorstopProxy, alone or in the documented coexistence configuration.

- [Installation, migration, and removal](Installation.md)
- [Using both loaders](Coexistence.md)
- [Controls and save recovery](User-Guide.md)
- [Compatibility and known limitations](Compatibility.md)
- [v1.0.0 release notes](CHANGELOG.md)
- [Reproducing the release build](Building.md)

The repository contains the Reforged source and its declarative MSBuild project. Provide your own installed Deadfire assemblies and the documented loader references. Installers and game assets are supplied through their respective sources.

TheHologram created the original Unity Console. Shadowglaze uploaded its Deadfire release. Reforged is a separate modernization. Reforged contributions use BSD 3-Clause and the historical notices retain their original terms. [License](LICENSE) · [Credits and notices](NOTICE.md)
