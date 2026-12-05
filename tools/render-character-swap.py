"""Export two original character models with a common skeleton and animation."""

import importlib
import json
import struct
import sys
from pathlib import Path

import bpy
from mathutils import Vector

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).parent))
studio = importlib.import_module("render-hd-study")


def create_rig():
    data = bpy.data.armatures.new("Humanoid")
    rig = bpy.data.objects.new("Humanoid", data)
    bpy.context.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")

    def bone(name, head, tail, parent=None):
        joint = data.edit_bones.new(name)
        joint.head, joint.tail = head, tail
        if parent:
            joint.parent = data.edit_bones[parent]

    bone("Pelvis", (0, 0, 0.96), (0, 0, 1.12))
    bone("Spine", (0, 0, 1.12), (0, 0, 1.57), "Pelvis")
    bone("Head", (0, 0, 1.57), (0, 0, 1.89), "Spine")
    for sign, side in ((1, "L"), (-1, "R")):
        shoulder, elbow, hand = [(sign * x, 0, z) for x, z in ((0.24, 1.48), (0.44, 1.22), (0.52, 0.99))]
        bone("UpperArm." + side, shoulder, elbow, "Spine")
        bone("Forearm." + side, elbow, hand, "UpperArm." + side)
        bone("Thigh." + side, (sign * 0.13, 0, 1.02), (sign * 0.15, 0, 0.57), "Pelvis")
        bone("Shin." + side, (sign * 0.15, 0, 0.57), (sign * 0.16, 0, 0.13), "Thigh." + side)
    bpy.ops.object.mode_set(mode="OBJECT")
    rig.show_in_front = True
    return rig


def sculpt(rig, warden):
    cloth = studio.material("Woven underlayer", (0.025, 0.07, 0.11) if warden else (0.1, 0.19, 0.11))
    armor = studio.material("Armor", (0.04, 0.19, 0.29) if warden else (0.23, 0.30, 0.14), 0.42, 0.45)
    trim = studio.material("Trim", (0.67, 0.35, 0.10) if warden else (0.55, 0.21, 0.075), 0.42, 0.34)
    visor = studio.material("Visor", (0.025, 0.045, 0.05), 0.25, 0.26)
    meshes = []

    def oval(name, joint, center, radii, surface, direction=None):
        bpy.ops.mesh.primitive_uv_sphere_add(segments=24, ring_count=12, location=center)
        obj = bpy.context.object
        obj.name = name
        obj.scale = radii
        if direction is not None:
            obj.rotation_euler = direction.to_track_quat("Z", "Y").to_euler()
        obj.data.materials.append(surface)
        for face in obj.data.polygons:
            face.use_smooth = True
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
        obj.vertex_groups.new(name=joint).add(range(len(obj.data.vertices)), 1.0, "REPLACE")
        obj.modifiers.new("Humanoid skin", "ARMATURE").object = rig
        obj.parent = rig
        meshes.append(obj)

    oval("Hip wrap", "Pelvis", (0, 0, 1.02), (0.23, 0.148, 0.15), cloth)
    oval("Belt clasp", "Pelvis", (0, -0.144, 1.07), (0.066, 0.028, 0.041), trim)
    oval("Torso", "Spine", (0, 0, 1.31), (0.29 if warden else 0.21, 0.158, 0.26), armor)
    oval("Chest plate", "Spine", (0, -0.104, 1.37), (0.23 if warden else 0.16, 0.084, 0.15), trim if warden else cloth)
    oval("Collar", "Spine", (0, 0, 1.54), (0.15, 0.135, 0.065), trim)
    oval("Helmet" if warden else "Hood", "Head", (0, 0, 1.73), (0.131, 0.125 if warden else 0.151, 0.16), armor if warden else cloth)
    oval("Eye shield", "Head", (0, -0.103, 1.754), (0.117, 0.043, 0.031 if warden else 0.067), visor)
    if warden:
        oval("Helmet ridge", "Head", (0, 0.014, 1.851), (0.035, 0.108, 0.079), trim)
    else:
        oval("Face wrap", "Head", (0, -0.098, 1.673), (0.118, 0.055, 0.071), trim)
        oval("Backpack", "Spine", (0, 0.143, 1.34), (0.15, 0.109, 0.21), armor)
    for sign, side in ((1, "L"), (-1, "R")):
        for part, radius in (("UpperArm", 0.076), ("Forearm", 0.068), ("Thigh", 0.096), ("Shin", 0.075)):
            joint = part + "." + side
            joint_bone = rig.data.bones[joint]
            head, tail = joint_bone.head_local, joint_bone.tail_local
            oval(part, joint, (head + tail) / 2, (radius, radius, (tail - head).length * 0.63),
                 armor if warden or part == "Shin" else cloth, tail - head)
        oval("Shoulder guard", "UpperArm." + side, (sign * 0.29, 0, 1.45),
             (0.16, 0.138, 0.095) if warden else (0.094, 0.092, 0.069), armor)
        oval("Glove", "Forearm." + side, (sign * 0.52, 0, 0.97), (0.061, 0.056, 0.073), trim)
        oval("Boot", "Shin." + side, (sign * 0.16, -0.048, 0.086), (0.084, 0.148, 0.081), cloth)
    return meshes


