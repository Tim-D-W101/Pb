"""Reads and writes the characters' GLB files as plain arrays, leaving everything it isn't asked to change (the rig, its
rest pose, the idle clip) byte for byte as it was: Blender's own importer and exporter turn the bones."""
import json
import struct

import numpy as np

TYPES = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
PARTS = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}


class Glb:
    """A GLB with one mesh of one primitive."""

    def __init__(self, path):
        data = open(path, "rb").read()
        length = struct.unpack("<I", data[12:16])[0]
        self.json = json.loads(data[20:20 + length])
        self.binary = data[20 + length + 8:]
        self.primitive = self.json["meshes"][0]["primitives"][0]

    def accessor(self, index):
        a = self.json["accessors"][index]
        view = self.json["bufferViews"][a["bufferView"]]
        start = view.get("byteOffset", 0) + a.get("byteOffset", 0)
        parts = PARTS[a["type"]]
        values = np.frombuffer(self.binary, TYPES[a["componentType"]], a["count"] * parts, start)
        return values.reshape(-1, parts).copy() if parts > 1 else values.copy()

    def attribute(self, name):
        return self.accessor(self.primitive["attributes"][name])

    def triangles(self):
        return self.accessor(self.primitive["indices"]).astype(np.int64).reshape(-1, 3)

    def view(self, index):
        v = self.json["bufferViews"][index]
        return self.binary[v.get("byteOffset", 0):v.get("byteOffset", 0) + v["byteLength"]]

    def picture(self, texture):
        return self.view(self.json["images"][self.json["textures"][texture]["source"]]["bufferView"])

    def bones(self):
        """The skin's bones by name, with where each is in the mesh's own space (rest pose): name -> 4x4 matrix (rows)."""
        skin = self.json["skins"][0]
        inverse = self.accessor(skin["inverseBindMatrices"]).reshape(-1, 4, 4).transpose(0, 2, 1)
        return {self.json["nodes"][n]["name"]: np.linalg.inv(m.astype(np.float64)) for n, m in zip(skin["joints"], inverse)}

    def bone_names(self):
        return [self.json["nodes"][n]["name"] for n in self.json["skins"][0]["joints"]]


def quaternion(m):
    """A rotation matrix as (x, y, z, w)."""
    w = np.sqrt(max(0.0, 1 + m[0, 0] + m[1, 1] + m[2, 2])) / 2
    if w > 1e-3:
        return np.array([m[2, 1] - m[1, 2], m[0, 2] - m[2, 0], m[1, 0] - m[0, 1], 4 * w * w]) / (4 * w)
    i = int(np.argmax(np.diag(m)))
    j, k = (i + 1) % 3, (i + 2) % 3
    q = np.zeros(4)
    q[i] = np.sqrt(max(0.0, 1 + m[i, i] - m[j, j] - m[k, k])) / 2
    q[j], q[k], q[3] = (m[j, i] + m[i, j]) / (4 * q[i]), (m[k, i] + m[i, k]) / (4 * q[i]), (m[k, j] - m[j, k]) / (4 * q[i])
    return q


def multiply(a, b):
    """a then b in a's frame (a * b), for quaternions (x, y, z, w); a may be many."""
    ax, ay, az, aw = np.moveaxis(np.asarray(a, float), -1, 0)
    bx, by, bz, bw = b
    return np.stack([aw * bx + ax * bw + ay * bz - az * by, aw * by - ax * bz + ay * bw + az * bx,
                     aw * bz + ax * by - ay * bx + az * bw, aw * bw - ax * bx - ay * by - az * bz], -1)


