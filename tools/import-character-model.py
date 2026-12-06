"""Fit an original GLB portrait to the US Lang head's existing vertex slots."""

import argparse
import importlib
import math
import struct
import sys
from pathlib import Path

import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree


sys.path.insert(0, str(Path(__file__).resolve().parent))
sys.dont_write_bytecode = True
pack = importlib.import_module("build-resource-pack")


def original_head(data, base, expected_count):
    if base + 160 > len(data):
        raise ValueError("Missing TMD part table.")
    for part in range(data[base + 3]):
        header = base + part * 0xa0
        if header + 0xa0 > len(data):
            raise ValueError("Truncated TMD part table.")
        name = data[header + 0x70:header + 0x80].split(b"\0", 1)[0]
        if name != b"lnghd01":
            continue
        offset = base + struct.unpack_from("<I", data, header + 0x14)[0]
        count = struct.unpack_from("<H", data, header + 0x40)[0]
        if count != expected_count or offset < header + 0xa0 or offset + 16 * count > len(data):
            raise ValueError("Unexpected head position table.")
        return header, offset, [Vector(struct.unpack_from("<3f", data, offset + 16 * i)) for i in range(count)]
    raise ValueError("Could not locate Lang's prototype head.")


def bounds(vertices):
    lo = Vector(tuple(min(point[i] for point in vertices) for i in range(3)))
    hi = Vector(tuple(max(point[i] for point in vertices) for i in range(3)))
    if min(hi - lo) < 0.00001:
        raise ValueError("The mesh needs nonzero width, height and depth.")
    return lo, hi


def fitted_positions(path, template, weight, mesh_name):
    if not 0 < path.stat().st_size <= 16 * 1024 * 1024 or path.suffix.lower() != ".glb":
        raise ValueError("Expected a self-contained GLB under 16 MiB.")
    import json
    with path.open("rb") as file:
        magic, version, size, metadata_bytes, kind = struct.unpack("<4sIII4s", file.read(20))
        if (magic, version, size, kind) != (b"glTF", 2, path.stat().st_size, b"JSON") or not 1 <= metadata_bytes <= 1024 * 1024:
            raise ValueError("Unsupported GLB header.")
        metadata = json.loads(file.read(metadata_bytes))
    if any("uri" in entry for key in ("buffers", "images") for entry in metadata.get(key, [])):
        raise ValueError("Use embedded GLB buffers and images.")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(path.resolve()))
    meshes = [obj for obj in bpy.context.scene.objects
              if obj.type == "MESH" and (obj.name == mesh_name if mesh_name else not obj.hide_render)]
    if len(meshes) != 1:
        raise ValueError("The GLB needs one portrait mesh. Select it with --mesh-name if needed.")
    mesh, transform = meshes[0].data, meshes[0].matrix_world
    if not 3 <= len(mesh.vertices) <= 100000:
        raise ValueError("Unsupported GLB vertex count.")
    portrait = []
    for vert in mesh.vertices:
        x, y, z = transform @ vert.co
        if not all(map(math.isfinite, (x, y, z))):
            raise ValueError("Portrait contains a nonfinite position.")
        portrait.append(Vector((x, -z, -y)))
    source_lo, source_hi = bounds(portrait)
    target_lo, target_hi = bounds(template)
    size = target_hi - target_lo
    mapped = [
        Vector(tuple(target_lo[i] + (point[i] - source_lo[i]) * size[i] / (source_hi[i] - source_lo[i])
                     for i in range(3)))
        for point in portrait
    ]
    mesh.calc_loop_triangles()
    tree = BVHTree.FromPolygons(mapped, [tri.vertices[:] for tri in mesh.loop_triangles], all_triangles=True)
    max_step = size.length * 0.085
    result = []
    for original in template:
        surface, _, _, distance = tree.find_nearest(original)
        if surface is None:
            raise ValueError("Unable to project the original vertex onto the replacement surface.")
        result.append(original.lerp(surface, weight * min(1.0, max_step / max(distance, 0.00001))))
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("disc", type=Path)
    parser.add_argument("mesh", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--blend", type=float, default=0.65)
    parser.add_argument("--mesh-name")
    parser.add_argument("--target", choices=("nohl", "prototype"), default="nohl")
    parser.add_argument("--messages", type=Path)
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:])
    if not 0 < args.blend <= 1 or args.output.resolve() == args.mesh.resolve():
        raise ValueError("Use a blend strength between zero and one and a separate output file.")
    if args.messages and (args.target != "nohl" or args.output.resolve() == args.messages.resolve()):
        raise ValueError("Message catalogs can only be combined into a separate Nohl output file.")
    kind = "translation" if args.target == "nohl" else "model"
    original = pack.original_resource(args.disc, kind)
    if args.target == "nohl":
        replacement, tokens = pack.lzss(original)
        if args.messages:
            pack.translate_data(replacement, pack.read_messages(args.messages))
        base, count = 544656, 142
    else:
        replacement = bytearray(original)
        base, count = struct.unpack_from("<I", original, 4)[0] * 4, 215
    header, offset, template = original_head(replacement, base, count)
    fitted = fitted_positions(args.mesh, template, args.blend, args.mesh_name)
    for i, point in enumerate(fitted):
        struct.pack_into("<3f", replacement, offset + 16 * i, *point)
    lo, hi = bounds(fitted)
    struct.pack_into("<6f", replacement, header + 0x28, lo.x, hi.x, lo.y, hi.y, lo.z, hi.z)
    if args.target == "nohl":
        replacement = pack.encode_lzss(original, replacement, tokens)
    pack.write_pack(args.output, args.disc, kind, original, replacement)
    print(f"Fitted {len(fitted)} Lang head slots to {args.mesh.name} in {args.target}.")


if __name__ == "__main__":
    main()
