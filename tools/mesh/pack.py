"""Round-trip a static Unity render mesh through gltfpack. Gameplay colliders stay in Unity."""
import argparse
import json
import struct
import subprocess
from pathlib import Path

# Unity and glTF use opposite handedness. Reflect X on both crossings and reverse the winding.
def reflect(vectors):
    return [dict(v, x=-v["x"]) for v in vectors]


def winding(indices):
    return [i for a, b, c in zip(indices[::3], indices[1::3], indices[2::3]) for i in (a, c, b)]


def pack(directory, executable, ratio):
    src = json.loads((directory / "source.json").read_text())
    blob = bytearray()
    views, accessors = [], []

    def attribute(data, shape, component, fmt):
        while len(blob) % 4:
            blob.append(0)
        start = len(blob)
        for row in data:
            blob.extend(struct.pack("<" + fmt, *row))
        views.append({"buffer": 0, "byteOffset": start, "byteLength": len(blob) - start})
        accessors.append({"bufferView": len(views)-1, "type": shape, "componentType": component,
                          "count": len(data), "min": list(map(min, zip(*data))), "max": list(map(max, zip(*data)))})
        return len(accessors)-1

    attributes = {}
    fields = [("POSITION","vertices","xyz"),("NORMAL","normals","xyz"),
              ("TEXCOORD_0","uv","xy"),("COLOR_0","colors","rgba")]
    for semantic, name, axes in fields:
        values = src[name]
        if not values:
            continue
        if name in ("vertices", "normals"):
            values = reflect(values)
        data = [tuple(v[k] for k in axes) for v in values]
        attributes[semantic] = attribute(data, "VEC" + str(len(axes)), 5126, "f"*len(axes))
    indices = attribute([(i,) for i in winding(src["indices"])], "SCALAR", 5125, "I")
    (directory / "mesh.bin").write_bytes(blob)
    doc = {"asset":{"version":"2.0"}, "scenes":[{"nodes":[0]}], "scene":0, "nodes":[{"mesh":0}],
           "meshes":[{"primitives":[{"indices":indices,"attributes":attributes}]}],
           "accessors":accessors,"bufferViews":views,"buffers":[{"uri":"mesh.bin","byteLength":len(blob)}]}
    source = directory / "source.gltf"
    source.write_text(json.dumps(doc))
    target = directory / "lod.gltf"
    subprocess.run([executable, "-i", source, "-o", target, "-noq", "-kv", "-kn", "-si", str(ratio),
                    "-se", "0.012", "-sp"], check=True)
    doc = json.loads(target.read_text())
    if doc.get("extensionsRequired"):
        raise ValueError("Unexpected required glTF extension")
    prim = doc["meshes"][0]["primitives"][0]
    buf = (directory / doc["buffers"][0]["uri"]).read_bytes()

    def read(index, width):
        a = doc["accessors"][index]
        view = doc["bufferViews"][a["bufferView"]]
        fmt = "<" + {5121:"B",5123:"H",5125:"I",5126:"f"}[a["componentType"]]*width
        offset = view.get("byteOffset",0) + a.get("byteOffset",0)
        stride = view.get("byteStride", struct.calcsize(fmt))
        rows = [struct.unpack_from(fmt, buf, offset+i*stride) for i in range(a["count"])]
        if a.get("normalized"):
            divisor = {5121:255, 5123:65535}[a["componentType"]]
            rows = [tuple(v/divisor for v in row) for row in rows]
        return rows

    result = {"indices":winding([row[0] for row in read(prim["indices"],1)])}
    for semantic, name, axes in fields:
        index = prim["attributes"].get(semantic)
        values = [] if index is None else [dict(zip(axes,row)) for row in read(index,len(axes))]
        if src[name] and not values:
            raise ValueError(f"Lost render attribute {semantic}")
        result[name] = reflect(values) if name in ("vertices","normals") else values
    (directory / "result.json").write_text(json.dumps(result, separators=(",",":")))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory",type=Path)
    parser.add_argument("gltfpack")
    parser.add_argument("ratio",type=float)
    args = parser.parse_args()
    pack(args.directory, args.gltfpack, args.ratio)
