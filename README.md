<p align="center"><img src="assets/branding/logo.png" width="440" alt="Legaia II Reborn"></p>

# Legaia II Reborn

*A forgotten legend. A new beginning.*

An independent, open-source Windows-first project working toward a native
recompilation of **Legaia 2: Duel Saga** for PlayStation 2.
Launcher executable: **LegaiaReborn.exe**.

The C# launcher inspects a user-selected
ISO9660 disc, hashes it locally, and validates its BOOT2 ELF32 MIPS metadata.
**Build** can export that ELF and its hash manifest for local analysis. It can
also run an existing local Mystics source build and show its output as it runs.
An image hash identifies an input; it does not yet verify a supported game revision.

## Build and run on Windows

Windows x64 with .NET Framework 4.8 and Windows PowerShell 5.1 is the initial
baseline. No .NET SDK, NuGet packages or proprietary console SDK are required.
From a source checkout:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/build.ps1 -Test
.\build\launcher\LegaiaReborn.exe
```

In **Build**, select a local Mystics source folder and a new or empty
installation folder, then select **Build and install**. In **Builds**, select a
local installation and choose **Set active**. You can also add a completed
build from another folder. **Play** and **Saves** use the active build.
Under **Mods**, choose **Full HD** (default)
for 1920 × 1080 widescreen output, edge smoothing and sharper menus, or
**Original** for 640 × 480 at 4:3 with native render scale. The launcher applies
the selected graphics settings each time you press **Play**. Full HD uses
the existing game models and supports an optional compatible texture index.
Compatible Mystics GPU builds also support procedural material detail and
scene contrast, glow and sky tone, under **Mods**. See [modern graphics](docs/MODERN_GRAPHICS.md).
Research on game and F1 language selection is in [localization](docs/LOCALIZATION.md).
Original pauses texture overrides while keeping your chosen pack for when
you return to Full HD. Both profiles share the saves of the active build.
Mystics handles controller input in the game.

**Updates** remembers your Stable, Preview or Experimental preference and
checks GitHub for a launcher package. See [distribution](docs/DISTRIBUTION.md)
for the local Windows installer and portable ZIP. Close the launcher before
rebuilding the same EXE.

Choose your own legally obtained ISO in the launcher. Files remain on your PC;
the launcher has no upload or telemetry functionality. The initial inspector
supports 2048-byte ISO9660 sectors and a root-directory BOOT2 executable only.
Hashing reads the entire disc and may take several minutes.

For developer diagnostics:

```powershell
.\local\diagnostics\launcher\LegaiaInspect.exe 'X:\YourGames\YourDump.iso'
```

To prepare a boot ELF for local tooling:

```powershell
New-Item -ItemType Directory -Force local
.\local\diagnostics\launcher\LegaiaInspect.exe --export-boot 'X:\YourGames\YourDump.iso' 'local\ps2-boot'
```

The export writes `boot.elf` and an SHA-256 manifest to a new directory.
Keep both local. This step does not translate or launch the ELF.

## Native recompilation direction

The proposed pipeline is ISO identification -> local ELF extraction -> function
analysis -> R5900-to-C++ generation -> runtime integration -> native Windows
linking -> gameplay validation. Disc inspection is available. The build tools
also translate an original R5900 arithmetic fixture into C++ and compile it
to a native Windows executable. See the [build guide](docs/BUILDING.md).
PS2Recomp is the leading experimental candidate, not an integrated dependency.
The Mystics build runs as a separate external process. A complete port
needs game-specific EE, IOP, VU, GS, audio, input and filesystem integration.

See [research](docs/RESEARCH.md), [architecture](docs/ARCHITECTURE.md),
[roadmap](docs/ROADMAP.md), [build guide](docs/BUILDING.md),
[validation](docs/VALIDATION.md) and [distribution policy](docs/DISTRIBUTION.md).

## Contributions and content

Original source is [MIT licensed](LICENSE). See [CONTRIBUTING.md](CONTRIBUTING.md)
and [AGENTS.md](AGENTS.md). Do not share game content in source, CI, issues,
pull requests or releases. Game-derived code and outputs stay local and ignored.
Our own source can be public while each player builds from their own game input.
No affiliation with the original game's creators or rights holders is implied.
Branding is supplied by the project owner; see [notices](THIRD_PARTY_NOTICES.md).
