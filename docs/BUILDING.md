# Windows source build

Initial target: Windows x64, .NET Framework 4.8, Windows PowerShell 5.1.
`tools/build.ps1` uses the in-box Framework64 C# compiler, a fixed list of
project-owned source files and the supplied branding PNGs. It converts the icon
to a multi-size Windows icon and embeds it for both the executable and window.
It also embeds the logo.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/build.ps1 -Test
.\build\launcher\LegaiaReborn.exe
```

The one active build is `build/launcher/LegaiaReborn.exe`. Each build replaces
that executable after the requested checks pass. Close it before rebuilding.
The developer CLI `LegaiaInspect.exe` and test runner `LegaiaTests.exe` go under
`local/diagnostics/launcher/`. All three are compiled for x64. `LegaiaReborn.exe` is a GUI app
with disc inspection and a Mystics build monitor. Tests cover synthetic disc
inputs and build monitoring without a game image. Do not add a personal ISO
path to build scripts.

From an x64 Visual Studio Developer PowerShell, run:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/build-recomp-smoke.ps1
```

The script emits C++ from six original R5900 instructions, builds
`local/diagnostics/recomp-smoke/LegaiaRecompSmoke.exe`, and checks the result by running it.
You can pass `-LlvmMingw` with the root of an existing x64 LLVM-MinGW toolchain
or use `-EmitOnly` to inspect the generated C++. This fixture covers three
integer opcodes. ELF loading, control flow and hardware services are outside
its scope.

`-ExecutionPolicy Bypass` applies to this PowerShell process only; it does not
change the machine policy. Review the build script before running it.

Provider builds are future work. Before integrating PS2Recomp, select a reviewed
immutable revision, record all component licenses and establish synthetic C++20
toolchain checks with CMake/MSVC. Launcher build success does not prove that the
recompiler or game runtime builds. See RESEARCH.md for upstream requirements.

The generic `LegaiaInspect.exe --export-boot <iso> <new-directory>` command stages
a validated PS2 ELF and `input.json` together before moving them into place.
The parent directory must exist and must not traverse directory links. An
existing destination is rejected. The JSON manifest records the ISO and ELF
sizes and SHA-256 hashes, the original boot filename, and the ELF entry point.
There is no need to extract the rest of the disc for this step.

The launcher's **Build** screen exposes the same export with **Prepare build
input**. It creates a fresh directory under the local data folder displayed
in **Settings**. The build area displays the result and output location.

## Separate Mystics playtest

[Mystics v0.1.2](https://github.com/WeAreTommyBruh/Mystics/releases/tag/v0.1.2)
provides a separate Windows build from an owned USA `SLUS-20414` disc image.
Extract its Windows source package and place your ISO in its `disc` folder.
Use one ISO in that folder per build. In **Build**, select the extracted folder
with **Choose source**. A staged v0.1.2 folder from this workspace is detected
automatically. Select **Install location** to choose a new or empty folder
and then select **Build and install**. The build runs in the source folder.
The launcher shows standard output and errors as they arrive.
It stores the latest full log in `logs/mystics-build.log` under the local data
folder shown in Settings. The progress bar is indeterminate.

The batch file can install build tools with WinGet. The launcher installs
`Legaia2.exe`, its runtime dependencies and notices, and a settings file that
points to the original local ISO. Keep that ISO accessible. Each installed
build stores its own saves under `userdata/saves`.

Open **Builds** to see registered installations, add an existing build, or
set the active build for **Play**. The first available build becomes active
when there is no active selection. Removing a build from the list keeps its
files and saves on disk. A legacy build registered directly from a Mystics
source folder follows that source folder's latest compilation. Choose a new
installation folder for each version you want to keep side by side.

`build-windows.bat` can also be started separately. Translation output is
logged in `analysis/port-latest.log` when the build reaches that stage.
Keep the ISO and all outputs local.

If the v0.1.2 Windows installer stops at the CMake MSI with code 1603,
`tools/prepare-mystics-tools.ps1` provisions CMake and Ninja from verified
portable ZIP files. Supply the extracted Mystics folder, an existing x64
LLVM-MinGW folder, and the path to a working Python executable. The default
Git Bash path can be overridden with `-GitBash`.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/prepare-mystics-tools.ps1 -MysticsFolder 'C:\path\to\Mystics-windows' -LlvmMingw 'C:\path\to\llvm-mingw' -Python 'C:\path\to\python.exe'
```

The repair checks the available tools from Git Bash, keeps the upstream batch
file as `build-windows.upstream.bat`, and sets up the local batch entry point
for the launcher. The portable tool paths apply to the build process only.
Retry with **Build → Build and install**.

## Test the upstream EE translator

Use the `ps2-native-recomp` subdirectory of the verified Windows source archive
in [RESEARCH.md](RESEARCH.md) and an x64 LLVM-MinGW installation.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/test-ee-provider.ps1 -ProviderSource 'C:\path\to\ps2-native-recomp' -LlvmMingw 'C:\path\to\llvm-mingw'
```

The script compiles the provider's `eerecomp.exe`, makes a three-instruction
homebrew ELF, translates it to C++, then builds and runs a Windows test EXE.
Runs reuse `local/diagnostics/ee-provider/`.
The harness supplies the minimal callbacks for this test. It does not include
the full PS2 runtime. No ISO is needed.
