# 1080p geometry study

The study uses an original stone arch built in Blender. It compares a faceted
base mesh, modeled bevels and a smoother arch, then the same rounded geometry
with procedural stone, brass and accent lighting. The camera, base lighting and
overall dimensions are shared in the comparison.

Run with Blender 4.5 from the source checkout:

```powershell
blender --background --python-exit-code 1 --python tools/render-hd-study.py -- local/hd-study
```

The ignored output directory contains the editable Blender scene, two native
1920×1080 PNG renders and a GLB of the rounded model. The GLB includes evaluated
bevel geometry and basic materials. The procedural stone and studio lighting
are in the Blender scene. Recreating that surface look in another engine
requires baking textures or rebuilding the material there.

The study uses independently authored geometry and procedural materials. It
has no dependency on a PS2 image, the recompilation backend or game assets.
Mystics continues to render the original levels with its own renderer.
