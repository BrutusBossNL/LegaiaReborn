# Architecture and boundaries

- `src/Launcher`: C# WinForms window with Play, Build, Saves and Settings.
- `src/Core`: bounded ISO9660 and ELF32 inspection and the original trial state.
- `tools`: explicit-source build, CLI inspection and content allowlist checks.
- `tests`: synthetic ISO/ELF fixtures, no game-derived bytes.
- `assets/branding`: owner-supplied icon and logo.
- `local/`: ignored local reports and future settings.
- `generated/`: ignored future translated C++ and analysis outputs.
- `build/`: ignored compiled launcher and future local game builds.
- `tools/vendor/`: ignored future verified provider checkouts.

The Build screen inspects the ISO or exports its boot ELF and manifest in a
worker task. It creates a separate input directory per export. The CLI exposes
the same capability. The launcher can also monitor Mystics as a separate
process. It streams stdout and stderr into a bounded UI view and a local log.
ISO reads are bounded. The root directory is capped at 4 MiB, SYSTEM.CNF
at 64 KiB, and the boot ELF at 64 MiB. Subdirectories, multi-extent files and
interleaved files are rejected. Only the boot ELF's metadata is interpreted.

Future manifests must bind disc hash, ELF hash, source revision, provider revision,
compiler and configuration. Writes must be atomic, subprocess arguments separate,
and local build outputs isolated from existing installations and saves. A playable
status requires runtime integration and actual game acceptance evidence.

The original trial keeps its tile map and game rules in `RuntimeTrial`.
`TrialPanel` handles keyboard input and renders the current state. The rules
run independently of WinForms for deterministic tests.
The launcher persists one validated runtime trial save and preferences under
`%LOCALAPPDATA%/LegaiaReborn/local` using temporary files and atomic replacement.

`GamepadInput` reads normalized SDL buttons and axes. The launcher polls on the
UI thread while the trial view is open and applies actions while it has focus.
`tools/build-recomp-smoke.ps1` is separate from the launcher and writes an
original native arithmetic fixture to ignored build and generated directories.
