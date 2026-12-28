# Downloads and checksums

**Unity Console: Reforged — The Captain’s Toolkit 5.1.0** · [Releases](https://github.com/TheMadEngineer01/Project-Meridian/releases) · [Installation](Installation.md)

Download one of the BepInEx, UMM or Coexistence ZIPs. Developers can use the separate Source ZIP. Look for **5.1.0** on the release and in the overlay. The four-part managed file version is **5.1.0.0**. Both supported storefronts use the same downloads.

Compare the complete archive with its entry in the release’s `SHA256SUMS.txt` before opening it. For example, in Windows Terminal run `certutil -hashfile Unity-Console-Reforged-5.1.0-UMM.zip SHA256` from the download folder for UMM. If the value differs, do not install it. Fetch a fresh copy from the project release.

| Managed component | SHA-256 |
| --- | --- |
| `BepInEx/UnityConsole.Reforged.dll` | `657477848EA18402E6E511ADC1DC40EB5CD4C96B75B5DC99CA3617A63FD9505B` |
| `UmmBridge/UnityConsole.Reforged.UmmBridge.dll` | `B1456108F7EDCC498DBD81E63E31408FE2179FB394E363D2035850BA5C07BF0F` |
| `UmmCoexistence/UnityConsole.Reforged.UMM.dll` | `9BD6BC7C257C0901F2E1D6635C1AB096BD26AC38920E453F234FDF57EA69665D` |
| `UmmDirect/UnityConsole.Reforged.UMM.dll` | `9319D2B51C740A95C27586307FC134AB6B739D367AC707476648E6722D08A5EF` |

Both UMM variants install under the same filename. The direct variant owns the overlay. The coexistence variant delegates to BepInEx. Use the archive for your setup. [Build instructions](Building.md)
