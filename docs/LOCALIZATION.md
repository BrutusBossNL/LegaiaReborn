# Game and F1 localization

F1 → Audio & Input has independent **UI Language** and **Game Language**
settings for Original (English), German, French, Dutch and Spanish. The
main F1 panels translate immediately. Long option values, keyboard-binding
details and notices can still display English. The current translated
labels use the overlay's built-in ASCII glyphs. The PAL disc is also
catalogued as English, including the German-market packaging.
[Redump disc directory](https://redump.info/discs?letter=L&order=desc&page=2&sort=language&system=PS2)

Game Language selects `userdata/translations/<code>.rbp` or a combined
model and text pack under `userdata/models/<code>.rbp`. It applies on game
restart. Without a compatible pack, the original text is read from the
disc. The local demonstration contains one line of Nancy's dialogue in
each new language. The Dutch line was verified in the Windows port.
The launcher's Original graphics profile uses the text-only packs and
disables imported models. Graphics and text language remain independent.

A local translated ISO in `userdata/translations/<code>.iso` takes
precedence over the smaller packs for that language. The game checks the
US boot ELF fingerprint and preserves the original disc path in Settings.
A `<code>-preview.iso` variant appears as a preview. The local Spanish
preview imports 48 field archives and 20 battle script files from
checksum-verified ranges of JinK's update. It retains the original ISO
layout and boot ELF. Menus and unverified or larger archives are outside
the preview's coverage.

## What the US disc contains

A read-only inspection of SLUS-20414 decompressed the Nohl field archive
`data/field/nor.lzs` and located part of Nancy's opening dialogue there. It
has a different container from the battle script `data/battle/kazan.dat`,
whose `EV` message table contained 58 entries. The system archive is a
multi-member LZSS archive and the disc has a separate font resource. An
English scan of the battle message table cannot find all game dialogue.
[Legaia2-Decomp format tools](https://github.com/WeAreTommyBruh/Legaia2-Decomp/tree/7f9640f08f66704893d032ae6e6cdbd0b153171a/tools)

Game packages need a stable resource and string ID, a verified source
revision, rebuilt text offsets, support for the original control codes, and
layout validation for text boxes, item lists and battles. Keep original
text and generated game files local. Package original interface strings
separately. Game voices, images containing text and subtitles embedded in
video need their own handling.

JinK's Spanish patch demonstrates translated dialogue, menus and font
graphics for the US Undub. Its xdelta is for that modified input and its
standard xdelta verification rejected the stock US disc. Analysis of the
patched windows checks each target Adler-32 value from the VCDIFF stream
before taking bytes. Resources with different sector allocations or any
unverified overlapping windows were excluded from the Spanish preview.
The original US image SHA-256 was
`9fa056d862ea59c187827723da00923b9935330e8ee09abdecb3b6714a725b7c`.
The October 16 patch SHA-256 was
`f9a8d265f97c2afab2cbae4d5d61aa2df89cd8d14fc6192ec4bca78fda42fefa`.
[Author's Spanish patch announcement](https://www.elotrolado.net/hilo_algunas-traducciones-de-juegos_2470501_s6300)

## Build a local Nohl text pack

`tools/build-resource-pack.py` accepts a JSON array with `offset`, `length`
and `text` fields. Offsets refer to the uncompressed `nor.lzs` resource
from the verified US disc. Write printable ASCII into a verified text span
of the same size or shorter. The packer retains control bytes outside
the span, round-trips the LZSS data and refuses a pack larger than the
original resource. The engine serves the replacement bytes from the local
sidecar and keeps the disc read-only.

```powershell
python tools/build-resource-pack.py your-disc.iso local/messages-nl.json local/translations/nl.rbp
```

## Build a language mod from a local catalog

The Windows port can open a language ISO built from a contributor's text
using Python 3.11 or later. This does not depend on a fan patch or an Undub.
Use the verified original US ISO. The builder opens it read-only and writes
a separate image of the same size, with the original boot ELF. The output
directory must already exist and support hard links, for example on NTFS.

```powershell
python tools/build-language-mod.py export your-disc.iso local/catalog-nl.json
python tools/build-language-mod.py build your-disc.iso local/catalog-nl.json local/nl-preview.iso
python tools/build-language-mod.py build-boot-text your-disc.iso local/catalog-nl.json local/nl.rbt
```

In the exported catalog fill each desired `text` field. The
`message` and `line` indices stay fixed. Empty `text` fields keep the
original line. The exporter found 715 editable lines across 23 battle
archives on the reviewed disc. The builder rewrites the battle message
offset table so a replacement can grow within the archive's original
sector allocation. Printable ASCII is supported. Preserve the existing
line breaks by replacing each line separately. Review the rendered result
for fit in the game. Lines containing known separators or unsupported bytes
stay as they are.

The same export indexes the MSG tables inside supported field PAC events.
It found 47,696 editable text spans in 54 field archives on the reviewed
disc. The other 309 scanned archives had no exportable message table for
this parser. Spans are not counts of unique lines or proof of complete
dialogue coverage. Use `--field 'data/field/nor.lzs'` to focus on one area
or `export-battle` to skip field scanning.

Field resources appear under `field`, keyed by archive path. Fill only
`text` for each span. The builder checks the extracted `source` and
`offset` when present. Each field replacement must fit its original
`length`; command bytes, newlines and offsets stay in place. Unknown
string layouts and non-ASCII segments remain unedited. All modified field
streams are decoded again before the image is written.
[Legaia2-Decomp archive layout reference](https://github.com/WeAreTommyBruh/Legaia2-Decomp/tree/7f9640f08f66704893d032ae6e6cdbd0b153171a/tools)

The full export also indexes 537 unique printable strings from the original
item and Arts pointer tables. They appear under `boot_text`. The table
includes supported names and Arts descriptions. Each translation must fit
the reported byte limit, which includes any available trailing padding
and reserves a terminator. The separate `<code>.rbt` file contains only
the supplied replacements. The runtime verifies the original US boot
ELF, checks the entire sidecar against the original text pointers, and
applies the text in memory. Loading a quick save reapplies the current
language so text from another session does not take precedence.

Put the finished `<code>-preview.iso` and/or `<code>.rbt` into the active game's
`userdata/translations` folder, select the language in F1 and restart the
game. Codes are `de`, `fr`, `nl` and `es`. The ISO holds field and battle
resources while the sidecar can also run on its own. Keep the exported
source catalog and the rebuilt disc local. Original menu graphics and
prompts, accented glyphs, video subtitles, and field events outside the
layouts described above require additional format support.
