#!/usr/bin/env python3
"""AFTERFALL's catalogue recipes: the crafting chains that turn the catalogue's materials into one another.

Every recipe here is AFTERFALL's own design, written as chains of a few kinds (unpacking, shaping and firing clay,
smelting and casting, forging and assembling tools, butchering, tanning and textiles), never copied from another
game's recipe data. Recipes are abstract (inputs, a station, a time, outputs, and the tools they need by action:
"saw", or "carve|cut" for either): no real-world instructions.

    python3 tools/item-catalog/recipes.py        # writes Content/Recipes/catalog_*.json and recipe_packs.json

A recipe whose items do not all exist is skipped and listed, so the chains follow the catalogue as it grows.
"""
import collections
import glob
import json
import os
import re
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
CONTENT = os.path.join(ROOT, "Assets", "_Afterfall", "Resources", "Content")
RECIPE_DIR = os.path.join(CONTENT, "Recipes")

# Stations the player has: "" by hand, workbench, campfire and quern (crafting stations); furnace and workshop are machines.
HAND, BENCH, FIRE, FURNACE, SHOP = "", "workbench", "campfire", "furnace", "workshop"


def load_items():
    defs = {}
    for it in json.load(open(os.path.join(CONTENT, "items.json"))):
        defs[it["id"]] = it
    for path in sorted(glob.glob(os.path.join(CONTENT, "Items", "*.json"))):
        for it in json.load(open(path)):
            defs[it["id"]] = it
    return defs


DEFS = load_items()
NAMES = {i: d["name"] for i, d in DEFS.items()}
BASE_RECIPES = {r["id"] for r in json.load(open(os.path.join(CONTENT, "recipes.json")))}


class Book:
    """Collects recipes by pack, skipping any whose items are missing."""

    def __init__(self):
        self.packs = collections.OrderedDict()
        self.ids = set(BASE_RECIPES)
        self.skipped = []

    def add(self, pack, rid, name, inputs, outputs, station=HAND, tech="", category="General", duration=2.0, tools=()):
        ins = [amount(a) for a in inputs]
        outs = [amount(a) for a in outputs]
        missing = [i for i, _ in ins + outs if i not in NAMES]
        if missing:
            self.skipped.append((rid, missing))
            return
        if rid in self.ids:
            return
        # A station machine holds at most 3 (furnace) or 4 (workshop) different inputs.
        limit = {FURNACE: 3, SHOP: 4}.get(station, 6)
        if len(ins) > limit:
            raise SystemExit(f"{rid}: {len(ins)} inputs, the {station} takes {limit}")
        self.ids.add(rid)
        r = collections.OrderedDict()
        r["id"] = rid
        r["name"] = name
        r["inputs"] = [f"{i}:{q}" for i, q in ins]
        r["outputs"] = [f"{i}:{q}" for i, q in outs]
        if station:
            r["station"] = station
        if tools:
            if station in (FURNACE, SHOP):
                raise SystemExit(f"{rid}: a machine recipe cannot need tools")
            r["tools"] = list(tools)
        if tech:
            r["requiredTech"] = tech
        r["duration"] = duration
        r["category"] = category
        self.packs.setdefault(pack, []).append(r)


def amount(a):
    if isinstance(a, tuple):
        return a
    i, _, q = a.partition(":")
    return i, int(q or 1)


def n(i):
    return NAMES.get(i, i)


def has(i):
    return i in NAMES


B = Book()

# ------------------------------------------------------------------------------------------------- unpacking
# A box, carton, bundle or stack opens into what it holds (true of the thing, not a game rule).
UNPACK = {
    "nails_box": ("nails", 50), "nails_carton": ("nails_box", 4), "screws_box": ("screws", 40), "screws_carton": ("screws_box", 4),
    "paperclip_box": ("paperclip", 50), "adhesive_tape_box": ("scotchtape", 6), "duct_tape_box": ("duct_tape", 4),
    "rope_stack": ("rope", 5), "wire_stack": ("wire", 5), "barbed_wire_stack": ("barbed_wire", 5),
    "leather_strips_bundle": ("leather_strips", 10), "denim_strips_bundle": ("denim_strips", 10), "sheet_rope_bundle": ("sheet_rope", 5),
    "twigs_bundle": ("twigs", 8), "firewood_bundle": ("wood", 4), "log_stacks": ("wood", 6), "claybag": ("clay", 6),
    "tissue_box": ("tissue", 20), "cap_gun_cap_box": ("cap_gun_cap", 10), "fishing_hook_box": ("fishing_hook", 20),
    "suture_needle_box": ("suture_needle", 10), "bandage_box": ("bandage", 6), "cotton_balls_box": ("cotton_balls", 20),
    "garbagebag_box": ("garbagebag", 10), "candle_box": ("candle", 6), "light_bulb_box": ("light_bulb", 4),
    "money_bundle": ("money", 20), "egg_carton": ("egg", 12), "cigarette_carton": ("cigarette_pack", 10),
    "ripped_sheets_bundle": ("cloth", 6), "ripped_sheets_sterilized_bundle": ("cloth", 6), "magnesium_firestarter": ("magnesium_shavings", 6),
    "beer_pack": ("beer_can", 6),
}


def opened(i):
    """How a store is opened, by what it is called: a bundle is untied, a stack taken apart, a stick of magnesium shaved."""
    verb = "Shave" if i == "magnesium_firestarter" else {"Bundle": "Untie", "Stack": "Take Apart"}.get(n(i).split()[0], "Open")
    return f"{verb} {n(i)}"


for box, (inside, q) in UNPACK.items():
    B.add("catalog_unpacking", f"unpack_{box}", opened(box), [(box, 1)], [(inside, q)], HAND, category="Unpacking", duration=1.0)

# Every boxed food, drink and ammunition carton opens into its contents. Things that only end in "box" are left
# alone: a bag (a cigar box holds what is put in it), a drink sold in a box, a car's glove box; and the small batteries
# of a torch, which are fitted by the box and are not the batteries of a battery bank.
NOT_A_BOX = {"glove_box", "juice_box", "wine_box", "macandcheese_box", "battery_box"}
for i in sorted(NAMES):
    m = re.match(r"^(.*)_(box|carton)$", i)
    if not m or i in UNPACK or i in NOT_A_BOX or any(k in DEFS[i] for k in ("container", "wear")):
        continue
    base = m.group(1)
    cands = [base, base + "_rounds", base + "s", base + "_box"] if m.group(2) == "carton" else [base, base + "_rounds", base + "s"]
    target = next((c for c in cands if has(c) and c != i), None)
    if target and not target.startswith("bag_"):
        q = 4 if m.group(2) == "carton" and target.endswith("_box") else (6 if base.startswith(("canned", "tinned", "tuna", "dented", "mystery", "water_ration")) else 12)
        B.add("catalog_unpacking", f"unpack_{i}", f"Open {n(i)}", [(i, 1)], [(target, q)], HAND, category="Unpacking", duration=1.0)

# ------------------------------------------------------------------------------------------------- the garden
# A seed packet opens into its seeds; a garden sprayer is filled with a home-made pest spray (soapy water, tobacco
# steeped in water, milk); ground seeds make a paste.
SEED_OF = {"potato": "seed_potato", "sunflower": "sunflower_seeds"}
for i in sorted(NAMES):
    if not i.endswith("_bag_seed"):
        continue
    crop = i[:-len("_bag_seed")]
    seed = SEED_OF.get(crop, crop + "_seed")
    if has(seed):
        B.add("catalog_garden", f"open_{i}", f"Open {n(i)}", [(i, 1)], [(seed, 6 if seed == "seed_potato" else 10)], HAND, category="Garden", duration=1.0)
for out, extra in (("gardening_spray_aphids", [("soap", 1)]), ("gardening_spray_cigarettes", [("cigarette", 4)]), ("gardening_spray_milk", [("canned_milk", 1)])):
    B.add("catalog_garden", f"mix_{out}", f"Mix {n(out)}", [("gardening_spray", 1), ("water_bottle", 1)] + extra, [(out, 1), ("empty_bottle", 1)], HAND,
          category="Garden", duration=3.0)
B.add("catalog_garden", "grind_seed_paste", n("seed_paste"), [("sunflower_seeds", 12)], [("seed_paste", 1)], HAND,
      category="Garden", duration=4.0, tools=("grind",))
B.add("catalog_garden", "press_sunflower_oil", n("oil_vegetable"), [("sunflower_seeds", 24)], [("oil_vegetable", 1)], BENCH, category="Garden",
      duration=8.0, tools=("press",))
for herb, poultice in (("comfrey", "comfrey_cataplasm"), ("plantain", "plantain_cataplasm"), ("wild_garlic", "wild_garlic_cataplasm")):
    B.add("catalog_garden", f"grind_{poultice}", n(poultice), [(herb, 2)], [(poultice, 1)], HAND, category="Medicine", duration=4.0, tools=("grind",))
B.add("catalog_garden", "make_seed_paste_bowl", n("seed_paste_bowl"), [("seed_paste", 1), ("bowl", 1)], [("seed_paste_bowl", 1)], HAND, category="Garden", duration=1.0)

# ------------------------------------------------------------------------------------------------- clay: shape, then fire
CLAY_SIZE = {"brick": 2, "tile": 1, "shingle": 1, "pipe_segment": 2, "pot": 3, "jar": 2, "bowl": 1, "mug": 1, "plate": 1, "teacup": 1,
             "crucible": 3, "crucible_small": 2, "mortar_and_pestle": 2, "ingot_mold": 2, "bar_mold": 2, "sheet_mold": 2,
             "bench_anvil_mold": 6, "blacksmith_anvil_mold": 8, "block_anvil_mold": 6, "bench_vise_parts_mold": 4, "smoking_pipe": 1,
             "glass_blowing_pipe": 2, "canteen": 2}


def clay_amount(i):
    for k in sorted(CLAY_SIZE, key=len, reverse=True):
        if k in i:
            return CLAY_SIZE[k]
    return 2


# Wooden patterns press clay into shape and are kept.
PATTERNS = {"wooden_brick_mold": "clay_brick_unfired", "wooden_tile_mold": "clay_tile_unfired", "wooden_shingle_mold": "clay_shingle_unfired",
            "wooden_bar_cast_mold": "clay_bar_mold_unfired", "wooden_ingot_cast_mold": "clay_ingot_mold_unfired",
            "wooden_bench_anvil_mold": "clay_bench_anvil_mold_unfired", "wooden_blacksmith_anvil_mold": "clay_blacksmith_anvil_mold_unfired",
            "wooden_block_anvil_mold": "clay_block_anvil_mold_unfired", "wooden_bench_vise_parts_mold_crude": "clay_bench_vise_parts_mold_unfired_crude"}
for pat, out in PATTERNS.items():
    B.add("catalog_ceramics", f"carve_{pat}", f"Carve {n(pat)}", [("planks", 2), ("woodglue", 1)], [(pat, 1)], BENCH, category="Ceramics", duration=6.0,
          tools=("carve|cut", "measure"))
    q = 2 if any(k in out for k in ("brick", "tile", "shingle")) else 1
    B.add("catalog_ceramics", f"press_{out}", f"Press {n(out)}", [(pat, 1), ("clay", clay_amount(out) * q)], [(out, q), (pat, 1)], BENCH,
          category="Ceramics", duration=4.0)

