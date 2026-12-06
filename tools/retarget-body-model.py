"""Export an independent CC0 body rig with a local Legaia 2 motion clip."""

import argparse
import hashlib
import importlib
import json
import math
import sys
import tempfile
from pathlib import Path

import bpy
from mathutils import Vector


sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).parent))
motion = importlib.import_module("retarget-portrait-motion")
portrait = importlib.import_module("render-skin-study")
rig_tools = importlib.import_module("build-portrait-rig")
export = importlib.import_module("render-character-swap")
disc_tools = importlib.import_module("build-language-mod")

MAYA = {
    "root": "jnt19_1", "spine05": "jnt20_1", "head": "jnt24_1",
    "clavicle.L": "jnt23_1", "upperarm01.L": "jnt16_1", "lowerarm01.L": "jnt16_2", "wrist.L": "myalh00",
    "clavicle.R": "jnt21_1", "upperarm01.R": "jnt12_1", "lowerarm01.R": "jnt12_2", "wrist.R": "myarh00",
    "upperleg01.L": "jnt18_1", "lowerleg01.L": "jnt18_2", "foot.L": "myall00",
    "upperleg01.R": "jnt13_1", "lowerleg01.R": "jnt13_2", "foot.R": "myarl00",
}
SHARON = {
    "root": "wt00", "spine01": "bd00", "spine05": "bd01", "neck03": "nk00", "head": "hd00",
    "clavicle.L": "ls00", "upperarm01.L": "lh00", "lowerarm01.L": "lh01", "wrist.L": "ronlh02",
    "clavicle.R": "rs00", "upperarm01.R": "rh00", "lowerarm01.R": "rh01", "wrist.R": "ronrh02",
    "upperleg01.L": "lf00", "lowerleg01.L": "lf01", "foot.L": "lf02",
    "upperleg01.R": "rf00", "lowerleg01.R": "rf01", "foot.R": "rf02",
}
PROFILES = {
    "maya-battle": ("data/battle/ply01.mov", "myadef", "myarun", MAYA),
    "maya-field": ("data/battle/mya_f.mov", "myadef", "myaalk1", MAYA),
    "maya-cutscene": ("data/field/aa_pam/camp.mov", "myastd", "myafmes04", MAYA),
    "sharon-battle": ("data/battle/ply03.mov", "ronstd", "ronrun", SHARON),
    "sharon-field": ("data/battle/fsharon.mov", "fronstd", "fronalk", SHARON),
    "sharon-cutscene": ("data/field/aa_pam/camp.mov", "fronstd", "ronfmes03", SHARON),
}
BONES = frozenset(MAYA) | SHARON.keys() | {"spine03", "neck01"}


def donor_surface(path):
    source = rig_tools.pinned(path, portrait.BASE_SHA256)
    positions, texture, faces = [], [], []
    group = None
    for row in source.splitlines():
        parts = row.split()
        if not parts:
            continue
        if parts[0] == "v":
            positions.append(tuple(map(float, parts[1:4])))
        elif parts[0] == "vt":
            texture.append(tuple(map(float, parts[1:3])))
        elif parts[0] == "g":
            group = parts[1]
        elif parts[0] == "f" and group == "body":
            faces.append([tuple(int(index) - 1 for index in corner.split("/")[:2]) for corner in parts[1:]])
    used = sorted({vertex for face in faces for vertex, _ in face})
    remap = {vertex: index for index, vertex in enumerate(used)}
    floor = min(positions[vertex][1] for vertex in used)
    world = [Vector((x / 10, -z / 10, (y - floor) / 10)) for x, y, z in positions]
    return world, remap, [[remap[v] for v, _ in face] for face in faces], [texture[uv] for face in faces for _, uv in face]


def make_body(directory):
    points, remap, faces, uvs = donor_surface(directory / "base.obj")
    definition = json.loads(rig_tools.pinned(directory / "default.mhskel", rig_tools.RIG_SHA))
    weights = json.loads(rig_tools.pinned(directory / "default_weights.mhw", rig_tools.WEIGHTS_SHA))["weights"]
    armature = bpy.data.armatures.new("Replacement skeleton")
    rig = bpy.data.objects.new("Replacement rig", armature)
    bpy.context.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")

    def retained(bone):
        while bone and bone not in BONES:
            bone = definition["bones"][bone]["parent"]
        return bone

    def joint(name):
        vertices = definition["joints"][name]
        return sum((points[index] for index in vertices), Vector()) / len(vertices)

    for name in sorted(BONES):
        bone = armature.edit_bones.new(name)
        spec = definition["bones"][name]
        bone.head, bone.tail = joint(spec["head"]), joint(spec["tail"])
    for name in sorted(BONES):
        parent = retained(definition["bones"][name]["parent"])
        if parent:
            armature.edit_bones[name].parent = armature.edit_bones[parent]
    bpy.ops.object.mode_set(mode="OBJECT")

    mesh = bpy.data.meshes.new("CC0 donor surface")
    mesh.from_pydata([points[index] for index in remap], [], faces)
    mesh.update()
    uv_map = mesh.uv_layers.new(name="Donor UV")
    for entry, uv in zip(uv_map.data, uvs):
        entry.uv = uv
    body = bpy.data.objects.new("CC0 replacement body", mesh)
    bpy.context.collection.objects.link(body)
    body.parent = rig
    modifier = body.modifiers.new("Replacement deformation", "ARMATURE")
    modifier.object = rig
    mesh.materials.append(portrait.skin(directory / "skin-albedo.png"))
    for face in mesh.polygons:
        face.use_smooth = True

    groups = {name: body.vertex_groups.new(name=name) for name in sorted(BONES)}
    influences = [{} for _ in remap]
    for name, entries in weights.items():
        target = retained(name) or "root"
        for original, amount in entries:
            if original in remap and amount > 0:
                weights_at_vertex = influences[remap[original]]
                weights_at_vertex[target] = weights_at_vertex.get(target, 0) + amount
    for index, assignment in enumerate(influences):
        ordered = sorted(assignment.items(), key=lambda entry: entry[1], reverse=True)[:4]
        if not ordered:
            raise ValueError(f"Donor vertex {index} has no retained rig influence.")
        total = sum(weight for _, weight in ordered)
        for name, weight in ordered:
            groups[name].add([index], weight / total, "REPLACE")
    return body, rig


