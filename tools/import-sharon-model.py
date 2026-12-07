"""Fit an independent rig to Sharon's local US disc model allocations."""

import argparse
import hashlib
import importlib
import shutil
import string
import struct
import sys
import tempfile
from pathlib import Path

import bpy
from mathutils import Vector


sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).parent))
disc_tools = importlib.import_module("build-language-mod")
body_tools = importlib.import_module("retarget-body-model")
motion_tools = importlib.import_module("retarget-portrait-motion")
resource_tools = importlib.import_module("build-resource-pack")

TARGETS = {
    "ply03": ("ply03", "ronstd"),
    "sharon": ("ply03", "ronstd"),
    "fsharon": ("fsharon", "fronstd"),
}
TARGETS.update({f"ply03{letter}": ("ply03", "ronstd") for letter in string.ascii_lowercase[1:] if letter != "h"})
TARGETS["ply03h_"] = ("ply03", "ronstd")
PARTS = (b"rons_00", b"rons_01", b"rons_02")
VELNA_PARTS = tuple(f"bels_{number:02d}".encode("ascii") for number in range(6))
SCENES = tuple(f"data/field/aa_pam/{name}.pam" for name in (
    "azito", "barrack", "camp", "dop_end", "doplin_2", "drakin", "drakin_2", "gabel",
    "gesui", "goodare2", "goodaren", "goodauct", "goodcasi", "goodend", "goodmain",
    "goodrich", "hundred", "jinga", "kariba_2", "kaze", "kaze_ev", "keikoku2",
    "keikoku3", "krv_evt", "krvia", "labyrins", "last", "last_2", "mori", "nor_3",
    "qkyoku", "syugyoba", "taiken_0", "taiken_4", "takara", "tanza", "tanza_ev",
    "tanza_in", "volcano", "volcano2", "yuno", "yuno_end",
))
EMBEDDED_SIZE = 144384
EMBEDDED_SHA256 = "00d7e60cf78f8b84b5b470f5282c5a5edc36788ef8ef405818235e3567ff11a3"
TRIANGLE_PACKET = 0x28
MAX_RECORDS_PER_GROUP = 42


def game_axes(point):
    return Vector((point.x, -point.z, -point.y))


def bind_parts(data, motion, names=PARTS):
    if struct.unpack_from("<2I", data) != (1, 4):
        raise ValueError("Unexpected model container.")
    parts = []
    slot = 0
    for index, name in enumerate(names):
        header = 16 + 160 * index
        if data[header + 112:header + 128].rstrip(b"\0") != name:
            raise ValueError("Unexpected body part order.")
        vertex, normal, packet = (16 + value for value in struct.unpack_from("<3I", data, header + 20))
        count, normals = struct.unpack_from("<2H", data, header + 64)
        bind, weights = (16 + value for value in struct.unpack_from("<2I", data, header + 96))
        slots, = struct.unpack_from("<I", data, weights)
        palette = [motion["bones"][bone]["name"] for bone in motion["slot_bones"][slot:slot + slots]]
        slot += slots
        if len(palette) != slots or normals != count or not packet < vertex < normal < weights < bind:
            raise ValueError("Unexpected skin layout.")
        centers = {bone: Vector(struct.unpack_from("<3f", data, bind + 16 * i))
                   for i, bone in enumerate(palette)}
        parts.append((header, vertex, normal, packet, count, weights + 4, palette, centers))
    return parts


def donor_mesh(directory, ratio):
    body, rig = body_tools.make_body(directory)
    body.modifiers.clear()
    triangulate = body.modifiers.new("Triangle topology", "TRIANGULATE")
    decimate = body.modifiers.new("Console triangle budget", "DECIMATE")
    decimate.ratio = ratio
    bpy.context.view_layer.objects.active = body
    bpy.ops.object.modifier_apply(modifier=triangulate.name)
    bpy.ops.object.modifier_apply(modifier=decimate.name)
    body.data.calc_loop_triangles()
    return body, rig


