# Mystics F1 settings

The Windows port's F1 overlay groups settings in **Video**, **Audio & Input**,
and **Cheats**. Select a tab with the mouse, use **Tab / Shift+Tab**, or use
the controller shoulder buttons. Use Up and Down to select a row and Left or
Right to change a setting. Esc and the controller's back button retain their
existing behavior. The developer quick menu stays separate.

The Cheats tab contains **Skip random encounters** and **Always Escape**.
The first skips random encounters without removing scripted battles.
Always Escape applies to encounters where escape is allowed. Existing
settings keep their values. **Video → Menu and text sharpness** controls the
original game's 2D filtering. This patch changes the port's settings overlay,
which keeps its built-in font. It does not replace the original game's menus
or text assets.

## Reapply after unpacking a fresh Mystics v0.1.2 source package

The patch is for the unmodified `ps2-native-recomp` subtree of the
[Mystics v0.1.2 Windows source ZIP](https://github.com/WeAreTommyBruh/Mystics/releases/tag/v0.1.2)
with SHA-256
`2f6355b955d6b363d5a6d37de79550809a8f455a1c95003db5b0922b6862dc19`.
The original runtime license is preserved in
[Mystics-runtime-LICENSE.txt](../patches/Mystics-runtime-LICENSE.txt).
From the LegaiaReborn root, point Git at the engine folder relative to the repo:

```powershell
$engine = 'local/providers/mystics-v0.1.2/source/Mystics-windows/ps2-native-recomp'
git apply --no-index --check --ignore-space-change "--directory=$engine" patches/mystics-f1-menu.patch
git apply --no-index --ignore-space-change "--directory=$engine" patches/mystics-f1-menu.patch
```

Rebuild with the normal Mystics build. If the matching native build already
exists, Ninja can rebuild the altered host objects and relink them with the
existing objects. Close the game before replacing its executable. Keep the
previous executable locally for rollback.

`tests/MysticsMenuTests.cpp` links with `host/quickmenu.cpp` using the host
headers. Its original fixtures check tab switching, cheat selection, mouse
hit areas, the keyboard subpage, confirmation reset and a 640×480 layout.
The test can write a bitmap preview of each principal view. The Windows host
objects compiled and the existing native executable was relinked locally.
Physical controller navigation and an in-game visual check remain unverified.