for i in sorted(NAMES):
    if "unfired" not in i:
        continue
    fired = i.replace("_unfired", "")
    if not has(fired):
        continue
    if i not in PATTERNS.values():
        B.add("catalog_ceramics", f"shape_{i}", f"Shape {n(i)}", [("clay", clay_amount(i))], [(i, 1)], BENCH, category="Ceramics", duration=4.0,
              tools=("shape",))
    B.add("catalog_ceramics", f"fire_{i}", f"Fire {n(fired)}", [(i, 1)], [(fired, 1)], FURNACE, category="Ceramics", duration=20.0)
B.add("catalog_ceramics", "carve_clay_tool_carved", n("clay_tool_carved"), [("splinters", 2)], [("clay_tool_carved", 1)], HAND, category="Ceramics",
      duration=3.0, tools=("carve|cut",))
B.add("catalog_ceramics", "glaze_clay_jar", f"Glaze {n('clay_jar')}", [("clay_jar", 1), ("quicklime", 1)], [("clay_jar_glazed", 1)], FURNACE,
      category="Ceramics", duration=20.0)

# ------------------------------------------------------------------------------------------------- smelting and casting
SMELT = [  # (input, qty, ingot)
    ("copper_ore", 2, "copper_ingot"), ("malachite", 2, "copper_ingot"), ("malachite_large", 1, "copper_ingot"), ("copper_scrap", 3, "copper_ingot"),
    ("hematite", 2, "iron_ingot"), ("hematite_large", 1, "iron_ingot"), ("iron_scrap", 3, "iron_ingot"), ("iron_chunk", 2, "iron_ingot"),
    ("iron_piece", 4, "iron_ingot"), ("iron_bloom", 1, "iron_ingot"), ("scrap_metal_industrial", 3, "iron_ingot"),
    ("steel_scrap", 3, "steel_ingot"), ("steel_chunk", 2, "steel_ingot"), ("steel_piece", 4, "steel_ingot"), ("steel_slug", 2, "steel_ingot"),
    ("sword_shard", 2, "steel_ingot"), ("sword_shard_scrap", 3, "steel_ingot"), ("katana_shard", 2, "steel_ingot"), ("crude_sword_shard", 3, "iron_ingot"),
    ("aluminum_scrap", 3, "aluminum"), ("aluminum_fragments", 6, "aluminum"), ("brass_scrap", 3, "brass_ingot"),
    ("gold_scrap", 3, "gold_bar"), ("silver_scrap", 3, "silver_bar"),
]
for src, q, ingot in SMELT:
    B.add("catalog_metalworking", f"smelt_{src}", f"Smelt {n(src)}", [(src, q)], [(ingot, 1)], FURNACE, category="Smelting", duration=12.0)
B.add("catalog_metalworking", "bloomery_iron", n("iron_bloom"), [("iron_ore", 3), ("charcoal", 2)], [("iron_bloom", 1)], FURNACE, category="Smelting", duration=16.0)
B.add("catalog_metalworking", "make_coke", n("coke"), [("charcoal", 4)], [("coke", 1)], FURNACE, category="Smelting", duration=16.0)
B.add("catalog_metalworking", "make_coke_crafted", n("coke") + " (crafted charcoal)", [("charcoal_crafted", 4)], [("coke", 1)], FURNACE, category="Smelting", duration=16.0)
B.add("catalog_metalworking", "char_wood_pit", n("charcoal_crafted"), [("wood", 3)], [("charcoal_crafted", 2)], FIRE, category="Smelting", duration=20.0)
B.add("catalog_metalworking", "make_steel", n("steel_ingot"), [("iron_ingot", 2), ("coke", 1)], [("steel_ingot", 1)], FURNACE, "metalworking", "Smelting", 20.0)
B.add("catalog_metalworking", "make_brass", n("brass_ingot"), [("copper_ingot", 2), ("aluminum", 1)], [("brass_ingot", 2)], FURNACE, "metalworking", "Smelting", 16.0)
B.add("catalog_metalworking", "burn_limestone", n("quicklime"), [("limestone", 2)], [("quicklime", 1)], FURNACE, category="Smelting", duration=16.0)

# Casting: fill a fired clay mould in the furnace, knock the casting out at the bench (the mould is kept).
for metal, ingot, src, q in (("iron", "iron_ingot", "iron_scrap", 3), ("steel", "steel_ingot", "steel_scrap", 3)):
    B.add("catalog_metalworking", f"cast_{metal}_ingot_mold", f"Cast {n(metal + '_ingot_mold')}", [("clay_ingot_mold", 1), (src, q)],
          [(f"{metal}_ingot_mold", 1)], FURNACE, "metalworking", "Casting", 16.0)
    B.add("catalog_metalworking", f"knock_{metal}_ingot_mold", f"Knock out {n(ingot)}", [(f"{metal}_ingot_mold", 1)], [(ingot, 1), ("clay_ingot_mold", 1)],
          BENCH, "metalworking", "Casting", 3.0)
    B.add("catalog_metalworking", f"cast_{metal}_bar_mold", f"Cast {n(metal + '_bar_mold')}", [("clay_bar_mold", 1), (ingot, 1)],
          [(f"{metal}_bar_mold", 1)], FURNACE, "metalworking", "Casting", 16.0)
    B.add("catalog_metalworking", f"knock_{metal}_bar_mold", f"Knock out {n('small_bar')}", [(f"{metal}_bar_mold", 1)], [("small_bar", 2), ("clay_bar_mold", 1)],
          BENCH, "metalworking", "Casting", 3.0)
B.add("catalog_metalworking", "cast_sheet_metal", n("sheet_metal"), [("clay_sheet_mold", 1), ("iron_ingot", 2)], [("sheet_metal", 1), ("clay_sheet_mold", 1)],
      FURNACE, "metalworking", "Casting", 16.0)
B.add("catalog_metalworking", "cast_iron_block", n("iron_block"), [("iron_ingot", 4)], [("iron_block", 1)], FURNACE, "metalworking", "Casting", 20.0)
B.add("catalog_metalworking", "cast_steel_block", n("steel_block"), [("steel_ingot", 4)], [("steel_block", 1)], FURNACE, "metalworking", "Casting", 20.0)

# Working stock at the bench.
STOCK = [
    ("iron_band", [("iron_ingot", 1)], 2), ("iron_band_small", [("iron_band", 1)], 2), ("wire", [("iron_ingot", 1)], 4),
    ("copper_wire", [("copper_ingot", 1)], 6), ("copper_sheet", [("copper_ingot", 2)], 1), ("barbed_wire", [("wire", 3)], 1),
    ("heavy_chain_link", [("pierced_chunk_iron", 1)], 2), ("heavy_chain", [("heavy_chain_link", 6)], 1),
    ("small_sheet_metal", [("sheet_metal", 1)], 4), ("small_sheet", [("copper_sheet", 1)], 4), ("gold_sheet", [("gold_bar", 1)], 2),
    ("silver_sheet", [("silver_bar", 1)], 2), ("buckle", [("brass_ingot", 1)], 4), ("button", [("brass_ingot", 1)], 12),
    ("hinge", [("small_sheet_metal", 1), ("screws", 4)], 2), ("latch", [("small_sheet_metal", 1), ("screws", 2)], 1),
    ("doorknob", [("brass_ingot", 1), ("screws", 2)], 1), ("nuts_bolts", [("small_bar", 1)], 8), ("screws", [("small_bar", 1)], 20),
    ("pierced_ingot_iron", [("iron_ingot", 1)], 1), ("pierced_ingot_steel", [("steel_ingot", 1)], 1),
    ("pierced_chunk_iron", [("iron_chunk", 1)], 1), ("pierced_chunk_steel", [("steel_chunk", 1)], 1),
    ("pierced_block_iron", [("iron_block", 1)], 1), ("pierced_block_steel", [("steel_block", 1)], 1),
    ("welding_rods", [("wire", 2), ("small_bar", 1)], 6), ("steel_wool", [("wire", 2)], 2),
    ("circular_sawblade", [("steel_ingot", 2)], 1), ("small_sawblade", [("steel_ingot", 1)], 1), ("hacksaw_blade", [("small_bar", 1)], 2),
    ("glass_blowing_pipe", [("small_bar", 2)], 1), ("needle_forged", [("wire", 1)], 4), ("bucket_forged", [("sheet_metal", 1), ("iron_band", 1)], 1),
]
# The tools each piece of stock is worked with: hot work on the anvil with a hammer and tongs, wire drawn through a
# draw plate, sheet cut with snips or a saw, holes punched or drilled, teeth and threads filed.
FORGE = ("smith", "hammer", "grip")
STOCK_TOOLS = {
    "iron_band": FORGE, "iron_band_small": FORGE, "copper_sheet": FORGE, "gold_sheet": FORGE, "silver_sheet": FORGE, "heavy_chain_link": FORGE,
    "bucket_forged": FORGE, "wire": ("draw", "grip"), "copper_wire": ("draw", "grip"), "barbed_wire": ("grip",), "heavy_chain": ("grip",),
    "small_sheet_metal": ("snip|saw",), "small_sheet": ("snip|saw",), "buckle": ("file",), "button": ("drill",),
    "hinge": ("screw",), "latch": ("screw",), "doorknob": ("screw",), "nuts_bolts": ("file",), "screws": ("file",),
    "pierced_ingot_iron": ("punch",) + FORGE, "pierced_ingot_steel": ("punch",) + FORGE, "pierced_chunk_iron": ("punch",) + FORGE,
    "pierced_chunk_steel": ("punch",) + FORGE, "pierced_block_iron": ("punch",) + FORGE, "pierced_block_steel": ("punch",) + FORGE,
    "circular_sawblade": ("file",), "small_sawblade": ("file",), "hacksaw_blade": ("file",), "needle_forged": ("file",),
    "welding_rods": ("draw",), "glass_blowing_pipe": ("drill",),
}
for out, ins, q in STOCK:
    B.add("catalog_metalworking", f"work_{out}", n(out), ins, [(out, q)], BENCH, "metalworking", "Metalworking", 6.0, tools=STOCK_TOOLS.get(out, ()))
B.add("catalog_metalworking", "forge_nails", n("nails"), [("small_bar", 1)], [("nails", 20)], BENCH, "metalworking", "Metalworking", 8.0,
      tools=("smith", "hammer", "heading"))
# Pierced stock is the anvil's core: anvils from blocks and chunks.
for anvil, ins in (("block_anvil_untreated", [("pierced_block_iron", 1)]), ("bench_anvil_untreated", [("pierced_ingot_iron", 2), ("pierced_chunk_steel", 1)]),
                   ("blacksmith_anvil_untreated", [("pierced_block_steel", 1), ("pierced_ingot_steel", 2)])):
    B.add("catalog_metalworking", f"forge_{anvil}", n(anvil), ins, [(anvil, 1)], FURNACE, "metalworking", "Metalworking", 30.0)
# Or cast in a fired clay mould (kept); a new anvil is dressed (ground flat and oiled) before it is used.
for mould, anvil, q in (("clay_bench_anvil_mold", "bench_anvil_untreated", 6), ("clay_blacksmith_anvil_mold", "blacksmith_anvil_untreated", 8),
                        ("clay_block_anvil_mold", "block_anvil_untreated", 6)):
    B.add("catalog_metalworking", f"cast_{anvil}", f"Cast {n(anvil)}", [(mould, 1), ("iron_ingot", q)], [(anvil, 1), (mould, 1)], FURNACE, "metalworking",
          "Casting", 30.0)
