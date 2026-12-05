# Changelog

## Unreleased

### New

- Start a locally installed Mystics build from the Build screen and watch
  its console output and result. The launcher saves the complete latest log.
- Windows validation script for the external `eerecomp` translator using an
  original ELF and a native check of its translated return and delay slot.
- Windows launcher with a branded sidebar, Play, Build, Saves and Settings.
- Local trial save and load, persisted ISO and controller settings, and
  asynchronous boot ELF preparation from the Build screen.
- Developer CLI export for validated PS2 boot ELFs with a local input manifest
  and SHA-256 checksums.
- SDL3 controller input for the runtime trial with a community mapping database,
  local mapping overrides, reconnect, D-pad and stick movement, and Start to restart.
- Original R5900 arithmetic fixture that emits C++ and verifies a native Windows build.
- Playable original Windows runtime trial in the launcher with keyboard input,
  collision, three collectibles, a gate, and restart.
- Windows x64 C# launcher using the supplied Legaia II Reborn logo and icon.
- Local ISO9660 inspection, disc/ELF SHA-256 identity and bounded ELF32 MIPS checks.
- Source-only repository rules, contribution policy, native recompilation research,
  build guide, staged/tracked content allowlist and synthetic Windows CI.

### Patches (fixes)

- Embed a Windows icon in multiple sizes and load the same resource for the
  launcher window.
- Rebuild the controller-enabled launcher at one fixed path and keep
  diagnostic executables and dependency caches under the ignored local folder.
- None; initial foundation.

### Preview-to-Stable (tested)

- No stable release or gameplay validation. See docs/VALIDATION.md for source checks.

### Thank you

- BrutusBossNL for the project, supplied branding and DekuForge policy reference.
- No external issues or pull requests in the initial commit.
