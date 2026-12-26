"""Vocabulary for the AFTERFALL item catalogue generator.

Turns the census's concept slugs (our own classification of the reference ids) into AFTERFALL item keys
and display names. Proper names, fictional brands, places and characters of the reference game are
removed here, so no AFTERFALL id or name carries them: a branded T-shirt becomes a plain T-shirt and a
named plush toy becomes a plush of its animal. `check_clean` fails the build if one slips through.
"""

import re

# Multi-word proper names and brands (matched on whole tokens), replaced by generic words or dropped.
PHRASES = [
    ("west_maple_country_club", ""), ("scarlet_oak_distillery", ""), ("knox_distillery", ""),
    ("louisville_bruiser", ""), ("boxpop_brewery", ""), ("american_eats", ""), ("american_tire", ""),
    ("pizza_whirled", ""), ("pile_o_crepe", ""), ("jays_chicken", ""), ("mass_genfac", ""),
    ("thunder_gas", ""), ("valley_station", ""), ("barrel_dogs", ""), ("wild_raccoons", ""),
    ("wild_racoons", ""), ("body_chisel", ""), ("blues_country", ""), ("business_spiffo", ""),
    ("giga_mart", ""), ("mc_coys", ""), ("gas_go", ""), ("ameriglobe_com", ""), ("car_dealer", "dealer"),
    ("roys_pb_pucks", "peanut_cups"), ("snik_snak", "nougat"), ("galactic_dairy", "milk"),
    ("butterchunkers", "butterscotch"), ("smirkers", "caramel"), ("deux", "twin"),
    ("candy_novapops", "fruit_pops"), ("candy_gummyfish", "gummy_fish"), ("fudgee_pop", "fudge_ice_pop"),
    ("creamocle", "cream_ice_pop"), ("quagga_cakes", "snack_cakes"), ("choco_cakes", "chocolate_snack_cakes"),
    ("hi_his", "cheese_puffs"), ("plonkies", "candy_drops"), ("modjeska", "caramel_marshmallow"),
    ("eye_of_cthulhu", "tentacle_plush"), ("trash_goblin", "goblin_plush"), ("rat_king", "rat_figurine"),
    ("boris_badger", "badger_plush"), ("fluffyfoot_bunny", "bunny_plush"), ("freddy_fox", "fox_plush"),
    ("furbert_squirrel", "squirrel_plush"), ("jacques_beaver", "beaver_plush"), ("moley_mole", "mole_plush"),
    ("pancake_hedgehog", "hedgehog_plush"), ("pancho_dog", "dog_plush"), ("pot_scrubber_frog", "frog_scrubber"),
    ("hottie_z", "glamour_magazine"), ("jackie_o", "oversized"), ("uncle_sam", "patriot"),
    ("march_ridge_map", "town_map"), ("riverside_map", "town_map"), ("rosewood_map", "town_map"),
    ("muldraugh_map", "town_map"), ("westpoint_map", "town_map"), ("louisville_map", "city_map"),
    ("i_dcard", "id_card"), ("c_dplayer", "cd_player"), ("rp_gmanual", "roleplay_manual"),
    ("hat_nb_cmask", "hat_mask"), ("hat_sp_hhelmet", "hat_helmet"), ("ouja_board", "spirit_board"),
    ("tshirt_emd", "tshirt"), ("tshirt_indie_decal", "tshirt_band"), ("tshirt_indie", "tshirt_band"),
    ("bag_alic_epack", "bag_field_pack"), ("bag_alice_belt_sus", "bag_webbing_belt"),
    ("js14_rifle", "semi_auto_rifle"), ("js14_clip", "rifle_magazine"), ("js3t_shotgun", "tactical_shotgun"),
    ("l92_carbine", "lever_carbine"), ("l94_rifle", "lever_rifle"), ("msr7t_rifle", "bolt_rifle"),
    ("m14_clip", "battle_rifle_magazine"), ("44_clip", "magnum_pistol_magazine"), ("45_clip", "pistol_magazine_heavy"),
    ("556_clip", "rifle_magazine"), ("9mm_clip", "pistol_magazine"),
    ("bob_pic", "photo"), ("casey_pic", "photo"), ("chris_pic", "photo"), ("cortman_pic", "photo"),
    ("hank_pic", "photo"), ("james_pic", "photo"), ("kate_pic", "photo"), ("marianne_pic", "photo"),
    ("pistol2", "heavy_pistol"), ("pistol3", "magnum_pistol"), ("paperbag_jays", "paper_bag"),
    ("paperbag_spiffos", "paper_bag"), ("mug_spiffo", "mug"), ("pen_spiffo", "pen"), ("pencil_spiffo", "pencil"),
    ("hot_drink_spiffo", "hot_drink"), ("sleeping_bag_spiffo", "sleeping_bag"), ("spiffo_suit", "mascot_suit"),
    ("spiffo_tail", "costume_tail"), ("hat_spiffo", "hat_mascot"), ("tie_spiffo", "tie_novelty"),
    ("hood_ornament_spiffo", "hood_ornament"), ("hood_ornament_badger", "hood_ornament"),
    ("hood_ornament_beaver", "hood_ornament"), ("newspaper_dispatch", "newspaper"), ("newspaper_herald", "newspaper"),
    ("newspaper_knews", "newspaper"), ("newspaper_times", "newspaper"), ("newspaper_recent", "newspaper"),
    ("baseball_helmet_ky", "baseball_helmet"), ("baseball_helmet_rangers", "baseball_helmet"),
    ("baseball_helmet_z", "baseball_helmet"), ("shirt_baseball_ky", "shirt_baseball"),
    ("shirt_baseball_rangers", "shirt_baseball"), ("shirt_baseball_z", "shirt_baseball"),
    ("paperback_hass", "paperback"), ("photo_hass", "photo"), ("paperback_quigley", "paperback"),
    ("business_card_nolans", "business_card"), ("flier_nolans", "flier"), ("key_ring_nolans", "key_ring"),
    ("key_ring_spiffos", "key_ring"), ("apron_spiffos", "apron"), ("apron_jay", "apron"), ("hat_jay", "hat_paper"),
    ("hat_fedora_delmonte", "hat_fedora"), ("vest_waistcoat_giga_mart", "vest_waistcoat"),
    ("hat_fast_food_spiffo", "hat_fast_food"), ("tshirt_spiffo_decal", "tshirt_print"),
    ("hat_baseball_cap_spiffos_logo", "hat_baseball_cap"), ("bag_inmate_escaped_bag", "bag_prison_bag"),
    ("baking_tray_muffin_recipe", "baking_tray_muffin"), ("veteren", "veteran"), ("strewberrie", "strawberry"),
    ("aligator", "alligator"), ("racoons", "raccoons"), ("gridle", "griddle"), ("shellsuit", "track_suit"),
    ("padel", "paddle"), ("perced", "pierced"), ("mortarand", "mortar_and"), ("sharped", "sharpened"),
    ("liquer", "liqueur"), ("headress", "headdress"), ("hhelmet", "helmet"),
    ("bullets9mm", "9mm_rounds"), ("bullets38", "38_rounds"), ("bullets44", "44_rounds"), ("bullets45", "45_rounds"),
    ("bullets357", "357_rounds"), ("3030_bullets", "3030_rounds"), ("308_bullets", "308_rounds"), ("556_bullets", "556_rounds"),
    ("pills_anti_dep", "antidepressants"), ("pills_beta", "beta_blockers"), ("pills_sleeping_tablets", "sleeping_pills"),
    ("pills_vitamins", "vitamins"), ("pills", "painkillers"), ("sci_fi", "scifi"), ("tie_dye", "tiedye"),
    ("make_up", "makeup"), ("hair_dye", "hairdye"), ("x_ray", "xray"), ("ying_yang", "yin_yang"),
]

