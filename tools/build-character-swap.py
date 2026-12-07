"""Build the clothed Maya and Velna appearance swap, including field and scene actors."""

import argparse
from concurrent.futures import ProcessPoolExecutor
import functools
import importlib
from pathlib import Path
import struct
import tempfile


battle = importlib.import_module("build-battle-model-swap")
disc = battle.disc_tools
FIELD = "data/field/"
SCENES = FIELD + "aa_pam/"
PORTRAIT = "data/effect/rw_face.dat"
MAYA = b"myafs_04"
VELNA = b"bels_00\0"
SWAP_MARKER = b"LRB-ACTOR-SWAP1"


def chunks(data):
    offset = 0
    while offset + 4 <= len(data):
        word, = struct.unpack_from("<I", data, offset)
        size = word & 0xFFFFFF
        if not size:
            return
        header = 128 if word & 0x80000000 else 16
        end = offset + header + size
        if end > len(data):
            raise ValueError("Truncated scene chunk.")
        yield (word >> 24) & 127, offset, header, end
        offset = end
    raise ValueError("Scene package has no end marker.")


def actor_pair(data, marker):
    previous = None
    for kind, at, header, end in chunks(data):
        if kind == 7 and data[at + header + 128:at + header + 136] == marker:
            if previous is None or previous[0] != 5:
                raise ValueError("Missing scene actor texture set.")
            return data[at + header:end], previous[1]
        previous = (kind, data[at + header:end])
    raise ValueError("Scene actor not found.")


def replace_scene(data, actors):
    result = bytearray()
    last = 0
    previous = None
    for kind, at, header, end in chunks(data):
        marker = data[at + header + 128:at + header + 136]
        if kind == 7 and marker in actors:
            if previous is None or previous[0] != 5:
                raise ValueError("Scene model is not preceded by a texture chunk.")
            _, tex_at, tex_header, _ = previous
            result.extend(data[last:tex_at])
            for start, header_size, payload in ((tex_at, tex_header, actors[marker][1]), (at, header, actors[marker][0])):
                word, = struct.unpack_from("<I", data, start)
                if len(payload) >= 1 << 24:
                    raise ValueError("Replacement chunk exceeds its size field.")
                result.extend(struct.pack("<I", word & 0xFF000000 | len(payload)))
                result.extend(data[start + 4:start + header_size])
                result.extend(payload)
            last = end
        previous = (kind, at, header, end)
    return bytes(result) + data[last:] if last else data


def clip_bounds(data):
    count, = struct.unpack_from("<I", data)
    if not 0 < count <= 4096 or 4 + 4 * count > len(data):
        raise ValueError("Invalid scene clip table.")
    offsets = (*struct.unpack_from(f"<{count}I", data, 4), len(data))
    if offsets[0] != 4 + 4 * count or any(a + 24 > b for a, b in zip(offsets, offsets[1:])):
        raise ValueError("Invalid scene clip offsets.")
    return offsets


def slot_names(clip, mapping):
    return tuple(mapping[clip["bones"][index]["name"]] for index in clip["slot_bones"])


def replace_scene_motions(data, bindings):
    result = bytearray(data)
    for start in clip_bounds(data)[:-1]:
        count, flags = data[start:start + 2]
        slots = data[start + 5]
        if slots not in (41, 42) or not flags & 0x20:
            continue
        slot, records, names, vectors = (start + value for value in struct.unpack_from("<4i", data, start + 0x30))
        if not 0 <= slot < records <= names <= vectors <= len(data) or names - records != count * 24:
            raise ValueError("Unexpected packed scene motion.")
        bones = {
            data[names + struct.unpack_from("<H", data, records + index * 24)[0]:vectors]
            .split(b"\0", 1)[0].decode("ascii"): index
            for index in range(count)
        }
        actor = (slots, "jnt24_1") if "jnt24_1" in bones else (slots, "bellh02")
        if actor not in bindings or actor[1] not in bones:
            continue
        new_slots = bytes(bones[name] for name in bindings[actor])
        if len(new_slots) > records - slot:
            raise ValueError("Scene bone map exceeds its original section.")
        result[slot:slot + len(new_slots)] = new_slots
        result[start + 5] = len(new_slots)
    return bytes(result)


