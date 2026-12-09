# Changelog

## Unreleased

### Fixed

- Open modded discs through the standalone Windows game path so Play opens
  a window and uses the active build's settings and memory card.
- Keep all per-member controls in the Party tab. Reapply custom attributes
  when the game recalculates them and save them between launches.
- Add per-member Art Blocks editing with a 14-block combat ceiling.

### New

- Add Unlimited Items, Free Combine and per-member equipment weight
  controls to the F1 overlay for the US game build.
- Extend the clothed Maya and Velna model swap to exploration and scene
  archives, with a replacement status portrait and menu names.
- Build a local clothed Maya and Velna appearance swap for battles and
  select a modded disc in the launcher without changing the active build.
- Add a local outfit variant for Sharon's original model and an experimental
  independent body for Velna's standalone boss asset.
- Add an experimental local ISO importer for Sharon's equipment variants
  and embedded field and scene models.
- Add an offline CC0 body rig and retarget previews for Maya and Sharon
  using field, battle and camp motion data from the local US disc.
- Add a local battle and field message catalog exporter and language ISO
  builder for the verified US disc. Compile translations into a separate
  image for the F1 language picker.
- Export supported item and Arts strings and load language-specific text
  sidecars against the verified US boot executable in memory.
- Add a Party stat editor, Infinite AP and battle HP write protection.
  Persist per-character toggles, global cheats and XP between launches.
- Accept local translated ISO variants with the matching US boot ELF.
  The local Spanish preview covers 48 field archives and 20 battle scripts.
- Filter magnified opaque 3D textures in Full HD and reinforce local
  contrast in the presentation pass.
- Add independent F1 menu and game language selection, with a verified
  local Nohl dialogue replacement and an experimental GLB portrait importer.
- Extend party cheat refills to the US combat roster and add the F1
  battle EXP multiplier from 1× to 50×.
- Expand skin protection in Full HD and validate the changes on Nancy.
- Add US field-party HP and MP cheats and Unlimited Cash to the optional
  Mystics F1 patch.
- Document separate game and interface localization, including findings
  from US field and battle message data.
- Full HD adds directional wood grain, irregular foliage detail, ripple
  highlights on compatible water overlays and a subtle sky color grade.
- Local Blender retargeting of Lang's head and neck motion onto the two
  portrait rig variants using a reviewed external motion decoder.
- Blender rig proof using CC0 facial shapes and weights, with a shared
  animation clip and separately verified material and model variants.
- Protect character skin tones from unwanted procedural terrain and cloth
  relief in Full HD. Add a smooth model and skin-material study.
- Scatter original 3D grass across multiple GLB terrain meshes using
  authored material markers and slope filtering.
- Irregular grass surface detail and coverage filtering for eligible text
  and icon sprites in compatible Full HD builds.
- Original landscape study with individually modeled grass blades, raised
  terrain, rocks and ray-traced shadows in the Blender preview.
- Expanded Full HD material detail for stone and fabric, and a separately
  toggled colored-highlight glow on compatible Mystics GPU builds.
- Original 3D arena study with textured stone, grass geometry, lamps and
  exportable fighter anchors.
- Full HD terrain detail uses an optional Mystics GPU shader with procedural
  grass patterns and near-surface lighting for earth tones.
- Choose the Windows launcher installation folder in `LegaiaReborn-Installer.exe`.
- Install builds to separate folders, register existing builds, and choose
  the active build for Play and Saves.
- Built-in Full HD (default) and Original graphics options under Mods, applied
  when launching Mystics. Original pauses texture overrides.
- Original character swap study with two skinned GLB models, a shared animation,
  and a Blender preview.
- Mystics F1 overlay patch with clearer option names, separate Video and
  Audio & Input tabs, and a Cheats tab for encounter and escape options.
- Reproducible 1080p Blender study comparing hard edges, rounded geometry and
  procedural materials with modern lighting.
- Start a locally installed Mystics build from the Build screen and watch
  its console output and result. The launcher saves the complete latest log.
- Windows validation script for the external `eerecomp` translator using an
  original ELF and a native check of its translated return and delay slot.
- Windows launcher with a branded sidebar and persistent local preferences.
- Launch a completed Mystics build, open its saves folder, and select an HD
  texture override for the next launch.
- Update-channel selection and package lookup for Stable, Preview and
  Experimental. Package the launcher as a per-user Windows setup or portable ZIP.
- Asynchronous boot ELF preparation from the Build screen.
- Developer CLI export for validated PS2 boot ELFs with a local input manifest
  and SHA-256 checksums.
- Original R5900 arithmetic fixture that emits C++ and verifies a native Windows build.
- Windows x64 C# launcher using the supplied Legaia II Reborn logo and icon.
- Local ISO9660 inspection, disc/ELF SHA-256 identity and bounded ELF32 MIPS checks.
- Source-only repository rules, contribution policy, native recompilation research,
  build guide, staged/tracked content allowlist and synthetic Windows CI.

### Patches (fixes)

- Provide a local Mystics v0.1.2 bootstrap using verified portable CMake and
  Ninja archives when the Windows installer fails.
- Embed a Windows icon in multiple sizes and load the same resource for the
  launcher window.
- Rebuild the launcher at one fixed path and keep
  diagnostic executables and dependency caches under the ignored local folder.
- None; initial foundation.

### Preview-to-Stable (tested)

- No stable release or gameplay validation. See docs/VALIDATION.md for source checks.

### Thank you

- BrutusBossNL for the project, supplied branding and DekuForge policy reference.
- No external issues or pull requests in the initial commit.
