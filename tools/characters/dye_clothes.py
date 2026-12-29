#!/usr/bin/env python3
"""Makes the infected's outfits: the characters' own suits (MakeHuman CC0 textures) dyed, dirtied and stained.

A suit's texture holds a whole outfit; it is split into its garments here (by place and colour), each garment gets a new
cloth colour with its folds and seams kept, and grime and dried blood are painted on inside the pieces, away from their
seams. Every suit yields <suit>_worn.png (about its own colours, worn), _a, _b, _c (dyed) and _soaked.png (the runners').

The survivor wears male_worksuit01 as it is, and nobody else may: its _worn has colours of its own, also under the blood of
_soaked, _green is a clean one for the living, and _uniform, its own light colours worn, is only ever dyed over by the game
(police, army, fire service). _army is the uniform of the living at the evacuation posts, clean and camouflaged.
A dye in which too much of the survivor's own cloth shows is refused.
_cream and _blue are clean as well: somebody else of the living wears the same suit as it is, and a street full of one shirt looks
like a uniform.
_bitten is what the living wear once the infected had them, as they lie there and when they get up: their own clothes, with
the blood of the bite from the neck down (tools/characters/bites, made from the bodies by bites.py); <dye>_bitten the same on a clean dye.
Deterministic: the same inputs give the same files.

Usage: python3 tools/characters/dye_clothes.py [outdir] [--only suit,...]     needs numpy, scipy and Pillow
The names must match CharacterModels.Infected.cs.
"""
import os
import sys

import numpy as np
from PIL import Image
from scipy import ndimage

HERE = os.path.dirname(os.path.abspath(__file__))
BITES = os.path.join(HERE, "bites")
TEXTURES = os.path.join(HERE, "..", "..", "Assets", "_Afterfall", "Resources", "Characters", "Textures")
N = 1024

# Garments of each suit in their dyes: sRGB colours, None leaves the cloth as it is. A pair is a striped cloth: ground, stripe.
SUITS = {
    "male_casualsuit01": {
        "a": {"shirt": (158, 116, 44), "trousers": (84, 66, 50)},
        "b": {"shirt": (178, 174, 160), "trousers": (48, 50, 58)},
        "c": {"shirt": (44, 104, 100), "trousers": (150, 134, 104)},
        "worn": {"shirt": (58, 72, 112), "trousers": None},
    },
    "male_casualsuit03": {
        "a": {"shirt": (186, 92, 34), "trousers": (44, 50, 72)},
        "b": {"shirt": ((168, 176, 184), (70, 92, 130)), "trousers": (52, 50, 50)},
        "c": {"shirt": (72, 108, 60), "trousers": (142, 126, 92)},
        "worn": {"shirt": None, "trousers": None},
        "cream": {"shirt": ((206, 194, 166), (136, 92, 52)), "trousers": (104, 84, 62)},
    },
    "male_casualsuit05": {
        "a": {"vest": (122, 74, 40), "shirt": (186, 178, 164), "trousers": None},
        "b": {"vest": (196, 160, 36), "shirt": (62, 64, 70), "trousers": (46, 52, 70)},
        "c": {"vest": (46, 62, 104), "shirt": ((176, 172, 166), (120, 60, 56)), "trousers": (136, 120, 92)},
        "worn": {"vest": (86, 98, 78), "shirt": None, "trousers": None},
    },
    "male_elegantsuit01": {
        "a": {"suit": (112, 112, 114)},
        "b": {"suit": (142, 118, 84)},
        "c": {"suit": (48, 58, 92)},
        "worn": {"suit": (44, 43, 43)},
    },
    "female_elegantsuit01": {
        "a": {"skirt": (168, 146, 112), "shirt": (196, 172, 164)},
        "b": {"skirt": (48, 58, 96), "shirt": ((178, 186, 192), (84, 112, 150))},
        "c": {"skirt": (46, 44, 46), "shirt": (188, 142, 48)},
        "worn": {"skirt": (84, 96, 82), "shirt": None},
        "blue": {"skirt": (52, 62, 96), "shirt": ((190, 200, 208), (74, 106, 152))},
    },
    "male_worksuit01": {
        "a": {"overalls": (92, 98, 62), "tee": (150, 146, 134)},
        "b": {"overalls": (196, 92, 30), "tee": (196, 192, 180)},
        "c": {"overalls": (122, 120, 114), "tee": (52, 62, 92)},
        "worn": {"overalls": (58, 60, 66), "tee": (110, 112, 74)},
        "uniform": {"overalls": None, "tee": None},
        "green": {"overalls": (76, 98, 62), "tee": (142, 142, 132)},
    },
}
CLEAN = ("green", "cream", "blue")
SURVIVORS, OWN = "male_worksuit01", 0.03  # the survivor's suit, and the most of a garment that may still look like it on others
BITTEN = ("male_casualsuit01", "male_casualsuit03", "male_casualsuit05", "female_elegantsuit01", "male_worksuit01")
OTHERS = {"male_casualsuit03": "cream", "female_elegantsuit01": "blue"}  # the clean dye that somebody wears beside those in the suit as it is
SOAKED = ("male_casualsuit01", "male_casualsuit03", "male_casualsuit05", "male_worksuit01")
# What the living wear, neither dirty nor torn; "camouflage" is the pattern below.
ISSUED = {"male_worksuit01": {"army": {"overalls": "camouflage", "tee": (100, 101, 72)}}}
# The ground of the pattern (its colours are those of the vests, MeshFactory.Infected.cs) and the patches on it: each lies where its own noise is over the share.
CAMOUFLAGE = ((0.0, (112, 104, 70)), (0.5, (72, 78, 46)), (0.62, (80, 61, 40)), (0.72, (44, 47, 32)))
UPPER = ("shirt", "vest", "suit", "overalls", "tee")


