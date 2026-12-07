# Reusable character rigs and animation

The Blender proof uses the existing portrait mesh, seven MakeHuman joint
positions and their parent hierarchy, the original default weights and
four CC0 expression shapes. The proof keeps motion in a separate clip.
Each head mesh supplies morph targets. The clip supplies when and by how
much each expression moves, as well as a head rotation.

The importer folds unused joint weights into retained ancestors and
normalizes the four largest influences per vertex. The proof covers head
and neck animation. The timing in the clip is authored in this repo.

Run Blender 4.5 from the project root:

```powershell
blender --background --python-exit-code 1 --python tools/build-portrait-rig.py -- local/character-study/makehuman local/character-study/rig-demo
```

The generator reads the base OBJ and skin albedo from the prior
[portrait study](CHARACTER_SKIN.md). It also reads files from the same
MakeHuman commit `a8bc2d54ff0ac92e78ff71431b1023eda42bf482`. It pins the
SHA-256 of every source it consumes.

| Asset | Purpose in the proof |
|---|---|
| `rigs/default.mhskel` | Joint locations and parent hierarchy |
| `rigs/default_weights.mhw` | Vertex weights |
| `eye-left-closure.target` and `eye-right-closure.target` | Eyelid closure |
| `mouth-open.target` | Mouth and jaw deformation |
| `mouth-corner-puller.target` | Smile deformation |