def joint_map(clip, names):
    lookup = {}
    for index, bone in enumerate(clip["bones"]):
        name = bone["name"]
        if name in names:
            if name in lookup:
                raise ValueError(f"{clip['name']} repeats joint {name}.")
            lookup[name] = index
    if names != lookup.keys():
        raise ValueError(f"{clip['name']} lacks expected source joints: {sorted(names - lookup.keys())}")
    return lookup


def apply_motion(rig, neutral, clip, mapping):
    names = set(mapping.values())
    rest_indices, clip_indices = joint_map(neutral, names), joint_map(clip, names)
    rest_bones = neutral["bones"]
    neutral_world = {}

    def rest_orientation(index):
        if index not in neutral_world:
            bone = rest_bones[index]
            local = motion.game_rotation(bone, neutral["key_step"], 0)
            parent = bone["parent"]
            neutral_world[index] = local if parent is None else rest_orientation(parent) @ local
        return neutral_world[index]

    moved = set()
    for target, source in mapping.items():
        source_bone = clip["bones"][clip_indices[source]]
        rest_index = rest_indices[source]
        reference = motion.game_rotation(rest_bones[rest_index], neutral["key_step"], 0)
        target_bone = rig.pose.bones[target]
        axes = target_bone.bone.matrix_local.to_quaternion().inverted() @ motion.SOURCE_TO_BLENDER @ rest_orientation(rest_index)
        target_bone.rotation_mode = "QUATERNION"
        previous = first = None
        for frame in range(clip["frames"]):
            delta = reference.inverted() @ motion.game_rotation(source_bone, clip["key_step"], frame)
            rotation = axes @ delta @ axes.inverted()
            if previous is not None and rotation.dot(previous) < 0:
                rotation.negate()
            if first is None:
                first = rotation.copy()
            elif abs(rotation.dot(first)) < math.cos(math.radians(1) / 2):
                moved.add(target)
            target_bone.rotation_quaternion = rotation
            target_bone.keyframe_insert(data_path="rotation_quaternion", frame=frame + 1, group=target)
            previous = rotation
    if len(moved) < 3:
        raise ValueError("The selected motion did not animate at least three mapped joints.")
    rig.animation_data.action.name = clip["name"]
    return moved


def verify_body_deformation(body, scene, frames):
    count = len(body.data.vertices)
    vertices = range(0, count, max(1, count // 48))
    samples = []
    for frame in (1, max(2, frames // 3), max(2, frames * 2 // 3)):
        scene.frame_set(frame)
        evaluated = body.evaluated_get(bpy.context.evaluated_depsgraph_get())
        samples.append([evaluated.data.vertices[index].co.copy() for index in vertices])
    if not any((before - after).length > 0.001 for sample in samples[1:] for before, after in zip(samples[0], sample)):
        raise ValueError("The sampled body vertices did not follow the motion.")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("donor", type=Path)
    parser.add_argument("disc", type=Path)
    parser.add_argument("decoder", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--profile", choices=PROFILES, required=True)
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:])
    if args.output.suffix.lower() != ".glb" or args.output.exists():
        raise ValueError("Choose a new .glb output file.")
    resource, rest, action, mapping = PROFILES[args.profile]
    with args.disc.open("rb") as source:
        if hashlib.file_digest(source, "sha256").hexdigest() != disc_tools.DISC_SHA256:
            raise ValueError("This tool requires the verified original US SLUS-20414 image.")
        archive = disc_tools.read_at(source, *disc_tools.archive_index(source, {resource})[resource])
    clips = motion.decode_clips(archive, motion.load_decoder(args.decoder), {rest, action})
    bpy.ops.wm.read_factory_settings(use_empty=True)
    body, rig = make_body(args.donor.resolve())
    moved = apply_motion(rig, clips[rest], clips[action], mapping)
    scene = bpy.context.scene
    scene.render.fps = 30
    scene.frame_start, scene.frame_end = 1, clips[action]["frames"]
    verify_body_deformation(body, scene, scene.frame_end)
    scene.frame_set(1)
    output = args.output.resolve()
    with tempfile.TemporaryDirectory(prefix=".reborn-body-", dir=output.parent) as temp:
        candidate = Path(temp) / "replacement.glb"
        joints = export.export_model(candidate, rig, [body])
        if not moved <= joints:
            raise ValueError("GLB export omitted animated body joints.")
        output.hardlink_to(candidate)
    print(f"{args.profile}: {scene.frame_end} frames, {len(joints)} skinned joints, {len(moved)} animated joints.")


if __name__ == "__main__":
    main()
