# Windows source build

Initial target: Windows x64, .NET Framework 4.8, Windows PowerShell 5.1.
`tools/build.ps1` uses the in-box Framework64 C# compiler, a fixed list of
project-owned source files and the supplied branding PNGs. It converts the icon
to a local build resource and embeds the logo. There are no package downloads.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/build.ps1 -Test
.\build\launcher\LegaiaReborn.exe
```

Outputs are ignored under `build/launcher/`. `LegaiaInspect.exe` is a developer
console diagnostic and `LegaiaTests.exe` runs synthetic fixtures; neither is a
game executable. All three are compiled for x64. `LegaiaReborn.exe` is a GUI app
with disc inspection and the original runtime trial. Tests cover synthetic disc
inputs and a full trial route without a game image. Do not add a personal ISO
path to build scripts.

`-ExecutionPolicy Bypass` applies to this PowerShell process only; it does not
change the machine policy. Review the build script before running it.

Provider builds are future work. Before integrating PS2Recomp, select a reviewed
immutable revision, record all component licenses and establish synthetic C++20
toolchain checks with CMake/MSVC. Launcher build success does not prove that the
recompiler or game runtime builds. See RESEARCH.md for upstream requirements.
