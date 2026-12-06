# Modern graphics and combat stages

## Playable Full HD

**Enhanced materials and sprite edges** expands the terrain shader with stone and woven surface
patterns. It uses color, UVs and draw state to select eligible surfaces. This
can also affect similarly colored objects. It keeps existing textures as the
base color, retains their original silhouettes and fades small detail with
distance. It works alongside compatible optional texture override packs.
The third pass adds irregular grass clumps in different directions and
coverage filtering for eligible small, transparent indexed sprite edges.
The [landscape study](LANDSCAPE_STUDY.md) uses authored 3D blades separately.
The fourth pass protects likely skin tones before selecting the procedural
relief, and limits the woven treatment to cool tones. The skin rule runs
on all eligible draws regardless of scene. It also protects some similarly
colored leather, paint and warm ground materials.
The fifth pass adds directional grain to eligible wood-colored surfaces,
irregular relief on eligible green cutouts, and ripple highlights on water
overlays that use the same draw state as the opening lake. These rules run
wherever the renderer encounters matching draws. The shader cannot identify
individual buildings, fences, props, bodies of water or locations. It uses
the game's existing shapes, light and fog.
The seventh pass filters magnified opaque indexed 3D surfaces. Point
sampling gains edge-aware interpolation, and bilinear sampling gets
sharper interpolation at high magnification. The sampler preserves
source alpha and skips existing high-resolution texture overrides,
transparent edges and 2D sprites.

**Scene contrast, glow and sky tone** uses the finished picture to detect bright,
saturated effects each frame. It adds a small colored halo around those pixels
before the separate runtime overlay is drawn. It also grades broad blue
regions near the top of the composition. These are screen-space estimates.
The third pass also reinforces local light and dark differences in the
finished image. Its gain is limited near strong edges. The pass reads
composited color without access to model normals or scene depth.
The finished picture may include in-game UI and prerecorded video. Both
Full HD graphics options default to on and can be disabled independently.
Changes take effect the next time the game starts.

New Mystics v0.1.2 installs prepare both shaders automatically. The launcher
also prepares them in a matching existing Mystics source folder. The original
`blit.wgsl` must match normalized SHA-256
`78239B17EC262CB1482714D57FC498E15254B4B5945BC16820C85859C9AF6E2E`
before the original Reborn module is inserted. See the [runtime MIT license](../patches/Mystics-runtime-LICENSE.txt)
and [archive pin](F1_MENU.md). Older standalone builds can continue using their
prepared terrain shader. They need a matching source build to prepare the new
effects. The legacy and software paths still run with their supported features.

## Original arena prototype

Windcut Arena is an original modeled combat-stage study. It includes a raised
platform, rounded stone blocks, copper lamps and grass geometry. Three original
tileable stone materials include base color and tangent-space normal maps.
The GLB carries meshes, point lights and named fighter and camera-target
anchors. The editable Blender scene also includes its studio lighting.

```powershell
blender --background --python-exit-code 1 --python tools/render-arena-study.py -- local/arena-study
```

The generator verifies the GLB meshes, light data, anchors and normal-map
exports. The Blender file and 1080p render are generated locally from original
code. The arena currently runs as a standalone art asset. To attach it to a
battle, the native renderer needs a way to identify the arena's background
draws, obtain the combat camera and place the mesh in the same coordinate
system as the combatants. The fight and original animation stay with the
recompiled game. A baked background can be replaced by a newly authored 3D
environment only when that connection has been made.

## NVIDIA integration

DLSS Super Resolution reconstructs resolution from inputs including motion
vectors, depth and color. Ray Reconstruction requires lighting and material
inputs in addition to temporal data. Those inputs need to come from a renderer
that knows the scene, before the final presentation pass. See NVIDIA's
[DLSS integration guide](https://github.com/NVIDIA-RTX/Streamline/blob/main/docs/ProgrammingGuideDLSS.md)
and [Ray Reconstruction guide](https://github.com/NVIDIA-RTX/Streamline/blob/main/docs/ProgrammingGuideDLSS_RR.md).

RTX Remix hooks fixed-function DirectX 8 and 9 rendering. Mystics draws PS2
GS commands through WebGPU on Vulkan or Direct3D 12. See the
[RTX Remix compatibility guide](https://github.com/NVIDIAGameWorks/toolkit-remix/blob/main/docs/introduction/intro-compatibility.md)
and [ps2-native-recomp renderer overview](https://github.com/exoteric33/ps2-native-recomp).
The implemented material and highlight effects run on the existing GPU path
and have no NVIDIA SDK requirement.

## Local visual validation

The local Windows build used Mystics v0.1.2 with the Reborn F1 patch and a
GeForce RTX 2080. The Vulkan and Direct3D 12 runs both loaded the two shaders
and drew the opening playable room at 4× internal scale. Two Vulkan captures
from the same save point show the material change on the bed linen and some
surrounding surfaces. The Vulkan presentation comparison at 1920 × 1080
isolated the highlight pass over frames 3235–3245 of the opening cutscene.
On frame 3240 it changed 81,850 of 2,073,600 pixels by up to 13 of 255 per
channel. This test covers the opening area and cutscene. Combat scenes and
long-session performance still require validation. Game captures stay local.

The fifth material pass and second presentation pass were also tested from
the same US disc save state in the opening village cutscene. Vulkan captures
at frames 3600, 3960 and 4700 show the lake and pier, tree canopies, roofs and
terrain. Direct3D 12 loaded both passes and captured frame 3600. The effects
use the original game geometry. Validating other regions and battles still
requires additional captures.

The seventh material pass and third presentation pass rendered the same
Nohl dialogue and village state on an RTX 2080. Vulkan comparison at frame
7420 changed about 13,000 pixels by at least 4/255 in raw material output.
The separate 1920 × 1080 presentation comparison changed about 1.18
million pixels, by at most 29/255 per channel. Direct3D 12 separately
loaded both shaders and captured the dialogue. Relighting is screen-wide,
with no depth buffer available to reconstruct cast shadows.
