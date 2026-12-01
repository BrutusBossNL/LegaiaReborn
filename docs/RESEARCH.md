# PS2 native recompilation research

Reviewed 2026-12-01 from upstream documentation. These are candidate technologies;
none is vendored, pinned, compiled or validated with Legaia 2 in this milestone.
The upstream PS2Recomp `main` reference observed through GitHub during this review
was `ccc1655f4fe015b1615eb1a5d63e15acf6d69561`. This is an investigation reference,
not an approved provider pin or a claim that the source was built.

## PS2Recomp: leading candidate

[PS2Recomp upstream](https://github.com/ran-j/PS2Recomp) is an experimental static
translation project, with separate analysis, C++ emission, runtime and IOP modules.
It is the closest architectural fit for a locally generated native Windows port.
Its source is GPL-3.0; preserve that license and review dependency terms before
integrating a combined runtime. The MIT launcher does not relicense upstream code.

The upstream README describes an MSVC-oriented C++20/CMake build. Retail ELF
analysis can use Ghidra exports; automatic analysis is another investigation path.
Generated C++ must be linked to a runtime. That step is more than compiling code:
game-specific system services, graphics, vectors, audio and input need validation.
Upstream explicitly identifies incomplete hardware behavior and GS/VU performance
limitations. There is no established Legaia 2 compatibility evidence here.

Before adoption, review an immutable revision, licenses of all transitive
dependencies, Windows build results, synthetic R5900 correctness and game-specific
service gaps. Keep maps, extracted binaries and generated game code local.

## PCSX2: reference and comparison

[PCSX2 upstream](https://github.com/PCSX2/pcsx2) is a GPL-3.0 PS2 emulator using
interpreters/recompilers and a virtual machine. It is useful for behavioral
comparison and subsystem research. Wrapping PCSX2 would not deliver this project's
intended ahead-of-time native recompilation pipeline. No PCSX2 code is imported.

## Play!: alternative reference

[Play! upstream](https://github.com/jpd002/Play-) is a PS2 emulator with a built-in
HLE BIOS. Its root [license](https://github.com/jpd002/Play-/blob/master/License.txt)
uses BSD-style redistribution conditions; dependencies need separate review.
It is a potential HLE reference, not a ready-made static Legaia engine. No code
is imported, and its own compatibility claims do not validate this project.

## Decision

[ps2-native-recomp](https://github.com/exoteric33/ps2-native-recomp) is another
experimental option. It has a Windows disc-to-C++ workflow under MIT and uses
a runtime for PS2 hardware. Its published test list did not include Legaia 2.
This project has not integrated or validated that provider.

[Legaia2-Decomp](https://github.com/WeAreTommyBruh/Legaia2-Decomp) documents
reverse engineering for PAL `SLES-50891` and aims for a matching PS2 executable.
The observed local disc boots `SLUS_204.14`; do not assume PAL addresses match.
The decompilation is a research reference and is not included in this repository.

Keep the launcher in C# and investigate PS2Recomp's C++ pipeline next. Rewriting
the entire game engine from scratch is a separate, substantially larger approach.
Do not promise automatic full-game conversion. First establish the local game's
identity, symbol availability, function boundaries and runtime service needs;
then measure translation and cold-boot progress without claiming playability.