# Single tokens that are proper names, brands, model codes or places: dropped from keys and names.
STRIP = {
    "spiffo", "spiffos", "fossoil", "jays", "jay", "nolans", "quigley", "hass", "delmonte", "ky", "lsu", "usl",
    "lbmw", "3n", "emd", "rangers", "z", "louisville", "muldraugh", "westpoint", "knox", "rosewood", "riverside",
    "kentucky", "bruiser", "genfac", "giga", "cortman", "marianne", "dispatch", "herald", "knews",
    "js14", "js3t", "l92", "l94", "msr7t", "m14", "cthulhu", "varsity_z", "boxpop",
}

# Tokens no AFTERFALL key or name may contain after cleaning (check_clean). Includes STRIP.
BANNED = STRIP | {
    "whirled", "crepe", "ameriglobe", "chisel_body", "scarlet", "maple_club", "thunder", "coys", "furbert",
    "fluffyfoot", "moley", "jacques", "boris", "freddy", "pancho", "smirkers", "butterchunkers", "snik", "snak",
    "galactic", "fudgee", "creamocle", "quagga", "novapops", "plonkies", "modjeska", "hottie", "ouja",
}

# Ids that name engine-internal things rather than items (kept out of the catalogue, reported with a reason).
EXCLUDE = {
    "debug_fluid": "developer test item", "test_debug_water": "developer test item", "fish_dev_item": "developer test item",
    "bare_hands": "the unarmed attack, not an item", "animal": "an animal attack profile, not an item",
    "large_animal": "an animal attack profile, not an item", "test_mug": "developer test item",
    "unusable": "an engine placeholder", "hidden": "an engine placeholder",
}