for raw, anvil in (("bench_anvil_untreated", "bench_anvil"), ("blacksmith_anvil_untreated", "blacksmith_anvil"), ("block_anvil_untreated", "block_anvil")):
    B.add("catalog_metalworking", f"dress_{anvil}", f"Dress {n(anvil)}", [(raw, 1), ("oil_vegetable", 1)], [(anvil, 1)], BENCH, "metalworking",
          "Metalworking", 10.0, tools=("file|sharpen",))
B.add("catalog_metalworking", "mount_blacksmith_anvil", n("blacksmith_anvil_assembled"), [("blacksmith_anvil", 1), ("wood", 1)],
      [("blacksmith_anvil_assembled", 1)], BENCH, "metalworking", "Metalworking", 6.0, tools=("saw",))
B.add("catalog_metalworking", "cast_crude_bench_vise_parts", n("crude_bench_vise_parts"), [("clay_bench_vise_parts_mold_crude", 1), ("iron_scrap", 4)],
      [("crude_bench_vise_parts", 1), ("clay_bench_vise_parts_mold_crude", 1)], FURNACE, "metalworking", "Casting", 20.0)
B.add("catalog_metalworking", "assemble_crude_bench_vise", n("crude_bench_vise"), [("crude_bench_vise_parts", 1), ("planks", 1), ("screws", 4)],
      [("crude_bench_vise", 1)], BENCH, "metalworking", "Metalworking", 6.0, tools=("screw",))
B.add("catalog_metalworking", "carve_crude_tongs_wooden", n("crude_tongs_wooden"), [("planks", 1), ("twine", 1)], [("crude_tongs_wooden", 1)], BENCH,
      category="Tools", duration=4.0, tools=("carve|cut",))

# ------------------------------------------------------------------------------------------------- forging heads and blades
HEADS = [  # head, metal ingot qty
    ("ball_peen_hammer_head", 1), ("clawhammer_head", 1), ("club_hammer_head", 2), ("fire_axe_head", 2), ("garden_hoe_head", 1),
    ("hand_axe_head", 1), ("hand_scythe_blade", 1), ("hunting_knife_blade", 1), ("kitchen_knife_blade", 1), ("large_knife_blade", 1),
    ("machete_blade", 2), ("machete_blade_no_tang", 2), ("meat_cleaver_blade", 1), ("old_axe_head", 2), ("pick_axe_head", 2), ("rake_head", 1),
    ("scythe_blade", 2), ("sledgehammer_head", 3), ("smithing_hammer_head", 2), ("spade_head_forged", 2), ("spear_head", 1), ("spear_head_long", 2),
    ("wood_axe_head", 2), ("mace_head", 2), ("sword_blade", 3), ("sword_blade_no_tang", 3), ("short_sword_blade", 2), ("short_sword_blade_no_tang", 2),
    ("katana_blade", 3),
]
for head, q in HEADS:
    B.add("catalog_metalworking", f"forge_{head}", "Forge " + n(head).replace("Forged ", ""), [("steel_ingot", q)], [(head, 1)], BENCH, "metalworking", "Forging", 10.0, tools=FORGE)
CRUDE = [("crude_blade", 1), ("crude_sword_blade", 3), ("crude_sword_blade_short", 2), ("crude_sword_blade_no_tang", 3),
         ("crude_sword_blade_no_tang_short", 2), ("long_blade_crude", 2)]
for blade, q in CRUDE:
    B.add("catalog_metalworking", f"hammer_{blade}", f"Hammer out {n(blade)}", [("scrap_metal", q * 3)], [(blade, 1)], FIRE, category="Forging", duration=10.0,
          tools=("hammer", "stoke"))

# Handles from wood; heads and handles make tools.
B.add("catalog_tools", "carve_small_handle", n("small_handle"), [("planks", 1)], [("small_handle", 2)], BENCH, category="Tools", duration=3.0, tools=("carve|cut",))
B.add("catalog_tools", "carve_long_handle", n("long_handle"), [("planks", 2)], [("long_handle", 1)], BENCH, category="Tools", duration=4.0, tools=("saw",))
B.add("catalog_tools", "carve_katana_handle", n("katana_handle"), [("small_handle", 1), ("leather_strips", 2)], [("katana_handle", 1)], BENCH, category="Tools",
      duration=4.0, tools=("carve|cut",))
B.add("catalog_tools", "carve_fleshing_tool_bone", n("fleshing_tool_bone"), [("small_animal_bone", 2)], [("fleshing_tool_bone", 1)], BENCH, category="Tools",
      duration=4.0, tools=("carve|cut",))
B.add("catalog_tools", "carve_knapping_tool", n("knapping_tool"), [("small_animal_bone", 1)], [("knapping_tool", 1)], HAND, category="Tools", duration=3.0)
ASSEMBLE = [  # head, handle, extra, tool
    ("ball_peen_hammer_head", "small_handle", None, "ball_peen_hammer"), ("clawhammer_head", "small_handle", None, "hammer"),
    ("club_hammer_head", "small_handle", None, "club_hammer"), ("fire_axe_head", "long_handle", None, "axe"),
    ("garden_hoe_head", "long_handle", None, "garden_hoe"), ("hand_axe_head", "small_handle", None, "hand_axe_forged"),
    ("hand_scythe_blade", "small_handle", None, "hand_scythe"), ("hunting_knife_blade", "small_handle", "leather_strips", "hunting_knife"),
    ("kitchen_knife_blade", "small_handle", None, "kitchen_knife"), ("large_knife_blade", "small_handle", None, "large_knife"),
    ("machete_blade", "small_handle", "leather_strips", "machete"), ("machete_blade_no_tang", "small_handle", "duct_tape", "machete_crude"),
    ("meat_cleaver_blade", "small_handle", None, "meat_cleaver_forged"), ("old_axe_head", "long_handle", None, "axe"),
    ("pick_axe_head", "long_handle", None, "pick_axe_forged"), ("rake_head", "long_handle", None, "rake"), ("scythe_blade", "long_handle", None, "scythe"),
    ("sledgehammer_head", "long_handle", None, "sledgehammer"), ("smithing_hammer_head", "small_handle", None, "smithing_hammer"),
    ("spade_head_forged", "long_handle", None, "spade_forged"), ("spade_head", "long_handle", None, "shovel"), ("spear_head", "long_handle", None, "spear_crafted"),
    ("spear_head_long", "long_handle", None, "spear_long"), ("wood_axe_head", "long_handle", None, "wood_axe_forged"), ("mace_head", "small_handle", None, "mace"),
    ("sword_blade", "small_handle", "leather_strips", "sword"), ("sword_blade_no_tang", "katana_handle", "leather_strips", "sword"),
    ("short_sword_blade", "small_handle", "leather_strips", "short_sword"), ("short_sword_blade_no_tang", "small_handle", "duct_tape", "short_sword"),
    ("katana_blade", "katana_handle", None, "katana"), ("crude_sword_blade", "small_handle", "leather_strips", "crude_sword"),
    ("crude_sword_blade_short", "small_handle", "leather_strips", "crude_sword_short"), ("crude_sword_blade_no_tang", "small_handle", "duct_tape", "crude_sword"),
    ("crude_sword_blade_no_tang_short", "small_handle", "duct_tape", "crude_sword_short"), ("crude_blade", "small_handle", "duct_tape", "crude_knife"),
    ("long_blade_crude", "small_handle", "leather_strips", "long_knife_crude"), ("hatchet_head_bone", "small_handle", "twine", "hatchet_bone"),
    ("stone_axe_head", "small_handle", "twine", "axe_stone"), ("stone_maul_head", "long_handle", "twine", "stone_maul"),
    ("stone_mace_head", "small_handle", "twine", "mace_stone"), ("stone_blade", "small_handle", "twine", "stone_knife_long"),
    ("stone_blade_long", "long_handle", "twine", "spear_stone_long"), ("circular_sawblade", "planks", None, "plank_sawblade"),
    ("small_sawblade", "small_handle", None, "small_saw"), ("hacksaw_blade", "small_handle", None, "saw"),
]
FORGED_HEADS = {h for h, _ in HEADS}
for head, handle, extra, tool in ASSEMBLE:
    ins = [(head, 1), (handle, 1)] + ([(extra, 1)] if extra else [])
    # A head from the forge makes the tool's forged variant where the catalogue has one.
    made = f"{tool}_forged" if head in FORGED_HEADS and not tool.endswith("_forged") and f"{tool}_forged" in NAMES else tool
    B.add("catalog_tools", f"assemble_{tool}_{head}", f"Assemble {n(made)}", ins, [(made, 1)], BENCH, category="Tools", duration=5.0)

# Stone: split, knap and shape.
STONE_TOOLS = {"sharpened_stone": ("knap|hammer",), "stone_blade": ("knap|hammer",), "stone_blade_long": ("knap|hammer",), "stone_axe_head": ("knap|hammer",),
               "stone_block": ("carve",), "stone_maul_head": ("carve",), "stone_mace_head": ("carve",), "stone_wheel": ("carve",), "stone_wheel_small": ("carve",)}
STONE = [("flat_stone", [("large_stone", 1)], 2, HAND), ("stone_block", [("large_stone", 2)], 1, BENCH), ("sharpened_stone", [("flat_stone", 1)], 1, HAND),
         ("stone_blade", [("sharpened_stone", 1)], 1, HAND), ("stone_blade_long", [("flat_stone", 2)], 1, HAND), ("stone_axe_head", [("sharpened_stone", 1), ("stone", 1)], 1, HAND),
         ("stone_maul_head", [("stone_block", 1)], 1, BENCH), ("stone_mace_head", [("large_stone", 1)], 1, BENCH),
         ("stone_wheel", [("stone_block", 2)], 1, BENCH), ("stone_wheel_small", [("stone_block", 1)], 1, BENCH), ("crude_whetstone", [("flat_stone", 1)], 1, HAND)]
for out, ins, q, st in STONE:
    B.add("catalog_stone", f"stone_{out}", n(out), ins, [(out, q)], st, category="Stonework", duration=4.0, tools=STONE_TOOLS.get(out, ()))

# ------------------------------------------------------------------------------------------------- building mixes
B.add("catalog_construction", "mix_plaster_powder", n("plaster_powder"), [("quicklime", 1), ("stone", 1)], [("plaster_powder", 2)], BENCH, category="Construction", duration=4.0)
B.add("catalog_construction", "mix_concrete_powder", n("concrete_powder"), [("quicklime", 1), ("gravelbag", 1)], [("concrete_powder", 3)], BENCH, category="Construction", duration=4.0)
B.add("catalog_construction", "mix_wallpaper_paste", n("wallpaper_paste_powder"), [("plaster_powder", 1), ("glue", 1)], [("wallpaper_paste_powder", 2)], BENCH, category="Construction", duration=3.0)
for paste, bucket in (("concrete_powder", "bucket_concrete"), ("plaster_powder", "bucket_plaster"), ("wallpaper_paste_powder", "bucket_wallpaper_paste")):
    B.add("catalog_construction", f"fill_{bucket}", n(bucket), [("bucket", 1), (paste, 2), ("water_bottle", 1)], [(bucket, 1), ("empty_bottle", 1)], BENCH,
          category="Construction", duration=4.0)