def export_model(path, rig, meshes):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in [rig, *meshes]:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.gltf(filepath=str(path), use_selection=True, export_animations=True, export_yup=True)
    with path.open("rb") as stream:
        stream.seek(12)
        length, chunk_type = struct.unpack("<I4s", stream.read(8))
        assert chunk_type == b"JSON"
        gltf = json.loads(stream.read(length))
    assert len(gltf["animations"]) == 1 and gltf["animations"][0]["channels"]
    assert gltf["skins"] and any("skin" in node for node in gltf["nodes"])
    return set(gltf["nodes"][joint]["name"] for joint in gltf["skins"][0]["joints"])


def main(output):
    output.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.frame_end = 48
    rig = create_rig()
    for frame, swing in ((1, 0.0), (12, 0.55), (24, 0.0), (36, -0.55), (48, 0.0)):
        for joint, factor in (("UpperArm.R", 1.0), ("UpperArm.L", -1.0), ("Head", 0.28), ("Spine", 0.18)):
            pose = rig.pose.bones[joint]
            pose.rotation_mode = "XYZ"
            pose.rotation_euler.x = swing * factor
            pose.keyframe_insert(data_path="rotation_euler", frame=frame)
    rig.animation_data.action.name = "Guard shift"
    warden = sculpt(rig, True)
    scout = sculpt(rig, False)
    joints = export_model(output / "harbor-warden.glb", rig, warden)
    assert joints == export_model(output / "dune-scout.glb", rig, scout) == set(rig.data.bones.keys())

    second_rig = rig.copy()
    second_rig.data = rig.data.copy()
    bpy.context.collection.objects.link(second_rig)
    for mesh in scout:
        mesh.modifiers[0].object = second_rig
        mesh.parent = second_rig
    rig.location.x = -0.83
    second_rig.location.x = 0.83
    scene.frame_set(12)
    studio.block("Stage", 0, 0, -0.075, 200, 200, 0.15, studio.material("Backdrop", (0.035, 0.042, 0.062)))
    bpy.ops.object.camera_add(location=(0, -5.7, 2.45))
    scene.camera = bpy.context.object
    scene.camera.rotation_euler = (Vector((0, 0, 0.99)) - scene.camera.location).to_track_quat("-Z", "Y").to_euler()
    scene.camera.data.lens = 53
    for name, location, energy, size in (("Key", (-3, -4, 5), 650, 5), ("Fill", (4, -2, 3), 480, 4), ("Rim", (0, 2, 4), 680, 3)):
        bpy.ops.object.light_add(type="AREA", location=location)
        lamp = bpy.context.object
        lamp.name = name
        lamp.data.energy, lamp.data.size = energy, size
        lamp.rotation_euler = (Vector((0, 0, 1)) - lamp.location).to_track_quat("-Z", "Y").to_euler()
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 16
    scene.cycles.use_denoising = True
    scene.render.resolution_x, scene.render.resolution_y, scene.render.resolution_percentage = 1920, 1080, 100
    scene.render.filepath = str(output / "character-swap.png")
    bpy.ops.wm.save_as_mainfile(filepath=str(output / "character-swap.blend"))
    bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    main(Path(sys.argv[sys.argv.index("--") + 1]).resolve())