# Census keys (after cleaning) that are already AFTERFALL items: their reference ids are covered by them.
EXISTING = {
    "log": "wood", "stone": "stone", "scrap": "scrap_metal", "ripped_sheets": "cloth", "electric_wire": "copper_wire",
    "battery": "battery", "nails": "nails", "rope": "rope", "iron_ingot": "iron_ingot", "iron_ore": "iron_ore",
    "charcoal": "charcoal", "jerry_can": "jerrycan", "petrol_can": "fuel_can", "water_bottle": "water_bottle",
    "bottle": "empty_bottle", "bandage": "bandage", "first_aid_kit": "medkit", "stone_axe": "stone_axe",
    "wood_axe": "metal_axe", "pick_axe": "metal_pickaxe", "hammer": "hammer", "machete": "machete",
    "lead_pipe": "lead_pipe", "metal_pipe": "metal_pipe", "screwdriver": "screwdriver", "potato": "potato",
    "potato_seed": "seed_potato", "key": "key", "berry": "berries", "berry_generic": "berries",
    "engine_parts": "mechanical_parts", "plank": "planks", "large_plank": "planks", "firewood": "wood",
}

WORD = {
    "tshirt": "T-Shirt", "bbq": "Barbecue", "tv": "TV", "cd": "CD", "id": "ID", "vhs": "VHS", "dvd": "DVD",
    "swat": "SWAT", "scba": "SCBA", "uni": "Uniform", "civ": "Civilian", "lrg": "Large", "med": "Medium",
    "dbl": "Double", "wwii": "WWII", "usa": "USA", "x2": "2x", "x4": "4x", "x8": "8x", "70s": "1970s",
    "p38": "P-38 Opener", "3030": ".30-30", "308": ".308", "556": "5.56", "9mm": "9 mm", "357": ".357",
    "38": ".38", "44": ".44", "45": ".45", "mugl": "Mug", "spork": "Spork", "pb": "Peanut Butter",
    "tato": "Potato", "macandcheese": "Mac and Cheese", "icecream": "Ice Cream", "hotdog": "Hot Dog",
    "hotsauce": "Hot Sauce", "soysauce": "Soy Sauce", "corndog": "Corn Dog", "springroll": "Spring Roll",
    "painauchocolat": "Chocolate Croissant", "gingerbreadman": "Gingerbread Man", "candycane": "Candy Cane",
    "rubberducky": "Rubber Duck", "yoyo": "Yo-Yo", "poolcue": "Pool Cue", "golfclub": "Golf Club",
    "clawhammer": "Claw Hammer", "sawblade": "Saw Blade", "railspike": "Rail Spike", "nightstick": "Nightstick",
    "morningstar": "Morning Star", "boilersuit": "Boiler Suit", "bowtie": "Bow Tie", "eyepatch": "Eye Patch",
    "shemagh": "Shemagh", "ghillie": "Ghillie", "wellies": "Wellies", "fishnets": "Fishnet",
    "multitool": "Multitool", "zipties": "Zip Ties", "woodglue": "Wood Glue", "scotchtape": "Clear Tape",
    "paperclip": "Paper Clip", "notepad": "Notepad", "clipboard": "Clipboard", "phonebook": "Phone Book",
    "postcard": "Postcard", "tacklebox": "Tackle Box", "toolbox": "Toolbox", "lunchbox": "Lunch Box",
    "lunchbag": "Lunch Bag", "shoebox": "Shoe Box", "flightcase": "Flight Case", "guitarcase": "Guitar Case",
    "garbagebag": "Garbage Bag", "plasticbag": "Plastic Bag", "paperbag": "Paper Bag", "dogfood": "Dog Food",
    "smallanimalmeat": "Small Game Meat", "smallbirdmeat": "Bird Meat", "rabbitmeat": "Rabbit Meat",
    "keytar": "Keytar", "walkie": "Walkie", "earbuds": "Earbuds", "firestarter": "Fire Starter",
    "entrenching": "Entrenching", "gaffhook": "Gaff Hook", "lightbar": "Light Bar", "windshield": "Windshield",
    "flashlight": "Flashlight", "teabag": "Tea Bag", "sportsbottle": "Sports Bottle", "paintbucket": "Paint Bucket",
    "watered": "Watering", "fiberglass": "Fiberglass", "styrofoam": "Foam", "cornflour": "Corn Flour",
    "cornmeal": "Cornmeal", "dryer": "Dryer", "hairgel": "Hair Gel", "hairspray": "Hairspray",
    "toothpaste": "Toothpaste", "makeup": "Makeup", "eyeshadow": "Eyeshadow", "dogtag": "Dog Tag",
    "keychain": "Keychain", "tsquare": "T-Square", "bricktoys": "Toy Bricks", "plushabug": "Bug Plush",
    "pillbug": "Pill Bug", "millipede": "Millipede", "centipede": "Centipede", "roaches": "Roaches",
    "habanero": "Habanero", "jalapeno": "Jalapeño", "greenpeas": "Green Peas", "blackbeans": "Black Beans",
    "brussel": "Brussels", "chickpeas": "Chickpeas", "edamame": "Edamame", "rosehips": "Rose Hips",
    "calamari": "Calamari", "perogies": "Pierogi", "onigiri": "Rice Ball", "maki": "Maki Roll",
    "ramen": "Ramen", "sushi": "Sushi", "taco": "Taco", "granola": "Granola", "nacho": "Nacho",
    "guacamole": "Guacamole", "remoulade": "Remoulade", "marinara": "Marinara", "salami": "Salami",
    "pepperoni": "Pepperoni", "seafood": "Seafood", "coldpack": "Cold Pack", "bandaid": "Adhesive Bandage",
    "bloodbag": "Blood Bag", "alcoholed": "Alcohol-Soaked", "gasmask": "Gas Mask", "hazmat": "Hazmat",
    "chainmail": "Chainmail", "armour": "Armour", "shoulderpad": "Shoulder Pad", "shoulderpads": "Shoulder Pads",
    "shinpad": "Shin Pad", "kneepad": "Knee Pad", "aramid": "Aramid", "artic": "Articulated",
    "improvised": "Improvised", "crafted": "Crafted", "handguard": "Hand-Guard", "handiknife": "Utility Knife",
    "foraging": "Foraging", "knapping": "Knapping", "reloading": "Ammunition Reloading", "gmanual": "Manual",
    "diary": "Diary", "catalog": "Catalogue", "doodle": "Doodle", "wordsearch": "Word Search",
    "c": "C", "tiedye": "Tie-Dye", "scifi": "Sci-Fi", "mag": "Magazine", "xray": "X-Ray", "fruitpunch": "Fruit Punch",
    "antidepressants": "Antidepressants", "hairdye": "Hair Dye", "bullets": "Bullets", "rounds": "Rounds",
    "of": "of", "and": "and", "the": "the", "with": "with", "o": "o", "a": "a", "on": "on", "in": "in", "dcard": "Card", "pop": "Soda", "crisps": "Crisps", "landrace": "Landrace",
    "simmental": "Simmental", "holstein": "Holstein", "angus": "Angus", "bovide": "Bovine",
}

