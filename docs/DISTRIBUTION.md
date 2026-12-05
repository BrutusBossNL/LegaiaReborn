# Distribution rules

The public repository contains original source, documentation and supplied
project branding. No game inputs or game-derived outputs belong in it.
Users provide their own game dump locally. Generated C++, translated binaries,
textures, audio, FMV, extracted ELF/IRX, BIOS, keys, saves and caches never go to
releases, hosted CI artifacts, issue attachments or external download links.

After a source build, run
`powershell -NoProfile -ExecutionPolicy Bypass -File tools/package-launcher.ps1`.
It creates `LegaiaReborn-Installer.exe` and `LegaiaReborn-windows-x64.zip` in
`local/packages/`. The unsigned installer lets each user choose a writable
folder and creates a Start menu shortcut to that location. It suggests the
previous launcher folder if the shortcut is valid, or
`%LOCALAPPDATA%/Programs/LegaiaReborn` for a new installation.
The setup and ZIP contain only `LegaiaReborn.exe`, `LICENSE` and
`THIRD_PARTY_NOTICES.md`. Launcher preferences and Mystics data use separate
locations. The installer does not install Mystics or copy games.

Successful pushes to `main` upload this launcher-only package as a GitHub
Actions artifact for **Experimental**. **Stable** checks published GitHub
releases, and **Preview** checks published prereleases. Both look for
`LegaiaReborn-Installer.exe` or `LegaiaReborn-windows-x64.zip`.
Updates links to the package page. Players
download and install updates themselves.

RecompLauncher requires a portable package and a working prepare/start
contract for the game. With `RECOMPLAUNCHER=1`, the launcher uses
`RECOMPLAUNCHER_DATA` as its data root and disables its own update checks.
`--recomp-play` launches a prepared `Mystics/Legaia2.exe` under that root and
returns the game's exit code. This adapter does not provide an Easy Setup
step or a catalog listing. Those require a verified self-contained game
setup that respects RecompLauncher's data and save paths. See its
[integration guide](https://github.com/elripalda/RecompLauncher/blob/main/docs/ADD-SUPPORT.md).
Never recursively package `build/`, `local/`, `generated/` or a provider checkout.

No release has been published. A push to `main` is source delivery, not a stable
game release. Releases need an explicit request, versioned identities, source
revision, test evidence, notes on limitations and a rights/provenance review.
Do not overwrite published release assets. Runtime integration may add GPL
source-distribution obligations; document the exact component terms then.

Project source openness does not grant rights to the original game or authorize
redistribution of its content. The automated content check is a guardrail, not
proof of provenance or a substitute for review.
