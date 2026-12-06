"""Transfer a local Legaia 2 clip's neck and head rotations to the portrait proof."""

import argparse
import hashlib
import math
import struct
import sys
from pathlib import Path

import bpy
from mathutils import Euler, Quaternion


PARSER_SHA256 = "b746be2c536c1ef67e41d9c5044f697664b31151b543a46c3841a30aa896cb1a"
HEAD_CHAIN = (("lngbd01", "lngnk00", "neck03"), ("lngnk00", "lnghd00", "head"))
SOURCE_TO_BLENDER = Quaternion((1, 0, 0), -math.pi / 2)


def load_decoder(path):
    source = path.read_bytes().replace(b"\r\n", b"\n")
    if hashlib.sha256(source).hexdigest() != PARSER_SHA256:
        raise ValueError("The motion decoder differs from the reviewed Legaia2-Decomp revision.")
    globals_for_decoder = {"__name__": "reviewed_mov_tool"}
    exec(compile(source, str(path), "exec"), globals_for_decoder)
    return globals_for_decoder["decode_clip"]


def read_clips(path, decoder, names):
    with path.open("rb") as file:
        data = file.read(8 * 1024 * 1024 + 1)
    return decode_clips(data, decoder, names)


def decode_clips(data, decoder, names):
    if not 4 <= len(data) <= 8 * 1024 * 1024:
        raise ValueError("Unsupported motion archive size.")
    count, = struct.unpack_from("<I", data)
    if not 1 <= count <= 4096 or 4 + 4 * count > len(data):
        raise ValueError("Invalid motion archive table.")
    offsets = (*struct.unpack_from(f"<{count}I", data, 4), len(data))
    if offsets[0] != 4 + 4 * count:
        raise ValueError("Unexpected motion archive header length.")
    clips = {}
    for start, end in zip(offsets, offsets[1:]):
        if not start + 24 <= end <= len(data):
            raise ValueError("Invalid motion clip offsets.")
        name = data[start + 8:start + 24].split(b"\0", 1)[0].decode("latin1")
        if name in names and name not in clips:
            frames, = struct.unpack_from("<H", data, start + 2)
            if not 1 <= data[start] <= 128 or not 1 <= frames <= 2048:
                raise ValueError(f"Clip {name} has an unsupported bone or frame count.")
            # Some clips reference shared tables in earlier clips of the same archive.
            clips[name] = decoder(data, start, end)
    if missing := names - clips.keys():
        raise ValueError(f"Missing requested clips: {', '.join(sorted(missing))}")
    return clips


def named_bone(clip, name, parent):
    bones = clip["bones"]
    matches = [bone for bone in bones if bone["name"] == name]
    if len(matches) != 1 or matches[0]["parent"] is None or bones[matches[0]["parent"]]["name"] != parent:
        raise ValueError(f"Unexpected skeleton for {name}.")
    return matches[0]


def game_rotation(bone, step, frame):
    key, remainder = divmod(frame, step)
    angles = []
    for axis in ("rx", "ry", "rz"):
        values = bone[axis]
        start = values[min(key, len(values) - 1)]
        end = values[min(key + 1, len(values) - 1)]
        angles.append(math.radians(start + (end - start) * remainder / step))
    # Blender XYZ Euler composes Rz * Ry * Rx for column vectors.
    return Euler(angles, "XYZ").to_quaternion()


def transfer(rig, neutral, clip):
    rig.animation_data_clear()
    variation = {}
    for source_parent, source_name, target_name in HEAD_CHAIN:
        source = named_bone(clip, source_name, source_parent)
        reference = named_bone(neutral, source_name, source_parent)
        neutral_rotation = game_rotation(reference, neutral["key_step"], 0)
        target = rig.pose.bones[target_name]
        to_local = target.bone.matrix_local.to_quaternion().inverted() @ SOURCE_TO_BLENDER
        target.rotation_mode = "QUATERNION"
        rotations = []
        for frame in range(clip["frames"]):
            source_delta = neutral_rotation.inverted() @ game_rotation(source, clip["key_step"], frame)
            rotation = to_local @ source_delta @ to_local.inverted()
            if rotations and rotation.dot(rotations[-1]) < 0:
                rotation.negate()
            rotations.append(rotation)
            target.rotation_quaternion = rotation
            target.keyframe_insert(data_path="rotation_quaternion", frame=frame + 1, group=target_name)
        variation[target_name] = max(2 * math.acos(min(1.0, abs(rotations[0].dot(q)))) for q in rotations)
    if max(variation.values()) < math.radians(1):
        raise ValueError("The selected clip has no meaningful head or neck movement.")
    return variation


def display_side_by_side(model):
    # Apply the preview spacing after the armature to give each mesh the same pivot.
    offset = model.location.copy()
    model.location = (0, 0, 0)
    graph = bpy.data.node_groups.new("Portrait preview spacing", "GeometryNodeTree")
    graph.interface.new_socket(name="Geometry", in_out="INPUT", socket_type="NodeSocketGeometry")
    graph.interface.new_socket(name="Geometry", in_out="OUTPUT", socket_type="NodeSocketGeometry")
    start = graph.nodes.new("NodeGroupInput")
    place = graph.nodes.new("GeometryNodeTransform")
    end = graph.nodes.new("NodeGroupOutput")
    place.inputs["Translation"].default_value = offset
    graph.links.new(start.outputs["Geometry"], place.inputs["Geometry"])
    graph.links.new(place.outputs["Geometry"], end.inputs["Geometry"])
    model.modifiers.new("Preview spacing", "NODES").node_group = graph


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("archive", type=Path)
    parser.add_argument("decoder", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--clip", default="lngfrun")
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:])
    output = args.output.resolve()
    if output.suffix != ".blend" or output == Path(bpy.data.filepath).resolve():
        raise ValueError("Use a new .blend output path.")
    clips = read_clips(args.archive, load_decoder(args.decoder), {"lngdef", args.clip})
    rig = bpy.data.objects["Portrait rig"]
    for obj in bpy.context.scene.objects:
        if obj.type == "MESH" and obj.data.shape_keys and obj.find_armature() == rig:
            obj.data.shape_keys.animation_data_clear()
            for shape in obj.data.shape_keys.key_blocks:
                shape.value = 0
    clip = clips[args.clip]
    variation = transfer(rig, clips["lngdef"], clip)
    display_side_by_side(bpy.data.objects["Wider-jaw portrait"])
    rig.animation_data.action.name = f"Local disc motion · {args.clip}"
    scene = bpy.context.scene
    scene.render.fps = 30
    scene.frame_start, scene.frame_end = 1, clip["frames"]
    scene.frame_set(1)
    output.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(output))
    print(f"Transferred {args.clip}, {clip['frames']} frames at 30 fps.")
    for bone, angle in variation.items():
        print(f"{bone}: {math.degrees(angle):.2f} degrees from the first frame.")


if __name__ == "__main__":
    main()
