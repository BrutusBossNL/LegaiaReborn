# Geometric grass and landscaped terrain

The original meadow study uses bent, tapered grass blades with folded
cross-sections. Its dirt trail follows an actual depression in the terrain
mesh. The larger rocks have their own geometry. Thin edge grass and denser
clumps are placed by distance from the trail and by seeded density patches.
The Blender Cycles preview includes directional light and real cast shadows.
The tested GLB exports 24,423 grass blades, terrain, rocks, materials and a
directional light.

Generate the editable scene, 1080p preview and GLB using Blender 4.5:

```powershell
blender --background --python-exit-code 1 --python tools/render-landscape-study.py -- local/landscape-study local/landscape-study/meadow-albedo.png
```

The last argument optionally uses an original, project-local ImageGen ground
albedo underneath the grass geometry. The generator provides procedural bare
ground, stone and a meadow material without that argument. Neither version
uses the game disc. The models and captures live in the ignored local folder.

## Generate grass across multiple terrain meshes

`scatter-terrain-foliage.py` accepts a terrain GLB and one or more exact
material names. It evaluates mesh transforms and scatters folded 3D blades
in world space. Placement is weighted by triangle area, with adjustable
blades per square metre, slope limit, seed and maximum blade count. Roads
can use a different material. The resulting GLB includes the input geometry
and a separate grass mesh.

```powershell
blender --background --python-exit-code 1 --python tools/scatter-terrain-foliage.py -- area.glb local/area-with-grass.glb --material Meadow --material Verge --density 48 --slope 38
```

In the synthetic multi-region validation, the generator exported 1,536
blades across two transformed terrain meshes and skipped a dirt street and
a steep grass-tagged cliff. This tool operates on existing GLB terrain
inputs. Game-wide use still requires a runtime adapter to the game's
terrain meshes, placement masks and camera.

ImageGen prompt for `meadow-albedo.png`:

> Generate an original photorealistic square PBR base-color game texture for rough village meadow ground. Perfectly top-down orthographic close view of about one meter of short irregular grass, fine thin blades curled in many directions, tightly interleaved olive, muted fresh green, dry straw, and scattered small patches of brown loam. Distributed across the whole square, natural clusters at mixed scales. Flat overcast illumination with no baked directional shadows, no highlights, no depth of field, no perspective, no large rocks, no flowers, no background, no text. Aim for a seamless tile across all four edges. This is independent original material art; no existing game assets or reference images.

## Runtime integration

The existing shader override receives already projected graphics primitives.
Stable grass placement in the village needs terrain coordinates, material
regions and a camera transform before projection. A first runtime integration
should export one terrain region and its material mask, attach the original
grass geometry, and validate depth against moving characters and cutscene
cameras. The meadow GLB is currently a standalone asset. The live shader's
grass treatment adds color and microrelief within the existing surfaces.

The Windows shader was exercised in Mystics v0.1.2 with the Reborn F1 patch
at 1920 × 1080 and 4× internal scale on a GeForce RTX 2080. Captures of the
same village view on Vulkan at frames 4130 and 4700 showed the new ground
pattern. Direct3D 12 also compiled and rendered the village. Vulkan dialogue
captures at frames 7215 and 7250 retained the original font; no clear
improvement was measured for that specific dialogue text.

DLSS Super Resolution requires corresponding depth, motion-vector and color
buffers. Ray Reconstruction requires ray-traced input and material data,
including surface normals and roughness. The Cycles preview uses its own
3D scene, so it demonstrates offline ray-traced shadows in the original
meadow. See the [DLSS guide](https://github.com/NVIDIA-RTX/Streamline/blob/main/docs/ProgrammingGuideDLSS.md)
and [Ray Reconstruction guide](https://github.com/NVIDIA-RTX/Streamline/blob/main/docs/ProgrammingGuideDLSS_RR.md).
