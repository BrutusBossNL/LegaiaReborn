# Full HD terrain detail

The Windows launcher enables **Mods → Enhanced materials and sprite edges** by default in Full HD.
It can be disabled for a direct comparison at the same resolution. The change
takes effect on the next launch. Original uses the built-in renderer.

The shader adds fine, UV-anchored grass patterns and granular relief on eligible
textured 3D triangles. It estimates a surface slope from two samples of an
original procedural height pattern and changes the strength with the game's
existing vertex light. Its RGB change is applied before the game's fog. It
preserves alpha and depth and fades detail as projected texels get smaller.
The early pass selects material by color and draw state, so it can also affect
similarly colored 3D surfaces. Sprites and flat triangles bypass the pass.
The shader does not place 3D plants, add shadow casters or introduce scene lights.

The second version adds high-frequency stone and fiber patterns for eligible
muted and saturated textures, including eligible surfaces of existing models.
It preserves the original mesh, UVs and draw order. See
[modern graphics](MODERN_GRAPHICS.md) for the present pass and arena prototype.

The effect uses Mystics v0.1.2's existing `PS2_GS_SHADER` GPU override. The
launcher checks the SHA-256 of the UTF-8, LF-normalized original `gs.wgsl`,
`903D3D213B71785954EDB95728DF3BCB99BB300A0AA6087A8CB827D9859E6E37`.
It combines that local shader with LegaiaReborn's original WGSL code.
New installs made with **Build and install** get the generated shader. Builds
launched in a matching Mystics source folder generate it on first Full HD play.
An existing standalone install without the source or prepared shader keeps the
regular Full HD look. Software rendering does not use this shader.
The [MIT license for the Mystics runtime](../patches/Mystics-runtime-LICENSE.txt)
applies to its base shader. See the [provider archive pin](F1_MENU.md).

The existing native recompilation, original levels and simulation remain the
basis of the game. A later scene-aware pass could add instanced grass and
lighting-aware models by attaching at the source of terrain placements, before
the game transforms its geometry into GS draw commands. This requires
title-specific terrain data, camera transforms and placement masks. See the
[provider's explanation of the PS2 vector units](https://github.com/exoteric33/ps2-native-recomp#the-vector-units).

## Local visual validation of the first terrain pass

The local Mystics v0.1.2 Windows build with the Reborn F1 patch rendered the
same save state twice at a 4× internal scale on a GeForce RTX 2080 with an
Intel Core i9-9900K. The shader compiled and drew the opening outdoor scene
on Vulkan and Direct3D 12. On Vulkan, the captured title frame at frame 3200
matched the base renderer pixel for pixel. At frame 4410 the terrain showed
additional grass and soil detail. With the frame limiter off, the next 50
Vulkan frames had median wall time of 4.80 ms with the default shader and
4.84 ms with terrain detail. That short sample does not predict sustained
performance in other scenes or on other GPUs. The captures stay local.
