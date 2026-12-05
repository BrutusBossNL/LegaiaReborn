"""Generate original Blender geometry and 1080p renders for the HD art study."""

import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector


def material(name, color, roughness=0.55, metallic=0.0, detailed=False):
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*color, 1)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    shader = nodes.get("Principled BSDF")
    shader.inputs["Base Color"].default_value = (*color, 1)
    shader.inputs["Roughness"].default_value = roughness
    shader.inputs["Metallic"].default_value = metallic
    if detailed:
        noise = nodes.new("ShaderNodeTexNoise")
        noise.inputs["Scale"].default_value = 5
        noise.inputs["Detail"].default_value = 4
        ramp = nodes.new("ShaderNodeValToRGB")
        ramp.color_ramp.elements[0].position = 0.18
        ramp.color_ramp.elements[0].color = (*(value * 0.55 for value in color), 1)
        ramp.color_ramp.elements[1].position = 0.82
        ramp.color_ramp.elements[1].color = (*(value * 1.28 for value in color), 1)
        bump = nodes.new("ShaderNodeBump")
        bump.inputs["Strength"].default_value = 0.24
        bump.inputs["Distance"].default_value = 0.032
        links.new(noise.outputs["Fac"], ramp.inputs["Fac"])
        links.new(ramp.outputs["Color"], shader.inputs["Base Color"])
        links.new(noise.outputs["Fac"], bump.inputs["Height"])
        links.new(bump.outputs["Normal"], shader.inputs["Normal"])
    return mat


def finish(obj, surface, radius):
    obj.data.materials.append(surface)
    if radius > 0:
        bevel = obj.modifiers.new("Modeled edge radius", "BEVEL")
        bevel.width = radius
        bevel.segments = 4
        bevel.harden_normals = True
        normals = obj.modifiers.new("Weighted shading normals", "WEIGHTED_NORMAL")
        normals.keep_sharp = True
    return obj


def block(name, x, y, z, width, depth, height, surface, radius=0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=(x, y, z))
    obj = bpy.context.object
    obj.name = name
    obj.scale = (width, depth, height)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return finish(obj, surface, radius)


def arch_stone(x, z, index, subdivisions, surface, radius):
    inner, outer, depth = 1.07, 1.57, 0.78
    start = math.pi * index / 9 + 0.013
    end = math.pi * (index + 1) / 9 - 0.013
    vertices = []
    for step in range(subdivisions + 1):
        angle = start + (end - start) * step / subdivisions
        for r, y in ((inner, -depth / 2), (outer, -depth / 2), (outer, depth / 2), (inner, depth / 2)):
            vertices.append((x + r * math.cos(angle), y, z + r * math.sin(angle)))
    faces = [(3, 2, 1, 0)]
    for step in range(subdivisions):
        base = step * 4
        for edge in range(4):
            a, b = base + edge, base + (edge + 1) % 4
            faces.append((a, b, b + 4, a + 4))
    faces.append(tuple(range(len(vertices) - 4, len(vertices))))
    mesh = bpy.data.meshes.new("Original voussoir mesh")
    mesh.from_pydata(vertices, [], faces)
    mesh.update()
    obj = bpy.data.objects.new("Arch stone %02d" % index, mesh)
    bpy.context.collection.objects.link(obj)
    bpy.ops.object.select_all(action="DESELECT")
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    obj.select_set(False)
    if subdivisions > 1:
        for face in mesh.polygons:
            face.use_smooth = True
    finish(obj, surface, radius)


def exhibit(x, treatment):
    rounded = treatment != "Hard edges"
    modern = treatment == "Modern lighting and materials"
    edge = 0.066 if rounded else 0
    group = bpy.data.collections.new(treatment)
    bpy.context.scene.collection.children.link(group)
    bpy.context.view_layer.active_layer_collection = bpy.context.view_layer.layer_collection.children[group.name]

    slate = material(treatment + " / slate", (0.18, 0.28, 0.30), detailed=modern)
    pale = material(treatment + " / limestone", (0.38, 0.49, 0.47), detailed=modern)
    dark = material(treatment + " / plinth", (0.06, 0.105, 0.12), detailed=modern)
    brass = material(treatment + " / brass", (0.56, 0.32, 0.10), 0.31, 0.73 if modern else 0)
    block("Lower foundation", x, 0, 0.17, 3.70, 2.45, 0.34, dark, edge)
    block("Threshold", x, 0, 0.40, 3.42, 2.14, 0.15, slate, edge / 2)
    block("Threshold trim", x, -1.08, 0.35, 3.18, 0.065, 0.055, brass, edge / 5)
    for side in (-1, 1):
        pier = x + side * 1.31
        block("Foot", pier, 0, 0.57, 0.86, 0.96, 0.18, pale, edge / 2)
        for row in range(4):
            block("Pier block %d" % row, pier, 0, 0.86 + row * 0.38,
                  0.58, 0.74, 0.366, pale if row % 2 == 0 else slate, edge)
        block("Crown", pier, 0, 2.18, 0.76, 0.89, 0.17, pale, edge / 2)
        block("Brass pier inlay", pier, -0.389, 1.40, 0.08, 0.055, 0.69, brass, edge / 5)
    for index in range(9):
        arch_stone(x, 2.31, index, 5 if rounded else 1, brass if index == 4 else pale if index % 2 == 0 else slate, edge)
    if modern:
        light("Amber material accent", "POINT", (x + 0.90, -1.40, 1.65), 140, (1.0, 0.49, 0.18), 0.45)