COLORS = {
    "red": "#B03A2E", "blue": "#2E5E9E", "green": "#3E7B3A", "black": "#26262A", "white": "#E8E6E0",
    "yellow": "#E2B93B", "pink": "#D98CA8", "purple": "#6E4A8E", "orange": "#D9822B", "brown": "#7A5634",
    "grey": "#7D7F82", "gray": "#7D7F82", "drab": "#5E6B3E", "army": "#56613A", "military": "#56613A",
    "tiger": "#4E5A32", "camo": "#4E5A32", "police": "#24324E", "swat": "#1F2226", "sheriff": "#8A6E46",
    "ranger": "#5E6B3E", "fireman": "#C9A227", "denim": "#3F5F8A", "jean": "#3F5F8A", "leather": "#5A3A24",
    "gold": "#C9A227", "silver": "#B8BCC2", "ruby": "#A11B2E", "sapphire": "#1F4FA0", "emerald": "#1E8A5A",
    "diamond": "#DDEEF5", "pearl": "#EDE6DA", "amber": "#D08A1E", "amethyst": "#8E5AB0", "copper": "#B87333",
    "brass": "#C9A23E", "iron": "#5E6166", "steel": "#8A8F96", "aluminum": "#C4C8CC", "wood": "#9C7048",
    "wooden": "#9C7048", "plastic": "#D9D4C8", "rubber": "#2B2B2B", "glass": "#9FC4C8", "clay": "#B0623A",
    "stone": "#7D7A72", "bone": "#E3D9C1", "wool": "#D9CFB8", "sheep": "#D9CFB8", "hi_viz": "#D7E33A",
    "viz": "#D7E33A", "prisoner": "#D9822B", "hospital": "#9EC9C4", "scrubs": "#5E9E8E", "chef": "#EEEDE8",
    "santa": "#B03A2E", "punk": "#26262A", "holo": "#9FB8E0", "tan": "#B8996B", "khaki": "#B8A57A",
    "olive": "#5E6B3E", "navy": "#24324E", "cream": "#EDE3C8", "lavender": "#9E8EC9", "mint": "#9ED9B8",
    "cherry": "#9E1B2E", "lemon": "#E8D44A", "lime": "#8DC23A", "grape": "#5E2E6E", "apple": "#B5342C",
    "orange_fruit": "#E8862B", "chocolate": "#5A3A24", "caramel": "#B7792E", "vanilla": "#EFE6C8",
    "strawberry": "#C83A4A", "blueberry": "#3A3E8A", "peach": "#EBA978", "honey": "#D49A2A", "tomato": "#C8382A",
    "spinach": "#2E6B2A", "carrot": "#E07A22", "corn": "#E8C34A", "beef": "#8E3A2E", "pork": "#D98C80",
    "chicken": "#E8C08E", "fish": "#9AA8B0", "salmon": "#E8896B", "tuna": "#B05A4A", "cheese": "#E8C04A",
}

