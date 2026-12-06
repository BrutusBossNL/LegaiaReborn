"""Verify reusable facial motion, skin textures and model variants in Blender and glTF."""

import hashlib
import importlib
import json
import struct
import sys
from pathlib import Path

import bpy
from mathutils import Vector

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).parent))
portrait = importlib.import_module("render-skin-study")

RIG_SHA = "99f179bce0aa850b45d4191a1d0d234c5851f881c057439470ded3bddf729a24"
WEIGHTS_SHA = "0f3641d651ae3d00ad6b4ccee43142edb109d3bd909d27d9e4139ef1beed8625"
BONES = ("spine01", "neck01", "neck02", "neck03", "head", "eye.L", "eye.R")
CHANNELS = {
    "eyeBlinkLeft": ("eye-left-closure.target", "e38cb77fd888de3d0d944efe6f3511bf3ca4076b0397fa7c840d8368f08205c2"),
    "eyeBlinkRight": ("eye-right-closure.target", "58faf2c199272bfd87478ea122cdaa4b4b8669505be0d75f777c5471527b2b15"),
    "jawOpen": ("mouth-open.target", "07377ba3a3eb1b92b00029908f896ea1f8cc50356789f54268d897f2e89c2843"),
    "smile": ("mouth-corner-puller.target", "75ec1f2356c381aa44065f2b812daafae85c5a918843b978d04cf6d8bc79dbe4"),
}
PERFORMANCE = (
    (1, 0.0, 0.0, 0.0, 0.0, 0.0), (8, -0.07, 0.0, 0.0, 0.0, 0.0),
    (10, -0.08, 1.0, 1.0, 0.0, 0.0), (13, -0.10, 0.0, 0.0, 0.0, 0.0),
    (23, 0.10, 0.0, 0.0, 0.8, 0.0), (35, 0.07, 0.0, 0.0, 0.0, 0.7),
    (48, 0.0, 0.0, 0.0, 0.0, 0.0),
)


def pinned(path, sha256):
    data = path.read_bytes()
    if hashlib.sha256(data).hexdigest() != sha256:
        raise ValueError(f"{path.name} does not match the reviewed MakeHuman asset.")
    return data.decode("utf-8-sig")


def retained_bone(name, definition):
    while name is not None and name not in BONES:
        name = definition[name]["parent"]
    return name


def make_rig(data, original):
    armature = bpy.data.armatures.new("Portrait skeleton")
    rig = bpy.data.objects.new("Portrait rig", armature)
    bpy.context.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")

    def point(joint):
        indexes = data["joints"][joint]
        return sum((portrait.world_position(original[i]) for i in indexes), Vector((0, 0, 0))) / len(indexes)

    for bone in BONES:
        spec = data["bones"][bone]
        parent = retained_bone(spec["parent"], data["bones"])
        joint = armature.edit_bones.new(bone)
        joint.head, joint.tail = point(spec["head"]), point(spec["tail"])
        if parent:
            joint.parent = armature.edit_bones[parent]
    bpy.ops.object.mode_set(mode="OBJECT")
    return rig


def read_deformations(source, remap, definition):
    weights = json.loads(pinned(source / "default_weights.mhw", WEIGHTS_SHA))["weights"]
    influences = [{} for _ in remap]
    for bone, values in weights.items():
        target = retained_bone(bone, definition) or BONES[0]
        for index, amount in values:
            if index in remap and amount > 0.0:
                weights_at_vertex = influences[remap[index]]
                weights_at_vertex[target] = weights_at_vertex.get(target, 0.0) + amount
    if any(not entry for entry in influences):
        raise ValueError("The reviewed weights leave portrait vertices without a joint.")
    deltas = {}
    for channel, (filename, digest) in CHANNELS.items():
        offsets = {}
        for line in pinned(source / filename, digest).splitlines():
            line = line.strip()
            if line and not line.startswith("#"):
                index, x, y, z = line.split()
                if int(index) in remap:
                    offsets[remap[int(index)]] = Vector((float(x) * 0.1, -float(z) * 0.1, float(y) * 0.1))
        if not any(delta.length > 0 for delta in offsets.values()):
            raise ValueError(f"{channel} does not deform the portrait.")
        deltas[channel] = offsets
    return influences, deltas


