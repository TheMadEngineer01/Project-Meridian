# Downloads and checksums

**Unity Console: Reforged 2.0.0** · [GitHub release](https://github.com/TheMadEngineer01/Project-Meridian/releases/tag/v2.0.0)

Both [supported builds of Deadfire](Compatibility.md) use the same downloads. Pick **one** installation archive for your loader setup. The loader and overlay show **2.0.0**. Windows can show the four-part assembly and file version **2.0.0.0**.

| Download | What it contains |
| --- | --- |
| [Unity-Console-Reforged-2.0.0-BepInEx.zip](https://github.com/TheMadEngineer01/Project-Meridian/releases/download/v2.0.0/Unity-Console-Reforged-2.0.0-BepInEx.zip) | Reforged plugin and language packs for BepInEx 5.4.23.6 |
| [Unity-Console-Reforged-2.0.0-UMM.zip](https://github.com/TheMadEngineer01/Project-Meridian/releases/download/v2.0.0/Unity-Console-Reforged-2.0.0-UMM.zip) | Standalone UMM host, manifest and language packs for UMM 0.33.4 with DoorstopProxy |
| [Unity-Console-Reforged-2.0.0-Coexistence.zip](https://github.com/TheMadEngineer01/Project-Meridian/releases/download/v2.0.0/Unity-Console-Reforged-2.0.0-Coexistence.zip) | BepInEx host and language packs, bridge, opt-in file and UMM entry for [both loaders](Coexistence.md) |
| [Unity-Console-Reforged-2.0.0-Source.zip](https://github.com/TheMadEngineer01/Project-Meridian/releases/download/v2.0.0/Unity-Console-Reforged-2.0.0-Source.zip) | C# sources, XML packs, notices, manifest and [build recipe](Building.md) |
| [SHA256SUMS.txt](https://github.com/TheMadEngineer01/Project-Meridian/releases/download/v2.0.0/SHA256SUMS.txt) | Published SHA-256 values for the four ZIPs above |

GitHub also supplies automatic source snapshots. For an exact match with the source checksum, download the named **Source.zip** asset above.

## Verify a download on Windows

1. Open a terminal in the folder containing the downloaded ZIP. Run the command below with the filename you chose.
2. Compare the full 64-character result with the corresponding line below. Uppercase and lowercase letters are equivalent.
3. If it differs, leave the archive unopened, confirm the filename and download it again from the release page. Once it matches, follow [installation and removal](Installation.md).

```text
certutil -hashfile "Unity-Console-Reforged-2.0.0-BepInEx.zip" SHA256
```

```text
4fd500a83ceaf0de876ba93b7673cd28d4979b26adeb43503541d03170447c85  Unity-Console-Reforged-2.0.0-BepInEx.zip
7a31bd1aa6820205c851b394c7c075e77225585a362810b1649bfc9561bfa8c1  Unity-Console-Reforged-2.0.0-Coexistence.zip
81860ba82925490e08ae1a3f244a97266ac0232c23f7006a3257a244deb7b604  Unity-Console-Reforged-2.0.0-Source.zip
d0800869df74912b99698101462c2d0a84b209f5f4a0b4489c2aa183ae5ff41c  Unity-Console-Reforged-2.0.0-UMM.zip
```

[Release notes](CHANGELOG.md) · [Save recovery](Save-Recovery.md) · [Home](README.md)
