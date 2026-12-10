# Compatibility

Unity Console: Reforged v1.0.0 ships the runtime qualified under the internal v0.1.0 designation. It targets the Windows x64 Mono builds of Pillars of Eternity II: Deadfire shown below. Use BepInEx 5.4.23.6 and Unity Mod Manager 0.33.4. When using both loaders, follow the install-order steps in **Coexistence.md** so BepInEx owns native startup and the Reforged bridge starts the UMM manager. [Release version notes](Release-Version.md)

| Loader path | GOG 5.1.0.266636 | Steam 5.1.0.266523 |
| --- | --- | --- |
| BepInEx standalone | Live title pass | Live title pass |
| BepInEx first, then UMM DoorstopProxy | Live coexistence pass | Live coexistence pass |
| UMM DoorstopProxy first, then BepInEx | Live coexistence pass | Live coexistence pass |
| UMM DoorstopProxy standalone | Stock UMM passed a live title, copied-save load, and overlay check | Stock UMM passed a Steam Offline Mode client launch, plus a save-load and overlay check |

The passing coexistence runs opened one Reforged window under one manager and one shared Harmony assembly. On both storefront builds, stock UMM launched with an empty Mods folder and again with Reforged 0.1.0 as the only mod.

Live checks used isolated settings and copied saves. The Steam feature checks used the installed Steam executable with the client closed. The separate launch through the Steam client used Offline Mode and reached the native title with one Reforged instance. Online Steam operation and Steam Cloud synchronization were outside qualification. Reforged's in-game cheat and achievement controls were tested independently with local saves. Actual achievement delivery to Steam or GOG services is unverified.

Keyboard and controller input integration was verified in active real-time-with-pause and turn-based combat on both builds with synthetic keyboard and simulated gamepad input through Deadfire's native routes. Physical controller models, remapping profiles, and Steam Input configurations are outside that evidence. Standalone UMM was verified with the stock manager and Reforged as the only mod. The mixed setup shares HarmonyX, so arbitrary combinations of third-party mods are outside qualification.

The supported game and loader combinations appear in the table. Source compilation was reproduced using both game reference sets. The runtime evidence covers the live paths described above. The travel catalogue and authored coordinates received a separate data audit. Live arrival and recovery checks used representative routes. Check the [user guide](User-Guide.md) for native story movement, the withheld Vailian Trading Company upper landing, and conditions that affect availability.

Overlay performance was sampled on one Windows host in a single scene at 2560×1440, using 300-frame windows. The measurements apply to that scene and host. Other systems, graphics settings, scenes, and mod loads can produce different results.

The Windows packages contain the Reforged runtime and its documentation. Install your chosen loader separately. Operating systems, builds, and loader versions outside the table are unqualified. The source archive has its own build guide and local reference requirements.
