"""Build the local clothed Maya and Velna battle appearance swap."""

import argparse
import hashlib
import importlib
import math
import shutil
import struct
import tempfile
from pathlib import Path


disc_tools = importlib.import_module("build-language-mod")
PARSER_HASHES = {
    "mov_tool.py": "b746be2c536c1ef67e41d9c5044f697664b31151b543a46c3841a30aa896cb1a",
    "tmd_tool.py": "13c0703295369bb40c7351eb5d5a943db739c1d78d5db318e95681017995a820",
}
MAYA_TO_VELNA = {
    "jnt20_1": "bd01", "jnt24_1": "hd00",
    "jnt14_1": "wt00", "jnt19_1": "bd00",
    "jnt13_1": "rf00", "jnt13_2": "rf01", "myarl00": "rf02",
    "jnt18_1": "lf00", "jnt18_2": "lf01", "myall00": "lf02",
    "jnt21_1": "rs00", "jnt12_1": "rh00", "jnt12_2": "rh01", "myarh00": "belrh02",
    "jnt23_1": "ls00", "jnt16_1": "lh00", "jnt16_2": "lh01", "myalh00": "bellh02",
    "myalm00": "wt00", "myarm00": "wt00",
}
VELNA_TO_MAYA = {velna: maya for maya, velna in MAYA_TO_VELNA.items() if velna != "wt00"}
VELNA_TO_MAYA.update(wt00="jnt14_1", nk00="jnt24_1")
MAYA_ARMS = (("jnt16_1", "jnt16_2", "myalh00"), ("jnt12_1", "jnt12_2", "myarh00"))
VELNA_ARMS = (("lh00", "lh01", "bellh02"), ("rh00", "rh01", "belrh02"))
PARTY_MOTIONS = ("ply01", "ply01a", "ply01b", "ply01s", "ply01s2")
BOSS_MOTIONS = ("monb00", "monb00b")


def load_parser(directory, name):
    path = directory / name
    data = path.read_bytes().replace(b"\r\n", b"\n")
    if hashlib.sha256(data).hexdigest() != PARSER_HASHES[name]:
        raise ValueError(f"{name} differs from the reviewed Legaia2-Decomp revision.")
    namespace = {"__name__": path.stem}
    exec(compile(data, str(path), "exec"), namespace)
    return namespace


def add(a, b):
    return tuple(x + y for x, y in zip(a, b))


def subtract(a, b):
    return tuple(x - y for x, y in zip(a, b))


def skeleton(model, parts, clip):
    def rest_center(bone_id):
        bone = clip["bones"][bone_id]
        local = tuple(bone[channel][0] for channel in ("tx", "ty", "tz"))
        return local if bone["parent"] is None else add(rest_center(bone["parent"]), local)

    centers = {}
    bindings = []
    first_slot = 0
    for number, part in enumerate(parts):
        header = 16 + number * 160
        slots = clip["slot_bones"][first_slot:first_slot + part.slots]
        names = [clip["bones"][slot]["name"] for slot in slots]
        first_slot += part.slots
        bind = 16 + struct.unpack_from("<I", model, header + 96)[0] if part.weights else None
        if bind is not None:
            for index, name in enumerate(names):
                centers[name] = struct.unpack_from("<3f", model, bind + index * 16)
        bindings.append((header, part, names, bind))
    if first_slot != len(clip["slot_bones"]):
        raise ValueError("The clip has a different number of slots from its model.")
    for index, bone in enumerate(clip["bones"]):
        if bone["name"] in centers:
            continue
        parent = bone["parent"]
        local = tuple(bone[channel][0] for channel in ("tx", "ty", "tz"))
        if parent is not None:
            local = add(centers.get(clip["bones"][parent]["name"], rest_center(parent)), local)
        centers[bone["name"]] = local
    return centers, bindings


