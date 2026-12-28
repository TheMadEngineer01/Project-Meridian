# Languages and translation

Choose **Toolkit → Appearance & language → Language** at the main menu or during play. Cycle through the choices to see the overlay change. Reforged remembers the selection. Choose **Follow game language** to use Deadfire’s current language when a matching pack exists. An unmatched game language falls back to English.

The nine packs translate the Toolkit and selected controls elsewhere in the overlay. Some dynamic controls, status messages and errors remain in English. A compact button can use a shorter English label if its translation does not fit. Contextual help follows the selected language where available. Names, descriptions, subtitles and spoken lines come from Deadfire. Changing the overlay language leaves those alone.


## Included packs

| Language | File beside the active host |
| --- | --- |
| English | [Languages/en.xml](Languages/en.xml) |
| Français | [Languages/fr.xml](Languages/fr.xml) |
| Deutsch | [Languages/de.xml](Languages/de.xml) |
| Español | [Languages/es-ES.xml](Languages/es-ES.xml) |
| Polski | [Languages/pl.xml](Languages/pl.xml) |
| Русский | [Languages/ru.xml](Languages/ru.xml) |
| Italiano | [Languages/it.xml](Languages/it.xml) |
| Português (Brasil) | [Languages/pt-BR.xml](Languages/pt-BR.xml) |
| 简体中文 | [Languages/zh-CN.xml](Languages/zh-CN.xml) |

## If the text looks wrong

- **Most of the interface is in English.** Check the selected language and the [installation layout](Installation.md). Keep the complete `Languages` folder next to the host DLL. With both loaders, the host is in `BepInEx/plugins`.
- **Only one translated control falls back to English.** Restore both the English file and the selected pack from the same ZIP. Each translated key depends on the English entry matching the text in the program.
- **Characters are missing or clipped.** Check font support, reduce the text scale or enlarge the window. A missing glyph and a missing translation need different fixes.

Close and restart Deadfire after replacing files. Reforged caches language files during play, including unsuccessful attempts to load a pack.

## Reviewing a translation

Each shipped pack contains **1,281 keys**. To correct a translation, work on a copy of an existing locale file and leave `en.xml` intact. A new filename alone cannot add a language to the selector.

1. Save as UTF-8. Keep the original filename, locale, element names and case-sensitive keys. The following abbreviated example shows the structure.
2. Change only the text within each `text` element. Preserve numbered placeholders, including repeated ones. Translate around them and reorder them where the sentence requires it. Escape XML characters such as `&amp;` and `&lt;`.
3. Check the edited strings in context. Try different text sizes, long character names and values with more than one digit.

```xml
<?xml version="1.0" encoding="utf-8"?>
<language locale="fr">
  <text key="action.apply">Appliquer</text>
  <text key="appearance.percent">{0} %</text>
</language>
```

The reader accepts a maximum of 512 KiB and 2,500 entries per file. Duplicate keys, malformed XML, a mismatched locale or a document type declaration can cause the whole file to be rejected. Blank entries, values over 1,200 UTF-16 code units or incompatible placeholders can trigger an English fallback for individual controls.

[Player guide](User-Guide.md) · [Compatibility](Compatibility.md) · [Troubleshooting](Troubleshooting.md) · [Home](README.md)
