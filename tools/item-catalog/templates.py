"""Family templates for the AFTERFALL item catalogue.

Every value here is AFTERFALL's own: weights, nutrition, protection, damage and loot placement are set
from real-world plausibility and AFTERFALL's balance (a survivor carries ~25 kg, eats ~2,000 kcal and
drinks ~2 l a day; the original items set the scale). Nothing is copied from the reference game.

A template returns an item (JSON-ready dict) plus `needs`: the AFTERFALL systems its real function waits
for. The coverage report only counts an item IMPLEMENTED when it needs nothing that is missing.
"""

import hashlib

from vocab import color_of, display_name

# Systems that exist in AFTERFALL today (the report checks `needs` against this).
IMPLEMENTED_SYSTEMS = {"wear", "salvage", "readable", "container", "food", "fluid", "consumable", "melee", "harvest", "material", "fuel", "fuel_can", "keys",
                       "firearm", "ammo", "attachment", "light", "fire_start", "farming", "comfort"}

# Kitchen actions the catalog_kitchen recipes ask for: proven by crafting, like the workshop's.
COOKING_ACTIONS = {"boil", "fry", "bake", "stir", "turn", "grate", "roll", "strain", "slice", "skewer", "baste"}
CRAFT_TOOL_ACTIONS = {"saw", "sew", "punch", "carve", "smith", "grip", "drill", "measure", "screw", "inspect", "shape", "scrape", "heading",
                      "knap", "press", "draw", "stoke", "snip", "grind", "wrench", "pry", "rake"} | COOKING_ACTIONS
SHARPENING_ACTIONS = {"sharpen", "file"}
# A sealed tin is eaten only after it is opened (FoodRules.OpenerRequirement): proven by eating one with the opener.
FOOD_TOOL_ACTIONS = {"open_can"}
IMPLEMENTED_SYSTEMS |= {"fishing", "trapping", "sleep", "camp", "navigation", "deploy"}
# Wall finishes (WallFinishRules): paint and wallpaper put on a wall, with a brush ("paint") or a trowel ("plaster").
IMPLEMENTED_SYSTEMS |= {"paint", "finish"}
IMPLEMENTED_SYSTEMS |= {"whistle", "purify", "device", "extinguish", "camera", "umbrella"}
# Furniture (FurnitureRules): set down from the backpack, packed up whole, and a comfort where it stands at a settlement.
IMPLEMENTED_SYSTEMS |= {"furniture"}
FINISH_TOOL_ACTIONS = {"paint", "plaster"}
# Vehicle parts (VehicleFitRules): fitted with a jack ("lift") and a wrench; a foot pump ("inflate") and a battery charger.
IMPLEMENTED_SYSTEMS |= {"vehicle_parts", "charge"}
# A tow chain hitches a car behind another (TowRules).
VEHICLE_TOOL_ACTIONS = {"lift", "inflate", "tow"}
IMPLEMENTED_SYSTEMS |= {"first_aid"}
FIRST_AID_TOOL_ACTIONS = {"extract", "suture", "lance", "examine", "cut_dressing"}
IMPLEMENTED_SYSTEMS |= {"locks"}
LOCK_TOOL_ACTIONS = {"cut_lock"}
# Radios (RadioRules) and the power you carry: a car battery swapped into a car or running a ham radio; a hose siphons.
IMPLEMENTED_SYSTEMS |= {"radio", "power"}
# Smoke masks and the filters fitted in them (MaskRules).
IMPLEMENTED_SYSTEMS |= {"mask", "filter"}
FUEL_TOOL_ACTIONS = {"siphon", "pour"}
# Animal husbandry (LivestockRules): sheep led home on a leash, fed and watered at the settlement, sheared for wool.
IMPLEMENTED_SYSTEMS |= {"animals"}
ANIMAL_TOOL_ACTIONS = {"shear"}

TOOL_ACTIONS_IMPLEMENTED = {"chop", "mine", "hammer", "cut", "till", "dig", "reap"} | CRAFT_TOOL_ACTIONS | SHARPENING_ACTIONS | FOOD_TOOL_ACTIONS | FINISH_TOOL_ACTIONS | VEHICLE_TOOL_ACTIONS | FIRST_AID_TOOL_ACTIONS | LOCK_TOOL_ACTIONS | FUEL_TOOL_ACTIONS | ANIMAL_TOOL_ACTIONS

# Tool actions that stay an item's need even though a system does them: the sweep must have done the action with that
# item (catalog.py NEED_EVIDENCE) before the item counts as implemented.
TOOL_ACTIONS_EVIDENCED = {"till", "dig", "reap"} | CRAFT_TOOL_ACTIONS | SHARPENING_ACTIONS | FOOD_TOOL_ACTIONS | FINISH_TOOL_ACTIONS | VEHICLE_TOOL_ACTIONS | FIRST_AID_TOOL_ACTIONS | LOCK_TOOL_ACTIONS | FUEL_TOOL_ACTIONS | ANIMAL_TOOL_ACTIONS

# The kitchen's tools by item key and the actions they do.
KITCHEN_TOOLS = {
    "pot": ["boil"], "pot_forged": ["boil"], "saucepan": ["boil"],
    "pan": ["fry"], "pan_forged": ["fry"], "griddle_pan": ["fry"],
    "baking_pan": ["bake"], "baking_tray": ["bake"], "roasting_pan": ["bake"],
    "spoon": ["stir"], "wooden_spoon": ["stir"], "spoon_bone": ["stir"], "spoon_forged": ["stir"], "ladle": ["stir"], "whisk": ["stir"],
    "spatula": ["turn"], "kitchen_tongs": ["turn"], "carving_fork": ["turn"],
    "cheese_grater": ["grate"], "rolling_pin": ["roll"], "strainer": ["strain"], "pizza_cutter": ["slice"],
    "skewers_wooden": ["skewer"], "basting_brush": ["baste"], "tin_opener": ["open_can"], "p38": ["open_can"],
}
KITCHEN_WORDS = {"boil": "boils water, eggs and pasta at a fire", "fry": "fries eggs, fish, meat and vegetables at a fire",
                 "bake": "bakes bread, pies, cakes and cookies at a fire", "stir": "stirs pots and mixes doughs and batters",
                 "turn": "turns food in the pan", "grate": "grates cheese and potatoes", "roll": "rolls out dough for pies and pizza",
                 "strain": "drains pasta", "slice": "slices pizza and pies", "skewer": "toasts marshmallows over a fire",
                 "baste": "glazes pies before they bake", "open_can": "opens sealed cans"}


def kitchen_words(actions):
    return ", ".join(KITCHEN_WORDS[a] for a in actions)


# Dishes in the vessel they were cooked or served in: (the vessel given back when it is eaten or served, servings).
MEAL_IN = {
    "pot_of_stew": ("pot", 2), "pot_of_soup": ("pot", 2), "pasta_pot": ("pot", 2), "rice_pot": ("pot", 2),
    "pot_stew_forged": ("pot_forged", 2), "pot_soup_forged": ("pot_forged", 2), "pasta_pot_forged": ("pot_forged", 2), "rice_pot_forged": ("pot_forged", 2),
    "bucket_of_stew": ("bucket", 4), "bucket_of_soup": ("bucket", 4), "pasta_pan": ("saucepan", 1), "rice_pan": ("saucepan", 1),
    "omelette": ("pan", 1), "omelette_forged": ("pan_forged", 1), "pan_fried_vegetables": ("pan", 1), "pan_fried_vegetables_forged": ("pan_forged", 1),
    "griddle_pan_fried_vegetables": ("griddle_pan", 1),
    "stew_bowl": ("bowl", 1), "soup_bowl": ("bowl", 1), "pasta_bowl": ("bowl", 1), "rice_bowl": ("bowl", 1), "bean_bowl": ("bowl", 1),
    "cereal_bowl": ("bowl", 1), "ramen_bowl": ("bowl", 1), "salad": ("bowl", 1), "fruit_salad": ("bowl", 1),
    "stew_bowl_clay": ("clay_bowl", 1), "soup_bowl_clay": ("clay_bowl", 1), "pasta_bowl_clay": ("clay_bowl", 1), "rice_bowl_clay": ("clay_bowl", 1),
    "salad_clay": ("clay_bowl", 1), "fruit_salad_clay": ("clay_bowl", 1),
}
# Batter and dough waiting in a tray to be baked: the tray comes back with the bake (or if it is eaten raw).
PREP_IN = {"baking_tray_muffin": "muffin_tray", "muffintray_biscuit": "muffin_tray"}
VESSEL_WEIGHT = {"pot": 1.4, "pot_forged": 1.6, "bucket": 1.2, "saucepan": 1.0, "pan": 1.1, "pan_forged": 1.1, "griddle_pan": 1.0,
                 "bowl": 0.35, "clay_bowl": 0.4, "muffin_tray": 1.0}
HOT_DISHES = ("stew", "soup", "pasta", "rice", "omelette", "fried_vegetables", "ramen", "bean")


def h01(key, salt=""):
    return int(hashlib.md5((key + "|" + salt).encode()).hexdigest()[:8], 16) / 0xFFFFFFFF


def vary(key, base, pct=0.15, salt="v"):
    return round(base * (1.0 + (h01(key, salt) - 0.5) * 2.0 * pct), 3)


def pick(key, options, salt="p"):
    return options[int(h01(key, salt) * len(options)) % len(options)]


class Ctx:
    def __init__(self, key, name, family, sub, tokens, refs, loot_lists, contexts):
        self.key, self.name, self.family, self.sub = key, name, family, sub
        self.tokens = tokens
        self.t = set(tokens)
        self.refs = refs
        self.loot_lists = loot_lists
        self.contexts = contexts

    def has(self, *words):
        return any(w in self.t for w in words)

    def has_part(self, *parts):
        k = "_" + self.key + "_"
        return any(p in k for p in parts)


RARE_TOKENS = {"diamond", "gold", "ruby", "sapphire", "emerald", "expensive", "antique", "fancy", "aged", "caviar",
               "katana", "pearl", "amethyst", "silver", "rare", "meteorite", "trophy", "money", "bundle", "champagne"}
UNCOMMON_TOKENS = {"military", "swat", "army", "police", "sheriff", "hazmat", "scba", "tactical", "pro", "high",
                   "quality", "imported", "premium", "riot", "bullet", "chainmail"}


def rarity_of(c, default="common"):
    if c.t & RARE_TOKENS:
        return "very_rare" if c.has("diamond", "meteorite", "katana", "gold") else "rare"
    if c.t & UNCOMMON_TOKENS:
        return "uncommon"
    return default


def item(c, category, weight, stack=1, rarity=None, handling="", durability=0, tags=(), desc="", color="#8A8A8A", material=""):
    return {
        "id": c.key, "name": c.name, "description": desc, "category": category, "family": c.family,
        "subcategory": c.sub, "material": material, "rarity": rarity or rarity_of(c), "reference": sorted(c.refs),
        "handling": handling, "maxStack": stack, "weight": round(max(0.005, weight), 3), "maxDurability": durability,
        "tags": sorted(set(tags)), "icon": "".join(w[0] for w in c.name.split()[:2]).upper()[:2], "color": color,
    }


def art(shape, colors=(), **p):
    """Art spec: `shape` may be a list of candidates; the generator keeps the first registered one."""
    return {"shape": shape, "colors": list(colors), "p": {k: round(v, 3) for k, v in p.items()}}


def loot(*entries, lo=1, hi=1):
    return [{"in": t, "weight": round(w, 3), "min": lo, "max": hi} for t, w in entries]


# ----------------------------------------------------------------------------------------------- food

FRUIT = {
    "apple": ("fruit", ["#B5342C", "#5A3A24", "#4E8A3A", "#E8C04A"], {"r": 0.04}),
    "orange": ("fruit", ["#E8862B", "#5A3A24", "#3E7B3A"], {"r": 0.042, "squash": 0.95}),
    "lemon": ("fruit", ["#E8D44A", "#5A3A24", "#3E7B3A"], {"r": 0.034, "lemon": 1}),
    "lime": ("fruit", ["#8DC23A", "#5A3A24", "#3E7B3A"], {"r": 0.03, "lemon": 1}),
    "grapefruit": ("fruit", ["#E89A5A", "#5A3A24", "#3E7B3A"], {"r": 0.05}),
    "peach": ("fruit", ["#EBA978", "#5A3A24", "#3E7B3A", "#D9533A"], {"r": 0.037}),
    "pear": ("fruit", ["#B9C24A", "#5A3A24", "#3E7B3A"], {"r": 0.036, "squash": 1.3}),
    "mango": ("fruit", ["#E8A63A", "#5A3A24", "#3E7B3A", "#C8582A"], {"r": 0.045, "squash": 1.2}),
    "avocado": ("fruit", ["#3E5A2A", "#5A3A24", "#3E7B3A"], {"r": 0.04, "squash": 1.3}),
    "cherry": ("bunch", ["#9E1B2E", "#3E7B3A"], {"count": 3, "r": 0.012}),
    "grapes": ("bunch", ["#5E2E6E", "#3E7B3A"], {"count": 14, "r": 0.011}),
    "berry": ("bunch", ["#3A3E8A", "#3E7B3A"], {"count": 9, "r": 0.008}),
    "strawberry": ("fruit", ["#C83A4A", "#5A3A24", "#3E7B3A"], {"r": 0.018, "squash": 1.2}),
    "banana": ("banana", ["#E8C93A", "#5A3A24"], {}),
    "pineapple": ("pineapple", ["#C9993A", "#3E7B3A"], {}),
    "watermelon": ("melon", ["#3E7B3A", "#2A5A2A", "#C8382A"], {"stripes": 1}),
    "olives": ("bunch", ["#4E5A2A", "#3E5A2A"], {"count": 8, "r": 0.008}),
    "acorn": ("nuts", ["#8E6A3A"], {"count": 6, "r": 0.012}),
}
VEG = {
    "carrots": ("long_veg", ["#E07A22", "#3E7B3A"], {"l": 0.18, "r": 0.016, "taper": 1}),
    "cucumber": ("long_veg", ["#3E6B2A", "#3E7B3A"], {"l": 0.22, "r": 0.022, "taper": 0}),
    "zucchini": ("long_veg", ["#3E6B2A", "#3E7B3A"], {"l": 0.22, "r": 0.025, "taper": 0}),
    "leek": ("long_veg", ["#E8E6D0", "#4E8A3A"], {"l": 0.35, "r": 0.02, "taper": 0, "greens": 1}),
    "daikon": ("long_veg", ["#EDE9DC", "#4E8A3A"], {"l": 0.3, "r": 0.03, "taper": 1, "greens": 1}),
    "eggplant": ("long_veg", ["#4E2A5A", "#3E7B3A"], {"l": 0.2, "r": 0.035, "taper": 0}),
    "green_onions": ("long_veg", ["#E8E6D0", "#4E8A3A"], {"l": 0.3, "r": 0.008, "greens": 1}),
    "cabbage": ("leafy", ["#8DB86A"], {}), "lettuce": ("leafy", ["#7DBA4A"], {}), "kale": ("leafy", ["#2E5A2A"], {}),
    "spinach": ("leafy", ["#2E6B2A"], {}), "broccoli": ("leafy", ["#3E6B2A"], {}), "cauliflower": ("leafy", ["#EDE6C8"], {}),
    "brussels": ("nuts", ["#6B9A3A"], {"count": 8, "r": 0.015}), "sprouts": ("nuts", ["#6B9A3A"], {"count": 8, "r": 0.015}),
    "potato": ("potato", ["#B08A5A"], {}), "sweet": ("potato", ["#B0623A"], {}), "turnip": ("onion", ["#E8DCE8"], {}),
    "radish": ("fruit", ["#C83A4A", "#EDE6E0", "#3E7B3A"], {"r": 0.018}),
    "onion": ("onion", ["#B07A3A"], {}), "garlic": ("onion", ["#EDE6D8"], {"garlic": 1}),
    "corn": ("corn", ["#E8C34A", "#8DB86A"], {}), "pumpkin": ("pumpkin", ["#E07A22", "#5A3A24"], {}),
    "squash": ("pumpkin", ["#E8B34A", "#5A3A24"], {}),
    "tomato": ("fruit", ["#C8382A", "#5A3A24", "#3E7B3A"], {"r": 0.035, "squash": 0.85, "leaf": 1}),
    "pepper": ("pepper", ["#C8382A", "#3E7B3A"], {}), "jalapeno": ("pepper", ["#3E7B3A", "#3E5A2A"], {}),
    "habanero": ("pepper", ["#E8762B", "#3E7B3A"], {}), "edamame": ("long_veg", ["#6B9A3A"], {"l": 0.07, "r": 0.008}),
    "tofu": ("cheese", ["#EEEAD8"], {"block": 1}), "seaweed": ("herb", ["#2E4A2A"], {}),
    "mushroom": ("mushroom", ["#C8B08E", "#EDE6D8"], {}), "flax": ("herb", ["#9E9A5A"], {}),
}


def food(c):
    t = c.t
    name = c.name
    cat = "FoodMedicine"
    kcal, fresh, cookable, unsafe, stack, weight = 200, 0, False, False, 6, 0.3
    thirst, warmth, cookmin = 0, 0, 20
    loot_entries = [("kitchen", 1.0), ("store", 0.5)]
    group = c.sub
    sub = c.sub
    shape = ["packet", "box"]
    colors = []
    p = {}
    returns = ""
    sealed = False
    catch = False

    def any_of(d):
        for k in d:
            if k in t or ("_" + k + "_") in ("_" + c.key + "_"):
                return d[k]
        return None

    if sub == "canned" or c.has("canned", "tinned", "can") and sub not in ("dairy",):
        kcal, fresh, stack, weight = 380, 0, 6, 0.42
        shape = ["can"]
        colors = ["#8A8F96", color_of(c.tokens, pick(c.key, ["#B03A2E", "#2E5E9E", "#3E7B3A", "#E2B93B", "#D9822B"]))]
        p = {"h": 0.11, "r": 0.038}
        returns = "tin_can"
        sealed = True
        loot_entries = [("kitchen", 1.2), ("store", 0.8), ("counter", 0.3), ("general", 0.2)]
        if c.has("dented", "mystery"):
            colors[1] = "#7D7F82"
    elif sub == "fruit":
        f = any_of(FRUIT) or ("fruit", [color_of(c.tokens, "#B5342C"), "#5A3A24", "#3E7B3A"], {"r": 0.035})
        shape, colors, p = [f[0]], f[1], dict(f[2])
        kcal, fresh, stack, weight, thirst = 70, 120, 10, 0.15, -4
        if c.has("watermelon", "pineapple"):
            kcal, weight, stack = 600, 2.5, 2
        if c.has("berry", "ivy", "holly", "winter", "beauty") and c.has("poison", "ivy", "holly", "winter", "beauty"):
            unsafe, cookable = True, True  # wild berries of doubtful kind: cooking does not make them good, but it is the rule's escape
        if c.has("candied"):
            kcal, fresh = 250, 240
        loot_entries = [("fridge", 1.0), ("kitchen", 0.4), ("store", 0.5)]
    elif sub == "vegetable" or sub == "mushroom":
        v = any_of(VEG) or ("leafy", [color_of(c.tokens, "#6B9A3A")], {})
        shape, colors, p = [v[0]], v[1], dict(v[2])
        kcal, fresh, stack, weight, cookable = 60, 168, 10, 0.2, True
        if c.has("pumpkin", "squash"):
            kcal, weight, stack = 500, 3.0, 2
        if c.has("potato", "sweet", "corn"):
            kcal = 160
        if c.has("tomato_paste", "powdered", "mixed"):
            shape, fresh = ["can", "packet"], 0
        if c.has("corndog"):
            shape, colors, kcal, fresh = ["hotdog"], ["#C9963E", "#B5502A"], 250, 48
        loot_entries = [("fridge", 0.8), ("kitchen", 0.5), ("store", 0.5), ("barn", 0.3)]
    elif sub == "meat":
        kcal, fresh, cookable, unsafe, stack, weight = 300, 36, True, True, 5, 0.35
        shape, colors = ["meat"], ["#A8483A", "#EDE0D0"]
        if c.has("chicken", "turkey") and c.has("legs", "wings", "foot", "drumstick"):
            shape, colors = ["drumstick"], ["#E8C08E", "#EDE0D0"]
        elif c.has("sausage", "hotdog", "pepperoni", "salami", "baloney"):
            shape, colors = ["sausage"], ["#A8483A"]
            p = {"count": 1 if not c.has("pack") else 4}
        elif c.has("bacon"):
            shape, colors = ["bacon"], ["#C8685A", "#F0D8C8"]
        elif c.has("dead"):
            shape, colors = ["meat"], ["#6B5A4A", "#A8483A"]
            p = {"w": 0.12, "t": 0.04}
            weight, kcal = 0.4, 200
        elif c.has("whole"):
            shape, weight, kcal, stack = ["drumstick", "meat"], 1.6, 1500, 2
        elif c.has("jerky", "dehydrated", "nuggets", "rinds", "bits", "patty", "minced", "dumpling"):
            shape = ["bacon", "meat"] if c.has("jerky", "dehydrated") else (["dumpling"] if c.has("dumpling") else ["meat"])
            colors = ["#7A3A2A", "#B08A5A"]
        if c.has("jerky", "dehydrated", "rinds", "bits"):
            unsafe, fresh = False, 0
        if c.has("fried", "nuggets") and not c.has("frozen"):
            unsafe = False
        if c.has("buns"):
            shape, colors, unsafe, cookable, kcal, fresh = ["bun"], ["#D9A55A"], False, False, 150, 96
        loot_entries = [("fridge", 1.0), ("store", 0.3)]
    elif sub in ("fish", "seafood"):
        kcal, fresh, cookable, unsafe, stack, weight = 250, 24, True, True, 4, 0.6
        shape, colors = ["fish"], [color_of(c.tokens, pick(c.key, ["#8A9AA0", "#7A8A6A", "#A0A08A", "#6A7A8A"])), "#EDE6D8"]
        p = {"l": round(vary(c.key, 0.3, 0.3), 3)}
        if c.has("fillet", "sushi", "fried", "fingers", "roe", "calamari"):
            shape, weight = ["fillet", "fish"], 0.25
        if c.has("crayfish", "lobster", "shrimp", "mussels", "oysters", "squid"):
            shape, weight = ["crab", "fish"], 0.3
        if c.has("canned", "sardines", "tin"):
            shape, fresh, unsafe, cookable, returns, sealed = ["tin", "can"], 0, False, False, "tin_can", True
            p = {}
        if c.key in FISH_KG:
            # A whole fish as caught: its weight sets its length on the model, what it feeds and how many stack.
            weight = FISH_KG[c.key]
            if shape[0] == "fish":
                p = {"l": round(min(0.95, max(0.07, 0.27 * weight ** (1 / 3))), 3)}
            kcal = round(max(40, 500 * weight))
            stack = 4 if weight < 0.6 else (2 if weight < 2.5 else 1)
            catch = True
        if c.has("fried", "sushi") and not c.has("frozen"):
            unsafe = c.has("sushi")
        loot_entries = [("kitchen", 1.2), ("store", 0.8), ("counter", 0.3), ("general", 0.2)] if sealed else [("fridge", 0.6), ("store", 0.2)]
    elif sub == "egg":
        kcal, fresh, cookable, unsafe, stack, weight = 80, 336, True, True, 12, 0.06
        shape, colors = ["egg"], ["#E8DCC8" if not c.has("turkey", "wild") else "#D8C8A8"]
        if c.has("wild", "turkey"):
            p = {"speckled": 1}
        if c.has("boiled", "poached", "scrambled", "omelette", "sushi"):
            unsafe, fresh, shape, colors = False, 48, (["egg"] if c.has("boiled") else ["slice", "egg"]), ["#F2E8C0", "#E8C04A"]
        if c.has("carton"):
            shape, colors, weight, stack, kcal = ["carton", "box"], ["#D9C8A8", "#EDE6D8"], 0.7, 2, 900
        loot_entries = [("fridge", 1.0), ("barn", 0.4)]
    elif sub == "bakery":
        kcal, fresh, stack, weight = 260, 96, 6, 0.15
        shape, colors = ["bun"], ["#D9A55A"]
        if c.has("bread", "baguette", "cornbread", "toast"):
            shape, colors, kcal, weight = ["bread", "slice"] if not c.has("toast") else ["slice"], ["#C98A4A", "#EDD9B0"], 600, 0.5
            if c.has("baguette"):
                p = {"l": 0.55, "w": 0.06, "h": 0.06, "scored": 1}
        elif c.has("cake", "cupcake", "jelly"):
            shape, colors, kcal = ["cake"], [pick(c.key, ["#5A3A24", "#F2E8D8", "#C83A4A", "#E8C04A"]), "#F2E8E0"], 350
            if c.has("cupcake"):
                shape = ["bun", "cake"]
        elif c.has("pie"):
            shape, colors, kcal = ["pie"], ["#D9A55A", pick(c.key, ["#9E1B2E", "#3A3E8A", "#E8D44A", "#E07A22"])], 400
        elif c.has("cookies", "biscuit", "crackers", "shortbread", "graham", "cookie"):
            shape, colors, kcal, fresh = ["cookie"], ["#C98A4A", "#5A3A24"], 180, 720
        elif c.has("doughnut", "bagel", "danish"):
            shape, colors = ["donut"], ["#D9A55A", "#E8A0B0"]
        elif c.has("pancakes", "waffles", "croissant", "cinnamon", "muffin", "springroll", "roll"):
            shape, colors = ["bun", "slice"], ["#D9A55A"]
        if c.has("dough", "batter", "prep", "recipe", "craft", "tray", "muffintray"):
            kcal, fresh, cookable = 200, 48, True
            colors = ["#EDE0C0"]
        loot_entries = [("kitchen", 0.8), ("store", 0.6), ("counter", 0.4)]
    elif sub == "sweet" or sub == "snack":
        kcal, fresh, stack, weight = 220, 0, 10, 0.08
        shape, colors = ["candy_bar", "packet"], [pick(c.key, ["#B03A2E", "#2E5E9E", "#5A3A24", "#E2B93B", "#6E4A8E"]), "#5A3A24"]
        if c.has("lollipop", "candycane", "rock"):
            shape, colors = ["lollipop"], [pick(c.key, ["#E8586B", "#E8C04A", "#6BB8E8"])]
        elif c.has("popsicle", "ice"):
            shape, colors, fresh = ["ice_pop"], [pick(c.key, ["#E8586B", "#E8A03A", "#6BB8E8"])], 6
        elif c.has("cookie", "cookies", "gingerbreadman", "smore"):
            shape, colors = ["cookie"], ["#C98A4A", "#5A3A24"]
        elif c.has("doughnut"):
            shape, colors, fresh = ["donut"], ["#D9A55A", "#5A3A24" if c.has("chocolate") else "#E8A0B0"], 96
        elif c.has("crisps", "popcorn", "pretzel", "tortilla", "chips", "peanuts", "granola", "candy", "gum", "jelly", "jujubes", "allsorts", "marshmallows", "candies", "gummy", "drops", "mint", "caramels"):
            shape = ["packet", "box"]
            colors = [pick(c.key, ["#B03A2E", "#2E5E9E", "#E2B93B", "#3E7B3A", "#D9822B"]), "#EDE6D8"]
            if c.has("peanuts"):
                shape, colors = ["nuts", "packet"], ["#C9A26B"]
        elif c.has("sugar", "honey", "syrup", "icing", "maple"):
            shape = ["jar", "packet"] if c.has("honey", "syrup", "maple") else ["packet", "sack"]
            colors = ["#EDE6D8", "#D49A2A"]
            if c.has("pot"):
                shape, colors = ["pot"], ["#5E6166", "#5E6166", "#5E6166", "#D49A2A"]
                stack, weight = 1, 1.5
        elif c.has("sugar_beet", "beet"):
            shape, colors = ["potato"], ["#8E3A4A"]
        if c.has("melted"):
            fresh = 2
        if c.has("dough"):
            fresh, cookable, kcal = 48, True, 150
        loot_entries = [("kitchen", 0.8), ("store", 1.0), ("counter", 0.6), ("office", 0.2)]
    elif sub == "meal":
        kcal, fresh, stack, weight = 550, 24, 2, 0.4
        shape, colors = ["bowl"], ["#E8E6E0", "#C8A06A"]
        if c.has("burger"):
            shape, colors = ["burger"], ["#D9A55A", "#7A3A2A", "#6BA83A"]
        elif c.has("pizza"):
            shape, colors = ["pizza"], ["#D9A55A", "#C8382A", "#E8C04A"]
            if c.has("whole"):
                p, kcal, weight = {"slice": 0}, 2000, 1.0
            else:
                p = {"slice": 1}
        elif c.has("sandwich"):
            shape, colors = ["sandwich"], ["#EDD9B0", "#6BA83A", "#C8685A"]
        elif c.has("taco", "burrito", "wrap"):
            shape, colors = ["wrap", "sandwich"], ["#E8C88E", "#6BA83A"]
        elif c.has("fries", "dots", "rings"):
            shape, colors = ["packet", "box"], ["#C8382A", "#E8C04A"]
        elif c.has("ramen", "noodle"):
            shape, colors = ["noodles", "bowl"], ["#E8E6E0", "#E8D08E"]
        elif c.has("pot", "pan", "bucket"):
            shape, colors, stack, weight = (["pot"] if c.has("pot", "bucket") else ["pan"]), ["#5E6166", "#5E6166", "#5E6166", "#B07A3A"], 1, 1.6
            p = {"fill": 0.7}
        elif c.has("perogies", "dumpling", "onigiri", "maki"):
            shape, colors = ["dumpling"], ["#EDE6D8"]
        elif c.has("tv", "dinner"):
            shape, colors = ["tray", "box"], ["#8A8F96", "#C8A06A"]
        if c.has("frozen"):
            fresh, cookable = 72, True
        if c.has("recipe", "craft", "shell", "buns"):
            fresh = 48
        loot_entries = [("fridge", 0.6), ("kitchen", 0.4)]
    elif sub == "grain" or sub == "preserved" or sub == "beverage_ingredient":
        kcal, fresh, stack, weight = 300, 0, 4, 0.5
        shape, colors = ["sack", "packet"], ["#EDE6D8", "#C9A26B"]
        if c.has("sheaf", "tuft", "lemon_grass", "hemp", "bundle", "hops", "lavender", "marigold", "basil", "chives", "cilantro", "oregano", "parsley", "rosemary", "sage", "thyme", "chamomile", "petals"):
            shape, colors, kcal, stack, weight = ["herb"], ["#B9A65A" if c.has("sheaf", "tuft", "hay") else "#4E7A3A"], 20, 10, 0.05
            if c.has("lavender", "rose", "marigold"):
                colors = ["#4E7A3A", "#9E8EC9" if c.has("lavender") else "#E8A63A"]
        elif c.has("beans", "peas", "soybeans", "chickpeas", "lentils", "split", "capers", "kidney"):
            shape, colors = ["nuts", "packet"], [pick(c.key, ["#6B4A2E", "#C9A26B", "#6B9A3A"])]
        elif c.has("pickles", "pickled", "ginger", "apricots"):
            shape, colors = ["jar"], ["#9FC4C8", "#C8B06A", "#B8BCC2", "#7A9A3A"]
        elif c.has("jerky"):
            shape, colors, kcal, stack = ["bacon"], ["#6B3A2A"], 250, 10
        elif c.has("coffee", "cocoa", "teabag", "tea"):
            shape, colors, stack, weight = ["packet", "box"], ["#5A3A24", "#C9A26B"], 10, 0.1
        elif c.has("cone"):
            shape, colors = ["cone"], ["#D9A55A", "#F2E8D8"]
            if c.has("icecream"):
                fresh = 2
        elif c.has("cereal", "macaroni", "oats", "crispy"):
            shape, colors = ["box", "packet"], [pick(c.key, ["#E2B93B", "#B03A2E", "#2E5E9E"]), "#EDE6D8"]
        if c.has("rice_vinegar"):
            shape = ["bottle"]
        cookable = c.has("rice", "macaroni", "oats", "beans", "lentils", "peas", "chickpeas", "split", "kidney", "soybeans")
        loot_entries = [("kitchen", 1.0), ("store", 0.6)]
        if c.has("sheaf", "tuft"):
            loot_entries = [("barn", 1.0)]
    elif sub == "herb":
        kcal, fresh, stack, weight = 10, 96, 10, 0.03
        shape, colors = ["herb"], ["#4E7A3A", color_of(c.tokens, "#E8E6E0")]
        if c.has("garlic"):
            shape, colors = ["onion"], ["#EDE6D8"]
            p = {"garlic": 1}
        if c.has("powdered"):
            shape, colors, fresh = ["jar", "packet"], ["#EDE6D8"], 0
        loot_entries = [("kitchen", 0.5), ("barn", 0.4)]
    elif sub == "insect":
        kcal, fresh, stack, weight, unsafe, cookable = 25, 48, 20, 0.01, True, True
        shape, colors = ["grub"], [pick(c.key, ["#E8D8B0", "#5A3A24", "#3E5A2A", "#8A6A4A"])]
        if c.has("gummy"):
            shape, colors, unsafe, cookable, fresh = ["packet"], ["#E8586B", "#E8C04A"], False, False, 0
        loot_entries = [("barn", 0.3)]
    elif sub == "condiment":
        kcal, fresh, stack, weight = 120, 0, 4, 0.3
        shape, colors = ["bottle", "jar"], [color_of(c.tokens, pick(c.key, ["#C8382A", "#E2B93B", "#5A3A24", "#EDE6D8"])), "#EDE6D8"]
        p = {"h": 0.18, "r": 0.03}
        if c.has("salt", "pepper", "seasoning", "yeast", "soda", "bouillon", "mix", "cinnamon", "powder", "basil", "oregano"):
            shape, stack, weight, kcal = ["packet", "jar"], 10, 0.08, 10
            colors = ["#EDE6D8", "#5A3A24" if c.has("pepper", "cinnamon") else "#3E7B3A"]
        elif c.has("jam", "marmalade", "mayonnaise", "dip", "salsa", "guacamole", "lard", "gravy", "remoulade", "wasabi", "marinara"):
            shape = ["jar"]
        elif c.has("oil", "vinegar", "sauce", "hotsauce", "soysauce", "ketchup", "mustard"):
            shape = ["bottle"]
            p = {"h": 0.2, "r": 0.03, "glass": 1 if c.has("oil", "vinegar", "balsamic") else 0}
        loot_entries = [("kitchen", 1.0), ("store", 0.4), ("counter", 0.3)]
    elif sub == "dairy":
        kcal, fresh, stack, weight = 250, 120, 4, 0.3
        shape, colors = ["cheese"], ["#E8C04A"]
        if c.has("butter", "margarine"):
            shape, colors = ["cheese"], ["#F2E08A"]
            p = {"block": 1}
        elif c.has("icecream", "ice", "cream"):
            shape, colors, fresh = (["ice_pop"] if c.has("sandwich", "pop") else ["box", "carton"]), ["#F2E8D8", "#5A3A24"], 4
        elif c.has("yoghurt", "sour", "dip", "peanut"):
            shape, colors = ["jar", "cup"], ["#F2EEE6", "#3E7BB8"]
        elif c.has("macandcheese", "powdered", "box"):
            shape, colors, fresh = ["box", "packet"], ["#2E5E9E", "#E8C04A"], 0
        loot_entries = [("fridge", 1.0), ("store", 0.3)]
    else:
        shape, colors = ["packet", "box"], [color_of(c.tokens, "#C9A26B")]
        loot_entries = [("kitchen", 0.6), ("store", 0.4)]

    if c.has("frozen"):
        cookable = True
    if fresh == 0 and c.has("rotten"):
        fresh = 1
    if c.key in MEAL_IN:
        returns, servings = MEAL_IN[c.key]
        kcal, stack = 500 * servings, 1
        weight = VESSEL_WEIGHT[returns] + 0.4 * servings
        if any(w in c.key for w in HOT_DISHES):
            warmth = 6
    elif c.key in PREP_IN:
        returns, stack = PREP_IN[c.key], 1
        weight = VESSEL_WEIGHT[returns] + 0.4
    elif c.key in ("pie_whole", "pie_whole_sweet"):
        kcal, weight, stack = 2400, 1.3, 1  # a whole pie cuts into six slices
    hunger = round(kcal / 8.0, 1)
    item_ = item(c, cat, vary(c.key, weight), stack=stack, color=colors[0] if colors else "#C9A26B",
                 desc=food_desc(c, fresh, cookable, unsafe), tags=["food"], handling="light")
    item_["food"] = {
        "calories": round(vary(c.key, kcal, 0.12)), "hunger": round(hunger), "thirst": thirst, "freshHours": fresh,
        "cookable": cookable or unsafe, "unsafeRaw": unsafe, "cookMinutes": cookmin, "returns": returns, "group": group,
    }
    if warmth:
        item_["food"]["warmth"] = warmth
    if catch:
        item_["tags"] = sorted(set(item_["tags"]) | {"catch"})
        item_["description"] += " Caught with a rod or a net."
    if c.key in BAIT_FOODS:
        item_["tackle"] = {"role": "bait", "bonus": BAIT_FOODS[c.key]}
        item_["description"] += " Good bait for fishing."
    if sealed:
        item_["food"]["sealed"] = True
        item_["description"] += " Sealed: open it with a can opener or a knife."
    if c.key in MEAL_IN or c.key in PREP_IN:
        vessel = MEAL_IN[c.key][0] if c.key in MEAL_IN else PREP_IN[c.key]
        if c.key in MEAL_IN:
            servings = MEAL_IN[c.key][1]
            kept = display_name(vessel, "cookware").lower()
            item_["description"] += (f" {servings} servings; serve it into bowls, or eat it all and keep the {kept}." if servings > 1
                                     else f" The {kept} is kept when it is eaten.")
        inside = dish_colour(c.key)
        if vessel in ("pan", "pan_forged", "griddle_pan"):
            item_["art"] = art(["pan_meal", "pan"], ["#3A3A3C", "#1E1E1E", inside])
        elif vessel == "saucepan":
            item_["art"] = art(["saucepan", "pot"], ["#B8BCC2", "#1E1E1E", inside], fill=0.7)
        elif vessel in ("pot", "pot_forged"):
            item_["art"] = art(["pot"], ["#5E6166", "#2B2B2B", "#5E6166", inside], fill=0.7)
        elif vessel == "bucket":
            item_["art"] = art(["bucket", "pot"], ["#9AA3AB", "#5D6166", inside], fill=0.75)
        elif vessel in ("bowl", "clay_bowl") and "ramen" not in c.key:
            item_["art"] = art(["bowl"], ["#E8E6E0" if vessel == "bowl" else "#B0623A", inside], fill=1)
        elif vessel == "muffin_tray":
            item_["art"] = art(["muffin_tray"], ["#8A8F96", "#5E6166", inside], fill=1)
        else:
            item_["art"] = art(shape, colors, **p)
    elif shape and shape[0] == "bowl":
        inside = dish_colour(c.key)
        item_["art"] = art(shape, [colors[0], inside if inside != "#B07A3A" or len(colors) < 2 else colors[1]], **dict(p, fill=1))
    else:
        item_["art"] = art(shape, colors, **p)
    item_["loot"] = loot(*loot_entries)
    return item_, ["food"]


# Whole fish a cast can bring in, and what each weighs (kg): panfish are light and common, big river fish rare.
FISH_KG = {"bait_fish": 0.05, "crayfish": 0.05, "green_sunfish": 0.15, "bluegill": 0.2, "redear_sunfish": 0.25, "yellow_perch": 0.3,
           "black_crappie": 0.4, "white_crappie": 0.4, "white_bass": 0.7, "sauger": 0.8, "spotted_bass": 1.0, "smallmouth_bass": 1.2,
           "walleye": 1.4, "largemouth_bass": 1.6, "freshwater_drum": 1.8, "channel_catfish": 2.2, "striped_bass": 3.5, "salmon": 3.5,
           "flathead_catfish": 4.5, "blue_catfish": 5.0, "muskellunge": 6.0, "alligator_gar": 7.0, "paddlefish": 9.0}

# Food that also baits a hook (the chance it adds to a cast).
BAIT_FOODS = {"worm": 0.15, "bait_fish": 0.18}

DISH_COLOURS = [("fruit", "#D8503A"), ("omelette", "#E8C04A"), ("vegetables", "#8A9A4A"), ("salad", "#6BA83A"), ("pasta", "#E8D08E"),
                ("rice", "#F0EAD8"), ("soup", "#C8782A"), ("bean", "#7A4A2A"), ("cereal", "#D8B878"), ("stew", "#8A5A2E"),
                ("biscuit", "#E8D0A0"), ("muffin", "#EDE0C0"), ("oat", "#D8C8A0"), ("caviar", "#1E1E22"),
                ("tofu", "#E8DCB8")]


def dish_colour(key):
    """The colour of what a pot, pan, bowl or tray holds, from the dish's name."""
    return next((colour for word, colour in DISH_COLOURS if word in key), "#B07A3A")


def food_desc(c, fresh, cookable, unsafe):
    keep = "Keeps for a long time." if fresh == 0 else ("Spoils within a day." if fresh <= 24 else ("Keeps a few days." if fresh <= 168 else "Keeps for a couple of weeks."))
    cook = " Cook it before eating." if unsafe else (" Better cooked." if cookable else "")
    return f"{c.name}. {keep}{cook}"


# ----------------------------------------------------------------------------------------------- drink

DRINK_FLUID = [
    (("whiskey", "scotch", "vodka", "gin", "rum", "tequila", "brandy", "liqueur", "liquer", "curacao", "bitters", "port", "sherry", "vermouth", "coffee_liqueur"), "spirits", 750),
    (("wine", "champagne", "cider"), "wine", 750), (("beer",), "beer", 500), (("milk",), "milk", 1000),
    (("juice", "fruitpunch", "lemonade", "grenadine"), "fruit_juice", 1000), (("pop", "soda", "syrup"), "soda", 500),
    (("hot", "drink", "tea"), "coffee", 300), (("water",), "water", 1000),
]


def drink(c):
    fluid, cap = "water", 500
    for words, f, ml in DRINK_FLUID:
        if c.has(*words) or any(("_" + w) in ("_" + c.key) for w in words):
            fluid, cap = f, ml
            break
    if c.has("tea"):
        fluid = "tea"
    shape, colors, p = ["bottle"], ["#2E5E2A", "#E8E6E0", "#B8BCC2", "#D9A55A"], {"glass": 1}
    weight = 0.4
    if c.has("can") or c.sub == "soft_drink" and not c.has("bottle"):
        shape, colors, cap, p = ["drink_can", "can"], [color_of(c.tokens, pick(c.key, ["#B03A2E", "#2E5E9E", "#3E7B3A", "#E2B93B"])), "#EDE6D8"], 330, {}
        weight = 0.05
    elif c.has("box", "boxed", "carton", "personalsized") or fluid in ("milk", "fruit_juice"):
        shape, colors, p = ["carton", "box"], ["#EDE6D8", color_of(c.tokens, "#3E7BB8")], {}
        weight = 0.06
        if c.has("box") and c.has("juice"):
            cap = 200
    elif c.sub == "hot_drink":
        shape, colors, cap, p = ["mug", "cup"], ["#E8E6E0", "#B03A2E", "#B8BCC2", "#5A3A24"], 300, {"fill": 0.8}
        weight = 0.3
    elif c.sub == "water" and c.has("pot", "saucepan"):
        shape, colors, cap = ["pot"], ["#5E6166", "#5E6166", "#5E6166", "#9FC4E0"], 2000
        weight = 1.2
    elif fluid in ("spirits", "wine", "beer"):
        colors = ["#3E5A2A" if fluid == "wine" else "#8E5A2A", "#E8E6E0", "#B8BCC2", "#7A2E3A" if fluid == "wine" else "#C98A3A"]
    else:
        colors = ["#9FC4E0", "#E8E6E0", "#2E5E9E", "#9FC4E0"]
        p = {"glass": 0}
    it = item(c, "FoodMedicine", weight, color=colors[0], desc=f"{c.name}. Drink it, or pour it out to use the container.",
              tags=["drink"], handling="light")
    accepts = ["water", "drink"]
    it["fluid"] = {"capacityMl": cap, "accepts": accepts, "sipMl": 250, "heatproof": c.has("pot", "saucepan"),
                   "startsWith": fluid, "startsMl": cap}
    p.setdefault("fill", 0.8)
    it["art"] = art(shape, colors, **p)
    lt = [("fridge", 1.0), ("store", 0.8), ("kitchen", 0.4), ("counter", 0.4)]
    if fluid in ("spirits", "wine"):
        lt = [("kitchen", 0.5), ("store", 0.6), ("study", 0.2)]
    it["loot"] = loot(*lt)
    return it, ["fluid"]


# ----------------------------------------------------------------------------------------------- cookware

VESSELS = [
    (("bucket",), "bucket", 10000, 1.2, True), (("saucepan",), "saucepan", 2000, 1.0, True), (("pot",), "pot", 3000, 1.4, True),
    (("kettle",), "kettle", 1700, 1.0, True), (("canteen",), "canteen", 1000, 0.4, False),
    (("mug", "mugl", "teacup", "cup"), "mug", 330, 0.3, True), (("bowl",), "bowl", 500, 0.35, True), (("goblet",), "glass", 250, 0.3, False),
    (("flask",), "flask", 250, 0.25, False),
    (("jar", "jug"), "jar", 750, 0.4, False), (("glass", "tumbler", "champagne", "wine"), "glass", 300, 0.25, False),
    (("bottle", "sportsbottle", "feeding"), "bottle", 750, 0.2, False), (("pan",), "pan", 800, 1.0, True),
]


def cookware(c):
    if c.sub in ("knife",) or c.has("cleaver"):
        return weapon_like(c, "knife", ToolDefaults("Knife", 9, 0.5, "Stab"), family_loot=[("kitchen", 1.0), ("counter", 0.3)])
    if c.key == "ice_pick":
        return weapon_like(c, "awl", ToolDefaults("Weapon", 8, 0.45, "Stab", rng=1.4), family_loot=[("kitchen", 0.6), ("counter", 0.2)], weight=0.15,
                           desc=f"{c.name}. A slim steel spike for breaking ice; a stabbing weapon in a pinch.")
    if c.key == "jar_lid":
        return plain(c, "Processed", ["coin"], ["#8A8F96"], 0.03, 20, f"{c.name}. A thin steel lid. Twenty of them, hammered flat, give a piece of scrap metal.",
                     [("kitchen", 0.6), ("store", 0.2)], art_p={"r": 0.035, "h": 0.008, "count": 1})
    if c.key == "beer_pack":
        return plain(c, "FoodMedicine", ["drink_can"], ["#C8A040", "#2E5E9E"], 2.1, 1, f"{c.name}. Six cans of beer; open the pack for them.",
                     [("store", 0.6), ("kitchen", 0.3), ("counter", 0.2)])
    if (c.sub == "fluid_container" or c.has("bowl", "mug", "cup", "glass", "jar", "kettle", "bucket", "canteen", "bottle", "pot", "goblet", "flask", "saucepan")) \
            and not c.has("opener"):
        for words, shape, cap, weight, heat in VESSELS:
            if c.has(*words) or any(w in c.key for w in words):
                break
        else:
            shape, cap, weight, heat = "jar", 500, 0.3, False
        accepts = ["water", "drink"]
        start = ""
        if c.has("bleach", "cleaning"):
            accepts, start, shape = ["chemical", "water"], "bleach", "jug"
        elif c.has("paint", "paintbucket", "plaster", "cement", "concrete", "wallpaper", "paste"):
            accepts, shape, start = ["paint", "water"], "bucket", ""
        elif c.has("beer", "vinegar", "mayonnaise", "remoulade"):
            start = {"beer": "beer", "vinegar": "vinegar"}.get(next((w for w in ("beer", "vinegar") if c.has(w)), ""), "")
        holds = ("Not for drinking; emptied, it holds water." if start == "bleach" else "A wet mix for building." if c.has("cement", "concrete") else
                 "Holds paint or water." if "paint" in accepts else "Holds water and other drinks; fill it at a water source.")
        mat = "clay" if c.has("clay", "ceramic") else ("metal" if c.has("metal", "copper", "silver", "gold", "kettle", "pot", "canteen", "bucket", "flask") else
                                                       "wood" if c.has("wood", "wooden") else "")
        colors = [color_of(c.tokens, {"clay": "#B0623A", "metal": "#8A8F96"}.get(mat, pick(c.key, ["#E8E6E0", "#2E5E9E", "#B03A2E", "#3E7B3A"]))), "#E8E6E0", "#5E6166", "#9FC4E0"]
        it = item(c, "Tool", vary(c.key, weight), color=colors[0], desc=f"{c.name}. {holds}",
                  tags=["vessel"], handling="light", material=mat)
        it["fluid"] = {"capacityMl": cap, "accepts": accepts, "sipMl": 250, "heatproof": heat, "startsWith": start, "startsMl": cap if start else 0}
        it["art"] = art([shape, "jar"], colors, fill=0.0 if not start else 0.8)
        it["loot"] = loot(("kitchen", 1.0), ("store", 0.3), ("general", 0.2))
        acts = KITCHEN_TOOLS.get(c.key, [])
        if acts:
            # A cooking pot: it holds water, and at a fire it boils; heavy enough to swing.
            it["tool"] = tool_stats("Weapon", 8, 1.0, "Bash", knock=0.6, actions=acts)
            it["description"] = f"{c.name}. Holds water and {kitchen_words(acts)}; heavy enough to swing in a pinch."
            it["tags"] = sorted(set(it["tags"]) | {"cookware"})
            return it, ["fluid", "melee"] + [f"tool:{a}" for a in acts]
        return it, ["fluid"]
    if c.sub == "pan" or c.has("tray", "pan", "griddle"):
        acts = KITCHEN_TOOLS.get(c.key, [])
        use = f"Cookware: it {kitchen_words(acts)}" if acts else "Cookware for muffins and biscuits"
        it = item(c, "Tool", vary(c.key, 1.0), color="#3A3A3E", desc=f"{c.name}. {use}; heavy enough to swing in a pinch.",
                  tags=["cookware"], handling="fist", durability=200)
        it["tool"] = tool_stats("Weapon", 9, 0.9, "Bash", knock=0.6, actions=acts)
        if c.has("muffin"):
            it["art"] = art(["muffin_tray", "tray"], ["#8A8F96", "#5E6166"])
        elif c.has("roasting"):
            it["art"] = art(["tray"], ["#3A3A3E"], h=0.075, w=0.4, d=0.28)
        elif c.has("baking") and c.has("pan"):
            it["art"] = art(["tray"], ["#5E6166"], h=0.05, w=0.33, d=0.23)
        else:
            it["art"] = art(["pan"] if not c.has("tray", "muffin", "baking") else ["tray", "pan"], ["#3A3A3E", "#2B2B2B"])
        it["loot"] = loot(("kitchen", 1.0))
        return it, ["melee"] + [f"tool:{a}" for a in acts]
    if c.sub == "storage_container" or c.has("cooler", "lunchbox", "cookie_jar", "box_of_jars"):
        return bag_like(c, slots=8 if c.has("cooler") else 4, maxw=10 if c.has("cooler") else 3, shape=["cooler"] if c.has("cooler") else ["jar"] if c.has("cookie_jar") else ["crate"] if c.has("box_of_jars") else ["lunchbox"] if c.has("lunchbox") else ["box"])
    # utensils, cutlery, small kitchen tools
    shape = ["utensil"]
    for words, s in ((("fork", "carving"), "fork"), (("spoon", "spork", "ladle"), "spoon"), (("whisk",), "whisk"), (("rolling",), "rolling_pin"),
                     (("spatula", "brush", "basting", "grill"), "spatula"), (("tongs",), "tongs"), (("grater",), "grater"),
                     (("corkscrew",), "corkscrew"), (("bottle",), "bottle_opener"), (("opener", "p38"), "can_opener"), (("skewers",), "skewers"),
                     (("chopsticks",), "chopsticks"), (("ladle",), "ladle"), (("cutting", "board"), "tray"), (("plate",), "plate"),
                     (("strainer",), "strainer"), (("timer",), "timer"), (("mitt",), "oven_mitt"), (("cutter",), "pizza_cutter"), (("knife",), "knife"),
                     (("umbrella",), "umbrella"), (("pierced",), "plank")):
        if c.has(*words) or any(w in c.key for w in words):
            shape = [s]
            break
    if c.has("ladle"):
        shape = ["ladle"]
    if c.has("basting"):
        shape = ["basting_brush", "spatula"]
    wood = c.has("wooden", "chopsticks", "rolling", "cutting", "pierced")
    plastic = c.has("plastic")
    color = "#9C7048" if wood else ("#E8E6E0" if plastic else "#C9CDD2")
    actions = KITCHEN_TOOLS.get(c.key, [])
    desc = f"{c.name}. A kitchen tool: it {kitchen_words(actions)}." if actions else f"{c.name}. A kitchen tool."
    it = item(c, "Tool", vary(c.key, 0.12), stack=1 if "open_can" in actions else 4, color=color, desc=desc,
              tags=["utensil"], handling="light", material="wood" if wood else ("plastic" if plastic else "metal"))
    it["art"] = art(shape, [color, "#2B2B2B"]) if shape != ["umbrella"] else art(shape, ["#E2577A", "#E3CFA4"], l=0.2)
    it["loot"] = loot(("kitchen", 1.0), ("counter", 0.3))
    needs = []
    if actions:
        # No blade or weight to fight with: the tool's only use is its kitchen action.
        it["tool"] = tool_stats("None", 0, 0.8, "Auto", rng=1.0, actions=actions)
        needs = [f"tool:{a}" for a in actions]
    kind = "tableware" if c.has("corkscrew") or "bottle_opener" in c.key else comfort_kind(c)
    if kind == "tableware":
        needs += as_comfort(it, kind)
    return it, (needs or ["material"])


# ----------------------------------------------------------------------------------------------- tools & weapons

class ToolDefaults:
    def __init__(self, type_, dmg, cooldown, swing, rng=1.8, two=False, gather=1.0, knock=0.4, crit=0.05, actions=()):
        self.type, self.dmg, self.cooldown, self.swing, self.rng = type_, dmg, cooldown, swing, rng
        self.two, self.gather, self.knock, self.crit, self.actions = two, gather, knock, crit, list(actions)


# How hard each way of striking hits against the base damage (two-handed, one-handed); the game's classes are in MeleeRules.
CLASS_DAMAGE = {"Stab": (1.25, 1.25), "Thrust": (1.35, 1.35), "Slash": (1.85, 1.5), "Chop": (1.6, 1.6), "Bash": (1.2, 1.35), "Heavy": (1.8, 1.55)}


def swing_of(type_, swing, two):
    """The swing the game uses when it is Auto (ToolStats.EffectiveSwing)."""
    if swing != "Auto":
        return swing
    if type_ in ("Axe", "Pickaxe"):
        return "Heavy" if two else "Chop"
    if type_ == "Hammer":
        return "Heavy" if two else "Bash"
    if type_ == "Knife":
        return "Stab"
    return "Heavy" if two else "Slash"


def tool_stats(type_, dmg, cooldown, swing, rng=1.8, two=False, gather=1.0, knock=0.4, crit=0.05, actions=()):
    hits = dmg * CLASS_DAMAGE[swing_of(type_, swing, two)][0 if two else 1]
    s = {"type": type_, "damage": round(hits, 1), "cooldown": round(cooldown, 2), "range": round(rng, 2), "swing": swing,
         "twoHanded": two, "knockback": round(knock, 2), "critChance": round(crit, 3), "staminaCost": round(4 + dmg * 0.45, 1),
         "wearPerUse": 1}
    if type_ in ("Axe", "Pickaxe"):
        s["gatherPower"] = round(gather, 2)
    if actions:
        s["actions"] = list(actions)
    return s


# Shapes with an edge a whetstone or file can bring back (GameSession.Sharpen).
EDGED = {"axe", "knife", "machete", "sword", "spear", "scythe", "sickle", "hoe", "cleaver", "stone_tool", "saw"}


def weapon_like(c, shape, d, family_loot, weight=None, desc=None, extra_needs=(), length=None):
    nails = c.has("nails", "spike", "spiked", "railspike", "barbed", "bolts", "sawblade", "can", "sheet", "brake", "rake", "fork", "spade")
    dmg = d.dmg + (3 if nails else 0)
    dmg = vary(c.key, dmg, 0.1, "dmg")
    w = weight if weight is not None else (2.4 if d.two else 1.0)
    dur = int(vary(c.key, 120 if c.has("broken", "crude", "improvised", "glass", "shiv", "smashed") else 400, 0.2, "dur"))
    it = item(c, "Tool", vary(c.key, w, 0.15, "w"), color="#8A8F96", durability=dur,
              desc=desc or f"{c.name}. A melee weapon ({swing_of(d.type, d.swing, d.two).lower()}).", tags=["weapon"],
              handling="two_hand" if d.two else "one_hand")
    it["tool"] = tool_stats(d.type, dmg, d.cooldown, d.swing, d.rng, d.two, d.gather, d.knock + (0.1 if nails else 0), d.crit, d.actions)
    p = {"nails": 1} if nails and shape in ("bat", "club", "plank_weapon", "bowling_pin") else {}
    if shape == "plunger" and c.has("barbed", "wire"):
        p["wire"] = 1
    if length:
        p["l"] = length
    colors = {"bat": ["#C9A26B", "#2B2B2B", "#8A8F96"], "club": ["#8E6A44", "", "#8A8F96"], "plank_weapon": ["#C9A26B", "", "#8A8F96"],
              "knife": ["#C9CDD2", "#2B2B2B"], "sword": ["#C9CDD2", "#3B2A1E", "#C9A227"], "spear": ["#8A8F96", "#9C7048", "#D9C29A"],
              "pipe_weapon": ["#6A6E73"], "axe": ["#4A4D52", "#B08A5A", "#C9CDD2"]}.get(shape, [])
    if c.has("bone", "jawbone"):
        colors = ["#E3D9C1", "#C9B99A"]
    it["art"] = art([shape], colors, **p)
    if shape in EDGED:
        it["tags"] = sorted(set(it["tags"]) | {"edged"})
    it["loot"] = loot(*family_loot)
    needs = ["melee"] + [f"tool:{a}" for a in d.actions if a not in TOOL_ACTIONS_IMPLEMENTED or a in TOOL_ACTIONS_EVIDENCED] + list(extra_needs)
    # Only tools some resource node takes (trees, rock and ore, scrap) harvest; a knife is a weapon here.
    if d.type in ("Axe", "Pickaxe", "Hammer"):
        needs.append("harvest")
    return it, needs


def melee(c):
    s = c.sub
    L = [("workshop", 0.6), ("general", 0.4)]
    if s == "axe" or c.has("axe", "hatchet"):
        two = not c.has("hatchet", "hand", "cleaver", "jawbone")
        return weapon_like(c, "axe", ToolDefaults("Axe", 17 if two else 12, 1.1 if two else 0.85, "Auto", 2.0 if two else 1.8, two, 1.4 if two else 1.0, 0.6),
                           [("workshop", 0.6), ("toolbox", 0.3), ("barn", 0.5)], length=0.85 if two else 0.4)
    if s == "knife" or c.has("knife", "shiv", "dagger", "scissors", "cleaver"):
        return weapon_like(c, "knife", ToolDefaults("Knife", 9, 0.45, "Stab", 1.5, crit=0.12),
                           [("kitchen", 0.6), ("general", 0.3), ("workshop", 0.3)], weight=0.3, length=0.32 if c.has("long", "hunting", "fighting") else 0.24)
    if s == "spear" or c.has("spear"):
        return weapon_like(c, "spear", ToolDefaults("Weapon", 14, 1.0, "Thrust", 2.6, True, knock=0.3, crit=0.08), [("barn", 0.4), ("general", 0.2)], weight=1.4)
    if s == "sword" or c.has("sword", "katana"):
        return weapon_like(c, "sword", ToolDefaults("Weapon", 18, 0.9, "Slash", 2.1, True, knock=0.4, crit=0.1), [("study", 0.2), ("general", 0.1)], weight=1.3,
                           length=1.0 if not c.has("short", "crude") else 0.7)
    if s == "machete" or c.has("machete"):
        return weapon_like(c, "machete", ToolDefaults("Weapon", 15, 0.75, "Slash", 1.9, crit=0.08), L, weight=0.7)
    if s == "pipe" or c.has("pipe", "bar", "rod", "bell"):
        return weapon_like(c, "pipe_weapon", ToolDefaults("Weapon", 13, 0.95, "Bash", 2.0, knock=0.6), [("workshop", 0.8), ("general", 0.2)], weight=1.8)
    if s == "bat" or c.has("bat"):
        return weapon_like(c, "bat", ToolDefaults("Weapon", 14, 0.95, "Bash", 2.1, True, knock=0.8), [("wardrobe", 0.3), ("general", 0.4), ("store", 0.2)], weight=1.0,
                           length=0.84 if not c.has("short") else 0.55)
    if s == "sports" or c.has("racket", "cue", "poolcue"):
        shape = "cue" if c.has("cue", "poolcue") else "golf_club"
        return weapon_like(c, shape, ToolDefaults("Weapon", 8, 0.8, "Bash", 2.0, knock=0.4), [("general", 0.4), ("wardrobe", 0.3)], weight=0.6)
    if s == "polearm_tool" or c.has("broom", "mop", "rake", "shovel"):
        shape = "broom" if c.has("broom") else ("mop" if c.has("mop") else ("rake" if c.has("rake") else "shovel"))
        return weapon_like(c, shape, ToolDefaults("Weapon", 8, 1.0, "Thrust", 2.4, True, knock=0.6), [("general", 0.5), ("workshop", 0.4)], weight=1.2)
    if c.has("golfclub", "golf"):
        return weapon_like(c, "golf_club", ToolDefaults("Weapon", 12, 0.85, "Bash", 2.0, knock=0.6), [("general", 0.3), ("wardrobe", 0.2)], weight=0.4)
    if c.has("hockey", "la_crosse", "crosse"):
        return weapon_like(c, "hockey_stick", ToolDefaults("Weapon", 10, 0.85, "Bash", 2.2, True, knock=0.6), [("general", 0.3), ("wardrobe", 0.2)], weight=0.6)
    if c.has("nightstick", "baton"):
        return weapon_like(c, "baton", ToolDefaults("Weapon", 11, 0.7, "Bash", 1.8, knock=0.5), [("office", 0.2), ("general", 0.2)], weight=0.6)
    if c.has("mace", "morningstar", "maul"):
        return weapon_like(c, "mace", ToolDefaults("Weapon", 16, 1.1, "Heavy", 2.0, c.has("long", "maul"), knock=0.9), [("workshop", 0.3)], weight=2.2)
    if c.has("plank"):
        return weapon_like(c, "plank_weapon", ToolDefaults("Weapon", 9, 1.0, "Bash", 2.0, True, knock=0.6), [("workshop", 0.5), ("general", 0.3)], weight=1.2)
    if c.has("pen", "pencil", "letter", "opener", "gavel", "nameplate", "bowling", "dumb", "toothbrush", "handle", "sapling", "stone", "flint", "bottle", "umbrella", "plunger"):
        shape = {"pencil": "pencil", "pen": "pen", "letter": "knife", "opener": "knife", "gavel": "mallet", "nameplate": "nameplate", "bowling": "bowling_pin",
                 "dumb": "dumbbell", "toothbrush": "toothbrush", "handle": "club", "sapling": "club", "stone": "stone_tool", "flint": "stone_tool",
                 "bottle": "bottle", "umbrella": "umbrella", "plunger": "plunger"}
        sh = next((v for k, v in shape.items() if c.has(k) or k in c.key), "club")
        return weapon_like(c, sh, ToolDefaults("Weapon", 6, 0.7, "Stab" if sh in ("awl", "knife") else "Bash", 1.6, knock=0.3), [("office", 0.3), ("general", 0.4)], weight=0.4)
    # clubs, branches, sticks, table legs, broken things
    two = c.has("long", "large", "field", "ice", "plank")
    broken = c.sub == "broken" or c.has("neck", "broken")
    return weapon_like(c, "club", ToolDefaults("Weapon", 7 if broken else 11, 0.85, "Bash", 2.0 if two else 1.8, two, knock=0.6),
                       [("general", 0.4), ("workshop", 0.4), ("barn", 0.3)], weight=1.0 if not two else 1.8)


TOOLS = [
    (("sledgehammer",), "sledgehammer", ToolDefaults("Hammer", 18, 1.3, "Heavy", 2.0, True, knock=1.0), 5.0),
    (("mallet",), "mallet", ToolDefaults("Hammer", 8, 0.8, "Bash"), 0.6),
    (("hammer",), "hammer", ToolDefaults("Hammer", 10, 0.75, "Bash"), 0.7),
    (("ice_axe", "pick"), "pickaxe", ToolDefaults("Pickaxe", 14, 1.1, "Auto", 2.0, True, 1.2), 2.6),
    (("axe",), "axe", ToolDefaults("Axe", 14, 0.95, "Auto", 1.9, False, 1.1), 1.4),
    (("saw",), "saw", ToolDefaults("Weapon", 6, 0.8, "Slash", actions=("saw",)), 0.6),
    (("snow_shovel",), "shovel", ToolDefaults("Weapon", 11, 1.0, "Bash", 2.2, True, knock=0.8, actions=("dig",)), 2.0),
    (("shovel", "spade", "entrenching"), "shovel", ToolDefaults("Weapon", 11, 1.0, "Bash", 2.2, True, knock=0.8, actions=("dig",)), 2.0),
    (("trowel",), "trowel", ToolDefaults("Weapon", 4, 0.6, "Stab", actions=("plaster",)), 0.3),
    (("crowbar",), "crowbar", ToolDefaults("Weapon", 13, 0.9, "Bash", 2.0, knock=0.7, actions=("pry",)), 2.0),
    (("bolt_cutters",), "bolt_cutters", ToolDefaults("Weapon", 8, 0.9, "Bash", actions=("cut_lock",)), 2.0),
    (("screwdriver",), "screwdriver", ToolDefaults("Weapon", 5, 0.5, "Stab", actions=("screw",)), 0.15),
    (("snips",), "pliers", ToolDefaults("Weapon", 4, 0.6, "Bash", actions=("snip",)), 0.3),
    (("clay_tool",), "clay_tool", ToolDefaults("Weapon", 2, 0.5, "Stab", actions=("shape",)), 0.1),
    (("fleshing",), "fleshing_tool", ToolDefaults("Weapon", 5, 0.7, "Slash", actions=("scrape",)), 0.5),
    (("heading_tool",), "heading_tool", ToolDefaults("Weapon", 6, 0.7, "Bash", actions=("heading",)), 0.6),
    (("knapping",), "knapping_tool", ToolDefaults("Weapon", 4, 0.6, "Bash", actions=("knap",)), 0.25),
    (("oil_press",), "oil_press", ToolDefaults("Weapon", 3, 1.0, "Bash", actions=("press",)), 4.0),
    (("spike_puller",), "spike_puller", ToolDefaults("Weapon", 13, 1.0, "Bash", 2.0, True, knock=0.8, actions=("pry",)), 4.5),
    (("draw_plate",), "draw_plate", ToolDefaults("Weapon", 3, 0.7, "Bash", actions=("draw",)), 0.6),
    (("stake",), "stake", ToolDefaults("Weapon", 9, 0.6, "Stab", 1.6, crit=0.1), 0.4),
    (("pliers", "tongs", "vise", "grips"), "pliers", ToolDefaults("Weapon", 4, 0.6, "Bash", actions=("grip",)), 0.3),
    (("pipe_wrench",), "pipe_wrench", ToolDefaults("Weapon", 11, 0.9, "Bash", actions=("wrench",)), 1.4),
    (("wrench", "ratchet"), "wrench", ToolDefaults("Weapon", 7, 0.7, "Bash", actions=("wrench",)), 0.4),
    (("tire_iron",), "lug_wrench", ToolDefaults("Weapon", 10, 0.8, "Bash", actions=("wrench",)), 1.2),
    (("car_jack", "jack"), "car_jack", ToolDefaults("Weapon", 4, 1.2, "Bash", actions=("lift",)), 4.0),
    (("drill",), "drill", ToolDefaults("Weapon", 4, 0.8, "Bash", actions=("drill",)), 1.5),
    (("needle", "knitting", "thimble"), "needle", ToolDefaults("Weapon", 1, 0.5, "Stab", actions=("sew",)), 0.02),
    (("awl", "punch"), "awl", ToolDefaults("Weapon", 4, 0.5, "Stab", actions=("punch",)), 0.1),
    (("whetstone",), "sharpener", ToolDefaults("Weapon", 3, 0.6, "Bash", actions=("sharpen",)), 0.4),
    (("file",), "file", ToolDefaults("Weapon", 3, 0.6, "Stab", actions=("file",)), 0.3),
    (("chisel",), "chisel", ToolDefaults("Weapon", 5, 0.6, "Stab", actions=("carve",)), 0.3),
    (("anvil",), "anvil", ToolDefaults("Weapon", 3, 1.5, "Bash", actions=("smith",)), 40.0),
    (("bellows",), "bellows", ToolDefaults("Weapon", 2, 1.0, "Bash", actions=("stoke",)), 3.0),
    (("hoe",), "hoe", ToolDefaults("Weapon", 9, 1.0, "Chop", 2.2, True, actions=("till",)), 1.5),
    (("rake",), "rake", ToolDefaults("Weapon", 7, 1.0, "Bash", 2.2, True, actions=("rake",)), 1.2),
    (("garden_fork", "hand_fork"), "pitchfork", ToolDefaults("Weapon", 10, 1.0, "Thrust", 2.2, True, actions=("till",)), 1.6),
    (("scythe",), "scythe", ToolDefaults("Weapon", 13, 1.2, "Slash", 2.4, True, actions=("reap",)), 2.0),
    (("shears", "sheep"), "shears", ToolDefaults("Weapon", 5, 0.7, "Stab", actions=("shear",)), 0.8),
    (("measuring", "tape"), "tape_measure", ToolDefaults("Weapon", 1, 0.5, "Bash", actions=("measure",)), 0.2),
    (("compass",), "compass", ToolDefaults("Weapon", 1, 0.5, "Stab", actions=("measure",)), 0.1),
    (("calipers", "caliper"), "calipers", ToolDefaults("Weapon", 1, 0.5, "Stab", actions=("measure",)), 0.1),
    (("multitool",), "multitool", ToolDefaults("Knife", 5, 0.5, "Stab", actions=("screw", "grip")), 0.2),
    (("knife", "handiknife"), "knife", ToolDefaults("Knife", 8, 0.45, "Stab", 1.5, crit=0.1), 0.2),
    (("funnel",), "funnel", ToolDefaults("Weapon", 1, 0.5, "Bash", actions=("pour",)), 0.1),
    (("hose",), "hose", ToolDefaults("Weapon", 1, 0.8, "Bash", actions=("siphon",)), 1.0),
    (("paintbrush", "brush"), "paintbrush", ToolDefaults("Weapon", 1, 0.5, "Bash", actions=("paint",)), 0.1),
    (("chain", "hook"), "tow_chain", ToolDefaults("Weapon", 8, 0.9, "Bash", actions=("tow",)), 3.0),
    (("poker",), "crowbar", ToolDefaults("Weapon", 10, 0.8, "Bash"), 1.0),
    (("loupe",), "magnifier", ToolDefaults("Weapon", 1, 0.5, "Bash", actions=("inspect",)), 0.05),
]


# What a tool's action is for, in words (descriptions only).
ACTION_WORDS = {"saw": "sawing", "sew": "sewing", "punch": "punching holes", "carve": "carving", "smith": "forging on", "grip": "gripping",
                "drill": "drilling", "measure": "measuring", "screw": "driving screws", "inspect": "inspecting gems", "shape": "shaping clay",
                "scrape": "scraping hides", "heading": "heading nails", "knap": "knapping stone", "press": "pressing oil", "draw": "drawing wire",
                "stoke": "blowing a fire hot", "snip": "cutting sheet metal", "grind": "grinding", "sharpen": "sharpening blades", "file": "filing and sharpening",
                "pry": "prying", "cut_lock": "cutting locks", "till": "tilling", "dig": "digging", "reap": "reaping", "wrench": "turning nuts and bolts",
                "lift": "lifting vehicles", "inflate": "pumping tires", "extract": "taking glass out", "suture": "stitching", "lance": "lancing", "examine": "examining", "cut_dressing": "cutting dressings", "pour": "pouring", "siphon": "siphoning", "paint": "painting", "plaster": "plastering", "tow": "towing",
                "shear": "shearing", "rake": "raking", "clear_snow": "clearing snow", "open_can": "opening cans"}
TOOL_DESC = {
    "clay_tool": "{name}. A loop and a blade for shaping wet clay at the bench.",
    "fleshing_tool": "{name}. A curved, two-handled scraper that takes the flesh off a hide before it is tanned.",
    "heading_tool": "{name}. A bar with a hole the nail is dropped into, so its head can be hammered on.",
    "knapping_tool": "{name}. A hard point for flaking sharp edges off stone.",
    "oil_press": "{name}. A small screw press that squeezes oil from seeds.",
    "spike_puller": "{name}. A long claw bar for pulling spikes and prying things apart.",
    "draw_plate": "{name}. A steel plate with holes from wide to fine; wire is pulled through it to make it thinner.",
    "stake": "{name}. A sharpened wooden stake.",
    "funnel": "{name}. A steel funnel with a long spout: carried, a jerrycan poured through it into a tank empties twice as fast.",
    "tow_chain": "{name}. Heavy forged steel: hitched from the front of a car that will not drive to the back of one that does, it tows it home.",
}


def tool(c):
    if c.has("mold", "mould"):
        it, needs = construction(c)
        return it, needs
    if c.has("machete"):
        return melee(c)
    if c.has("tobacco"):
        return household(c)
    if c.key == "zipties":
        return plain(c, "Salvaged", ["zipties"], ["#2B2B2B"], 0.05, 20, f"{c.name}. A bundle of plastic ties for binding things together.",
                     [("toolbox", 1.0), ("workshop", 0.8), ("general", 0.2)])
    for words, shape, d, weight in TOOLS:
        if any(w in c.key for w in words):
            break
    else:
        # No model of its own yet: it names its own shape and shows the stand-in.
        shape, d, weight = ("multitool" if c.key == "multitool" else c.key), ToolDefaults("Weapon", 3, 0.6, "Bash", actions=(c.sub,)), 0.5
    if c.has("stone", "crude", "flint", "primitive"):
        shape = "stone_tool" if shape in ("axe", "hammer", "knife", "pickaxe", "chisel", "drill") else shape
    uses = " and ".join(", ".join(ACTION_WORDS.get(x, x.replace("_", " ")) for x in d.actions).rsplit(", ", 1))
    it, needs = weapon_like(c, shape, d, [("toolbox", 1.0), ("workshop", 0.8), ("barn", 0.2)], weight=weight,
                            desc=TOOL_DESC.get(shape, f"{c.name}. A tool" + (f" for {uses}." if uses else ".")).replace("{name}", c.name))
    if shape in ("clay_tool", "fleshing_tool") and c.has("carved", "bone"):
        it["art"]["p"]["kind"] = 1
    it["tags"] = sorted(set(it["tags"]) | {"tool"})
    it["handling"] = "two_hand" if d.two else "one_hand"
    if shape == "stone_tool":
        it["art"]["p"]["kind"] = 0 if d.type == "Axe" else (2 if d.type == "Knife" else 1)
    if shape == "tow_chain":
        # A coiled heavy chain, the same with a hook on its end, or a large hook alone.
        it["art"]["p"]["kind"] = 0 if not c.has("hook") else 1 if c.has("chain") else 2
    return it, needs


# Game statistics of each firearm (AFTERFALL's own balance; an infected has 60 health). Calibres are just ammunition
# items: nothing here describes how a weapon works or is made.
#   key: (ammo, magazine or "", capacity, damage of each projectile, range m, accuracy, pellets, noise m, cooldown s, reload s, jam chance)
GUNS = {
    "pistol": ("9mm_rounds", "pistol_magazine", 0, 28, 22, 0.80, 1, 45, 0.35, 1.8, 0.012),
    "heavy_pistol": ("45_rounds", "pistol_magazine_heavy", 0, 34, 22, 0.78, 1, 48, 0.45, 1.8, 0.012),
    "magnum_pistol": ("44_rounds", "magnum_pistol_magazine", 0, 46, 26, 0.74, 1, 55, 0.6, 2.0, 0.015),
    "revolver": ("357_rounds", "", 6, 40, 24, 0.80, 1, 52, 0.55, 3.0, 0.004),
    "revolver_short": ("38_rounds", "", 5, 26, 14, 0.74, 1, 42, 0.5, 2.8, 0.004),
    "revolver_long": ("44_rounds", "", 6, 48, 30, 0.82, 1, 58, 0.6, 3.2, 0.004),
    "assault_rifle": ("556_rounds", "rifle_magazine", 0, 34, 55, 0.84, 1, 75, 0.15, 2.4, 0.015),
    "semi_auto_rifle": ("308_rounds", "battle_rifle_magazine", 0, 52, 65, 0.84, 1, 85, 0.35, 2.6, 0.015),
    "bolt_rifle": ("308_rounds", "", 5, 70, 90, 0.92, 1, 90, 1.2, 3.0, 0.006),
    "hunting_rifle": ("308_rounds", "", 4, 66, 80, 0.90, 1, 88, 1.1, 3.0, 0.006),
    "varmint_rifle": ("556_rounds", "", 5, 36, 70, 0.92, 1, 70, 0.9, 2.8, 0.006),
    "lever_rifle": ("3030_rounds", "", 7, 50, 60, 0.86, 1, 80, 0.7, 3.4, 0.008),
    "lever_carbine": ("3030_rounds", "", 6, 48, 50, 0.84, 1, 78, 0.65, 3.2, 0.008),
    "shotgun": ("shotgun_shells", "", 6, 11, 14, 0.90, 8, 80, 0.9, 3.6, 0.01),
    "tactical_shotgun": ("shotgun_shells", "", 8, 11, 15, 0.92, 8, 80, 0.8, 3.8, 0.01),
    "shotgun_sawnoff": ("shotgun_shells", "", 4, 11, 9, 0.94, 9, 85, 0.9, 3.2, 0.012),
    "double_barrel_shotgun": ("shotgun_shells", "", 2, 12, 14, 0.90, 8, 82, 0.35, 2.4, 0.004),
    "double_barrel_shotgun_sawnoff": ("shotgun_shells", "", 2, 12, 9, 0.94, 9, 86, 0.35, 2.2, 0.004),
}

# Those that keep firing while the trigger is held.
AUTOMATIC = {"assault_rifle"}

# Detachable magazines: key -> (ammo, capacity).
MAGAZINES = {
    "pistol_magazine": ("9mm_rounds", 15), "pistol_magazine_heavy": ("45_rounds", 8), "magnum_pistol_magazine": ("44_rounds", 7),
    "rifle_magazine": ("556_rounds", 30), "battle_rifle_magazine": ("308_rounds", 20),
}

# Accessories: key -> (slot, fits, {stat: value}). Slots: optic, rail, barrel, stock, sling.
ATTACHMENTS = {
    "choke_tube": ("barrel", ["shotgun"], {"range": 3, "accuracy": 0.04}),
    "choke_tube_improved": ("barrel", ["shotgun"], {"range": 5, "accuracy": 0.06}),
    "gun_light": ("rail", [], {"lightRadius": 12}),
    "red_dot": ("optic", [], {"accuracy": 0.1}),
    "x2_scope": ("optic", ["rifle"], {"range": 15, "accuracy": 0.05}),
    "x4_scope": ("optic", ["rifle"], {"range": 30, "accuracy": 0.06, "cooldown": 1.1}),
    "x8_scope": ("optic", ["rifle"], {"range": 50, "accuracy": 0.07, "cooldown": 1.25}),
    "laser": ("rail", [], {"accuracy": 0.08}),
    "tritium_sights": ("optic", ["pistol", "revolver"], {"accuracy": 0.07}),
    "ammo_straps": ("sling", ["rifle", "shotgun"], {"reload": 0.7}),
    "recoil_pad": ("stock", ["rifle", "shotgun"], {"cooldown": 0.85}),
}


def gun_slots(key, kind):
    if kind in ("pistol",):
        return ["optic", "rail"]
    if kind == "revolver":
        return ["optic"]
    if "sawnoff" in key:
        return ["optic", "rail", "barrel"]
    if kind == "shotgun":
        return ["optic", "rail", "barrel", "stock", "sling"]
    return ["optic", "rail", "stock", "sling"]


def firearm(c):
    kind = c.sub
    shape = {"pistol": "pistol", "revolver": "revolver"}.get(kind, "long_gun")
    p = {}
    if kind == "shotgun":
        p = {"double": 1} if c.has("double") else {"pump": 1}
    elif kind == "rifle":
        p = {"scope": 1} if c.has("hunting", "bolt", "varmint") else ({"magazine": 1} if c.has("assault", "semi") else {})
        if c.has("carbine", "lever"):
            p["l"] = 0.95
    it, needs = weapon_like(c, shape, ToolDefaults("Weapon", 7, 0.9, "Bash", 1.8, shape == "long_gun", knock=0.5),
                            [("study", 0.15), ("general", 0.05)], weight=1.0 if shape != "long_gun" else 3.6,
                            desc=f"{c.name}. A firearm: loud enough to draw every infected nearby. Without ammunition it is a club.",
                            extra_needs=["firearm"])
    it["art"] = art([shape], ["#2E2F33", "#7A5634" if shape != "pistol" else "#3A3A3E"], **p)
    it["family"], it["rarity"], it["tags"] = "firearm", "rare", ["firearm", "weapon"]
    g = GUNS.get(c.key)
    if g:
        ammo, mag, cap, dmg, rng, acc, pel, noise, cd, rel, jam = g
        it["firearm"] = {"ammo": ammo, "magazine": mag, "capacity": cap if not mag else 0, "damage": dmg, "range": rng, "accuracy": acc,
                         "pellets": pel, "noise": noise, "cooldown": cd, "reloadSeconds": rel, "jamChance": jam, "slots": gun_slots(c.key, kind)}
        if c.key in AUTOMATIC:
            it["firearm"]["automatic"] = True
        holds = f"takes {'an' if MAGAZINES[mag][1] in (8, 11, 18) else 'a'} {MAGAZINES[mag][1]}-round magazine" if mag else f"holds {cap} rounds"
        if c.key in AUTOMATIC:
            holds += " and keeps firing while the trigger is held"
        it["description"] = f"{c.name}. A firearm that {holds}. Loud enough to draw every infected nearby; without ammunition it is a club."
    return it, needs


def ammunition(c):
    if c.sub == "magazine":
        shape, weight, stack = ["magazine"], 0.2, 1
    elif c.has("box", "carton"):
        shape, weight, stack = ["ammo_box"], 0.6 if c.has("carton") else 0.3, 4
    elif c.has("shotgun", "shells"):
        shape, weight, stack = ["shell"], 0.03, 30
    else:
        shape, weight, stack = ["cartridge"], 0.015, 50
    it = item(c, "Mechanical", weight, stack=stack, rarity="rare", color="#C9A227", tags=["ammunition"],
              desc=f"{c.name}. Ammunition for a firearm.", handling="light")
    it["art"] = art(shape, ["#3E5A3A" if shape == ["ammo_box"] else "#C9A227", "#E8E6E0", "#C9A227"])
    it["loot"] = loot(("study", 0.15), ("general", 0.05))
    if shape == ["ammo_box"]:
        # A box is opened into its rounds (an unpacking recipe).
        it["description"] = f"{c.name}. Open it for the rounds inside."
        return it, ["material"]
    if c.key in MAGAZINES:
        ammo, cap = MAGAZINES[c.key]
        it["magazine"] = {"ammo": ammo, "capacity": cap}
        it["description"] = f"{c.name}. Holds {cap} rounds; load it, then put it in the weapon."
    return it, ["ammo"]


def weapon_part(c):
    kind = 0 if c.has("sight", "dot", "light", "laser") else (1 if c.has("recoil", "pad", "stock") else 2)
    shape = ["scope"] if c.sub == "scope" and c.has("x2", "x4", "x8", "scope") else ["gun_part"]
    it = item(c, "Mechanical", 0.3, rarity="rare", color="#2B2B2E", tags=["weapon_part"], desc=f"{c.name}. A firearm accessory.")
    it["art"] = art(shape, ["#2B2B2E", "#C0392B"], kind=kind)
    it["loot"] = loot(("study", 0.1))
    a = ATTACHMENTS.get(c.key)
    if a:
        slot, fits, stats = a
        it["attachment"] = dict({"slot": slot, "fits": fits}, **stats)
        what = ", ".join(f"light radius {v:g} m" if k == "lightRadius" else f"{k} {'+' if k in ('range', 'accuracy') else '×' if k in ('cooldown', 'reload') else ''}{v:g}" for k, v in stats.items())
        it["description"] = f"{c.name}. A firearm accessory ({slot}" + (f", {'/'.join(fits)}" if fits else "") + f"): {what}."
    return it, ["attachment"]


# Found devices (DeviceStats): base id -> (name, effect, radius m, seconds it lasts, fuse s when thrown). The remote and
# sensor kinds are the same device set down and set off another way. They are found, never made: no recipe makes one.
DEVICES = {
    "pipe_bomb": ("Pipe Bomb", "blast", 6, 0, 4),
    "aerosolbomb": ("Aerosol Bomb", "blast", 4, 0, 3),
    "flame_trap": ("Flame Trap", "fire", 4, 20, 3),
    "smoke_bomb": ("Smoke Bomb", "smoke", 6, 30, 2),
    "noise_trap": ("Noise Maker", "noise", 60, 25, 2),
    "firecracker": ("Firecracker", "noise", 40, 6, 2),
    "firecracker_crafted": ("Homemade Firecracker", "noise", 30, 5, 2),
    "molotov": ("Fire Bottle", "fire", 3, 15, 0),
}
DEVICE_TRIGGERS = (("_remote", "remote", " (Remote)"), ("_sensor", "sensor", " (Sensor)"))


def device_of(key):
    """(name, stats) of a found device id, or None."""
    for suffix, trigger, label in DEVICE_TRIGGERS:
        if key.endswith(suffix) and key[:-len(suffix)] in DEVICES:
            name, effect, radius, seconds, fuse = DEVICES[key[:-len(suffix)]]
            return name + label, {"effect": effect, "trigger": trigger, "radius": radius, "seconds": seconds, "fuse": fuse}
    if key in DEVICES:
        name, effect, radius, seconds, fuse = DEVICES[key]
        return name, {"effect": effect, "trigger": "timer", "radius": radius, "seconds": seconds, "fuse": fuse}
    return None


def device_words(d):
    """What the device does, in the words of DeviceRules.Describe."""
    what = {"blast": f"blasts the infected within {d['radius']} m, and you if you are that close, heard 90 m away",
            "fire": f"bursts into flames {d['radius']} m across that burn for {d['seconds']} s",
            "smoke": f"pours out smoke {d['radius']} m around that the infected cannot see through for {d['seconds']} s",
            "noise": f"makes a racket heard {d['radius']} m away for {d['seconds']} s, a lure for the infected"}[d["effect"]]
    if d["trigger"] == "sensor":
        return f"Set it down: it arms after 4 s; when one of the infected comes within 2.2 m, it {what}."
    if d["trigger"] == "remote":
        return f"Set it down: when a radio trigger within 60 m sets it off, it {what}."
    if d["trigger"] == "clock":
        return f"Set it down: {d['fuse']} s later it rings and {what}; then it stops, to be picked up and set again."
    return f"Throw it: it breaks where it lands and {what}." if d["fuse"] <= 0 else f"Throw it: {d['fuse']} s after it lands it {what}."


def explosive(c):
    shape = ["fire_bottle"] if c.has("molotov") else ["flare"] if c.has("flare") else (["grenade"] if c.has("smoke", "aerosolbomb", "firecracker") else ["device"])
    dev = device_of(c.key)
    name = dev[0] if dev else c.name
    it = item(c, "Mechanical", 0.6, rarity="very_rare", color="#4E5A3A", tags=["explosive"],
              desc=f"{name}. A hazardous device; AFTERFALL keeps its workings abstract.")
    it["art"] = art(shape, ["#4E5A3A", "#8A8F96", "#C0392B"], kind=1 if c.has("smoke", "aerosolbomb") else 0)
    it["loot"] = loot(("workshop", 0.05))
    if not dev:
        return it, ["explosive"]
    # Each kind of device its own look: a fuel tin for a flame trap, a grille box for a noise maker, coloured canisters;
    # the sensor and remote kinds show what sets them off.
    base = c.key.replace("_remote", "").replace("_sensor", "")
    looks = {"pipe_bomb": ("device", ["#6A6E73", "#2B2B2B", "#C0392B"], 0), "flame_trap": ("device", ["#9E2B20", "#2B2B2B", "#E2B93B"], 1),
             "noise_trap": ("device", ["#C9A227", "#2B2B2B", "#C0392B"], 2), "smoke_bomb": ("grenade", ["#8A8F96", "#5E6166", "#C0392B"], 1),
             "aerosolbomb": ("grenade", ["#D9822B", "#8A8F96", "#C0392B"], 1)}
    if base in looks:
        shape_name, colors, kind = looks[base]
        it["art"] = art([shape_name], colors, kind=kind, sensor=1 if dev[1]["trigger"] == "sensor" else 0, remote=1 if dev[1]["trigger"] == "remote" else 0)
    it["name"] = name
    it["icon"] = "".join(w[0] for w in name.replace("(", "").split()[:2]).upper()
    it["device"] = dict(dev[1])
    it["description"] = f"{name}. Found, not made; AFTERFALL keeps its workings abstract. {device_words(dev[1])}"
    if dev[1]["trigger"] != "timer":
        it["deploys"] = "placed_device"
    return it, ["device"]


# ----------------------------------------------------------------------------------------------- wearables

SLOTS = {
    "head": "Head", "face": "Face", "eyewear": "Eyes", "neck": "Neck", "torso_inner": "TorsoInner", "torso_mid": "TorsoMid",
    "torso_outer": "TorsoOuter", "hands": "Hands", "legs": "Legs", "feet": "Feet", "back": "Back", "full_body": "Body",
    "underwear": "Underwear", "costume": "Belt", "other": "TorsoOuter", "body": "Body", "watch": "Wrist",
}


def wear_slot(c):
    if c.has("earring"):
        return "Ears"
    if c.has("ring") and not c.has("earring", "key"):
        return "Finger"
    if c.has("bracelet", "watch", "wrist"):
        return "Wrist"
    if c.has("necklace", "locket", "medal", "choker", "tie", "scarf", "gorget", "dog", "tag"):
        return "Neck"
    if c.has("belly", "nose"):
        return "Face"
    if c.has("vest", "cuirass") and c.family == "armor":
        return "Vest"
    if c.has("vambrace", "elbow", "shoulderpad", "shoulderpads", "chainmail_sleeve"):
        return "ArmGuard"
    if c.has("greave", "thigh", "kneepad", "shin", "shinpad", "gaiter"):
        return "LegGuard"
    if c.has("holster") and c.has("ankle"):
        return "LegGuard"
    if c.has("glasses", "goggles", "monocle", "eyepatch"):
        return "Eyes"
    if c.has("mask", "respirator", "balaclava", "shemagh") and not c.has("hockey_helmet"):
        return "Face"
    if c.has("socks") and c.sub == "legs":
        return "Legs"
    return SLOTS.get(c.sub, "TorsoOuter")


def garment_shape(c, slot):
    k = c.key
    cand = []
    if slot == "Head":
        cand = (["helmet"] if c.has("helmet", "hard", "crash", "riot", "swat", "fireman") else
                ["cap"] if c.has("cap", "visor", "peaked") else ["beanie"] if c.has("beany", "wooly", "winter", "beanie", "balaclava") else ["hat"])
        cand += ["hat", "cap"]
    elif slot == "Face":
        cand = ["gas_mask"] if c.has("gas", "respirator", "scba") else ["bandana"] if c.has("bandana", "shemagh") else ["face_mask"]
    elif slot == "Eyes":
        cand = ["goggles", "glasses"] if c.has("goggles") else ["glasses"]
    elif slot in ("Neck",):
        cand = ["tie"] if c.has("tie") else (["scarf"] if c.has("scarf", "shemagh", "gorget") else ["necklace"])
    elif slot in ("Ears", "Finger", "Wrist"):
        cand = {"Ears": ["earrings"], "Finger": ["ring"], "Wrist": ["watch"]}[slot]
        if c.has("bracelet"):
            cand = ["bracelet"] + cand
    elif slot in ("TorsoInner", "TorsoMid"):
        cand = (["tshirt", "shirt"] if c.has("tshirt", "jersey", "crop", "bandeau", "polo") else
                ["hoodie"] if c.has("hoodie") else ["sweater"] if c.has("jumper", "sweater", "cardigan", "turtleneck") else ["shirt"])
        if c.has("vest") and not c.has("waistcoat"):
            cand = ["tank_top"]
    elif slot == "TorsoOuter":
        cand = (["apron"] if c.has("apron") else ["poncho"] if c.has("poncho") else ["vest"] if c.has("vest", "waistcoat") else
                ["coat"] if c.has("coat", "trenchcoat", "parka", "greatcoat", "duster") else ["jacket"])
    elif slot == "Vest":
        cand = ["armor_vest"]
    elif slot == "Body":
        cand = (["robe"] if c.has("robe", "bathrobe", "kimono") else ["dress"] if c.has("dress", "gown", "negligee", "wedding") else
                ["overalls"] if c.has("overalls", "dungarees", "bib") else ["jumpsuit"])
    elif slot == "Hands":
        cand = ["gloves"]
    elif slot == "Legs":
        cand = ["shorts"] if c.has("shorts") else (["skirt"] if c.has("skirt") else ["pants"])
    elif slot == "Feet":
        cand = (["boots"] if c.has("boots", "wellies") else ["socks"] if c.has("socks") else
                ["sandals"] if c.has("sandals", "flip", "flop", "slippers") else ["shoes"])
    elif slot == "Underwear":
        cand = ["underwear"]
    elif slot in ("ArmGuard", "LegGuard"):
        cand = ["pads"]
    elif slot == "Back":
        cand = ["backpack", "tank", "sprayer"]
    else:
        cand = ["belt"] if not c.has("tail") else ["tail"]
    return cand


WEAR_BASE = {  # insulation (°C-ish), wind, water, scratch %, bite %, weight kg
    "Head": (2, 0.2, 0.2, 10, 2, 0.15), "Face": (1, 0.3, 0.1, 5, 0, 0.1), "Eyes": (0, 0.1, 0, 0, 0, 0.05),
    "Neck": (1, 0.2, 0, 2, 0, 0.05), "Ears": (0, 0, 0, 0, 0, 0.01), "Finger": (0, 0, 0, 0, 0, 0.01), "Wrist": (0, 0, 0, 0, 0, 0.05),
    "TorsoInner": (2, 0.1, 0.05, 8, 2, 0.2), "TorsoMid": (5, 0.3, 0.1, 12, 4, 0.5), "TorsoOuter": (6, 0.5, 0.3, 20, 8, 1.0),
    "Vest": (2, 0.3, 0.1, 40, 25, 2.0), "Body": (5, 0.4, 0.2, 15, 5, 1.0), "Hands": (2, 0.4, 0.2, 25, 10, 0.1),
    "Legs": (3, 0.3, 0.1, 15, 6, 0.6), "Feet": (2, 0.3, 0.3, 20, 10, 0.8), "Underwear": (1, 0, 0, 2, 0, 0.1),
    "ArmGuard": (0, 0.1, 0, 35, 25, 0.6), "LegGuard": (0, 0.1, 0, 35, 25, 0.8), "Back": (0, 0, 0, 0, 0, 1.5), "Belt": (0, 0, 0, 0, 0, 0.1),
}


def wearable(c):
    slot = wear_slot(c)
    ins, wind, water, scr, bite, weight = WEAR_BASE.get(slot, (2, 0.2, 0.1, 5, 0, 0.3))
    if c.has("winter", "padded", "down", "wooly", "sheep", "skin", "fur", "heavy", "long_johns", "parka", "coat", "puffer"):
        ins, wind = ins + 6, min(1.0, wind + 0.3)
    if c.has("leather", "biker", "jacket_padded", "fireman", "hazmat", "padded", "denim", "jean"):
        scr, bite = scr + 15, bite + 10
    if c.has("bullet", "swat", "riot", "military", "army", "armour", "armor", "chainmail", "tactical", "plates", "magazine", "tire", "spike"):
        scr, bite, weight = min(95, scr + 25), min(90, bite + 25), weight * 1.6
    if c.has("rain", "fisherman", "poncho", "wellies", "hazmat", "waterproof", "rubber"):
        water = min(1.0, water + 0.6)
    if c.has("flip", "sandals", "slippers", "crop", "bikini", "bandeau", "strapless", "negligee", "light", "summer", "swim", "mesh", "trans", "fishnets"):
        ins, scr, bite = max(0, ins - 2), max(0, scr - 8), max(0, bite - 4)
    if c.has("hazmat", "scba"):
        ins, scr, bite, water = ins + 2, min(95, scr + 20), min(90, bite + 30), 1.0
    mobility = 1.0 if scr < 50 else 0.92
    if c.has("chainmail", "cuirass", "plates", "scba", "hazmat"):
        mobility = 0.85
    color = color_of(c.tokens, pick(c.key, ["#3F5F8A", "#7A5634", "#3E7B3A", "#B03A2E", "#26262A", "#E8E6E0", "#7D7F82", "#B8996B", "#6E4A8E"]))
    if c.family == "accessory" and c.sub == "jewelry":
        color = color_of(c.tokens, "#C9A227")
    covers = {"Head": ["head"], "Face": ["face"], "Eyes": ["eyes"], "Neck": ["neck"], "TorsoInner": ["torso", "upper_arms"],
              "TorsoMid": ["torso", "arms"], "TorsoOuter": ["torso", "arms"], "Vest": ["torso"], "Body": ["torso", "arms", "legs"],
              "Hands": ["hands"], "Legs": ["legs"], "Feet": ["feet"], "Underwear": ["groin"], "ArmGuard": ["arms"], "LegGuard": ["legs"]}.get(slot, [])
    it = item(c, "Salvaged", vary(c.key, weight), color=color, tags=["wearable", c.family],
              desc=f"{c.name}. Worn as underwear." if slot == "Underwear" else f"{c.name}. Worn on the {slot_word(slot, c)}.", handling="worn",
              material="leather" if c.has("leather") else ("metal" if c.has("chainmail", "gold", "silver") else "fabric"))
    it["wear"] = {"slot": slot, "insulation": round(vary(c.key, ins, 0.15, "ins"), 1), "wind": round(min(1, wind), 2),
                  "water": round(min(1, water), 2), "scratch": round(min(100, scr), 1), "bite": round(min(100, bite), 1),
                  "mobility": mobility, "covers": covers, "pattern": next((t for t in ("stripe", "spots", "animal", "tiger", "camo", "tie_dye", "frilly", "diamond", "hearts", "pattern") if c.has(t) or t in c.key), "")}
    pattern = it["wear"]["pattern"]
    accent = pick(c.key, ["#E8E6E0", "#26262A", "#B03A2E", "#C9A227"], "a")
    it["art"] = art(garment_shape(c, slot), [color, accent, "#C9A227"], **garment_params(c, slot))
    lt = [("wardrobe", 1.0), ("store", 0.3)]
    if slot in ("Ears", "Finger", "Wrist") or c.sub == "jewelry":
        lt = [("wardrobe", 0.6), ("bathroom", 0.3), ("study", 0.2)]
    if c.family == "armor":
        lt = [("wardrobe", 0.3), ("general", 0.2), ("workshop", 0.2)]
    if c.has("surgical", "scrubs", "hospital", "medical"):
        lt.append(("medical", 0.3))
    it["loot"] = loot(*lt)
    return it, ["wear"]


def garment_params(c, slot):
    """Model parameters of the clothing shapes (see ItemShapes.Clothing.cs): pattern, sleeves, leather and styles."""
    p = {}
    pattern = (1 if c.has("stripe", "striped", "stripey") else 2 if c.has("plaid", "tartan", "check", "checked", "flannel") else
               3 if c.has("camo", "camouflage", "woodland", "desert") else 4 if c.has("spots", "dots", "polka", "dotted") else 0)
    if pattern:
        p["pattern"] = pattern
    if c.has("leather", "biker"):
        p["leather"] = 1
    if c.has("short_sleeve", "shortsleeve") or (c.has("short") and slot in ("TorsoInner", "TorsoMid")):
        p["sleeve"] = 0.5
    if c.has("sleeveless", "tanktop", "tank_top", "singlet"):
        p["sleeve"] = 0
    if c.has("hood", "hooded", "parka"):
        p["hood"] = 1
    if c.has("hi_vis", "hivis", "high_vis", "reflective"):
        p["style"] = 1
    elif c.has("waistcoat", "suit"):
        p["style"] = 2
    if slot == "Head" and c.has("hard", "construction", "builder", "mining"):
        p["style"] = 1
    elif slot == "Head" and c.has("crash", "motorcycle", "biker", "racing"):
        p["style"] = 2
    if c.has("cargo", "military", "army"):
        p["cargo"] = 1
    if c.has("trench", "greatcoat", "duster", "long"):
        p["length"] = 1.0
    if c.has("sunglasses", "aviator", "shades"):
        p["sun"] = 1
    if c.has("pompom", "bobble"):
        p["pompom"] = 1
    if c.has("wellies", "rubber", "gumboots"):
        p["rubber"] = 1
    if slot == "Hands" and not c.has("leather", "work", "garden", "rubber", "biker", "tactical"):
        p["leather"] = 0
    if c.has("poncho") and c.has("plastic", "rain"):
        p["plastic"] = 1
    if c.has("beads", "beaded"):
        p["beads"] = 1
    if c.has("cable"):
        p["cable"] = 1
    if c.has("zip", "zipper"):
        p["zip"] = 1
    return p


def slot_word(slot, c):
    if c.has("belly", "nose"):
        return "navel" if c.has("belly") else "nose"
    return {"TorsoInner": "body, next to the skin", "TorsoMid": "body, over a shirt", "TorsoOuter": "body, over everything",
            "Vest": "chest, over clothes", "ArmGuard": "arms, over clothes", "LegGuard": "legs, over clothes", "Body": "whole body",
            "Eyes": "eyes", "Ears": "ears", "Finger": "finger", "Wrist": "wrist"}.get(slot, slot.lower())


# ----------------------------------------------------------------------------------------------- bags

def bag_like(c, slots, maxw, shape, slot="None", reduction=0.0, weight=0.6, carry=0.0, mobility=1.0):
    """A bag, case or box. With carry (kg more a survivor carries while it is on their back) it can be worn."""
    color = color_of(c.tokens, pick(c.key, ["#3E5A3A", "#26262A", "#7A5634", "#2E5E9E", "#B03A2E", "#B8996B"]))
    it = item(c, "Salvaged", vary(c.key, weight), color=color, tags=["container"],
              desc=f"{c.name}. Holds {slots} stacks, up to {maxw:g} kg.", handling="carried" if slot in ("None",) else "worn")
    it["container"] = {"slots": slots, "maxWeight": maxw, "weightReduction": reduction, "slot": slot}
    if carry > 0:
        it["wear"] = {"slot": "Back", "insulation": 0, "wind": 0, "water": 0, "scratch": 0, "bite": 0, "mobility": mobility, "carry": carry}
        it["description"] += f" Worn on the back, it lets you carry {carry:g} kg more."
    it["art"] = art(list(shape), [color, "#2B2B2B", "#B8BCC2"], **bag_params(c, slots))
    it["loot"] = loot(("wardrobe", 0.5), ("general", 0.5), ("store", 0.2))
    return it, ["container"] + (["wear"] if carry > 0 else [])


def bag_params(c, slots):
    """Model parameters of the bag shapes (see ItemShapes.Bags.cs): size from capacity, frames, materials."""
    p = {"size": round(max(0.6, min(1.5, 0.55 + slots / 20.0)), 2)}
    if c.has("hiking", "framepack", "alice", "frame"):
        p["frame"] = 1
    if c.has("plastic"):
        p["plastic"] = 1
    if c.has("canvas", "messenger", "school"):
        p["canvas"] = 1
    if c.has("rifle", "shotgun", "gun", "guitar"):
        p["l"] = 1.1
    if c.has("leather"):
        p["leather"] = 1
    if c.has("nylon", "tactical", "military"):
        p["nylon"] = 1
    if c.has("camo", "camouflage", "military", "army"):
        p["pattern"] = 3
    return p


def bag(c):
    s = c.sub
    if s == "backpack" or c.has("backpack", "schoolbag", "hiking", "framepack", "field_pack", "pack") and not c.has("pack_frame"):
        big = c.has("hiking", "framepack", "large", "military", "field", "alice")
        # The bigger the pack the more it carries, a frame most of all; a fanny pack is a pocket on a belt.
        carry = 2 if c.has("fanny") else (7 if c.has("small") else 8) if c.has("framepack", "alice") else 7 if c.has("big") and big else 6 if big else 4
        return bag_like(c, 18 if big else 12, 22 if big else 14, ["backpack"], "Back", 0.3 if big else 0.2, 1.2 if big else 0.6, carry)
    if s in ("duffel", "duffel_work") or c.has("duffel", "military", "tool_bag", "weapon_bag"):
        # Slung over the back a duffel holds much, but swings against the legs. A hard case stays in the hand.
        slung = not c.has("protective", "kit")
        return bag_like(c, 14, 18, ["duffel"], "None", 0.15, 1.0, 5 if slung else 0, 0.97 if slung else 1.0)
    if s == "handbag" or c.has("purse", "handbag", "wallet", "tote", "grocery", "plasticbag", "paper_bag"):
        small = c.has("wallet", "purse")
        return bag_like(c, 2 if c.has("wallet") else (4 if small else 6), 1 if c.has("wallet") else (3 if small else 8),
                        ["wallet"] if c.has("wallet") else ["handbag"] if small or c.has("handbag") else ["paper_bag"] if c.has("paper_bag", "paper") else
                        ["shopping_bag"] if c.has("grocery", "plasticbag", "plastic") else ["tote"], "None", 0.0, 0.1 if small else 0.2)
    if s == "pouch" or c.has("satchel", "fanny", "key_ring", "pouch", "webbing"):
        return bag_like(c, 6, 6, ["fanny_pack"] if c.has("fanny") else ["pouch"] if c.has("pouch", "webbing") else ["holster"] if c.has("holster")
                        else ["key_ring"] if c.has("key") and c.has("ring") else ["satchel"],
                        "Belt" if c.has("fanny", "belt", "webbing") else "None", 0.1, 0.4, 3 if c.has("satchel") else 0)
    if s == "belt_gear" or c.has("holster", "belt", "canteen"):
        return bag_like(c, 2, 2, ["holster"] if c.has("holster") else ["quiver"] if c.has("quiver") else ["pouch"], "Belt", 0.0, 0.3)
    if s == "kit" or c.has("first_aid", "medical", "doctor", "sewing"):
        return bag_like(c, 6, 4, ["first_aid_kit"] if c.has("first_aid", "medical", "doctor") else ["hard_case"], "None", 0.0, 0.5)
    if s == "toolbox" or c.has("toolbox", "tacklebox"):
        return bag_like(c, 8, 12, ["toolbox"], "None", 0.0, 1.5)
    if s == "ammo_box":
        return bag_like(c, 4, 6, ["ammo_box"], "None", 0.0, 0.8)
    if s == "sack" or c.has("sack", "basket", "trash", "laundry", "garbagebag", "sandbag", "lunchbag"):
        return bag_like(c, 8, 12, ["garbage_bag"] if c.has("trash", "garbagebag", "garbage") else ["lunchbox"] if c.has("lunchbag", "lunchbox") else
                        ["basket"] if c.has("basket") else ["sack"], "None", 0.0, 0.3)
    if s == "sports_bag" or c.has("golf", "tennis", "bowling", "baseball", "dancer"):
        return bag_like(c, 8, 10, ["duffel"], "None", 0.05, 0.8, 3, 0.98)
    if s == "briefcase" or c.has("briefcase", "suitcase"):
        return bag_like(c, 10, 12, ["suitcase", "briefcase"] if c.has("suitcase") else ["briefcase"], "None", 0.0, 1.5)
    small = c.has("wallet", "box", "jewellery", "pencil", "cigar", "dice", "gem", "makeup", "cashbox", "hollow", "humidor", "photo")
    return bag_like(c, 3 if small else 8, 2 if small else 10, ["jewelry_box"] if c.has("jewellery", "jewelry") else ["box"] if c.has("box", "cashbox") else ["hard_case"], "None", 0.0, 0.4 if small else 1.5,
                    3 if c.has("sling") else 0)


# ----------------------------------------------------------------------------------------------- literature

SKILL_TECH = {"farming": "agriculture", "blacksmith": "metalworking", "welding": "metalworking", "electrician": "electricity",
              "metalwork": "metalworking", "smithing": "metalworking", "electronics": "electricity", "engineer": "electricity",
              "radio": "electricity", "plumbing": "water_works"}


def literature(c):
    s = c.sub
    shape = ["book"]
    minutes, relax = 120.0, 10.0
    teaches = ""
    weight = 0.5
    stack = 1
    subject = s
    if s in ("skill_book", "skill_book_set"):
        minutes, relax = 240.0, 0.0
        subject = c.key.replace("book_", "").replace("_set", "")
        teaches = next((v for k, v in SKILL_TECH.items() if k in c.key), "")
        weight = 0.8 if s == "skill_book" else 3.0
    elif s == "recipe_magazine":
        shape, minutes, relax, weight = ["periodical", "paperback"], 45.0, 5.0, 0.2
        subject = c.key.replace("_mag", "").replace("_schematic", "").replace("_magazine", "")
        teaches = next((v for k, v in SKILL_TECH.items() if k in c.key), "")
        if c.has("schematic"):
            shape = ["sheet"]
    elif s == "magazine" or c.has("magazine"):
        shape, minutes, relax, weight, stack = ["periodical", "paperback"], 30.0, 15.0, 0.2, 4
    elif s == "newspaper":
        shape, minutes, relax, weight, stack = ["newspaper"], 20.0, 8.0, 0.2, 4
    elif s == "comic":
        shape, minutes, relax, weight, stack = ["comic", "periodical"], 20.0, 20.0, 0.1, 4
    elif s == "map":
        shape, minutes, relax, weight, stack = ["map"], 5.0, 0.0, 0.05, 4
    elif s == "document":
        if c.has("paperback"):
            shape, minutes, relax, weight = ["paperback", "book"], 180.0, 20.0, 0.3
        elif c.has("photo", "photo_book"):
            shape, minutes, relax, weight, stack = ["photo"], 5.0, 5.0, 0.01, 10
        elif c.has("card", "postcard", "id", "ticket", "receipt", "business", "passport", "press"):
            shape, minutes, relax, weight, stack = ["card"], 2.0, 2.0, 0.01, 10
        elif c.has("notebook", "notepad", "journal", "diary"):
            shape, minutes, relax, weight = ["notebook", "book"], 30.0, 5.0, 0.2
        elif c.has("mail", "letter", "envelope"):
            shape, minutes, relax, weight, stack = ["envelope"], 3.0, 2.0, 0.02, 10
        elif c.has("money", "stock", "certificate"):
            shape, minutes, relax, weight, stack = (["money"] if c.has("money") else ["sheet"]), 2.0, 0.0, 0.01, 10
        else:
            shape, minutes, relax, weight, stack = ["sheet"], 5.0, 2.0, 0.01, 10
    if c.has("bag", "seed") and c.has("bag"):
        return farming(c)
    color = color_of(c.tokens, pick(c.key, ["#7A2E2E", "#2E4A6E", "#3E5A2A", "#5A3A24", "#26262A", "#6E4A8E", "#B8862E"]))
    if c.has("fancy", "bible"):
        color = "#3A1E1A"
    it = item(c, "Processed", vary(c.key, weight), stack=stack, color=color, tags=["literature"],
              desc=f"{c.name}. " + ("Teaches its subject when read." if teaches or s.startswith("skill") else "Something to read."), handling="light")
    it["readable"] = {"subject": subject, "minutes": minutes, "volume": 0, "teaches": teaches, "recipes": [], "relax": relax}
    it["art"] = art(shape, [color, "#E8E6E0", "#C9A227"], fancy=1 if c.has("fancy") else 0)
    it["loot"] = loot(("study", 1.0), ("office", 0.6), ("general", 0.3), ("counter", 0.2))
    return it, ["readable"]


# ----------------------------------------------------------------------------------------------- medical

INSTRUMENT_COLORS = {  # colour slots of the medical shapes (ItemShapes.Medical.cs)
    "scalpel": ["#B8BCC2", "#3A3D42", "#E3E6EA"], "tweezers": ["#C9CDD2", "#8A8F96"], "splint": ["#E8862B", "#D9D4CC", "#2B2B2B"],
    "stethoscope": ["#26262A", "#C9CDD2", "#2B2B2B"], "suture_kit": ["#E8E6E0", "#6BB8E8", "#2B2B2B"],
    "tongue_depressor": ["#E3CFA4"],
}

def medical(c):
    s = c.sub
    health, weight, stack = 8.0, 0.05, 6
    shape, colors = ["pill_bottle"], ["#E8862B", "#E8E6E0"]
    needs = ["consumable"]
    tags = ["medical"]
    if s == "dressing" or c.has("bandage", "bandaid", "ripped"):
        health, shape, colors = 14.0, (["box"] if c.has("box") else ["plaster_strip"] if c.has("bandaid") else ["gauze"] if c.has("ripped") else ["bandage_roll"]), ["#EDE6D8", "#C0392B"]
        if c.has("box"):
            stack, weight = 2, 0.3
    elif s == "medicine" or c.has("pills", "antibiotics"):
        health = 6.0 if not c.has("antibiotics") else 18.0
        shape, colors = (["blister_pack"] if c.has("blister") else ["pill_bottle"]), ["#E8862B" if not c.has("antibiotics") else "#E8E6E0", "#E8E6E0"]
    elif s == "herbal" or c.has("comfrey", "plantain", "cataplasm", "mallow", "garlic", "ginseng", "sage"):
        health, shape, colors, stack = 5.0, ["herb", "bowl"], ["#4E7A3A"], 10
        if c.has("cataplasm"):
            shape, colors, health = ["bowl", "jar"], ["#B0623A", "#E8E6E0", "#B0623A", "#6B8A3A"], 10.0
    elif s == "disinfectant" or c.has("disinfectant", "alcohol", "wipes", "cotton"):
        health, shape, colors = 6.0, (["packet"] if c.has("wipes", "cotton") else ["bottle"]), ["#E8E6E0", "#2E5E9E"]
    elif s == "instrument" or c.has("scalpel", "forceps", "tweezers", "splint", "stethoscope", "suture", "depressor"):
        it = item(c, "FoodMedicine", 0.1, color="#C9CDD2", tags=["medical", "instrument"], desc=f"{c.name}. A medical instrument.")
        shape = next((sh for words, sh in ((("scalpel",), "scalpel"), (("forceps", "tweezers"), "tweezers"), (("splint",), "splint"), (("stethoscope",), "stethoscope"),
                                             (("suture",), "suture_kit"), (("depressor",), "tongue_depressor")) if c.has(*words)), "instrument")
        it["art"] = art([shape], INSTRUMENT_COLORS.get(shape, ["#C9CDD2", "#2B2B2B"]), **({"n": 5} if shape == "tongue_depressor" and c.has("box") else {}))
        it["loot"] = loot(("medical", 1.0), ("bathroom", 0.2))
        # A box is opened into what it holds (an unpacking recipe); the rest are tools or supplies (ODDS).
        return it, (["material"] if c.has("box") else ["first_aid"])
    elif c.has("coldpack"):
        health, shape, colors = 4.0, ["cold_pack"], ["#6BB8E8", "#E8E6E0"]
    elif c.has("mortar", "pestle"):
        # A mortar and pestle grinds seeds and herbs (recipes that name the "grind" tool action).
        it = item(c, "Tool", 1.1 if c.has("ceramic", "clay") else 0.9, color="#E8E6E0", durability=int(vary(c.key, 300, 0.2, "dur")), tags=["medical", "tool"],
                  handling="one_hand", desc=f"{c.name}. A heavy bowl and pestle for grinding seeds and herbs.")
        it["tool"] = tool_stats("Weapon", 4, 0.8, "Bash", 1.5, actions=("grind",))
        it["art"] = art(["mortar"], ["#E8E6E0" if c.has("ceramic") else "#9A9590", "#B9B2A6"], kind=1 if c.has("ceramic") else 0)
        it["loot"] = loot(("medical", 0.8), ("kitchen", 0.4))
        return it, ["melee", "tool:grind"]
    elif c.has("tissue"):
        it = item(c, "FoodMedicine", 0.1, stack=4, color="#E8E6E0", tags=["hygiene"], desc=f"{c.name}.")
        it["art"] = art(["box"], ["#E8E6E0", "#6BB8E8"])
        it["loot"] = loot(("bathroom", 1.0), ("medical", 0.4))
        return it, as_comfort(it, "hygiene")
    elif c.has("scissors"):
        it = item(c, "FoodMedicine", 0.1, stack=4 if c.has("tissue") else 1, color="#E8E6E0", tags=["medical"], desc=f"{c.name}. Medical supplies.")
        it["art"] = art(["box"] if c.has("tissue") else ["scissors"], ["#E8E6E0", "#6BB8E8"])
        it["loot"] = loot(("medical", 0.8), ("bathroom", 0.5))
        return it, ["material"]
    it = item(c, "FoodMedicine", weight, stack=stack, color=colors[0], tags=tags, desc=f"{c.name}. Restores a little health.")
    it["consumable"] = {"health": round(vary(c.key, health, 0.1)), "hunger": 0, "thirst": 0}
    it["art"] = art(shape, colors)
    it["loot"] = loot(("medical", 1.0), ("bathroom", 0.6))
    if c.has("wild", "herbal", "comfrey", "plantain", "mallow", "ginseng", "sage"):
        it["loot"] = loot(("barn", 0.3), ("medical", 0.3))
    return it, needs


# ----------------------------------------------------------------------------------------------- materials & everything else

def plain(c, category, shape, colors, weight, stack, desc, loot_entries, needs=("material",), tags=(), burn=0.0, rarity=None, handling="light", art_p=None):
    it = item(c, category, vary(c.key, weight), stack=stack, color=colors[0] if colors else "#8A8A8A", desc=desc, tags=tags, rarity=rarity, handling=handling)
    if burn:
        it["burnSeconds"] = burn
        it["tags"] = sorted(set(it["tags"]) | {"fuel"})
    it["art"] = art(shape, colors, **(art_p or {}))
    it["loot"] = loot(*loot_entries)
    return it, list(needs)


def construction(c):
    k = c.key
    if c.sub == "wood" or c.has("plank", "log", "twigs", "firewood", "handle", "mold"):
        burn = 20 if c.has("twigs", "firewood") else (0 if c.has("clay", "unfired", "ceramic") else 15)
        return plain(c, "Construction", ["log"] if c.has("log") else ["sticks"] if c.has("twigs", "firewood") else ["pole"] if c.has("handle") else ["mould"] if c.has("mold") else ["plank"], ["#B0623A" if c.has("clay") else "#9C7048"], 1.5 if c.has("log") else 0.6, 20, f"{c.name}. Building material.",
                     [("workshop", 0.6), ("barn", 0.6)], burn=burn, art_p={"kind": 0 if c.has("ingot") else 1 if c.has("bar") else 3 if c.has("sheet") else 2} if c.has("mold") else None)
    if c.sub == "fastener" or c.has("nails", "screws", "bolts", "hinge", "doorknob"):
        return plain(c, "Construction", ["box"] if c.has("box", "carton") else ["screws"] if c.has("screws") else ["nails"] if c.has("nails") else ["bolt"] if c.has("bolts") else ["hinge"] if c.has("hinge") else ["doorknob"],
                     ["#8A8F96", "#C9A227"], 0.05 if not c.has("box", "carton") else 0.4, 50 if not c.has("box", "carton", "hinge", "doorknob") else 10,
                     f"{c.name}. Hardware.", [("toolbox", 1.0), ("workshop", 0.8)])
    if c.sub == "textile" or c.has("tape", "rope", "string", "twine", "thread", "yarn", "wool", "sheet", "tarp", "leather", "fabric", "burlap", "denim"):
        hide = c.has("angus", "holstein", "simmental", "deer", "fawn", "lamb", "pig", "piglet", "rabbit", "raccoon", "sheep", "cow", "calf")
        shape = (["tape_roll"] if c.has("tape") else ["yarn"] if c.has("yarn", "wool_ball") else ["rope_coil"] if c.has("rope", "string", "twine", "thread", "sinew") else
                 ["hide"] if hide or c.has("leather") else ["tarp"] if c.has("tarp") else ["fiber"] if c.has("wool") else ["cloth"])
        colors = [color_of(c.tokens, "#B8996B" if hide else pick(c.key, ["#E8E6E0", "#3F5F8A", "#7A5634", "#B8996B", "#2E5E9E"]))]
        return plain(c, "Construction", shape, colors, 0.3 if not hide else 2.0, 20 if not hide else 4, f"{c.name}. Material for sewing and building.",
                     [("workshop", 0.6), ("wardrobe", 0.3), ("barn", 0.4 if hide else 0.1)])
    if c.has("clay") and c.has("jar", "pot", "tile", "shingle", "pipe", "bowl", "mug", "plate", "teacup"):
        # Shaped clay goods show what they are; unfired ones are the pale raw clay, glazed ones blue.
        shape = (["tile"] if c.has("tile") else ["shingles"] if c.has("shingle") else ["pipe"] if c.has("pipe") else ["jar"] if c.has("jar") else
                 ["bowl"] if c.has("bowl") else ["mug"] if c.has("mug") else ["plate"] if c.has("plate") else ["cup"] if c.has("teacup") else ["plant_pot"])
        tint = "#C99A72" if c.has("unfired") else "#3E6E8E" if c.has("glazed") else "#B0623A"
        return plain(c, "Construction", shape, [tint, "#8E4A2A", "#5A3A24"], 0.8, 10, f"{c.name}. Clay ware.", [("workshop", 0.3), ("barn", 0.2)],
                     art_p={"plant": 0} if shape == ["plant_pot"] else None)
    if c.has("brain"):
        return plain(c, "Natural", ["animal_brain"], ["#D9A6A0"], 0.4, 1, f"{c.name}. Used to tan hides and boil glue.", [("barn", 0.2)])
    if c.sub == "stone_earth" or c.has("clay", "concrete", "plaster", "limestone", "stone", "brick"):
        return plain(c, "Construction", ["sack"] if c.has("powder", "concrete", "plaster") else ["brick"] if c.has("brick") else ["clay"] if c.has("clay") else ["rock"],
                     ["#B0623A" if c.has("clay", "brick") else "#B8B4AA"], 2.0, 10, f"{c.name}. Building material.", [("workshop", 0.4), ("mining", 0.4), ("barn", 0.2)])
    if c.sub == "paint" or c.has("paint"):
        return plain(c, "Construction", ["can"] if not c.has("spray") else ["spray_can"], [color_of(c.tokens, "#E8E6E0"), "#B8BCC2"],
                     1.0, 4, f"{c.name}. Paint.", [("workshop", 0.6), ("store", 0.2)], needs=("paint",))
    if c.sub == "plant_fiber" or c.has("flax", "hemp", "dogbane"):
        return plain(c, "Natural", ["fiber"], ["#B9A65A"], 0.1, 20, f"{c.name}. Plant fiber.", [("barn", 0.6)])
    if c.key in WINDOWS:
        kind, colors, weight, desc = WINDOWS[c.key]
        return plain(c, "Construction", ["salvaged_window"], colors, weight, 1,
                     desc + " Taken apart at a workbench with a screwdriver, it gives its glass for a window wall and its frame.",
                     [("workshop", 0.02), ("barn", 0.02), ("general", 0.005)], tags=("window",), rarity="uncommon", handling="carried",
                     art_p={"kind": kind})
    if c.key == "broken_glass":
        it, needs = plain(c, "Construction", ["glass_shards"], ["#B8D4D0", "#7FA8A4"], 0.1, 20,
                          "Shards of broken glass, gathered up with care. Six melted down in a crucible at a furnace are glass again.",
                          [("kitchen", 0.1), ("general", 0.08), ("bathroom", 0.05), ("store", 0.04)])
        it["name"], it["icon"] = "Broken Glass", "BG"
        return it, needs
    if c.has("glass", "lantern"):
        return plain(c, "Construction", ["glass_pane"], ["#9FC4C8"], 2.0, 4, f"{c.name}. Glass.", [("workshop", 0.4)])
    if c.has("propane"):
        return plain(c, "Construction", ["gas_bottle"], ["#B8BCC2", "#2E5E9E"], 8.0, 1, f"{c.name}. Gas for torches and stoves.", [("workshop", 0.3)], needs=("gas",))
    if c.has("glue", "epoxy", "woodglue"):
        return plain(c, "Construction", ["tube", "bottle"], ["#E8E6E0", "#C9A227"], 0.15, 6, f"{c.name}. Adhesive.", [("workshop", 0.6), ("toolbox", 0.5), ("office", 0.2)])
    if c.has("crucible"):
        return plain(c, "Processed", ["crucible"], ["#B0623A", "#5E6166"], 2.0, 1, f"{c.name}. Holds metal as it melts.", [("workshop", 0.4)],
                     art_p={"s": 0.7 if c.has("small") else 1.0})
    return plain(c, "Construction", [c.key], [color_of(c.tokens, "#8A8F96")], 0.5, 10, f"{c.name}. A component.", [("workshop", 0.6), ("toolbox", 0.3)])


# Ware of raw clay that a furnace has yet to fire.
UNFIRED = {k: f"Shaped clay: fired in a furnace, {v}." for k, v in {
    "ceramic_crucible_unfired": "a ceramic crucible", "ceramic_crucible_unfired_small": "a small ceramic crucible",
    "ceramic_ingot_cast_unfired": "a mold for ingots", "ceramic_teacup_unfired": "a teacup", "glass_blowing_pipe_unfired": "a glassblowing pipe"}.items()}


def industrial(c):
    if c.sub == "forged_component":
        made = next((f"A part shaped from {m}" for m in ("stone", "bone") if c.has(m)), "A forged part")
        about = (f"A broken piece of blade: smelted down, it gives {'iron' if c.has('crude') else 'steel'}." if c.has("shard") else
                 f"{made}, fitted to a handle at a workbench.")
        p = {"kind": 1 if c.has("axe", "hatchet") else 2 if c.has("pick", "pickaxe") else 3 if c.has("hoe", "shovel", "spade", "trowel") else 0}
        shape = ["blade_blank"] if c.has("blade", "shard", "sword", "katana", "machete", "knife", "cleaver") else ["tool_head"]
        if c.has("sawblade"):
            shape = ["sawblade"]
            p = {"r": 0.08} if c.has("small") else {}
        if shape == ["blade_blank"]:
            p = {"l": 0.75 if c.has("sword", "katana") else 0.45 if c.has("machete") else 0.2, "curve": 0.6 if c.has("katana", "machete", "scythe", "sickle") else 0.0}
        return plain(c, "Processed", shape, ["#5E6166"], 0.8, 4, f"{c.name}. {about}",
                     [("workshop", 0.4), ("mining", 0.2)], art_p=p)
    if c.sub == "chemical":
        return plain(c, "Processed", ["charcoal"] if c.has("charcoal", "coke") else ["sack"], ["#2B2B2B" if c.has("charcoal", "coke") else "#E8E6E0"], 1.0, 10,
                     f"{c.name}. An industrial material.", [("workshop", 0.4), ("mining", 0.3)], burn=40 if c.has("coke", "charcoal") else 0)
    if c.sub == "ceramic":
        return plain(c, "Processed", ["bowl", "jar", "cup"], ["#B0623A"], 0.8, 4, f"{c.name}. {UNFIRED.get(c.key, 'Fired clay.')}", [("workshop", 0.3)])
    if c.has("bellows"):
        it = item(c, "Tool", vary(c.key, 6.0), color="#7A5634", durability=int(vary(c.key, 400, 0.2, "dur")), tags=["tool"], handling="two_hand",
                  desc=f"{c.name}. A forge's bellows; it blows a fire hot enough to work metal.")
        it["tool"] = tool_stats("Weapon", 2, 1.0, "Bash", actions=("stoke",))
        it["art"] = art(["bellows"], ["#7A5634", "#5A3A22", "#8A8F96"])
        it["loot"] = loot(("workshop", 0.4))
        return it, ["melee", "tool:stoke"]
    metal = color_of(c.tokens, "#8A8F96")
    shape = (["ingot"] if c.has("ingot", "slug", "bloom", "block") else ["bar"] if c.has("bar") else ["sheet_metal"] if c.has("sheet") else
             ["chain"] if c.has("chain") else ["wire_coil"] if c.has("wire") else ["ore"] if c.has("ore", "malachite", "hematite") else
             ["pipe"] if c.has("pipe") else ["rod"] if c.has("rod") else ["scrap"])
    about = UNFIRED.get(c.key) or ("Molten glass is gathered on its end and blown." if c.key == "glass_blowing_pipe" else "Metal stock.")
    return plain(c, "Processed", shape, [metal], 1.2, 20, f"{c.name}. {about}", [("workshop", 0.6), ("mining", 0.5)])


def electronics(c):
    s = c.sub
    if s == "component" or c.has("bulb", "sensor", "receiver", "transmitter", "module", "amplifier", "timer", "trigger"):
        return plain(c, "Electrical", ["lightbulb"] if c.has("bulb") else ["timer"] if c.has("timer") else ["circuit_board"] if c.has("module", "amplifier", "receiver", "transmitter", "board") else ["component"], ["#3E7B3A", "#C9A227"], 0.1, 20, f"{c.name}. An electronic part.",
                     [("electrical_minor", 1.0), ("electrical", 0.6), ("office", 0.2)])
    if s == "consumable" or c.has("battery", "tape"):
        return plain(c, "Electrical", (["battery_block"] if c.has("car", "9v", "lantern") else ["battery_cell"]) if c.has("battery") else ["tape_roll"], ["#26262A", "#C9A227"],
                     0.1 if not c.has("car") else 14.0, 20 if not c.has("car") else 1, f"{c.name}.", [("electrical_minor", 0.8), ("workshop", 0.4)],
                     needs=(("light",) if c.key == "battery_box" else ("power",)) if c.has("battery") else ("material",), art_p={"size": 1} if c.has("car") else None)
    shape = next((s for words, s in ELECTRONIC_SHAPES if c.has(*words) or any("_" in w and w in c.key for w in words)), "appliance")
    need = "radio" if c.has("radio", "ham", "walkie", "man_pack") else ("power" if c.has("generator") else "electronics")
    # The appliance shape is a toaster, a blender, a microwave or a hair dryer.
    art_p = {"kind": 1 if c.has("blender", "mixer", "juicer") else 2 if c.has("microwave", "oven") else 3 if c.has("dryer") else 0} if shape == "appliance" else None
    # Screens are dark glass; on other devices the second colour is a trim.
    second = "#1E2A33" if shape in ("tv", "phone", "laptop", "handheld_console") else "#C9A227"
    return plain(c, "Electrical", [shape], [pick(c.key, ["#26262A", "#5E6166", "#E8E6E0"]), second],
                 15.0 if c.has("generator", "tv") and not c.has("screen") else 0.6, 1, f"{c.name}. An electrical device; strip it for parts.",
                 [("electrical", 0.6), ("office", 0.4), ("general", 0.3)], needs=(need,), art_p=art_p)


# Fire starters: key -> (uses, reliability, refill item or "").
FIRE_STARTERS = {
    "matches": (12, 0.8, ""), "matchbox": (30, 0.85, ""), "lighter": (120, 0.92, "lighter_fluid"),
    "lighter_bbq": (150, 0.95, "lighter_fluid"), "lighter_disposable": (100, 0.9, ""), "lighter_battery": (200, 0.97, "battery_box"),
    "blow_torch": (60, 0.98, "propane_refill"),
}

# Lights: key -> (radius m, hours, power, refill item or "", needs a flame, burns away).
LIGHTS = {
    "candle": (4, 6, "flame", "", True, True), "torch": (7, 2, "flame", "", True, True),
    "flashlight_crafted": (11, 8, "battery", "battery_box", False, False), "hand_torch": (10, 8, "battery", "battery_box", False, False),
    "pen_light": (5, 6, "battery", "battery_box", False, False), "lantern_electric_crafted": (9, 14, "battery", "battery_box", False, False),
    "flash_light_angle_head": (12, 10, "battery", "battery_box", False, False), "flash_light_angle_head_army": (13, 12, "battery", "battery_box", False, False),
    "lantern_hurricane": (8, 10, "fuel", "oil", True, False), "lantern_hurricane_forged": (8, 12, "fuel", "oil", True, False),
    "lantern_propane": (10, 8, "fuel", "propane_refill", True, False),
}

# How a refill item reads in a description.
REFILL_WORDS = {"battery_box": "fresh batteries", "lighter_fluid": "lighter fluid", "propane_refill": "a propane refill", "oil": "oil"}

# Items whose only job is to refill a light or a fire starter (the sweep refills one with them).
REFILLS = {"lighter_fluid": "fire_start", "propane_refill": "light"}


def light_fire(c):
    if c.key in FIRE_STARTERS:
        uses, rel, refill = FIRE_STARTERS[c.key]
        shape = ["matches"] if c.has("matches", "matchbox") else ["blowtorch"] if c.has("blow") else ["lighter"]
        colors = [pick(c.key, ["#B03A2E", "#2E5E9E", "#26262A", "#C9A227"])] if shape != ["blowtorch"] else ["#2E5E9E"]
        it, needs = plain(c, "Tool", shape, colors, 0.05 if shape != ["blowtorch"] else 0.4, 1,
                          f"{c.name}. Lights campfires, candles, torches and lanterns: {uses} lights" + (f", refilled with {REFILL_WORDS[refill]}." if refill else "."),
                          [("kitchen", 0.6), ("general", 0.4), ("counter", 0.4)] if shape != ["blowtorch"] else [("general", 0.6), ("toolbox", 0.4), ("kitchen", 0.2)],
                          needs=("fire_start",), handling="light" if shape != ["blowtorch"] else "one_hand")
        it["fireStarter"] = {"uses": uses, "reliability": rel, "refill": refill}
        return it, needs
    if c.key in REFILLS:
        shape = ["bottle"] if c.has("fluid") else ["gas_bottle"]
        return plain(c, "Tool", shape, [pick(c.key, ["#C9A227", "#E8E6E0"])], 0.3, 1, f"{c.name}. Refills " + ("a lighter." if c.has("fluid") else "a propane lantern or a blowtorch."),
                     [("kitchen", 0.4), ("general", 0.4), ("toolbox", 0.4)], needs=(REFILLS[c.key],))
    if c.key in LIGHTS:
        radius, hours, power, refill, flame, burns = LIGHTS[c.key]
        shape = (["headlamp"] if c.has("head", "headlamp", "miner") else ["flashlight"] if c.has("flashlight", "flash", "pen") or power == "battery" and not c.has("lantern")
                 else ["lantern"] if c.has("lantern") else ["candle"] if c.has("candle") else ["torch"])
        colors = ["#7A5634", "#3A2E24", "#F39C12"] if shape == ["torch"] else [pick(c.key, ["#26262A", "#C0392B", "#2E5E9E", "#E8E6E0"])]
        how = {"battery": "on batteries", "fuel": "on fuel", "flame": "until it burns down"}[power]
        it, needs = plain(c, "Tool", shape, colors, 0.15 if c.has("pen", "candle") else 0.4, 1,
                          f"{c.name}. Lights {radius} m around you for {hours} hours {how}" + (f"; refill with {REFILL_WORDS[refill]}" if refill else "") +
                          (". Lit with a flame." if flame else ". The infected see a light at night."),
                          [("general", 0.6), ("toolbox", 0.4), ("kitchen", 0.2)], needs=("light",), handling="one_hand")
        it["light"] = {"radius": radius, "hours": hours, "power": power, "refill": refill, "needsFlame": flame, "burnsAway": burns}
        return it, needs
    if c.has("box"):
        # A box of candles is opened into candles (an unpacking recipe).
        return plain(c, "Tool", ["candle"], ["#C0392B"], 0.4, 1, f"{c.name}. Open it for the candles inside.", [("general", 0.6), ("toolbox", 0.4), ("kitchen", 0.2)],
                     needs=("material",), handling="one_hand")
    return plain(c, "Tool", [c.key], ["#8A8A8A"], 0.3, 1, f"{c.name}.", [("general", 0.4)], needs=("light",), handling="one_hand")


# What each seed grows into: AFTERFALL's own values. crop item, seconds of watered growth, harvest min-max, seeds back
# min-max, reaped (a grain or fibre: a scythe saves half of it), and how the growing plant looks.
CROPS = {
    # grain and fibre
    "wheat": ("wheat_sheaf", 1200, 3, 6, 1, 3, True, "grain"), "barley": ("barley_sheaf", 1140, 3, 6, 1, 3, True, "grain"),
    "rye": ("rye_sheaf", 1200, 3, 6, 1, 3, True, "grain"), "flax": ("flax", 1080, 3, 5, 1, 3, True, "grain"),
    "hemp": ("hemp_bundle", 1200, 3, 5, 1, 3, True, "grain"),
    # tall
    "corn": ("corn", 1200, 2, 4, 1, 2, False, "tall"), "sunflower": ("sunflower_head", 1320, 1, 2, 0, 1, False, "tall"),
    "tobacco": ("tobacco", 1200, 2, 3, 1, 2, False, "tall"), "hops": ("hops", 1200, 2, 4, 1, 2, False, "tall"),
    # vines and fruit on the ground
    "pumpkin": ("pumpkin", 1500, 1, 2, 1, 2, False, "vine"), "watermelon": ("watermelon", 1500, 1, 2, 1, 2, False, "vine"),
    "cucumber": ("cucumber", 960, 2, 4, 1, 2, False, "vine"), "zucchini": ("zucchini", 960, 2, 3, 1, 2, False, "vine"),
    "strawberry": ("strawberry", 900, 3, 6, 1, 2, False, "vine"), "tomato": ("tomato", 1080, 3, 5, 1, 2, False, "vine"),
    # leaves, heads, roots and pods
    "cabbage": ("cabbage", 1020, 1, 2, 1, 2, False, "leafy"), "broccoli": ("broccoli", 1020, 1, 2, 1, 2, False, "leafy"),
    "cauliflower": ("cauliflower", 1080, 1, 2, 1, 2, False, "leafy"), "lettuce": ("lettuce", 720, 2, 3, 1, 2, False, "leafy"),
    "spinach": ("spinach", 660, 2, 3, 1, 2, False, "leafy"), "kale": ("kale", 720, 2, 3, 1, 2, False, "leafy"),
    "carrot": ("carrots", 840, 3, 5, 1, 2, False, "leafy"), "red_radish": ("red_radish", 540, 3, 6, 1, 2, False, "leafy"),
    "turnip": ("turnip", 780, 2, 4, 1, 2, False, "leafy"), "onion": ("onion", 900, 2, 4, 1, 2, False, "leafy"),
    "leek": ("leek", 960, 2, 3, 1, 2, False, "leafy"), "garlic": ("garlic", 1080, 2, 4, 1, 2, False, "leafy"),
    "sugar_beet": ("sugar_beet", 1080, 2, 3, 1, 2, False, "leafy"), "sweet_potato": ("sweet_potato", 1020, 3, 5, 1, 2, False, "leafy"),
    "bell_pepper": ("bell_pepper", 1080, 2, 4, 1, 2, False, "leafy"), "habanero": ("pepper_habanero", 1080, 3, 5, 1, 2, False, "leafy"),
    "jalapeno": ("pepper_jalapeno", 1080, 3, 5, 1, 2, False, "leafy"), "greenpeas": ("greenpeas", 840, 3, 5, 1, 2, False, "leafy"),
    "soybeans": ("soybeans", 960, 3, 5, 1, 2, False, "leafy"), "potato": ("potato", 900, 3, 5, 1, 2, False, "leafy"),
    # herbs
    "basil": ("basil", 660, 2, 4, 1, 2, False, "leafy"), "chives": ("chives", 600, 2, 4, 1, 2, False, "leafy"),
    "cilantro": ("cilantro", 600, 2, 4, 1, 2, False, "leafy"), "oregano": ("oregano", 660, 2, 4, 1, 2, False, "leafy"),
    "parsley": ("parsley", 660, 2, 4, 1, 2, False, "leafy"), "rosemary": ("rosemary", 780, 2, 4, 1, 2, False, "leafy"),
    "sage": ("sage", 720, 2, 4, 1, 2, False, "leafy"), "thyme": ("thyme", 720, 2, 4, 1, 2, False, "leafy"),
    "mint": ("mint_herb", 600, 2, 4, 1, 2, False, "leafy"), "lemon_grass": ("lemon_grass", 780, 2, 4, 1, 2, False, "leafy"),
    "black_sage": ("black_sage", 720, 2, 4, 1, 2, False, "leafy"), "broadleaf_plantain": ("plantain", 660, 2, 4, 1, 2, False, "leafy"),
    "comfrey": ("comfrey", 720, 2, 4, 1, 2, False, "leafy"), "common_mallow": ("common_mallow", 720, 2, 4, 1, 2, False, "leafy"),
    "wild_garlic": ("wild_garlic", 780, 2, 4, 1, 2, False, "leafy"),
    # flowers
    "chamomile": ("chamomile", 780, 2, 4, 1, 2, False, "flower"), "lavender": ("lavender", 840, 2, 4, 1, 2, False, "flower"),
    "marigold": ("marigold", 780, 2, 4, 1, 2, False, "flower"), "rose": ("roses", 960, 2, 3, 1, 2, False, "flower"),
    "poppy": ("poppies", 840, 2, 4, 1, 2, False, "flower"),
}

# The loose seed a packet opens into (recipes.py) when it is not "<crop>_seed".
SEED_OF = {"potato": "seed_potato", "sunflower": "sunflower_seeds"}

# Fertiliser and crop sprays: effect, plots one item treats, what is left when it is used up.
GARDEN = {
    "fertilizer": ("fertilize", 6, ""), "compost_bag": ("fertilize", 4, ""),
    "gardening_spray_aphids": ("protect", 5, "gardening_spray"), "gardening_spray_cigarettes": ("protect", 5, "gardening_spray"),
    "gardening_spray_milk": ("protect", 5, "gardening_spray"), "slug_repellent": ("protect", 4, ""),
}


# Pet food a person can eat (there are no pets or livestock to feed it to): shape, colours, weight, stack, kcal, the tin it
# leaves (a sealed tin) or "", thirst, and what it is.
PET_FOOD = {
    "dogfood": (["can"], ["#8A8F96", "#8A3A2E"], 0.42, 6, 380, "tin_can", 0,
                "A can of dog food: meaty chunks in jelly. Made for a dog, it is still a meal for a person with nothing better."),
    "cat_treats": (["packet"], ["#3E6E8E", "#E8C04A"], 0.08, 10, 120, "", -2,
                   "A pouch of crunchy cat treats: a dry, fishy mouthful for a person, if it comes to that."),
    "cat_food_bag": (["sack"], ["#3E6E8E", "#E8E6E0"], 0.5, 2, 900, "", -8,
                     "A small bag of dry cat food. Hard, salty and fishy, but it fills a person, never spoils and leaves them thirsty."),
    "dog_food_bag": (["sack"], ["#8A3A2E", "#E8C04A"], 0.8, 2, 1300, "", -8,
                     "A small bag of dry dog food. Hard and bland, but it fills a person, never spoils and leaves them thirsty."),
}


def pet_food(c):
    """Pet food as a person's food: it does not spoil; the dry kind makes thirsty, the tin needs opening."""
    shape, colors, weight, stack, kcal, tin, thirst, what = PET_FOOD[c.key]
    it, _ = plain(c, "FoodMedicine", shape, colors, weight, stack, f"{c.name}. {what}", [("store", 0.6), ("kitchen", 0.3), ("barn", 0.4)],
                  tags=("food",), art_p={"h": 0.11, "r": 0.038} if tin else None)
    it["food"] = {"calories": kcal, "hunger": round(kcal / 8.0), "thirst": thirst, "freshHours": 0, "cookable": False, "unsafeRaw": False,
                  "cookMinutes": 20, "returns": tin, "group": "canned" if tin else "snack"}
    if tin:
        it["food"]["sealed"] = True
        it["description"] += " Sealed: open it with a can opener or a knife."
    return it, ["food"]


def crop_of(key):
    return key.replace("_bag_seed", "").replace("_seeds", "").replace("_seed", "")


# What a packet's seeds are called, and what they grow into, where the word of the key does not say it.
SEED_WORDS = {"chives": "chive", "greenpeas": "green pea", "hops": "hop", "jalapeno": "jalapeño", "lemon_grass": "lemongrass", "soybeans": "soybean"}
CROP_WORDS = {"bell_pepper": "bell peppers", "carrot": "carrots", "chives": "chives", "cucumber": "cucumbers", "greenpeas": "green peas",
              "habanero": "habanero peppers", "hops": "hops", "jalapeno": "jalapeño peppers", "leek": "leeks", "marigold": "marigolds",
              "onion": "onions", "poppy": "poppies", "potato": "potatoes", "pumpkin": "pumpkins", "red_radish": "red radishes", "rose": "roses",
              "soybeans": "soybeans", "strawberry": "strawberries", "sugar_beet": "sugar beets", "sunflower": "sunflowers",
              "sweet_potato": "sweet potatoes", "tomato": "tomatoes", "turnip": "turnips", "watermelon": "watermelons"}


def farming(c):
    k = c.key
    if k in ("poppies", "poppy_pods", "sunflower_head", "seed_paste", "seed_paste_bowl"):
        return farm_produce(c)
    if c.sub in ("seed", "seed_packet_empty") or c.has("seed", "seeds"):
        crop = crop_of(k)
        spec = CROPS.get(crop)
        name = SEED_WORDS.get(crop, crop.replace("_", " "))
        grows = CROP_WORDS.get(crop, name)
        if c.has("bag"):
            # A packet opens into its loose seeds (recipes.py): that recipe is what it is for.
            return plain(c, "Natural", ["seed_packet"], ["#C9A26B", color_of(c.tokens, "#3E7B3A")], 0.05, 10,
                         f"{c.name}. A packet of {name} seeds; open it for the seeds.", [("barn", 1.0), ("store", 0.3)])
        it, needs = plain(c, "Natural", ["nuts", "seed_packet"], ["#C9A26B", color_of(c.tokens, "#3E7B3A")], 0.01, 50,
                          f"{c.name}. Plant them in a planter bed or a tilled plot and keep them watered; they grow into {grows}.",
                          [("barn", 1.0), ("store", 0.3)], needs=("farming",))
        if spec:
            crop_item, grow, lo, hi, slo, shi, reap, form = spec
            it["seed"] = {"crop": crop_item, "growSeconds": grow, "yieldMin": lo, "yieldMax": hi, "seedReturnMin": slo, "seedReturnMax": shi,
                          "reap": reap, "form": form}
        return it, needs
    if k in GARDEN:
        effect, uses, empty = GARDEN[k]
        spray = effect == "protect"
        if spray:
            it, needs = plain(c, "Natural", ["spray_bottle"], ["#3E7B3A", "#E8E6E0"] if k != "slug_repellent" else ["#5A7A8A", "#E8E6E0"], 0.6, 1,
                              f"{c.name}. Spray it on a growing crop and pests leave it alone: one more crop at harvest. Treats {uses} plots.",
                              [("barn", 0.6), ("store", 0.2)], needs=("farming",))
        else:
            it, needs = plain(c, "Natural", ["sack"], ["#5A3A24" if k == "compost_bag" else "#B8996B", "#3E7B3A"], 1.2, 1,
                              f"{c.name}. Work it into a plot's soil and the crop grows half again as fast. Treats {uses} plots.",
                              [("barn", 1.0), ("store", 0.3)], needs=("farming",))
        it["garden"] = {"effect": effect, "uses": uses, "empty": empty}
        return it, needs
    if c.sub == "fertilizer" or c.has("dung"):
        it, needs = plain(c, "Natural", ["dung"], ["#5A4632", "#3A2E22"], 0.8, 10,
                          f"{c.name}. Manure: work it into a plot's soil and the crop grows half again as fast.", [("barn", 1.0)], needs=("farming",))
        it["garden"] = {"effect": "fertilize", "uses": 1, "empty": ""}
        return it, needs
    if k == "gardening_spray":
        return plain(c, "Natural", ["spray_bottle"], ["#E8E6E0", "#3E7B3A"], 0.5, 1,
                     f"{c.name}. An empty garden sprayer: mix a crop spray in it (soap, tobacco or milk with water).", [("barn", 0.6), ("store", 0.2)])
    if k in PET_FOOD:
        return pet_food(c)
    if c.sub == "animal_feed" or c.has("food", "treats", "feed"):
        return plain(c, "Natural", ["sack"], ["#B8996B", "#B03A2E"], 2.0, 4, f"{c.name}. Animal feed.", [("barn", 0.8), ("store", 0.3)], needs=("animals",))
    if c.has("spray", "repellent"):
        return plain(c, "Natural", ["spray_bottle"], ["#3E7B3A", "#E8E6E0"], 0.6, 1, f"{c.name}. Treats crops.", [("barn", 0.6)], needs=("farming",))
    if c.has("scythe"):
        return tool(c)
    return plain(c, "Natural", [c.key], ["#8A6A4A"], 0.5, 4, f"{c.name}. Farm supplies.", [("barn", 0.6)], needs=("animals",))


def farm_produce(c):
    """Harvested flowers and seed heads that break down into their seeds, and the paste ground from seeds."""
    k = c.key
    if k == "sunflower_head":
        it, _ = plain(c, "Natural", ["sunflower_head"], ["#E8B92A", "#4A3424", "#6E8A3A"], 0.4, 4,
                      f"{c.name}. A ripe sunflower head; break it down for its seeds.", [("barn", 0.4)])
        it["salvage"] = ["sunflower_seeds:12"]
        return it, ["salvage"]
    if k == "poppies":
        it, _ = plain(c, "Natural", ["flowers"], ["#C8322A", "#4E7A3A", "#2A2422"], 0.05, 10,
                      f"{c.name}. Cut red poppies; when they fade, the seed pods are left.", [("barn", 0.3)])
        it["salvage"] = ["poppy_pods:2"]
        return it, ["salvage"]
    if k == "poppy_pods":
        it, _ = plain(c, "Natural", ["seed_pod"], ["#9AA86A", "#5A6A3A"], 0.02, 20,
                      f"{c.name}. Dry seed pods; break them open for poppy seeds.", [("barn", 0.3)])
        it["salvage"] = ["poppy_seed:6"]
        return it, ["salvage"]
    bowl = k == "seed_paste_bowl"
    it, _ = plain(c, "FoodMedicine", ["bowl"] if bowl else ["jar"], ["#E8E2D6", "#B89A62"] if bowl else ["#B89A62", "#8A8F96", "#E8E2D6"], 0.35 if bowl else 0.25, 4,
                  f"{c.name}. Seeds ground to a rich paste" + (" in a bowl." if bowl else "."), [("kitchen", 0.3), ("barn", 0.2)],
                  art_p={"fill": 0.6} if bowl else {"fill": 0.8})
    it["food"] = {"calories": 320, "hunger": 26, "thirst": 0, "freshHours": 168, "cookable": False, "unsafeRaw": False, "cookMinutes": 20,
                  "returns": "bowl" if bowl else "", "group": "condiment"}
    it["tags"] = sorted(set(it["tags"]) | {"food"})
    return it, ["food"]


def animal_kind(c):
    """The animal of a head or skull (the `kind` parameter of those shapes)."""
    if c.has("raccoon"):
        return 6
    for kind, words in ((0, ("cow", "bull", "calf", "angus", "holstein", "simmental")), (1, ("deer", "fawn", "buck", "doe", "stag")),
                        (2, ("pig", "piglet", "boar", "sow", "landrace")), (3, ("sheep", "lamb", "ram", "ewe")), (4, ("rabbit", "bunny", "hare")),
                        (5, ("chicken", "hen", "rooster", "chick", "turkey", "duck", "goose")), (6, ("mouse", "rat", "raccoon", "squirrel", "rodent"))):
        if c.has(*words):
            return kind
    return 0


def animal_product(c):
    if c.sub == "head":
        kind = animal_kind(c)
        # Females, young and small animals carry no horns or antlers.
        horns = 0 if c.has("doe", "fawn", "calf", "heifer", "lamb", "ewe", "kit", "piglet", "sow", "hen", "chick", "poult", "rabbit", "bunny") else 1
        default = {2: "#D9A08C", 5: "#5A4632" if c.has("turkey") else "#E8E2D6"}.get(kind, "#8A6A4A")
        nose = "#D9A441" if kind == 5 else "#3A2A24"
        if kind == 6:
            # The kit has no raccoon head: it names its own shape and shows the stand-in.
            return plain(c, "Natural", ["raccoon_head"], ["#7A7068"], 1.0, 1, f"{c.name}. Butchering leftovers.", [("barn", 0.2)])
        art_p = {"kind": kind, "horns": horns}
        if kind == 0:
            # The breeds by their coats: Angus black, Holstein black with a blaze, Simmental red with a white face. So dark a coat
            # is lit more strongly in the icon (ItemIconArt.Finish), and a little less dark it would come out gray.
            if c.has("angus"):
                default, nose = "#25201E", "#5A4E49"
            elif c.has("holstein"):
                default, art_p["face"] = "#332E2C", 1
            elif c.has("simmental"):
                default, nose, art_p["face"] = "#A5673A", "#C79A88", 2
        elif kind == 4:
            default = "#8C7C68" if c.has("appalachian") else "#6E5A44" if c.has("swamp") else "#A58C6C"
        return plain(c, "Natural", ["animal_head"], [color_of(c.tokens, default), nose, "#D9CBB0"], 3.0, 1, f"{c.name}. Butchering leftovers.", [("barn", 0.2)],
                     art_p=art_p)
    if c.sub == "bone" or c.has("skull", "bone", "teeth", "tusk", "fragment"):
        return plain(c, "Natural", ["skull"] if c.has("skull") else ["teeth"] if c.has("teeth", "tusk") else ["bones"], ["#E3D9C1"], 0.5 if c.has("skull") else 0.1,
                     4 if c.has("skull") else 20, f"{c.name}. Bone.", [("barn", 0.4)], art_p={"kind": animal_kind(c)} if c.has("skull") else None)
    if c.sub == "hide" or c.has("cow", "deer", "pig", "sheep", "rabbit", "lamb", "fawn", "calf", "piglet"):
        return plain(c, "Natural", ["hide"], [color_of(c.tokens, "#8A6A4A")], 2.0, 4, f"{c.name}. A raw hide; tan it into leather.", [("barn", 0.4)])
    if c.has("feather"):
        return plain(c, "Natural", ["feathers"], ["#E8E6E0"], 0.01, 50, f"{c.name}.", [("barn", 0.6)])
    if c.sub == "mineral":
        return industrial(c)
    return plain(c, "Natural", [c.key], ["#B8996B"], 0.05, 20, f"{c.name}.", [("barn", 0.4)])


# Tackle: role, the chance it adds to a cast, the chance a hook or lure is lost with a fish.
TACKLE = {"fishing_hook": ("hook", 0.0, 0.12), "fishing_hook_bone": ("hook", 0.0, 0.25), "fishing_hook_forged": ("hook", 0.0, 0.08),
          "jig_lure": ("lure", 0.1, 0.06), "minnow_lure": ("lure", 0.12, 0.06), "bobber": ("float", 0.05, 0.0),
          "chum": ("bait", 0.15, 0.0), "fish_guts": ("bait", 0.12, 0.0), "fish_roe_sac": ("bait", 0.1, 0.0),
          "fishing_rod": ("rod", 0.05, 0.0), "crafted_fishing_rod": ("rod", 0.0, 0.0), "fishing_net": ("net", 0.0, 0.0)}

# Traps: the structure each becomes when set, what it catches, the mean game hours to a catch baited.
TRAPS = {"trap_snare": ("set_snare", ["dead_rabbit", "dead_squirrel"], 16), "trap_stick": ("set_snare", ["dead_bird", "dead_squirrel"], 18),
         "trap_mouse": ("set_spring_trap", ["dead_mouse", "dead_rat"], 8),
         "trap_box": ("set_cage_trap", ["dead_rabbit", "dead_squirrel", "dead_bird"], 14),
         "trap_crate": ("set_cage_trap", ["dead_rabbit", "dead_rat", "dead_squirrel"], 14),
         "trap_cage": ("set_cage_trap", ["dead_rabbit", "dead_squirrel", "dead_rat"], 12)}


# Bait that is not a worm: guts and chum look like the meat they are, roe like a cluster of eggs.
BAIT_ART = {"fish_guts": (["meat"], ["#9C3B3B", "#7A5A3A"]), "chum": (["meat"], ["#8E4A3E", "#B87A6A"]),
            "fish_roe_sac": (["bunch"], ["#E8742A", "#F2A65A"])}


def tackle(it, key):
    role, bonus, loss = TACKLE[key]
    it["tackle"] = {"role": role, "bonus": bonus, "lossChance": loss} if loss else {"role": role, "bonus": bonus}
    return it


def fishing(c):
    if c.key in ("fishing_rod_break", "broken_fishing_net"):
        return plain(c, "Tool", ["fishing_rod"] if c.has("rod") else ["net"], ["#2B2B2B", "#C9A227"] if c.has("rod") else ["#B8996B"], 0.7, 1,
                     f"{c.name}. Mend it with new line." if c.has("rod") else f"{c.name}. Mend it with twine.", [("barn", 0.4)])
    if c.key == "gaffhook":
        it, needs = weapon_like(c, "awl", ToolDefaults("Weapon", 7, 0.7, "Stab", 1.6), [("barn", 0.4), ("general", 0.2)], weight=0.9)
        it["description"] = f"{c.name}. A hook on a pole for landing big fish; it stabs as well."
        return it, needs
    if c.key in TACKLE and TACKLE[c.key][0] in ("hook", "lure", "float", "bait"):
        role = TACKLE[c.key][0]
        shape, colours = BAIT_ART.get(c.key, (["grub"] if role == "bait" else ["hook"] if role == "hook" else ["fishing_lure"], ["#C9A227", "#C0392B"]))
        it, needs = plain(c, "Natural", shape, colours, 0.02, 20, f"{c.name}. Fishing tackle: " + {"hook": "a hook for a rod's line.", "lure": "a lure for a rod's line; fish take it more often.",
                                                                                           "float": "a float that shows a bite.", "bait": "bait; one is used per cast."}[role],
                          [("barn", 0.6), ("general", 0.3)], needs=("fishing",))
        return tackle(it, c.key), needs
    if c.sub == "bait" or c.has("chum", "guts", "roe", "lure", "hook", "bobber"):
        return plain(c, "Natural", ["grub"] if c.has("worm", "grub", "bait", "chum", "guts", "roe") and not c.has("hook", "lure", "bobber") else ["hook"] if c.has("hook") else ["fishing_lure"],
                     ["#C9A227", "#C0392B"], 0.02, 20, f"{c.name}. Fishing tackle.", [("barn", 0.6), ("general", 0.3)], needs=("fishing",))
    if c.has("rod"):
        it, _ = weapon_like(c, "fishing_rod", ToolDefaults("Weapon", 3, 0.8, "Bash", 2.0, actions=("fish",)), [("barn", 0.6), ("general", 0.3)], weight=0.8)
        it["description"] = f"{c.name}. Cast it from the water's edge with a hook or a lure carried."
        return tackle(it, c.key) if c.key in TACKLE else it, ["fishing", "melee"]
    if c.key in TRAPS:
        sets, catches, hours = TRAPS[c.key]
        it, needs = plain(c, "Tool", ["trap"], ["#8A8F96", "#9C7048"], 1.5, 1, f"{c.name}. Set it on the ground and bait it with food; it catches small game.",
                          [("barn", 0.6), ("general", 0.2)], needs=("trapping",))
        it["trap"] = {"catches": catches, "hours": hours, "sets": sets}
        return it, needs
    if c.has("net"):
        it, needs = plain(c, "Tool", ["net"], ["#B8996B"], 1.0, 1, f"{c.name}. Cast it from the water's edge for small fish.", [("barn", 0.5)], needs=("fishing",))
        return tackle(it, c.key) if c.key in TACKLE else it, needs
    return plain(c, "Salvaged", [c.key], ["#8A8A8A"], 0.3, 4, f"{c.name}.", [("barn", 0.3)])


# Sleeping bags: the morale a colonist sleeping in one gets (cheap bags none). Tents: the structure each pitches.
SLEEPING_BAGS = {"sleeping_bag_cheap": 0, "sleeping_bag_cheap_green": 0, "sleeping_bag": 2, "sleeping_bag_hide": 2, "sleeping_bag_high_quality": 3}
TENTS = {"tent": "pitched_tent", "camping_tent_kit": "pitched_tent", "hide_tent": "pitched_hide_tent", "improvised_tent_kit": "pitched_improvised_tent"}


def camping(c):
    if c.sub == "sleeping" or c.has("sleeping"):
        it, needs = plain(c, "Tool", ["sleeping_bag"], [color_of(c.tokens, "#2E5E9E"), "#26262A"], 2.0, 1, f"{c.name}. Lay it out as a bed away from home.",
                          [("general", 0.4), ("store", 0.3)], needs=("sleep",), handling="carried")
        it["camp"] = {"pitches": "laid_sleeping_bag", "comfort": SLEEPING_BAGS.get(c.key, 1)}
        return it, needs
    if c.sub == "tent" or c.has("tent"):
        it, needs = plain(c, "Tool", ["tent_bag"], ["#7A5A3A" if c.has("hide") else "#3E7B3A", "#26262A"], 4.0, 1, f"{c.name}. Pitch it as a shelter and a bed.",
                          [("general", 0.3), ("store", 0.2)], needs=("camp",), handling="carried")
        it["camp"] = {"pitches": TENTS.get(c.key, "pitched_tent")}
        return it, needs
    if c.has("magnesium"):
        # Shavings from the block and a strike of its steel: many fires, less sure than a match.
        it = item(c, "Tool", 0.08, color="#9EA3A8", tags=["fire"], handling="light", desc=f"{c.name}. Scrape shavings and strike sparks into them: many fires, less sure than a match.")
        it["fireStarter"] = {"uses": 60, "reliability": 0.7, "refill": ""}
        it["art"] = art(["fire_steel"], ["#B8BCC2", "#2B2B2B"])
        it["loot"] = loot(("general", 0.3), ("store", 0.3))
        return it, ["fire_start"]
    if c.has("firestarter", "twigs", "shavings"):
        it, needs = plain(c, "Natural", ["sticks"] if c.has("twigs", "shavings") else ["packet"], ["#9C7048"], 0.1, 20, f"{c.name}. Tinder.", [("general", 0.4), ("barn", 0.3)], burn=10)
        return it, (["fuel"] if c.has("firestarter") else needs)
    if c.has("compass"):
        return plain(c, "Tool", ["compass"], ["#C9A227", "#E8E6E0"], 0.1, 1, f"{c.name}. Points north.", [("general", 0.3)], needs=("navigation",))
    return cookware(c)


def vehicle_part(c):
    k = c.key
    shape = (["tire"] if c.has("tire") and not c.has("pump") else ["tire_pump"] if c.has("pump") else ["battery_block"] if c.has("battery") else
             ["battery_charger"] if c.has("charger") else ["car_door"] if c.has("door", "hood", "trunk_door") else ["windshield"] if c.has("window", "windshield") else
             ["gas_tank"] if c.has("gas", "tank", "jerry", "petrol") else ["muffler"] if c.has("muffler") else
             ["brake_disc"] if c.has("brake") else ["spring"] if c.has("suspension") else
             ["car_seat"] if c.has("seat") else ["car_jack"] if c.has("jack") else ["lug_wrench"] if c.has("lug") else
             ["hood_ornament"] if c.has("ornament") else ["light_bar"] if c.has("lightbar") else ["trunk_lid"] if c.has("trunk") else [c.key])
    if c.has("jack", "lug"):
        return tool(c)
    weight = 10.0 if c.has("door", "seat", "hood", "trunk", "tank") else (8.0 if c.has("tire", "window", "windshield") else 4.0)
    return plain(c, "Mechanical", shape, [pick(c.key, ["#5E6166", "#26262A", "#8A8F96"])], weight, 1,
                 f"{c.name}. A vehicle part.", [("workshop", 0.4)], needs=("vehicle_parts",), handling="carried",
                 art_p={"size": 1} if shape == ["battery_block"] else None)


def security(c):
    if c.has("padlock"):
        return plain(c, "Mechanical", ["padlock"], ["#B8BCC2", "#C9A227"], 0.3, 1, f"{c.name}. Locks a door or a crate.", [("toolbox", 0.4), ("general", 0.3)], needs=("locks",))
    return plain(c, "Mechanical", ["keycard"] if c.has("card") else ["key"], ["#C9A227"], 0.02, 1, f"{c.name}. Opens something somewhere.", [("office", 0.2), ("general", 0.2)], needs=("locks",))


ELECTRONIC_SHAPES = [
    (("walkie",), "walkie_talkie"), (("radio", "ham", "man_pack"), "radio"), (("tv", "television"), "tv"), (("laptop", "computer"), "laptop"),
    (("remote",), "remote"), (("phone", "cell", "pager"), "phone"), (("headphones", "earbuds"), "headphones"), (("calculator",), "calculator"),
    (("camera",), "camera"), (("speaker",), "speaker"), (("clock", "alarm"), "alarm_clock"), (("game", "console", "gameboy"), "handheld_console"),
    (("cassette", "tape"), "cassette"), (("cd", "disc"), "disc"), (("vhs", "video"), "video_tape"), (("solar",), "solar_panel"),
    (("dryer", "hairdryer"), "hair_dryer"), (("razor", "shaver"), "electric_razor"), (("smoke", "detector"), "smoke_detector"),
    (("hair_iron", "curling", "straightener"), "hair_iron"), (("microphone",), "microphone"), (("power_bar", "power_strip"), "extension_cord"),
    (("electronics_scrap",), "circuit_board"),
    (("antenna",), "antenna"), (("motor",), "motor_small"), (("fuse",), "fuse"), (("cable", "cord"), "cable_coil"),
    (("generator",), "generator"),
]


# Comforts (ComfortStats): what an odd household thing does for a settlement while it is in storage. Each kind counts once
# towards colonists' morale (MoraleRules); the item keeps any other use it has.
COMFORT_GAMES = ("dice", "tarot", "spirit_board", "backgammon", "card_deck", "checker", "chess", "poker", "cards", "domino", "dominoes", "mahjong")
COMFORT_SPORT = ("baseball", "basketball", "football", "soccer", "tennis", "golf", "birdie", "pool_ball", "dart", "ball", "frisbee")
COMFORT_TOYS = ("toy", "doll", "plush", "plushabug", "bricktoys", "cube", "hobby_horse", "rubberducky", "rat_figurine", "yoyo", "cap_gun", "sparklers",
                "crayons", "teddy", "big")
COMFORT_DECOR = ("christmas", "ornament", "wreath", "snow_globe", "book_prop", "book_fancy_prop", "frame")
COMFORT_CURIOS = ("badge", "medal", "meteorite", "hominid", "specimen", "suspicious_package")
COMFORT_WRITING = ("clipboard", "correction", "eraser", "marker", "pen_fancy", "staples", "scissors_blunt", "hole_puncher", "stapler")
COMFORT_HYGIENE = ("hairgel", "hairspray", "sponge", "toilet_brush", "straight_razor", "cologne", "perfume", "comb", "razor", "toothbrush",
                   "toothpaste", "tissue")
COMFORT_TABLEWARE = ("plate", "fork", "spoon", "spork", "chopsticks", "plastic_knife", "cocktail_umbrella", "plastic_tray", "straw", "cutting_board")


def comfort_kind(c):
    """The comfort kind of an odd household thing that has no other use, or None."""
    def any_of(words):
        return any(c.has(w) or ("_" in w and w in c.key) or c.key == w for w in words)
    for kind, words in (("hygiene", COMFORT_HYGIENE), ("games", COMFORT_GAMES), ("sport", COMFORT_SPORT), ("writing", COMFORT_WRITING),
                        ("tableware", COMFORT_TABLEWARE), ("decor", COMFORT_DECOR), ("curios", COMFORT_CURIOS), ("toys", COMFORT_TOYS)):
        if any_of(words):
            return kind
    return None


COMFORT_WORDS = {"games": "a game for the evenings", "hygiene": "something to wash or groom with", "sport": "something to play sport with",
                 "decor": "a decoration", "tableware": "tableware", "toys": "a toy", "curios": "a curiosity", "writing": "something to write with",
                 "screens": "a screen with power to run it", "films": "a film with a screen and power to play it",
                 "cosmetics": "makeup or a mirror", "instruments": "an instrument to play", "band": "an electric instrument with power to play it",
                 "instrument_kit": "something for the instruments, with one to play",
                 "tobacco": "tobacco for the smokers", "pipes": "a pipe with tobacco to smoke in it",
                 "music": "music with power to play it", "headphones": "a pair of headphones with a player and power", "grooming": "a luxury with power to run it"}


def as_comfort(it, kind):
    """Makes an item a comfort: a settlement with one in storage cheers its colonists (`comfort`)."""
    it["comfort"] = {"kind": kind}
    it["description"] = (it.get("description", "").rstrip(".") + ". " if it.get("description") else "") + \
        f"Kept in a settlement's storage, {COMFORT_WORDS[kind]} lifts colonists' morale."
    return ["comfort"]


# Odd household things whose model is not found by their words.
KEY_SHAPES = {"big": (["teddy"], None), "plushabug": (["teddy"], None), "rubberducky": (["rubber_duck"], None), "hobby_horse": (["hobby_horse"], None),
              "large_meteorite": (["rock"], {"count": 1, "r": 0.09}), "makeup_football": (["cosmetic_jar"], {"kind": 1}),
              "saxophone": (["brass_instrument"], {"kind": 1}), "trumpet": (["brass_instrument"], {"kind": 0}),
              "drumstick": (["drum_stick"], None), "tuning_fork": (["tuning_fork"], None), "magnifying_glass": (["magnifier"], None), "tsquare": (["t_square"], None),
              "revolver_cap_gun": (["revolver"], {"l": 0.1}), "rifle_cap_gun": (["long_gun"], {"l": 0.55}), "cap_gun_cap": (["cap_roll"], None),
              "cap_gun_cap_box": (["box"], None), "suspicious_package": (["box"], None), "spirit_board": (["board_game"], {"kind": 1}),
              "backgammon_board": (["board_game"], {"kind": 0}), "book_prop": (["book"], None), "book_fancy_prop": (["book"], None),
              "plastic_tray": (["tray"], None), "sparklers": (["sparkler"], {"count": 3}), "yoyo": (["yoyo"], None),
              "hole_puncher": (["stapler"], {"kind": 1}), "stapler": (["stapler"], {"kind": 0}), "cologne": (["perfume"], {"kind": 1}),
              "perfume": (["perfume"], {"kind": 0})}

# Names that said too little ("Big") or named another game's mascot.
NAME_FIXES = {"big": "Large Plush Raccoon", "cube": "Puzzle Cube", "plushabug": "Plush Bug", "magnifying_glass": "Magnifying Glass"}

# Colours the words do not give.
KEY_COLORS = {"pinecone": "#7A5030", "rubberducky": "#E8C02E", "big": "#7E7A74", "plushabug": "#3E7B3A", "snow_globe": "#7A4E2E",
              "hobby_horse": "#8A5A3A", "yoyo": "#B03A2E", "toy_plane": "#B03A2E", "eraser": "#E89AA4", "straw": "#B03A2E",
              "sparklers": "#7E7A74", "golf_tee": "#E8E6E0", "dart": "#B03A2E", "cap_gun_cap": "#C0392B"}

HOUSEHOLD_SHAPES = [
    (("guitar_pick",), ["guitar_pick"]), (("banjo",), ["banjo"]), (("violin",), ["violin"]), (("guitar", "keytar"), ["guitar"]), (("harmonica",), ["harmonica"]), (("whistle",), ["whistle"]), (("flute", "recorder"), ["recorder"]), (("saxophone", "trumpet"), ["brass_instrument"]),
    (("drumstick", "tuning"), ["drumstick"]), (("ball", "basketball", "football", "baseball", "birdie"), ["ball"]),
    (("dart",), ["dart"]), (("golf_tee",), ["golf_tee"]), (("cigar", "cigarillo"), ["cigar"]), (("cigarette", "tobacco"), ["cigarette_pack"]),
    (("smoking_pipe", "pipe"), ["smoking_pipe"]), (("rubber_duck", "duck"), ["rubber_duck"]), (("doll",), ["doll"]), (("toy_car", "car"), ["toy_car"]),
    (("bricktoys", "block"), ["toy_block"]), (("figure", "figurine", "statue"), ["figurine"]),
    (("plane", "airplane"), ["toy_plane"]), (("chew",), ["bones"]),
    (("toy", "plush", "bear", "frog", "rubber", "badger", "fox", "squirrel", "beaver", "mole", "hedgehog", "dog", "bunny", "spider"), ["teddy"]),
    (("coin",), ["coin"]), (("medal", "badge"), ["medal"]), (("goblet",), ["cup"]), (("clay_plate",), ["plate"]), (("trophy",), ["trophy"]), (("diamond", "ruby", "sapphire", "emerald", "amethyst", "crystal", "gem"), ["gem"]),
    (("lipstick",), ["lipstick"]), (("hairspray",), ["spray_can"]), (("makeup", "eyeshadow", "foundation", "hairdye", "hairgel", "nail", "polish"), ["cosmetic_jar"]),
    (("towel",), ["towel"]), (("doily", "napkins"), ["cloth"]), (("pillow",), ["pillow"]), (("pocketwatch",), ["pocketwatch"]), (("alarm",), ["alarm_clock"]), (("clock",), ["clock"]), (("binocular",), ["binoculars"]),
    (("vase",), ["vase"]), (("plant_pot", "flowerpot", "flower_pot"), ["plant_pot"]), (("handcuffs",), ["handcuffs"]), (("hanger",), ["hanger"]),
    (("mousetrap",), ["mousetrap"]), (("flare",), ["flare"]),
    (("camera",), ["camera"]), (("umbrella",), ["umbrella"]), (("mirror",), ["mirror"]),
    (("calculator",), ["calculator"]), (("scissors",), ["scissors"]), (("dice", "cube"), ["dice"]), (("card", "tarot", "poker"), ["playing_cards"]),
    (("chess", "checker"), ["chess_piece"]), (("backgammon",), ["board_game"]), (("vhs",), ["video_tape"]), (("disc",), ["disc"]), (("sponge",), ["sponge"]), (("soap",), ["soap"]),
    (("extinguisher",), ["extinguisher"]), (("oxygen",), ["gas_bottle"]), (("razor",), ["razor"]), (("toothbrush",), ["toothbrush"]), (("comb",), ["comb"]),
    (("hairbrush", "brush"), ["hairbrush"]), (("specimen", "fetal"), ["jar"]), (("hominid_skull_fragment",), ["bones"]), (("hominid",), ["human_skull"]), (("skull",), ["skull"]),
    (("snow_globe", "globe"), ["snow_globe"]), (("marker",), ["marker"]), (("pen",), ["pen"]), (("pencil", "crayons"), ["pencil"]), (("eraser",), ["eraser"]),
    (("filter", "filters", "tablets", "staples", "papers"), ["box"]), (("poison", "repellent", "fluid", "correction"), ["bottle"]), (("line",), ["spool"]),
    (("bullhorn",), ["bullhorn"]), (("christmas", "ornament", "wreath"), ["ornament"]), (("bell",), ["bell"]),
    (("money",), ["money"]), (("credit",), ["card"]), (("frame",), ["picture_frame"]), (("photo",), ["photo"]), (("stapler", "hole"), ["stapler"]),
    (("toilet",), ["paper_roll"]), (("perfume", "cologne"), ["perfume"]), (("toothpaste",), ["tube"]),
    (("cork",), ["cork"]), (("pinecone",), ["pinecone"]), (("straw",), ["straw"]), (("rubber_band",), ["rubber_band"]), (("paperclip",), ["paperclip"]),
]


def household(c):
    if c.has("goblet", "flask"):
        return cookware(c)
    if c.has("magnesium") or "firestarter" in c.key:
        return camping(c)
    if c.key in ("magnifying_glass", "tsquare"):
        # A magnifying glass looks closely (the "inspect" action, like a loupe); a T-square measures and squares a cut.
        act, shape = ("inspect", ["magnifier"]) if c.key == "magnifying_glass" else ("measure", ["t_square"])
        it = item(c, "Tool", 0.15 if act == "inspect" else 0.4, color="#C9A227" if act == "inspect" else "#D9C49A", durability=int(vary(c.key, 250, 0.2, "dur")),
                  tags=["tool"], handling="one_hand",
                  desc=f"{c.name}. " + ("Shows fine work close up: setting stones and checking small parts." if act == "inspect" else "Measures and squares a cut."))
        it["tool"] = tool_stats("Weapon", 2, 0.6, "Bash", 1.4, actions=(act,))
        it["art"] = art(shape, ["#C9A227", "#5E3A24"] if act == "inspect" else ["#D9C49A", "#7A4E2E"])
        it["loot"] = loot(("study", 0.6), ("office", 0.5)) if act == "inspect" else loot(("office", 0.6), ("workshop", 0.4))
        if c.key in NAME_FIXES:
            it["name"] = NAME_FIXES[c.key]
            it["description"] = it["description"].replace(c.name, it["name"], 1)
        return it, ["melee", f"tool:{act}"]
    shape, art_fix = KEY_SHAPES.get(c.key, (None, None))
    for words, s in ([] if shape else HOUSEHOLD_SHAPES):
        if c.has(*words) or any(w in c.key for w in words if "_" in w):
            shape = s
            break
    shape = shape or [c.key]
    needs = ("material",)
    if c.sub == "musical_instrument":
        needs = ("music",)
    elif c.sub == "tobacco" or c.has("cigarette", "cigar", "tobacco"):
        needs = ("smoking",)
    elif c.sub == "cosmetic" or c.has("make_up", "makeup", "hair_dye", "lipstick"):
        needs = ("cosmetics",)
    elif c.has("camera", "calculator", "clock", "pocketwatch", "umbrella", "extinguisher", "bullhorn", "filter", "filters", "tablets", "poison", "repellent", "shears"):
        needs = ("utility",)
    rarity = rarity_of(c, "uncommon" if c.sub == "collectible" else "common")
    stack = 10 if c.sub in ("sports",) or c.has("coin", "cigarette", "dice", "card", "pen", "pencil", "marker", "eraser", "crayons", "money", "cork", "straw", "rubber_band", "lint", "splinters", "tuft", "pinecone") else 1
    tables = {"collectible": [("study", 0.6), ("general", 0.3), ("wardrobe", 0.2)], "cosmetic": [("bathroom", 1.0), ("wardrobe", 0.3)],
              "hygiene": [("bathroom", 1.0)], "musical_instrument": [("study", 0.4), ("general", 0.3)], "sports": [("general", 0.6), ("wardrobe", 0.3)],
              "tobacco": [("counter", 0.6), ("general", 0.4), ("study", 0.2)], "toy": [("wardrobe", 0.6), ("general", 0.4)],
              "stationery": [("office", 1.0), ("study", 0.5)], "valuable": [("study", 0.3), ("office", 0.3)], "scrap": [("general", 0.6), ("counter", 0.3)]}
    lt = tables.get(c.sub, [("general", 0.6), ("counter", 0.3)])
    weight = 3.0 if c.has("guitar", "banjo", "keytar", "extinguisher", "oxygen") else (0.02 if stack > 1 else 0.3)
    color = color_of(c.tokens, pick(c.key, ["#B03A2E", "#2E5E9E", "#3E7B3A", "#E2B93B", "#7A5634", "#E8E6E0", "#6E4A8E"]))
    art_p = None
    if shape == ["cosmetic_jar"]:
        art_p = {"kind": 1 if c.has("eyeshadow", "foundation", "compact", "blush") else 2 if c.has("hairgel", "gel", "tube") else 3 if c.has("nail", "polish") else 0}
    elif shape == ["gem"]:
        art_p = {"cut": 1 if c.has("emerald") else 0}
    elif shape == ["pillow"]:
        art_p = {"motif": 1 if c.has("heart") else 2 if c.has("star") else 3 if c.has("happyface", "smiley", "happy") else 0}
    if shape in (["bones"], ["skull"], ["human_skull"]):
        color = "#E3D9C1"
    colors = [KEY_COLORS.get(c.key, color), "#E8E6E0", "#C9A227"]
    if shape in (["revolver"], ["long_gun"]):
        colors = ["#D8D4CC", "#B03A2E", "#E07A1F"]
    elif shape == ["rock"]:
        colors = ["#3A3634", "#5E5650", "#8A7F74"]
    if art_fix:
        art_p = dict(art_p or {}, **art_fix)
    # Paper money, pinecones and the like are worth nothing now but burn.
    burn = {"money": 8, "pinecone": 25}.get(c.key, 0)
    if burn and needs == ("material",):
        needs = ("fuel",)
    it, needs = plain(c, "Salvaged", shape, colors, weight, stack, f"{c.name}.", lt, needs=needs, rarity=rarity, art_p=art_p, burn=burn)
    if c.key in NAME_FIXES:
        it["name"] = NAME_FIXES[c.key]
        it["description"] = f"{NAME_FIXES[c.key]}."
        it["icon"] = "".join(w[0] for w in NAME_FIXES[c.key].split()[:2]).upper()
    if c.key == "money":
        it["description"] = "Money. Worthless now, but it burns."
    elif c.key == "pinecone":
        it["description"] = "Pinecone. Dry cones catch quickly and burn hot for a little while."
    kind = comfort_kind(c) if needs == ["material"] else None
    if kind:
        needs = as_comfort(it, kind)
    elif list(needs) == ["cosmetics"]:
        # Make-up, hair dye and a mirror: a settlement with them in store feels more like home.
        needs = as_comfort(it, "cosmetics")
    elif list(needs) == ["smoking"] and c.key != "cigarette_rolling_papers":
        # Tobacco for the settlement's smokers; a pipe is only a comfort with tobacco to put in it.
        needs = as_comfort(it, "pipes" if c.key in ("pipe", "can_pipe", "smoking_pipe") else "tobacco")
    return it, needs


# ----------------------------------------------------------------------------------------------- furniture

# Placeable furniture (`furniture`: FurnitureStats): carried whole, set down from the backpack as a `placed_furniture`
# building and packed up whole again; set down near a settlement's storage it cheers colonists (each kind once).
# The reference's moveable keys are grouped into AFTERFALL's own pieces: colour variants of one piece are one item with
# its own colours. Names and descriptions are AFTERFALL's own. A key not listed here stays deferred to a later batch.
FURNITURE_IDS = {}  # reference key -> AFTERFALL id
FURNITURE = {}      # AFTERFALL id -> spec


def _fur(keys, fid, name, kind, size, weight, shape, colors, p=None, loot=(), desc="", material="wood", recipe=None, mount="floor"):
    for k in keys:
        assert k not in FURNITURE_IDS, k
        FURNITURE_IDS[k] = fid
    FURNITURE[fid] = {"name": name, "kind": kind, "size": size, "weight": weight, "shape": shape, "colors": colors, "p": p or {},
                      "loot": list(loot), "desc": desc, "material": material, "recipe": recipe, "mount": mount}


def _wall(keys, fid, name, kind, size, weight, shape, colors, p=None, loot=(), desc="", material="wood", recipe=None):
    """A piece hung on a wall: its model is drawn at its size (w, d, h), the back on the wall."""
    w, d, h = size
    _fur(keys, fid, name, kind, size, weight, shape, colors, dict({"w": w, "d": d, "h": h}, **(p or {})), loot, desc, material, recipe, "wall")


# Seats.
_fur(["mov_chair", "mov_dark_chair", "mov_simple_chair"], "kitchen_chair", "Kitchen Chair", "seat", (0.44, 0.44, 0.9), 5.0, "chair",
     ["#5E7A56", "#5E7A56"], {"kind": 9}, [("store", 0.2)], "A plain painted chair from someone's kitchen.", recipe="wooden")
_fur(["mov_chair_wooden", "mov_dark_chair_wooden"], "wooden_chair", "Wooden Chair", "seat", (0.44, 0.44, 0.9), 5.5, "chair",
     ["#7A5634", "#7A5634"], {"kind": 0}, [("store", 0.2), ("barn", 0.1)], "A sturdy wooden chair with a slatted back.", recipe="wooden")
_fur(["mov_fancy_chair"], "dining_chair", "Dining Chair", "seat", (0.44, 0.44, 0.92), 7.0, "chair",
     ["#3A2A22", "#D8D2C4"], {"kind": 6}, [("store", 0.1)], "A dark dining chair with a carved back and a padded seat.", recipe="upholstered")
_fur(["mov_chair_plastic"], "plastic_chair", "Plastic Garden Chair", "seat", (0.56, 0.54, 0.84), 2.5, "chair",
     ["#E8E6E0"], {"kind": 1}, [("store", 0.3), ("barn", 0.2)], "A one-piece molded garden chair, light enough to carry anywhere.",
     material="plastic")
_fur(["mov_comfy_chair"], "armchair", "Armchair", "seat", (0.84, 0.82, 0.94), 26.0, "chair",
     ["#3A2A22", "#6E5A48", "#4A3424"], {"kind": 2}, [("store", 0.05)], "A deep upholstered armchair: the best seat in the house.",
     material="fabric", recipe="upholstered")
_fur(["mov_office_chair"], "office_chair", "Office Chair", "seat", (0.62, 0.62, 1.05), 13.0, "chair",
     ["#2E2E30", "#3A3E48", "#1E1E20"], {"kind": 3}, [("office", 0.15)], "A swivel chair on casters from an office.", material="plastic")
_fur(["mov_folding_chair"], "folding_chair", "Folding Chair", "seat", (0.44, 0.5, 0.85), 4.0, "chair",
     ["#9AA0A6", "#4A4E54"], {"kind": 4}, [("store", 0.2), ("barn", 0.2), ("workshop", 0.15)], "A folding steel chair, the kind stacked in halls.",
     material="metal", recipe="metal")
_fur(["mov_rattan_chair"], "rattan_chair", "Rattan Chair", "seat", (0.75, 0.75, 0.8), 8.0, "chair",
     ["#C8A46A", "#5A6E9A"], {"kind": 5}, [("store", 0.08)], "A round rattan tub chair with a cushion.")
_fur(["mov_modern_chair"], "shell_chair", "Shell Chair", "seat", (0.48, 0.5, 0.8), 5.0, "chair",
     ["#C9CDD2", "#E89A2A"], {"kind": 7}, [("store", 0.1), ("office", 0.08)], "A molded shell chair on thin steel legs.", material="plastic")
_fur(["mov_beach_chair"], "deck_chair", "Deck Chair", "seat", (0.62, 0.86, 0.9), 6.0, "chair",
     ["#B08A5A", "#3A6EA8"], {"kind": 8}, [("store", 0.15), ("barn", 0.1)], "A wooden deck chair with a striped canvas sling.",
     recipe="sling")
_fur(["mov_stool_wooden"], "wooden_stool", "Wooden Stool", "seat", (0.36, 0.36, 0.46), 3.0, "stool",
     ["#8A6A44", "#9A7A54"], {"kind": 0}, [("barn", 0.2), ("workshop", 0.15)], "A three-legged wooden stool.", recipe="stool")
_fur(["mov_stool_metal"], "bar_stool", "Bar Stool", "seat", (0.4, 0.4, 0.78), 6.0, "stool",
     ["#9AA0A6", "#7A2A24"], {"kind": 1}, [("store", 0.1)], "A tall steel bar stool with a padded seat and a foot ring.", material="metal")
_fur(["mov_drum_stool"], "drum_stool", "Drum Stool", "seat", (0.52, 0.52, 0.6), 5.5, "stool",
     ["#9AA0A6", "#1E1E20"], {"kind": 2}, [("store", 0.08)], "A drummer's round padded stool on a tripod.", material="metal")
_fur(["mov_backless_bench_wooden"], "plank_bench", "Plank Bench", "seat", (1.2, 0.34, 0.45), 12.0, "bench",
     ["#9A7048"], {"kind": 0, "w": 1.2}, [("barn", 0.1)], "A long backless bench of planks on two trestles.", recipe="bench")
_fur(["mov_oak_bench"], "park_bench", "Park Bench", "seat", (1.5, 0.62, 0.86), 35.0, "bench",
     ["#9A7048", "#2E3236"], {"kind": 1, "w": 1.5}, [], "An oak-slatted bench on cast iron ends, for two or three.", recipe="park_bench")
_fur(["mov_futon"], "futon", "Futon", "seat", (1.9, 0.9, 0.95), 40.0, "futon",
     ["#A07A4E", "#D07A3A"], {}, [("store", 0.03)], "A wooden futon with a thick orange mattress: a sofa by day.", material="fabric",
     recipe="futon")

# Tables.
_fur(["mov_table_long"], "long_table", "Long Table", "table", (1.8, 0.8, 0.75), 30.0, "table",
     ["#8A6240", "#6E4A2E"], {"kind": 0, "w": 1.8, "d": 0.8, "h": 0.75}, [("barn", 0.05)], "A long plank table that seats six.", recipe="table")
_fur(["mov_table_small"], "small_table", "Small Table", "table", (0.8, 0.6, 0.74), 12.0, "table",
     ["#9A7048", "#7A5634"], {"kind": 0, "w": 0.8, "d": 0.6, "h": 0.74}, [("store", 0.08)], "A small square kitchen table for two.", recipe="table")
_fur(["mov_round_table", "mov_oak_round_table", "mov_light_round_table"], "round_table", "Round Table", "table", (1.0, 1.0, 0.75), 22.0, "table",
     ["#A07A4E", "#7A5634"], {"kind": 1, "w": 1.0, "h": 0.75}, [("store", 0.05)], "A round table on a turned pedestal.")
_fur(["mov_fancy_table", "mov_fancy_dark_table"], "dining_table", "Dining Table", "table", (1.6, 0.9, 0.76), 38.0, "table",
     ["#4A2E22", "#3A2418"], {"kind": 3, "w": 1.6, "d": 0.9, "h": 0.76}, [("store", 0.03)], "A heavy dark dining table with turned legs.")
_fur(["mov_low_table", "mov_fancy_low_table"], "coffee_table", "Coffee Table", "table", (1.0, 0.55, 0.45), 15.0, "table",
     ["#7A5634", "#6E4A2E"], {"kind": 2, "w": 1.0, "d": 0.55, "h": 0.45}, [("store", 0.08)], "A low table with a shelf under it.", recipe="table")
_fur(["mov_low_table_plastic"], "patio_table", "Patio Table", "table", (0.9, 0.6, 0.45), 4.0, "table",
     ["#E8E6E0", "#D8D6D0"], {"kind": 4, "w": 0.9, "d": 0.6, "h": 0.45}, [("store", 0.15), ("barn", 0.1)], "A low white plastic garden table.",
     material="plastic")
_fur(["mov_low_modern_table"], "modern_coffee_table", "Modern Coffee Table", "table", (1.1, 0.6, 0.4), 18.0, "table",
     ["#1E1E20", "#2A2A2C"], {"kind": 5, "w": 1.1, "d": 0.6, "h": 0.4}, [("store", 0.05)], "A low black slab table.")

# Counters (a cupboard under a worktop: somewhere to prepare food).
_fur(["mov_counter", "mov_modern_counter", "mov_trailer_counter", "mov_floating_trailer_counter", "mov_mobile_counter"], "kitchen_counter",
     "Kitchen Counter", "counter", (0.8, 0.62, 0.9), 40.0, "counter", ["#E8E4DA", "#6E6A64", "#B8BCC2"], {"w": 0.8}, [("store", 0.03)],
     "A painted kitchen cabinet with a stone countertop.", recipe="counter")
_fur(["mov_counter_wooden", "mov_birch_counter", "mov_dark_counter", "mov_oak_counter", "mov_pine_counter"], "wooden_counter",
     "Wooden Counter", "counter", (0.8, 0.62, 0.9), 42.0, "counter", ["#A88458", "#4A4642", "#2E2A26"], {"w": 0.8}, [("store", 0.03)],
     "A wooden kitchen cabinet with a dark countertop.", recipe="counter")
_fur(["mov_corner_counter", "mov_modern_corner_counter", "mov_corner_counter_wooden", "mov_birch_corner_counter", "mov_dark_corner_counter",
      "mov_oak_corner_counter", "mov_pine_corner_counter"], "corner_counter", "Corner Counter", "counter", (0.9, 0.9, 0.9), 48.0, "counter",
     ["#E8E4DA", "#6E6A64", "#B8BCC2"], {"w": 0.9, "corner": 1}, [("store", 0.02)], "An L-shaped kitchen cabinet that fits into a corner.",
     recipe="counter")
_fur(["mov_counter_steel", "mov_corner_counter_steel"], "steel_counter", "Steel Counter", "counter", (0.8, 0.6, 0.9), 30.0, "counter",
     ["#B8BCC2", "#C9CDD2"], {"w": 0.8, "steel": 1}, [("workshop", 0.05)], "An open stainless worktable from a restaurant kitchen.",
     material="metal", recipe="metal_counter")
_fur(["mov_shop_display_counter"], "display_counter", "Display Counter", "counter", (1.2, 0.62, 0.97), 50.0, "counter",
     ["#5A4A3A", "#3A3028", "#C9CDD2"], {"w": 1.2, "glass": 1}, [("store", 0.02)], "A shop counter with a glass display case on top.")

# Plants.
_fur(["mov_fern"], "potted_fern", "Potted Fern", "plant", (0.6, 0.6, 0.6), 4.0, "potted_plant",
     ["#B5603C", "#4F8A3A"], {"kind": 0, "h": 0.6}, [("store", 0.15), ("general", 0.05)], "A fern in a terracotta pot.", material="ceramic")
_fur(["mov_ficus"], "weeping_fig", "Weeping Fig", "plant", (0.8, 0.8, 1.4), 12.0, "potted_plant",
     ["#8A8A82", "#3E7A34", "#6E5A44"], {"kind": 1, "h": 1.4}, [("store", 0.08), ("office", 0.08)], "A small indoor tree in a big pot.",
     material="ceramic")
_fur(["mov_cactus"], "potted_cactus", "Potted Cactus", "plant", (0.3, 0.3, 0.5), 3.0, "potted_plant",
     ["#C8703C", "#4E7A3A", "#D84A6A"], {"kind": 2, "h": 0.5}, [("store", 0.15), ("general", 0.05)], "A ribbed cactus with two arms and a pink flower.",
     material="ceramic")
_fur(["mov_snake_plant"], "snake_plant", "Snake Plant", "plant", (0.35, 0.35, 0.7), 5.0, "potted_plant",
     ["#3A3A3E", "#3E6A3A"], {"kind": 3, "h": 0.7}, [("store", 0.1), ("office", 0.1)], "Stiff banded leaves standing straight up out of the pot.",
     material="ceramic")
_fur(["mov_bonsai_tree"], "bonsai", "Bonsai Tree", "plant", (0.3, 0.22, 0.35), 3.5, "potted_plant",
     ["#3A4A6A", "#3E6A34", "#5A4434"], {"kind": 4, "h": 0.35}, [("store", 0.05), ("study", 0.05)], "A tiny gnarled tree in a shallow tray.",
     material="ceramic")
_fur(["mov_dragon_tree"], "dragon_tree", "Dragon Tree", "plant", (0.6, 0.6, 1.5), 14.0, "potted_plant",
     ["#E8E4DA", "#4E8A3A", "#8A7A5A"], {"kind": 5, "h": 1.5}, [("store", 0.05), ("office", 0.05)], "Bare canes topped with sprays of spiky leaves.",
     material="ceramic")
_fur(["mov_flowers"], "potted_violets", "Potted Violets", "plant", (0.25, 0.25, 0.22), 1.2, "potted_plant",
     ["#E8E4DA", "#3E6A34", "#7A4AA8"], {"kind": 6, "h": 0.22}, [("store", 0.15), ("general", 0.08), ("kitchen", 0.05)],
     "A pot of violets in flower.", material="ceramic")
_fur(["mov_cast_plant_iron"], "cast_iron_plant", "Cast Iron Plant", "plant", (0.75, 0.75, 0.7), 6.0, "potted_plant",
     ["#6E7A8A", "#2E5A2E"], {"kind": 7, "h": 0.7}, [("store", 0.08), ("general", 0.04)], "Broad dark leaves on long stalks; very hard to kill.",
     material="ceramic")
_fur(["mov_chinese_evergreen"], "chinese_evergreen", "Chinese Evergreen", "plant", (0.5, 0.5, 0.5), 5.0, "potted_plant",
     ["#C9B08A", "#7A9A5A"], {"kind": 7, "h": 0.5}, [("store", 0.08), ("office", 0.06)], "A leafy pot plant with pale, silvered leaves.",
     material="ceramic")

# Batch 22: pieces hung on a wall (`mount: wall`, deployed as `hung_decor`): aimed at a wall, the back flat on it.
# The reference's named paintings are grouped by subject; no title is copied.
_HOME = [("general", 0.04), ("study", 0.06), ("store", 0.04)]
_wall(["mov_painting", "mov_painting_landscape", "mov_painting_lakeside", "mov_painting_lillys_waterpond"], "landscape_painting",
      "Landscape Painting", "picture", (1.0, 0.05, 0.7), 3.5, "painting", ["#8A6A3A"], {"subject": 0}, _HOME,
      "Green hills, a lake and a lone tree, in oils in a gilt-brown frame.")
_wall(["mov_painting_island_beach"], "seascape_painting", "Seascape", "picture", (0.9, 0.05, 0.6), 3.0, "painting", ["#3A2A22"],
      {"subject": 1}, _HOME, "Waves rolling in to a beach, a small sail on the horizon.")
_wall(["mov_painting_mount_never_rest", "mov_painting_nomad_above_the_gloom"], "mountain_painting", "Mountain Painting", "picture",
      (1.1, 0.05, 0.7), 4.0, "painting", ["#5A4A3A"], {"subject": 2}, _HOME, "Snow-capped peaks above dark forest and morning mist.")
_wall(["mov_painting_flowers_table", "mov_painting_helianthus"], "still_life_painting", "Still Life", "picture", (0.6, 0.05, 0.75), 2.5,
      "painting", ["#B08A4A"], {"subject": 3}, _HOME, "A blue vase of bright flowers on a dark table.")
_wall(["mov_painting_elisa", "mov_painting_betty", "mov_painting_shes_got_it", "mov_painting_violetta", "mov_painting_margarite"],
      "portrait_of_a_woman", "Portrait of a Woman", "picture", (0.55, 0.05, 0.7), 2.5, "painting", ["#6E4A2E", "#5A2A3A"], {"subject": 4},
      _HOME, "A dark-haired woman in a wine-red dress, painted head and shoulders. Nobody knows who she was.")
_wall(["mov_painting_man_with_one_ear", "mov_painting_apple_faced_man", "mov_painting_calvinist", "mov_painting_sir_brakefire",
       "mov_painting_aaaaah"], "portrait_of_a_man", "Portrait of a Man", "picture", (0.55, 0.05, 0.7), 2.5, "painting",
      ["#3A2A22", "#1E2026"], {"subject": 5}, _HOME, "A gray-haired man in a black coat and white collar, looking stern.")
_wall(["mov_painting_abe_lincoln", "mov_painting_bejamin_franklin", "mov_painting_george_washington", "mov_painting_john_adams",
       "mov_painting_thomas_jefferson"], "statesman_portrait", "Statesman's Portrait", "picture", (0.6, 0.06, 0.78), 3.5, "painting",
      ["#B8903A", "#1E2026"], {"subject": 6}, [("office", 0.08), ("study", 0.05)],
      "A formal oval portrait of some long-dead statesman in a heavy gilt frame.")
_wall(["mov_painting_chromatic_accident"], "abstract_painting", "Abstract Painting", "picture", (0.9, 0.04, 0.9), 3.0, "painting",
      ["#E8E4DA"], {"subject": 7}, _HOME, "Blocks of red, blue and yellow and one black stroke. Opinions differ.")
_wall(["mov_painting_night_with_stars"], "night_sky_painting", "Night Sky Painting", "picture", (0.9, 0.05, 0.6), 3.0, "painting",
      ["#2E2A26"], {"subject": 8}, _HOME, "Stars and a full moon over a dark ridge with one lit window.")
_wall(["mov_painting_library"], "library_painting", "Library Painting", "picture", (0.7, 0.05, 0.9), 3.0, "painting", ["#5A3A24"],
      {"subject": 9}, _HOME, "Shelves of old books in lamplight.")
_wall(["mov_painting_two_frame"], "botanical_prints", "Botanical Prints", "picture", (0.8, 0.03, 0.42), 2.0, "painting", ["#2E2A26"],
      {"subject": 10}, _HOME, "A pair of small framed prints of plants, one in leaf and one in flower.")

# Posters (paper, taped up).
_POSTER = [("general", 0.05), ("store", 0.05)]
_wall(["mov_poster_droids"], "robot_poster", "Robot Poster", "picture", (0.6, 0.01, 0.9), 0.2, "wall_poster", ["#1E2A4A"], {"graphic": 0},
      _POSTER, "A boxy tin robot among the stars, from some film nobody remembers.", material="paper")
_wall(["mov_poster_element"], "elements_poster", "Table of Elements", "picture", (0.9, 0.01, 0.6), 0.2, "wall_poster", ["#EEEDE6"],
      {"graphic": 1}, [("study", 0.08), ("office", 0.04)], "A school chart of the chemical elements in colored blocks.", material="paper")
_wall(["mov_poster_omega"], "concert_poster", "Concert Poster", "picture", (0.6, 0.01, 0.9), 0.2, "wall_poster", ["#141414"],
      {"graphic": 2}, _POSTER, "A bill for a band's last tour: bold orange rings on black.", material="paper")
_wall(["mov_poster_medical"], "anatomy_chart", "Anatomy Chart", "picture", (0.6, 0.01, 0.9), 0.2, "wall_poster", ["#EEE6D0"],
      {"graphic": 3}, [("medical", 0.1), ("office", 0.03)], "A doctor's-office chart of the body, its bones and organs labeled.",
      material="paper")
_wall(["mov_poster_paws"], "paw_print_poster", "Paw Print Poster", "picture", (0.6, 0.01, 0.9), 0.2, "wall_poster", ["#A8D0C8"],
      {"graphic": 4}, _POSTER, "A big dark paw print on pale green, from a pet shop.", material="paper")
_wall(["mov_poster_pie"], "pie_poster", "Pie Poster", "picture", (0.6, 0.01, 0.9), 0.2, "wall_poster", ["#B8302E"], {"graphic": 5},
      [("kitchen", 0.06), ("store", 0.05)], "A diner's poster of a lattice pie with a slice cut out.", material="paper")

# Mirrors.
_wall(["mov_mirror_large", "mov_mirror_small_wide"], "wall_mirror", "Wall Mirror", "decor", (0.9, 0.04, 0.7), 8.0, "wall_mirror",
      ["#B8BCC2"], {"kind": 0}, [("bathroom", 0.1), ("general", 0.03)], "A wide mirror in a plain silver frame.", material="glass")
_wall(["mov_mirror_small"], "oval_mirror", "Oval Mirror", "decor", (0.36, 0.03, 0.5), 2.0, "wall_mirror", ["#C8A866"], {"kind": 1},
      [("bathroom", 0.15), ("wardrobe", 0.05)], "A small oval mirror in a thin gilt ring.", material="glass")
_wall(["mov_mirror_tall"], "tall_mirror", "Tall Mirror", "decor", (0.45, 0.04, 1.4), 9.0, "wall_mirror", ["#1E1E20"], {"kind": 2},
      [("wardrobe", 0.06), ("general", 0.02)], "A full-length mirror in a narrow black frame.", material="glass")
_wall(["mov_mirror_wood"], "carved_mirror", "Carved Mirror", "decor", (0.62, 0.05, 0.9), 9.0, "wall_mirror", ["#6E4A2E"], {"kind": 3},
      [("general", 0.03), ("study", 0.03)], "A mirror in a heavy wooden frame with a carved crest.", material="glass")

# Curtains (colour variants folded into one item each).
_wall(["mov_curtain"], "curtains", "Curtains", "decor", (1.4, 0.12, 1.6), 3.0, "curtains", ["#7A2A34", "#6E5A44"], {"kind": 0},
      [("general", 0.06), ("store", 0.04)], "A pair of heavy pleated curtains on a wooden rod.", material="fabric", recipe="curtain")
_wall(["mov_curtain_long"], "long_curtains", "Long Curtains", "decor", (1.6, 0.12, 2.2), 4.5, "curtains", ["#3A4A6A", "#2E2E30"],
      {"kind": 0}, [("general", 0.04), ("store", 0.03)], "Floor-length blue drapes on an iron rod.", material="fabric", recipe="long_curtain")
_wall(["mov_curtain_small", "mov_bordeaux_curtain_small"], "short_curtains", "Short Curtains", "decor", (1.2, 0.1, 1.0), 2.0, "curtains",
      ["#E8D8B8", "#8A8E94", "#6A2A34"], {"kind": 2}, [("kitchen", 0.06), ("general", 0.04)],
      "Short kitchen curtains under a gathered wine-red valance.", material="fabric", recipe="curtain")
_wall(["mov_pearl_curtain_small"], "bead_curtain", "Bead Curtain", "decor", (0.9, 0.04, 1.9), 2.5, "curtains",
      ["#E8E0D0", "#C8A866", "#8AB0C8", "#D8B0C0"], {"kind": 3}, [("general", 0.03), ("store", 0.03)], "Strings of pearly beads that click as you pass.",
      material="plastic")

# Clocks.
_wall(["mov_wall_clock"], "round_wall_clock", "Round Wall Clock", "decor", (0.34, 0.06, 0.34), 1.2, "wall_clock", ["#2E2E30", "#1E1E20"],
      {}, [("kitchen", 0.06), ("office", 0.06), ("general", 0.03)], "A round kitchen clock, stopped at ten past ten.", material="plastic")
_wall(["mov_square_wall_clock"], "square_wall_clock", "Square Wall Clock", "decor", (0.3, 0.06, 0.3), 1.5, "wall_clock",
      ["#7A5634", "#1E1E20"], {"square": 1}, [("kitchen", 0.04), ("study", 0.04)], "A square clock in a wooden case, its hands stopped.")

# Skulls mounted on wooden shields, hung nose down; each made from the skull at the workbench.
_wall(["cow_skull_wall"], "mounted_cow_skull", "Mounted Cow Skull", "decor", (0.48, 0.2, 0.58), 3.0, "mounted_skull",
      ["#E6DCC4", "#6E4A2E", "#8A7A5A"], {"kind": 0}, [("barn", 0.04)], "A bleached cow skull with its horns, on a wooden shield.",
      material="bone", recipe=([("cow_skull", 1), ("planks", 1), ("nails", 2)], ("saw", "hammer")))
_wall(["bull_skull_wall"], "mounted_bull_skull", "Mounted Bull Skull", "decor", (0.88, 0.22, 0.58), 5.0, "mounted_skull",
      ["#E6DCC4", "#5A3A24", "#3A3028"], {"kind": 1}, [("barn", 0.03)], "A bull's skull with a wide sweep of dark horns.", material="bone",
      recipe=([("bull_skull", 1), ("planks", 1), ("nails", 2)], ("saw", "hammer")))
_wall(["sheep_skull_wall"], "mounted_ram_skull", "Mounted Ram Skull", "decor", (0.46, 0.2, 0.4), 2.5, "mounted_skull",
      ["#E6DCC4", "#6E4A2E", "#A89A7A"], {"kind": 2}, [("barn", 0.03)], "A ram's skull, its horns curled round on either side.",
      material="bone", recipe=([("sheep_skull", 1), ("planks", 1), ("nails", 2)], ("saw", "hammer")))
_wall(["pig_skull_wall"], "mounted_pig_skull", "Mounted Pig Skull", "decor", (0.2, 0.18, 0.3), 1.8, "mounted_skull",
      ["#E6DCC4", "#7A5634"], {"kind": 3}, [("barn", 0.03)], "A pig's skull with its blunt snout and little tusks.", material="bone",
      recipe=([("pig_skull", 1), ("planks", 1), ("nails", 2)], ("saw", "hammer")))
_wall(["deer_stag_skull_wall"], "mounted_stag_skull", "Mounted Stag Skull", "decor", (0.6, 0.2, 0.72), 3.0, "mounted_skull",
      ["#E6DCC4", "#4A3424", "#8A7458"], {"kind": 4}, [("barn", 0.02), ("study", 0.02)], "A stag's skull with a full branching set of antlers.",
      material="bone", recipe=([("deer_stag_skull", 1), ("planks", 1), ("nails", 2)], ("saw", "hammer")))
_wall(["deer_doe_skull_wall"], "mounted_doe_skull", "Mounted Doe Skull", "decor", (0.18, 0.16, 0.34), 1.2, "mounted_skull",
      ["#E6DCC4", "#6E4A2E"], {"kind": 5}, [("barn", 0.02)], "The slender skull of a doe on a small shield.", material="bone",
      recipe=([("deer_doe_skull", 1), ("planks", 1), ("nails", 2)], ("saw", "hammer")))
_wall(["antlers_wall"], "mounted_antlers", "Mounted Antlers", "decor", (0.58, 0.14, 0.48), 1.5, "mounted_skull",
      ["#E6DCC4", "#5A3A24", "#8A7458"], {"kind": 6}, [("barn", 0.03), ("study", 0.02)], "A pair of antlers on a round wooden plaque.",
      material="bone")

# Boards, a map and papers.
_wall(["mov_cork_board"], "cork_board", "Cork Board", "decor", (0.9, 0.03, 0.6), 2.5, "cork_board", ["#A88458"], {},
      [("office", 0.08), ("study", 0.05)], "A cork board with a few notes still pinned to it.")
_wall(["mov_map_usa"], "wall_map", "Wall Map", "picture", (1.2, 0.02, 0.8), 2.0, "wall_map", ["#1E1E20"], {},
      [("office", 0.05), ("study", 0.05)], "A framed map of the country, its states in pastel colors.", material="paper")
_wall(["mov_degree_doctor", "mov_degree_surgeon"], "framed_diploma", "Framed Diploma", "picture", (0.32, 0.03, 0.42), 1.0, "diploma",
      ["#1E1E20"], {}, [("medical", 0.08), ("office", 0.05)], "Someone's medical degree, framed with a red seal.", material="paper")
_wall(["mov_pegboard_wood"], "pegboard", "Pegboard", "decor", (1.0, 0.06, 0.6), 4.0, "pegboard", ["#C8A878"], {},
      [("workshop", 0.06), ("barn", 0.04)], "A perforated board with hooks, a coil of cord and a mallet hung on it.",
      recipe=([("planks", 2), ("nails", 6)], ("saw", "hammer")))

# Signs.
_SIGN = [("store", 0.04), ("workshop", 0.03)]
_wall(["mov_sign_warning"], "warning_sign", "Warning Sign", "decor", (0.45, 0.02, 0.45), 1.0, "wall_sign", ["#E8C02E"], {"kind": 0},
      _SIGN, "A yellow diamond with a black exclamation mark.", material="metal")
_wall(["mov_sign_restricted"], "restricted_sign", "Restricted Area Sign", "decor", (0.6, 0.02, 0.4), 1.2, "wall_sign", ["#F2F0EA"],
      {"kind": 1}, _SIGN, "A white notice under a red band: keep out.", material="metal")
_wall(["mov_sign_army"], "military_notice", "Military Notice", "decor", (0.6, 0.02, 0.45), 1.2, "wall_sign", ["#4E5A3A"], {"kind": 2},
      [("workshop", 0.03), ("barn", 0.02)], "An olive-drab notice stenciled with a white star.", material="metal")
_wall(["mov_sign_out_of_gas"], "out_of_fuel_sign", "Out of Fuel Sign", "decor", (0.7, 0.02, 0.45), 1.3, "wall_sign", ["#F2F0EA"],
      {"kind": 3}, _SIGN, "A filling station's sign with a pump crossed out in red.", material="metal")
_wall(["mov_sale_sign"], "for_sale_sign", "For Sale Sign", "decor", (0.6, 0.02, 0.4), 1.0, "wall_sign", ["#C8302E"], {"kind": 4},
      _SIGN, "A red sign with white panels, once nailed to a fence.", material="metal")
_wall(["mov_sign_citrus"], "fruit_stand_sign", "Fruit Stand Sign", "decor", (0.7, 0.02, 0.4), 1.5, "wall_sign", ["#A07A4E"],
      {"kind": 5}, [("store", 0.04), ("barn", 0.03)], "A plank board painted with an orange and a lemon.",
      recipe=([("planks", 1), ("nails", 2)], ("saw",)))
_wall(["mov_stop_sign"], "stop_sign", "Stop Sign", "decor", (0.6, 0.02, 0.6), 2.0, "wall_sign", ["#C8302E"], {"kind": 6},
      [("workshop", 0.02)], "A red octagon pulled off its post.", material="metal")
_wall(["mov_neon_sign"], "neon_sign", "Neon Sign", "decor", (0.8, 0.08, 0.4), 4.0, "wall_sign", ["#141416"], {"kind": 7},
      [("store", 0.02)], "Pink and blue glass tubes on a black board: a star and a wave. Dark without power.", material="glass")

# Flags.
_wall(["mov_flag_usa"], "striped_flag", "Flag", "decor", (1.5, 0.02, 0.9), 1.0, "wall_flag", ["#B8302E"], {"kind": 0},
      [("office", 0.04), ("general", 0.02)], "A striped flag with a starred corner, hung on the wall from a rod.", material="fabric")
_wall(["mov_flag_usa_large"], "large_striped_flag", "Large Flag", "decor", (2.4, 0.02, 1.4), 1.8, "wall_flag", ["#B8302E"], {"kind": 0},
      [("office", 0.02)], "A big striped flag with a starred corner, the kind hung in halls.", material="fabric")
_wall(["mov_flag_admin"], "office_flag", "Office Flag", "decor", (1.2, 0.02, 0.8), 0.9, "wall_flag", ["#2A3A6E"], {"kind": 1},
      [("office", 0.04)], "A blue flag with a gold ring, from some county office.", material="fabric")

# Batch 23: yard, street and display pieces. Fixtures (`fixture`) cheer nobody but stand in the way like any solid piece;
# headstones (`memorial`) give the settlement a place to remember the dead.
_YARD = [("barn", 0.03), ("store", 0.02)]
_fur(["mov_birdbath"], "birdbath", "Birdbath", "decor", (0.55, 0.55, 0.75), 45.0, "birdbath", ["#B8B4A8"], {}, _YARD,
     "A stone birdbath on a turned pedestal, a little rainwater in its bowl.", material="stone")
_fur(["mov_flamingo"], "lawn_flamingo", "Lawn Flamingo", "decor", (0.14, 0.42, 0.8), 0.4, "lawn_flamingo", ["#F07AA0"], {}, _YARD,
     "A pink plastic flamingo on wire legs, for pushing into a lawn.", material="plastic")
_fur(["mov_garden_gnome"], "garden_gnome", "Garden Gnome", "decor", (0.2, 0.2, 0.46), 3.0, "garden_gnome", ["#3A5A9A", "#C83A2E"], {},
     _YARD, "A bearded gnome in a red hat, smiling at nothing.", material="ceramic")
_fur(["mov_scarecrow"], "scarecrow", "Scarecrow", "decor", (1.1, 0.3, 1.66), 6.0, "scarecrow", ["#8A3A2E"], {}, [("barn", 0.03)],
     "An old shirt stuffed with straw on a crossed post, a sack for a head.", material="fabric",
     recipe=([("planks", 2), ("nails", 4), ("cloth", 3)], ("saw", "hammer")))
_fur(["mov_doghouse"], "doghouse", "Doghouse", "decor", (0.9, 1.05, 0.86), 30.0, "doghouse", ["#B08A5A", "#7A2A24"], {}, [("barn", 0.02)],
     "A wooden kennel with a red roof and an arched door.", recipe=([("planks", 8), ("nails", 16)], ("saw", "hammer")))
_fur(["mov_brick_planter"], "brick_planter", "Brick Planter", "plant", (1.03, 0.53, 0.65), 28.0, "brick_planter",
     ["#A8503A", "#4E8A3A", "#E8C040"], {}, [("store", 0.01), ("barn", 0.01)], "A low planter molded like brickwork, yellow flowers growing in its earth.",
     material="plastic")
_fur(["mov_haystack"], "hay_bale", "Hay Bale", "fixture", (0.9, 0.46, 0.4), 20.0, "hay_bale", ["#D8B860"], {"stack": 1}, [("barn", 0.1)],
     "A bale of hay bound with twine.", material="fabric")
_fur(["mov_haystack_double"], "hay_bales", "Stacked Hay Bales", "fixture", (0.92, 0.5, 0.8), 40.0, "hay_bale", ["#D8B860"], {"stack": 2},
     [("barn", 0.05)], "Two bales of hay, one on the other.", material="fabric")
_fur(["mov_salt_lick"], "salt_lick", "Salt Lick", "fixture", (0.25, 0.25, 0.95), 12.0, "salt_lick", ["#D8CCC0"], {}, [("barn", 0.04)],
     "A block of salt for livestock on a short post, licked hollow at one corner.")

# Memorials: a grave or a headstone gives the settlement somewhere to remember the dead.
_fur(["mov_grave"], "grave_marker", "Grave", "memorial", (0.8, 1.9, 0.74), 45.0, "headstone", ["#9A9A96"], {"kind": 0}, [],
     "A round-topped headstone; where it is set down, a low mound of earth is heaped before it.", material="stone",
     recipe=([("stone", 8)], ("hammer",)))
_fur(["mov_grave_arched"], "arched_headstone", "Arched Headstone", "memorial", (0.7, 0.3, 0.92), 50.0, "headstone", ["#8A8A86"],
     {"kind": 1}, [], "A tall arched headstone on a plinth.", material="stone", recipe=([("stone", 9)], ("hammer",)))
_fur(["mov_grave_round"], "round_headstone", "Round Headstone", "memorial", (0.5, 0.25, 0.9), 38.0, "headstone", ["#A8A49A"], {"kind": 2},
     [], "A disc of stone on a block, a cross cut into it.", material="stone", recipe=([("stone", 6)], ("hammer",)))
_fur(["mov_grave_square"], "square_headstone", "Square Headstone", "memorial", (0.75, 0.4, 0.7), 52.0, "headstone", ["#7A7A78"],
     {"kind": 3}, [], "A squat block of dark stone on a base.", material="stone", recipe=([("stone", 10)], ("hammer",)))
_fur(["mov_flat_coffin"], "coffin", "Coffin", "fixture", (0.64, 2.0, 0.45), 35.0, "coffin", ["#5A3A24"], {}, [],
     "A plain wooden coffin with brass handles, its lid on.", recipe=([("planks", 10), ("nails", 20)], ("saw", "hammer")))
_fur(["mov_upright_coffin"], "upright_coffin", "Upright Coffin", "fixture", (0.64, 0.42, 2.0), 35.0, "coffin", ["#3A2418"], {"upright": 1},
     [], "A dark coffin stood on end, the way undertakers display them.", recipe=([("planks", 10), ("nails", 20)], ("saw", "hammer")))

# Street fixtures.
_STREET = [("workshop", 0.02), ("store", 0.01)]
_fur(["mov_fire_hydrant"], "fire_hydrant", "Fire Hydrant", "fixture", (0.38, 0.34, 0.73), 48.0, "fire_hydrant", ["#C83A2E", "#E8E4DA"],
     {}, [("workshop", 0.005)], "A red cast-iron hydrant pulled up from the sidewalk. It gives no water now.", material="metal")
_fur(["mov_mailbox"], "rural_mailbox", "Rural Mailbox", "fixture", (0.22, 0.48, 1.2), 9.0, "mailbox", ["#3A3E44"], {"kind": 0}, _STREET,
     "A round-topped tin mailbox on a post, its little red flag down.", material="metal")
_fur(["mov_public_mail_box"], "street_mailbox", "Street Mailbox", "fixture", (0.5, 0.55, 1.28), 45.0, "mailbox", ["#2E4A8A"], {"kind": 1},
     [], "A blue street box with a domed top. The last collection never came.", material="metal",
     recipe=([("scrap_metal", 8)], ("hammer",)))
_fur(["mov_road_barrier"], "road_barrier", "Road Barrier", "fixture", (1.2, 0.6, 0.97), 12.0, "road_barrier", ["#E86A2E"], {}, _STREET,
     "A barricade of two striped boards on folding steel legs.", material="metal")
_fur(["mov_road_cone"], "road_cone", "Traffic Cone", "fixture", (0.36, 0.36, 0.7), 2.5, "road_cone", ["#E86A2E"], {}, _STREET,
     "An orange rubber cone with two white bands.", material="plastic")
_fur(["mov_concrete_road_block"], "road_block", "Plastic Road Block", "fixture", (2.0, 0.6, 0.8), 30.0, "road_block", ["#E8642E", "#E8E4DA"],
     {"w": 2.0}, _STREET, "A hollow orange barrier from highway works, shaped like the concrete kind and drained of the water that "
     "weighed it down.", material="plastic")
_fur(["mov_pallet"], "wooden_pallet", "Pallet", "fixture", (1.2, 1.0, 0.13), 20.0, "pallet", ["#B8925A"], {}, [("workshop", 0.06), ("barn", 0.05)],
     "A wooden shipping pallet.", recipe=([("planks", 4), ("nails", 12)], ("saw", "hammer")))
_fur(["mov_pallet_bricks"], "pallet_of_bricks", "Pallet with Bricks", "fixture", (1.2, 1.0, 0.26), 50.0, "pallet", ["#B8925A", "#A8503A"],
     {"load": 1}, [], "A pallet with the last dozen bricks of a delivery stacked on it.",
     recipe=([("wooden_pallet", 1), ("clay_brick", 12)], ()))

# Bins, boxes and barrels.
_fur(["mov_bin_garbage"], "garbage_can", "Garbage Can", "fixture", (0.53, 0.53, 0.75), 6.0, "bin", ["#9AA0A6", "#7A8088"],
     {"kind": 0, "w": 0.55, "h": 0.75}, [("general", 0.02)], "A galvanized can with a lid and two handles.", material="metal")
_fur(["mov_bin_round"], "round_bin", "Round Bin", "fixture", (0.45, 0.45, 0.8), 3.0, "bin", ["#3E5A3A", "#2E3E2E"],
     {"kind": 1, "w": 0.45, "h": 0.8}, [("office", 0.03)], "A round plastic can with a swing top.", material="plastic")
_fur(["mov_public_bin_garbage"], "street_bin", "Street Bin", "fixture", (0.6, 0.6, 1.0), 25.0, "bin", ["#3A4A3A", "#2E2E30"],
     {"kind": 2, "w": 0.6, "h": 1.0}, [], "A slatted park trash can under a domed lid.", material="metal",
     recipe=([("scrap_metal", 6), ("nails", 4)], ("hammer",)))
_fur(["mov_recycle_bin"], "recycling_bin", "Recycling Bin", "fixture", (0.6, 0.6, 1.0), 8.0, "bin", ["#2E5AA8", "#1E3A7A"],
     {"kind": 3, "w": 0.6, "d": 0.6, "h": 1.0}, [("office", 0.02)], "A blue box with a lid for paper and cans.", material="plastic")
_fur(["mov_topped_bin_large_garbage"], "dumpster", "Dumpster", "fixture", (1.4, 1.1, 1.33), 52.0, "bin", ["#3E6A3E", "#2E2E30"],
     {"kind": 4, "w": 1.4, "d": 1.1, "h": 1.33}, [("store", 0.004)], "A big four-wheeled plastic container with two black lids, the kind behind every store.",
     material="plastic")
_fur(["mov_wheelie_bin"], "wheelie_bin", "Wheelie Bin", "fixture", (0.6, 0.75, 1.05), 12.0, "bin", ["#3A4048", "#2E3238"],
     {"kind": 5, "w": 0.6, "d": 0.75, "h": 1.05}, [("general", 0.01)], "A tall plastic trash can on two wheels, its lid hinged at the back.", material="plastic")
_fur(["mov_cardboard_box"], "moving_box", "Moving Box", "fixture", (0.6, 0.6, 0.55), 1.0, "moving_box", ["#C8A070"], {},
     [("general", 0.04), ("store", 0.03)], "A big cardboard box, its flaps open and empty.", material="paper")
_fur(["mov_washing_bin"], "laundry_basket", "Laundry Basket", "fixture", (0.55, 0.4, 0.36), 1.5, "laundry_basket", ["#E8E4DA"], {},
     [("wardrobe", 0.05), ("bathroom", 0.05)], "A plastic laundry basket, still full of somebody's washing.", material="plastic")
_fur(["mov_barrel", "mov_dark_barrel", "mov_light_barrel"], "wooden_barrel", "Wooden Barrel", "fixture", (0.6, 0.6, 0.9), 25.0, "barrel",
     ["#8A6240", "#3A3A3C"], {"kind": 0}, [("barn", 0.04)], "An oak barrel bound with iron hoops.",
     recipe=([("planks", 6), ("scrap_metal", 2)], ("saw", "hammer")))
_fur(["metal_drum"], "steel_drum", "Steel Drum", "fixture", (0.58, 0.58, 0.88), 18.0, "barrel", ["#4A5A7A", "#2E2E30"], {"kind": 1},
     [("workshop", 0.04)], "A blue steel drum with rolled rims, empty.", material="metal")

# Display pieces.
_fur(["mov_mannequin"], "mannequin", "Mannequin", "decor", (0.44, 0.3, 1.78), 9.0, "mannequin", ["#E8DCC8"], {}, [("store", 0.03), ("wardrobe", 0.02)],
     "A dressmaker's dummy on a stand.", material="fabric")
_fur(["mov_skeleton_display"], "display_skeleton", "Display Skeleton", "decor", (0.48, 0.36, 1.74), 8.0, "display_skeleton", ["#E8E0C8"], {},
     [("medical", 0.04), ("study", 0.03)], "A teaching skeleton hung on a stand. Plastic, they say.", material="plastic")
_fur(["mov_trophy"], "trophy_cup", "Trophy Cup", "decor", (0.24, 0.16, 0.4), 1.5, "trophy_cup", ["#D8B040"], {},
     [("study", 0.04), ("office", 0.03)], "A gold-painted cup on a wooden plinth, from some forgotten tournament.", material="metal")
_fur(["mov_clothes_stand"], "clothes_rack", "Clothes Rack", "fixture", (1.2, 0.5, 1.46), 12.0, "clothes_rack", ["#3A4A6A"], {},
     [("store", 0.03), ("wardrobe", 0.02)], "A chrome rail on wheels with clothes on hangers.", material="metal")

# Batch 24: storage furniture. Set down (or hung) at a settlement, a piece holds `slots` stacks and is the settlement's
# storage like a crate: colonists keep goods in it and a padlock fits it. It packs up only when empty.
def _store(keys, fid, name, size, weight, shape, colors, slots, p=None, loot=(), desc="", material="wood", recipe=None, mount="floor"):
    w, d, h = size
    _fur(keys, fid, name, "storage", size, weight, shape, colors, dict({"w": w, "d": d, "h": h}, **(p or {})), loot, desc, material, recipe,
         mount)
    FURNITURE[fid]["slots"] = slots


_store(["mov_birch_drawers"], "birch_drawers", "Birch Chest of Drawers", (0.9, 0.48, 0.85), 32.0, "dresser", ["#D8B888", "#B8A070"], 8,
       {"kind": 0}, [("wardrobe", 0.02)], "A pale birch chest of four drawers with bar pulls.",
       recipe=([("planks", 8), ("nails", 16)], ("saw", "hammer")))
_store(["mov_birch_drawers_mirror"], "birch_dresser", "Birch Dresser with Mirror", (1.0, 0.48, 1.75), 40.0, "dresser",
       ["#D8B888", "#B8A070"], 8, {"kind": 1}, [("wardrobe", 0.015)],
       "A birch dresser of four drawers, a framed mirror standing at the back of its top.")
_store(["mov_dark_fancy_drawers"], "carved_dresser", "Carved Dark Dresser", (1.1, 0.52, 0.95), 45.0, "dresser", ["#4A2E20", "#C8A048"], 10,
       {"kind": 2}, [("wardrobe", 0.008)], "A dark carved dresser on bun feet, two small drawers over three, with brass knobs.")
_store(["mov_fancy_chestnut_drawers"], "chestnut_tallboy", "Chestnut Tallboy", (0.8, 0.5, 1.4), 45.0, "dresser", ["#8A4E2A", "#C8A048"], 12,
       {"kind": 3}, [("wardrobe", 0.008)], "A tall chestnut chest of six drawers with brass pulls.")
_store(["mov_fancy_drawers"], "white_dresser", "White Painted Dresser", (1.0, 0.48, 0.95), 36.0, "dresser", ["#ECE8DE", "#C8A048"], 6,
       {"kind": 4}, [("wardrobe", 0.015)], "A white painted chest of three drawers on turned legs, with brass knobs.")
_store(["mov_cabinet_medical"], "medicine_cabinet", "Medicine Cabinet", (0.8, 0.4, 1.8), 45.0, "tall_cabinet", ["#E8E8E2", "#9AA0A6"], 10,
       {"kind": 0}, [("medical", 0.02)], "A white steel cabinet with glazed doors over shelves of bottles, a drawer below.", material="metal")
_store(["mov_pine_cabinet_small"], "pine_cabinet", "Small Pine Cabinet", (0.6, 0.35, 0.9), 18.0, "tall_cabinet", ["#D8B070", "#8A6A40"], 6,
       {"kind": 1}, [("general", 0.02)], "A small pine cabinet of two paneled doors.",
       recipe=([("planks", 6), ("nails", 12)], ("saw", "hammer")))
_store(["mov_cabinet_tool"], "tool_chest", "Tool Chest", (0.7, 0.45, 1.0), 50.0, "tool_chest", ["#B8302A", "#C8CCD0"], 10, {},
       [("workshop", 0.02)], "A red mechanic's chest of shallow drawers on casters, a lidded box on top.", material="metal")
_store(["mov_chest_small"], "small_chest", "Small Chest", (0.7, 0.4, 0.45), 12.0, "small_chest", ["#8A5E3A", "#3A3A3C"], 6, {"kind": 0},
       [("general", 0.02), ("barn", 0.02)], "A wooden chest with a rounded lid, iron straps and a hasp.",
       recipe=([("planks", 4), ("nails", 8), ("scrap_metal", 1)], ("saw", "hammer")))
_store(["mov_military_locker"], "army_footlocker", "Army Footlocker", (0.8, 0.45, 0.4), 15.0, "small_chest", ["#4E5A3A", "#B8A060"], 8,
       {"kind": 1}, [("wardrobe", 0.005), ("barn", 0.005)], "An olive footlocker with brass corners, for the foot of a barracks bed.")
_store(["mov_file_cabinet"], "filing_cabinet", "Filing Cabinet", (0.47, 0.62, 1.32), 35.0, "file_cabinet", ["#E4E2DA", "#A8ACB0"], 8, {},
       [("office", 0.03)], "A steel filing cabinet of four drawers, each with a label holder.", material="metal")
_store(["mov_first_aid_cabinet"], "first_aid_box", "First Aid Box", (0.4, 0.15, 0.5), 5.0, "first_aid_box", ["#F2F2EE", "#C8302A"], 4, {},
       [("medical", 0.02)], "A white steel box with a red cross on its door, for fixing to a wall.", material="metal", mount="wall")
_store(["mov_locker_metal"], "steel_locker", "Steel Locker", (0.4, 0.5, 1.8), 30.0, "locker", ["#6A7A8A", "#B8BCC0"], 6, {"kind": 0},
       [("workshop", 0.02)], "A tall gray steel locker, its door louvered at the top and the foot.", material="metal")
_store(["mov_wall_locker"], "wall_cabinet", "Steel Wall Cabinet", (0.6, 0.25, 0.6), 12.0, "wall_cabinet", ["#3E6AA8", "#B8BCC0"], 4, {},
       [("workshop", 0.02)], "A steel cabinet of two doors for hanging on a workshop wall.", material="metal", mount="wall")
_store(["mov_oak_shelves"], "oak_bookcase", "Oak Bookcase", (0.9, 0.35, 1.8), 35.0, "shelf_unit", ["#A87A48", "#3A3A3C"], 10, {"kind": 0},
       [("study", 0.02)], "Open oak shelves, a few books and a box left on them.",
       recipe=([("planks", 10), ("nails", 20)], ("saw", "hammer")))
_store(["mov_comics_shop_shelves"], "magazine_rack", "Magazine Rack", (0.9, 0.4, 1.6), 25.0, "shelf_unit", ["#E8E4DA", "#3A3A3C"], 8,
       {"kind": 1}, [("store", 0.006)], "A shop's rack of sloped shelves, magazines and comics still on it face out.", material="metal")
_store(["mov_trapezoid_shop_shelves"], "shop_shelving", "Shop Shelving", (1.0, 0.6, 1.5), 35.0, "shelf_unit", ["#D8D8D2", "#3A3A3C"], 12,
       {"kind": 2}, [("store", 0.006)], "A run of stepped shop shelves between trapezoid ends.", material="metal")
_store(["mov_wall_shelves_metal"], "wall_shelves", "Steel Wall Shelves", (0.9, 0.25, 0.6), 8.0, "wall_shelf", ["#8A9098"], 4, {},
       [("workshop", 0.02)], "Two steel shelves on brackets, for a garage wall.", material="metal", mount="wall",
       recipe=([("scrap_metal", 4), ("nails", 6)], ("hammer",)))
_store(["mov_standing_vault"], "standing_safe", "Standing Safe", (0.6, 0.6, 1.2), 55.0, "standing_safe", ["#3A4A3E", "#C8A048"], 6, {}, [("office", 0.004)],
       "A green steel safe on squat feet, a dial and a spoked handle on its door. Its combination went with its owner; it "
       "stands open.", material="metal")
_store(["mov_shopping_baskets"], "basket_stack", "Stack of Shopping Baskets", (0.46, 0.34, 0.5), 4.0, "basket_stack",
       ["#C8302A", "#3A3A3C"], 4, {"n": 5}, [("store", 0.02)], "Five red plastic shopping baskets nested in a stack.", material="plastic")
_store(["mov_military_crate"], "army_supply_crate", "Army Supply Crate", (0.9, 0.55, 0.5), 20.0, "supply_crate", ["#4E5A3A", "#E8DCA0"], 10, {},
       [], "An olive crate of planks with rope handles and a pale band stenciled across its face.",
       recipe=([("planks", 6), ("nails", 12)], ("saw", "hammer")))

# Batch 25: lamps. Set down at a settlement, a lamp joins the grid at the nearest electrical structure and lights at
# night while there is power, drawing its watts; it draws the infected's attention like any lit lamp. `lamp` picks the
# building: small (40 W, 8 m), post (60 W, 14 m) or work (150 W, 22 m).
def _lamp(keys, fid, name, size, weight, shape, colors, lamp, p=None, loot=(), desc="", material="metal", recipe=None):
    w, d, h = size
    _fur(keys, fid, name, "lamp", size, weight, shape, colors, dict({"w": w, "d": d, "h": h}, **(p or {})), loot, desc, material, recipe)
    FURNITURE[fid]["lamp"] = lamp


_lamp(["mov_lamp"], "floor_lamp", "Floor Lamp", (0.4, 0.4, 1.6), 6.0, "floor_lamp", ["#E8DCC0", "#3A3A3C"], "small", {},
      [("store", 0.01), ("study", 0.01)], "A standing lamp with a cloth drum shade on a slim black stem.",
      recipe=([("metal_pipe", 1), ("copper_wire", 2), ("light_bulb", 1), ("cloth", 1)], ("screw",)))
_lamp(["mov_fancy_outdoor_lamp"], "lantern_post", "Lantern Post", (0.3, 0.3, 2.2), 14.0, "post_lamp", ["#2A2A2C", "#F4E8C0"], "post",
      {"kind": 0}, [("store", 0.004)], "A black lantern of four glass sides on a fluted garden post.")
_lamp(["mov_round_outdoor_lamp"], "globe_post_lamp", "Globe Post Lamp", (0.3, 0.3, 2.4), 12.0, "post_lamp", ["#6A6E72", "#F2F0E8"],
      "post", {"kind": 1}, [("store", 0.004)], "A white glass globe on a tall gray post.")
_lamp(["mov_oval_outdoor_lamp"], "garden_globe_lamp", "Garden Globe Lamp", (0.28, 0.28, 1.1), 7.0, "post_lamp", ["#3A4A3A", "#F4ECD0"],
      "small", {"kind": 2}, [("store", 0.005), ("barn", 0.004)], "An oval glass globe on a short green garden post.")
_lamp(["mov_modern_outdoor_lamp"], "bollard_light", "Bollard Light", (0.2, 0.2, 0.8), 6.0, "post_lamp", ["#4A4E54", "#F0F2EE"], "small",
      {"kind": 3}, [("store", 0.005)], "A squat steel bollard with a band of light near its top, for lighting a path.")
_lamp(["mov_light_construction"], "work_light", "Work Light", (0.7, 0.7, 1.8), 10.0, "work_light", ["#E8B830", "#2A2A2C"], "work", {},
      [("workshop", 0.02)], "Twin halogen heads on a yellow tripod, the kind builders light a site with.",
      recipe=([("metal_pipe", 3), ("copper_wire", 4), ("light_bulb", 2), ("scrap_metal", 2)], ("screw",)))

# Batch 26: fridges and freezers. Set down at a settlement, a cold store is storage like a chest of drawers that also joins
# the grid at the nearest electrical structure; while it has power, day and night, food in it keeps (a fridge slows its
# spoiling to a quarter, a freezer stops it) and colonists put food that spoils in it first.
def _cold(keys, fid, name, size, weight, shape, colors, slots, cold, p=None, loot=(), desc="", material="metal"):
    _store(keys, fid, name, size, weight, shape, colors, slots, p, loot, desc, material)
    FURNITURE[fid]["cold"] = cold


_cold(["mov_fridge", "mov_fridge_steel"], "kitchen_fridge", "Kitchen Fridge", (0.7, 0.7, 1.8), 52.0, "fridge", ["#ECEBE6", "#A8ACB0"], 12, "fridge",
      {"kind": 0}, [("kitchen", 0.006)], "A tall fridge with a freezer door above the main one and long chrome handles.")
_cold(["mov_plain_fridge"], "larder_fridge", "Larder Fridge", (0.6, 0.65, 1.5), 45.0, "fridge", ["#F2F0EA", "#8A9098"], 10, "fridge",
      {"kind": 1}, [("kitchen", 0.006)], "A plain white fridge of one door, shelves all the way up.")
_cold(["mov_trailer_fridge", "mov_fridge_mini"], "camper_fridge", "Camper Fridge", (0.5, 0.5, 0.85), 22.0, "fridge", ["#E4DED0", "#6A6A6A"], 6, "fridge",
      {"kind": 2}, [("kitchen", 0.005)], "A small cream fridge that fits under a camper's counter.")
_cold(["mov_industrial_fridge"], "display_fridge", "Glass-Door Display Fridge", (0.7, 0.75, 2.0), 55.0, "display_fridge",
      ["#C8CCD0", "#2A2A2C"], 16, "fridge", {}, [("store", 0.006)],
      "A tall steel store fridge with a glass door, lit shelves behind it and a sign panel across its top.")
_cold(["mov_chest_freezer"], "chest_freezer", "Chest Freezer", (1.2, 0.7, 0.85), 45.0, "chest_freezer", ["#F0EFEA", "#8A9098"], 12,
      "freezer", {"kind": 0}, [("kitchen", 0.004), ("barn", 0.004)], "A long white chest freezer with a lid that lifts at the front.")
_cold(["mov_popsicle_freezer"], "shop_freezer", "Shop Freezer", (1.0, 0.65, 0.85), 40.0, "chest_freezer", ["#2E6AB0", "#E8E8E2"], 10,
      "freezer", {"kind": 1}, [("store", 0.006)], "A blue shop freezer with sliding glass lids, the kind ice cream is sold from.")

# The building a cold store becomes by its kind (FurnitureRules.BuildingOf), and its watts (buildings.json).
COLD_BUILDINGS = {"fridge": "placed_fridge", "freezer": "placed_freezer"}
COLD_POWER = {"fridge": 150, "freezer": 200}


# Batch 27: cooking appliances. An electric cooker set down at a settlement joins the grid like a lamp and is a cooking
# station (it cooks what a campfire cooks) while it has power, drawing its watts only while the survivor stands at it to
# cook. A brazier, a grill or a wood stove is set down as a fire that is fed and lit like a campfire. A kitchen gadget (a
# toaster, a coffee maker) cheers a settlement that has power.
def _cooker(keys, fid, name, size, weight, shape, colors, cooker, p=None, loot=(), desc="", material="metal"):
    w, d, h = size
    _fur(keys, fid, name, "cooker", size, weight, shape, colors, dict({"w": w, "d": d, "h": h}, **(p or {})), loot, desc, material)
    FURNITURE[fid]["cooker"] = cooker


def _fire(keys, fid, name, size, weight, shape, colors, fire, p=None, loot=(), desc="", material="metal", recipe=None):
    w, d, h = size
    _fur(keys, fid, name, "fire", size, weight, shape, colors, dict({"w": w, "d": d, "h": h}, **(p or {})), loot, desc, material, recipe)
    FURNITURE[fid]["fire"] = fire


def _gadget(keys, fid, name, size, weight, shape, colors, p=None, loot=(), desc="", material="plastic"):
    w, d, h = size
    _fur(keys, fid, name, "appliance", size, weight, shape, colors, dict({"w": w, "d": d, "h": h}, **(p or {})), loot, desc, material)


_cooker(["mov_oven"], "kitchen_range", "Kitchen Range", (0.76, 0.66, 0.92), 50.0, "range", ["#E6E2D6", "#2A2A2C"], "range", {"kind": 0},
        [("kitchen", 0.004)], "A freestanding enamel stove: four burners on top, a dial panel behind them and an oven with a window below.")
_cooker(["mov_modern_oven"], "ceramic_range", "Ceramic-Top Range", (0.6, 0.62, 0.9), 45.0, "range", ["#C8CCD0", "#1A1A1C"], "range",
        {"kind": 1}, [("kitchen", 0.004)], "A steel stove with a smooth black glass cooktop and a convection oven below.")
_cooker(["mov_industrial_oven"], "catering_range", "Catering Range", (0.9, 0.8, 0.92), 55.0, "range", ["#B4B8BC", "#2A2A2C"], "range",
        {"kind": 2}, [("store", 0.003)], "A broad stainless stove from a diner's kitchen: six heavy burners over a double oven.")
_cooker(["mov_deep_fryer"], "deep_fryer", "Deep Fryer", (0.42, 0.72, 1.05), 38.0, "fryer", ["#B8BCC0", "#2A2A2C"], "range", {},
        [("store", 0.003)], "A floor-standing stainless fryer with two wire baskets hung over its well.")
_cooker(["mov_microwave"], "microwave_oven", "Microwave Oven", (0.5, 0.38, 0.3), 12.0, "microwave", ["#E8E6E0", "#2A2A2C"], "small", {},
        [("kitchen", 0.008), ("store", 0.004), ("workshop", 0.003)], "A countertop microwave with a dark glass door and a keypad beside it.")
_fire(["mov_bbq"], "kettle_grill", "Kettle Grill", (0.85, 0.6, 0.95), 12.0, "kettle_grill", ["#1E1E20", "#8A8E92"], "grill", {},
      [("barn", 0.004), ("workshop", 0.003)], "A round charcoal grill on three legs, its domed lid hung on the side.")
_fire(["mov_brazier"], "fire_brazier", "Brazier", (0.6, 0.6, 0.9), 18.0, "brazier", ["#3A3634", "#6A4A3A"], "brazier", {},
      [("workshop", 0.004)], "A steel fire basket of welded bars on three legs.",
      recipe=([("scrap_metal", 8), ("metal_pipe", 3)], ("hammer",)))
_fire(["mov_antique_stove"], "wood_stove", "Wood Stove", (0.8, 0.6, 0.9), 52.0, "wood_stove", ["#2E2E30", "#B8A070"], "stove", {},
      [("barn", 0.003)], "An old cast-iron stove on bowed legs, with a door to its firebox, a cooktop above and a flue collar at the back.")
_gadget(["mov_toaster"], "toaster", "Toaster", (0.28, 0.17, 0.2), 1.5, "toaster", ["#C8CCD0", "#2A2A2C"], {},
        [("kitchen", 0.01), ("store", 0.004)], "A chrome two-slot toaster with a lever down its side.")
_gadget(["mov_coffee_maker"], "coffee_maker", "Drip Coffee Maker", (0.22, 0.25, 0.35), 2.5, "coffee_maker", ["#2A2A2C", "#C8D0D4"],
        {"kind": 0}, [("kitchen", 0.008), ("office", 0.008)], "A black filter coffee maker with a glass pot on its warming plate.")
_gadget(["mov_espresso"], "espresso_machine", "Espresso Machine", (0.32, 0.3, 0.36), 9.0, "coffee_maker", ["#B8BCC0", "#2A2A2C"],
        {"kind": 1}, [("store", 0.004), ("kitchen", 0.003)], "A steel espresso machine with a pressure gauge, a steam wand and a group head.",
        material="metal")
_gadget(["mov_hotdog_machine"], "hot_dog_roller", "Hot Dog Roller", (0.5, 0.35, 0.22), 8.0, "hot_dog_roller", ["#B8BCC0", "#C83A2A"], {},
        [("store", 0.004)], "A steel grill of chrome rollers that turn sausages over its heat, from a convenience store's counter.",
        material="metal")
_gadget(["mov_popcorn_machine"], "popcorn_machine", "Popcorn Machine", (0.5, 0.4, 0.75), 14.0, "popcorn_machine", ["#C82A2A", "#E8C040"], {},
        [("store", 0.003)], "A red popcorn machine with a glass cabinet and a kettle hung in its top.", material="metal")

# Cookers' and fires' buildings by their kind (FurnitureRules.BuildingOf), and their watts and heat (buildings.json).
COOKER_BUILDINGS = {"range": "placed_cooker", "small": "placed_small_cooker"}
COOKER_POWER = {"range": 1200, "small": 700}
FIRE_BUILDINGS = {"brazier": "placed_brazier", "grill": "placed_grill", "stove": "placed_wood_stove"}


# Batch 28: washrooms and laundry. A sink, a flushing toilet, a urinal or a shower set down or hung at a settlement cheers
# its people while it has running water (a water pump with power near its storage); a chemical toilet needs none; a
# dishwasher or a washing machine needs power and running water. A water cooler is a powered kitchen gadget and a napkin
# dispenser a fixture.
def _wash(keys, fid, name, kind, size, weight, shape, colors, p=None, loot=(), desc="", material="ceramic", wall=False):
    w, d, h = size
    args = (keys, fid, name, kind, size, weight, shape, colors, dict({"w": w, "d": d, "h": h}, **(p or {})), loot, desc, material)
    if wall:
        _fur(*args, mount="wall")
    else:
        _fur(*args)


_wash(["mov_sink"], "kitchen_sink", "Kitchen Sink Unit", "washroom", (0.8, 0.6, 0.9), 30.0, "sink_unit", ["#E8E4DA", "#C8CCD0"],
      {"kind": 0}, [("kitchen", 0.004)], "A white cabinet with a steel basin and drainboard set in its top and a gooseneck faucet.",
      material="wood")
_wash(["mov_chrome_sink"], "steel_sink_unit", "Steel Sink Unit", "washroom", (1.0, 0.6, 0.9), 34.0, "sink_unit", ["#B8BCC0", "#D8DCE0"],
      {"kind": 1}, [("kitchen", 0.003), ("store", 0.002)], "A stainless steel unit of two basins over a cabinet, a single faucet between them.",
      material="metal")
_wash(["mov_dark_industrial_sink"], "utility_sink", "Utility Sink", "washroom", (0.6, 0.55, 0.9), 16.0, "utility_sink",
      ["#3A3E42", "#B8BCC0"], {"kind": 0}, [("workshop", 0.004), ("barn", 0.003)],
      "A deep dark basin on four steel legs, a long-necked faucet over it, the kind a workshop scrubs up at.", material="plastic")
_wash(["mov_industrial_sink", "mov_industrial_sink_large"], "catering_sink", "Catering Sink", "washroom", (1.2, 0.6, 0.9), 30.0, "utility_sink", ["#B8BCC0", "#D8DCE0"],
      {"kind": 1}, [("store", 0.003)], "A long stainless double sink on legs with a backsplash and a shelf beneath.", material="metal")
_wash(["mov_hanging_sink"], "cloakroom_basin", "Cloakroom Basin", "washroom", (0.45, 0.25, 0.3), 9.0, "wall_basin", ["#F2F0EA", "#C8CCD0"],
      {"kind": 0}, [("general", 0.002)], "A small white basin that hangs on the wall, a single faucet over it.", wall=True)
_wash(["mov_fancy_hanging_sink"], "porcelain_wall_basin", "Porcelain Wall Basin", "washroom", (0.6, 0.25, 0.35), 14.0, "wall_basin",
      ["#F4F0E4", "#C8A048"], {"kind": 1}, [("general", 0.002)],
      "A scalloped porcelain basin hung on the wall, with brass cross-handle faucets and a brass trap.", wall=True)
_wash(["mov_fancy_toilet"], "porcelain_toilet", "Porcelain Toilet", "washroom", (0.4, 0.7, 0.8), 26.0, "toilet", ["#F4F2EC", "#C8CCD0"],
      {"kind": 0}, [("bathroom", 0.004)], "A white toilet with its tank on the back and a chrome flush lever.")
_wash(["mov_low_toilet"], "low_level_toilet", "Low-Level Toilet", "washroom", (0.4, 0.6, 0.85), 24.0, "toilet", ["#E8ECEE", "#D8DCE0"],
      {"kind": 1}, [("bathroom", 0.004)], "A plain toilet with a slim tank on a short pipe behind it, its lever at the side.")
_wash(["mov_chemical_toilet"], "chemical_toilet", "Chemical Toilet", "latrine", (0.4, 0.45, 0.42), 5.0, "chemical_toilet",
      ["#E8E4D8", "#3A6A9A"], {}, [("barn", 0.003), ("store", 0.002)],
      "A camper's toilet: a plastic seat on a tank that lifts off to empty, a pump on its side.", material="plastic")
_wash(["mov_urinal"], "wall_urinal", "Urinal", "washroom", (0.36, 0.25, 0.6), 12.0, "urinal", ["#F2F2EE", "#C8CCD0"], {},
      [("general", 0.001)], "A white bowl that hangs on the wall with a chrome flush pipe over it.", wall=True)
_wash(["mov_wall_shower"], "shower_set", "Shower Set", "washroom", (0.3, 0.2, 1.2), 4.0, "shower_set", ["#C8CCD0", "#E8E8E4"], {},
      [("bathroom", 0.004)], "A chrome riser rail with a hand shower on it, a hose and a mixer valve, screwed to the wall.",
      material="metal", wall=True)
_wash(["mov_dishwasher", "mov_dishwasher_metal"], "dishwasher", "Dishwasher", "laundry", (0.6, 0.6, 0.85), 45.0, "dishwasher", ["#E8E6E0", "#2A2A2C"],
      {"kind": 0}, [("kitchen", 0.004)], "A kitchen dishwasher with a drop-down door, a control strip along its top and a plinth below.",
      material="metal")
_wash(["mov_industrial_dishwasher"], "pass_through_dishwasher", "Pass-Through Dishwasher", "laundry", (0.7, 0.75, 1.5), 55.0, "dishwasher",
      ["#B8BCC0", "#2A2A2C"], {"kind": 1}, [("store", 0.002)],
      "A stainless catering dishwasher whose hood lifts on a handle to slide racks of plates through.", material="metal")
_wash(["mov_combo_washer_dryer"], "washer_dryer", "Washer-Dryer", "laundry", (0.6, 0.6, 0.85), 52.0, "washing_machine",
      ["#E8E8E4", "#3A6A9A"], {}, [("bathroom", 0.003), ("general", 0.002)],
      "A front-loading washing machine that dries as well, with a round glass door and a dial.", material="metal")
_gadget(["mov_water_dispenser"], "water_cooler", "Water Cooler", (0.32, 0.32, 1.1), 12.0, "water_cooler", ["#E8E8E4", "#7AB8E0"], {},
        [("office", 0.006), ("medical", 0.003)], "A floor-standing cooler with a blue water bottle upside down on top and two spigots.")
_wash(["mov_towel_dispenser"], "towel_dispenser", "Paper Towel Dispenser", "washroom", (0.3, 0.12, 0.35), 2.0, "towel_dispenser",
      ["#E8E8E4", "#8A9098"], {}, [("bathroom", 0.003), ("office", 0.002)],
      "A white box for paper towels screwed to the wall by a basin, a slot along its foot.", material="plastic", wall=True)
_fur(["mov_napkin_dispenser"], "napkin_dispenser", "Napkin Dispenser", "fixture", (0.15, 0.12, 0.16), 0.6, "napkin_dispenser",
     ["#C8CCD0", "#F4F2EC"], {"w": 0.15, "d": 0.12, "h": 0.16}, [("store", 0.006)], "A chrome holder of paper napkins from a diner's table.",
     material="metal")

# Batch 29: amusements, music, vending and a gym. An arcade cabinet, a pinball table or a jukebox set down at a settlement
# cheers its people while it has power; drums are instruments to play; speakers, an amplifier and a microphone make a
# stage that cheers with power and an instrument; a film projector is a screen to watch. Drinks machines keep the
# settlement's food cold on the grid like a fridge and a snack machine holds its goods; a multi-gym and a mat are
# somewhere to keep fit.
def _piece(keys, fid, name, kind, size, weight, shape, colors, p=None, loot=(), desc="", material="metal"):
    w, d, h = size
    _fur(keys, fid, name, kind, size, weight, shape, colors, dict({"w": w, "d": d, "h": h}, **(p or {})), loot, desc, material)


_piece(["mov_arcade_machine"], "arcade_cabinet", "Arcade Cabinet", "amusement", (0.66, 0.82, 1.8), 55.0, "arcade_cabinet",
       ["#1E1E24", "#E8A020"], {}, [("store", 0.003)],
       "An upright arcade game: a lit marquee over a screen set back at a slant, two joysticks and their buttons for two players.",
       material="wood")
_piece(["mov_pinball_machine"], "pinball_table", "Pinball Table", "amusement", (0.74, 1.4, 1.9), 55.0, "pinball_table",
       ["#2A3A8A", "#C8CCD0", "#F0B030"], {}, [("store", 0.002)],
       "A pinball table on chrome legs, its glass over a bright playfield of bumpers and flippers, a lit backbox at its back.",
       material="wood")
_piece(["mov_jukebox"], "jukebox", "Jukebox", "amusement", (0.85, 0.62, 1.5), 55.0, "jukebox", ["#7A2A1E", "#F0A030"], {},
       [("store", 0.002)], "A wooden jukebox with a rounded top, lit tubes following its arch, a window onto its record and a "
       "chrome grille below.", material="wood")
_piece(["mov_kick_drum"], "bass_drum", "Bass Drum", "instrument", (0.6, 0.55, 0.6), 9.0, "drum", ["#8A1E2A", "#D8DCE0"], {"kind": 0},
       [("study", 0.004), ("store", 0.002)], "A bass drum on its side on two spurs, its foot pedal and felt beater behind it.",
       material="wood")
_piece(["mov_snare_drum"], "snare_drum", "Snare Drum", "instrument", (0.45, 0.45, 0.7), 5.0, "drum", ["#8A1E2A", "#D8DCE0"], {"kind": 1},
       [("study", 0.004), ("store", 0.002)], "A shallow snare drum on a three-legged stand, its throw-off lever at the side.",
       material="wood")
_piece(["mov_tom_drum"], "floor_tom", "Floor Tom", "instrument", (0.45, 0.45, 0.62), 7.0, "drum", ["#8A1E2A", "#D8DCE0"], {"kind": 2},
       [("study", 0.004), ("store", 0.002)], "A deep tom drum standing on three chrome legs.", material="wood")
_piece(["mov_speaker_cabinet"], "stage_speaker", "Stage Speaker", "stage", (0.6, 0.45, 1.0), 30.0, "speaker_cabinet",
       ["#1E1E20", "#8A9098"], {"kind": 0}, [("workshop", 0.003), ("store", 0.002)],
       "A black stage speaker: two woofers and a horn behind a steel mesh, steel corners and a handle on each side.")
_piece(["mov_speaker_cabinet_wood"], "wooden_speaker", "Wooden Speaker Cabinet", "stage", (0.45, 0.35, 0.8), 18.0, "speaker_cabinet",
       ["#8A5A32", "#3A3430"], {"kind": 1}, [("study", 0.003), ("store", 0.002)],
       "A tall wooden speaker on rubber feet, a woofer and a tweeter under a dark cloth grille.", material="wood")
_piece(["mov_guitar_amplifier"], "guitar_amplifier", "Guitar Amplifier", "stage", (0.55, 0.3, 0.5), 16.0, "speaker_cabinet",
       ["#1E1E20", "#C8B890"], {"kind": 2}, [("study", 0.003), ("workshop", 0.002)],
       "A combo amplifier for an electric guitar: a row of knobs and a red lamp over a wheat-colored grille, a strap handle on top.")
_piece(["mov_microphone"], "microphone_stand", "Microphone Stand", "stage", (0.32, 0.45, 1.6), 4.0, "stage_microphone",
       ["#2A2A2C", "#B8BCC0"], {}, [("store", 0.003)], "A microphone in its clip on a boom stand with a round iron base, its cable coiled at the foot.")
_piece(["mov_projector"], "film_projector", "Film Projector", "screen", (0.5, 0.6, 1.4), 14.0, "film_projector", ["#4A4E56", "#C8CCD0"], {},
       [("study", 0.003), ("office", 0.002)], "A reel-to-reel film projector on a folding stand, a reel on each arm. Shone on a pale "
       "wall, it shows a film to the room.")
_cold(["mov_soda_machine"], "drinks_machine", "Drinks Machine", (0.9, 0.8, 1.83), 55.0, "vending_machine", ["#B82A2A", "#F2F2EE"], 16, "fridge",
      {"kind": 0}, [("store", 0.003)], "A red can machine: a lit picture across its front, a column of selection buttons and a flap at the foot.")
_cold(["mov_soda_machine_large"], "wide_drinks_machine", "Wide Drinks Machine", (1.2, 0.85, 1.9), 55.0, "vending_machine",
      ["#2A5AA8", "#F2F2EE"], 20, "fridge", {"kind": 0}, [("store", 0.002)],
      "A broad blue can machine with a lit picture across its front and two rows of selection buttons.")
_cold(["mov_soda_vending_machine"], "bottle_vending_machine", "Bottle Vending Machine", (0.95, 0.85, 1.85), 55.0, "vending_machine",
      ["#2A2A2E", "#C8CCD0"], 16, "fridge", {"kind": 1, "stock": 1}, [("store", 0.002), ("office", 0.002)],
      "A glass-fronted machine of chilled bottles standing in spiral coils, a keypad beside them.")
_store(["mov_snack_vending_machine"], "snack_machine", "Snack Machine", (0.95, 0.85, 1.85), 55.0, "vending_machine", ["#3A3A40", "#C8CCD0"],
       16, {"kind": 1, "stock": 0}, [("store", 0.002), ("office", 0.002)],
       "A glass-fronted machine of chips and bars in spiral coils, a keypad and a coin slot beside them.", material="metal")
_piece(["mov_fitness_contraption"], "multi_gym", "Multi-Gym", "fitness", (1.0, 1.6, 2.0), 55.0, "multi_gym", ["#2A2A2E", "#B82A2A"], {},
       [("workshop", 0.002)], "A steel frame with a stack of weights on guide rods, a pulley and a bar overhead, a padded seat and leg rolls.")
_piece(["mov_gymn_mat"], "gym_mat", "Folding Gym Mat", "fitness", (1.0, 2.0, 0.1), 8.0, "gym_mat", ["#2A6AB8", "#1E3A6A"], {"panels": 4},
       [("store", 0.003), ("barn", 0.002)], "A thick folding tumbling mat of four foam panels covered in blue vinyl.", material="plastic")

# Batch 30: beds, a sickbay and shop fixtures. A mattress, a folding cot or a gurney set down is a bed (`placed_bed`): a
# colonist claims it, the survivor rests in it to make it their respawn point, and sleeping in it lifts the sleeper's
# morale by its `rest`. A microscope, a drip stand and a medical scale make a sickbay. A cash register is a till (storage);
# a turnstile and a satellite dish stand where they are put.
def _bed(keys, fid, name, size, weight, shape, colors, rest, p=None, loot=(), desc="", material="fabric"):
    w, d, h = size
    _fur(keys, fid, name, "bed", size, weight, shape, colors, dict({"w": w, "d": d, "h": h}, **(p or {})), loot, desc, material)
    FURNITURE[fid]["rest"] = rest


_bed(["mattress"], "single_mattress", "Single Mattress", (0.9, 1.9, 0.2), 15.0, "mattress", ["#E8E4DA", "#6A88B0"], 2, {},
     [("wardrobe", 0.004), ("store", 0.002)], "A single sprung mattress in striped ticking, piped round its edges and tufted with buttons.")
_bed(["mov_cot"], "folding_cot", "Folding Camp Cot", (0.7, 1.9, 0.45), 9.0, "folding_cot", ["#5E6A40", "#B8BCC0"], 1, {},
     [("barn", 0.004), ("store", 0.003)], "An olive canvas cot on folding aluminum legs, the kind kept for guests and camps.", material="metal")
_bed(["mov_gurney"], "hospital_gurney", "Hospital Gurney", (0.7, 2.0, 0.9), 40.0, "gurney", ["#C8CCD0", "#3E6A9A"], 1, {},
     [("medical", 0.004)], "A wheeled hospital stretcher with a padded top, its back rest raised and its side rails up.", material="metal")
_piece(["mov_microscope"], "lab_microscope", "Microscope", "infirmary", (0.2, 0.3, 0.4), 4.0, "microscope", ["#ECEAE2", "#2A2A2C"], {},
       [("medical", 0.004), ("study", 0.002)], "A laboratory microscope with three objectives on a turret and a lamp in its foot.")
_piece(["mov_mobile_bloodbag"], "drip_stand", "IV Stand", "infirmary", (0.55, 0.55, 1.9), 5.0, "drip_stand", ["#D8DCE0", "#E8F0F2"], {},
       [("medical", 0.004)], "A chrome IV stand on five casters, a clear bag hanging from its hooks.")
_piece(["mov_scale_medical"], "medical_scale", "Medical Scale", "infirmary", (0.4, 0.5, 1.5), 12.0, "medical_scale", ["#ECEAE4", "#B8BCC0"], {},
       [("medical", 0.004)], "A doctor's beam scale: a platform, sliding weights on a beam and a height rod.")
_store(["mov_cash_register"], "cash_register", "Cash Register", (0.4, 0.45, 0.3), 9.0, "cash_register", ["#2A2A2E", "#E8E2D0"], 2, {},
       [("store", 0.006)], "An electronic cash register with a sloping keyboard, a display on a stalk and a cash drawer that springs open.",
       material="metal")
_fur(["mov_turnstile_metal"], "turnstile", "Steel Turnstile", "fixture", (0.9, 0.7, 1.0), 40.0, "turnstile", ["#B8BCC0", "#2A2A2C"],
     {"w": 0.9, "d": 0.7, "h": 1.0}, [("store", 0.002)], "A waist-high steel turnstile with three arms, one always barring the way.",
     material="metal")
_fur(["mov_satellite_dish"], "satellite_dish", "Satellite Dish", "fixture", (0.85, 0.75, 1.05), 12.0, "satellite_dish",
     ["#E4E4E0", "#3A3A3E"], {"w": 0.85, "d": 0.75, "h": 1.05}, [("workshop", 0.003), ("barn", 0.002)],
     "A gray dish on a ground mount tilted at the sky, its receiver on an arm at the focus.", material="metal")

# Batch 31: workshop machines, screens, fans and telephones. A workshop machine (kind "machine") is set down on the grid as
# the building of its station (`FurnitureRules.MachineBuildingOf`): a forge smelts like a furnace, fed fuel, while its
# blower has power; a bench grinder sharpens without a whetstone, a key cutting machine copies keys without a file and a
# concrete mixer mixes three buckets at once, each while it has power and someone works at it. Screens cheer a powered
# settlement, as fans (kind "ventilation") do; telephones are decorations now the lines are dead.
MACHINE_BUILDINGS = {"furnace": "placed_forge", "grinder": "placed_grinder", "key_cutter": "placed_key_cutter",
                     "concrete_mixer": "placed_concrete_mixer"}
MACHINE_USE = {"furnace": "it smelts what a furnace smelts, fed charcoal or wood, while its blower has power (150 W)",
               "grinder": "it sharpens a blade without a whetstone while there is power, drawing 370 W only while someone works at it",
               "key_cutter": "it cuts a copy of a key from a blank without a file while there is power, drawing 250 W only while someone "
                             "works at it",
               "concrete_mixer": "it mixes three buckets of concrete at once while there is power, drawing 650 W only while someone works "
                                 "at it"}


def _machine(keys, fid, name, station, size, weight, shape, colors, p=None, loot=(), desc=""):
    w, d, h = size
    _fur(keys, fid, name, "machine", size, weight, shape, colors, dict({"w": w, "d": d, "h": h}, **(p or {})), loot, desc, "metal")
    FURNITURE[fid]["station"] = station


_machine(["mov_electric_blower_forge"], "blower_forge", "Electric Blower Forge", "furnace", (0.9, 0.7, 0.95), 45.0, "blower_forge",
         ["#3A3A3E", "#8A3A1E", "#2A5A8A"], {}, [("workshop", 0.002), ("barn", 0.002)],
         "A steel forge pan on angle-iron legs, a clay-lined firepot at its heart and an electric blower at its side to drive air "
         "through the coals.")
_machine(["mov_key_duplicator"], "key_cutting_machine", "Key Cutting Machine", "key_cutter", (0.45, 0.35, 0.35), 14.0, "key_cutter",
         ["#B8BCC0", "#2A4A8A"], {}, [("store", 0.003), ("workshop", 0.002)],
         "A bench-top key cutter: two vises on a sliding carriage, a tracer for the old key and a cutting wheel for the blank.")
_machine(["mov_bench_grinder"], "bench_grinder", "Bench Grinder", "grinder", (0.5, 0.4, 1.05), 24.0, "bench_grinder",
         ["#4A6A8A", "#8A9098"], {}, [("workshop", 0.004), ("barn", 0.002)],
         "A double-ended grinder bolted to a steel pedestal, a coarse and a fine wheel under their guards.")
_machine(["mov_concrete_mixer"], "concrete_mixer", "Concrete Mixer", "concrete_mixer", (0.8, 1.3, 1.3), 55.0, "concrete_mixer",
         ["#D8A020", "#3A3A3E"], {}, [("barn", 0.002), ("workshop", 0.002)],
         "An electric drum mixer on a wheeled frame, its orange drum tipped up toward the mouth and a hand wheel to pour it.")
_wall(["mov_extractor_hood"], "extractor_hood", "Extractor Hood", "ventilation", (0.6, 0.25, 0.45), 8.0, "extractor_hood",
      ["#C8CCD0", "#3A3A3E"], {}, [("kitchen", 0.003)], "A slimline stainless range hood, its fan behind a grease filter and its "
      "chimney up the wall.", material="metal")
_wall(["mov_air_conditioner"], "air_conditioner", "Air Conditioner", "ventilation", (0.8, 0.22, 0.3), 10.0, "air_conditioner",
      ["#EEEEEA", "#3A3A3E"], {}, [("office", 0.003), ("store", 0.002)], "A wall-mounted air conditioner: a white casing, a louvered "
      "vent along its foot and a small display.", material="plastic")
_piece(["mov_desktop_computer"], "desktop_computer", "Desktop Computer", "screen", (0.5, 0.45, 0.45), 12.0, "desktop_computer",
       ["#D8D0BC", "#1B2631", "#C9C4B6"], {}, [("office", 0.004), ("study", 0.003)],
       "A beige desktop computer, its monitor and keyboard, with a game or two still on the disk.", material="plastic")
_wall(["mov_security_wall_monitors"], "security_monitors", "Security Monitors", "screen", (0.9, 0.2, 0.6), 14.0, "security_monitors",
      ["#2A2A2E", "#2A3A44"], {}, [("office", 0.002)], "A bank of four small monitors in a steel frame, made for watching cameras.", material="metal")
_piece(["mov_security_terminal"], "security_console", "Security Console", "screen", (0.7, 0.5, 0.55), 16.0, "security_console",
       ["#3A3E44", "#22343A", "#C8CCD0"], {}, [("office", 0.002)],
       "A guard's console: a monitor on a sloping desk unit, a keypad and a joystick to turn the cameras.")
_fur(["mov_tv_camera"], "studio_camera", "Studio Camera", "fixture", (0.6, 0.65, 1.6), 22.0, "studio_camera", ["#2A2A2E", "#8A9098"],
     {"w": 0.6, "d": 0.65, "h": 1.6}, [("office", 0.002), ("store", 0.001)],
     "A television camera on a tripod, its lens hood forward, a viewfinder on top and a pan bar reaching back.", material="metal")
_wall(["mov_pay_phones"], "pay_phone", "Pay Phone", "decor", (0.3, 0.2, 0.55), 9.0, "pay_phone", ["#8A9098", "#1E1E20", "#D8DCE0"], {},
      [("store", 0.002)], "A coin telephone in a steel case, its handset on an armored cord; the line is long dead.", material="metal")
_fur(["mov_rotary_phone"], "rotary_phone", "Rotary Telephone", "decor", (0.2, 0.22, 0.13), 1.5, "rotary_phone",
     ["#E6DCC4", "#F2F2EE", "#3A3A3A"], {"w": 0.2, "d": 0.22, "h": 0.13}, [("study", 0.004), ("office", 0.003), ("general", 0.002)],
     "A dial telephone with a curled cord to its handset; the line is long dead.", material="plastic")
_fur(["mov_modern_phone"], "office_phone", "Office Telephone", "decor", (0.2, 0.18, 0.1), 1.0, "desk_phone",
     ["#2A2A2E", "#4A4A4E", "#8AC8E0"], {"w": 0.2}, [("office", 0.005)],
     "A push-button office telephone with a small display; the line is long dead.", material="plastic")

# Batch 32: a raised plant bed set down is a crop plot (`placed_planter`), packed up only with nothing growing in it.
_fur(["mov_raised_plantbed"], "raised_plant_bed", "Raised Plant Bed", "planter", (1.5, 0.75, 0.7), 24.0, "raised_plant_bed",
     ["#8A6A44", "#5E4630"], {"w": 1.5, "d": 0.75, "h": 0.7}, [("barn", 0.004), ("store", 0.002)],
     "A waist-high plank trough on four legs, lined and drained, for growing vegetables without kneeling.", recipe="raised_bed")

# Furniture keys of the reference that are not pieces set down here. A salvaged window is carried whole and taken apart at a
# workbench for its glass; broken glass is cullet for a crucible at the furnace (both `construction`). The reference's
# generic moveable is the engine's carrier for any picked-up piece; here every piece is its own item.
FURNITURE_MATERIALS = {"mov_window": "sash_window", "mov_window_wooden": "sash_window", "mov_window_tiled": "bathroom_window",
                       "mov_window_chrome": "aluminium_window", "mov_window_slider": "sliding_window", "broken_glass": "broken_glass"}
FURNITURE_INTERNAL = {"moveable": "the engine's generic carrier for a picked-up piece of furniture (every piece is its own item here)"}

# Salvaged windows: id -> (model kind, colours, weight kg, description). Taken apart (recipes.py) they give their glass and frame.
WINDOWS = {
    "sash_window": (0, ["#E8E4DA", "#9FC4C8", "#7A5634"], 14.0,
                    "A wooden sash window lifted out whole, frame, sashes and all: two panes over two, the paint flaking."),
    "bathroom_window": (1, ["#F2F2EE", "#C8D8DA", "#5E8A9A"], 8.0,
                        "A small bathroom window of frosted glass in a white frame, a row of glazed tiles still on its sill."),
    "aluminium_window": (2, ["#C8CCD0", "#9FC4C8", "#5E6166"], 12.0,
                         "A casement window in a bright aluminum frame, its pane whole and its handle still on."),
    "sliding_window": (3, ["#D8DCE0", "#9FC4C8", "#3A3A3E"], 16.0,
                       "A wide window of two panes that slide past each other on an aluminum track."),
}

FURNITURE_COMFORT = {"seat": "somewhere to sit", "table": "a table to eat at", "counter": "a counter to prepare food on",
                     "plant": "something green growing", "decor": "a decoration", "picture": "a picture on the wall",
                     "memorial": "a place to remember the dead", "lamp": "lamplight in the evenings",
                     "latrine": "a proper toilet", "instrument": "an instrument to play", "fitness": "somewhere to keep fit",
                     "infirmary": "a sickbay's equipment"}

# The building a lamp becomes by its kind (FurnitureRules.BuildingOf), and its watts and reach (buildings.json).
LAMP_BUILDINGS = {"small": "placed_lamp", "post": "placed_post_lamp", "work": "placed_work_light"}
LAMP_POWER = {"small": (40, 8), "post": (60, 14), "work": (150, 22)}

# What a piece is built from at the workbench, by its recipe kind: (inputs, tools by action).
FURNITURE_RECIPES = {
    "wooden": ([("planks", 4), ("nails", 8)], ("saw", "hammer")),
    "upholstered": ([("planks", 4), ("nails", 8), ("cloth", 3)], ("saw", "hammer")),
    "metal": ([("metal_pipe", 3), ("scrap_metal", 2)], ("hammer",)),
    "sling": ([("planks", 4), ("nails", 4), ("cloth", 2)], ("saw",)),
    "stool": ([("planks", 2), ("nails", 4)], ("saw", "hammer")),
    "bench": ([("planks", 5), ("nails", 10)], ("saw", "hammer")),
    "park_bench": ([("planks", 6), ("scrap_metal", 6), ("nails", 12)], ("saw", "hammer")),
    "futon": ([("planks", 8), ("nails", 12), ("cloth", 8)], ("saw", "hammer")),
    "table": ([("planks", 6), ("nails", 12)], ("saw", "hammer")),
    "counter": ([("planks", 8), ("nails", 16), ("stone", 2)], ("saw", "hammer")),
    "metal_counter": ([("metal_pipe", 4), ("scrap_metal", 6)], ("hammer",)),
    "curtain": ([("cloth", 4), ("planks", 1)], ("saw",)),
    "long_curtain": ([("cloth", 6), ("metal_pipe", 1)], ()),
    "raised_bed": ([("planks", 6), ("nails", 12)], ("saw", "hammer")),
}


def furniture(c):
    """A placeable piece of furniture (FURNITURE); None leaves the reference deferred to a later batch."""
    spec = FURNITURE.get(c.key)
    if spec is None:
        return None
    w, d, h = spec["size"]
    it = item(c, "Construction", spec["weight"], rarity="uncommon", tags=("furniture", spec["kind"]), color=spec["colors"][0],
              material=spec["material"], desc=spec["desc"])
    it["name"] = spec["name"]
    it["icon"] = "".join(x[0] for x in spec["name"].split()[:2]).upper()
    it["art"] = {"shape": spec["shape"], "colors": list(spec["colors"]), "p": dict(spec["p"])}
    it["furniture"] = {"kind": spec["kind"], "width": w, "depth": d, "height": h}
    lead = spec["desc"].rstrip(".") + ". " if spec["desc"] else ""
    if spec["kind"] == "storage":
        wall = spec["mount"] == "wall"
        it["furniture"]["slots"] = spec["slots"]
        if wall:
            it["furniture"]["mount"] = "wall"
        it["deploys"] = "hung_storage" if wall else "placed_storage"
        it["description"] = lead + f"{'Hung on a wall' if wall else 'Set down'} at a settlement, it holds {spec['slots']} stacks of its " \
            "goods for your people; it is packed up only when empty."
        cold = spec.get("cold", "")
        if cold:
            it["furniture"]["cold"] = cold
            it["deploys"] = COLD_BUILDINGS[cold]
            it["description"] = lead + f"Set down within a cable's reach of a settlement's grid, it holds {spec['slots']} stacks of its goods " \
                f"for your people and, while there is power ({COLD_POWER[cold]} W, day and night), " + \
                ("food in it does not spoil" if cold == "freezer" else "food in it spoils at a quarter of the pace") + \
                "; your people put food that spoils in it first. It is packed up only when empty."
    elif spec["kind"] == "lamp":
        watts, reach = LAMP_POWER[spec["lamp"]]
        it["furniture"]["lamp"] = spec["lamp"]
        it["deploys"] = LAMP_BUILDINGS[spec["lamp"]]
        it["description"] = lead + f"Set down within a cable's reach of a settlement's grid, it lights {reach} m about it at night " \
            f"while there is power, drawing {watts} W" + ("; a lamp post also carries the cable 8 m on" if spec["lamp"] == "post" else "") + \
            ". With power at the settlement, lamplight in the evenings lifts colonists' morale."
    elif spec["kind"] == "cooker":
        it["furniture"]["cooker"] = spec["cooker"]
        it["deploys"] = COOKER_BUILDINGS[spec["cooker"]]
        it["description"] = lead + "Set down within a cable's reach of a settlement's grid, it cooks what a campfire cooks while there is " \
            f"power, drawing {COOKER_POWER[spec['cooker']]} W only while someone stands at it to cook."
    elif spec["kind"] == "fire":
        it["furniture"]["fire"] = spec["fire"]
        it["deploys"] = FIRE_BUILDINGS[spec["fire"]]
        it["description"] = lead + "Set down, fed with logs or charcoal and lit with a flame, it " + \
            {"brazier": "warms those about it, lights the night", "grill": "keeps the hands warm",
             "stove": "warms a room as well as a fireplace"}[spec["fire"]] + " and cooks what a campfire cooks. Put it out to pack it up."
    elif spec["kind"] in ("washroom", "laundry"):
        wall = spec["mount"] == "wall"
        if wall:
            it["furniture"]["mount"] = "wall"
        it["deploys"] = "hung_decor" if wall else "placed_furniture"
        what = "a washroom fitting" if spec["kind"] == "washroom" else "a machine that washes for them"
        needs = "running water (a water pump with power near its storage)" if spec["kind"] == "washroom" else \
            "power and running water (a water pump near its storage)"
        it["description"] = lead + f"{'Hung on a wall' if wall else 'Set down'} near a settlement's storage, {what} lifts colonists' " \
            f"morale while the settlement has {needs}."
    elif spec["kind"] == "bed":
        it["furniture"]["rest"] = spec["rest"]
        it["deploys"] = "placed_bed"
        it["description"] = lead + "Set down, it is a bed: a colonist claims it, and resting in it makes it your respawn point; " \
            "sleeping in it lifts the sleeper's morale."
    elif spec["kind"] == "planter":
        it["deploys"] = "placed_planter"
        it["description"] = lead + "Set down, it is a bed to grow a crop in: plant any seed you have and keep it watered, by hand or " \
            "from a running electric water pump within 10 m. It is packed up only when nothing grows in it."
    elif spec["kind"] == "machine":
        it["furniture"]["station"] = spec["station"]
        it["deploys"] = MACHINE_BUILDINGS[spec["station"]]
        it["description"] = lead + f"Set down within a cable's reach of a settlement's grid, {MACHINE_USE[spec['station']]}."
    elif spec["kind"] in ("appliance", "amusement", "screen", "ventilation"):
        wall = spec["mount"] == "wall"
        if wall:
            it["furniture"]["mount"] = "wall"
        it["deploys"] = "hung_decor" if wall else "placed_furniture"
        it["description"] = lead + f"{'Hung on a wall' if wall else 'Set down'} near a settlement's storage, it lifts colonists' morale " \
            "while the settlement has power."
    elif spec["kind"] == "stage":
        it["deploys"] = "placed_furniture"
        it["description"] = lead + "Set down near a settlement's storage, it lifts colonists' morale while the settlement has power and an " \
            "instrument to play."
    elif spec["mount"] == "wall":
        it["furniture"]["mount"] = "wall"
        it["deploys"] = "hung_decor"
        it["description"] = (spec["desc"].rstrip(".") + ". " if spec["desc"] else "") + \
            f"Hung on a wall near a settlement's storage, {FURNITURE_COMFORT[spec['kind']]} lifts colonists' morale."
    elif spec["kind"] == "fixture":
        it["deploys"] = "placed_furniture"
        solid = h >= 0.35 and (w >= 0.35 or d >= 0.35)
        it["description"] = (spec["desc"].rstrip(".") + ". " if spec["desc"] else "") + \
            ("Set down where it is wanted; the infected must go around it." if solid else "Set down where it is wanted.")
    else:
        it["deploys"] = "placed_furniture"
        it["description"] = (spec["desc"].rstrip(".") + ". " if spec["desc"] else "") + \
            f"Set down near a settlement's storage, {FURNITURE_COMFORT[spec['kind']]} lifts colonists' morale."
    if spec["loot"]:
        it["loot"] = loot(*spec["loot"])
    return it, ["furniture"]


FAMILY_BUILDERS = {
    "food": food, "drink": drink, "cookware": cookware, "tool": tool, "melee_weapon": melee, "clothing": wearable, "armor": wearable,
    "accessory": wearable, "bag": bag, "medical": medical, "firearm": firearm, "weapon_part": weapon_part, "ammunition": ammunition,
    "explosive": explosive, "farming": farming, "animal_product": animal_product, "fishing_hunting": fishing, "camping": camping,
    "light_fire": light_fire, "vehicle_part": vehicle_part, "construction_material": construction, "industrial_material": industrial,
    "electronics": electronics, "literature": literature, "security": security, "household": household, "salvage": household,
    "furniture": furniture,
}


# ----------------------------------------------------------------------------------------------- salvage

METAL_WORDS = ("metal", "steel", "iron", "tin", "brass", "copper", "aluminum", "aluminium", "chrome", "silver", "gold", "scrap")
WOOD_WORDS = ("wood", "wooden", "oak", "pine", "log", "plank", "bamboo")
FABRIC_WORDS = ("cloth", "cotton", "wool", "woolen", "denim", "linen", "silk", "satin", "fabric", "plush", "towel", "pillow",
                "sheet", "rag", "fleece", "flannel", "canvas", "burlap", "tarp", "felt", "velvet")
DEVICE_SHAPES = {"radio", "walkie_talkie", "phone", "desk_phone", "tv", "laptop", "remote", "calculator", "camera", "handheld_console",
                 "speaker", "alarm_clock", "timer", "smoke_detector", "hair_dryer", "electric_razor", "headphones", "power_bank",
                 "appliance", "circuit_board", "antenna", "generator"}
JEWELLERY = ("ring", "necklace", "earring", "earrings", "bracelet", "watch", "stud", "piercing", "chain", "pendant", "locket", "dangle",
             "belly_button", "nose", "lip", "eyebrow", "tongue", "anklet", "brooch", "tiara")


def salvage(c, it, needs):
    """
    What an item breaks down into (`salvage`): rags from fabric, wire and boards from devices, scrap from metal
    things, planks from wooden ones, always into base materials that recipes and buildings use. Returns the needs,
    with "material" replaced by "salvage" when breaking down is what the item is for.
    """
    fam = c.family
    shape = (it.get("art") or {}).get("shape", "")
    w = it.get("weight", 0.3)
    mat = it.get("material", "")
    out = []
    if fam in ("food", "drink", "medical", "ammunition", "explosive", "firearm", "weapon_part", "literature", "construction_material",
               "industrial_material", "resource", "animal_product", "farming", "fishing_hunting", "security", "furniture", "tool", "melee_weapon"):
        return needs
    if shape in DEVICE_SHAPES or fam == "electronics" and "battery" not in c.key and "tape" not in c.key:
        if shape == "generator":
            out = [("electric_motor", 1), ("mechanical_parts", 2), ("scrap_metal", 3), ("copper_wire", 2)]
        elif shape in ("circuit_board", "component", "lightbulb", "fuse"):
            out = [("copper_wire", 1)]
        else:
            out = [("copper_wire", 1)] + ([("circuit_board", 1)] if not c.has("film") and shape in ("radio", "walkie_talkie", "phone", "tv", "laptop", "camera", "handheld_console", "calculator", "remote", "alarm_clock", "timer") else [])
            if w >= 1.0:
                out.append(("scrap_metal", min(4, max(1, round(w / 3)))))
    elif fam == "camping" and shape not in ("tent", "tent_bag", "sleeping_bag"):
        return needs
    elif fam == "accessory" and not (mat == "fabric" or c.has(*FABRIC_WORDS)):
        return needs
    elif fam in ("clothing", "armor", "accessory", "bag", "camping") or mat in ("fabric", "leather"):
        if c.has(*JEWELLERY) or shape in ("ring", "necklace", "earrings", "bracelet", "watch", "glasses", "goggles"):
            return needs
        metal = c.has("metal", "scrap", "steel", "iron", "chainmail", "plate", "plates") or shape in ("armor_vest",) and c.has("military", "police", "swat", "bulletproof")
        if fam == "armor" and metal:
            out = [("scrap_metal", min(4, max(1, round(w / 1.5))))]
        elif fam == "armor" and c.has("bone", "wood", "wooden", "tire", "rubber", "plastic"):
            out = []
        elif mat == "leather" or c.has("leather", "hide", "fur"):
            out = [("leather_strips", min(4, max(1, round(w / 0.4))))]
        elif mat == "fabric" or fam in ("clothing", "camping", "bag") or c.has(*FABRIC_WORDS):
            if c.has("strap", "bandolier", "holster", "sling"):
                out = [("cloth", 1)]
            elif c.has("halloween", "basket", "grocery", "plasticbag", "paper", "plastic", "garbage", "trash") or (shape == "face_mask" and c.has("hockey", "mask")):
                out = []
            elif shape in ("case", "toolbox", "briefcase", "suitcase", "ammo_box", "first_aid_kit"):
                out = [("scrap_metal", 1)] if c.has(*METAL_WORDS) or shape in ("toolbox", "ammo_box") else []
            elif shape in ("shoes", "boots", "sandals", "helmet", "glasses", "goggles", "belt"):
                out = []
            else:
                out = [("cloth", min(4, max(1, round(w / 0.3))))]
    elif fam in ("household", "salvage", "cookware", "light_fire", "vehicle_part"):
        if fam == "vehicle_part":
            if shape == "car_seat":
                out = [("cloth", 2), ("scrap_metal", 1)]
            elif shape in ("tire", "windshield", "battery_block"):
                out = []
            else:
                out = [("scrap_metal", min(4, max(1, round(w / 3))))] + ([("mechanical_parts", 1)] if shape in ("brake_disc", "tire_pump", "car_jack") else [])
        elif c.has(*FABRIC_WORDS) or shape in ("towel", "pillow", "teddy", "cloth", "oven_mitt"):
            out = [("cloth", 1)]
        elif shape in ("lantern", "flashlight", "headlamp") and c.has("hurricane", "oil", "propane", "kerosene"):
            out = [("scrap_metal", 1)]
        elif shape in ("lantern", "flashlight", "headlamp", "camera", "alarm_clock", "calculator", "bullhorn"):
            out = [("copper_wire", 1), ("scrap_metal", 1)]
        elif c.has("carved", "wood", "wooden", "clay", "concrete", "cement", "plastic", "ceramic", "glass"):
            out = [("planks", 1)] if c.has("wood", "wooden") and w >= 0.5 else []
        elif (c.has(*METAL_WORDS) or mat == "metal" or shape in ("pot", "pan", "kettle", "bucket", "tin", "trophy", "bell", "padlock", "fuel_can")) and w >= 0.2:
            out = [("scrap_metal", min(3, max(1, round(w / 1.5))))]
        elif (c.has(*WOOD_WORDS) or mat == "wood") and w >= 0.5:
            out = [("planks", 1)]
    if not out:
        return needs
    it["salvage"] = [f"{i}:{q}" for i, q in out]
    if set(needs) <= {"material"}:
        return ["salvage"]
    return needs


# ----------------------------------------------------------------------------------------------- the workshop's odds and ends

def _as_tool(it, actions, dmg=3, cooldown=0.6, durability=200, handling="one_hand"):
    """Makes a plain item a hand tool that does <actions> (proven by crafting or sharpening with it)."""
    it["category"] = "Tool"
    it["handling"] = handling
    it["maxDurability"] = int(vary(it["id"], durability, 0.2, "dur"))
    it["tags"] = sorted((set(it.get("tags") or []) - {"utensil"}) | {"tool"})
    it["tool"] = tool_stats("Weapon", dmg, cooldown, "Bash", 1.4, actions=actions)


# Items whose words alone made them dead ends, wrong or mis-sized, by key: AFTERFALL's own names, weights and uses.
# "needs" replaces the template's needs; "salvage" is what breaking the item down gives.
PASTE = "bucket_wallpaper_paste|bucket_carved_wallpaper_paste"


def FA(act, strength=0, cleans=False, fits=""):
    """A first-aid supply (FirstAidStats): what it does to a wound, how much infection it clears, whether it cleans as it dresses."""
    fa = {"act": act, "strength": strength, "cleans": cleans, "fits": fits}
    return {k: v for k, v in fa.items() if v not in (0, "", False, None)}


def VF(slot, factor=None, body=0, tyres=0, tools=("lift", "wrench"), fits="", mends=False):
    """A vehicle part's fit (VehicleFitStats): the slot, the stat factor it brings, the body and tyre condition it restores, the tools."""
    fit = {"slot": slot, "factor": factor, "body": body, "tyres": tyres, "tools": list(tools), "fits": fits, "mends": mends}
    return {k: v for k, v in fit.items() if v not in (None, 0, "", False, [])}

ODDS = {
    # hardware and stock that the workshop pack (recipes.py) now uses
    "nuts_bolts": {"name": "Nuts and Bolts", "weight": 0.02, "stack": 100,
                   "desc": "Nuts and Bolts. Turned home with a wrench, six of them and two small sheets make a set of mechanical parts."},
    "paperclip": {"weight": 0.002, "stack": 100, "desc": "Paper Clip. Bent with pliers it makes a fishing hook, or the pin through a cork float."},
    "latch": {"weight": 0.12, "desc": "Latch. Keeps a lid shut: a wooden toolbox needs one, and two hinges."},
    "hinge": {"desc": "Hinge. A wooden toolbox's lid swings on two of them."},
    "buckle": {"weight": 0.04, "art_shape": "buckle", "art_colors": ["#B8BCC2", "#6E7378"], "desc": "Buckle. With two leather strips, a belt."},
    "iron_band_small": {"desc": "Small Iron Band. Two of them hoop three planks into a large wooden bucket."},
    "ceramic_ingot_cast": {"desc": "Ceramic Ingot Cast. Molten iron from a crucible is poured into it; it comes out whole and is used again."},
    "welding_rods": {"desc": "Welding Rods. At a powered workshop, a rod welds three pieces of scrap into a sheet of metal."},
    "copper_sheet": {"desc": "Copper Sheet. Cut into small sheets, and those into wire."},
    "small_sheet": {"name": "Small Copper Sheet", "color": "#B87333", "art_colors": ["#B87333"],
                    "desc": "Small Copper Sheet. Snipped into strips and drawn, it makes copper wire."},
    "silver_sheet": {"category": "Processed", "sub": "metal", "weight": 0.4, "art_shape": "sheet_metal", "art_colors": ["#C8CCD2"],
                     "desc": "Silver Sheet. Thin enough to snip and bend into jewelry."},
    "gold_sheet": {"desc": "Gold Sheet. Thin enough to bend into a ring and set a stone in it."},
    "tire_piece": {"weight": 0.6, "desc": "Tire Piece. Rubber cut from an old tire: two make the soles of a pair of sandals."},
    "epoxy": {"desc": "Epoxy. A strong two-part glue: it mends a broken fishing rod."},
    "cork": {"art_shape": "cork", "art_colors": ["#C49A6C", "#7A3A3A"], "desc": "Cork. It floats: with a paper clip through it, a fishing float."},
    "scotchtape": {"art_shape": "tape_roll", "art_colors": ["#D8E4E8", "#8A9AA0"],
                   "desc": "Clear Tape. Light tape: it holds the bowl of a plastic spoon over a hook as a lure."},
    "industrial_dye": {"desc": "Industrial Dye. A strong powder dye: tied up and soaked in it, a white T-shirt comes out tie-dyed."},
    "drawer": {"weight": 2.4, "stack": 1, "art_shape": "drawer", "art_colors": ["#9C7048", "#C9A26B", "#8A8F96"], "desc": "Drawer. Pried apart at a workbench it gives planks and nails back."},
    # broken down
    "doorknob": {"weight": 0.35, "art_shape": "doorknob", "art_colors": ["#C9A227", "#8A6E2A"], "desc": "Doorknob. Solid brass: broken down, scrap metal.", "salvage": [("scrap_metal", 1)], "needs": ["salvage"]},
    "blower_fan": {"weight": 2.2, "stack": 1, "art_shape": "blower_fan", "art_colors": ["#5E6166", "#2B2B2B", "#8A8F96"], "desc": "Blower Fan. A squirrel-cage blower from a furnace or a car heater: broken down, its small motor is worth keeping.",
                   "salvage": [("electric_motor", 1), ("scrap_metal", 1)], "needs": ["salvage"]},
    "oxygen_tank": {"weight": 3.5, "art_colors": ["#3E7B3A", "#B8BCC2"], "desc": "Oxygen Tank. An empty medical oxygen cylinder: broken down, scrap metal.",
                    "salvage": [("scrap_metal", 2)], "needs": ["salvage"]},
    "fishing_trash": {"art_shape": "fishing_trash", "art_colors": ["#7A5634", "#9A9A9A", "#3E7B3A"], "desc": "Junk from the Water. A rusted can wound in old line, brought in on a cast: broken down, a little scrap.",
                      "salvage": [("scrap_metal", 1)], "needs": ["salvage"]},
    "clitter": {"name": "Odds and Ends", "weight": 0.15, "stack": 10, "art_shape": "odds_and_ends", "art_colors": ["#B03A2E", "#E8E6E0", "#C9A227"],
                "desc": "Odds and Ends. A fistful of clutter from the back of a drawer: sorted, a few paper clips and a rubber band.",
                "salvage": [("paperclip", 2), ("rubber_band", 1)], "needs": ["salvage"]},
    # their own use
    "bbq_starter_fluid": {"burn": 90, "needs": ["fuel"], "desc": "Barbecue Starter Fluid. Squirted into a fire it burns hot for a minute or so."},
    "grill_brush": {"tool": ("scrape",), "stack": 1, "art_shape": "grill_brush", "art_colors": ["#9C7048", "#B8BCC2"],
                    "desc": "Grill Brush. A stiff wire brush: it scrubs a grill clean, and the last of the flesh off a scraped hide."},
    "stone_wheel_small": {"tool": ("sharpen",), "weight": 1.9, "stack": 1,
                          "desc": "Small Stone Wheel. A sandstone grinding wheel: run against a dull blade, it grinds an edge back."},
    "pierced_wood": {"name": "Fire Board", "category": "Tool", "weight": 0.3, "stack": 1, "fire": (12, 0.3),
                     "loot": [("general", 0.2), ("barn", 0.3)], "needs": ["fire_start"],
                     "desc": "Fire Board. A board with a notch and a socket worn into it: a stick spun in the socket smolders an ember. "
                             "Slow and unsure, but it needs nothing from before, and wears through after a dozen fires."},
    "clay_jar_glazed": {"category": "Tool", "sub": "fluid_container", "stack": 1, "fluid": 2000, "needs": ["fluid"], "tags": ["vessel"],
                        "desc": "Glazed Clay Jar. Glazed inside, it holds two liters of water without seeping."},
    "dog_chew": {"comfort": "curios", "desc": "Dog Chew. A rawhide bone, chewed: somebody's dog."},
    "fishing_hook_box": {"needs": ["material"], "desc": "Box of Fishing Hooks. Opened, twenty hooks."},
    "compass_directional": {"name": "Compass", "tags": ["compass"], "needs": ["navigation"],
                            "desc": "Compass. Carried, it gives your heading in degrees under the minimap."},
    # waiting honestly for the system their real use needs
    "smoking_pipe": {"family": "household", "category": "Salvaged", "sub": "tobacco", "weight": 0.06, "stack": 1, "art_shape": "smoking_pipe",
                     "art_colors": ["#B0623A", "#5A3A24"], "loot": [("counter", 0.3), ("study", 0.3)], "needs": ["smoking"],
                     "desc": "Smoking Pipe. A clay tobacco pipe."},
    "smoking_pipe_unfired": {"name": "Unfired Clay Pipe", "weight": 0.08, "stack": 1, "art_shape": "smoking_pipe", "art_colors": ["#C99A72", "#8E6A44"],
                             "desc": "Unfired Clay Pipe. Shaped clay: fired in a furnace, a tobacco pipe."},
    "gun_powder": {"name": "Gunpowder", "needs": ["explosive"], "desc": "Gunpowder. Black powder for reloading and blasting."},
    "scissors_blunt_medical": {"name": "Blunt Medical Scissors", "tool": ["cut_dressing"],
                               "desc": "Blunt Medical Scissors. Round-tipped, for cutting dressings and clothing away from a wound."},
    "padlock": {"padlock": {"kind": "keyed"}, "needs": ["locks"],
                "desc": "Padlock. Goes on a crate, a locker or a door without a lock of its own; its key comes with it."},
    "key_padlock": {"padlock": {"kind": "keyed", "hardened": True}, "needs": ["locks"],
                    "desc": "Key Padlock. A hardened shackle: bolt cutters wear twice as much on it. Its key comes with it."},
    "combination_padlock": {"padlock": {"kind": "combination"}, "needs": ["locks"],
                            "desc": "Combination Padlock. No key: whoever knows its three numbers opens it, and your people will."},
    "key_blank": {"key": {"blank": True}, "needs": ["locks"],
                  "desc": "Key Blank. Cut with a file into a copy of a key you hold."},
    "car_key": {"key": {}, "needs": ["locks"], "loot": [],
                "desc": "Car Key. Comes with a car, in its glovebox; its label names the car."},
    "credit_card": {"needs": ["locks"], "art_shape": "card", "latch": {"chance": 0.35}, "durability": 8, "stack": 1,
                    "desc": "Credit Card. Worthless now, but stiff and thin enough to slip a door's spring latch, now and then."},
    "credit_card_stolen": {"name": "Stolen Credit Card", "needs": ["locks"], "art_shape": "card",
                           "desc": "Stolen Credit Card. Someone else's name on it; stiff and thin enough to slip a spring latch.", "latch": {"chance": 0.35}, "durability": 8, "stack": 1},
    "tv": {"name": "Television", "comfort": "screens",
           "desc": "Television. No station broadcasts any more, but it still plays films and games."},
    "tv_antique": {"name": "Old Television", "comfort": "screens",
                   "desc": "Old Television. A wooden cabinet set that still shows a film."},
    "tv_screen_wide": {"name": "Widescreen Television", "comfort": "screens",
                       "desc": "Widescreen Television. A picture as wide as a wall."},
    "video_game": {"name": "Handheld Console", "comfort": "screens",
                   "desc": "Handheld Console. A screen of games to pass round, charged from the settlement's power."},
    "vhs_home": {"name": "Home Video Tape", "comfort": "films",
                 "desc": "Home Video Tape. Somebody's birthdays and holidays."},
    "vhs_retail": {"name": "Film on Video Tape", "comfort": "films",
                   "desc": "Film on Video Tape. A store-bought movie."},
    "disc_retail": {"name": "Film on Disc", "comfort": "films",
                    "desc": "Film on Disc. A store-bought movie."},
    "cd_player": {"name": "CD Player", "comfort": "music",
                  "desc": "CD Player. A player and a stack of discs."},
    "speaker": {"comfort": "music", "desc": "Speaker. Music the whole settlement hears."},
    "headphones": {"comfort": "headphones", "desc": "Headphones. A quiet hour of music for one."},
    "earbuds": {"comfort": "headphones", "desc": "Earbuds. A quiet hour of music for one."},
    "hair_dryer": {"comfort": "grooming", "desc": "Hair Dryer. A small luxury."},
    "hair_iron": {"comfort": "grooming", "desc": "Hair Iron. A small luxury."},
    "pager": {"needs": [], "desc": "Pager. No network sends a page now: its use is the board and wire inside."},
    "cordless_phone": {"needs": [], "desc": "Cordless Phone. The line is dead: its use is the board and wire inside."},
    "remote": {"needs": [], "desc": "Remote. Nothing left to change the channel on: its use is the board inside."},
    "remote_crafted": {"name": "Radio Trigger", "needs": ["device"], "weight": 0.2,
                       "desc": "Radio Trigger. A hand-held transmitter: sets off the remote devices you have set down within 60 m."},
    "microphone": {"needs": [], "desc": "Microphone. Nobody to speak to through it: its use is the wire inside."},
    "power_bar": {"name": "Power Strip", "needs": [], "desc": "Power Strip. A length of good copper wire, once stripped."},
    "electronics_scrap": {"needs": [], "desc": "Electronics Scrap. Boards and wire to break down for parts."},
    "home_alarm": {"needs": [], "desc": "Home Alarm. No company answers it now: its use is the board and wire inside."},
    "guitar_acoustic": {"name": "Acoustic Guitar", "comfort": "instruments", "desc": "Acoustic Guitar. Six strings for the evenings by the fire."},
    "banjo": {"comfort": "instruments", "art_colors": ["#7A4A28", "#EDE6D6", "#C8CDD2"], "desc": "Banjo. A drum with a neck and five bright strings."},
    "violin": {"comfort": "instruments", "weight": 0.5, "art_colors": ["#8A3E1A", "#1E1612", "#D8D4CC"], "desc": "Violin. Hard to play well, lovely when someone can."},
    "flute": {"comfort": "instruments", "weight": 0.4, "desc": "Flute. A simple pipe with finger holes."},
    "harmonica": {"comfort": "instruments", "desc": "Harmonica. Fits in a pocket; anyone can get a tune out of it."},
    "saxophone": {"comfort": "instruments", "weight": 2.6, "art_colors": ["#C9A227", "#1E1A18", "#F2ECDD"], "desc": "Saxophone. Loud and warm."},
    "trumpet": {"comfort": "instruments", "weight": 1.1, "art_colors": ["#C9A227", "#D8D4CC", "#F2ECDD"], "desc": "Trumpet. Brass that carries across a camp."},
    "guitar_electric": {"name": "Electric Guitar", "comfort": "band", "desc": "Electric Guitar. Needs an amplifier and the power to run it."},
    "guitar_electric_bass": {"name": "Electric Bass Guitar", "comfort": "band", "desc": "Electric Bass Guitar. Needs an amplifier and the power to run it."},
    "keytar": {"comfort": "band", "desc": "Keytar. A keyboard worn like a guitar; it needs power."},
    "guitar_pick": {"comfort": "instrument_kit", "weight": 0.01, "art_colors": ["#B03A2E", "#9A3328"], "desc": "Guitar Pick. For strumming a guitar or a banjo."},
    "drumstick": {"name": "Drum Stick", "comfort": "instrument_kit", "weight": 0.05, "art_colors": ["#D9B98A", "#E3C89A"], "desc": "Drum Stick. Keeps the beat on anything."},
    "tuning_fork": {"comfort": "instrument_kit", "weight": 0.06, "art_colors": ["#C8CDD2", "#AEB4BA"], "desc": "Tuning Fork. Keeps the settlement's instruments in tune."},
    "tobacco": {"name": "Tobacco Leaves", "comfort": "tobacco", "desc": "Tobacco Leaves. Picked from the field: cut and cure them into loose tobacco."},
    "tobacco_loose": {"name": "Loose Tobacco", "comfort": "tobacco", "weight": 0.05, "desc": "Loose Tobacco. A pouch of cut leaf for rolling or a pipe."},
    "tobacco_chewing": {"name": "Chewing Tobacco", "comfort": "tobacco", "weight": 0.05, "desc": "Chewing Tobacco. A tin of it."},
    "cigarette_rolled": {"name": "Rolled Cigarette", "comfort": "tobacco", "desc": "Rolled Cigarette. Rolled by hand from loose tobacco."},
    "cigarette_pack": {"comfort": "tobacco", "weight": 0.03, "desc": "Pack of Cigarettes. Twenty in a pack."},
    "cigarette_carton": {"comfort": "tobacco", "weight": 0.3, "stack": 5, "desc": "Carton of Cigarettes. Ten packs."},
    "can_pipe": {"name": "Tin-Can Pipe", "comfort": "pipes", "desc": "Tin-Can Pipe. A pipe bent from a can."},
    "can_pipe_tobacco": {"name": "Tin of Pipe Tobacco", "comfort": "tobacco", "desc": "Tin of Pipe Tobacco. Sweet-smelling leaf for a pipe."},
    "smoking_pipe_tobacco": {"name": "Pipe Tobacco", "comfort": "tobacco", "desc": "Pipe Tobacco. A pouch of leaf for a pipe."},
    "cigarette_rolling_papers": {"name": "Rolling Papers", "needs": ["material"], "weight": 0.01,
                                 "desc": "Rolling Papers. With loose tobacco they roll cigarettes."},
    "water_purification_tablets": {"purifier": {"uses": 10, "ml": 1000}, "needs": ["purify"], "weight": 0.05,
                                   "desc": "Water Purification Tablets. One makes a liter of lake water safe to drink, without a fire."},
    "bullhorn": {"whistle": {"radius": 60, "voice": True}, "needs": ["whistle"], "weight": 0.9, "art_colors": ["#E8E6E0", "#2A2A2E", "#3A3A3E"],
                 "desc": "Bullhorn. A voice the infected hear 60 m away: call them off, then get away."},
    "whistle": {"whistle": {"radius": 45}, "needs": ["whistle"], "weight": 0.03,
                "desc": "Whistle. A shrill blast the infected hear from far off: blow it to draw them away, then go."},
    "whistle_bone": {"name": "Bone Whistle", "whistle": {"radius": 30}, "needs": ["whistle"], "weight": 0.03,
                     "desc": "Bone Whistle. A carved whistle; its blast carries less far than a metal one's."},
    "radio": {"radio": {"kind": "broadcast", "hours": 48, "refill": "battery_box"}, "needs": ["radio"], "stack": 1,
              "desc": "Radio. A battery set that still picks up the emergency broadcast: switched on, it reads the weather a day ahead."},
    "radio_make_shift": {"name": "Makeshift Radio", "radio": {"kind": "broadcast", "hours": 24, "refill": "battery_box"}, "needs": ["radio"], "stack": 1,
                         "desc": "Makeshift Radio. Wired together from scrap: it picks up the emergency broadcast, and eats its batteries."},
    "man_pack_radio": {"name": "Field Radio Pack", "radio": {"kind": "ham", "range": 2000, "hours": 30, "refill": "battery_box"}, "needs": ["radio"],
                       "weight": 5.0, "stack": 1,
                       "desc": "Field Radio Pack. A set on a carrying frame: it hears the broadcast and calls out to survivors within two kilometers."},
    "ham_radio": {"radio": {"kind": "ham", "range": 4000, "power": "car_battery"}, "needs": ["radio"], "weight": 8.0, "stack": 1,
                  "desc": "Ham Radio. A base set run off a car battery carried with it: it hears the broadcast and calls out to survivors within four kilometers."},
    "ham_radio_make_shift": {"name": "Makeshift Ham Radio", "radio": {"kind": "ham", "range": 2500, "power": "car_battery"}, "needs": ["radio"],
                             "weight": 6.0, "stack": 1,
                             "desc": "Makeshift Ham Radio. Salvaged boards on a car battery: it calls out to survivors within two and a half kilometers."},
    "walkie_talkie": {"name": "Walkie-Talkie", "radio": {"kind": "walkie", "range": 1000, "hours": 20, "refill": "battery_box"}, "needs": ["radio"], "stack": 1,
                      "desc": "Walkie-Talkie. Leave another in the settlement's storage and your people call you, within a kilometer, when the infected are on them."},
    "walkie_talkie_make_shift": {"name": "Makeshift Walkie-Talkie", "radio": {"kind": "walkie", "range": 500, "hours": 10, "refill": "battery_box"},
                                 "needs": ["radio"], "stack": 1,
                                 "desc": "Makeshift Walkie-Talkie. Half a kilometer of crackle: with another in the settlement's storage, your people can call you."},
    "car_battery": {"needs": ["power"], "stack": 1,
                    "desc": "Car Battery. Swapped into a car under the hood it starts it again, and its old one comes out; carried, it runs a ham radio."},
    "generator": {"name": "Portable Generator", "needs": ["deploy"], "deploys": "portable_generator", "stack": 1,
                  "desc": "Portable Generator. Set up from the backpack, it burns fuel cans or charcoal for up to 1200 W; hold X to pack it up again."},
    # wounds and first aid (batch 12): instruments are tools by action, supplies treat a wound (FirstAidStats)
    "tweezers": {"tool": ["extract"], "desc": "Tweezers. Fine points for picking glass out of a wound."},
    "tweezers_forged": {"name": "Forged Tweezers", "tool": ["extract"], "desc": "Forged Tweezers. Hammered from scrap: they still pick glass out of a wound."},
    "forceps_forged": {"name": "Forged Forceps", "tool": ["extract", "suture"],
                       "desc": "Forged Forceps. Locking jaws that pull glass out of a wound, or hold a suture needle to stitch with."},
    "suture_needle_holder": {"tool": ["suture"], "desc": "Suture Needle Holder. Grips a curved needle firmly enough to stitch a gash closed."},
    "scalpel": {"tool": ["lance"], "desc": "Scalpel. A fine blade for lancing an infected wound so it drains."},
    "stethoscope": {"tool": ["examine"], "desc": "Stethoscope. Listening to the chest and pulse tells how far an infection has gone before it shows."},
    "splint": {"first_aid": FA("splint"), "desc": "Splint. Holds a broken arm or leg straight so the bone can knit."},
    "tongue_depressor": {"first_aid": FA("splint", fits="hand"), "desc": "Tongue Depressor. A flat wooden stick: taped on, a splint for a broken hand or wrist."},
    "suture_needle": {"first_aid": FA("stitch"), "desc": "Suture Needle. Curved and threaded: held in a needle holder or forceps, it stitches a gash closed."},
    "suture_needle_box": {"desc": "Box of Suture Needles. Open it for the needles inside."},
    "tongue_depressor_box": {"desc": "Box of Tongue Depressors. Open it for the sticks inside."},
    "bandaid": {"first_aid": FA("dress", fits="small"), "needs": ["consumable", "first_aid"],
                "desc": "Adhesive Bandage. Covers a scratch or a small cut; far too small for a deep gash."},
    "adhesive_bandage_box": {"first_aid": FA("dress", fits="small"), "needs": ["consumable", "first_aid"],
                             "desc": "Box of Adhesive Bandages. Adhesive strips for scratches and small cuts."},
    "bandage_box": {"first_aid": FA("dress"), "needs": ["consumable", "first_aid"], "desc": "Box of Bandages. Open it for the rolls inside, or dress a wound from it."},
    "alcohol_bandage": {"first_aid": FA("dress", cleans=True), "needs": ["consumable", "first_aid"],
                        "desc": "Alcohol Bandage. A bandage soaked in alcohol: it cleans the wound as it dresses it."},
    "alcohol_ripped_sheets": {"first_aid": FA("dress", cleans=True), "needs": ["consumable", "first_aid"],
                              "desc": "Alcohol Ripped Sheets. Strips of sheet soaked in alcohol: a dressing that cleans as it goes on."},
    "disinfectant": {"first_aid": FA("disinfect", strength=20), "needs": ["consumable", "first_aid"],
                     "desc": "Disinfectant. Cleans an open wound so it does not go bad; dress it after."},
    "alcohol_wipes": {"first_aid": FA("disinfect", strength=10), "needs": ["consumable", "first_aid"], "desc": "Alcohol Wipes. Clean a small wound before it is dressed."},
    "alcoholed_balls_cotton": {"first_aid": FA("disinfect", strength=10), "needs": ["consumable", "first_aid"],
                               "desc": "Cotton Alcohol-Soaked Balls. Dab a wound clean before it is dressed."},
    "antibiotics": {"first_aid": FA("antibiotic", strength=60), "needs": ["consumable", "first_aid"],
                    "desc": "Antibiotics. Fight an infected wound from the inside: most of the infection goes in one course."},
    "antibiotics_box": {"first_aid": FA("antibiotic", strength=60), "needs": ["consumable", "first_aid"],
                        "desc": "Box of Antibiotics. Open it for the strips inside, or take a course from it."},
    "comfrey_cataplasm": {"first_aid": FA("antibiotic", strength=25), "needs": ["consumable", "first_aid"],
                          "desc": "Comfrey Cataplasm. Crushed comfrey laid on a wound: it draws out some of an infection."},
    "plantain_cataplasm": {"first_aid": FA("antibiotic", strength=25), "needs": ["consumable", "first_aid"],
                           "desc": "Plantain Cataplasm. Crushed plantain leaves laid on a wound: they ease an infection."},
    "wild_garlic_cataplasm": {"first_aid": FA("antibiotic", strength=25), "needs": ["consumable", "first_aid"],
                              "desc": "Wild Garlic Cataplasm. Crushed wild garlic laid on a wound: it fights an infection a little."},
    # masonry and earthworks (batch 9): what they weigh, and what they build
    "sandbag": {"weight": 6.0, "stack": 5, "handling": "carried", "art_shape": "sack", "art_colors": ["#B5A57E", "#B5A57E"], "art_p": {"w": 0.5, "h": 0.32, "d": 0.24},
                "desc": "Sandbag. A sack of earth tied shut: stacked in courses, a wall that stops the infected and soaks up blows."},
    "dirtbag": {"name": "Bag of Earth", "weight": 5.0, "stack": 5, "handling": "carried", "art_shape": "sack", "art_colors": ["#3E3A36", "#5A4632"],
                "art_p": {"w": 0.4, "h": 0.5, "d": 0.2},
                "desc": "Bag of Earth. Dug soil in a garbage bag: it fills a sandbag, or a clay pot for planting."},
    "claybag": {"name": "Bag of Clay", "weight": 5.0, "stack": 5, "handling": "carried", "art_shape": "sack", "art_colors": ["#3E3A36", "#9A6A48"],
                "art_p": {"w": 0.4, "h": 0.5, "d": 0.2}, "desc": "Bag of Clay. Wet clay dug from a bank, for the potter."},
    "gravelbag": {"name": "Bag of Gravel", "weight": 5.5, "stack": 5, "handling": "carried", "art_shape": "sack", "art_colors": ["#3E3A36", "#8C8A84"],
                  "art_p": {"w": 0.4, "h": 0.5, "d": 0.2}, "desc": "Bag of Gravel. Small stones in a garbage bag, for concrete."},
    "grass_bag": {"name": "Bag of Grass Cuttings", "art_shape": "sack", "art_colors": ["#3E3A36", "#6E8A3E"], "art_p": {"w": 0.4, "h": 0.5, "d": 0.2},
                  "needs": ["farming"], "garden": {"effect": "mulch", "uses": 1, "empty": "garbagebag"},
                  "desc": "Bag of Grass Cuttings. Cut grass in a garbage bag: spread over a plot as mulch, it keeps the soil moist twice as long "
                          "until the harvest, and the bag is kept."},
    "stone_wheel": {"name": "Millstone", "weight": 12.0, "stack": 2, "handling": "carried",
                    "desc": "Millstone. A dressed stone disc with a hole through it: a pair of them on a frame is a quern that grinds grain to flour."},
    # Wall finishes (WallFinishRules): one roll, tin or bucket does the inside of one wall.
    "wallpaper": {"name": "Floral Wallpaper", "needs": ["finish"], "wall_finish": {"finish": "wallpaper", "tool": "paint", "with": PASTE},
                  "desc": "Floral Wallpaper. A roll printed with small flowers: with a bucket of paste and a brush, it papers the inside of one wall."},
    "wallpaper_stripe": {"name": "Striped Wallpaper", "needs": ["finish"], "wall_finish": {"finish": "wallpaper_stripe", "tool": "paint", "with": PASTE},
                         "desc": "Striped Wallpaper. A roll in broad stripes: with a bucket of paste and a brush, it papers the inside of one wall."},
    "wallpaper_chevron": {"name": "Chevron Wallpaper", "needs": ["finish"], "wall_finish": {"finish": "wallpaper_chevron", "tool": "paint", "with": PASTE},
                          "desc": "Chevron Wallpaper. A roll in zigzag bands: with a bucket of paste and a brush, it papers the inside of one wall."},
    "wallpaper_diamond": {"needs": ["finish"], "wall_finish": {"finish": "wallpaper_diamond", "tool": "paint", "with": PASTE},
                          "desc": "Diamond Wallpaper. A roll printed with a lattice of diamonds: with a bucket of paste and a brush, it papers the inside of one wall."},
    "paint": {"wall_finish": {"finish": "paint", "tool": "paint"}, "art_colors": ["#8FA287", "#B8BCC2"],
              "desc": "Paint. A can of sage-green latex paint: with a brush, it paints the inside of one wall."},
    "paint_light": {"wall_finish": {"finish": "paint_light", "tool": "paint"}, "art_colors": ["#E8DFC8", "#B8BCC2"],
                    "desc": "Light Paint. A can of cream latex paint: with a brush, it paints the inside of one wall."},
    "spray_paint": {"wall_finish": {"finish": "spray_paint", "tool": ""}, "art_colors": ["#6F7C88", "#B8BCC2"],
                    "desc": "Spray Paint. A can of slate-gray paint that needs no brush: it sprays the inside of one wall."},
    "bucket_plaster": {"name": "Bucket of Plaster", "needs": ["fluid", "finish"],
                       "wall_finish": {"finish": "plaster", "tool": "plaster", "leaves": "bucket", "mends": True},
                       "desc": "Bucket of Plaster. Wet plaster: with a trowel, it plasters the inside of one wall and fills its cracks; the bucket is left."},
    "bucket_carved_plaster": {"name": "Carved Bucket of Plaster", "needs": ["fluid", "finish"],
                              "wall_finish": {"finish": "plaster", "tool": "plaster", "leaves": "bucket_carved", "mends": True},
                              "desc": "Carved Bucket of Plaster. Wet plaster in a carved wooden bucket: with a trowel, it plasters the inside of one wall and fills its cracks; the bucket is left."},
    "bucket_wallpaper_paste": {"name": "Bucket of Wallpaper Paste", "wall_finish": {"finish": "", "leaves": "bucket"},
                               "desc": "Bucket of Wallpaper Paste. Enough paste to hang one wall of wallpaper; the bucket is left."},
    "bucket_carved_wallpaper_paste": {"name": "Carved Bucket of Wallpaper Paste", "wall_finish": {"finish": "", "leaves": "bucket_carved"},
                                      "desc": "Carved Bucket of Wallpaper Paste. Enough paste to hang one wall of wallpaper; the carved bucket is left."},
    "barricade_cube_folded": {"name": "Folding Barricade", "category": "Construction", "weight": 7.0, "stack": 1, "handling": "carried",
                              "art_shape": "folding_barricade", "art_colors": ["#A7835B", "#C9A227", "#5A5F66"], "deploys": "unfolded_barricade",
                              "needs": ["deploy"], "loot": [("workshop", 0.15), ("barn", 0.15)],
                              "desc": "Folding Barricade. Two hinged frames of planks that fold flat: set up from the backpack, a barrier "
                                      "across a gap that holds the infected back; Hold X folds it up again."},
    # Vehicle parts (VehicleFitRules): fitted from outside with the tools each names; what each does to the vehicle.
    "old_tire": {"name": "Worn Wheel", "weight": 14.0, "vehicle_fit": VF("tyre", tyres=20),
                 "desc": "Worn Wheel. A tire with little tread left, on its rim: with a jack and a wrench it replaces the worst wheel (tires +20)."},
    "normal_tire": {"name": "Wheel", "weight": 15.0, "vehicle_fit": VF("tyre", tyres=25),
                    "desc": "Wheel. A sound tire on its rim: with a jack and a wrench it replaces the worst wheel (tires +25)."},
    "modern_tire": {"name": "Performance Wheel", "weight": 16.0, "vehicle_fit": VF("tyre", tyres=30),
                    "desc": "Performance Wheel. A deep-treaded radial on an alloy rim: with a jack and a wrench it replaces the worst wheel (tires +30)."},
    "old_brake": {"name": "Worn Brakes", "weight": 4.0, "vehicle_fit": VF("brakes", 0.85),
                  "desc": "Worn Brakes. Drums and shoes from an old car: fitted, it stops at 85% of its proper bite."},
    "normal_brake": {"name": "Brakes", "weight": 4.5, "vehicle_fit": VF("brakes", 1.0),
                     "desc": "Brakes. A disc, a caliper and pads: fitted with a jack and a wrench, the vehicle stops as it should."},
    "modern_brake": {"name": "Vented Brakes", "weight": 5.0, "vehicle_fit": VF("brakes", 1.2),
                     "desc": "Vented Brakes. Drilled discs and four-pot calipers: fitted, the vehicle stops a fifth harder."},
    "normal_suspension": {"name": "Shock Absorbers", "weight": 6.0, "vehicle_fit": VF("suspension", 0.85),
                          "desc": "Shock Absorbers. A set of springs and dampers: fitted, the vehicle takes 15% less damage in a crash."},
    "modern_suspension": {"name": "Heavy-Duty Suspension", "weight": 6.5, "vehicle_fit": VF("suspension", 0.7),
                          "desc": "Heavy-Duty Suspension. Gas struts and stiff springs: fitted, the vehicle takes 30% less damage in a crash."},
    "old_car_muffler": {"name": "Rusted Muffler", "weight": 8.0, "vehicle_fit": VF("muffler", 1.15),
                        "desc": "Rusted Muffler. Holed and blowing: fitted, the engine is heard 15% farther away."},
    "normal_car_muffler": {"name": "Muffler", "weight": 7.0, "vehicle_fit": VF("muffler", 0.85),
                           "desc": "Muffler. A box that swallows the sound of the exhaust: fitted, the engine is heard 15% less far."},
    "modern_car_muffler": {"name": "Quiet Muffler", "weight": 6.5, "vehicle_fit": VF("muffler", 0.7),
                           "desc": "Quiet Muffler. A packed one with two chambers: fitted, the engine is heard 30% less far."},
    "small_gas_tank": {"name": "Small Fuel Tank", "weight": 9.0, "vehicle_fit": VF("tank", 0.75),
                       "desc": "Small Fuel Tank. Fitted in place of the old one, the vehicle holds three quarters of its fuel."},
    "normal_gas_tank": {"name": "Fuel Tank", "weight": 12.0, "vehicle_fit": VF("tank", 1.0),
                        "desc": "Fuel Tank. A sound tank and its straps: fitted, the vehicle holds its proper load of fuel."},
    "big_gas_tank": {"name": "Long-Range Fuel Tank", "weight": 16.0, "vehicle_fit": VF("tank", 1.4),
                     "desc": "Long-Range Fuel Tank. A deep tank that fills the spare-wheel well: fitted, the vehicle holds 40% more fuel."},
    "small_trunk": {"name": "Shallow Cargo Tub", "weight": 9.0, "vehicle_fit": VF("trunk", 0.8, body=4, tools=("wrench",), fits="cargo"),
                    "desc": "Shallow Cargo Tub. A pressed-steel floor for a trunk or bed: fitted, it carries 80% of the usual load."},
    "normal_trunk": {"name": "Cargo Tub", "weight": 11.0, "vehicle_fit": VF("trunk", 1.0, body=4, tools=("wrench",), fits="cargo"),
                     "desc": "Cargo Tub. A sound floor for a trunk or bed: fitted, it carries its proper load."},
    "big_trunk": {"name": "Deep Cargo Tub", "weight": 13.0, "vehicle_fit": VF("trunk", 1.3, body=4, tools=("wrench",), fits="cargo"),
                  "desc": "Deep Cargo Tub. A deep, ribbed floor for a trunk or bed: fitted, it carries 30% more."},
    "trailer_trunk": {"name": "Cargo Box", "weight": 15.0, "vehicle_fit": VF("trunk", 1.6, body=4, tools=("wrench",), fits="cargo"),
                      "desc": "Cargo Box. A boxed frame with raised sides, off a trailer: bolted into a trunk or bed, it carries 60% more."},
    "front_car_door": {"weight": 18.0, "vehicle_fit": VF("door", body=15, tools=("wrench",), fits="doors"),
                       "desc": "Front Car Door. A front door with its glass and hinges: bolted on in place of a battered one, the body +15."},
    "rear_car_door": {"weight": 17.0, "vehicle_fit": VF("door", body=15, tools=("wrench",), fits="rear_doors"),
                      "desc": "Rear Car Door. A rear door with its glass and hinges: on a four-door, bolted on in place of a battered one, the body +15."},
    "rear_car_door_double": {"name": "Rear Van Doors", "weight": 22.0, "vehicle_fit": VF("door", body=20, tools=("wrench",), fits="load_doors"),
                             "desc": "Rear Van Doors. A pair of rear doors on one frame: on a van or an ambulance, bolted on in place of battered ones, the body +20."},
    "trunk_door": {"name": "Trunk Lid", "weight": 12.0, "art_shape": "trunk_lid", "vehicle_fit": VF("lid", body=12, tools=("wrench",), fits="lid"),
                   "desc": "Trunk Lid. A lid or tailgate and its hinges: bolted on in place of a battered one, the body +12."},
    "engine_door": {"name": "Car Hood", "weight": 14.0, "art_shape": "trunk_lid", "vehicle_fit": VF("hood", body=12, tools=("wrench",), fits="hood"),
                    "desc": "Car Hood. A hood panel and its hinges: bolted on in place of a battered one, the body +12."},
    "front_window": {"name": "Front Door Glass", "weight": 3.5, "vehicle_fit": VF("window", body=3, tools=("screw",), fits="doors", mends=True),
                     "desc": "Front Door Glass. A side window for a front door: screwed into a door whose glass was smashed, it can be locked again."},
    "rear_window": {"name": "Rear Door Glass", "weight": 3.0, "vehicle_fit": VF("window", body=3, tools=("screw",), fits="rear_doors", mends=True),
                    "desc": "Rear Door Glass. A side window for a rear door: screwed into a door whose glass was smashed, it can be locked again."},
    "windshield": {"weight": 12.0, "vehicle_fit": VF("windshield", body=10, tools=("screw",), fits="doors"),
                   "desc": "Windshield. Laminated front glass and its seal: fitted in place of a cracked one, the body +10."},
    "rear_windshield": {"name": "Rear Window", "weight": 9.0, "vehicle_fit": VF("windshield", body=8, tools=("screw",), fits="doors"),
                        "desc": "Rear Window. The back glass and its seal: fitted in place of a cracked one, the body +8."},
    "normal_car_seat": {"name": "Car Seat", "weight": 14.0, "vehicle_fit": VF("seat", 1.0, body=5, tools=("wrench",), fits="rear_seats"),
                        "desc": "Car Seat. A sprung seat on its runners: bolted in, the rear seats are back where they were (body +5)."},
    "van_seats_trunk": {"name": "Fold-Flat Rear Seats", "weight": 20.0, "art_shape": "car_seat", "vehicle_fit": VF("seat", 1.25, tools=("wrench",), fits="rear_seats"),
                        "desc": "Fold-Flat Rear Seats. Seats that fold into a load floor: bolted into a car with a rear bench, it carries a quarter more."},
    "glove_box": {"name": "Glove Compartment", "weight": 2.5, "vehicle_fit": VF("glovebox", 1.5, tools=("screw",), fits="glovebox"),
                  "desc": "Glove Compartment. A deep molded box and its latch: screwed in behind the dash, the glovebox holds half as much again."},
    "lightbar": {"name": "Light Bar", "weight": 6.0, "vehicle_fit": VF("lightbar", tools=("screw",), fits="roof"),
                 "desc": "Light Bar. A bar of flashing lamps for a roof: fitted, switched on, its flashing draws the infected from far off, "
                             "a lure to lead them away. It drains the battery."},
    "hood_ornament": {"name": "Hood Ornament", "weight": 0.4, "art_shape": "hood_ornament", "art_colors": ["#D8DCE0", "#8A8F96"], "vehicle_fit": VF("ornament", tools=(), fits="hood"),
                      "desc": "Hood Ornament. A chromed figure for the front of a hood: fitted, it marks the vehicle as your settlement's."},
    "tire_pump": {"name": "Foot Pump", "weight": 2.5, "tool": ["inflate"], "needs": ["tool:inflate"],
                  "desc": "Foot Pump. Pumps up soft tires: worn tires below 60% come back up by 20, never past 60."},
    "car_battery_charger": {"name": "Car Battery Charger", "weight": 3.5, "needs": ["charge"],
                            "desc": "Car Battery Charger. Clipped to a vehicle's battery and plugged into a powered network within 8 m "
                                    "(a running generator or a charged battery bank), it charges the battery to full in an hour of game time."},
}


# The last stand-ins (batch 19): each gets its own model (ItemShapes.Leftovers, ItemShapes.Remains) or a fitting one
# already drawn, an honest weight and a line saying what it is. Merged into ODDS, keeping what an entry already says.
GENERIC = ["#E8E6E0", "#E8E6E0", "#C9A227"]
LEFTOVERS = {
    "extinguisher": {"name": "Fire Extinguisher", "weight": 3.5, "stack": 1, "durability": 60, "extinguisher": {"bursts": 6, "range": 4},
                     "needs": ["extinguish"], "art_colors": ["#B5281E", "#E8E6E0", "#B8BCC2"],
                     "loot": [("counter", 0.25), ("workshop", 0.4), ("general", 0.15)],
                     "desc": "Fire Extinguisher. Six bursts of powder: each puts out a campfire, a stove or burning fuel up to 4 m in front of you."},
    "pocketwatch": {"name": "Pocket Watch", "weight": 0.1, "art_colors": ["#C9A227", "#F1EDE2", "#B39021"], "comfort": "curios",
                    "desc": "Pocket Watch. Gold plate on a fine chain, still ticking if it is wound."},
    "toilet_paper": {"weight": 0.12, "stack": 4, "art_colors": ["#F3F1EA", "#B08A5E"], "desc": "Toilet Paper. A soft roll, worth more now than it ever was."},
    "steel_wool": {"weight": 0.05, "stack": 10, "art_colors": ["#9CA2A8"], "desc": "Steel Wool. A pad of fine wire for scouring rust off a pan."},
    "sheep_electric_shears": {"name": "Electric Sheep Shears", "weight": 1.2, "art_shape": "electric_shears", "art_colors": ["#D9CFB8", "#C8CDD2"],
                              "desc": "Electric Sheep Shears. Clippers for a fleece, with nowhere left to plug them in."},
    "hair_iron": {"weight": 0.4, "art_colors": ["#26262A", "#C9A227"]},
    "microphone": {"weight": 0.3, "art_colors": ["#2B2B2E", "#9CA2A8"]},
    "calipers": {"weight": 0.15, "art_colors": ["#C8CDD2", "#2B2B2B"]},
    "button": {"weight": 0.002, "stack": 100, "art_colors": ["#E8E2D4"], "desc": "Button. A shirt button with four holes."},
    "latch": {"art_colors": ["#8A8F96"]},
    "paperclip": {"art_colors": ["#B8BCC2"]},
    "tire_piece": {"art_colors": ["#2A2A2C"]},
    "katana_handle": {"name": "Sword Grip", "weight": 0.3, "art_colors": ["#2E2E3A", "#E8E6E0", "#8C7A4A"],
                      "desc": "Sword Grip. A cord-wrapped handle with its round guard, the blade long gone."},
    "pack_frame": {"weight": 1.1, "stack": 2, "art_colors": ["#8A8F96", "#3E5A3A", "#2B2B2B"],
                   "desc": "Pack Frame. A light alloy frame with a back band and the stubs of a hip belt: the bones of a big pack."},
    "pack_frame_large": {"weight": 1.5, "stack": 2, "art_shape": "pack_frame", "art_colors": ["#8A8F96", "#3E5A3A", "#2B2B2B"], "art_p": {"size": 1.25},
                         "desc": "Large Pack Frame. A long alloy frame with a back band and the stubs of a hip belt: the bones of an expedition pack."},
    "dish_cloth": {"weight": 0.05, "stack": 5, "art_shape": "cloth", "art_colors": ["#6E4A8E", "#E8E6E0", "#C9A227"], "art_p": {"l": 0.3, "w": 0.3, "layers": 2, "stripes": 1},
                   "desc": "Dish Cloth. A square of striped cotton."},
    "game_piece": {"weight": 0.01, "stack": 20, "art_shape": "chess_piece", "art_colors": ["#E8E2D0", "#3E7B3A"], "art_p": {"piece": 0, "r": 0.012},
                   "desc": "Game Piece. A wooden pawn from a board game nobody finished."},
    "tin_can": {"weight": 0.06, "stack": 10, "art_shape": "can", "art_colors": ["#B8BCC2", "#B8BCC2", "#9CA2A8"], "art_p": {"h": 0.11, "r": 0.037},
                "salvage": [("scrap_metal", 1)], "needs": ["salvage"], "desc": "Tin Can. Empty and rinsed, the label soaked off: broken down, a little scrap metal."},
    "garbagebag_box": {"name": "Box of Garbage Bags", "weight": 0.3, "art_shape": "box", "art_colors": ["#2B2B2B", "#E2B93B", "#2B2B2B", "#E8E6E0"],
                       "art_p": {"w": 0.14, "h": 0.12, "d": 0.07}},
    "paperclip_box": {"weight": 0.1, "art_shape": "box", "art_colors": ["#2E5E9E", "#E8E6E0", "#2E5E9E", "#B8BCC2"], "art_p": {"w": 0.07, "h": 0.03, "d": 0.045},
                      "desc": "Box of Paper Clips. A hundred of them, rattling."},
    "dental_floss": {"weight": 0.03, "art_shape": "box", "art_colors": ["#E8E6E0", "#4A8AB5", "#E8E6E0", "#4A8AB5"], "art_p": {"w": 0.045, "h": 0.05, "d": 0.018},
                     "desc": "Dental Floss. Fifty meters of strong waxed thread in a small dispenser."},
    "wire": {"art_shape": "wire_coil", "art_colors": ["#A8ADB3", "#D8DCE0", "#6E4A2E"], "art_p": {"r": 0.08, "gauge": 0.0016, "loops": 8}},
    "welding_rods": {"art_shape": "rod", "art_colors": ["#6E7378", "#C8CDD2", "#8A8F96"], "art_p": {"count": 6, "l": 0.35, "r": 0.0025}},
    "gun_powder": {"art_shape": "tin", "art_colors": ["#2B2B2B", "#5E6166", "#C9A227"], "art_p": {"r": 0.05, "h": 0.07}},
    "splinters": {"art_shape": "sticks", "art_colors": ["#C9A26B", "#E3CFA4", "#8A6E2A"], "art_p": {"count": 7, "l": 0.12, "r": 0.003, "tied": 0}},
    "motion_sensor": {"art_shape": "smoke_detector", "art_colors": ["#E8E6E0", "#B8BCC2", "#C0392B"], "art_p": {"r": 0.04}},
    "trigger_crafted": {"art_shape": "circuit_board", "art_colors": ["#3E7B3A", "#C9A227", "#2B2B2B"], "art_p": {"w": 0.06}},
    "water_dish": {"weight": 0.3, "art_shape": "bowl", "art_colors": ["#B8BCC2", "#7FA8C9"], "art_p": {"r": 0.1, "h": 0.05, "fill": 0.6},
                   "desc": "Water Dish. A steel bowl for an animal's water."},
    "leash": {"weight": 0.2, "art_shape": "rope_coil", "art_colors": ["#B03A2E", "#8E2B22", "#B8BCC2"], "art_p": {"r": 0.07, "thick": 0.005, "loops": 3},
              "desc": "Leash. A nylon lead with a clip at one end."},
    "animal_bowtie": {"weight": 0.02, "art_shape": "bowtie", "art_colors": ["#8E2B3A", "#6E1E2A"], "desc": "Animal Bow Tie. For a prize animal at a fair."},
    "brain": {"art_shape": "brain", "art_colors": ["#D9A6A0"]},
    # A brain tans a hide at the workbench (recipes.py, tan_with_*): a material, not something kept for live animals.
    "animal_brain": {"weight": 0.4, "art_shape": "brain", "art_colors": ["#D9A6A0"], "needs": ["material"],
                     "desc": "Animal Brain. Taken from a butchered head: mashed into a scraped hide at the workbench, it tans it into leather."},
    "animal_brain_small": {"weight": 0.1, "art_shape": "brain", "art_colors": ["#D9A6A0"], "art_p": {"size": 0.55}, "needs": ["material"],
                           "desc": "Small Animal Brain. Taken from a small butchered head: mashed into a scraped hide at the workbench, it tans it into leather."},
    "bunny_tail": {"weight": 0.01, "art_shape": "tail", "art_colors": ["#EDE8DE", "#D9D2C4"], "art_p": {"kind": 0}},
    "costume_tail": {"weight": 0.15, "art_shape": "tail", "art_colors": ["#7A5634", "#E8E2D4", "#2B2B2B"], "art_p": {"kind": 1}},
    "fur_tuft": {"art_shape": "tuft", "art_colors": ["#8A6A4A", "#C9B49A"], "art_p": {"kind": 0}},
    "dryer_lint": {"art_shape": "tuft", "art_colors": ["#A8A6A0", "#8C8A86"], "art_p": {"kind": 1}},
    "bone_bead_large": {"weight": 0.01, "stack": 50, "art_shape": "bead", "art_colors": ["#E3D8BE", "#8E7A5A"]},
    "hominid_skull": {"weight": 0.9, "art_colors": ["#C9B48E", "#7A6448"]},
    "hominid_skull_partial": {"weight": 0.6, "art_colors": ["#C9B48E", "#7A6448"], "art_p": {"partial": 1}},
    "raccoon_boar_head": {"weight": 0.9, "art_shape": "animal_head", "art_colors": ["#7E7A74", "#1E1A18"], "art_p": {"kind": 6, "size": 1.0}},
    "raccoon_sow_head": {"weight": 0.8, "art_shape": "animal_head", "art_colors": ["#86817A", "#1E1A18"], "art_p": {"kind": 6, "size": 0.92}},
    "raccoon_kit_head": {"weight": 0.25, "art_shape": "animal_head", "art_colors": ["#8E8A84", "#1E1A18"], "art_p": {"kind": 6, "size": 0.6}},
    "wallpaper": {"art_shape": "wallpaper_roll", "art_colors": ["#E3D5B8", "#8E3B46", "#3E7B3A"], "art_p": {"kind": 0}},
    "wallpaper_stripe": {"art_shape": "wallpaper_roll", "art_colors": ["#C9D6C0", "#7E9A74", "#E8E2D0"], "art_p": {"kind": 1}},
    "wallpaper_chevron": {"art_shape": "wallpaper_roll", "art_colors": ["#D6C3AA", "#8A6A4A", "#E8DFC8"], "art_p": {"kind": 2}},
    "wallpaper_diamond": {"art_shape": "wallpaper_roll", "art_colors": ["#BCC8D6", "#5E7088", "#E8E6E0"], "art_p": {"kind": 3}},
    "bag_picnic_basket": {"weight": 0.9, "art_colors": ["#B08A52", "#7A5634", "#C0392B"], "art_p": {"kind": 0, "size": 0.95}},
    "bag_fishing_basket": {"weight": 0.8, "art_colors": ["#A88A5A", "#6E5234", "#5A3A22"], "art_p": {"kind": 1, "size": 0.95}},
    "bag_garden_basket": {"weight": 0.9, "art_colors": ["#B08A52", "#7A5634", "#3E7B3A"], "art_p": {"kind": 2, "size": 0.95}},
    "bag_birthday_basket": {"weight": 0.3, "art_colors": ["#E3CFA4", "#C9A26B", "#D9468A"], "art_p": {"kind": 3, "size": 1.0}},
}
for _k, _v in LEFTOVERS.items():
    ODDS.setdefault(_k, {}).update(_v)

# Batch 20: odd things put to their own use.
UTILITY = {
    "camera": {"camera": {"shots": 24, "film": "camera_film"}, "needs": ["camera"],
               "desc": "Camera. A 35 mm film camera: 24 photographs to a roll, then load a new roll of film."},
    "camera_expensive": {"camera": {"shots": 36, "film": "camera_film"}, "needs": ["camera"],
                         "desc": "Expensive Camera. A good single-lens reflex: 36 photographs to a roll of film."},
    "camera_disposable": {"name": "Disposable Camera", "weight": 0.12, "camera": {"shots": 27}, "needs": ["camera"],
                          "desc": "Disposable Camera. A cardboard camera with its own roll: 27 photographs, then it is used up."},
    "camera_film": {"name": "Roll of Film", "weight": 0.03, "stack": 5, "art_shape": "film_roll", "art_colors": ["#E2B93B", "#3A2A1E", "#B8BCC2"],
                    "salvage": [], "needs": ["camera"], "desc": "Roll of Film. 35 mm film in its canister: a new roll for a camera."},
    "umbrella": {"tags": ["umbrella"], "needs": ["umbrella"],
                 "desc": "Umbrella. Held in the hand, it keeps the rain's chill off like a waterproof coat; a storm's wind turns it inside out."},
    "alarm_clock": {"device": {"effect": "noise", "trigger": "clock", "radius": 35, "seconds": 15, "fuse": 30}, "deploys": "placed_device",
                    "needs": ["device"],
                    "desc": "Alarm Clock. A clock with twin bells on top. " + device_words({"effect": "noise", "trigger": "clock", "radius": 35, "seconds": 15, "fuse": 30})},
    "smoking_pipe": {"comfort": "pipes"},
    "snow_shovel": {"desc": "Snow Shovel. A wide, light blade for snow; it shifts loose earth like a spade."},
    "propane_tank": {"needs": ["material"], "desc": "Propane Tank. A full tank of propane: decanted with a wrench, it fills small canisters."},
    # Smoke masks and their filters (MaskRules): a mask worn on the face breathes clean in smoke while its filter lasts.
    "hat_gas_mask": {"mask": {"filters": ["gasmask_filter", "gasmask_filter_crafted"], "seconds": 600},
                     "desc": "Salvaged Gas Mask. A full rubber face mask with a screw-in filter: worn, it breathes clean in smoke for ten "
                             "minutes a filter."},
    "hat_gas_mask_improvised": {"mask": {"filters": ["rag_filter", "gasmask_filter_crafted"], "seconds": 240},
                                "desc": "Salvaged Improvised Gas Mask. A cut-down bottle and tape over the face, packed with a filter: worn, it "
                                        "breathes clean in smoke for four minutes a filter."},
    "hat_builders_respirator": {"mask": {"filters": ["respirator_filters"], "seconds": 400},
                                "desc": "Salvaged Builders Respirator. A half mask with two cartridge filters: worn, it breathes clean in smoke "
                                        "for almost seven minutes a pair of filters."},
    "gasmask_filter": {"name": "Gas Mask Filter", "weight": 0.25, "stack": 4, "needs": ["filter"], "art_shape": "mask_filter",
                       "art_colors": ["#3A3E42", "#8A8F96", "#C9A227"], "art_p": {"kind": 0},
                       "desc": "Gas Mask Filter. A sealed canister that screws into a gas mask: ten minutes of clean air in smoke."},
    "gasmask_filter_crafted": {"name": "Crafted Gas Mask Filter", "weight": 0.3, "stack": 4, "needs": ["filter"], "art_shape": "mask_filter",
                               "art_colors": ["#8A8F96", "#2B2B2B", "#E8E2D4"], "art_p": {"kind": 1},
                               "desc": "Crafted Gas Mask Filter. A tin packed with crushed charcoal between rags: it fits a gas mask or an "
                                       "improvised one."},
    "rag_filter": {"name": "Rag Filter", "weight": 0.08, "stack": 6, "needs": ["filter"], "art_shape": "mask_filter",
                   "art_colors": ["#D9D2C4", "#2B2B2B", "#8A7A64"], "art_p": {"kind": 2},
                   "desc": "Rag Filter. A pad of rags around a layer of charcoal: it packs an improvised gas mask for four minutes of smoke."},
    "respirator_filters": {"name": "Respirator Filters", "weight": 0.12, "stack": 4, "needs": ["filter"], "art_shape": "mask_filter",
                           "art_colors": ["#D98CA0", "#3A3E42", "#E8E6E0"], "art_p": {"kind": 3},
                           "desc": "Respirator Filters. A pair of cartridges for a builder's respirator."},
    # Pests (FarmingSystem.Treat, a crop spray's effect): one more crop at the harvest.
    "insect_repellent": {"needs": ["farming"], "garden": {"effect": "protect", "uses": 4, "empty": ""},
                         "desc": "Insect Repellent. A pump spray: misted over a growing crop it keeps the insects off, one more crop at the "
                                 "harvest. Treats 4 plots."},
    "rat_poison": {"needs": ["farming"], "garden": {"effect": "protect", "uses": 6, "empty": ""},
                   "desc": "Rat Poison. Pellets laid around a growing crop: the rats and mice leave it, one more crop at the harvest. Treats "
                           "6 plots. Not food."},
    # A calculator is good for its parts now; a pocket watch is a curiosity a settlement keeps.
    "calculator": {"needs": ["salvage"], "desc": "Calculator. A pocket calculator with a solar strip; nothing left to count, but it breaks "
                                                 "down for a circuit board and wire."},
}
for _k, _v in UTILITY.items():
    ODDS.setdefault(_k, {}).update(_v)

# Batch 36: animal husbandry (LivestockRules). A leash leads a sheep home and, let off the lead at the settlement, it is kept
# there; a feed bag and a water dish are set down where it lives and it eats and drinks from them; shears take its grown
# fleece as wool (the electric ones on batteries, one more wool and no wear); a bow tie makes a prize of it.
HUSBANDRY = {
    "animal_feed_bag": {"stack": 1, "animal": {"use": "feed", "servings": 12}, "deploys": "placed_feeder", "needs": ["animals"],
                        "desc": "Animal Feed Bag. A sack of pellets: set down open where the settlement's animals live, it feeds a "
                                "sheep its fill twelve times."},
    "water_dish": {"stack": 1, "animal": {"use": "water"}, "deploys": "placed_water_dish", "needs": ["animals"], "art_p": {"r": 0.1, "h": 0.05},
                   "fluid": {"capacityMl": 1600, "accepts": ["water"], "sipMl": 250},
                   "desc": "Water Dish. A steel bowl for an animal's water: filled and set down where the settlement's animals live, "
                           "it waters a sheep four times. Pour more in from a bottle or a bucket."},
    "leash": {"animal": {"use": "leash"}, "needs": ["animals"],
              "desc": "Leash. A nylon lead with a clip at one end: clipped to a sheep's collar, it leads the sheep after you. Let it "
                      "off the lead at the settlement and it is kept there."},
    "animal_bowtie": {"animal": {"use": "dress"}, "needs": ["animals"],
                      "desc": "Animal Bow Tie. For a prize animal at a fair: tied on a sheep kept at the settlement, it makes the "
                              "place proud of it."},
    "sheep_shears": {"desc": "Sheep Shears. Spring-steel blades on a bow: they shear a sheep's grown fleece off as wool."},
    "sheep_shears_forged": {"desc": "Forged Sheep Shears. Hand-forged blades on a bow: they shear a sheep's grown fleece off as wool."},
    "sheep_electric_shears": {"tool": ["shear"], "tool_charge": (10, "battery_box"), "needs": ["tool:shear"],
                              "desc": "Electric Sheep Shears. Battery clippers for a fleece: ten sheep to a set of fresh batteries, "
                                      "and they shear closer than hand shears (one more wool)."},
}
for _k, _v in HUSBANDRY.items():
    ODDS.setdefault(_k, {}).update(_v)
# The pipe is a comfort like the others now that comforts are kept: it no longer waits for smoking.
ODDS["smoking_pipe"].pop("needs", None)


def finish(c, it, needs):
    """Applies ODDS to a freshly built item; returns the item's needs."""
    fix = ODDS.get(c.key)
    if not fix:
        return needs
    for key, field in (("name", "name"), ("category", "category"), ("weight", "weight"), ("stack", "maxStack"), ("family", "family"), ("color", "color"),
                       ("sub", "subcategory")):
        if key in fix:
            it[field] = fix[key]
    if "name" in fix:
        it["icon"] = "".join(w[0] for w in fix["name"].split()[:2]).upper()
    if "desc" in fix:
        it["description"] = fix["desc"]
    if "art_shape" in fix or "art_colors" in fix:
        a = it.setdefault("art", {})
        if "art_shape" in fix:
            a["shape"] = [fix["art_shape"]]
            a.pop("p", None)
        if "art_colors" in fix:
            a["colors"] = list(fix["art_colors"])
        if "art_p" in fix:
            a["p"] = dict(fix["art_p"])
    if "handling" in fix:
        it["handling"] = fix["handling"]
    if "deploys" in fix:
        it["deploys"] = fix["deploys"]
    if "vehicle_fit" in fix:
        it["vehicleFit"] = dict(fix["vehicle_fit"])
    if "first_aid" in fix:
        it["firstAid"] = dict(fix["first_aid"])
    if "padlock" in fix:
        it["padlock"] = {k: v for k, v in fix["padlock"].items() if v not in ("", None, False)}
    if "key" in fix:
        it["key"] = {k: v for k, v in fix["key"].items() if v not in ("", None, False)}
    if "latch" in fix:
        it["latch"] = dict(fix["latch"])
    if "radio" in fix:
        it["radio"] = dict(fix["radio"])
    if "whistle" in fix:
        it["whistle"] = dict(fix["whistle"])
    if "purifier" in fix:
        it["purifier"] = dict(fix["purifier"])
    if "device" in fix:
        it["device"] = dict(fix["device"])
    if "extinguisher" in fix:
        it["extinguisher"] = dict(fix["extinguisher"])
    if "camera" in fix:
        it["camera"] = {k: v for k, v in fix["camera"].items() if v not in ("", None)}
    if "durability" in fix:
        it["maxDurability"] = fix["durability"]
    if "garden" in fix:
        it["garden"] = dict(fix["garden"])
    if "mask" in fix:
        it["mask"] = {"filters": list(fix["mask"]["filters"]), "seconds": fix["mask"]["seconds"]}
    if "wall_finish" in fix:
        it["wallFinish"] = {k: v for k, v in fix["wall_finish"].items() if v not in ("", None, False)}
    if "tags" in fix:
        it["tags"] = sorted(set(it.get("tags") or []) | set(fix["tags"]))
    if "loot" in fix:
        it["loot"] = loot(*fix["loot"])
    if "salvage" in fix:
        it["salvage"] = [f"{i}:{q}" for i, q in fix["salvage"]]
    if "burn" in fix:
        it["burnSeconds"] = fix["burn"]
        it["tags"] = sorted(set(it.get("tags") or []) | {"fuel"})
    if "fire" in fix:
        uses, rel = fix["fire"]
        it["fireStarter"] = {"uses": uses, "reliability": rel, "refill": ""}
        it["tags"] = sorted((set(it.get("tags") or []) - {"utensil"}) | {"fire"})
    if "fluid" in fix:
        f = fix["fluid"]
        it["fluid"] = dict(f) if isinstance(f, dict) else {"capacityMl": f, "accepts": ["water", "drink"], "sipMl": 250}
    if "animal" in fix:
        it["animal"] = dict(fix["animal"])
    if "tool" in fix:
        _as_tool(it, fix["tool"])
        needs = [f"tool:{a}" for a in fix["tool"]]
    if "tool_charge" in fix:
        # A battery tool runs flat rather than wearing out (ToolStats.Charges, Recharge).
        it["tool"]["charges"], it["tool"]["recharge"] = fix["tool_charge"]
        it["maxDurability"] = 0
    if "comfort" in fix:
        needs = as_comfort(it, fix["comfort"])
    if "needs" in fix:
        needs = list(fix["needs"])
    if "mask" in fix and "mask" not in needs:
        needs = list(needs) + ["mask"]
    return needs
