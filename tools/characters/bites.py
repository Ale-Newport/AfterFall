"""Where on a suit the blood of a bite runs: from the left of the neck over the shoulder and down the chest.

A suit's texture is cut into pieces that lie anywhere, so the place is found on the body and carried over to the texture:
one small grey picture for every suit that somebody of the living wears (tools/characters/bites/<suit>.png, white where the
teeth went in). dye_clothes.py paints the blood by it. To be run again when a suit is new or its model has changed:

  /Applications/Blender.app/Contents/MacOS/Blender -b --python tools/characters/bites.py -- Assets/_Afterfall/Resources/Characters tools/characters/bites
"""
import json
import os
import sys

import bpy
import numpy as np

SIZE = 256
REACH = 0.17   # metres from the bite to where the blood ends, upwards and to the sides
RUNS = 0.36    # downwards it is as much farther
BEHIND = 0.55  # what is left of it on the back


def bones(armature):
    return {b.name: np.array(armature.matrix_world @ b.head_local) for b in armature.data.bones}


def blood(points, normals, at):
    """How near to the bite each point is (1 there, 0 out of reach), in metres with z up and the face towards -y."""
    d = points - at
    d[:, 2] = np.where(d[:, 2] < 0, d[:, 2] * RUNS, d[:, 2])
    near = np.clip(1.0 - np.linalg.norm(d, axis=1) / REACH, 0.0, 1.0)
    return near * np.where(normals[:, 1] > 0.25, BEHIND, 1.0)


def paint(obj, at):
    mesh = obj.data
    mesh.calc_loop_triangles()
    m = np.array(obj.matrix_world)
    points = np.empty(len(mesh.vertices) * 3)
    mesh.vertices.foreach_get("co", points)
    normals = np.empty(len(mesh.vertices) * 3)
    mesh.vertices.foreach_get("normal", normals)
    points = points.reshape(-1, 3) @ m[:3, :3].T + m[:3, 3]
    normals = normals.reshape(-1, 3) @ m[:3, :3].T
    normals /= np.maximum(np.linalg.norm(normals, axis=1, keepdims=True), 1e-9)
    worth = blood(points, normals, at)
    uv = np.empty(len(mesh.loops) * 2)
    mesh.uv_layers.active.data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 2) * SIZE
    out = np.full((SIZE, SIZE), -1.0)
    for t in mesh.loop_triangles:
        a, b, c = (uv[i] for i in t.loops)
        w = worth[list(t.vertices)]
        lo, hi = np.floor(np.minimum(np.minimum(a, b), c)).astype(int), np.ceil(np.maximum(np.maximum(a, b), c)).astype(int)
        area = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
        if abs(area) < 1e-9:
            continue
        for y in range(max(lo[1], 0), min(hi[1] + 1, SIZE)):
            for x in range(max(lo[0], 0), min(hi[0] + 1, SIZE)):
                px, py = x + 0.5, y + 0.5
                v = ((px - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (py - a[1])) / area
                n = ((b[0] - a[0]) * (py - a[1]) - (px - a[0]) * (b[1] - a[1])) / area
                if v < -0.2 or n < -0.2 or v + n > 1.2:
                    continue
                out[y, x] = max(out[y, x], float(np.clip(w[0] * (1 - v - n) + w[1] * v + w[2] * n, 0, 1)))
    # Past the edge of a piece it goes on for a few texels: nothing bleeds in from there at a distance.
    for _ in range(4):
        grown = out.copy()
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            grown = np.where(out < 0, np.maximum(grown, np.roll(out, (dy, dx), (0, 1))), grown)
        out = grown
    return np.maximum(out, 0.0)


def main():
    folder, outdir = sys.argv[sys.argv.index("--") + 1:][:2]
    os.makedirs(outdir, exist_ok=True)
    found = {}
    for name in sorted(f[:-5] for f in os.listdir(folder) if f.endswith(".json")):
        with open(os.path.join(folder, name + ".json")) as f:
            manifest = json.load(f)
        if manifest["role"] == "infected":
            continue
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=os.path.join(folder, name + ".fbx"), use_anim=False)
        at = bones(next(o for o in bpy.data.objects if o.type == 'ARMATURE'))
        # On the slope from the neck to the shoulder, in front of the bones.
        bite = at["neck_01"] * 0.55 + at["upperarm_l"] * 0.45 + np.array([0.0, -0.05, 0.03])
        for part in manifest["parts"]:
            if part["kind"] != "cloth" or part["lod"] != 0 or "suit" not in part["mesh"]:
                continue
            suit = part["albedo"].split("/")[-1].replace("_diffuse", "")
            worn = paint(bpy.data.objects[part["mesh"]], bite)
            found[suit] = np.maximum(found[suit], worn) if suit in found else worn
    for suit, worn in sorted(found.items()):
        image = bpy.data.images.new(suit, SIZE, SIZE, alpha=False)
        image.colorspace_settings.name = 'Non-Color'
        image.pixels.foreach_set(np.repeat(worn[:, :, None], 4, axis=2).astype(np.float32).ravel())
        scene = bpy.context.scene
        scene.render.image_settings.file_format = 'PNG'
        scene.render.image_settings.color_mode = 'BW'
        scene.render.image_settings.compression = 100
        scene.view_settings.view_transform = 'Raw'
        image.save_render(os.path.join(outdir, suit + ".png"), scene=scene)
        print("BITE", suit, round(float(worn.max()), 2), round(float((worn > 0.3).mean()), 4))


if __name__ == "__main__":
    main()