# Words for a runtime state of the same object (packed, melted, without its filter, ...): dropped, so these
# share the item and the state lives in ItemState.
STATE_WORDS = {"melted", "packed", "stowed", "nofilter", "notank", "recharged", "extra", "opened", "open", "default",
               "generic", "hue", "decal", "v", "uni", "craft", "recipe"}

# Variant axes of the census that change what an object is or does (kept in the key); colour, pattern,
# number, side, fit and state variants share an item.
KEEP_AXES = {"material", "make", "pack"}
KEEP_SIZES = {"big", "large", "small", "mini", "long", "short", "tall", "wide", "double"}

_TOKEN_DIGIT = re.compile(r"^([a-z]+?)\d$")


def _apply_phrases(tail):
    s = "_" + tail + "_"
    for old, new in PHRASES:
        s = s.replace("_" + old + "_", "_" + new + "_" if new else "_")
    return s.strip("_")


def key_tail(tail, variant_tokens):
    """The concept tail plus the variant words that change the object (material, size, make, pack)."""
    toks = tail.split("_")
    extra = []
    for tv in (variant_tokens or "").split(";"):
        if "=" not in tv:
            continue
        axis, value = tv.split("=", 1)
        if (axis in KEEP_AXES or (axis == "size" and value in KEEP_SIZES)) and value not in toks and value not in extra:
            extra.append(value)
    return "_".join(toks + extra)


def clean_tail(tail):
    """The AFTERFALL key of a census concept tail: proper names dropped, numbered duplicates folded."""
    s = _apply_phrases(tail)
    out = []
    for t in s.split("_"):
        if not t or t in STRIP or t in STATE_WORDS:
            continue
        m = _TOKEN_DIGIT.match(t)
        if m and t not in ("x2", "x4", "x8", "p38", "9mm"):
            t = m.group(1)
        out.append(t)
    # Drop immediate repeats ("gloves_gloves", "bag_duffel_bag" keeps both bag tokens apart).
    dedup = []
    for t in out:
        if dedup and dedup[-1] == t:
            continue
        dedup.append(t)
    return "_".join(dedup)


def check_clean(key, name):
    toks = set(key.split("_")) | set(re.split(r"[^a-z0-9]+", name.lower()))
    bad = toks & BANNED
    if bad:
        raise ValueError(f"'{key}' / '{name}' still carries proper names or brands: {sorted(bad)}")