# A concrete mixer with power mixes three buckets at once, in half the time the workbench takes for one each.
B.add("catalog_construction", "mix_concrete_batch", "Three Buckets of Concrete", [("bucket", 3), ("concrete_powder", 6), ("water_bottle", 3)],
      [("bucket_concrete", 3), ("empty_bottle", 3)], "concrete_mixer", category="Construction", duration=6.0)
B.add("catalog_construction", "fill_sandbag", n("sandbag"), [("empty_sandbag", 1), ("dirtbag", 1)], [("sandbag", 1)], HAND, category="Construction", duration=3.0)
B.add("catalog_construction", "fill_gravelbag", n("gravelbag"), [("empty_sandbag", 1), ("stone", 4)], [("gravelbag", 1)], HAND, category="Construction", duration=3.0)
B.add("catalog_construction", "fill_dirtbag", n("dirtbag"), [("garbagebag", 1), ("splinters", 2)], [("dirtbag", 1)], HAND, category="Construction", duration=3.0)
B.add("catalog_construction", "boil_glue", n("glue"), [("animal_sinew", 2), ("water_bottle", 1)], [("glue", 1), ("empty_bottle", 1)], FIRE, category="Construction", duration=10.0)
B.add("catalog_construction", "mix_woodglue", n("woodglue"), [("glue", 1), ("splinters", 1)], [("woodglue", 2)], BENCH, category="Construction", duration=3.0)
B.add("catalog_construction", "mix_epoxy", n("epoxy"), [("glue", 1), ("woodglue", 1)], [("epoxy", 1)], BENCH, category="Construction", duration=3.0)
B.add("catalog_construction", "split_splinters", n("splinters"), [("wood", 1)], [("splinters", 6)], HAND, category="Construction", duration=2.0)
B.add("catalog_construction", "stack_logs", n("log_stacks"), [("wood", 6), ("rope", 1)], [("log_stacks", 1)], HAND, category="Construction", duration=4.0)
B.add("catalog_construction", "glass_in_crucible", n("ceramic_crucible_with_glass"), [("ceramic_crucible", 1), ("empty_bottle", 3)], [("ceramic_crucible_with_glass", 1)],
      FURNACE, category="Glass", duration=20.0)
# Batch 32: broken glass melts down in a crucible like bottles; a salvaged window taken apart at the workbench gives its
# glass, the quick way to glaze a window wall, and its frame.
B.add("catalog_construction", "glass_from_shards", "Crucible of Glass from Broken Glass", [("ceramic_crucible", 1), ("broken_glass", 6)],
      [("ceramic_crucible_with_glass", 1)], FURNACE, category="Glass", duration=20.0)
for _win, _glass, _frame in (("sash_window", 1, [("planks", 2), ("nails", 4)]), ("bathroom_window", 1, [("planks", 1)]),
                             ("aluminium_window", 1, [("scrap_metal", 2)]), ("sliding_window", 2, [("scrap_metal", 3)])):
    B.add("catalog_construction", f"take_apart_{_win}", f"Take Apart {'an' if n(_win)[0] in 'AEIOU' else 'a'} {n(_win)}", [(_win, 1)], [("glass_panel", _glass)] + _frame, BENCH,
          category="Glass", duration=6.0, tools=("screw",))
B.add("catalog_construction", "blow_glass_panel", n("glass_panel"), [("ceramic_crucible_with_glass", 1), ("glass_blowing_pipe", 1)],
      [("glass_panel", 1), ("ceramic_crucible", 1), ("glass_blowing_pipe", 1)], BENCH, category="Glass", duration=10.0)
B.add("catalog_construction", "blow_lantern_glass", n("lantern_glass"), [("ceramic_crucible_with_glass", 1), ("glass_blowing_pipe", 1)],
      [("lantern_glass", 2), ("ceramic_crucible", 1), ("glass_blowing_pipe", 1)], BENCH, category="Glass", duration=10.0)
B.add("catalog_construction", "crucible_iron", n("ceramic_crucible_iron"), [("ceramic_crucible", 1), ("iron_scrap", 4)], [("ceramic_crucible_iron", 1)], FURNACE, "metalworking", "Casting", 20.0)
B.add("catalog_construction", "crucible_steel", n("ceramic_crucible_steel"), [("ceramic_crucible", 1), ("steel_scrap", 4)], [("ceramic_crucible_steel", 1)], FURNACE, "metalworking", "Casting", 20.0)
B.add("catalog_construction", "crucible_small_iron", n("ceramic_crucible_small_iron"), [("ceramic_crucible_small", 1), ("iron_scrap", 2)], [("ceramic_crucible_small_iron", 1)], FURNACE, "metalworking", "Casting", 16.0)
B.add("catalog_construction", "crucible_small_steel", n("ceramic_crucible_small_steel"), [("ceramic_crucible_small", 1), ("steel_scrap", 2)], [("ceramic_crucible_small_steel", 1)], FURNACE, "metalworking", "Casting", 16.0)
for cru, ingot, q, empty in (("ceramic_crucible_iron", "iron_ingot", 2, "ceramic_crucible"), ("ceramic_crucible_steel", "steel_ingot", 2, "ceramic_crucible"),
                             ("ceramic_crucible_small_iron", "iron_ingot", 1, "ceramic_crucible_small"), ("ceramic_crucible_small_steel", "steel_ingot", 1, "ceramic_crucible_small")):
    B.add("catalog_construction", f"pour_{cru}", f"Pour {n(cru)}", [(cru, 1), ("clay_ingot_mold", 1)], [(ingot, q), (empty, 1), ("clay_ingot_mold", 1)], BENCH,
          "metalworking", "Casting", 4.0)
B.add("catalog_construction", "cast_ceramic_ingot", n("ceramic_ingot_cast_unfired"), [("clay", 2)], [("ceramic_ingot_cast_unfired", 1)], BENCH, category="Ceramics", duration=4.0)
B.add("catalog_construction", "pack_frame", n("pack_frame"), [("small_bar", 2), ("leather_strips", 2)], [("pack_frame", 1)], BENCH, "metalworking", "Tools", 6.0)
B.add("catalog_construction", "pack_frame_large", n("pack_frame_large"), [("pack_frame", 1), ("small_bar", 2), ("leather_strips", 2)], [("pack_frame_large", 1)], BENCH, "metalworking", "Tools", 6.0)
for frame, bag in (("pack_frame", "bag_hiking_bag"), ("pack_frame_large", "bag_hiking_bag_big")):
    B.add("catalog_construction", f"frame_{bag}", n(bag), [(frame, 1), ("cloth", 6), ("thread", 1)], [(bag, 1)], BENCH, category="Tailoring", duration=10.0,
          tools=("sew",))

# ------------------------------------------------------------------------------------------------- butchering
SKULL = {  # head prefix → skull
    "bull_head": "bull_skull", "calf_head": "calf_skull", "cow_head": "cow_skull", "pig_boar_head": "pig_skull", "pig_sow_head": "pig_skull",
    "pig_piglet_head": "piglet_skull", "sheep_ewe_head": "sheep_skull", "sheep_ram_head": "ram_skull", "sheep_lamb_head": "lamb_skull",
    "deer_buck_head": "deer_stag_skull", "deer_doe_head": "deer_doe_skull", "deer_fawn_head": "deer_fawn_skull",
    "chicken_hen_head": "chicken_hen_skull", "chicken_rooster_head": "chicken_rooster_skull", "chicken_chick_head": "chicken_chick_skull",
    "turkey_gobbler_head": "turkey_skull", "turkey_hen_head": "turkey_skull", "turkey_poult_head": "turkey_poult_skull",
    "rabbit_kitten_head": "rabbit_kitten_skull", "rabbit_head": "rabbit_skull", "raccoon_kit_head": "raccoon_skull",
    "raccoon_boar_head": "raccoon_skull", "raccoon_sow_head": "raccoon_skull",
}
LARGE = ("bull", "cow", "calf", "pig_boar", "pig_sow", "sheep_ewe", "sheep_ram", "deer_buck", "deer_doe")
for i in sorted(NAMES):
    for pre, skull in sorted(SKULL.items(), key=lambda kv: -len(kv[0])):
        if i.startswith(pre):
            big = i.startswith(LARGE)
            outs = [(skull, 1), ("animal_brain" if big else "animal_brain_small", 1)]
            outs.append(("steak", 1) if big else ("smallanimalmeat", 1))
            if i.startswith(("bull", "cow", "calf", "sheep", "deer")):
                outs.append(("herbivore_teeth", 2))
            if i.startswith("pig_boar"):
                outs.append(("pig_tusk", 2))
            B.add("catalog_butchering", f"butcher_{i}", f"Butcher {n(i)}", [(i, 1)], outs, BENCH, category="Butchering", duration=8.0, tools=("cut",))
            break
for i in sorted(NAMES):
    if (i.endswith("_skull") and not i.startswith("mounted_")) or i in ("hominid_skull", "hominid_skull_partial"):
        q = 4 if i.startswith(("bull", "cow", "calf", "pig", "sheep", "ram", "lamb", "deer", "hominid")) else 1
        B.add("catalog_butchering", f"crush_{i}", f"Break up {n(i)}", [(i, 1)], [("small_animal_bone", q)], BENCH, category="Butchering", duration=4.0,
              tools=("hammer",))
BONE = [("sharp_fragment_bone", [("small_animal_bone", 1)], 2), ("bone_bead_large", [("small_animal_bone", 1)], 4), ("needle_bone", [("sharp_fragment_bone", 1)], 2),
        ("fishing_hook_bone", [("sharp_fragment_bone", 1)], 2), ("awl_bone", [("sharp_fragment_bone", 1)], 1), ("hatchet_head_bone", [("small_animal_bone", 3)], 1),
        ("necklace_teeth", [("herbivore_teeth", 6), ("twine", 1)], 1), ("necklace_boar_tusk", [("pig_tusk", 1), ("twine", 1)], 1),
        ("necklace_choker_bone", [("bone_bead_large", 6), ("twine", 1)], 1), ("thread_sinew", [("animal_sinew", 1)], 3),
        ("pillow_crafted", [("chicken_feather", 12), ("cloth", 2)], 1), ("pillow", [("turkey_feather", 8), ("cloth", 2)], 1)]
BONE_TOOLS = {"bone_bead_large": ("drill",), "needle_bone": ("carve|cut",), "fishing_hook_bone": ("carve|cut",), "awl_bone": ("carve|cut",),
              "hatchet_head_bone": ("carve|cut",), "necklace_teeth": ("drill|punch",), "necklace_boar_tusk": ("drill|punch",), "pillow_crafted": ("sew",),
              "pillow": ("sew",)}
for out, ins, q in BONE:
    B.add("catalog_butchering", f"craft_{out}", n(out), ins, [(out, q)], HAND, category="Bone and feather", duration=4.0, tools=BONE_TOOLS.get(out, ()))
B.add("catalog_butchering", "render_brain_glue", n("glue"), [("brain", 1), ("water_bottle", 1)], [("glue", 2), ("empty_bottle", 1)], FIRE, category="Butchering", duration=10.0)
for brain in ("animal_brain", "animal_brain_small"):
    B.add("catalog_butchering", f"tan_with_{brain}", n("leather_crude"), [("deer_hide", 1), (brain, 1)], [("leather_crude", 2)], BENCH, category="Tanning", duration=12.0,
          tools=("scrape",))