def donor_assignment(body, rig, parts, velna=False):
    mapping = body_tools.SHARON | {"spine01": "bd01", "spine03": "bd01", "spine05": "bd00", "neck01": "nk00"}
    if velna:
        mapping.update({"wrist.L": "bellh02", "wrist.R": "belrh02"})
    centers = {name: position for part in parts for name, position in part[-1].items()}
    rest = {bone.name: game_axes(bone.head_local) for bone in rig.data.bones}
    for side, prefix in (("L", "l"), ("R", "r")):
        arm, elbow = (prefix + "h00", prefix + "h01")
        centers[mapping["wrist." + side]] = centers[elbow] + (centers[elbow] - centers[arm]) * 1.1
    height = max(v.co.z for v in body.data.vertices) - min(v.co.z for v in body.data.vertices)
    scale = (9350 if not velna else abs(centers["hd00"].y - centers["lf02"].y) * 1.18) / height

    def center(name):
        return centers[mapping[name]]

    fitted_centers = {name: center(name).copy() for name in mapping}
    fitted_centers["spine01"] = (centers["bd01"] + centers["nk00"]) / 2
    fitted_centers["spine03"] = centers["bd01"]
    fitted_centers["spine05"] = centers["bd00"]
    fitted_centers["neck01"] = (centers["nk00"] + centers["hd00"]) / 2
    rotations = {}
    for side in (".L", ".R"):
        for parent, child in (("upperarm01", "lowerarm01"), ("lowerarm01", "wrist"),
                              ("upperleg01", "lowerleg01"), ("lowerleg01", "foot")):
            start, end = parent + side, child + side
            donor = rest[end] - rest[start]
            target = fitted_centers[end] - fitted_centers[start]
            rotations[start] = donor.rotation_difference(target)
        rotations["wrist" + side] = rotations["lowerarm01" + side]

    output = []
    for vertex in body.data.vertices:
        point = game_axes(vertex.co)
        influences = [(body.vertex_groups[entry.group].name, entry.weight) for entry in vertex.groups]
        if not influences:
            raise ValueError("Donor vertex has no rig influences.")
        fitted = Vector()
        normal = Vector()
        game_weights = {}
        for name, weight in influences:
            relative = (point - rest[name]) * scale
            direction = game_axes(vertex.normal)
            if name in rotations:
                relative = rotations[name] @ relative
                direction = rotations[name] @ direction
            fitted += (fitted_centers[name] + relative) * weight
            normal += direction * weight
            target = mapping[name]
            if name.startswith("wrist"):
                target = mapping["lowerarm01" + name[-2:]]
            game_weights[target] = game_weights.get(target, 0) + weight
        fitted /= sum(weight for _, weight in influences)
        output.append((fitted, normal.normalized(), game_weights))
    neck = -rest["head"].y + 0.015
    waist = -rest["root"].y - 0.07
    faces = [[] for _ in parts]
    for tri in body.data.loop_triangles:
        average = sum(body.data.vertices[i].co.z for i in tri.vertices) / 3
        part = 0 if average >= neck else 2 if average < waist else 1
        if velna and part == 2:
            floor = (-rest["lowerleg01.L"].y - rest["lowerleg01.R"].y) / 2
            x = sum(body.data.vertices[i].co.x for i in tri.vertices)
            if average < floor:
                part = 5 if x > 0 else 4
        faces[part].append(tuple(reversed(tri.vertices)))
    return output, faces


