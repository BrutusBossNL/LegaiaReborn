"""Create a smooth original portrait study using the pinned CC0 MakeHuman base mesh."""

import hashlib
import importlib
import sys
from pathlib import Path

import bpy
from mathutils import Vector

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).parent))
studio = importlib.import_module("render-hd-study")
BASE_SHA256 = "8e761e6624b8f54536409135d1636da63b32486a90d4897f84e121d144f6fb4c"
SKIN_SHA256 = "3f94f3f6a5cab92dedf5cce392a87332312fc435f1cb44c6e7b897daef9a5fbb"


def world_position(position):
    x, y, z = position
    return Vector((x * 0.10, -z * 0.10, (y - 6.05) * 0.10))


def read_bust(path):
    source = path.read_bytes()
    if hashlib.sha256(source).hexdigest() != BASE_SHA256:
        raise ValueError("The MakeHuman base mesh does not match the reviewed revision.")
    positions, texcoords, polygons, face_texcoords = [], [], [], []
    eye_joints = {"joint-l-eye": set(), "joint-r-eye": set()}
    group = ""
    for line in source.decode("utf-8").splitlines():
        fields = line.split()
        if not fields:
            continue
        if fields[0] == "v":
            positions.append(tuple(map(float, fields[1:4])))
        elif fields[0] == "vt":
            texcoords.append(tuple(map(float, fields[1:3])))
        elif fields[0] == "g":
            group = fields[1]
        elif fields[0] == "f" and (group == "body" or group in eye_joints):
            indices = [int(corner.split("/")[0]) - 1 for corner in fields[1:]]
            if group in eye_joints:
                eye_joints[group].update(indices)
            elif all(positions[i][1] > 6.05 for i in indices):
                polygons.append(indices)
                face_texcoords.append([texcoords[int(corner.split("/")[1]) - 1] for corner in fields[1:]])

    used = sorted({index for face in polygons for index in face})
    remap = {index: number for number, index in enumerate(used)}
    vertices = [world_position(positions[index]) for index in used]
    return vertices, [[remap[i] for i in polygon] for polygon in polygons], face_texcoords, [
        sum((world_position(positions[i]) for i in indices), Vector((0, 0, 0))) / len(indices)
        for indices in eye_joints.values()
    ], remap, positions


def skin(texture):
    mat = studio.material("Skin with soft scattering", (0.50, 0.24, 0.145), 0.48)
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    shader = nodes.get("Principled BSDF")
    shader.inputs["Subsurface Weight"].default_value = 0.16
    shader.inputs["Subsurface Scale"].default_value = 0.008
    if texture:
        if hashlib.sha256(texture.read_bytes()).hexdigest() != SKIN_SHA256:
            raise ValueError("The skin albedo does not match the reviewed CC0 source.")
        tex = nodes.new("ShaderNodeTexImage")
        tex.image = bpy.data.images.load(str(texture), check_existing=True)
        tex.image.pack()
        links.new(tex.outputs["Color"], shader.inputs["Base Color"])
    noise = nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 82
    noise.inputs["Detail"].default_value = 2
    bump = nodes.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.12
    bump.inputs["Distance"].default_value = 0.00008
    links.new(noise.outputs["Fac"], bump.inputs["Height"])
    links.new(bump.outputs["Normal"], shader.inputs["Normal"])
    return mat


def oval(name, center, radii, material):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=42, ring_count=28, location=center)
    obj = bpy.context.object
    obj.name = name
    obj.scale = radii
    obj.data.materials.append(material)
    for poly in obj.data.polygons:
        poly.use_smooth = True
    return obj


def main(source, output, texture):
    output.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0
    scene = bpy.context.scene
    vertices, faces, texcoords, eyes, _, _ = read_bust(source)
    mesh = bpy.data.meshes.new("CC0 portrait surface")
    mesh.from_pydata(vertices, [], faces)
    mesh.update()
    obj = bpy.data.objects.new("Original portrait study", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(skin(texture))
    uv = mesh.uv_layers.new(name="MakeHuman skin coordinates")
    for poly, coords in zip(mesh.polygons, texcoords):
        poly.use_smooth = True
        for loop_index, coord in zip(poly.loop_indices, coords):
            uv.data[loop_index].uv = coord
    subdivision = obj.modifiers.new("Smooth anatomical contours", "SUBSURF")
    subdivision.levels = subdivision.render_levels = 2

    sclera = studio.material("Natural sclera", (0.60, 0.51, 0.43), 0.29)
    iris = studio.material("Amber iris", (0.105, 0.060, 0.030), 0.35)
    pupil = studio.material("Pupil", (0.008, 0.006, 0.005), 0.17)
    for eye in eyes:
        oval("Eyeball", eye, (0.012, 0.0125, 0.012), sclera)
        oval("Iris", eye + Vector((0, -0.0118, 0)), (0.0051, 0.0016, 0.0051), iris)
        oval("Pupil", eye + Vector((0, -0.01335, 0)), (0.00235, 0.00045, 0.00235), pupil)
    collar = studio.material("Slate wool", (0.026, 0.039, 0.043), 0.83, detailed=True)
    oval("Tailored shoulder base", (0, -0.028, -0.031), (0.132, 0.076, 0.045), collar)
    oval("Dark collar", (0, -0.047, 0.009), (0.051, 0.049, 0.023), collar)
    scene.world = bpy.data.worlds.new("Portrait studio")
    scene.world.use_nodes = True
    scene.world.node_tree.nodes["Background"].inputs[0].default_value = (0.07, 0.095, 0.13, 1)
    studio.light("Softbox", "AREA", (-0.33, -0.43, 0.46), 15, (1.0, 0.84, 0.70), 0.30, (0, -0.10, 0.14))
    studio.light("Cool fill", "AREA", (0.30, -0.22, 0.26), 5, (0.60, 0.77, 1.0), 0.31, (0, -0.10, 0.14))
    studio.light("Rim", "AREA", (0.22, 0.10, 0.38), 9, (0.68, 0.83, 1.0), 0.23, (0, -0.10, 0.14))
    bpy.ops.object.camera_add(location=(0.22, -0.57, 0.19))
    scene.camera = bpy.context.object
    scene.camera.data.lens = 60
    studio.aim(scene.camera, (0.0, -0.07, 0.12))
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 32
    scene.cycles.use_denoising = True
    scene.render.resolution_x, scene.render.resolution_y, scene.render.resolution_percentage = 1280, 1280, 100
    scene.render.filepath = str(output / "skin-portrait.png")
    bpy.ops.wm.save_as_mainfile(filepath=str(output / "skin-portrait.blend"))
    bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:]
    main(Path(args[0]).resolve(), Path(args[1]).resolve(), Path(args[2]).resolve() if len(args) > 2 else None)
