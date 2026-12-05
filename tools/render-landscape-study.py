"""Generate original terrain, stones and dense geometric grass for a 3D foliage study."""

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
arena = importlib.import_module("render-arena-study")


def trail(y):
    return 0.60 * math.sin(y * 0.47) + 0.16 * y


def trail_half_width(y):
    return 0.66 + 0.12 * math.sin(y * 1.77) + 0.045 * math.sin(y * 5.1)


def elevation(x, y):
    bed = 0.26 * math.sin(x * 0.41 + y * 0.25) + 0.19 * math.cos(y * 0.43 - x * 0.32)
    hills = 0.96 * math.exp(-((x + 5.3) ** 2 + (y - 2.8) ** 2) / 14.0)
    road = 0.16 * math.exp(-((x - trail(y)) / 0.93) ** 4)
    return bed + hills - road + 0.027 * math.sin(x * 2.9 + y * 3.2)


def mesh_object(name, vertices, faces, materials):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(vertices, [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    for material in materials:
        mesh.materials.append(material)
    return obj


def terrain(soil, meadow):
    cells = 112
    step = 24.0 / cells
    side, path = 52, 8
    vertices = []
    for row in range(cells + 1):
        y = row * step - 12
        left, right = trail(y) - trail_half_width(y), trail(y) + trail_half_width(y)
        xs = [-12 + (left + 12) * i / side for i in range(side)]
        xs += [left + (right - left) * i / path for i in range(path)]
        xs += [right + (12 - right) * i / side for i in range(side + 1)]
        vertices.extend((x, y, elevation(x, y)) for x in xs)
    faces = []
    for y in range(cells):
        for x in range(cells):
            corner = y * (cells + 1) + x
            faces.append((corner, corner + 1, corner + cells + 2, corner + cells + 1))
    ground = mesh_object("Rolling terrain and dirt path", vertices, faces, [soil, meadow])
    uv = ground.data.uv_layers.new(name="Ground coordinates")
    for face in ground.data.polygons:
        column = face.index % cells
        face.material_index = int(not side <= column < side + path)
        face.use_smooth = True
        for index in face.loop_indices:
            p = ground.data.vertices[ground.data.loops[index].vertex_index].co
            uv.data[index].uv = p.x * 0.44, p.y * 0.44


def grass(materials, rng, stone_footprints):
    vertices, faces, colors = [], [], []
    for _ in range(8800):
        x, y = rng.uniform(-9.0, 9.0), rng.uniform(-8.0, 11.0)
        distance = abs(x - trail(y))
        bare_edge = trail_half_width(y)
        density = 0.67 + 0.29 * math.sin(x * 1.8 + y * 1.1) * math.cos(y * 1.42)
        if distance < bare_edge or rng.random() > density:
            continue
        tuft_size = rng.uniform(0.65, 1.28) * min(1.0, 0.35 + (distance - bare_edge) * 1.8)
        for _ in range(rng.randint(3, 7)):
            px, py = x + rng.uniform(-0.15, 0.15), y + rng.uniform(-0.15, 0.15)
            if abs(px - trail(py)) < trail_half_width(py):
                continue
            if any((px - sx) ** 2 + (py - sy) ** 2 < sr * sr for sx, sy, sr in stone_footprints):
                continue
            angle = rng.uniform(0, math.tau)
            dx, dy = math.cos(angle), math.sin(angle)
            height = tuft_size * rng.uniform(0.092, 0.38)
            lean = height * rng.uniform(0.17, 0.91)
            width = rng.uniform(0.011, 0.037)
            z = elevation(px, py) - 0.014
            start = len(vertices)
            color = rng.randrange(len(materials))
            for t in (0.0, 0.29, 0.60, 0.83, 1.0):
                qx, qy = px + dx * lean * t * t, py + dy * lean * t * t
                qz = z + height * (t - t * t * 0.09)
                w = width * max(0.045, (1.0 - t) ** 0.8) * 0.5
                vertices.extend(((qx - dy * w, qy + dx * w, qz), (qx, qy, qz + w * 0.38),
                                 (qx + dy * w, qy - dx * w, qz)))
            for row in range(4):
                k = start + row * 3
                faces.extend(((k, k + 1, k + 4, k + 3), (k + 1, k + 2, k + 5, k + 4)))
                colors.extend((color, color))
    field = mesh_object("Grass blades with folded cross-sections", vertices, faces, materials)
    for face, color in zip(field.data.polygons, colors):
        face.material_index = color
        face.use_smooth = True
    return len(vertices) // 15


def rocks(material, rng):
    footprints = []
    for i in range(56):
        y = rng.uniform(-7.0, 11.0)
        x = trail(y) + rng.choice((-1, 1)) * rng.uniform(1.14, 8.5)
        r = rng.uniform(0.065, 0.39) if i < 43 else rng.uniform(0.36, 0.89)
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=3, radius=r, location=(x, y, elevation(x, y) - r * 0.18))
        obj = bpy.context.object
        obj.name = "Weathered fieldstone"
        obj.scale = (rng.uniform(0.78, 1.38), rng.uniform(0.72, 1.29), rng.uniform(0.43, 0.79))
        obj.rotation_euler.z = rng.uniform(0, math.tau)
        for vertex in obj.data.vertices:
            p = vertex.co / r
            vertex.co *= 1 + 0.12 * math.sin(p.x * 6 + p.y * 7) * math.cos(p.z * 5 - p.y * 4)
        for polygon in obj.data.polygons:
            polygon.use_smooth = True
        obj.data.materials.append(material)
        footprints.append((x, y, r * max(obj.scale.x, obj.scale.y) + 0.03))
    return footprints


def meadow_material(texture):
    mat = studio.material("Meadow albedo", (0.14, 0.19, 0.074), 0.93, detailed=texture is None)
    if texture:
        image = bpy.data.images.load(str(texture), check_existing=True)
        image.pack()
        nodes = mat.node_tree.nodes
        tex = nodes.new("ShaderNodeTexImage")
        tex.image = image
        mat.node_tree.links.new(tex.outputs["Color"], nodes.get("Principled BSDF").inputs["Base Color"])
    return mat


def main(output, texture):
    output.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0
    scene = bpy.context.scene
    rng = random.Random(227)
    soil = arena.stone_material("Dirt and gravel", (0.26, 0.165, 0.081), 652)
    rock = arena.stone_material("Partly buried fieldstones", (0.24, 0.27, 0.24), 291)
    blades = [studio.material("Grass blade %d" % i, color, 0.82)
              for i, color in enumerate(((0.10, 0.17, 0.038), (0.18, 0.28, 0.073),
                                        (0.28, 0.34, 0.093), (0.42, 0.38, 0.135)))]
    terrain(soil, meadow_material(texture))
    blade_count = grass(blades, rng, rocks(rock, rng))

    studio.light("Warm sun", "SUN", (3, -4, 5), 2.2, (1.0, 0.77, 0.50), 0.0, (0, 0, 0))
    bpy.data.lights["Warm sun"].angle = math.radians(7)
    studio.light("Cool sky fill", "AREA", (-3, 5, 6), 615, (0.60, 0.78, 1), 8, (0, 0, 0))
    scene.world = bpy.data.worlds.new("Outdoor sky")
    scene.world.use_nodes = True
    scene.world.node_tree.nodes["Background"].inputs[0].default_value = (0.31, 0.43, 0.59, 1)
    scene.world.node_tree.nodes["Background"].inputs[1].default_value = 0.38
    bpy.ops.object.camera_add(location=(3.3, -4.7, 1.55))
    scene.camera = bpy.context.object
    scene.camera.data.lens = 35
    studio.aim(scene.camera, (0.1, 0.60, 0.45))
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 20
    scene.cycles.use_denoising = True
    scene.render.resolution_x, scene.render.resolution_y, scene.render.resolution_percentage = 1920, 1080, 100
    scene.render.filepath = str(output / "meadow-3d.png")
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGB"
    bpy.ops.wm.save_as_mainfile(filepath=str(output / "meadow-3d.blend"))
    path = output / "meadow-3d.glb"
    bpy.ops.export_scene.gltf(filepath=str(path), export_lights=True, export_cameras=True)
    with path.open("rb") as stream:
        stream.seek(12)
        length, chunk = struct.unpack("<I4s", stream.read(8))
        assert chunk == b"JSON"
        gltf = json.loads(stream.read(length))
    assert blade_count > 10000 and gltf["meshes"] and gltf["extensions"]["KHR_lights_punctual"]["lights"]
    print(f"Exported {blade_count:,} blades as 3D mesh geometry.")
    bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:]
    main(Path(args[0]).resolve(), Path(args[1]).resolve() if len(args) > 1 else None)