def linear(c):
    c = np.asarray(c, np.float32) / 255.0
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - 0.055)


def fbm(rng, cells, octaves=4):
    out, amp, total = np.zeros((N, N), np.float32), 1.0, 0.0
    for o in range(octaves):
        n = cells * 2 ** o
        grid = rng.random((n + 1, n + 1)).astype(np.float32)
        out += amp * ndimage.zoom(grid, N / n, order=3 if o < 2 else 1)[:N, :N]
        total += amp
        amp *= 0.5
    out /= total
    lo, hi = np.percentile(out, (1, 99))
    return np.clip((out - lo) / (hi - lo), 0, 1)


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def box(u0, u1, v0, v1):
    v, u = np.mgrid[0:N, 0:N].astype(np.float32) / N
    return (u >= u0) & (u < u1) & (v >= v0) & (v < v1)


def garments(suit, rgb):
    """Which garment each texel belongs to (texels between the pieces go to the nearest, so nothing bleeds in at a distance)."""
    r, g, b = (ndimage.uniform_filter(rgb[..., i], 9) for i in range(3))
    blue = (b > r * 1.12) & (b > 0.03)
    if suit == "male_casualsuit01":
        shoes = box(0, 0.31, 0, 0.31) | box(0.71, 0.88, 0.11, 0.21)
        trousers = box(0.355, 0.712, 0, 1) & ~shoes
        return {"trousers": trousers, "shirt": ~trousers & ~shoes}
    if suit == "male_casualsuit03":
        denim = ndimage.binary_closing(blue, iterations=12)
        return {"trousers": denim, "shirt": ~denim}
    if suit == "male_casualsuit05":
        shirt = box(0, 0.155, 0.12, 0.165) | box(0, 0.205, 0.175, 0.225) | box(0.57, 0.695, 0, 0.31) | box(0.83, 0.97, 0.25, 0.56) | box(0.6, 0.8, 0.555, 0.635)
        denim = ndimage.binary_closing(blue, iterations=12) & box(0, 0.6, 0.54, 1)
        return {"trousers": denim, "shirt": shirt, "vest": ~shirt & ~denim}
    if suit == "male_elegantsuit01":
        # Collar and tie as far as the shoulder of the front piece beside them, and the shoes as far as the seat and the top of a sleeve.
        collar = box(0.335, 0.418, 0, 0.19) | box(0.335, 0.45, 0, 0.115) | box(0.335, 0.5, 0, 0.1)
        light = ndimage.binary_dilation(rgb.mean(-1) > 0.12, iterations=3) | collar
        return {"suit": ~light & ~box(0.744, 1, 0.46, 0.705)}
    if suit == "female_elegantsuit01":
        # Its hem hangs lower in the middle, beside the sleeve.
        skirt = box(0, 0.785, 0, 0.53) | box(0.155, 0.785, 0, 0.555)
        return {"skirt": skirt, "shirt": ~skirt}
    tee = box(0.31, 0.69, 0.03, 0.35)
    return {"tee": tee, "overalls": ~tee & ~box(0.4, 0.55, 0.78, 1)}