def decode_lzss(data):
    return importlib.import_module("build-resource-pack").lzss(data, prefix=16 * 1024 * 1024)[0]


def encode_lzss(data):
    last_match = {}
    output = bytearray(struct.pack("<I", len(data)))
    cursor = 0
    while cursor < len(data):
        flags = 0
        group = len(output)
        output.append(0)
        for bit in range(8):
            if cursor == len(data):
                break
            key = data[cursor:cursor + 3]
            match = last_match.get(key, -4097)
            length = 1
            if len(key) == 3 and cursor - match <= 4096:
                length = 3
                limit = min(18, len(data) - cursor)
                while length < limit and data[cursor + length] == data[match + length]:
                    length += 1
                ring = (match + 0xFEE) & 4095
                output.extend((ring & 255, ((ring >> 4) & 240) | (length - 3)))
            else:
                flags |= 1 << bit
                output.append(data[cursor])
            end = cursor + length
            while cursor < end:
                last_match[data[cursor:cursor + 3]] = cursor
                cursor += 1
        output[group] = flags
    if decode_lzss(output) != data:
        raise ValueError("Replacement LZSS data did not round-trip.")
    return output


def scene_resource(task, source, actors, bindings):
    name, extent = task
    kind = name.rsplit(".", 1)[1]
    with source.open("rb") as file:
        raw = disc.read_at(file, *extent)
    compressed = kind in ("lzs", "moz")
    decoded = bytes(decode_lzss(raw)) if compressed else raw
    changed = replace_scene(decoded, actors) if kind in ("pam", "lzs") else replace_scene_motions(decoded, bindings)
    if changed == decoded:
        return name, None
    return name, encode_lzss(changed) if compressed else changed


def apply_portrait(original, image):
    # rw_face is the verified US menu atlas. Only the Maya tile is rewritten.
    offset, = struct.unpack_from("<I", original, 4)
    header = offset * 4
    kind, flags, format_id, pixels = struct.unpack_from("<HBBI", original, header)
    palette_size = struct.unpack_from("<2H", original, header + 20)
    if (kind, flags, format_id, palette_size) != (0x42, 3, 1, (16, 16)):
        raise ValueError("Unexpected menu portrait atlas layout.")
    if struct.unpack_from("<2H", original, header + 28) != (128, 256):
        raise ValueError("Unexpected menu portrait atlas dimensions.")
    colors = [tuple(original[header + 128 + i * 4:header + 132 + i * 4]) for i in range(256)]
    opaque = [(i, color[:3]) for i, color in enumerate(colors) if color[3] >= 100]
    with image.open("rb") as file:
        magic, dimensions, depth, data = file.read(56 * 64 * 3 + 64).split(b"\n", 3)
    width, height = (int(value) for value in dimensions.split())
    if (magic, depth, width, height, len(data)) != (b"P6", b"255", 56, 64, 56 * 64 * 3):
        raise ValueError("The replacement portrait must be a 56×64 binary RGB PPM.")
    result = bytearray(original)
    start = header + pixels * 4
    for y in range(height):
        for x in range(width):
            p = (y * width + x) * 3
            rgb = data[p:p + 3]
            match, _ = min(opaque, key=lambda item: sum((a - b) ** 2 for a, b in zip(item[1], rgb)))
            # The GS indexes 8-bit palette entries with bits 3 and 4 exchanged.
            result[start + (y + 1) * 256 + x + 59] = (match & ~24) | ((match & 8) << 1) | ((match & 16) >> 1)
    return result


def replace_system_portrait(data, portrait):
    zero1, zero2, count, size = struct.unpack_from("<4I", data)
    if zero1 or zero2 or not 1 <= count <= 64 or size != len(data):
        raise ValueError("Unexpected SYSTEM.PAC archive header.")
    offsets = (*[struct.unpack_from("<I", data, 16 + 36 * index)[0] for index in range(count)], size)
    if offsets[0] < 16 + count * 36 or any(a >= b for a, b in zip(offsets, offsets[1:])):
        raise ValueError("Unexpected SYSTEM.PAC member offsets.")
    output = bytearray(data[:offsets[0]])
    matches = 0
    for index, (start, end) in enumerate(zip(offsets, offsets[1:])):
        entry = 16 + index * 36
        name = data[entry + 4:entry + 36].split(b"\0", 1)[0].decode("ascii")
        struct.pack_into("<I", output, entry, len(output))
        body = data[start:end]
        if name == PORTRAIT:
            original = decode_lzss(body)
            body = encode_lzss(bytes(apply_portrait(original, portrait)))
            body.extend(bytes((-len(body)) % 4))
            matches += 1
        output.extend(body)
    if matches != 1:
        raise ValueError("SYSTEM.PAC does not contain one portrait atlas.")
    struct.pack_into("<I", output, 12, len(output))
    return output