# ------------------------------------------------------------------------------------------------- tanning and leather
B.add("catalog_leather", "tan_cow_hide", n("leather_crude_large"), [("cow_hide", 1), ("quicklime", 1)], [("leather_crude_large", 1)], BENCH, category="Tanning", duration=12.0,
      tools=("scrape",))
B.add("catalog_leather", "tan_dapple_deer_hide", n("leather_crude"), [("dapple_deer_hide", 1), ("quicklime", 1)], [("leather_crude", 1)], BENCH, category="Tanning", duration=12.0,
      tools=("scrape",))
for i, q in (("leather_crude_large", 12), ("leather_crude", 8), ("leather_crude_small", 4)):
    B.add("catalog_leather", f"strip_{i}", f"Cut {n(i)} into strips", [(i, 1)], [("leather_strips", q)], HAND, category="Leather", duration=3.0, tools=("cut",))
for i in sorted(NAMES):
    if re.search(r"_leather(_fur)?(_small)?$", i) and not i.startswith(("leather_", "jacket", "vest", "trousers", "gloves", "shoes")):
        small = i.endswith("_small") or i.startswith(("calf", "fawn", "lamb", "piglet", "rabbit", "raccoon"))
        q = 4 if small else 8
        outs = [("leather_strips", q)] + ([("fur_tuft", 2 if small else 4)] if "_fur" in i else [])
        B.add("catalog_leather", f"strip_{i}", f"Cut {n(i)} into strips", [(i, 1)], outs, HAND, category="Leather", duration=3.0, tools=("cut",))
        if not small and not i.endswith("_small"):
            smaller = (i + "_small") if "_fur" in i else None
            if smaller and has(smaller):
                B.add("catalog_leather", f"halve_{i}", f"Cut {n(i)} in half", [(i, 1)], [(smaller, 2)], HAND, category="Leather", duration=2.0, tools=("cut",))
B.add("catalog_leather", "stuff_fur_tuft", n("pillow"), [("fur_tuft", 10), ("cloth", 2)], [("pillow", 1)], HAND, category="Leather", duration=4.0, tools=("sew",))
B.add("catalog_leather", "bundle_leather_strips", n("leather_strips_bundle"), [("leather_strips", 10), ("twine", 1)], [("leather_strips_bundle", 1)], HAND,
      category="Leather", duration=2.0)

# ------------------------------------------------------------------------------------------------- textiles
TEXTILE = [
    ("cloth", [("fabric_roll_cotton", 1)], 12, HAND), ("denim_strips", [("fabric_roll_denim", 1)], 12, HAND), ("denim_strips", [("fabric_roll_dark_denim", 1)], 12, HAND),
    ("cloth", [("sheet", 1)], 4, HAND), ("cloth", [("cheese_cloth", 2)], 1, HAND), ("cloth", [("burlap_piece", 2)], 1, HAND),
    ("sheet_rope", [("sheet", 2)], 1, HAND), ("rope", [("sheet_rope", 3)], 1, HAND), ("rope", [("twine", 4)], 1, HAND), ("twine", [("string", 3)], 1, HAND),
    ("yarn", [("wool", 2)], 1, HAND), ("thread", [("yarn", 1)], 2, HAND), ("thread", [("dental_floss", 1)], 1, HAND), ("thread", [("flax_heckled", 1)], 3, HAND),
    ("flax_tow", [("flax_scutched", 1)], 1, HAND), ("flax_heckled", [("flax_scutched", 1)], 1, HAND), ("flax_scutched", [("flax_rippled", 1)], 1, HAND),
    ("flax_rippled", [("flax", 2)], 1, HAND), ("twine", [("flax_tow", 2)], 1, HAND), ("hemp", [("hemp_bundle", 1)], 2, HAND),
    ("hemp_scutched", [("hemp", 1)], 1, HAND), ("twine", [("hemp_scutched", 1)], 2, HAND), ("string", [("thread", 3)], 1, HAND),
    ("burlap_piece", [("twine", 4)], 1, BENCH), ("denim_strips_bundle", [("denim_strips", 10), ("thread", 1)], 1, HAND),
    ("ripped_sheets_bundle", [("cloth", 6), ("thread", 1)], 1, HAND), ("ripped_sheets_sterilized_bundle", [("ripped_sheets_bundle", 1), ("water_bottle", 1)], 1, FIRE),
    ("tarp", [("tarp_piece", 4), ("thread_aramid", 1)], 1, BENCH), ("tarp_piece", [("tarp", 1)], 4, HAND), ("dogbane", [("twigs", 2)], 1, HAND),
    ("twine", [("dogbane", 2)], 1, HAND), ("thread_aramid", [("fiberglass_tape", 1)], 2, BENCH), ("cloth", [("dryer_lint", 6)], 1, HAND),
    ("dry_firestarter_block", [("dryer_lint", 2), ("twigs", 2)], 1, HAND), ("dry_firestarter_block", [("magnesium_shavings", 2), ("splinters", 2)], 1, HAND),
    ("dry_firestarter_block", [("twigs_bundle", 1)], 2, HAND),
]
TEXTILE_MADE = collections.Counter(out for out, _, _, _ in TEXTILE)
SEWN = {"denim_strips_bundle", "ripped_sheets_bundle", "tarp"}
for k, (out, ins, q, st) in enumerate(TEXTILE):
    # "from ..." only tells apart several ways to make the same thing.
    name = f"{n(out)} from {n(ins[0][0])}" if TEXTILE_MADE[out] > 1 else n(out)
    B.add("catalog_textiles", f"make_{out}_from_{ins[0][0]}", name, ins, [(out, q)], st, category="Textiles", duration=3.0, tools=("sew",) if out in SEWN else ())

# Crafted clothing: burlap, cotton and denim garments sewn at the bench.
FABRIC = {"burlap": ("burlap_piece", 1), "cotton": ("cloth", 2), "denim": ("denim_strips", 2)}
SIZE = {"shirt": 3, "shirt_no_sleeves": 2, "trousers": 4, "long_johns": 4, "long_johns_bottoms": 3, "skirt": 2, "skirt_long": 3, "dress": 4,
        "dress_long": 5, "hat_head_sack": 1, "hat_shemagh": 2, "hat_shemagh_face": 2, "gloves_wrap": 1, "shoes_wrap": 1, "bag_satchel_cloth": 3,
        "toy_bear_crafted": 2, "gorget": 1, "briefs": 1, "bandeau": 1}
for i in sorted(NAMES):
    m = re.match(r"^(.*?)_(?:light_)?(?:long_)?(?:crafted_)?(burlap|cotton|denim)$", i)
    if not m:
        continue
    base = m.group(1).replace("_crafted", "").replace("_light", "")
    if base not in SIZE and not any(i.startswith(k) for k in SIZE):
        continue
    size = SIZE.get(base, 2) + (1 if "_long_" in i else 0)
    mat, per = FABRIC[m.group(2)]
    B.add("catalog_tailoring", f"sew_{i}", f"Sew {n(i)}", [(mat, size * per), ("thread", 1)], [(i, 1)], BENCH, category="Tailoring", duration=10.0,
          tools=("sew", "measure|cut"))
for i in sorted(NAMES):
    if i.endswith(("_hide", "_leather")) and i.startswith(("jacket", "vest", "trousers", "skirt", "hat", "hoodie", "bandeau", "briefs", "underpants", "bra", "dress",
                                                          "apron", "long_coat", "shoes", "gloves", "wallet", "holster", "bag")):
        big = i.startswith(("jacket", "long_coat", "trousers", "hoodie", "dress", "bag"))
        hide = "leather_crude_large" if big else "leather_crude"
        B.add("catalog_tailoring", f"sew_{i}", f"Sew {n(i)}", [(hide, 1), ("thread_sinew", 2)], [(i, 1)], BENCH, category="Tailoring", duration=12.0,
              tools=("sew", "punch"))

# ------------------------------------------------------------------------------------------------- household and repair goods
HOUSE = [
    ("soap", [("quicklime", 1), ("oil_vegetable", 1)], 2, FIRE), ("duct_tape", [("cloth", 1), ("glue", 1)], 1, BENCH),
    ("scotchtape", [("glue", 1), ("sheet_paper", 1)], 2, BENCH), ("fishing_line", [("thread", 2)], 1, HAND), ("premium_fishing_line", [("thread_aramid", 1)], 1, HAND),
    ("sponge", [("cloth", 1)], 1, HAND), ("toilet_paper", [("sheet_paper", 2)], 1, HAND), ("tissue", [("toilet_paper", 1)], 4, HAND),
    ("staples", [("wire", 1)], 1, BENCH), ("paperclip", [("wire", 1)], 10, BENCH), ("straight_razor", [("small_bar", 1), ("small_handle", 1)], 1, BENCH),
    ("magnifying_glass", [("lantern_glass", 1), ("small_handle", 1)], 1, BENCH), ("flask", [("small_sheet_metal", 2)], 1, BENCH),
    ("goblet_wood", [("planks", 1)], 1, BENCH), ("cutting_board_wooden", [("planks", 1)], 1, BENCH), ("rolling_pin", [("planks", 1)], 1, BENCH),
    ("wooden_spoon", [("splinters", 2)], 1, HAND), ("wooden_fork", [("splinters", 2)], 1, HAND), ("chopsticks", [("splinters", 1)], 2, HAND),
    ("skewers_wooden", [("splinters", 1)], 6, HAND), ("spoon_forged", [("small_sheet_metal", 1)], 2, BENCH), ("fork_forged", [("small_sheet_metal", 1)], 2, BENCH),
    ("spoon_bone", [("small_animal_bone", 1)], 1, HAND), ("fork_bone", [("small_animal_bone", 1)], 1, HAND), ("ladle", [("small_sheet_metal", 1), ("small_handle", 1)], 1, BENCH),
    ("spatula", [("small_sheet_metal", 1), ("small_handle", 1)], 1, BENCH), ("whisk", [("wire", 2)], 1, BENCH), ("strainer", [("wire", 2), ("small_sheet_metal", 1)], 1, BENCH),
    ("saucepan", [("sheet_metal", 1), ("small_handle", 1)], 1, BENCH), ("kitchen_tongs", [("small_sheet_metal", 1)], 1, BENCH),
    ("carving_fork", [("small_bar", 1), ("small_handle", 1)], 1, BENCH), ("ice_pick", [("small_bar", 1), ("small_handle", 1)], 1, BENCH),
    ("corkscrew", [("wire", 1), ("small_handle", 1)], 1, BENCH), ("grill_brush", [("wire", 2), ("small_handle", 1)], 1, BENCH),
    ("basting_brush", [("fur_tuft", 2), ("small_handle", 1)], 1, BENCH), ("cheese_grater", [("small_sheet_metal", 1)], 1, BENCH),
    ("pizza_cutter", [("small_sheet_metal", 1), ("small_handle", 1)], 1, BENCH), ("plate", [("clay_plate", 1)], 1, HAND),
    ("toilet_brush", [("fur_tuft", 3), ("small_handle", 1)], 1, BENCH), ("comb", [("small_animal_bone", 1)], 1, HAND),
    ("toothbrush", [("fur_tuft", 1), ("splinters", 1)], 1, HAND), ("cork", [("splinters", 1)], 2, HAND), ("tsquare", [("planks", 1), ("small_sheet_metal", 1)], 1, BENCH),
    ("clipboard", [("planks", 1), ("wire", 1)], 1, BENCH), ("frame", [("planks", 1), ("lantern_glass", 1)], 1, BENCH),
    ("hobby_horse", [("long_handle", 1), ("cloth", 2), ("button", 2)], 1, BENCH), ("toy_car", [("planks", 1), ("button", 4)], 1, BENCH),
    ("cube", [("planks", 1)], 2, BENCH), ("dice_wood", [("splinters", 1)], 2, HAND), ("dice_bone", [("small_animal_bone", 1)], 2, HAND),
    ("game_piece", [("splinters", 1)], 4, HAND), ("chess", [("planks", 1), ("game_piece", 8)], 1, BENCH), ("checker_board", [("planks", 1), ("game_piece", 8)], 1, BENCH),
    ("backgammon_board", [("planks", 1), ("game_piece", 8)], 1, BENCH), ("yoyo", [("splinters", 2), ("string", 1)], 1, HAND),
    ("christmas_wreath", [("twigs", 6), ("twine", 1)], 1, HAND), ("christmas_hanging", [("sheet_paper", 2), ("string", 1)], 1, HAND),
    ("pierced_wood", [("planks", 1)], 2, BENCH), ("plastic_tray", [("cutting_board_plastic", 1)], 1, BENCH),
]
WHITTLED = ("goblet_wood", "rolling_pin", "dice_wood", "dice_bone", "spoon_bone", "fork_bone", "game_piece", "comb", "wooden_spoon", "wooden_fork")
SAWN = ("cutting_board_wooden", "clipboard", "toy_car", "cube", "chess", "checker_board", "backgammon_board", "hobby_horse", "plastic_tray")
HOUSE_TOOLS = dict([(o, ("carve|cut",)) for o in WHITTLED] + [(o, ("saw",)) for o in SAWN] + [
    ("tsquare", ("saw", "measure")), ("frame", ("saw", "measure")), ("pierced_wood", ("drill",)), ("straight_razor", ("sharpen|file",)),
    ("whisk", ("grip",)), ("strainer", ("grip",)), ("corkscrew", ("grip",)), ("staples", ("grip|snip",)), ("paperclip", ("grip",)),
    ("kitchen_tongs", ("snip|saw",)), ("cheese_grater", ("punch",)), ("spoon_forged", FORGE), ("fork_forged", FORGE),
    ("saucepan", ("hammer",)), ("flask", ("hammer",)), ("ladle", ("hammer",)), ("magnifying_glass", ("grip",))])
