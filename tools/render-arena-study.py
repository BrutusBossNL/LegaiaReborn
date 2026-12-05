"""Build an original 3D combat-stage prototype with reusable model assets."""

import importlib
import json
import math
import random
import struct
import sys
from pathlib import Path

import bpy

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).parent))
studio = importlib.import_module("render-hd-study")


def stone_material(name, color, seed):
    """Create tileable albedo and tangent-space normals from periodic noise."""
    size = 128
    random_values = random.Random(seed)
    layers = {n: [random_values.random() for _ in range(n * n)] for n in (4, 9, 21, 43)}

    def sample(n, x, y):
        samples = layers[n]
        x, y = x * n / size, y * n / size
        ix, iy = math.floor(x), math.floor(y)
        fx, fy = x - ix, y - iy
        wx, wy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
        a = samples[(iy % n) * n + ix % n] * (1 - wx) + samples[(iy % n) * n + (ix + 1) % n] * wx
        b = samples[((iy + 1) % n) * n + ix % n] * (1 - wx) + samples[((iy + 1) % n) * n + (ix + 1) % n] * wx
        return a * (1 - wy) + b * wy

    height = [sum(w * sample(n, x, y) for n, w in ((4, 0.41), (9, 0.27), (21, 0.19), (43, 0.13)))
              for y in range(size) for x in range(size)]
    colors, normals = [], []
    for y in range(size):
        for x in range(size):
            value = height[y * size + x]
            colors.extend([*(min(1.0, c * (0.61 + value * 0.79)) for c in color), 1.0])
            dx = height[y * size + (x + 1) % size] - height[y * size + (x - 1) % size]
            dy = height[((y + 1) % size) * size + x] - height[((y - 1) % size) * size + x]
            reciprocal = 1.0 / math.sqrt(1.0 + 2.25 * (dx * dx + dy * dy))
            normals.extend([0.5 - dx * 0.75 * reciprocal, 0.5 - dy * 0.75 * reciprocal, 0.5 + 0.5 * reciprocal, 1.0])

    material = studio.material(name, color, 0.77)
    nodes, links = material.node_tree.nodes, material.node_tree.links
    shader = nodes.get("Principled BSDF")
    for suffix, pixels in ((" Base color", colors), (" Normal", normals)):
        image = bpy.data.images.new(name + suffix, width=size, height=size, alpha=False)
        if suffix == " Normal":
            image.colorspace_settings.name = "Non-Color"
        image.pixels.foreach_set(pixels)
        image.pack()
        texture = nodes.new("ShaderNodeTexImage")
        texture.image = image
        if suffix == " Normal":
            normal_map = nodes.new("ShaderNodeNormalMap")
            links.new(texture.outputs["Color"], normal_map.inputs["Color"])
            links.new(normal_map.outputs["Normal"], shader.inputs["Normal"])
        else:
            links.new(texture.outputs["Color"], shader.inputs["Base Color"])
    return material


def cylinder(name, position, radius, depth, material, vertices=12):
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices, radius=radius, depth=depth, location=position)
    obj = bpy.context.object
    obj.name = name
    obj.data.materials.append(material)
    bevel = obj.modifiers.new("Rounded edges", "BEVEL")
    bevel.width = min(0.055, radius * 0.18)
    bevel.segments = 3
    obj.modifiers.new("Weighted normals", "WEIGHTED_NORMAL")
    return obj


def marker(name, location):
    obj = bpy.data.objects.new(name, None)
    bpy.context.collection.objects.link(obj)
    obj.location = location