def write(path, source, mesh, pictures, material, bones):
    """Writes ``source`` again with a new mesh (name -> array, "indices" the triangles), pictures (files beside it, by name)
    and one material; the nodes, the skin and the clips are the source's, but for the bones that were turned in ``bones``
    (bone -> 4x4 matrix in the mesh's space, as Glb.bones gives them), which turn in every clip too."""
    turned = {}
    before = source.bones()
    for name, matrix in bones.items():
        old, new = (m[:3, :3] / np.linalg.norm(m[:3, 0]) for m in (before[name], matrix))
        if not np.allclose(old, new, atol=1e-5):
            turned[name] = quaternion(old.T @ new)
    j = json.loads(json.dumps(source.json))
    old_mesh = set(source.primitive["attributes"].values()) | {source.primitive["indices"]}
    accessors, views, chunks, at = [], [], [], [0]

    def add_view(data, target=None):
        pad = (-at[0]) % 4
        chunks.append(b"\0" * pad)
        at[0] += pad
        view = {"buffer": 0, "byteOffset": at[0], "byteLength": len(data)}
        if target:
            view["target"] = target
        views.append(view)
        chunks.append(data)
        at[0] += len(data)
        return len(views) - 1

    # The clips' keys of a turned bone, and the bind poses, are written anew.
    skin_bind = source.json["skins"][0]["inverseBindMatrices"]
    turning = {}
    for clip in source.json.get("animations", []):
        for channel in clip["channels"]:
            name = source.json["nodes"][channel["target"]["node"]].get("name")
            if name in turned and channel["target"]["path"] == "rotation":
                turning[clip["samplers"][channel["sampler"]]["output"]] = turned[name]
    for node in j["nodes"]:
        if node.get("name") in turned:
            node["rotation"] = multiply(np.array(node.get("rotation", [0, 0, 0, 1])), turned[node["name"]]).tolist()

    moved = {}
    for i, a in enumerate(source.json["accessors"]):
        if i in old_mesh:
            continue
        copy = {k: v for k, v in a.items() if k not in ("bufferView", "byteOffset")}
        data = source.accessor(i)
        if i in turning:
            data = multiply(data, turning[i]).astype(np.float32)
            copy.pop("min", None)
            copy.pop("max", None)
        if i == skin_bind:
            data = np.array([np.linalg.inv(bones[n]).T for n in source.bone_names()], np.float32)
            copy.pop("min", None)
            copy.pop("max", None)
        copy["bufferView"] = add_view(np.ascontiguousarray(data).tobytes())
        moved[i] = len(accessors)
        accessors.append(copy)

    names = {"POSITION": ("VEC3", np.float32), "NORMAL": ("VEC3", np.float32), "TANGENT": ("VEC4", np.float32), "TEXCOORD_0": ("VEC2", np.float32),
             "JOINTS_0": ("VEC4", np.uint8), "WEIGHTS_0": ("VEC4", np.float32)}
    codes = {np.float32: 5126, np.uint8: 5121, np.uint32: 5125, np.uint16: 5123}
    attributes = {}
    for name, (kind, dtype) in names.items():
        if name not in mesh:
            continue
        data = np.ascontiguousarray(mesh[name], dtype)
        accessor = {"bufferView": add_view(data.tobytes(), 34962), "componentType": codes[dtype], "count": len(data), "type": kind}
        if name == "POSITION":
            accessor["min"], accessor["max"] = data.min(0).tolist(), data.max(0).tolist()
        attributes[name] = len(accessors)
        accessors.append(accessor)
    dtype = np.uint16 if len(mesh["POSITION"]) < 65536 else np.uint32
    data = np.ascontiguousarray(mesh["indices"], dtype).reshape(-1)
    indices = len(accessors)
    accessors.append({"bufferView": add_view(data.tobytes(), 34963), "componentType": codes[dtype], "count": len(data), "type": "SCALAR"})

    for skin in j.get("skins", []):
        skin["inverseBindMatrices"] = moved[skin["inverseBindMatrices"]]
    for clip in j.get("animations", []):
        for sampler in clip["samplers"]:
            sampler["input"], sampler["output"] = moved[sampler["input"]], moved[sampler["output"]]
    # The pictures stay files beside the model (the engine imports each once), and aren't put inside it as well.
    images = [{"uri": name, "mimeType": "image/jpeg", "name": name.rsplit(".", 1)[0]} for name in pictures]
    j.pop("extensionsUsed", None)
    j["accessors"], j["bufferViews"], j["images"] = accessors, views, images
    j["samplers"] = [{"magFilter": 9729, "minFilter": 9987}]
    j["textures"] = [{"sampler": 0, "source": i} for i in range(len(images))]
    j["materials"] = [material]
    j["meshes"] = [{"name": j["meshes"][0]["name"], "primitives": [{"attributes": attributes, "indices": indices, "material": 0}]}]
    body = b"".join(chunks)
    body += b"\0" * ((-len(body)) % 4)
    j["buffers"] = [{"byteLength": len(body)}]
    text = json.dumps(j, separators=(",", ":")).encode()
    text += b" " * ((-len(text)) % 4)
    with open(path, "wb") as f:
        f.write(struct.pack("<III", 0x46546C67, 2, 12 + 8 + len(text) + 8 + len(body)))
        f.write(struct.pack("<II", len(text), 0x4E4F534A) + text)
        f.write(struct.pack("<II", len(body), 0x004E4942) + body)


def write_plain(path, meshes, pictures, material):
    """Writes a GLB of plain meshes (name -> its arrays, as ``write`` takes them), a node each, sharing one material and its pictures."""
    accessors, views, chunks, at, made = [], [], [], 0, []
    kinds = {"POSITION": ("VEC3", np.float32, 5126), "NORMAL": ("VEC3", np.float32, 5126), "TEXCOORD_0": ("VEC2", np.float32, 5126), "indices": ("SCALAR", np.uint16, 5123)}
    for name, arrays in meshes.items():
        own = {}
        for key, (kind, dtype, code) in kinds.items():
            data = np.ascontiguousarray(arrays[key], dtype)
            data = data.reshape(-1) if key == "indices" else data
            raw = data.tobytes() + b"\0" * (-data.nbytes % 4)
            views.append({"buffer": 0, "byteOffset": at, "byteLength": data.nbytes, "target": 34963 if key == "indices" else 34962})
            accessor = {"bufferView": len(views) - 1, "componentType": code, "count": len(data), "type": kind}
            if key == "POSITION":
                accessor["min"], accessor["max"] = data.min(0).tolist(), data.max(0).tolist()
            own[key] = len(accessors)
            accessors.append(accessor)
            chunks.append(raw)
            at += len(raw)
        made.append({"name": name, "primitives": [{"attributes": {k: v for k, v in own.items() if k != "indices"}, "indices": own["indices"], "material": 0}]})
    j = {
        "asset": {"version": "2.0", "generator": "tools/art/players"}, "scene": 0, "scenes": [{"nodes": list(range(len(made)))}],
        "nodes": [{"name": m["name"], "mesh": i} for i, m in enumerate(made)], "meshes": made, "materials": [material],
        "images": [{"uri": name, "mimeType": "image/jpeg", "name": name.rsplit(".", 1)[0]} for name in pictures],
        "samplers": [{"magFilter": 9729, "minFilter": 9987}], "textures": [{"sampler": 0, "source": i} for i in range(len(pictures))],
        "accessors": accessors, "bufferViews": views, "buffers": [{"byteLength": at}],
    }
    text = json.dumps(j, separators=(",", ":")).encode()
    text += b" " * (-len(text) % 4)
    body = b"".join(chunks)
    with open(path, "wb") as f:
        f.write(struct.pack("<III", 0x46546C67, 2, 12 + 8 + len(text) + 8 + len(body)))
        f.write(struct.pack("<II", len(text), 0x4E4F534A) + text)
        f.write(struct.pack("<II", len(body), 0x004E4942) + body)