# Leading category words: the name moves them to the end ("hat_fedora" -> "Fedora Hat") unless a later
# word already names the thing ("hat_baseball_cap" -> "Baseball Cap").
LEADING = {
    "hat": "Hat", "shoes": "Shoes", "glasses": "Glasses", "gloves": "Gloves", "trousers": "Trousers",
    "shirt": "Shirt", "tshirt": "T-Shirt", "jacket": "Jacket", "bag": "Bag", "book": "Book",
    "paperback": "Paperback", "magazine": "Magazine", "jumper": "Jumper", "shorts": "Shorts", "skirt": "Skirt",
    "dress": "Dress", "vest": "Vest", "bra": "Bra", "briefs": "Briefs", "boxers": "Boxers", "socks": "Socks",
    "earring": "Earring", "necklace": "Necklace", "ring": "Ring", "bracelet": "Bracelet", "apron": "Apron",
    "card": "Card", "photo": "Photo", "specimen": "Specimen", "poncho": "Poncho",
    "tights": "Tights", "stockings": "Stockings", "underpants": "Underpants", "bikini": "Bikini",
    "cookies": "Cookies", "cake": "Cake", "pie": "Pie", "juice": "Juice", "chocolate": "Chocolate",
    "candy": "Candy", "doughnut": "Doughnut", "muffin": "Muffin", "bagel": "Bagel", "seasoning": "Seasoning",
    "canned": None, "tinned": None, "makeup": "Makeup", "hairdye": "Hair Dye", "key_ring": "Key Ring",
    "wrist_watch": "Wrist Watch", "cigar_box": "Cigar Box", "hollow_book": "Hollow Book", "tv": "TV",
    "elbow_pad": "Elbow Pad", "shin_knee_guard": "Shin Guard", "greave": "Greave", "thigh": "Thigh Guard",
    "vambrace": "Vambrace", "shoulderpad": "Shoulder Pad", "cuirass": "Cuirass", "belly_button": "Navel",
    "cudgel": "Cudgel", "spear": "Spear", "plank": "Plank", "table_leg": "Table Leg",
    "tree_branch": "Branch", "wooden_stick": "Stick", "long_handle": "Long Handle", "baseball_bat": "Baseball Bat",
    "short_bat": "Short Bat", "scrap_weapon": "Scrap Weapon", "field_hockey_stick": "Field Hockey Stick",
    "chair_leg": "Chair Leg", "handle": "Handle", "bowling_pin": "Bowling Pin", "dead": "Dead",
}

NOUNS = {
    "cap", "helmet", "mask", "beret", "beany", "beanie", "fedora", "visor", "bandana", "balaclava", "veil",
    "bonnet", "boots", "trainers", "trainer", "sandals", "slippers", "wellies", "flop", "goggles", "monocle",
    "patch", "case", "backpack", "satchel", "purse", "wallet", "tote", "sack", "basket", "box", "kit", "rig",
    "pack", "holster", "pouch", "belt", "bucket", "jar", "bottle", "glasses", "shades", "hat", "headdress",
    "ears", "antlers", "sweatband", "cowboy", "stovepipe", "robe", "gown", "suit", "coat", "jersey", "top",
    "polo", "tank", "waistcoat", "scarf", "tie", "choker", "pendant", "locket", "stud", "loop", "dangle",
    "shirt", "jacket", "hoodie", "jumper", "cardigan", "dress", "skirt", "shorts", "trousers", "jeans",
    "bag", "duffel", "briefcase", "suitcase", "cooler", "magazine", "book", "paperback", "bible", "guide",
    "pants", "chaps", "hat", "earmuffs", "muffs", "respirator", "boater", "tricorn", "sombrero",
}