def make_stage(output):
    output.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    shale = stone_material("Dark slate", (0.075, 0.099, 0.11), 54)
    limestone = stone_material("Cool limestone", (0.35, 0.39, 0.39), 218)
    copper = studio.material("Weathered copper", (0.38, 0.21, 0.087), 0.36, 0.78)
    metal = studio.material("Brushed iron", (0.055, 0.09, 0.12), 0.32, 0.68)
    glass = studio.material("Amber lamps", (0.87, 0.27, 0.049), 0.32)
    shader = glass.node_tree.nodes.get("Principled BSDF")
    shader.inputs["Emission Color"].default_value = (1.0, 0.29, 0.045, 1)
    shader.inputs["Emission Strength"].default_value = 4
    leaves = studio.material("Ochre grass blades", (0.24, 0.29, 0.11), 0.86)
    ground = stone_material("Rocky ground", (0.095, 0.125, 0.14), 152)
    studio.block("Ground", 0, 0, -0.5, 65, 65, 0.28, ground)
    cylinder("Foundation", (0, 0, -0.18), 6.0, 0.56, shale, 12)
    cylinder("Fighting platform", (0, 0, 0.13), 5.27, 0.23, limestone, 12)
    for row in range(-4, 5):
        for col in range(-4, 5):
            x, y = col * 1.10 + (row & 1) * 0.25, row * 1.07
            if math.hypot(abs(x) + 0.53, abs(y) + 0.52) < 5.02:
                studio.block("Arena paver", x, y, 0.277, 1.08, 1.048, 0.065, shale if (row + col) % 4 == 0 else limestone, 0.03)
    for index in range(9):
        angle = math.radians(15 + index * 19)
        x, y = math.cos(angle) * 5.75, math.sin(angle) * 5.75
        cylinder("Pillar base", (x, y, 0.28), 0.48, 0.51, shale, 8)
        height = 1.7 + 0.7 * math.sin(index * 0.83) ** 2
        cylinder("Ribbed pillar", (x, y, 0.44 + height / 2), 0.26, height, limestone, 8)
        cylinder("Copper collar", (x, y, 0.51 + height), 0.31, 0.14, copper, 8)
        if index % 2 == 0:
            cylinder("Lamp housing", (x, y, height + 0.77), 0.24, 0.40, metal, 8)
            cylinder("Lamp lens", (x, y, height + 0.79), 0.254, 0.21, glass, 8)
            studio.light("Amber practical light", "POINT", (x * 0.94, y * 0.94, height + 0.80),
                         155, (1.0, 0.34, 0.075), 0.4)
    for index in range(42):
        angle = index * 2.399963
        radius = 6.2 + 0.19 * (index % 11)
        x, y = math.cos(angle) * radius, math.sin(angle) * radius
        for blade in range(4):
            stem = cylinder("Grass stem", (x + blade * 0.028, y, 0.055), 0.018, 0.43 + blade * 0.055, leaves, 3)
            stem.rotation_euler.y = (blade - 1.5) * 0.24
            stem.rotation_euler.z = angle

    marker("Fighter_A", (-2.0, 0.0, 0.31))
    marker("Fighter_B", (2.0, 0.0, 0.31))
    marker("Combat_Target", (0.0, 0.0, 1.15))
    studio.light("Cool sky", "AREA", (-6, -2, 8), 1850, (0.42, 0.66, 1.0), 8, (0, 0, 0))
    studio.light("Horizon light", "AREA", (5, 8, 4), 990, (0.4, 0.72, 1.0), 6, (0, 0, 0))
    bpy.ops.object.camera_add(location=(6.3, -11.2, 5.6))
    scene.camera = bpy.context.object
    scene.camera.data.lens = 40
    studio.aim(scene.camera, (0.0, 1.2, 0.60))
    scene.world = bpy.data.worlds.new("Twilight")
    scene.world.use_nodes = True
    scene.world.node_tree.nodes["Background"].inputs[0].default_value = (0.081, 0.11, 0.19, 1)
    scene.world.node_tree.nodes["Background"].inputs[1].default_value = 0.29

    scene.render.engine = "CYCLES"
    scene.cycles.samples = 20
    scene.cycles.use_denoising = True
    scene.render.resolution_x, scene.render.resolution_y, scene.render.resolution_percentage = 1920, 1080, 100
    scene.render.filepath = str(output / "windcut-arena.png")
    bpy.ops.wm.save_as_mainfile(filepath=str(output / "windcut-arena.blend"))
    path = output / "windcut-arena.glb"
    bpy.ops.export_scene.gltf(filepath=str(path), export_apply=True, export_lights=True, export_cameras=True)
    with path.open("rb") as stream:
        stream.seek(12)
        length, chunk = struct.unpack("<I4s", stream.read(8))
        assert chunk == b"JSON"
        gltf = json.loads(stream.read(length))
    assert {"Fighter_A", "Fighter_B", "Combat_Target"} <= {node.get("name") for node in gltf["nodes"]}
    assert gltf["meshes"] and gltf["extensions"]["KHR_lights_punctual"]["lights"]
    assert sum("normalTexture" in mat for mat in gltf["materials"]) == 3
    bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    make_stage(Path(sys.argv[sys.argv.index("--") + 1]).resolve())