def write_system_portrait(base, output, portrait):
    offset, size, record = disc.root_extents(base, {"SYSTEM.PAC"}, records=True)["SYSTEM.PAC"]
    original = disc.read_at(base, offset, size)
    updated = replace_system_portrait(original, portrait)
    end = output.seek(0, 2)
    if len(updated) > size:
        offset = (end + disc.SECTOR - 1) // disc.SECTOR * disc.SECTOR
    output.seek(offset)
    output.write(updated)
    sector = offset // disc.SECTOR
    output.seek(record + 2)
    output.write(struct.pack("<I", sector) + struct.pack(">I", sector) +
                 struct.pack("<I", len(updated)) + struct.pack(">I", len(updated)))
    end = max(end, offset + len(updated))
    sectors = (end + disc.SECTOR - 1) // disc.SECTOR
    output.truncate(sectors * disc.SECTOR)
    output.seek(16 * disc.SECTOR + 80)
    output.write(struct.pack("<I", sectors) + struct.pack(">I", sectors))


class ArchiveUpdate:
    def __init__(self, base, output, index, directory, entries):
        self.base = base
        self.output = output
        self.index = index
        self.directory = directory
        self.entries = entries
        self.extents = disc.root_extents(base, records=True)
        self.fs2, self.original_size, self.record = self.extents["FS2.BIN"]
        self.cursor = self.original_size
        self.virtual = sum(self.extents[name][1] // disc.SECTOR for name in ("FS.BIN", "FS1.BIN"))
        self.image_size = base.seek(0, 2)
        if self.image_size % disc.SECTOR or self.fs2 + self.original_size > self.image_size:
            raise ValueError("Unexpected archive volume bounds.")
        # The verified image places FS2 last. Append after any trailing disc padding.
        self.end = self.image_size - self.fs2

    def write(self, name, data):
        offset, size = self.index[name]
        if len(data) > size:
            size = (len(data) + disc.SECTOR - 1) // disc.SECTOR * disc.SECTOR
            start = max(self.cursor, self.end)
            if start + size > 1 << 30:
                raise ValueError("The replacement resources exceed the last archive volume.")
            offset = self.fs2 + start
            struct.pack_into("<HI", self.directory, self.entries[name] + 10,
                             size // disc.SECTOR, self.virtual + start // disc.SECTOR)
            self.cursor = start + size
        self.output.seek(offset)
        self.output.write(data.ljust(size, b"\0"))

    def finish(self):
        disc.crypt_archive_directory(self.directory)
        self.output.seek(self.extents["FS.DIR"][0])
        self.output.write(self.directory)
        pvd = disc.read_at(self.base, 16 * disc.SECTOR, disc.SECTOR)
        if (pvd[:7] != b"\x01CD001\x01" or any(pvd[883:883 + len(SWAP_MARKER)]) or
                disc.read_at(self.base, 17 * disc.SECTOR, 7) != b"\xffCD001\x01"):
            raise ValueError("Unsupported ISO volume descriptor sequence.")
        if self.cursor != self.original_size:
            self.output.seek(self.record + 10)
            self.output.write(struct.pack("<I", self.cursor) + struct.pack(">I", self.cursor))
            sectors = (self.fs2 + self.cursor) // disc.SECTOR
            self.output.seek(16 * disc.SECTOR + 80)
            self.output.write(struct.pack("<I", sectors) + struct.pack(">I", sectors))
        self.output.seek(16 * disc.SECTOR + 883)
        self.output.write(SWAP_MARKER)


def field_assets(base, index, research):
    motion = battle.load_parser(research, "mov_tool.py")
    model = battle.load_parser(research, "tmd_tool.py")
    def read(name):
        return disc.read_at(base, *index[name])

    def named_clip(data, name):
        offsets = clip_bounds(data)
        for start, end in zip(offsets, offsets[1:]):
            if data[start + 8:start + 24].split(b"\0", 1)[0] == name:
                return motion["decode_clip"](data, start, end)
        raise ValueError("Missing field actor motion.")

    sample = read(SCENES + "last.pam")
    maya_model, maya_texture = actor_pair(sample, MAYA)
    velna_model, velna_texture = actor_pair(sample, VELNA)
    field_motions = read("data/battle/mya_f.mov")
    maya = named_clip(field_motions, b"myadef")
    velna = named_clip(read(FIELD + "last.mov"), b"belstd")
    maya_centers, maya_parts = battle.skeleton(maya_model, model["models"](maya_model)[0].parts, maya)
    velna_centers, velna_parts = battle.skeleton(velna_model, model["models"](velna_model)[0].parts, velna)
    actors = {
        MAYA: (bytes(battle.fit_mesh(velna_model, velna_centers, velna_parts, maya_centers,
                                    battle.VELNA_TO_MAYA, battle.VELNA_ARMS)), velna_texture),
        VELNA: (bytes(battle.fit_mesh(maya_model, maya_centers, maya_parts, velna_centers,
                                     battle.MAYA_TO_VELNA, battle.MAYA_ARMS)), maya_texture),
    }
    bindings = {(41, "jnt24_1"): slot_names(velna, battle.VELNA_TO_MAYA),
                (42, "bellh02"): slot_names(maya, battle.MAYA_TO_VELNA)}
    return actors, bindings, field_motions


def build(iso, research, destination, portrait, scene_filter):
    if destination.exists() or destination == iso:
        raise ValueError("Choose a new output file for the local ISO.")
    destination.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=destination.parent) as temp:
        candidate = Path(temp) / "swap.iso"
        battle.build(iso, candidate, research)
        with iso.open("rb") as base, candidate.open("r+b") as output:
            index, directory, entries = disc.archive_index(base, records=True)
            actors, bindings, field_motions = field_assets(base, index, research)
            update = ArchiveUpdate(base, output, index, directory, entries)
            update.write("data/battle/mya_f.tmd", actors[MAYA][0])
            update.write("data/battle/mya_f.tms", actors[MAYA][1])
            update.write("data/battle/mya_f.mov", replace_scene_motions(field_motions, bindings))
            if portrait:
                update.write(PORTRAIT, apply_portrait(disc.read_at(base, *index[PORTRAIT]), portrait))
            resources = []
            for name in sorted(index):
                if not name.startswith(SCENES) or not name.endswith(".pam"):
                    continue
                tag = name.removeprefix(SCENES).removesuffix(".pam")
                if scene_filter and tag not in scene_filter:
                    continue
                data = disc.read_at(base, *index[name])
                if MAYA + bytes(8) not in data and VELNA + bytes(8) not in data:
                    continue
                resources.extend(key for key in (name, SCENES + tag + ".mov", FIELD + tag + ".mov",
                                                   FIELD + tag + ".lzs", FIELD + tag + ".moz") if key in index)
            run = functools.partial(scene_resource, source=iso, actors=actors, bindings=bindings)
            completed = 0
            with ProcessPoolExecutor(max_workers=4) as pool:
                for name, result in pool.map(run, ((name, index[name]) for name in resources)):
                    if result is not None:
                        update.write(name, result)
                        completed += 1
                        print(f"Patched {name}", flush=True)
            update.finish()
            if portrait:
                write_system_portrait(base, output, portrait)
        candidate.rename(destination)
    print(f"Built {destination} with {completed} scene resources.")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("iso", type=Path)
    parser.add_argument("research_tools", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--portrait", type=Path, help="Local 56x64 RGB PPM rendered from Velna's model")
    parser.add_argument("--scene", action="append", help="Limit scene patching to this tag for a diagnostic build")
    args = parser.parse_args()
    try:
        build(args.iso.resolve(), args.research_tools.resolve(), args.output.resolve(), args.portrait, args.scene)
    except (OSError, ValueError, KeyError, struct.error) as error:
        parser.exit(1, f"{error}\n")


if __name__ == "__main__":
    main()