for out, ins, q, st in HOUSE:
    B.add("catalog_household", f"craft_{out}", n(out), ins, [(out, q)], st, category="Household", duration=4.0, tools=HOUSE_TOOLS.get(out, ()))
# Zip ties bind a bundle as well as twine does.
B.add("catalog_household", "tie_twigs_bundle", n("twigs_bundle") + " (zip ties)", [("twigs", 8), ("zipties", 1)], [("twigs_bundle", 1)], HAND, category="Household", duration=1.0)
B.add("catalog_household", "tie_firewood_bundle", n("firewood_bundle") + " (zip ties)", [("wood", 4), ("zipties", 1)], [("firewood_bundle", 1)], HAND,
      category="Household", duration=1.0)
# Tobacco: leaves from the field cut and cured into loose tobacco, rolled into cigarettes with papers.
B.add("catalog_household", "cure_tobacco", "Cut and cure tobacco", [("tobacco", 2)], [("tobacco_loose", 1)], HAND, category="Household", duration=6.0, tools=("cut",))
B.add("catalog_household", "roll_cigarettes", "Roll cigarettes", [("tobacco_loose", 1), ("cigarette_rolling_papers", 1)], [("cigarette_rolled", 5)], HAND,
      category="Household", duration=6.0)
# Salvage parts from things that are only parts: what they break into is what makes them.
for gem in ("amethyst", "diamond", "emerald", "ruby", "sapphire", "crystal", "crystal_large"):
    B.add("catalog_household", f"set_ring_{gem}", f"Set {n(gem)} in a ring", [(gem, 1), ("gold_sheet", 1)], [("ring_finger_diamond" if gem == "diamond" else "ring_finger_ruby" if gem == "ruby" else "ring_finger", 1)], BENCH, category="Jewellery", duration=8.0,
          tools=("inspect", "grip"))
for coin, metal in (("gold_coin", "gold_scrap"), ("silver_coin", "silver_scrap")):
    B.add("catalog_household", f"melt_{coin}", f"Melt {n(coin)}", [(coin, 4)], [(metal, 1)], FURNACE, category="Jewellery", duration=8.0)


# ------------------------------------------------------------------------------------------------- the kitchen
# Cooking at a campfire with the kitchen's tools, named by action: boil, fry, bake, stir, turn, grate, roll, strain, slice,
# skewer, baste. A dish cooked in a pot, pan or bucket keeps the vessel until it is eaten or served into bowls.
K = "catalog_kitchen"


# ------------------------------------------------------------------------------------------------- the outdoors
O = "catalog_outdoors"


def catches():
    """Whole fish a cast brings in (tagged "catch"), with their weights, from the generated catalogue."""
    out = {}
    for path in sorted(glob.glob(os.path.join(CONTENT, "Items", "catalog_*.json"))):
        data = json.load(open(path, encoding="utf-8"))
        for it in data["items"] if isinstance(data, dict) else data:
            if "catch" in (it.get("tags") or []):
                out[it["id"]] = it.get("weight", 0.5)
    return out


# A caught fish is cleaned with a knife into fillets (about two per kilo) and guts for bait; guts make chum.
for fish, kg in sorted(catches().items()):
    if fish in ("bait_fish", "crayfish") or kg < 0.1:
        continue
    B.add(O, f"clean_{fish}", f"Clean {n(fish)}", [(fish, 1)], [("fish_fillet", max(1, round(kg * 2))), ("fish_guts", 1)], HAND,
          category="Fishing", duration=4.0, tools=("cut",))
B.add(O, "make_chum", n("chum"), [("fish_guts", 2)], [("chum", 4)], HAND, category="Fishing", duration=3.0, tools=("cut",))
# Rods and nets: made, and mended with new line or twine.
B.add(O, "craft_crafted_fishing_rod", n("crafted_fishing_rod"), [("long_stick", 1), ("fishing_line", 1)], [("crafted_fishing_rod", 1)], HAND,
      category="Fishing", duration=6.0, tools=("carve|cut",))
B.add(O, "mend_fishing_rod", "Mend a fishing rod", [("fishing_rod_break", 1), ("fishing_line", 1)], [("fishing_rod", 1)], HAND, category="Fishing",
      duration=5.0, tools=("cut",))
B.add(O, "mend_fishing_rod_premium", "Mend a fishing rod (premium line)", [("fishing_rod_break", 1), ("premium_fishing_line", 1)], [("fishing_rod", 1)],
      HAND, category="Fishing", duration=5.0, tools=("cut",))
B.add(O, "make_fishing_net", n("fishing_net"), [("twine", 6)], [("fishing_net", 1)], HAND, category="Fishing", duration=20.0, tools=("cut",))
B.add(O, "mend_fishing_net", "Mend a fishing net", [("broken_fishing_net", 1), ("twine", 2)], [("fishing_net", 1)], HAND, category="Fishing",
      duration=8.0, tools=("cut",))
# Traps and camping gear.
B.add(O, "craft_trap_snare", n("trap_snare"), [("wire", 1), ("wooden_stick", 2)], [("trap_snare", 1)], HAND, category="Trapping", duration=5.0)
B.add(O, "craft_trap_stick", n("trap_stick"), [("wooden_stick", 3), ("twine", 1)], [("trap_stick", 1)], HAND, category="Trapping", duration=5.0,
      tools=("carve|cut",))
B.add(O, "craft_trap_box", n("trap_box"), [("planks", 4), ("nails", 4)], [("trap_box", 1)], BENCH, category="Trapping", duration=10.0, tools=("saw",))
B.add(O, "craft_trap_crate", n("trap_crate"), [("planks", 3), ("nails", 2), ("wire", 1)], [("trap_crate", 1)], BENCH, category="Trapping",
      duration=10.0, tools=("saw",))
B.add(O, "craft_trap_cage", n("trap_cage"), [("wire", 4)], [("trap_cage", 1)], BENCH, category="Trapping", duration=12.0, tools=("snip",))
B.add(O, "craft_improvised_tent_kit", n("improvised_tent_kit"), [("tarp", 1), ("long_stick", 2), ("twine", 1)], [("improvised_tent_kit", 1)], HAND,
      category="Camping", duration=8.0)


def cook(rid, name, inputs, outputs, tools=(), station=FIRE, duration=12.0, category="Cooking"):
    B.add(K, rid, name, inputs, outputs, station, category=category, duration=duration, tools=tools)


# Pasta and rice: water and the dry food go into the pot by hand, then it simmers at the fire.
for vessel, pasta_water, rice_water, pasta, rice in (
        ("pot", "water_pot_pasta", "water_pot_rice", "pasta_pot", "rice_pot"),
        ("pot_forged", "water_pot_pasta_forged", "water_pot_rice_forged", "pasta_pot_forged", "rice_pot_forged"),
        ("saucepan", "water_saucepan_pasta", "water_saucepan_rice", "pasta_pan", "rice_pan")):
    cook(f"fill_{pasta_water}", n(pasta_water), [(vessel, 1), ("water_bottle", 1), ("macaroni", 1)], [(pasta_water, 1), ("empty_bottle", 1)],
         station=HAND, duration=2.0, category="Kitchen prep")
    cook(f"fill_{rice_water}", n(rice_water), [(vessel, 1), ("water_bottle", 1), ("rice", 1)], [(rice_water, 1), ("empty_bottle", 1)],
         station=HAND, duration=2.0, category="Kitchen prep")
    cook(f"cook_{pasta}", n(pasta), [(pasta_water, 1)], [(pasta, 1)], ("stir",), duration=15.0)
    cook(f"cook_{rice}", n(rice), [(rice_water, 1)], [(rice, 1)], ("stir",), duration=15.0)

# Stews: meat, potato and carrots simmered in water; soups from vegetables. A bucket holds a double batch.
for meat in ("beef", "venison", "rabbitmeat", "chicken"):
    for vessel, stew in (("pot", "pot_of_stew"), ("pot_forged", "pot_stew_forged")):
        cook(f"stew_{meat}_{vessel}", n(stew), [(vessel, 1), ("water_bottle", 1), (meat, 1), ("potato", 1), ("carrots", 1)],
             [(stew, 1), ("empty_bottle", 1)], ("stir",), duration=20.0)
for meat in ("beef", "venison"):
    cook(f"stew_{meat}_bucket", n("bucket_of_stew"), [("bucket", 1), ("water_bottle", 2), (meat, 2), ("potato", 2), ("carrots", 2)],
         [("bucket_of_stew", 1), ("empty_bottle", 2)], ("stir",), duration=30.0)
SOUPS = {"vegetable": [("cabbage", 1), ("carrots", 1), ("onion", 1)], "tomato": [("tomato", 2), ("onion", 1)],
         "mushroom": [("mushroom", 2), ("onion", 1)], "leek": [("potato", 1), ("leek", 1), ("onion", 1)]}
