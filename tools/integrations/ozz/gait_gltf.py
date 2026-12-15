"""Export AFTERFALL's local gait controls as an offline glTF animation for gltf2ozz."""
import argparse
import base64
import json
import math
import struct
from pathlib import Path


def rotation(degrees):
    # Unity Quaternion.Euler rotates around Z, then X, then Y.
    x, y, z = (math.radians(v) / 2 for v in degrees)
    sx, sy, sz = map(math.sin, (x, y, z))
    cx, cy, cz = map(math.cos, (x, y, z))
    return (cy*sx*cz + sy*cx*sz, sy*cx*cz - cy*sx*sz,
            cy*cx*sz - sy*sx*cz, cy*cx*cz + sy*sx*sz)


def export(source, output):
    clip = json.loads(source.read_text())
    frames = clip["frames"] + clip["frames"][:1]
    nodes = [{"name": n} for n in ("pelvis", "chest", "head", "upper_arm_l", "forearm_l",
                                    "upper_arm_r", "forearm_r", "foot_target_l", "foot_target_r")]
    for parent, children in ((0, [1, 7, 8]), (1, [2, 3, 5]), (3, [4]), (5, [6])):
        nodes[parent]["children"] = children
    data = bytearray()
    views, accessors, samplers, channels = [], [], [], []

    def accessor(values, shape):
        offset = len(data)
        for v in values:
            data.extend(struct.pack("<" + "f" * len(v), *v))
        views.append({"buffer": 0, "byteOffset": offset, "byteLength": len(data) - offset})
        accessors.append({"bufferView": len(views)-1, "componentType": 5126, "count": len(values),
                          "type": shape, "min": list(map(min, zip(*values))), "max": list(map(max, zip(*values)))})
        return len(accessors)-1

    time = accessor([(clip["duration"] * i / (len(frames)-1),) for i in range(len(frames))], "SCALAR")
    for joint, key, path in ((0,"pelvis","translation"), (0,"pelvisRot","rotation"), (1,"chestRot","rotation"),
                             (2,"headRot","rotation"), (3,"armL","rotation"), (4,"foreL","rotation"),
                             (5,"armR","rotation"), (6,"foreR","rotation"), (7,"footL","translation"),
                             (7,"pitchL","rotation"), (8,"footR","translation"), (8,"pitchR","rotation")):
        values = [frame[key] for frame in frames]
        if path == "rotation":
            values = [rotation(v if isinstance(v, list) else (v, 0, 0)) for v in values]
        index = accessor(values, "VEC4" if path == "rotation" else "VEC3")
        channels.append({"sampler": len(samplers), "target": {"node": joint, "path": path}})
        samplers.append({"input": time, "output": index})
    uri = "data:application/octet-stream;base64," + base64.b64encode(data).decode()
    doc = {"asset":{"version":"2.0"}, "scene":0, "scenes":[{"nodes":[0]}], "nodes":nodes,
           "skins":[{"joints":list(range(len(nodes))), "skeleton":0}], "accessors":accessors,
           "buffers":[{"byteLength":len(data),"uri":uri}], "bufferViews":views,
           "animations":[{"name":clip["name"], "samplers":samplers, "channels":channels}]}
    output.write_text(json.dumps(doc))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("clip", type=Path)
    parser.add_argument("gltf", type=Path)
    arguments = parser.parse_args()
    export(arguments.clip, arguments.gltf)
