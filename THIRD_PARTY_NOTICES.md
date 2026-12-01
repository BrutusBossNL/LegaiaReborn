# Third-party notices and provenance

Original LegaiaReborn source is MIT licensed; see LICENSE.

Engineering, contribution and distribution policies are adapted from
[DekuForge](https://github.com/BrutusBossNL/DekuForge), copyright 2026 BrutusBossNL,
MIT licensed. The root LICENSE preserves the applicable MIT grant. Reference
was the owner's local DekuForge-source checkout; its commit identity is recorded
in docs/VALIDATION.md after local verification. No DekuForge engine was copied.

`assets/branding/icon.png` and `logo.png` were supplied by the repository owner.
They are project branding, not extracted by these tools. The project's license
does not grant rights to any underlying third-party marks or characters.

Microsoft .NET Framework, Windows and their libraries are platform prerequisites,
not vendored project source. No PS2Recomp, PCSX2 or Play! source is included.
Candidate dependencies and their license considerations appear in docs/RESEARCH.md.
Before importing any component, record its immutable revision, imported paths,
license, modifications and validation, and include the upstream license text.

The optional controller build downloads the unmodified Windows x64
[SDL 3.4.22 release](https://github.com/libsdl-org/SDL/releases/tag/release-3.4.22)
and [SDL_GameControllerDB at revision e0e7f13](https://github.com/mdqinc/SDL_GameControllerDB/tree/e0e7f132d331019eea12ca1a9c4172f15de2fc22).
Both use zlib licenses. The installer checks archive and database SHA-256
values and copies the corresponding upstream notices to the local build.
See docs/VALIDATION.md for the scope of controller testing.