def dyed(rgb, mask, colour, cloth):
    """The garment in another colour: its folds and seams over the new cloth; a striped one woven anew or plain.
    cloth: where there is cloth at all, for its usual brightness."""
    light = rgb @ np.array([0.2126, 0.7152, 0.0722], np.float32)
    weight = mask.astype(np.float32)
    if isinstance(colour[0], tuple):
        # Stripes: what was light stays the stripe.
        broad = ndimage.gaussian_filter(light * weight, 14) / np.maximum(ndimage.gaussian_filter(weight, 14), 1e-3)
        s = smooth(0.7, 1.7, light / np.maximum(broad, 1e-4))[..., None]
        folds = np.clip(broad / max(1e-4, float(np.median(broad[mask & cloth]))), 0.55, 1.5)[..., None] ** 0.6
        return (linear(colour[0]) * (1 - s) + linear(colour[1]) * s) * folds
    detail = light
    if light[mask & cloth].std() > 0.6 * light[mask & cloth].mean():
        # A strong weave would show through a plain dye.
        detail = ndimage.gaussian_filter(light * weight, 7) / np.maximum(ndimage.gaussian_filter(weight, 7), 1e-3) + light * 0.12
    broad = ndimage.gaussian_filter(detail * weight, 60) / np.maximum(ndimage.gaussian_filter(weight, 60), 1e-3)
    level = float(np.median(detail[mask & cloth]))
    d = np.clip(detail / np.maximum(broad, 1e-4), 0.3, 2.2) ** 0.8 * np.clip(broad / max(level, 1e-4), 0.5, 1.7) ** 0.4
    return linear(colour) * d[..., None]


def metal(rgb):
    """The buttons of the overalls, which are blue as the survivor's cloth is, in plain steel."""
    light = rgb @ np.array([0.2126, 0.7152, 0.0722], np.float32)
    w = ndimage.gaussian_filter(box(0.405, 0.55, 0.826, 1).astype(np.float32), 1.2)[..., None]
    return rgb * (1 - w) + (np.array([1.0, 0.95, 0.86], np.float32) * np.clip(light * 1.7, 0, 0.55)[..., None]) * w