def fit_mesh(model, source, bindings, target, bone_map, arms):
    adjusted = bytearray(model)
    transforms = {}
    for shoulder, elbow, wrist in arms:
        for first, last, bones in ((shoulder, elbow, (shoulder,)), (elbow, wrist, (elbow, wrist))):
            x, y, _ = subtract(source[last], source[first])
            u, v, _ = subtract(target[bone_map[last]], target[bone_map[first]])
            length = math.hypot(x, y)
            target_length = math.hypot(u, v)
            for name in bones:
                transforms[name] = ((x * u + y * v) / (length * target_length),
                                    (x * v - y * u) / (length * target_length),
                                    target_length / length)

    def rotate(vector, bone, normal=False):
        if bone not in transforms:
            return vector
        cosine, sine, scale = transforms[bone]
        x, y, z = vector
        scale = 1 if normal else scale
        return (scale * (cosine * x - sine * y), scale * (sine * x + cosine * y), z)

    for header, part, names, bind in bindings:
        if not names or not part.vertices:
            continue
        # The field model has a sleeve simulation that depends on its field actor data.
        if part.flags & 0x2000:
            struct.pack_into("<I", adjusted, header + 16, part.flags & ~0x2000)
        if part.name.startswith("belhd"):
            struct.pack_into("<I", adjusted, header + 16, part.flags & ~0x800)
        vertices, normals = (16 + value for value in struct.unpack_from("<2I", model, header + 20))
        displaced = []
        normal_bones = []
        for index, point in enumerate(part.vertices):
            if bind is None:
                position = rotate(point, names[0])
                normal_bones.append(names[0])
            else:
                influences = [(names[slot], weight) for slot, weight in part.weights[index] if weight]
                total = sum(weight for _, weight in influences)
                position = (0, 0, 0)
                for bone, weight in influences:
                    fitted = add(rotate(subtract(point, source[bone]), bone), target[bone_map[bone]])
                    position = add(position, tuple(value * weight / total for value in fitted))
                normal_bones.append(max(influences, key=lambda item: item[1])[0])
            displaced.append(position)
            struct.pack_into("<3f", adjusted, vertices + 16 * index, *position)
        if part.normals and len(part.normals) != len(normal_bones):
            raise ValueError("The model uses a separate normal layout.")
        for index, (normal, bone) in enumerate(zip(part.normals, normal_bones)):
            struct.pack_into("<3f", adjusted, normals + 16 * index, *rotate(normal, bone, normal=True))
        bounds = [value for axis in zip(*displaced) for value in (min(axis), max(axis))]
        struct.pack_into("<6f", adjusted, header + 40, *bounds)
        if bind is not None:
            for index, bone in enumerate(names):
                # The face pass retains Velna's head origin. Its rigid eyes
                # and hair follow the same joint independently of skinning.
                center = source[bone] if part.name == "bels_00" else target[bone_map[bone]]
                struct.pack_into("<3f", adjusted, bind + 16 * index, *center)
    return adjusted


def fit_motions(data, clip_offsets, donor, bone_map):
    result = bytearray(data)
    desired = [bone_map[donor["bones"][bone]["name"]] for bone in donor["slot_bones"]]
    # The reviewed archives are sector padded. Write a shared map into padding
    # when the replacement model takes more slots than the original clip has.
    tail = (len(data.rstrip(b"\0")) + 67) & ~3
    shared_map = None
    for start in clip_offsets(data)[:-1]:
        if not data[start + 1] & 0x20:
            raise ValueError("Only packed battle motions are supported.")
        slot, records, names, vectors = (start + value for value in struct.unpack_from("<4i", data, start + 0x30))
        count = data[start]
        if not 0 <= slot < records <= names <= vectors <= len(data) or names - records != count * 24:
            raise ValueError("Unexpected packed battle motion layout.")
        bones = {
            data[names + struct.unpack_from("<H", data, records + 24 * index)[0]:vectors]
            .split(b"\0", 1)[0].decode("ascii"): index
            for index in range(count)
        }
        mapping = bytes(bones[bone] for bone in desired)
        if len(mapping) <= records - slot:
            result[slot:slot + len(mapping)] = mapping
        else:
            if tail + len(mapping) > len(data) or (shared_map is not None and shared_map != mapping):
                raise ValueError("The shared motion map does not fit the archive.")
            shared_map = mapping
            result[tail:tail + len(mapping)] = mapping
            struct.pack_into("<i", result, start + 0x30, tail - start)
        result[start + 5] = len(mapping)
    return result