for kind, veg in SOUPS.items():
    for vessel, soup in (("pot", "pot_of_soup"), ("pot_forged", "pot_soup_forged")):
        cook(f"soup_{kind}_{vessel}", n(soup), [(vessel, 1), ("water_bottle", 1)] + veg, [(soup, 1), ("empty_bottle", 1)], ("stir",), duration=18.0)
cook("soup_vegetable_bucket", n("bucket_of_soup"), [("bucket", 1), ("water_bottle", 2), ("cabbage", 2), ("carrots", 2), ("onion", 1)],
     [("bucket_of_soup", 1), ("empty_bottle", 2)], ("stir",), duration=28.0)

# Serving: a pot feeds two bowls, a bucket four; the pot comes back. Pasta is drained first.
for dish, vessel, servings, bowl_dish, clay_dish, tool in (
        ("pot_of_stew", "pot", 2, "stew_bowl", "stew_bowl_clay", "stir"), ("pot_stew_forged", "pot_forged", 2, "stew_bowl", "stew_bowl_clay", "stir"),
        ("bucket_of_stew", "bucket", 4, "stew_bowl", "stew_bowl_clay", "stir"),
        ("pot_of_soup", "pot", 2, "soup_bowl", "soup_bowl_clay", "stir"), ("pot_soup_forged", "pot_forged", 2, "soup_bowl", "soup_bowl_clay", "stir"),
        ("bucket_of_soup", "bucket", 4, "soup_bowl", "soup_bowl_clay", "stir"),
        ("pasta_pot", "pot", 2, "pasta_bowl", "pasta_bowl_clay", "strain"), ("pasta_pot_forged", "pot_forged", 2, "pasta_bowl", "pasta_bowl_clay", "strain"),
        ("pasta_pan", "saucepan", 1, "pasta_bowl", "pasta_bowl_clay", "strain"),
        ("rice_pot", "pot", 2, "rice_bowl", "rice_bowl_clay", "stir"), ("rice_pot_forged", "pot_forged", 2, "rice_bowl", "rice_bowl_clay", "stir"),
        ("rice_pan", "saucepan", 1, "rice_bowl", "rice_bowl_clay", "stir")):
    for bowl, out in (("bowl", bowl_dish), ("clay_bowl", clay_dish)):
        into = ("clay bowls" if bowl == "clay_bowl" else "bowls") if servings > 1 else ("a clay bowl" if bowl == "clay_bowl" else "a bowl")
        cook(f"serve_{dish}_{bowl}", f"Serve {n(dish)} into {into}", [(dish, 1), (bowl, servings)], [(out, servings), (vessel, 1)], (tool,),
             station=HAND, duration=3.0, category="Serving")

# Eggs.
cook("boil_egg", n("egg_boiled"), [("egg", 1), ("water_bottle", 1)], [("egg_boiled", 1), ("empty_bottle", 1)], ("boil",), duration=8.0)
cook("poach_egg", n("egg_poached"), [("egg", 1), ("water_bottle", 1)], [("egg_poached", 1), ("empty_bottle", 1)], ("boil",), duration=6.0)
cook("scramble_eggs", n("egg_scrambled"), [("egg", 2), ("butter", 1)], [("egg_scrambled", 2)], ("fry", "stir"), duration=6.0)
cook("fold_omelette", n("egg_omelette"), [("egg", 2), ("butter", 1)], [("egg_omelette", 1)], ("fry", "turn"), duration=6.0)
for pan, omelette in (("pan", "omelette"), ("pan_forged", "omelette_forged")):
    cook(f"cook_{omelette}", n(omelette), [(pan, 1), ("egg", 2), ("butter", 1)], [(omelette, 1)], ("turn",), duration=6.0)
for pan, veg in (("pan", "pan_fried_vegetables"), ("pan_forged", "pan_fried_vegetables_forged"), ("griddle_pan", "griddle_pan_fried_vegetables")):
    cook(f"cook_{veg}", n(veg), [(pan, 1), ("zucchini", 1), ("bell_pepper", 1), ("onion", 1)], [(veg, 1)], ("turn",), duration=10.0)

# Frying in a pan, in an egg batter.
for raw, fried in (("fish_fillet", "fish_fried"), ("chicken", "chicken_fried"), ("shrimp", "shrimp_fried"), ("oysters", "oysters_fried"),
                   ("squid", "squid_calamari"), ("onion", "fried_onion_rings")):
    cook(f"fry_{fried}", n(fried), [(raw, 1), ("egg", 1)], [(fried, 1)], ("fry", "turn"), duration=8.0)
cook("fry_tofu", n("tofu_fried"), [("tofu", 1)], [("tofu_fried", 1)], ("fry", "turn"), duration=6.0)
cook("fry_potatoes", n("french_fries"), [("potato", 2)], [("french_fries", 1)], ("fry",), duration=8.0)
cook("fry_pancakes", n("pancakes"), [("pancake_mix", 1), ("egg", 1)], [("pancakes", 3)], ("stir", "fry", "turn"), duration=8.0)
cook("fry_potato_pancakes", n("potato_pancakes"), [("potato", 2), ("egg", 1)], [("potato_pancakes", 2)], ("grate", "fry", "turn"), duration=8.0)
cook("fry_burger", n("burger"), [("buns_hamburger", 1), ("meat_patty", 1)], [("burger", 1)], ("fry", "turn"), duration=8.0)
cook("fry_tacos", n("taco"), [("taco_shell", 1), ("minced_meat", 1), ("cheese", 1)], [("taco", 2)], ("fry",), duration=8.0)
cook("warm_burrito", n("burrito"), [("tortilla", 1), ("refried_beans", 1), ("cheese", 1)], [("burrito", 1)], ("fry",), duration=6.0)
cook("toast_smores", n("smore"), [("graham_crackers", 1), ("chocolate", 1), ("marshmallows", 1)], [("smore", 2)], ("skewer",), duration=5.0)

# Doughs and batters by hand, baked at the fire.
cook("mix_bread_dough", n("bread_dough"), [("flour", 1), ("water_bottle", 1), ("yeast", 1)], [("bread_dough", 1), ("empty_bottle", 1)], ("stir",),
     station=HAND, duration=4.0, category="Kitchen prep")
cook("mix_baguette_dough", n("baguette_dough"), [("flour", 1), ("water_bottle", 1), ("yeast", 1), ("salt", 1)], [("baguette_dough", 1), ("empty_bottle", 1)],
     ("stir",), station=HAND, duration=4.0, category="Kitchen prep")
cook("mix_dough", n("dough"), [("flour", 1), ("water_bottle", 1)], [("dough", 1), ("empty_bottle", 1)], ("stir",), station=HAND, duration=3.0, category="Kitchen prep")
cook("mix_pie_dough", n("pie_dough"), [("flour", 1), ("butter", 1)], [("pie_dough", 1)], ("stir",), station=HAND, duration=3.0, category="Kitchen prep")
cook("mix_cake_batter", n("cake_batter"), [("flour", 1), ("egg", 2), ("sugar", 1), ("butter", 1)], [("cake_batter", 1)], ("stir",),
     station=HAND, duration=4.0, category="Kitchen prep")
COOKIE_DOUGH = {"cookies_sugar_dough": ("cookies_sugar", [("flour", 1), ("sugar", 1), ("butter", 1), ("egg", 1)]),
                "cookies_chocolate_dough": ("cookies_chocolate", [("flour", 1), ("sugar", 1), ("butter", 1), ("cocoa_powder", 1)]),
                "cookie_chocolate_chip_dough": ("cookie_chocolate_chip", [("flour", 1), ("sugar", 1), ("butter", 1), ("chocolate_chips", 1)]),
                "cookies_oatmeal_dough": ("cookies_oatmeal", [("oats", 1), ("flour", 1), ("sugar", 1), ("butter", 1)]),
                "cookies_shortbread_dough": ("cookies_shortbread", [("flour", 1), ("sugar", 1), ("butter", 1)])}
for dough, (cookie, ins) in COOKIE_DOUGH.items():
    cook(f"mix_{dough}", n(dough), ins, [(dough, 1)], ("stir",), station=HAND, duration=4.0, category="Kitchen prep")
    cook(f"bake_{cookie}", n(cookie), [(dough, 1)], [(cookie, 6)], ("bake",), duration=12.0, category="Baking")
cook("pour_muffin_batter", n("baking_tray_muffin"), [("muffin_tray", 1), ("flour", 1), ("egg", 1), ("sugar", 1)], [("baking_tray_muffin", 1)], ("stir",),
     station=HAND, duration=4.0, category="Kitchen prep")
cook("bake_muffins", n("muffin"), [("baking_tray_muffin", 1)], [("muffin", 6), ("muffin_tray", 1)], duration=15.0, category="Baking")
cook("press_biscuit_dough", n("muffintray_biscuit"), [("muffin_tray", 1), ("flour", 1), ("butter", 1), ("baking_soda", 1)], [("muffintray_biscuit", 1)],
     ("stir",), station=HAND, duration=4.0, category="Kitchen prep")
cook("bake_biscuits", n("biscuit"), [("muffintray_biscuit", 1)], [("biscuit", 6), ("muffin_tray", 1)], duration=15.0, category="Baking")
cook("bake_bread", n("bread"), [("bread_dough", 1)], [("bread", 1)], ("bake",), duration=25.0, category="Baking")
cook("bake_baguette", n("baguette"), [("baguette_dough", 1)], [("baguette", 1)], ("bake",), duration=20.0, category="Baking")
cook("bake_cornbread", n("cornbread"), [("cornmeal", 1), ("egg", 1), ("butter", 1)], [("cornbread", 1)], ("stir", "bake"), duration=20.0, category="Baking")
cook("bake_cake", n("cake"), [("cake_batter", 1)], [("cake", 6)], ("bake",), duration=25.0, category="Baking")
cook("fill_meat_pie", n("pie_prep"), [("pie_dough", 1), ("minced_meat", 1), ("onion", 1)], [("pie_prep", 1)], ("roll",), station=HAND, duration=4.0,
     category="Kitchen prep")
cook("bake_meat_pie", n("pie_whole"), [("pie_prep", 1)], [("pie_whole", 1)], ("bake", "baste"), duration=25.0, category="Baking")
for fruit, q in (("apple", 2), ("pumpkin", 1), ("berries", 4), ("strawberry", 3)):
    cook(f"bake_{fruit}_pie", n("pie_whole_sweet"), [("pie_dough", 1), (fruit, q), ("sugar", 1)], [("pie_whole_sweet", 1)], ("roll", "bake"),
         duration=25.0, category="Baking")
for whole in ("pie_whole", "pie_whole_sweet"):
    cook(f"slice_{whole}", f"Slice {n(whole)}", [(whole, 1)], [("pie", 6)], ("slice|cut",), station=HAND, duration=2.0, category="Serving")
cook("bake_pizza", n("pizza_whole"), [("dough", 1), ("tomato_paste", 1), ("cheese", 1)], [("pizza_whole", 1)], ("roll", "grate", "bake"),
     duration=18.0, category="Baking")
cook("bake_pepperoni_pizza", n("pizza_whole"), [("dough", 1), ("tomato_paste", 1), ("cheese", 1), ("pepperoni", 1)], [("pizza_whole", 1)],
     ("roll", "grate", "bake"), duration=18.0, category="Baking")
