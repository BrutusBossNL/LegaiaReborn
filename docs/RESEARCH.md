# PS2 native recompilation research

Reviewed 2026-12-01. The providers are external. The local Windows translation
test below uses a known release archive and an original ELF.
The upstream PS2Recomp `main` reference observed through GitHub during this review
was `ccc1655f4fe015b1615eb1a5d63e15acf6d69561`. This is an investigation reference,
not an approved provider pin or a claim that the source was built.

## PS2Recomp: alternative

[PS2Recomp upstream](https://github.com/ran-j/PS2Recomp) is an experimental static
translation project, with separate analysis, C++ emission, runtime and IOP modules.
It is a candidate for a locally generated native Windows port.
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

## ps2-native-recomp and Mystics

[ps2-native-recomp](https://github.com/exoteric33/ps2-native-recomp) is another
experimental option. It has a Windows disc-to-C++ workflow under MIT and uses
a runtime for PS2 hardware.
[Mystics v0.1.2](https://github.com/WeAreTommyBruh/Mystics/releases/tag/v0.1.2)
uses this provider for Legaia 2: Duel Saga USA (`SLUS-20414`). Its author marks
the release as experimental and reports Windows executable testing under Wine.
The author's guide covers the external build. No game build was performed here.

The local provider test builds the general `eerecomp` CLI directly from the
unmodified sources in `Mystics-v0.1.2-source-windows.zip` (SHA-256
`2f6355b955d6b363d5a6d37de79550809a8f455a1c95003db5b0922b6862dc19`).
The provider's MIT license remains in its source tree. No provider source or
generated output is included in LegaiaReborn. See [build instructions](BUILDING.md).

[Legaia2-Decomp](https://github.com/WeAreTommyBruh/Legaia2-Decomp) documents
reverse engineering for PAL `SLES-50891` and aims for a matching PS2 executable.
The observed local disc boots `SLUS_204.14`; do not assume PAL addresses match.
The decompilation is a research reference and is not included in this repository.

The Windows translation tests use `eerecomp` as it covers the ELF-to-C++ step.
The launcher has no runtime integration with either provider.