def build(iso, output, research):
    if iso == output or output.exists():
        raise ValueError("Choose a new output file for the local ISO.")
    motion = load_parser(research, "mov_tool.py")
    model = load_parser(research, "tmd_tool.py")
    clip_offsets = motion["clip_offsets"]
    prefix = "data/battle/"
    motions = (*PARTY_MOTIONS, *BOSS_MOTIONS, "mya_f")
    assets = ("ply01", "monb00", "mya_f")
    filenames = [f"{name}.mov" for name in motions]
    filenames += [f"{name}.{extension}" for name in assets for extension in ("tmd", "tms")]
    filenames.append("ply01b.tms")
    with iso.open("rb") as source:
        if hashlib.file_digest(source, "sha256").hexdigest() != disc_tools.DISC_SHA256:
            raise ValueError("The model swap requires the original US disc image.")
        index = disc_tools.archive_index(source, {prefix + name for name in filenames})
        stored = {name: disc_tools.read_at(source, *index[prefix + name]) for name in filenames}
        clips = {name: motion["decode_clip"](stored[name + ".mov"], *clip_offsets(stored[name + ".mov"])[:2])
                 for name in assets}
        rigs = {}
        for name in assets:
            data = stored[name + ".tmd"]
            entries = model["models"](data)
            if len(entries) != 1 or entries[0].bad or struct.unpack_from("<2I", data) != (1, 4):
                raise ValueError(f"{name} has an unexpected model layout.")
            rigs[name] = skeleton(data, entries[0].parts, clips[name])

        patches = {}
        for receiver, donor, mapping, arms, receivers in (
            ("ply01", "monb00", VELNA_TO_MAYA, VELNA_ARMS, PARTY_MOTIONS),
            ("monb00", "mya_f", MAYA_TO_VELNA, MAYA_ARMS, BOSS_MOTIONS),
        ):
            centers, bindings = rigs[donor]
            patches[receiver + ".tmd"] = fit_mesh(stored[donor + ".tmd"], centers, bindings,
                                                   rigs[receiver][0], mapping, arms)
            patches[receiver + ".tms"] = stored[donor + ".tms"]
            for name in receivers:
                key = name + ".mov"
                patches[key] = fit_motions(stored[key], clip_offsets, clips[donor], mapping)
        patches["ply01b.tms"] = patches["ply01.tms"]
        for file, data in patches.items():
            if len(data) > index[prefix + file][1]:
                raise ValueError(f"{file} exceeds its disc allocation.")

        output.parent.mkdir(parents=True, exist_ok=True)
        with tempfile.NamedTemporaryFile(dir=output.parent, delete=False) as copy:
            staged = Path(copy.name)
        try:
            shutil.copyfile(iso, staged)
            with staged.open("r+b") as copy:
                for file, data in patches.items():
                    offset, size = index[prefix + file]
                    copy.seek(offset)
                    copy.write(data.ljust(size, b"\0"))
            # A second simultaneous build must never overwrite the first result.
            staged.rename(output)
        finally:
            staged.unlink(missing_ok=True)
    print(f"Built {output} ({len(patches)} battle resources).")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("iso", type=Path)
    parser.add_argument("research_tools", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    try:
        build(args.iso.resolve(), args.output.resolve(), args.research_tools.resolve())
    except (OSError, ValueError, KeyError, struct.error) as error:
        parser.exit(1, f"{error}\n")


if __name__ == "__main__":
    main()