def bitten(suit, rgb, dye=None):
    """The suit as the living wear it (or in one of its clean dyes), and the blood of a bite in the neck."""
    if suit == SURVIVORS or dye:
        rgb = worn(suit, dye or "green", rgb)
    near = np.asarray(Image.open(os.path.join(BITES, suit + ".png")).convert("L").resize((N, N), Image.BICUBIC)).astype(np.float32) / 255.0
    rng = np.random.default_rng(sum(ord(c) * (i + 3) for i, c in enumerate(suit + "bitten")))
    edge = fbm(rng, 12, 4)
    stain = smooth(0.2, 0.34, near + (edge - 0.5) * 0.34) * (near > 0.02)
    # Drops beside it, and thinner cloth at its rim where it has only been drawn in.
    stain = np.maximum(stain, smooth(0.78, 0.84, fbm(rng, 56, 2)) * smooth(0.05, 0.2, near) * 0.85)
    stain = (stain * (0.72 + 0.28 * smooth(0.3, 0.6, near)))[..., None]
    light = rgb.mean(-1)
    fold = 0.65 + 0.6 * np.clip(light / max(1e-3, float(np.median(light[light > 0.02]))), 0.2, 1.4)[..., None]
    # The colors of the blood on the ground (Afterfall/Blood): bright where it is thin, nearly black where the cloth is full of it.
    full = smooth(0.25, 0.7, near)[..., None]
    blood = np.array([0.092, 0.0065, 0.0057], np.float32) * (1 - full) + np.array([0.036, 0.0022, 0.002], np.float32) * full
    return rgb * (1 - stain) + blood * fold * (1.2 - 0.45 * edge[..., None]) * stain


def worn(suit, name, rgb):
    parts = garments(suit, rgb)
    seed = sum(ord(c) * (i + 3) for i, c in enumerate(suit + ("worn" if name == "uniform" else name)))
    rng = np.random.default_rng(seed)
    soaked = name == "soaked"
    dyes = SUITS[suit]["worn" if soaked else name]
    light = rgb.mean(-1)
    piece = ndimage.binary_opening(ndimage.gaussian_filter(np.abs(ndimage.sobel(light, 0)) + np.abs(ndimage.sobel(light, 1)) + light, 2) > 0.012, iterations=2)
    out = rgb.copy()
    for part, colour in dyes.items():
        mask = parts[part]
        if part == "overalls":
            # The ends of the straps lie beside the button, which is no cloth.
            mask = mask | box(0.4, 0.55, 0.78, 0.824) | box(0.4, 0.405, 0.78, 1)
        fabric = rgb if colour is None else dyed(rgb, mask, colour, piece)
        w = ndimage.gaussian_filter(mask.astype(np.float32), 1.2)[..., None]
        out = out * (1 - w) + fabric * w
    if suit == SURVIVORS:
        out = metal(out)
    if name in CLEAN:
        return out

    # Weeks in the street: dust into the light cloth, dirt in patches.
    grime, spots = fbm(rng, 5), fbm(rng, 24, 3)
    dirt = np.clip(smooth(0.45, 0.95, grime) * 0.5 + smooth(0.72, 0.95, spots) * 0.4, 0, 0.62)[..., None]
    grey = out.mean(-1, keepdims=True)
    out = (out * 0.82 + grey * 0.18) * 0.9
    out = out * (1 - dirt) + (np.array([0.075, 0.056, 0.038], np.float32) * (0.5 + 1.6 * np.sqrt(np.clip(grey, 0, 0.6)))) * dirt

    # Blood stays inside a piece: its edge is a seam on the body, where a stain would be cut off.
    inside = smooth(4, 26, ndimage.distance_transform_edt(piece & (np.indices((N, N)).min(0) > 3)))
    upper = np.zeros((N, N), bool)
    for part in parts:
        if part in UPPER:
            upper |= parts[part]
    edge = fbm(rng, 14, 4)
    stain = np.zeros((N, N), np.float32)
    ys, xs = np.nonzero(upper & (inside > 0.7))
    y, x = np.mgrid[0:N, 0:N].astype(np.float32)
    for _ in range(0 if len(ys) == 0 else 16 if soaked else 5 + int(rng.integers(0, 3))):
        i = int(rng.integers(len(ys)))
        r = rng.uniform(55, 130) if soaked else rng.uniform(26, 78)
        dy = y - ys[i]
        d = np.sqrt((x - xs[i]) ** 2 + (np.where(dy > 0, dy * 0.6, dy)) ** 2) / r
        stain = np.maximum(stain, smooth(0.42, 0.62, 1 - d * 0.55 + (edge - 0.5) * 0.75 - 0.12))
    drops = smooth(0.8, 0.86, fbm(rng, 60, 2)) * smooth(0.55, 0.8, fbm(rng, 6, 2))
    stain = np.maximum(stain, drops * 0.8 * upper)
    if soaked:
        stain = np.maximum(stain, smooth(0.3, 0.52, fbm(rng, 5, 5)) * np.where(upper, 0.96, 0.6))
        inside = np.maximum(inside, 0.75)
    stain = (stain * inside * (0.82 + 0.18 * edge))[..., None]
    fold = 0.6 + 0.8 * np.clip(light / max(1e-3, np.percentile(light[piece], 60)), 0.2, 1.4)[..., None]
    red = np.array([0.122, 0.0125, 0.0095], np.float32) if soaked else np.array([0.072, 0.0135, 0.0095], np.float32)
    out = out * (1 - stain) + red * fold * (1.25 - 0.5 * edge[..., None]) * stain
    return out


