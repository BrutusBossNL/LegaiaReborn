"""Add original 3D grass to explicitly marked surfaces of a GLB terrain."""

import argparse
import importlib
import math
import random
import sys
from pathlib import Path

import bpy

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).parent))
from foliage_geometry import append_blade, blade_materials

studio = importlib.import_module("render-hd-study")


def receiving_triangles(objects, material_names, minimum_normal):
    depsgraph = bpy.context.evaluated_depsgraph_get()
    triangles = []
    areas = []
    for obj in objects:
        if obj.type != "MESH":
            continue
        evaluated = obj.evaluated_get(depsgraph)
        mesh = evaluated.to_mesh()
        try:
            eligible = {i for i, material in enumerate(mesh.materials)
                        if material and material.name in material_names}
            if not eligible:
                continue
            mesh.calc_loop_triangles()
            for triangle in mesh.loop_triangles:
                if triangle.material_index not in eligible:
                    continue
                a, b, c = [evaluated.matrix_world @ mesh.vertices[index].co for index in triangle.vertices]
                cross = (b - a).cross(c - a)
                double_area = cross.length
                if double_area <= 1e-8 or not math.isfinite(double_area) or cross.z / double_area < minimum_normal:
                    continue
                triangles.append((a, b, c))
                areas.append(0.5 * double_area)
        finally:
            evaluated.to_mesh_clear()
    return triangles, areas


def scatter(objects, material_names, density, slope, max_blades, seed):
    triangles, areas = receiving_triangles(objects, material_names, math.cos(math.radians(slope)))
    if not triangles:
        raise ValueError("No upward-facing triangles use the specified grass materials.")
    count = min(max_blades, int(sum(areas) * density + 0.5))
    if count == 0:
        raise ValueError("The chosen area and density produce no grass blades.")
    rng = random.Random(seed)
    vertices, faces, colors = [], [], []
    materials = blade_materials(studio.material)
    remaining = count
    # Select tufts by surface area, independent of how each mesh is triangulated.
    for a, b, c in rng.choices(triangles, weights=areas, k=math.ceil(count / 4)):
        u, v = math.sqrt(rng.random()), rng.random()
        root = a * (1 - u) + b * (u * (1 - v)) + c * (u * v)
        root.z -= 0.012
        scale = rng.uniform(0.45, 1.24)
        for _ in range(min(remaining, 4)):
            append_blade(vertices, faces, root, rng, scale)
            colors.extend([rng.randrange(len(materials))] * 8)
            remaining -= 1
    mesh = bpy.data.meshes.new("Reborn grass geometry")
    mesh.from_pydata(vertices, [], faces)
    mesh.update()
    foliage = bpy.data.objects.new("Reborn grass", mesh)
    bpy.context.collection.objects.link(foliage)
    for material in materials:
        mesh.materials.append(material)
    for face, color in zip(mesh.polygons, colors):
        face.material_index = color
        face.use_smooth = True
    return count


def main(args):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("terrain", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--material", required=True, action="append", help="Exact grass-receiving material name")
    parser.add_argument("--density", default=48, type=float, help="Blades per square metre")
    parser.add_argument("--slope", default=38, type=float, help="Maximum slope in degrees")
    parser.add_argument("--max-blades", default=80000, type=int)
    parser.add_argument("--seed", default=227, type=int)
    config = parser.parse_args(args)
    terrain, output = config.terrain.resolve(), config.output.resolve()
    if terrain.suffix.lower() != ".glb" or not terrain.is_file():
        parser.error("Choose an existing terrain .glb file.")
    if output.suffix.lower() != ".glb" or output.exists():
        parser.error("Choose a new output .glb path.")
    if not (0 < config.density <= 2000 and 0 <= config.slope < 90 and 1 <= config.max_blades <= 250000):
        parser.error("Density, slope and blade count must be within the supported ranges.")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(terrain))
    count = scatter(list(bpy.context.scene.objects), set(config.material), config.density,
                    config.slope, config.max_blades, config.seed)
    output.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.export_scene.gltf(filepath=str(output), export_lights=True, export_cameras=True)
    print(f"Exported {count:,} original grass blades to {output}")


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:])