The four targets are from `targets/expression/units/caucasian/`. MakeHuman
releases its core mesh, weights and expression data as CC0. The source
files and license text remain local. See the [pinned rig files](https://github.com/makehumancommunity/makehuman/tree/a8bc2d54ff0ac92e78ff71431b1023eda42bf482/makehuman/data/rigs),
[pinned expression targets](https://github.com/makehumancommunity/makehuman/tree/a8bc2d54ff0ac92e78ff71431b1023eda42bf482/makehuman/data/targets/expression/units/caucasian)
and [MakeHuman asset license](https://github.com/makehumancommunity/makehuman/blob/a8bc2d54ff0ac92e78ff71431b1023eda42bf482/LICENSE.ASSETS.md).

## Files and compatibility for later mods

| Local proof | Verified behavior |
|---|---|
| `portrait-texture-variant.glb` | Embedded image changes. Geometry, UVs, joint indices, weights and bind matrices match the base GLB. |
| `portrait-model-variant.glb` | A wider jaw changes vertex positions. The rig, bind matrices, face material slot and channel names match the base GLB. |
| `portrait-performance.json` | The same clip opens the jaw and closes the eyelids on both head meshes in Blender. It also drives their shared head joint. |

For a future texture mod, use a named material slot and a texture authored
for that model's UV layout. A texture mod can replace the color, roughness
or normal map independently of its animation. A model mod can ship a GLB
with its own geometry and textures, standardized joint and expression
mappings, and attachment coordinates for items. Models with a different
skeleton need retargeting from a known rest pose. A new face needs its own
deformations for the named expression channels. Store the rig version and
slot mappings with the model.

A Legaia 2 runtime adapter still needs to feed the original joint poses and
dialogue or cutscene events into this representation before the game can
swap skinned models. Field, battle and cutscene bindings need individual
checks. The public launcher continues its existing texture override workflow.

## Local retargeting from the US disc

The Blender retarget script reads two clips from the locally extracted
`data/battle/Lang_dmy.mov`. It transfers the neck and head rotations to both
portrait meshes, referencing the game's `lngdef` neutral clip. The default
preview uses all 40 frames of `lngfrun` at 30 fps, matching the preview rate
of the upstream viewer. The output only animates those two bones.

```powershell
blender --background local/character-study/rig-demo/portrait-rig.blend --python-exit-code 1 --python tools/retarget-portrait-motion.py -- local/motion/data/battle/Lang_dmy.mov local/legaia2-decomp/tools/mov_tool.py local/character-study/rig-demo/portrait-legaia-motion.blend
```

Keep the extracted archive and the resulting Blender scene local. The script
pins the MIT-licensed decoder from [Legaia2-Decomp](https://github.com/WeAreTommyBruh/Legaia2-Decomp/tree/7f9640f08f66704893d032ae6e6cdbd0b153171a/tools).
The decoder and disc files are provided separately. The [upstream asset
viewer](https://wearetommybruh.github.io/Legaia2-Decomp/viewer.html) can inspect
the game's own model and motion files.

The local US battle archive has three named Lang head parts in
`Lang_dmy.tmd`, with 215, 325 and 146 vertices respectively. Its packets
store materials and independent vertex indices for those parts. This
documents a possible battle integration point. The original GLB portrait
uses a single surface topology with morph targets.

## Import a portrait shape for Nohl

`tools/import-character-model.py` projects the 142 vertices of Lang's
Nohl head part onto an original GLB portrait surface. It retains the
game's triangle layout, UVs and skeletal binding. This is a geometry
adaptation. A full replacement model with more triangles, imported
textures, weights or morph animations needs a different renderer path.

```powershell
blender --background --python-exit-code 1 --python tools/import-character-model.py -- your-disc.iso local/character-study/rig-demo/portrait-base.glb local/models/en.rbp --mesh-name "Base portrait"
```

Install the sidecar under the build's `userdata/models` folder. Choose
`en.rbp` for Original, or add `--messages` and name the combined pack for
the relevant game language. `--target prototype` creates a separate
`userdata/models.rbp` for the Lang prototype's head resource. The runtime
validates both expected resource windows before serving bytes. Other
field and combat character variants need their own bindings. Keep the
generated sidecars local.

## Full-body model and motion previews

`tools/retarget-body-model.py` builds an independent MakeHuman body from
the same pinned CC0 mesh, albedo, rig and weights used by the portrait
study. It folds the donor weights onto 21 retained joints and keeps up to
four normalized influences per vertex. Blender evaluates the animated
body before exporting an embedded GLB. The tool reads the matching MOV
resource directly from the verified US disc. Model and motion outputs
stay local.

```powershell
blender --background --python-exit-code 1 --python tools/retarget-body-model.py -- local/character-study/makehuman your-disc.iso local/legaia2-decomp/tools/mov_tool.py local/sharon-field.glb --profile sharon-field
```

| Profiles | Source motion archives on the verified US disc |
|---|---|
| `maya-battle`, `sharon-battle` | `data/battle/ply01.mov`, `data/battle/ply03.mov` |
| `maya-field`, `sharon-field` | `data/battle/mya_f.mov`, `data/battle/fsharon.mov` |
| `maya-cutscene`, `sharon-cutscene` | `data/field/aa_pam/camp.mov` |

These are offline previews with one rotation clip per file. The Windows
runtime does not draw the GLB directly. The native disc importer below
uses the original game's skeleton and animation for Sharon instead.

## Experimental Sharon disc importer

`tools/import-sharon-model.py` imports the independent MakeHuman mesh into the
verified US disc's native Sharon model resources. It keeps the original bone
slot order so the game can use its existing motions, reduces the mesh to fit
the console draw packets and writes a new ISO in a separate local directory.
The original ISO is read-only. Keep the output and any game captures local.

```powershell
blender --background --python-exit-code 1 --python tools/import-sharon-model.py -- your-disc.iso local/character-study/makehuman local/legaia2-decomp/tools/mov_tool.py local/sharon-model.iso --include-scenes
```

The standalone models and their equipment variants use replacement meshes.
They sample each original variant's skin palette, as do the embedded models.
The optional scene import matches 42 copies of the same
embedded model against its SHA-256, including Camp and Demiurge Tower. It
patches the matching compressed field resources and preserves unrelated
content.
Use a separate test card to validate a modded disc with the Windows executable's
explicit `--disc` and `--memcard` arguments.

Pass `--hide-upper` to keep Sharon's original model and suppress its separate
upper garment geometry. It uses the original torso and skin material. With
`--include-scenes`, the change also targets the reviewed field and scene
archives. Pass `--velna-body` to preview a separate adult donor in Velna's
standalone boss package. It preserves Velna's head, face and motion slot
tables. The Velna option targets her own boss asset only.

## Maya and Velna appearance swap

The local build tool takes the clothed models from the verified US disc.
Velna appears in Maya's party slot during battles, exploration and the
identified in-engine story scenes. Maya appears in Velna's scene and
battle slots, including the encounter with Vestra. The tool adapts the
bone maps to the recipient's motion clips and keeps combat logic intact.
A local portrait updates the menu atlas and the system package used at
startup. The Mystics patches in F1_MENU.md apply display names in the
game and F1 menus without editing the saved party record. Scripted dialogue,
recorded voices, pre-rendered video and Avalon's model keep their original
assets.

```powershell
python tools/build-character-swap.py your-disc.iso local/legaia2-decomp/tools local/MayaVelnaSwap.iso --portrait local/velna-portrait.ppm
```

In the launcher, select **Mods → Choose modded ISO** and pick the generated
image. **Play** starts the active Windows build with that image.
**Use build disc** restores the build's configured image. Keep the modded
image and the 56×64 binary RGB portrait local. Resume from an in-game
save to let the runtime reload the changed archive directory.

## Reusable online assets

- [Quaternius Universal Animation Library](https://quaternius.com/packs/universalanimationlibrary.html)
  supplies CC0 locomotion, combat and emote clips for a humanoid rig. For
  optional replacement clips, retarget with a known rest pose and decide
  which layer controls root motion. Treat timing tied to combat events as
  game data.
- [Blender Rigify](https://docs.blender.org/manual/en/latest/addons/rigify/basics.html)
  generates artist-facing controls. Export the deform skeleton and bake
  constraints into portable animation tracks for a runtime.
- [VRM](https://vrm.dev/en/vrm/vrm_features/) provides a standard joint and
  expression mapping for humanoids. It is a reference for future imports.
  The current proof exports core GLB skins and morph targets.
- [Rhubarb Lip Sync](https://github.com/DanielSWolf/rhubarb-lip-sync)
  derives timed mouth cues from available speech audio. Mapping those cues
  to morphs and synchronizing them with game dialogue is a separate step.