cook("slice_pizza", f"Slice {n('pizza_whole')}", [("pizza_whole", 1)], [("pizza", 4)], ("slice|cut",), station=HAND, duration=2.0, category="Serving")

# Cold food by hand: salads in a bowl, sandwiches.
for bowl, salad, fruit_salad in (("bowl", "salad", "fruit_salad"), ("clay_bowl", "salad_clay", "fruit_salad_clay")):
    cook(f"make_{salad}", n(salad), [(bowl, 1), ("lettuce", 1), ("tomato", 1), ("cucumber", 1)], [(salad, 1)], ("cut",), station=HAND, duration=3.0,
         category="Kitchen prep")
    cook(f"make_{fruit_salad}", n(fruit_salad), [(bowl, 1), ("apple", 1), ("banana", 1), ("orange", 1)], [(fruit_salad, 1)], ("cut",), station=HAND,
         duration=3.0, category="Kitchen prep")
cook("make_sandwiches", n("sandwich"), [("bread", 1), ("ham", 1), ("cheese", 1)], [("sandwich", 2)], ("cut",), station=HAND, duration=3.0,
     category="Kitchen prep")
cook("make_baguette_sandwiches", n("baguette_sandwich"), [("baguette", 1), ("ham", 1), ("cheese", 1)], [("baguette_sandwich", 2)], ("cut",),
     station=HAND, duration=3.0, category="Kitchen prep")


# ------------------------------------------------------------------------------------------------- the workshop's odds and ends
# Hardware, sheet and odd parts that nothing used before: bolted into mechanical parts, cut into wire, poured into a
# reusable cast, welded, coopered and fitted into buckets, boxes, belts and sandals, bent into hooks and floats.
W = "catalog_workshop"
B.add(W, "bolt_mechanical_parts", n("mechanical_parts"), [("nuts_bolts", 6), ("small_sheet_metal", 2)], [("mechanical_parts", 1)], BENCH,
      "metalworking", "Metalworking", 8.0, tools=("wrench",))
B.add(W, "draw_copper_wire_sheet", n("copper_wire"), [("small_sheet", 1)], [("copper_wire", 2)], BENCH, "metalworking", "Metalworking", 5.0,
      tools=("snip", "draw"))
B.add(W, "pour_ceramic_crucible_iron_cast", n("iron_ingot"), [("ceramic_crucible_iron", 1), ("ceramic_ingot_cast", 1)],
      [("iron_ingot", 2), ("ceramic_crucible", 1), ("ceramic_ingot_cast", 1)], BENCH, "metalworking", "Casting", 3.0)
B.add(W, "flatten_jar_lids", "Flatten Jar Lids", [("jar_lid", 20)], [("scrap_metal", 1)], BENCH, "", "Metalworking", 4.0, tools=("hammer",))
B.add(W, "weld_sheet_metal", n("sheet_metal"), [("scrap_metal", 3), ("welding_rods", 1)], [("sheet_metal", 1)], SHOP, "", "Metalworking", 12.0)
B.add(W, "cooper_bucket_large_wood", n("bucket_large_wood"), [("planks", 3), ("iron_band_small", 2)], [("bucket_large_wood", 1)], BENCH,
      category="Carpentry", duration=12.0, tools=("saw", "hammer"))
B.add(W, "build_toolbox_wooden", n("toolbox_wooden"), [("planks", 2), ("hinge", 2), ("latch", 1)], [("toolbox_wooden", 1)], BENCH,
      category="Carpentry", duration=10.0, tools=("saw", "screw"))
B.add(W, "pry_apart_drawer", "Pry apart a drawer", [("drawer", 1)], [("planks", 2), ("nails", 3)], BENCH, category="Carpentry", duration=4.0,
      tools=("pry",))
B.add(W, "make_belt", n("belt"), [("leather_strips", 2), ("buckle", 1)], [("belt", 1)], HAND, category="Tailoring", duration=6.0,
      tools=("punch|cut", "sew"))
B.add(W, "cut_tire_pieces", n("tire_piece"), [("old_tire", 1)], [("tire_piece", 6)], BENCH, category="Salvage", duration=8.0, tools=("saw|cut",))
B.add(W, "make_shoes_tire_sandals", n("shoes_tire_sandals"), [("tire_piece", 2), ("twine", 1)], [("shoes_tire_sandals", 1)], HAND,
      category="Tailoring", duration=8.0, tools=("cut",))
B.add(W, "bend_paperclip_hook", n("fishing_hook"), [("paperclip", 1)], [("fishing_hook", 1)], HAND, category="Fishing", duration=2.0,
      tools=("grip",))
B.add(W, "make_cork_bobber", n("bobber"), [("cork", 1), ("paperclip", 1)], [("bobber", 1)], HAND, category="Fishing", duration=3.0,
      tools=("carve|cut",))
B.add(W, "tape_spoon_lure", n("minnow_lure"), [("plastic_spoon", 1), ("fishing_hook", 1), ("scotchtape", 1)], [("minnow_lure", 1)], HAND,
      category="Fishing", duration=4.0, tools=("cut",))
B.add(W, "glue_fishing_rod", "Mend a fishing rod (epoxy)", [("fishing_rod_break", 1), ("epoxy", 1)], [("fishing_rod", 1)], HAND,
      category="Fishing", duration=6.0)
B.add(W, "work_silver_earrings", n("earring_loop_med"), [("silver_sheet", 1)], [("earring_loop_med", 2)], BENCH, "metalworking", "Jewellery",
      8.0, tools=("snip", "grip"))
B.add(W, "dye_tshirt_tiedye", n("tshirt_tiedye"), [("tshirt", 1), ("industrial_dye", 1), ("water_bottle", 1)],
      [("tshirt_tiedye", 1), ("empty_bottle", 1)], HAND, category="Tailoring", duration=6.0)

# Masonry and milling: a quern grinds grain to flour, faster and finer than a mortar; a folding barricade for the backpack.
QUERN = "quern"
M = "catalog_masonry"
for grain in ("wheat", "barley", "rye"):
    B.add(M, f"mill_flour_{grain}", f"{n('flour')} ({n(grain + '_sheaf').lower()})", [(f"{grain}_sheaf", 10)], [("flour", 1)], QUERN,
          category="Milling", duration=10.0)
B.add(M, "mill_cornflour", n("cornflour"), [("corn", 4)], [("cornflour", 1)], QUERN, category="Milling", duration=10.0)
B.add(M, "mill_cornmeal", n("cornmeal"), [("corn", 3)], [("cornmeal", 1)], QUERN, category="Milling", duration=8.0)
B.add(M, "grind_flour_wheat", f"{n('flour')} by hand", [("wheat_sheaf", 12)], [("flour", 1)], HAND, category="Milling", duration=40.0,
      tools=("grind",))
B.add(M, "grind_cornmeal", f"{n('cornmeal')} by hand", [("corn", 4)], [("cornmeal", 1)], HAND, category="Milling", duration=30.0,
      tools=("grind",))
B.add(M, "build_folding_barricade", n("barricade_cube_folded"), [("planks", 6), ("hinge", 4), ("nails", 8)], [("barricade_cube_folded", 1)],
      BENCH, category="Carpentry", duration=16.0, tools=("saw", "hammer"))

# Batch 20: a rake gathers cut grass and earth into compost; a propane tank is decanted into small canisters.
B.add(W, "rake_compost", n("compost_bag"), [("grass_tuft", 6), ("dirtbag", 1)], [("compost_bag", 1)], HAND, category="Farming", duration=6.0,
      tools=("rake",))
# Batch 33: cut grass raked into a rubbish bag is mulch for a plot (the bag comes back when it is spread).
B.add(W, "bag_grass_cuttings", n("grass_bag"), [("garbagebag", 1), ("grass_tuft", 8)], [("grass_bag", 1)], HAND, category="Farming", duration=4.0,
      tools=("rake",))
# Batch 34: mask filters packed with charcoal (a rag pad for an improvised mask, a tin for a gas mask).
B.add(W, "craft_rag_filter", n("rag_filter"), [("cloth", 2), ("charcoal", 1)], [("rag_filter", 1)], HAND, category="General", duration=4.0)
B.add(W, "craft_gasmask_filter", n("gasmask_filter_crafted"), [("tin_can", 1), ("charcoal", 2), ("cloth", 1)], [("gasmask_filter_crafted", 1)], HAND,
      category="General", duration=6.0, tools=("cut",))
B.add(W, "decant_propane", "Decant Propane", [("propane_tank", 1)], [("propane_refill", 4)], HAND, category="General", duration=4.0,
      tools=("wrench",))

# Batch 21: furniture built at the workbench from planks, nails, cloth and metal (templates.FURNITURE_RECIPES).
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import templates as _templates  # noqa: E402

for _fid, _spec in sorted(_templates.FURNITURE.items()):
    if not _spec["recipe"]:
        continue
    _ins, _tools = _templates.FURNITURE_RECIPES[_spec["recipe"]] if isinstance(_spec["recipe"], str) else _spec["recipe"]
    B.add("catalog_furniture", "build_" + _fid, n(_fid), _ins, [(_fid, 1)], BENCH, category="Furniture",
          duration=8.0 if _spec["weight"] < 15 else 14.0, tools=_tools)


# ------------------------------------------------------------------------------------------------- write

def distinct_names():
    """Two recipes with the same name (two heads make an axe) are told apart by an ingredient the others lack."""
    core = collections.Counter(r["name"] for r in json.load(open(os.path.join(CONTENT, "recipes.json"), encoding="utf-8")))
    groups = collections.defaultdict(list)
    for recipes in B.packs.values():
        for r in recipes:
            groups[r["name"]].append(r)
    for name, rs in groups.items():
        if len(rs) + core[name] < 2:
            continue
        for r in rs:
            mine = [a.split(":")[0] for a in r["inputs"]]
            others = [{a.split(":")[0] for a in o["inputs"]} for o in rs if o is not r]
            own = next((i for i in mine if all(i not in o for o in others)), mine[0])
            r["name"] = f"{name} ({n(own)})"


def main():
    distinct_names()
    os.makedirs(RECIPE_DIR, exist_ok=True)
    for old in glob.glob(os.path.join(RECIPE_DIR, "catalog_*.json")):
        if os.path.basename(old)[:-5] not in B.packs:
            os.remove(old)
            meta = old + ".meta"
            if os.path.exists(meta):
                os.remove(meta)
    total = 0
    for pack, recipes in B.packs.items():
        with open(os.path.join(RECIPE_DIR, pack + ".json"), "w", encoding="utf-8") as f:
            json.dump(recipes, f, indent=1, ensure_ascii=False)
            f.write("\n")
        total += len(recipes)
    with open(os.path.join(CONTENT, "recipe_packs.json"), "w", encoding="utf-8") as f:
        json.dump(list(B.packs.keys()), f, indent=1)
        f.write("\n")
    used = set()
    for recipes in B.packs.values():
        for r in recipes:
            used.update(a.split(":")[0] for a in r["inputs"])
    print(f"{total} recipes in {len(B.packs)} packs; {len(used)} items used as inputs")
    if "-v" in sys.argv:
        for rid, missing in B.skipped:
            print(f"  skipped {rid}: missing {', '.join(missing)}")
    else:
        print(f"  {len(B.skipped)} skipped for missing items (-v lists them)")


if __name__ == "__main__":
    main()