def aim(obj, point):
    obj.rotation_euler = (Vector(point) - obj.location).to_track_quat("-Z", "Y").to_euler()


def light(name, kind, position, power, color, size, target=None):
    source = bpy.data.lights.new(name, kind)
    source.energy = power
    source.color = color
    if kind == "AREA":
        source.shape = "DISK"
        source.size = size
    else:
        source.shadow_soft_size = size
    obj = bpy.data.objects.new(name, source)
    bpy.context.collection.objects.link(obj)
    obj.location = position
    if target is not None:
        aim(obj, target)


def label(camera, text, x, y, height, surface, align="CENTER"):
    curve = bpy.data.curves.new(text, "FONT")
    curve.body = text
    curve.align_x = align
    curve.size = height
    curve.space_character = 1.05
    obj = bpy.data.objects.new(text, curve)
    bpy.context.collection.objects.link(obj)
    obj.parent = camera
    obj.location = (x, y, -6.0)
    curve.materials.append(surface)
    return obj


def render_study(out):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 20
    scene.cycles.use_denoising = True
    scene.render.resolution_x = 1920
    scene.render.resolution_y = 1080
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.view_settings.view_transform = "AgX"
    scene.world = bpy.data.worlds.new("Slate studio")
    scene.world.use_nodes = True
    scene.world.node_tree.nodes["Background"].inputs[0].default_value = (0.13, 0.18, 0.25, 1)
    scene.world.node_tree.nodes["Background"].inputs[1].default_value = 0.34

    block("Studio floor", 0, 0, -0.13, 200, 200, 0.24, material("Matte studio floor", (0.023, 0.035, 0.048)))
    for x, treatment in ((-4.9, "Hard edges"), (0, "Rounded geometry"), (4.9, "Modern lighting and materials")):
        exhibit(x, treatment)
    bpy.context.view_layer.active_layer_collection = bpy.context.view_layer.layer_collection
    light("Soft daylight", "AREA", (-6, -7, 9), 2050, (0.70, 0.83, 1.0), 8, (0, 0, 1.5))
    light("Soft fill", "AREA", (7, -4, 7), 1450, (1.0, 0.89, 0.78), 7, (0, 0, 1.8))
    light("Back edge", "AREA", (3, 5, 6), 2000, (0.46, 0.72, 1.0), 6, (0, 0, 1.5))

    data = bpy.data.cameras.new("Study camera")
    camera = bpy.data.objects.new("Study camera", data)
    scene.collection.objects.link(camera)
    scene.camera = camera
    data.type = "ORTHO"
    data.ortho_scale = 16.3
    camera.location = (2.1, -22, 10.1)
    aim(camera, (0, 0, 1.75))

    typeface = bpy.data.materials.new("Warm white lettering")
    typeface.use_nodes = True
    shader = typeface.node_tree.nodes.new("ShaderNodeEmission")
    shader.inputs["Color"].default_value = (0.80, 0.85, 0.90, 1)
    typeface.node_tree.links.new(shader.outputs[0], typeface.node_tree.nodes.get("Material Output").inputs["Surface"])
    labels = [label(camera, "GEOMETRY STUDY", -7.40, 3.76, 0.38, typeface, "LEFT")]
    for x, text in ((-4.88, "01  HARD EDGES"), (0, "02  ROUNDED GEOMETRY"), (4.88, "03  MATERIALS + LIGHT")):
        labels.append(label(camera, text, x, -3.30, 0.245, typeface))
    scene.render.filepath = "//comparison-1080p.png"
    bpy.ops.wm.save_as_mainfile(filepath=str(out / "LegaiaReborn-HD-study.blend"))
    bpy.ops.render.render(write_still=True)

    for item in labels:
        item.hide_render = True
    for name in ("Hard edges", "Rounded geometry"):
        bpy.data.collections[name].hide_render = True
    camera.location = (8.3, -11.5, 5.3)
    aim(camera, (4.9, 0, 1.82))
    data.ortho_scale = 8.5
    scene.render.filepath = "//hero-1080p.png"
    bpy.ops.render.render(write_still=True)

    bpy.ops.object.select_all(action="DESELECT")
    for obj in bpy.data.collections["Modern lighting and materials"].objects:
        if obj.type == "MESH":
            obj.location.x -= 4.9
            obj.select_set(True)
    bpy.ops.export_scene.gltf(
        filepath=str(out / "rounded-gate.glb"),
        export_format="GLB",
        use_selection=True,
        export_apply=True,
    )


if __name__ == "__main__":
    destination = Path(sys.argv[sys.argv.index("--") + 1]).resolve()
    destination.mkdir(parents=True, exist_ok=True)
    render_study(destination)