def face_model(name, rig, geometry, material, weights, morphs, wider=False):
    vertices, faces, texcoords, *_ = geometry

    def reshape(v):
        result = v.copy()
        if wider:
            jaw = max(0.0, 1.0 - abs(v.z - 0.068) / 0.054)
            result.x *= 1.0 + 0.34 * jaw
            result.y += 0.003 * jaw
        return result

    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([reshape(v) for v in vertices], [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj["materialSlot"] = "face"
    mesh.materials.append(material)
    uv = mesh.uv_layers.new(name="SkinUV")
    for poly, coords in zip(mesh.polygons, texcoords):
        poly.use_smooth = True
        for loop_index, coord in zip(poly.loop_indices, coords):
            uv.data[loop_index].uv = coord
    groups = {bone: obj.vertex_groups.new(name=bone) for bone in BONES}
    for index, influences in enumerate(weights):
        strongest = sorted(influences.items(), key=lambda item: (-item[1], item[0]))[:4]
        total = sum(amount for _, amount in strongest)
        for bone, amount in strongest:
            groups[bone].add([index], amount / total, "REPLACE")
    obj.modifiers.new("Portrait skin", "ARMATURE").object = rig
    obj.parent = rig
    obj.shape_key_add(name="Basis")
    for channel, offsets in morphs.items():
        shape = obj.shape_key_add(name=channel, from_mix=False)
        for index, delta in offsets.items():
            shape.data[index].co = reshape(vertices[index] + delta)
    return obj


def alternate_material():
    image = bpy.data.images.new("Original alternate skin texture", width=16, height=16, alpha=False)
    image.pixels.foreach_set([0.42, 0.22, 0.128, 1.0] * (16 * 16))
    image.pack()
    mat = portrait.skin(None)
    mat.name = "Alternate skin"
    nodes = mat.node_tree.nodes
    texture = nodes.new("ShaderNodeTexImage")
    texture.image = image
    mat.node_tree.links.new(texture.outputs["Color"], nodes.get("Principled BSDF").inputs["Base Color"])
    return mat


def export_model(path, model, rig):
    bpy.ops.object.select_all(action="DESELECT")
    rig.select_set(True)
    model.select_set(True)
    bpy.context.view_layer.objects.active = model
    bpy.ops.export_scene.gltf(filepath=str(path), use_selection=True, export_animations=False, export_extras=True)
    with path.open("rb") as stream:
        stream.seek(12)
        length, chunk = struct.unpack("<I4s", stream.read(8))
        assert chunk == b"JSON"
        gltf = json.loads(stream.read(length))
        length, chunk = struct.unpack("<I4s", stream.read(8))
        assert chunk == b"BIN\0"
        binary = stream.read(length)

    def fingerprint(view_index):
        view = gltf["bufferViews"][view_index]
        start = view.get("byteOffset", 0)
        return hashlib.sha256(binary[start:start + view["byteLength"]]).hexdigest()

    def accessor_fingerprint(index):
        return fingerprint(gltf["accessors"][index]["bufferView"])

    assert not gltf.get("animations") and gltf["images"]
    assert any("skin" in node and node["extras"]["materialSlot"] == "face" for node in gltf["nodes"])
    assert gltf["meshes"][0]["extras"]["targetNames"] == list(CHANNELS)
    joints = tuple(gltf["nodes"][i] for i in gltf["skins"][0]["joints"])
    assert {node["name"] for node in joints} == set(BONES)
    attributes = gltf["meshes"][0]["primitives"][0]["attributes"]
    return {
        "rig": (joints, accessor_fingerprint(gltf["skins"][0]["inverseBindMatrices"])),
        "positions": accessor_fingerprint(attributes["POSITION"]),
        "uv": accessor_fingerprint(attributes["TEXCOORD_0"]),
        "weights": accessor_fingerprint(attributes["WEIGHTS_0"]),
        "joints": accessor_fingerprint(attributes["JOINTS_0"]),
        "texture": fingerprint(gltf["images"][0]["bufferView"]),
    }


def animate(model, clip):
    for sample in clip["frames"]:
        for channel, value in sample["face"].items():
            key = model.data.shape_keys.key_blocks[channel]
            key.value = value
            key.keyframe_insert(data_path="value", frame=sample["frame"])


def main(source, output):
    output.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0
    geometry = portrait.read_bust(source / "base.obj")
    rig_data = json.loads(pinned(source / "default.mhskel", RIG_SHA))
    rig = make_rig(rig_data, geometry[-1])
    weights, morphs = read_deformations(source, geometry[-2], rig_data["bones"])
    material = portrait.skin(source / "skin-albedo.png")
    base = face_model("Base portrait", rig, geometry, material, weights, morphs)
    variant = face_model("Wider-jaw portrait", rig, geometry, material, weights, morphs, wider=True)
    assert any((a.co - b.co).length > 0.001 for a, b in zip(base.data.vertices, variant.data.vertices))

    original = export_model(output / "portrait-base.glb", base, rig)
    base.data.materials[0] = alternate_material()
    repaint = export_model(output / "portrait-texture-variant.glb", base, rig)
    assert repaint["texture"] != original["texture"]
    assert {**repaint, "texture": original["texture"]} == original
    base.data.materials[0] = material
    replacement = export_model(output / "portrait-model-variant.glb", variant, rig)
    assert replacement["rig"] == original["rig"] and replacement["positions"] != original["positions"]

    clip = {"rig": "PortraitDemo-v1", "fps": 24, "frames": [
        {"frame": frame, "headRotationZ": turn, "face": dict(zip(CHANNELS, values))}
        for frame, turn, *values in PERFORMANCE
    ]}
    clip_path = output / "portrait-performance.json"
    clip_path.write_text(json.dumps(clip, indent=2) + "\n", encoding="utf-8")
    clip = json.loads(clip_path.read_text(encoding="utf-8"))
    head = rig.pose.bones["head"]
    head.rotation_mode = "XYZ"
    for sample in clip["frames"]:
        head.rotation_euler.z = sample["headRotationZ"]
        head.keyframe_insert(data_path="rotation_euler", frame=sample["frame"])
    for model in (base, variant):
        animate(model, clip)
    variant.location.x = 0.24
    scene = bpy.context.scene
    scene.render.fps = clip["fps"]
    scene.frame_end = clip["frames"][-1]["frame"]
    scene.frame_set(10)
    assert all(model.data.shape_keys.key_blocks["eyeBlinkLeft"].value > 0.99 for model in (base, variant))
    scene.frame_set(23)
    assert all(abs(model.data.shape_keys.key_blocks["jawOpen"].value - 0.8) < 0.0001 for model in (base, variant))
    assert abs(head.rotation_euler.z - 0.10) < 0.0001
    scene.frame_set(1)
    bpy.ops.object.select_all(action="DESELECT")
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type == "VIEW_3D":
                view = area.spaces.active.region_3d
                view.view_location = (0.12, -0.07, 0.12)
                view.view_rotation = Vector((0, -1, 0.12)).to_track_quat("Z", "Y")
                view.view_distance = 0.65
                view.view_perspective = "ORTHO"
                area.spaces.active.overlay.show_overlays = False
    bpy.ops.wm.save_as_mainfile(filepath=str(output / "portrait-rig.blend"))
    print("Verified one pose clip with two head meshes and three GLB exports.")


if __name__ == "__main__":
    source, output = sys.argv[sys.argv.index("--") + 1:]
    main(Path(source).resolve(), Path(output).resolve())
