# What the tests covered

These results describe Unity Console: Reforged 2.0.0 for Deadfire on Windows x64. Start with the [compatibility table](Compatibility.md) for game and loader versions. The examples below explain where a result came from and how far it applies.

## Reading the results

| Check | What it established |
| --- | --- |
| Reproducible builds | Four DLLs built against each storefront’s references matched the corresponding release files. [Build instructions](Building.md) |
| Startup | Both standalone loaders and both combined installation orders reached the overlay with one host on both storefronts. |
| Input and combat | Selected encounters covered real-time with pause and turn-based controls. Simulated input exercised overlay capture, handoff and cancellation. Individual devices and Steam Input remain unverified. |
| Saves and recovery | Selected edits were checked against native saves, reloads, Undo or checkpoint recovery. These checks cannot predict how every modded or long-running save will behave. |
| Conversation and travel catalogues | Checks of installed content covered far more routes than the gameplay tests. Counts describe available entries. The game decides which ones can fire in a given session. |

### A travel example

Two entrances to the Bathhouse led to positions about 28 game units apart. That distinction is why the [travel picker](User-Guide.md#travel-by-entrance) lists entrances separately. It also shows the limit of counting routes in a file. Confirming a landing requires travelling there and observing what the game does next.

## Boarding and shutdown

In nine ship scenarios on GOG with BepInEx, six with Reforged and three without it, **all nine failed the diagnostic check**. The native ship bearing display logged a null-reference exception in every run. Effect cleanup errors also occurred with Reforged absent. One turn-based run reported a separate exception after the Reforged host stopped. That exception did not recur and its cause remains unresolved.

The selected gameplay and comparison steps completed. All nine processes exited normally with code zero and the protected files were restored. A normal exit and a clean log are separate checks. If a ship encounter interrupts play or prevents recovery, preserve a separate save and follow the [troubleshooting guide](Troubleshooting.md).

## Frame times

Six launches produced **30,600 focused frame samples** on GOG 5.1.0.266636 with BepInEx 5.4.23.6 at 1152 × 648, windowed with VSync enabled. The checks used the title screen and the same opening save. The reference also ran Reforged, so this comparison cannot tell you the cost of installing the mod over an unmodified game.

After repeatedly opening and closing the overlay, the change in 95th-percentile frame time varied across three matched pairs. A positive value means the slower frames took longer. The 95th percentile is the time within which 95% of sampled frames completed.

| Launch pair | First round | Second round |
| --- | ---: | ---: |
| First | +0.689 ms | −1.253 ms |
| Second | +3.373 ms | +5.667 ms |
| Follow-up after waiting for lower background load | +0.390 ms | +0.111 ms |

The second pair warranted investigation. The initial measurements included eight Unity frame intervals over 50 ms. The follow-up recorded none over 50 ms and did not reproduce the repeated increase. The cause of the initial spikes remains uncertain. These measurements cover short, controlled intervals. They do not establish a frame-rate guarantee for a campaign, a crowded encounter, Steam or another resolution.

[Compatibility](Compatibility.md) · [Save recovery](Save-Recovery.md) · [Home](README.md)