def own_cloth(suit, rgb, pixels):
    """The largest share of a garment that has about the colour it has undyed."""
    near = np.linalg.norm(pixels / 255.0 - srgb(rgb), axis=-1) < 0.2
    return max(float(near[part & (rgb.mean(-1) > 0.02)].mean()) for part in garments(suit, rgb).values())


def issued(suit, name, rgb):
    """A suit as it is handed out: dyed only."""
    parts = garments(suit, rgb)
    # To the ends of the straps, and their buttons.
    parts["overalls"] = ~parts["tee"]
    light = rgb.mean(-1)
    piece = ndimage.binary_opening(ndimage.gaussian_filter(np.abs(ndimage.sobel(light, 0)) + np.abs(ndimage.sobel(light, 1)) + light, 2) > 0.012, iterations=2)
    out = rgb.copy()
    for part, colour in ISSUED[suit][name].items():
        mask = parts[part]
        if colour == "camouflage":
            rng = np.random.default_rng(77)
            fabric = dyed(rgb, mask, (128, 128, 128), piece) / linear((128, 128, 128))
            pattern = np.zeros((N, N, 3), np.float32)
            for share, patch in CAMOUFLAGE:
                pattern[fbm(rng, 18, 3) >= share] = linear(patch)
            fabric = fabric * ndimage.gaussian_filter(pattern, (0.8, 0.8, 0))
        else:
            fabric = dyed(rgb, mask, colour, piece)
        w = ndimage.gaussian_filter(mask.astype(np.float32), 1.2)[..., None]
        out = out * (1 - w) + fabric * w
    return out


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    only = sys.argv[sys.argv.index("--only") + 1].split(",") if "--only" in sys.argv else None
    out = args[0] if args and args[0] != (",".join(only) if only else None) else TEXTURES
    os.makedirs(out, exist_ok=True)
    for suit, dyes in SUITS.items():
        if only and suit not in only:
            continue
        image = Image.open(os.path.join(TEXTURES, suit + "_diffuse.png"))
        rgb = linear(np.asarray(image.convert("RGB").resize((N, N), Image.LANCZOS)))
        for name in list(dyes) + (["soaked"] if suit in SOAKED else []) + (["bitten"] if suit in BITTEN else []) + ([OTHERS[suit] + "_bitten"] if suit in OTHERS else []) + list(ISSUED.get(suit, ())):
            dye = name[:-len("_bitten")] if name.endswith("_bitten") else None
            made = issued(suit, name, rgb) if name in ISSUED.get(suit, ()) else bitten(suit, rgb, dye) if name == "bitten" or dye else worn(suit, name, rgb)
            pixels = (srgb(made) * 255 + 0.5).astype(np.uint8)
            if suit == SURVIVORS and name != "uniform" and own_cloth(suit, rgb, pixels) > OWN:
                raise SystemExit(f"{suit}_{name}: {own_cloth(suit, rgb, pixels):.0%} of a garment is still the survivor's own")
            Image.fromarray(pixels).save(os.path.join(out, f"{suit}_{name}.png"), optimize=True)
            print(suit, name)


if __name__ == "__main__":
    main()