# Words that read better before the noun when an id puts them after it ("kneepad_tactical" -> "Tactical Knee Pad").
FRONT = {"forged", "army", "military", "police", "swat", "sheriff", "ranger", "tactical", "rigid", "novelty", "drab", "fancy", "cheap",
         "expensive", "classic", "digital", "sport", "sports", "workman", "protective", "civ", "civilian", "kids", "travel", "medical",
         "light", "heavy", "padded", "improvised", "crafted", "crude", "simple", "large", "small", "big", "mini", "long", "short", "old",
         "modern", "normal", "angus", "holstein", "simmental", "landrace", "appalachian", "swamp", "diamond", "ruby", "sapphire",
         "emerald", "amethyst", "pearl", "amber", "gold", "silver", "leather", "denim", "silk", "satin", "linen", "cotton", "fur",
         "red", "blue", "green", "black", "white", "yellow", "pink", "purple", "orange", "brown", "grey", "gray", "spiked", "sawnoff",
         "aged", "boxed", "imported", "rare", "uncommon", "common", "pro", "camping", "hunting", "fishing", "farming", "gardening",
         "mechanic", "survivalist", "electronics", "first", "dark", "plastic", "wooden", "metal", "glass", "ceramic", "clay",
         "female", "male", "lit", "fried", "frozen", "dried", "pickled", "fresh", "baked", "steamed", "boiled", "poached",
         "scrambled", "roasted", "smoked", "raw", "rotten", "stale", "burnt", "cooked", "apple", "cranberry", "grape", "lemon",
         "tomato", "fruitpunch", "chocolate", "strawberry", "vanilla", "caramel", "cherry", "peach", "blueberry"}
SMALL_WORDS = {"of", "and", "the", "with", "o", "a", "on", "in"}
PACKS = {"box", "carton", "bundle", "pack", "crate", "case"}
CONTAINER_NOUNS = {"box", "bag", "can", "bottle", "carton", "pack", "jar", "tin", "case"}


# What a box or a bundle holds without counting it: "Box of Canned Corn", "Bundle of Firewood".
MASS = {"Beef", "Bolognese", "Cheese", "Chili", "Cocktail", "Corn", "Firewood", "Food", "Hemp", "Milk", "Money", "Pineapple", "Soup", "Tape"}


def plural(word):
    if word in MASS or word.endswith(("s", "x", "ch", "sh")):
        return word
    if word.endswith("ato"):
        return word + "es"
    if word.endswith("y") and len(word) > 2 and word[-2] not in "aeiou":
        return word[:-1] + "ies"
    return word + "s"


# Kitchen names the words alone get wrong ("Water Pot Pasta", "Processedcheese").
KEY_NAMES = {
    "water_pot_pasta": "Pot of Water and Pasta", "water_pot_pasta_forged": "Forged Pot of Water and Pasta",
    "water_pot_rice": "Pot of Water and Rice", "water_pot_rice_forged": "Forged Pot of Water and Rice",
    "water_saucepan_pasta": "Saucepan of Water and Pasta", "water_saucepan_rice": "Saucepan of Water and Rice",
    "pasta_pot": "Pot of Pasta", "pasta_pot_forged": "Forged Pot of Pasta", "rice_pot": "Pot of Rice", "rice_pot_forged": "Forged Pot of Rice",
    "pasta_pan": "Saucepan of Pasta", "rice_pan": "Saucepan of Rice", "pot_soup_forged": "Forged Pot of Soup", "pot_stew_forged": "Forged Pot of Stew",
    "omelette": "Omelette in a Pan", "omelette_forged": "Omelette in a Forged Pan", "pan_fried_vegetables": "Pan of Fried Vegetables",
    "pan_fried_vegetables_forged": "Forged Pan of Fried Vegetables", "griddle_pan_fried_vegetables": "Griddle Pan of Fried Vegetables",
    "stew_bowl": "Bowl of Stew", "stew_bowl_clay": "Clay Bowl of Stew", "soup_bowl": "Bowl of Soup", "soup_bowl_clay": "Clay Bowl of Soup",
    "pasta_bowl": "Bowl of Pasta", "pasta_bowl_clay": "Clay Bowl of Pasta", "rice_bowl": "Bowl of Rice", "rice_bowl_clay": "Clay Bowl of Rice",
    "bean_bowl": "Bowl of Beans", "cereal_bowl": "Bowl of Cereal", "ramen_bowl": "Bowl of Ramen", "salad_clay": "Salad in a Clay Bowl",
    "fruit_salad_clay": "Fruit Salad in a Clay Bowl", "baking_tray_muffin": "Tray of Muffin Batter", "muffintray_biscuit": "Tray of Biscuit Dough",
    "muffin_tray": "Muffin Tray", "cake_batter": "Cake Batter", "cake_prep": "Cake Ready to Bake", "pie_prep": "Pie Ready to Bake",
    "pie_dough": "Pie Dough", "cookies_oatmeal_dough": "Oatmeal Cookie Dough", "cookies_shortbread_dough": "Shortbread Dough",
    "cookies_sugar_dough": "Sugar Cookie Dough", "cookies_chocolate_dough": "Chocolate Cookie Dough",
    "cookie_chocolate_chip_dough": "Chocolate Chip Cookie Dough", "cake_cheese_cake": "Cheesecake", "cake_strawberry_shortcake": "Strawberry Shortcake",
    "cake_velvet": "Red Velvet Cake", "cake_forest": "Black Forest Cake", "pie_key": "Key Lime Pie", "pie": "Slice of Pie",
    "pizza_whole": "Whole Pizza", "pizza": "Slice of Pizza", "chocolate_chips": "Chocolate Chips", "processedcheese": "Processed Cheese",
    "buns_hamburger": "Hamburger Buns", "tv_dinner": "TV Dinner", "chocolate_snack_cakes": "Chocolate Snack Cakes",
    # Traps are named for what they are, not as packaging ("Box of Traps"); small game as caught.
    "trap_box": "Box Trap", "trap_crate": "Crate Trap", "trap_cage": "Cage Trap", "trap_mouse": "Mouse Trap",
    "trap_snare": "Snare", "trap_stick": "Stick Trap", "fishing_trash": "Junk from the Water",
    "dead_bird": "Dead Bird", "dead_mouse": "Dead Mouse", "dead_mouse_pups": "Dead Mouse Pups",
    "dead_mouse_pups_skinned": "Skinned Mouse Pups", "dead_mouse_skinned": "Skinned Mouse", "dead_rabbit": "Dead Rabbit",
    "dead_rat": "Dead Rat", "dead_rat_baby": "Dead Baby Rat", "dead_rat_baby_skinned": "Skinned Baby Rat",
    "dead_rat_skinned": "Skinned Rat", "dead_squirrel": "Dead Squirrel",
    # Workshop goods named as said, not as filed.
    "bucket_large_wood": "Large Wooden Bucket", "bucket_wood": "Wooden Bucket", "earring_loop_lrg": "Large Loop Earring",
    "earring_loop_med": "Medium Loop Earring", "earring_loop_both_small": "Small Loop Earrings", "earring_loop_top_small": "Small Top Loop Earring",
    "ceramic_ingot_cast": "Ceramic Ingot Cast", "clay_jar_glazed": "Glazed Clay Jar",
}


