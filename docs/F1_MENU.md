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

The optional party cheat patch adds a **Party member** selector for Lang,
Maya, Kazan, Sharon and Ayne. **Max HP** and **Max MP** raise the selected
member's cap to 9,999. **Infinite HP** and **Infinite MP** refill to the
current cap. The cheats use the field party values for recruited members.
The reward patch also checks each active battle slot's character ID and
refills the matching HP and MP values once per game frame. A KO decided
during a single battle action is not intercepted. **Unlimited Cash** tops
up the purse to 9,999,999. **EXP multiplier** offers 1×, 2×, 5×, 10×, 25×
and 50× on the US build. The translator calls the host hook after the
game calculates the battle reward and before it stores the result.
These toggles start off each session.
The game's save system can save effects such as the resulting cash balance.
The runtime checks the US boot executable's size and fingerprint before
enabling the new options. Item consumption is not modified.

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
git apply --no-index --check --ignore-space-change "--directory=$engine" patches/mystics-party-cheats.patch
git apply --no-index --ignore-space-change "--directory=$engine" patches/mystics-party-cheats.patch
git apply --no-index --ignore-space-change "--directory=$engine" patches/mystics-resource-overlays.patch
git apply --no-index --ignore-space-change "--directory=$engine" patches/mystics-reward-xp.patch
```

Rebuild with the normal Mystics build. If the matching native build already
exists, Ninja can rebuild the standalone runtime archive before rebuilding
and relinking the host executable. Run the normal source build for the
EXP hook because it requires the guest translator. Close the game before
replacing it. Keep the previous executable locally for rollback.

`tests/MysticsMenuTests.cpp` links with `host/quickmenu.cpp` using the host
and runtime include paths. Synthetic RAM covers independent caps and
refills, unrecruited members, and spending under the cash toggle. The menu
fixtures check tab switching, cheat selection, mouse
hit areas, the keyboard subpage, confirmation reset and a 640×480 layout.
The test can write a bitmap preview of each principal view. The Windows host
objects compiled and the existing native executable was relinked locally.
In an isolated local Windows play session, keyboard input opened F1, selected
Lang's Max HP and Infinite HP, and resumed the Nohl dialogue. The game's
party record changed from 180/180 to 9,999/9,999. Physical controller
navigation and the other members still need in-game checks. Synthetic
fixtures cover combat member lookup and EXP reward scaling. Battle
completion and the EXP result screen still need an in-game check.
