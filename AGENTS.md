# LegaiaReborn engineering rules

## Purpose and status

Build an independent Windows-first launcher and local native recompilation
pipeline for Legaia 2: Duel Saga (PlayStation 2). The executable is
`LegaiaReborn.exe`. The current milestone includes source inspection and an
original, playable Windows runtime trial. PS2 game integration remains pending.
Read README.md, docs/ROADMAP.md and docs/RESEARCH.md before engine work.

## Content and provenance

- Commit project source only. Never commit or upload disc images, BIOS/SDK files,
  keys, extracted assets, ELF/IRX binaries, translated game code, compiled games,
  shader caches or saves. This applies to issues, PRs, CI artifacts and releases.
- Users supply their own game dump locally. Inputs remain read-only. Keep local
  settings/reports in `local/`, generated code in `generated/`, and builds in
  `build/`. Do not hardcode a contributor's personal input path in tracked files.
- Import code only with an identified open-source license. Record URL, exact
  revision, scope, license and validation; preserve all upstream license texts.
  Do not claim clean-room provenance. No proprietary SDK or leaked source.
- Original project source uses MIT. Third-party components retain their terms;
  an integrated GPL runtime requires an appropriate GPL distribution plan.
- Build and packaging use explicit source/asset allowlists. No recursive copy
  of local workspaces. Never upload game inputs to hosted CI.

## Implementation

- Use English for source, comments, documentation and commits.
- Windows is the initial target. C# hosts the launcher and can monitor the
  separate local Mystics build. The project includes no game runtime backend.
- Never represent ISO inspection, translation or linking as a playable build.
  Display missing phases explicitly; do not silently substitute an emulator.
- Keep one main window. Keep I/O off the UI thread, marshal UI changes safely,
  and show indeterminate progress when no measured total is available.
- Keep application name, taskbar icon, supplied PNG branding and packaging aligned.
  Players start the EXE, without a command-shell launcher.
- Keep one working Windows launcher at `build/launcher/LegaiaReborn.exe`.
  Rebuild it in place after launcher changes. Put caches and diagnostic outputs
  under `local/`. If the launcher is open, close it before rebuilding.
- Parse untrusted images with bounded reads, sizes and counts; reject unsupported
  layouts, traversal and invalid ELF metadata. Never execute an imported ELF.
- Future extraction must reject links, traversal, cycles and case collisions.
  Use separate owned directories, atomic manifests and argument-safe subprocesses.
- Preserve existing installations, settings and saves. Never stop a running game
  or trigger GPU-heavy preparation during play.
- Change generated code through its generator. Pin and hash providers before use;
  never download or execute an unverified latest binary at runtime.

## Verification and publication

Run `powershell -NoProfile -ExecutionPolicy Bypass -File tools/build.ps1 -Test`,
`powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-content.ps1` after staging, and
`git diff --cached --check` before committing. Tests use synthetic inputs only.
Instruction lifting needs differential R5900 tests. Runtime and rendering work
needs measured in-game validation with exact revisions, hardware and scenarios.
Launcher tests cannot establish game compatibility.

Update affected documentation and CHANGELOG.md with behavior/support changes.
Distinguish planned, implemented and validated features. Record failed acceptance
criteria honestly. Follow CONTRIBUTING.md and docs/DISTRIBUTION.md. No release
publication unless requested. A commit/push is not a request for a binary release.
Credit contributors and reference related issues/PRs when they exist.

Rules are adapted from the MIT-licensed DekuForge project by BrutusBossNL;
Switch-specific tooling and existing release claims do not apply here.
