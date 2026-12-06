# Character skin and smooth model study

The Full HD material override now protects likely complexion colors before
adding procedural surface detail. A color guard is necessary because the
legacy GS draw stream has no skin material identifier. The guard also
reduces detail on similarly colored surfaces. It applies wherever the
override runs, including field, cutscene and battle draw calls.

The local Mystics v0.1.2 build with the Reborn F1 patch rendered a shared
dialogue state at 4× internal scale on a GeForce RTX 2080. At frame 7250
the noise on the face, chest and uncovered arm is visibly reduced on
Vulkan. The shader also compiled and rendered the dialogue on Direct3D 12
and rendered the opening village on Vulkan. The original model silhouette
and facial animation remain visible. A full-game character audit is pending.

Revision 6 protects a wider range of warm shadows and highlights with
gradual color boundaries. Before and after Vulkan captures of Nancy at
frames 7330, 7420 and 7500 show reduced procedural markings on exposed skin.
Direct3D 12 captured frame 7420 with the same shader. Warm-colored props and
cloth can also receive less procedural grain. The game still supplies the
skin texture, lighting and model shape.

## Original Blender portrait

The portrait demonstrates a smoothly subdivided head mesh, a UV skin
albedo, subsurface scattering, and independently modeled eyes. The
rendered bust is a model and material study. A replacement in
the recomp needs a native mesh attachment and the game's skeletal and
facial animation data.

The study builds on the MakeHuman core CC0 base mesh by Data Collection AB,
Joel Palmius and Jonas Hauquier, pinned to commit
`a8bc2d54ff0ac92e78ff71431b1023eda42bf482`. The loader accepts only the base
OBJ with SHA-256
`8e761e6624b8f54536409135d1636da63b32486a90d4897f84e121d144f6fb4c`.
The original OBJ and license remain in the local workspace. See the
[pinned MakeHuman asset](https://github.com/makehumancommunity/makehuman/blob/a8bc2d54ff0ac92e78ff71431b1023eda42bf482/makehuman/data/3dobjs/base.obj)
and [CC0 asset terms](https://github.com/makehumancommunity/makehuman/blob/a8bc2d54ff0ac92e78ff71431b1023eda42bf482/LICENSE.ASSETS.md).

The optional albedo is `skins/middleage_caucasian_male/middleage_lightskinned_male_diffuse.png`
from the [MakeHuman CC0 system asset pack](https://files.makehumancommunity.org/asset_packs/makehuman_system_assets/makehuman_system_assets_cc0.zip).
Its adjoining material explicitly records its CC0 release. The local
albedo is pinned by SHA-256
`3f94f3f6a5cab92dedf5cce392a87332312fc435f1cb44c6e7b897daef9a5fbb`
and packed into the Blender portrait.

```powershell
blender --background --python-exit-code 1 --python tools/render-skin-study.py -- local/character-study/makehuman/base.obj local/character-study/portrait local/character-study/makehuman/skin-albedo.png
```
