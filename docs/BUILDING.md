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

Add `-WithControllers` to install the pinned Windows x64 SDL runtime, mapping
database, and license files next to the executable. The build downloads and
checks each dependency by SHA-256. A build without that option works offline.
With `-Test -WithControllers`, tests also initialize the actual SDL library and
load the pinned database. Use `-BuildFolder launcher-controller` for a separate
build when the default EXE is in use.

From an x64 Visual Studio Developer PowerShell, run:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/build-recomp-smoke.ps1
```

The script emits C++ from six original R5900 instructions, builds
`build/recomp-smoke/LegaiaRecompSmoke.exe`, and checks the result by running it.
You can pass `-LlvmMingw` with the root of an existing x64 LLVM-MinGW toolchain
or use `-EmitOnly` to inspect the generated C++. This fixture covers three
integer opcodes. ELF loading, control flow and hardware services are outside
its scope. The graphical trial remains a separate C# program.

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

## Test the upstream EE translator

Use the `ps2-native-recomp` subdirectory of the verified Windows source archive
in [RESEARCH.md](RESEARCH.md) and an x64 LLVM-MinGW installation.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/test-ee-provider.ps1 -ProviderSource 'C:\path\to\ps2-native-recomp' -LlvmMingw 'C:\path\to\llvm-mingw'
```

The script compiles the provider's `eerecomp.exe`, makes a three-instruction
homebrew ELF, translates it to C++, then builds and runs a Windows test EXE.
Each run keeps its files in a new directory under `build/ee-provider/`.
The harness supplies the minimal callbacks for this test. It does not include
the full PS2 runtime. No ISO is needed.
