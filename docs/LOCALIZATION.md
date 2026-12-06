# Game and F1 localization

The target languages are Original (English), German, French, Dutch and
Spanish. The existing US game and F1 overlay both display English. The PAL
disc is also catalogued as English, including the German-market packaging.
[Redump disc directory](https://redump.info/discs?letter=L&order=desc&page=2&sort=language&system=PS2)

Use independent F1 options for the host interface and the game. The interface
can switch immediately by selecting an overlay string catalog. The current
host font is a small built-in bitmap alphabet. German, French and Spanish
catalogs also require accent and punctuation coverage. The game option
selects a compatible, installed language package. A restart is a safe first
boundary because the game loads dialogue and images into memory. Original
mode opens the local disc without a language overlay.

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
compatibility with the original US disc and Mystics is unverified.
[Author's Spanish patch announcement](https://www.elotrolado.net/hilo_algunas-traducciones-de-juegos_2470501_s6300)

The F1 language selectors and game packages are planned. This research
verified extraction of a field and battle sample. It did not load a
translated package in the game.