def display_name(key, family=""):
    """A readable English name for an AFTERFALL key."""
    if key in KEY_NAMES:
        return KEY_NAMES[key]
    toks = key.split("_")
    # "nails_box" -> "Box of Nails" (not for bags, drinks or the containers themselves).
    if len(toks) > 1 and toks[-1] in PACKS and family not in ("bag", "drink", "cookware") and toks[-2] not in CONTAINER_NOUNS:
        inner = display_name("_".join(toks[:-1]), family)
        words = inner.split(" ")
        words[-1] = plural(words[-1])
        return toks[-1].capitalize() + " of " + " ".join(words)
    toks = key.split("_")
    lead = None
    for n in (3, 2, 1):
        if len(toks) > n and "_".join(toks[:n]) in LEADING:
            lead = "_".join(toks[:n])
            rest = toks[n:]
            break
    if lead is not None:
        noun = LEADING[lead]
        rest = [t for t in rest if t in FRONT] + [t for t in rest if t not in FRONT]
        words = [_word(t) for t in rest]
        if lead in ("canned", "tinned"):
            return "Canned " + " ".join(words)
        if noun and rest and set(rest) <= CONTAINER_NOUNS:
            words = [noun] + words
        elif noun and not (set(rest) & NOUNS):
            words.append(noun)
        name = " ".join(w for w in words if w)
    else:
        # Trailing modifiers after the head noun move in front ("kneepad_tactical" -> "Tactical Knee Pad").
        head = [t for t in toks if t not in FRONT]
        if head and toks and toks[0] not in FRONT and len(head) < len(toks):
            toks = [t for t in toks if t in FRONT] + head
        name = " ".join(_word(t) for t in toks)
    name = name.replace("Sun Glasses", "Sunglasses").replace("Glasses Glasses", "Glasses")
    return name.strip() or key


def _word(t):
    if t in SMALL_WORDS:
        return t
    if t in WORD:
        return WORD[t]
    if t.isdigit():
        return t
    return t[:1].upper() + t[1:]


def color_of(tokens, fallback):
    for t in tokens:
        if t in COLORS:
            return COLORS[t]
    joined = "_".join(tokens)
    for k, v in COLORS.items():
        if "_" in k and k in joined:
            return v
    return fallback