def native_part(data, part, points, faces, texture_sample):
    header, vertex, normal, packet, capacity, weights, palette, centers = part
    ids = {index: i for i, index in enumerate(sorted({index for face in faces for index in face}))}
    faces_per_group = MAX_RECORDS_PER_GROUP // 3
    groups = [faces[i:i + faces_per_group] for i in range(0, len(faces), faces_per_group)]
    packet_size = 8 + 8 * len(groups) + 48 * len(faces) + 4
    if not groups or len(ids) > capacity or packet_size > vertex - packet:
        return False
    for index, local in ids.items():
        point, direction, influences = points[index]
        eligible = sorted(((amount, palette.index(name)) for name, amount in influences.items()
                           if name in palette), reverse=True)[:2]
        if not eligible:
            nearest = min(palette, key=lambda name: (centers[name] - point).length_squared)
            eligible = [(1, palette.index(nearest))]
        if len(eligible) == 1:
            eligible.append((0, eligible[0][1]))
        (first, a), (second, b) = eligible
        strong = round(100 * first / (first + second))
        struct.pack_into("<4f", data, vertex + local * 16, *point, 0)
        struct.pack_into("<4f", data, normal + local * 16, *direction, 1)
        struct.pack_into("<4B", data, weights + local * 4, a, strong, b, 100 - strong)
    struct.pack_into("<6f", data, header + 40,
                     *(value for axis in range(3) for value in
                       (min(points[i][0][axis] for i in ids), max(points[i][0][axis] for i in ids))))
    struct.pack_into("<3H", data, header + 64, len(ids), len(ids), len(faces))
    struct.pack_into("<HHI", data, packet, len(faces), TRIANGLE_PACKET, (packet_size - 8) // 4)
    cursor = packet + 8
    texture, color, tex_u, tex_v = texture_sample
    for group_index, group in enumerate(groups):
        struct.pack_into("<IHH", data, cursor, len(groups) if group_index == 0 else 0, len(group) * 3, 0)
        cursor += 8
        for face_index, face in enumerate(group):
            # Strip winding flips on every vertex, including across restart records.
            if face_index % 2:
                face = (face[1], face[0], face[2])
            for corner, index in enumerate(face):
                # The GS strip restart bit suppresses the preceding record's triangle.
                flags = texture if not face_index and not corner else int(corner != 0 and face_index != 0)
                struct.pack_into("<II4H", data, cursor, flags, color, tex_u, tex_v, ids[index] * 16, ids[index] * 16)
                cursor += 16
    struct.pack_into("<I", data, cursor, 0)
    return True


def clear_part_positions(data, header):
    position = 16 + struct.unpack_from("<I", data, header + 20)[0]
    count = struct.unpack_from("<H", data, header + 64)[0]
    if not header < position <= len(data) - count * 16:
        raise ValueError("Unexpected accessory position table.")
    data[position:position + count * 16] = bytes(count * 16)


def hide_accessories(data):
    for index in range(3, data[19]):
        header = 16 + index * 160
        name = data[header + 112:header + 128].rstrip(b"\0")
        if name not in (b"ronkng00", b"ronknb00"):
            clear_part_positions(data, header)


def hide_original_upper(original):
    model = bytearray(original)
    if struct.unpack_from("<2I", model) != (1, 4):
        raise ValueError("Unexpected original model container.")
    matches = []
    for index in range(model[19]):
        header = 16 + index * 160
        if model[header + 112:header + 128].rstrip(b"\0") == b"ronbr00":
            matches.append(header)
    if len(matches) != 1:
        raise ValueError("Expected one original Sharon upper outfit part.")
    clear_part_positions(model, matches[0])
    return model


def replace_velna_body(original, clip, directory):
    parts = bind_parts(original, clip, VELNA_PARTS)
    sample = struct.unpack_from("<II2H", original, parts[0][3] + 16)
    for ratio in (0.023, 0.019, 0.015, 0.012, 0.010, 0.008, 0.006):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        mesh, rig = donor_mesh(directory, ratio)
        points, surfaces = donor_assignment(mesh, rig, parts, velna=True)
        model = bytearray(original)
        body_parts = (1, 2, 4, 5)
        if not all(native_part(model, parts[i], points, surfaces[i], sample) for i in body_parts):
            continue
        # Preserve the head, hair and facial attachments. Suppress the unused
        # skirt panel and rigid garment/hand accessories below the head.
        panel, _, _, _, count, weights, _, _ = parts[3]
        clear_part_positions(model, panel)
        for i in range(count):
            struct.pack_into("<4B", model, weights + i * 4, 0, 100, 0, 0)
        for index in range(19, model[19]):
            clear_part_positions(model, 16 + index * 160)
        print(f"Velna boss: {sum(len(surfaces[i]) for i in body_parts)} replacement triangles.")
        return model
    raise ValueError("Velna's replacement exceeded the reviewed display lists.")


def replace_body(original, clip, directory, label, mesh_cache):
    parts = bind_parts(original, clip)
    # Keep the game's chosen texture and palette for each equipment or scene variant.
    sample = struct.unpack_from("<II2H", original, parts[0][3] + 16)
    key = tuple((vertex - packet, capacity, tuple(palette), tuple(tuple(centers[name]) for name in palette))
                for _, vertex, _, packet, capacity, _, palette, centers in parts)
    if key in mesh_cache:
        points, faces = mesh_cache[key]
        model = bytearray(original)
        if not all(native_part(model, part, points, surface, sample) for part, surface in zip(parts, faces)):
            raise ValueError(f"{label}: cached mesh no longer fits the original display lists.")
        hide_accessories(model)
        return model
    for ratio in (0.035, 0.027, 0.020, 0.015, 0.012, 0.010, 0.008):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        mesh, rig = donor_mesh(directory, ratio)
        points, faces = donor_assignment(mesh, rig, parts)
        model = bytearray(original)
        if all(native_part(model, part, points, surface, sample) for part, surface in zip(parts, faces)):
            mesh_cache[key] = (points, faces)
            hide_accessories(model)
            print(f"{label}: {sum(map(len, faces))} replacement triangles.")
            return model
    raise ValueError(f"{label}: donor mesh exceeded the original display lists.")


def embedded_offset(scene, label):
    marker = scene.find(b"rons_00" + bytes(9))
    if marker < 128 or scene.find(b"rons_00" + bytes(9), marker + 16) != -1:
        raise ValueError(f"{label}: expected one embedded Sharon model.")
    start = marker - 128
    if hashlib.sha256(scene[start:start + EMBEDDED_SIZE]).hexdigest() != EMBEDDED_SHA256:
        raise ValueError(f"{label}: unsupported scene model variant.")
    return start


def encode_changed_window(source, original, tokens, start, replacement):
    """Rebuild the LZSS tokens that can see the replacement window."""
    data = bytes(original[:start]) + replacement + original[start + len(replacement):]
    changed_end = start + len(replacement)
    window_end = changed_end + 4096
    first = next(i for i, token in enumerate(tokens) if token[0] + token[1] > start)
    first -= first % 8
    last = next((i for i in range(first, len(tokens)) if tokens[i][0] >= window_end), len(tokens))
    stop = tokens[last][0] if last < len(tokens) else len(data)
    pos = tokens[first][0]
    old_pos = tokens[first][3] - 1
    encoded = bytearray(source[:old_pos])
    group = []

    def push(literal, payload):
        group.append((literal, payload))
        if len(group) == 8:
            flush()

    def flush():
        if group:
            encoded.append(sum(literal << bit for bit, (literal, _) in enumerate(group)))
            for _, payload in group:
                encoded.extend(payload)
            group.clear()

    recent = {}
    for candidate in range(max(0, pos - 4096), pos):
        recent.setdefault(data[candidate:candidate + 3], []).append(candidate)
    while pos < stop:
        key = data[pos:pos + 3]
        candidates = recent.get(key, [])
        length = 2
        closest = 0
        limit = min(18, stop - pos)
        if limit >= 3:
            for candidate in reversed(candidates):
                if pos - candidate > 4096:
                    break
                size = 3
                while size < limit and data[pos + size] == data[candidate + size]:
                    size += 1
                if size > length:
                    length, closest = size, candidate
                    if size == limit:
                        break
        if length >= 3:
            ring = (closest + 0xfee) & 4095
            push(False, bytes((ring & 255, ((ring >> 4) & 240) | (length - 3))))
        else:
            length = 1
            push(True, data[pos:pos + 1])
        for offset in range(pos, pos + length):
            recent.setdefault(data[offset:offset + 3], []).append(offset)
        pos += length

    for location, _, match, offset in tokens[last:]:
        literal = location == match
        push(literal, source[offset:offset + (1 if literal else 2)])
    flush()
    if len(encoded) > len(source) or resource_tools.lzss(encoded, prefix=len(data))[0] != data:
        raise ValueError("The replacement scene did not fit its original LZSS allocation.")
    return encoded.ljust(len(source), b"\0")


def patch_disc(args):
    names = {f"data/battle/{target}.tmd" for target in TARGETS}
    if not args.hide_upper:
        names |= {f"data/battle/{motion}.mov" for motion, _ in TARGETS.values()}
    if args.velna_body:
        names |= {"data/battle/monb00.tmd", "data/battle/monb00.mov"}
    if not args.hide_upper or args.velna_body:
        decoder = motion_tools.load_decoder(args.decoder)
    compressed_scenes = tuple(scene.replace("/aa_pam/", "/").removesuffix(".pam") + ".lzs" for scene in SCENES)
    with args.disc.open("rb") as source:
        if hashlib.file_digest(source, "sha256").hexdigest() != disc_tools.DISC_SHA256:
            raise ValueError("Expected the verified original US SLUS-20414 disc.")
        if args.include_scenes:
            names |= set(SCENES) | set(compressed_scenes)
        index = disc_tools.archive_index(source, names)
        if args.include_scenes:
            names -= set(SCENES) | set(compressed_scenes)
        contents = {name: disc_tools.read_at(source, *index[name]) for name in names}
        patches = {}
        embedded = {}
        mesh_cache = {}
        clips = {}
        for target, (motion, rest) in TARGETS.items():
            path = f"data/battle/{target}"
            if args.hide_upper:
                patches[path + ".tmd"] = hide_original_upper(contents[path + ".tmd"])
                continue
            if motion not in clips:
                archive = contents[f"data/battle/{motion}.mov"]
                clips[motion] = motion_tools.decode_clips(archive, decoder, {rest})[rest]
            patches[path + ".tmd"] = replace_body(contents[path + ".tmd"], clips[motion], args.donor, target, mesh_cache)
        if args.velna_body:
            velna_model = "data/battle/monb00.tmd"
            velna_clip = motion_tools.decode_clips(contents["data/battle/monb00.mov"], decoder, {"belstd"})["belstd"]
            patches[velna_model] = replace_velna_body(contents[velna_model], velna_clip, args.donor)
        if args.include_scenes:
            replacement = None
            for scene, compressed_scene in zip(SCENES, compressed_scenes):
                disc_offset, size = index[scene]
                scene_data = disc_tools.read_at(source, disc_offset, size)
                local_offset = embedded_offset(scene_data, scene)
                if replacement is None:
                    original = scene_data[local_offset:local_offset + EMBEDDED_SIZE]
                    replacement = hide_original_upper(original) if args.hide_upper else replace_body(
                        original, clips["fsharon"], args.donor, "Embedded Sharon", mesh_cache)
                embedded[disc_offset + local_offset] = replacement
                if compressed_scene in index:
                    source_bytes = disc_tools.read_at(source, *index[compressed_scene])
                    try:
                        decoded, tokens = resource_tools.lzss(source_bytes)
                        existing = embedded_offset(decoded, compressed_scene)
                    except (IndexError, ValueError):
                        continue
                    patches[compressed_scene] = encode_changed_window(source_bytes, decoded, tokens, existing, replacement)
            compressed_count = sum(name.endswith(".lzs") for name in patches)
            print(f"Prepared {len(embedded)} embedded Sharon resources and {compressed_count} compressed field resources.")
        with tempfile.TemporaryDirectory(prefix=".reborn-model-", dir=args.output.parent) as temp:
            candidate = Path(temp) / "disc.iso"
            with candidate.open("xb") as destination:
                source.seek(0)
                shutil.copyfileobj(source, destination, 4 * 1024 * 1024)
                for name, data in patches.items():
                    offset, size = index[name]
                    if len(data) != size:
                        raise ValueError("Replacement exceeded its disc allocation.")
                    destination.seek(offset)
                    destination.write(data)
                for offset, model in embedded.items():
                    destination.seek(offset)
                    destination.write(model)
            args.output.hardlink_to(candidate)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("disc", type=Path)
    parser.add_argument("donor", type=Path)
    parser.add_argument("decoder", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--include-scenes", action="store_true")
    parser.add_argument("--hide-upper", action="store_true",
                        help="Hide the standalone upper garment on the original Sharon mesh.")
    parser.add_argument("--velna-body", action="store_true",
                        help="Replace the standalone Velna boss body with the independent donor.")
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:])
    args.donor = args.donor.resolve()
    args.output = args.output.resolve()
    if args.output.suffix.lower() != ".iso" or args.output.exists() or not args.output.parent.is_dir():
        raise ValueError("Use a new local ISO output path in an existing folder.")
    patch_disc(args)


if __name__ == "__main__":
    main()
