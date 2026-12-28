"""The names on the labels: what the names made from the words of the ids are corrected to.

An id files a thing by its kind ("hatchet_bone", "bag_satchel_hide"), so `vocab.display_name` often gives its words in
the wrong order. A name here is what a shopkeeper would write on the label: natural word order, singular unless the
thing is a pair or a mass, American spelling, at most LONGEST characters, and never the same for two items. `RULES` set
right what is wrong in the same way through a whole family; `NAMES` settles the rest one by one and has the last word.
Ids, and every value made from the words of an id (the two-letter icon too), stay as they are.
"""

import re

LONGEST = 32

BREEDS = "Angus|Holstein|Simmental|Landrace"
ANIMALS = "Cow|Calf|Pig|Piglet|Sheep|Lamb|Deer|Fawn|Rabbit|Raccoon"

ALL = ()
WORN = ("clothing", "armor")
WEAPONS = ("tool", "melee_weapon")
GOODS = WORN + WEAPONS + ("bag", "cookware", "household", "salvage", "industrial_material", "fishing_hunting", "camping")
STOCK = ("industrial_material", "construction_material")

# (families, pattern, replacement), applied to the filed name one after another.
RULES = [
    # The American word for the thing.
    (ALL, r"\bBoiler Suit\b", "Coveralls"),
    (ALL, r"\bCinema\b", "Movie"),
    (ALL, r"\bCrisps\b", "Potato Chips"),
    (ALL, r"\bDungarees\b", "Overalls"),
    (ALL, r"\bJumper\b", "Sweater"),
    (ALL, r"\bMinced Meat\b", "Ground Meat"),
    (ALL, r"\bOmelette\b", "Omelet"),
    (ALL, r"\bRashers\b", "Strips"),
    (ALL, r"\bTin Opener\b", "Can Opener"),
    (ALL, r"\bTrainers\b", "Sneakers"),
    (ALL, r"\bTrousers\b", "Pants"),
    (ALL, r"\bWellies\b", "Rubber Boots"),

    # Spelling.
    (ALL, r"\bAluminium\b", "Aluminum"),
    (ALL, r"\bArmour\b", "Armor"),
    (ALL, r"\bBonnie Hat\b", "Boonie Hat"),
    (ALL, r"\bCataplasm\b", "Poultice"),
    (ALL, r"\bCats Eye\b", "Cat-Eye"),
    (ALL, r"\bChilds\b", "Children's"),
    (ALL, r"\bDouble Barrel\b", "Double-Barrel"),
    (ALL, r"\bFaun\b", "Fawn"),
    (ALL, r"\bGlass Blowing\b", "Glassblowing"),
    (ALL, r"\bGloves Gloves\b", "Gloves"),
    (ALL, r"\bHorn Rimmed\b", "Horn-Rimmed"),
    (ALL, r"\bJewellery\b", "Jewelry"),
    (ALL, r"\bLemon Grass\b", "Lemongrass"),
    (ALL, r"\bMasons\b", "Mason's"),
    (ALL, r"\bNon Fiction\b", "Nonfiction"),
    (ALL, r"\bPick Axe\b", "Pickaxe"),
    (ALL, r"\bSawnoff\b", "Sawed-Off"),
    (ALL, r"\bSheep Skin\b", "Sheepskin"),
    (ALL, r"\bWooly\b", "Woolly"),
    (ALL, r"\bWrist Watch\b", "Wristwatch"),
    (ALL, r"\b(Bar|Dumb) Bell\b", r"\1bell"),
    (WORN, r"\bSport\b", "Sports"),
    (WORN, r"\bWorkman\b", "Workman's"),
    (("armor",), r"\bFireman\b", "Fireman's"),
    (("bag",), r"\bKids\b", "Kids'"),
    (("bag",), r"^(Burglar|Dancer|Doctor|Sheriff|Survivor|Worker) Bag$", r"\1's Bag"),

    # What was done to a thing, and what it is made of, go before it.
    (ALL, r"^(.+) (Crude|Forged|Heckled|Powdered|Rippled|Scutched|Smashed|Unfired|Untreated|Whole)$", r"\2 \1"),
    (ALL, r"^(.+) No Tang$", r"Tangless \1"),
    (GOODS, r"^(?!Long Sharp|Large Club|Cowboy|Hoodie|Long Coat)(.+?) (Fawn Hide|Bone|Brass|Burlap|Flint|Garbage|Hide|Rag|Tarp)$", r"\2 \1"),
    (GOODS, r"^(?!Bucket Mace|Kettle Mace)(.+) Wood$", r"Wooden \1"),
    (WEAPONS, r"^(Long )?(.+) Stone$", r"\1Stone \2"),
    (WEAPONS, r"^(Large |Short (?!Sword))?(.+) Scrap$", r"\1Scrap \2"),
    (("clothing",), r"\bGarbage\b", "Garbage Bag"),
    (("industrial_material",), r"^Pierced (Block|Chunk|Ingot) (Iron|Steel)$", r"Pierced \2 \1"),

    # What a box, a sack or a stack holds.
    (STOCK, r"^(.+) Stack$", r"Stack of \1"),
    (STOCK, r"^(Iron|Steel) (Bar|Ingot) Mold$", r"\1 \2 in a Mold"),
    (("ammunition",), r"^(Box|Carton) of ([.\d-]+)s$", r"\1 of \2 Rounds"),
    (("food",), r"^(Dented|Mystery|Water Ration) Can Box$", r"Box of \1 Cans"),
    (("food",), r"^(.+) Pot$", r"Pot of \1"),
    (("farming",), r"^(Animal Feed|Cat Food|Compost|Dog Food) Bag$", r"Bag of \1"),
    (("farming",), r"^(Chive|Green Pea|Hop|Soybean)s (Bag Seed|Seed)$", r"\1 \2"),
    (("farming", "literature"), r"^(.+) Bag Seed$", r"Bag of \1 Seeds"),

    # Of animals.
    (("farming",), r"^Dung (.+)$", r"\1 Dung"),
    (("construction_material",), rf"^(?:({BREEDS}) )?Leather ({ANIMALS})$", r"\1 \2 Leather"),
    (("construction_material",), rf"^(?:({BREEDS}) )?Leather Fur (Small )?({ANIMALS})$", r"\2\1 \3 Hide with Fur"),
    (("construction_material",), r"\b(Sheep|Lamb) Hide with Fur$", r"\1 Hide with Wool"),
    (("animal_product",), r"^(?:Chicken|Deer|Pig|Sheep) (.+) (Head|Skull)$", r"\1 \2"),

    # Clothing and jewellery.
    (WORN, r"^Drab\b", "Olive Drab"),
    (("clothing",), rf"^({BREEDS}) Long\b", r"Long \1"),
    (("clothing",), r"^Halloween Mask (.+)$", r"\1 Halloween Mask"),
    (("clothing",), r"^Light (Long )?Crafted Denim\b", r"\1Crafted Light Denim"),
    (("clothing",), r"^Straps (.*)Bra$", r"\1Bra"),
    (("clothing",), r"\bStraps Dress$", "Strappy Dress"),
    (("clothing",), r"\bAnimal (?:Prints )?(Bra|Briefs|Underpants)$", r"Animal Print \1"),
    (("clothing",), r"\bShemagh Face Hat$", "Shemagh Face Wrap"),
    (("clothing",), r"\bShemagh Hat$", "Shemagh Head Wrap"),
    (("clothing",), r"^(.+) Dangly Earring$", r"Dangling \1 Earring"),
    (("clothing",), r"^(.+) Stone Earring$", r"\1 Earring"),
    (("clothing", "accessory"), r"\bLoop Earring", "Hoop Earring"),
    (("accessory",), r"\bRing Navel$", "Navel Ring"),
    (("accessory",), r"\bSkull Mammal\b", "Mammal Skull"),
    (("accessory",), r"\bTeeth\b", "Tooth"),
    (("accessory",), r"^(\w+) Long Necklace$", r"Long \1 Necklace"),

    # Armor.
    (("armor",), r"^Metal Scrap\b", "Scrap Metal"),
    (("armor",), r"^(Metal|Protective|Leather|Articulated) Spike\b", r"Spiked \1"),
    (("armor",), r"^Spike\b", "Spiked"),
    (("armor",), r"^Wood\b", "Wooden"),
    (("armor",), r"\bBullet Vest$", "Bulletproof Vest"),

    # Bags and cases.
    (("bag",), r"\bSchoolbag Bag$", "Schoolbag"),
    (("bag",), r"\bSatchel Cloth$", "Satchel"),
    (("bag",), r"^(First Aid Kit|Holster|Pencil Case|Rifle Case|Satchel|Shotgun Case) (.+)$", r"\2 \1"),

    # Weapons: what a club is studded, clad or wrapped with; a head on a long handle.
    (("melee_weapon",), r"\bRail Spike\b", "Railroad Spike"),
    (("melee_weapon",), r"^Nails (.+)$", r"Nail-Studded \1"),
    (("melee_weapon",), r"^(.+) Nails$", r"Nail-Studded \1"),
    (("melee_weapon",), r"^(.+) Can$", r"Tin-Clad \1"),
    (("melee_weapon",), r"^(.+) Barbed Wire$", r"Barbed Wire \1"),
    (("melee_weapon",), r"^Brake\b", "Brake Disc"),
    (("melee_weapon",), r"^(Brake Disc|Railroad Spike|Rake Head|Saw Blade) Long Handle$", r"Long-Handled \1"),
    (("melee_weapon",), r"^Guitar (.+) Neck$", r"\1 Guitar Neck"),
    (("melee_weapon",), r"^Jawbone Bovine\b", "Bovine Jawbone"),
    (("firearm",), r"^(Bolt|Lever) (Carbine|Rifle)$", r"\1-Action \2"),

    # The rest of the shelves.
    (("light_fire",), r"^(Crafted |Forged )?(Lantern|Lighter) (?!Fluid)(.+)$", r"\1\3 \2"),
    (("cookware",), r"^(Cooler|Knife) (.+)$", r"\2 \1"),
    (("cookware",), r"^Glass (Champagne|Drinking|Wine)$", r"\1 Glass"),
    (("food",), r"^(Dip|Sushi) (.+)$", r"\2 \1"),
    (("household",), r"^(?!Octopus)(.+)s Specimen$", r"\1 Specimen"),
    (("household",), r"\b(Eye|Lip)s Makeup$", r"\1 Makeup"),
    (("literature",), r"^Rich\b", "Luxury Lifestyle"),
    (("literature",), r"^(.+) Set Book$", r"\1 Book Set"),
    (("literature",), r"^(ID Card|Scratch Ticket) (.+)$", r"\2 \1"),
]


def by_rule(name, family):
    """The filed name with what is wrong through its whole family set right."""
    for families, pattern, right in RULES:
        if not families or family in families:
            name = re.sub(pattern, right, name)
    return re.sub(r" +", " ", name).strip()


def settle(item):
    """Gives a finished item its name; the description, which opens with the filed one, follows."""
    filed = item["name"]
    item["name"] = NAMES.get(item["id"]) or by_rule(filed, item["family"])
    item["description"] = item["description"].replace(filed + ".", item["name"] + ".", 1)
    if len(item["name"]) > LONGEST:
        raise ValueError(f"'{item['id']}': '{item['name']}' is too long for a label ({len(item['name'])} characters, at most {LONGEST})")


def check(items):
    """No two items share a name (however it is written), and no line of the table is for an item that is gone."""
    seen = {}
    for item in items:
        other = seen.setdefault(item["name"].lower(), item["id"])
        if other != item["id"]:
            raise ValueError(f"'{other}' and '{item['id']}' are both called '{item['name']}': say what sets them apart in names.py")
    gone = sorted(set(NAMES) - {item["id"] for item in items})
    if gone:
        raise ValueError(f"names.py names items that do not exist: {gone}")


# The names that follow no rule, by family.
NAMES = {
    # Accessory.
    "belly_button_dangle": "Dangling Navel Ring", "belly_button_dangle_diamond": "Dangling Diamond Navel Ring",
    "belly_button_dangle_ruby": "Dangling Ruby Navel Ring", "belly_button_stud": "Navel Stud", "belly_button_stud_diamond": "Diamond Navel Stud",
    "earring_loop_top_small": "Small Upper-Ear Hoop Earring", "glasses_3d_glasses": "3D Glasses", "glasses_aviators": "Aviator Glasses",
    "glasses_cosmetic_moon": "Cosmetic Half-Moon Glasses", "glasses_eyepatch": "Eye Patch", "glasses_groucho": "Fake Nose Glasses",
    "glasses_moon": "Half-Moon Glasses", "glasses_prescription_aviators": "Prescription Aviator Glasses",
    "glasses_round_holo_skulls": "Round Holographic Skull Glasses", "glasses_venetian": "Shutter Shades", "glasses_wave": "New Wave Glasses",
    "holster_ankle": "Ankle Holster", "necklace_boar_tusk_multi": "Necklace of Boar Tusks", "necklace_skull_long_small": "Long Small-Skull Necklace",
    "necklace_skull_mammal_multi": "Necklace of Mammal Skulls", "necklace_skull_mammal_multi_long": "Long Necklace of Mammal Skulls",
    "necklace_skull_multi_long_small": "Long Necklace of Small Skulls", "necklace_skull_multi_small": "Necklace of Small Skulls",
    "necklace_skull_small": "Small-Skull Necklace", "ring_finger": "Gold Ring", "ring_finger_diamond": "Diamond Ring",
    "ring_finger_ruby": "Ruby Ring", "ring_finger_signet": "Signet Ring", "ring_middle_finger_diamond": "Middle Finger Diamond Ring",
    "ring_middle_finger_ruby": "Middle Finger Ruby Ring", "wrist_watch_digital_dress": "Digital Dress Watch",
    # Animal product.
    "dapple_deer_hide": "Dappled Deer Hide", "hematite_large": "Large Hematite Chunk", "malachite_large": "Large Malachite Chunk",
    "rabbit_head_tail_cotton": "Cottontail Rabbit Head", "rabbit_kitten_head_tail_cotton": "Cottontail Rabbit Kitten Head",
    "sharp_fragment_bone": "Sharp Bone Fragment",
    # Armor.
    "chainmail_hand": "Chainmail Glove", "cuirass_magazine": "Magazine Cuirass", "gloves_armour_metal_scrap": "Scrap Metal Armor Gloves",
    "gorget_wrap_leather": "Wrapped Leather Gorget", "greave_magazine": "Magazine Greave", "greave_scrap": "Scrap Metal Greave",
    "greave_spike_scrap": "Spiked Scrap Metal Greave", "hat_boxing": "Boxing Headgear", "hat_builders_respirator": "Builder's Respirator",
    "hat_crash_helmet_stars": "Crash Helmet with Stars", "hat_fireman": "Fireman's Helmet", "hat_hard_hat_miner": "Miner's Hard Hat",
    "hat_helmet": "Flight Helmet", "hat_helmet_metal_scrap": "Scrap Metal Helmet", "hat_hockey_mask_metal_scrap": "Scrap Metal Hockey Mask",
    "hat_mask": "Military Protective Mask", "hat_swat": "SWAT Helmet", "shin_knee_guard": "Shin Guard",
    "shinpad_hockey_goalie": "Hockey Goalie Shin Pad", "shoulderpad_articulated_metal": "Articulated Metal Shoulder Pad",
    "shoulderpad_football": "Single Football Shoulder Pad", "shoulderpad_spike_metal_scrap": "Spiked Scrap Metal Shoulder Pad",
    "shoulderpads_football": "Football Shoulder Pads", "shoulderpads_football_top": "Outer Football Shoulder Pads",
    "shoulderpads_football_top_spiked": "Spiked Outer Football Pads", "shoulderpads_ice_hockey": "Ice Hockey Shoulder Pads",
    "shoulderpads_ice_hockey_top": "Outer Ice Hockey Shoulder Pads", "thigh_artic_metal": "Articulated Metal Thigh Guard",
    "thigh_magazine": "Magazine Thigh Guard", "thigh_spike_scrap_metal": "Spiked Scrap Metal Thigh Guard", "tie_bow_tie": "Bow Tie",
    "vambrace_magazine": "Magazine Vambrace", "vambrace_scrap": "Scrap Metal Vambrace", "vambrace_spike_scrap": "Spiked Scrap Metal Vambrace",
    "vest": "Hunting Vest", "vest_catcher_vest": "Baseball Catcher's Vest", "vest_foreman": "Foreman's Vest", "vest_high_viz": "High-Visibility Vest",
    "vest_rodents_leather_iron": "Leather Biker Club Vest", "vest_veteran_leather": "Veteran's Leather Vest",
    # Bag.
    "ammo_strap_bullets": "Bullet Bandolier", "ammo_strap_shells": "Shotgun Shell Bandolier", "bag_ammo_box_9mm": "9 mm Ammo Box",
    "bag_ammo_box_mixed": "Mixed Ammo Box", "bag_ammo_box_shotgun_shells": "Shotgun Shell Ammo Box", "bag_dead_mice": "Bag for Dead Mice",
    "bag_dead_rats": "Bag for Dead Rats", "bag_dead_roaches": "Bag for Dead Roaches", "bag_food_canned": "Canned Food Bag",
    "bag_food_snacks": "Snack Food Bag", "bag_framepack_crafted_large": "Large Crafted Frame Backpack",
    "bag_framepack_crafted_small": "Small Crafted Frame Backpack", "bag_framepack_large_crafted": "Large Tan Crafted Frame Backpack",
    "bag_framepack_tarp_large": "Large Tarp Frame Backpack", "bag_framepack_tarp_small": "Small Tarp Frame Backpack",
    "bag_golf_bag_melee": "Melee Weapon Golf Bag", "bag_hiking_bag_travel_big": "Big Travel Hiking Bag", "bag_janitor_toolbox": "Janitor's Toolbox",
    "bag_laundry_hospital": "Hospital Laundry Bag", "bag_protective_case_armorer_small": "Small Armorer's Case",
    "bag_protective_case_bulky": "Bulky Protective Case", "bag_protective_case_bulky_ammo": "Bulky Ammo Case",
    "bag_protective_case_bulky_ammo_9mm": "Bulky 9 mm Ammo Case", "bag_protective_case_bulky_ammo_shotgun_shells": "Bulky Shotgun Shell Case",
    "bag_protective_case_bulky_audio": "Bulky Audio Equipment Case", "bag_protective_case_bulky_ham_radio": "Bulky Ham Radio Case",
    "bag_protective_case_bulky_hazard": "Bulky Hazmat Case", "bag_protective_case_bulky_military": "Bulky Military Protective Case",
    "bag_protective_case_bulky_military_ham_radio": "Bulky Military Ham Radio Case", "bag_protective_case_bulky_scba": "Bulky SCBA Case",
    "bag_protective_case_bulky_survivalist": "Bulky Survivalist's Case", "bag_protective_case_electronics_small": "Small Electronics Case",
    "bag_protective_case_first_aid_small": "Small First Aid Case", "bag_protective_case_key_cutting_small": "Small Key-Cutting Case",
    "bag_protective_case_military": "Military Protective Case", "bag_protective_case_military_first_aid_small": "Small Military First Aid Case",
    "bag_protective_case_military_medical": "Military Medical Case", "bag_protective_case_military_pistol_small": "Small Military Pistol Case",
    "bag_protective_case_military_small": "Small Military Protective Case", "bag_protective_case_military_tools": "Military Tool Case",
    "bag_protective_case_military_walkie_talkie_small": "Military Walkie-Talkie Case", "bag_protective_case_pistol_small": "Small Pistol Case",
    "bag_protective_case_revolver_small": "Small Revolver Case", "bag_protective_case_small": "Small Protective Case",
    "bag_protective_case_survivalist": "Survivalist's Case", "bag_protective_case_survivalist_small": "Small Survivalist's Case",
    "bag_protective_case_tools": "Tool Case", "bag_protective_case_walkie_talkie_police_small": "Police Walkie-Talkie Case",
    "bag_protective_case_walkie_talkie_small": "Walkie-Talkie Case", "bag_rifle_case": "Black Rifle Case",
    "bag_schoolbag_patches": "Schoolbag with Patches", "bag_shotgun_case": "Brown Shotgun Case", "bag_shotgun_dbl_bag": "Double-Barrel Shotgun Bag",
    "bag_shotgun_dbl_bag_sawnoff": "Sawed-Off Double-Barrel Bag", "briefcase_money": "Money Briefcase", "canteen_cowboy": "Cowboy Canteen",
    "cigar_box_keepsakes": "Keepsake Cigar Box", "cookie_jar_bear": "Bear Cookie Jar", "first_aid_kit_pro": "Professional First Aid Kit",
    "grocery_bag_gourmet": "Gourmet Grocery Bag", "hollow_book_handgun": "Hollow Book for a Handgun", "hollow_book_kids": "Hollow Kids' Book",
    "hollow_book_prison": "Hollow Prison Book", "hollow_book_valuables": "Hollow Book for Valuables",
    "hollow_book_whiskey": "Hollow Book for Whiskey", "key_ring_dealer": "Car Dealer Key Ring", "key_ring_duck_rubber": "Rubber Duck Key Ring",
    "key_ring_rabbit_foot": "Rabbit's Foot Key Ring", "key_ring_west_maple": "Maple Leaf Key Ring",
    "makeup_case_professional": "Professional Makeup Case", "photo_album": "Photo Album", "plasticbag_bags": "Plastic Bag for Bags",
    "plasticbag_clothing": "Plastic Bag for Clothes", "takeout_box_chinese": "Chinese Takeout Box", "takeout_box_styrofoam": "Foam Takeout Box",
    "tool_roll_fabric": "Fabric Tool Roll", "toolbox_mechanic": "Mechanic's Toolbox", "tote_bags": "Tote for Bags",
    "tote_clothing": "Tote for Clothes",
    # Camping.
    "sleeping_bag_high_quality": "High-Quality Sleeping Bag",
    # Clothing.
    "apron_ice": "Ice Cream Shop Apron", "bikini_pattern": "Patterned Bikini", "boilersuit_flying": "Flight Suit",
    "boilersuit_prisoner": "Prison Jumpsuit", "boob_tube": "Tube Top", "boob_tube_small": "Small Tube Top", "boxers_hearts": "Heart Print Boxers",
    "bra_strapless_spots": "Strapless Spotted Bra", "briefs_trunks_small": "Trunk Briefs",
    "dress_deer_strapless_small_hide": "Small Strapless Deer Hide Dress", "dress_negligee_satin": "Satin Negligee",
    "dress_strapless_small_garbage": "Strapless Garbage Bag Dress", "earring_stud": "Stud Earring", "gloves_women_gloves_long": "Long Women's Gloves",
    "gloves_wrap_burlap": "Burlap Wrap Gloves", "gloves_wrap_tarp": "Tarp Wrap Gloves", "hat_antlers": "Antler Headband",
    "hat_army_wwii": "WWII Army Hat", "hat_balaclava_face": "Open-Face Balaclava", "hat_bandana_tied": "Tied Bandana",
    "hat_baseball_cap_fire_dept": "Fire Department Baseball Cap", "hat_baseball_cap_transit": "Transit Baseball Cap", "hat_beany": "Beanie",
    "hat_bonnie_hat_tiger_stripe": "Tiger Stripe Boonie Hat", "hat_cowboy": "Cowboy Hat", "hat_cowboy_angus": "Angus Hide Cowboy Hat",
    "hat_cowboy_cow_hide": "Cow Hide Cowboy Hat", "hat_cowboy_holstein": "Holstein Hide Cowboy Hat", "hat_cowboy_plastic": "Plastic Cowboy Hat",
    "hat_cowboy_simmental": "Simmental Hide Cowboy Hat", "hat_ear_muff_protectors": "Protective Ear Muffs", "hat_fast_food": "Fast-Food Hat",
    "hat_fast_food_ice": "Ice Cream Shop Hat",
    "hat_fisherman_rain_hat": "Fisherman's Rain Hat",
    "hat_foil_hat_tin": "Tin Foil Hat", "hat_head_mirror_down": "Head Mirror (Down)", "hat_head_mirror_up": "Head Mirror (Up)",
    "hat_party_hat_stars": "Party Hat with Stars", "hat_peaked_cap_yacht": "Yachting Cap", "hat_rag_bandana_tied": "Tied Rag Bandana",
    "hat_shemagh_burlap": "Burlap Shemagh Head Wrap", "hat_shemagh_face_burlap": "Burlap Shemagh Face Wrap", "hat_stovepipe": "Stovepipe Hat",
    "hat_stovepipe_patriot": "Patriotic Stovepipe Hat", "hat_strip_tied_leather": "Leather Strip Headband",
    "hat_winter_hat_sheep_skin": "Sheepskin Winter Hat", "hoodie_down": "Hoodie (Hood Down)", "hoodie_down_hide": "Hide Hoodie (Hood Down)",
    "hoodie_up": "Hoodie (Hood Up)", "hoodie_up_hide": "Hide Hoodie (Hood Up)", "jacket_army_drab": "Olive Drab Army Jacket",
    "jacket_army_tiger_stripe": "Tiger Stripe Army Jacket", "jacket_doctor_long": "Doctor's Coat", "jacket_padded": "Padded Jacket (Hood Up)",
    "jacket_padded_down": "Padded Jacket (Hood Down)", "jacket_rodent_leather_iron": "Leather Biker Jacket", "jacket_track_suit": "Track Suit Jacket",
    "jumper_diamond": "Diamond Pattern Sweater", "jumper_neck": "V-Neck Sweater", "jumper_polo_neck": "Turtleneck Sweater",
    "jumper_tank_top": "Sweater Vest", "jumper_tank_top_diamond": "Diamond Pattern Sweater Vest", "long_coat_bathrobe": "Bathrobe",
    "long_coat_hide": "Long Hide Coat",
    "long_johns_bottoms": "Long John Bottoms", "long_johns_bottoms_crafted_burlap": "Crafted Burlap Long John Bottoms",
    "long_johns_bottoms_crafted_cotton": "Crafted Cotton Long John Bottoms", "long_johns_crafted_burlap": "Crafted Burlap Long Johns",
    "long_johns_crafted_cotton": "Crafted Cotton Long Johns", "poncho": "Poncho (Hood Up)",
    "poncho_bag_down_garbage": "Garbage Bag Poncho (Hood Down)", "poncho_bag_garbage": "Garbage Bag Poncho (Hood Up)",
    "poncho_down": "Poncho (Hood Down)", "poncho_down_tarp": "Tarp Poncho (Hood Down)", "poncho_tarp": "Tarp Poncho (Hood Up)",
    "scarf_stripe": "Striped Scarf", "shemagh_scarf_face": "Shemagh Face Scarf", "shirt_crop_top_no_arm": "Sleeveless Crop Top",
    "shirt_formal_sleeve_short": "Short-Sleeve Formal Shirt", "shirt_no_sleeves_crafted_burlap": "Sleeveless Crafted Burlap Shirt",
    "shirt_no_sleeves_crafted_cotton": "Sleeveless Crafted Cotton Shirt", "shirt_no_sleeves_crafted_denim": "Sleeveless Crafted Denim Shirt",
    "shirt_no_sleeves_light_crafted_denim": "Sleeveless Light Denim Shirt", "shirt_officer": "Officer's Shirt", "shirt_priest": "Priest's Shirt",
    "shoes_cowboy_boots_snake_skin": "Snakeskin Cowboy Boots",
    "shoes_flip_flop": "Flip-Flops", "shoes_footwear_crude_leather": "Crude Leather Shoes", "shoes_trainer": "Brown Sneakers",
    "shoes_wrap_burlap": "Burlap Wrap Shoes", "shoes_wrap_tarp": "Tarp Wrap Shoes", "shorts_drab_long": "Long Olive Drab Shorts",
    "shorts_sport_long": "Long Sports Shorts", "shorts_sport_short": "Short Sports Shorts", "socks_leg_warmers": "Leg Warmers",
    "stockings_semi_trans": "Semi-Sheer Stockings", "stockings_trans": "Sheer Stockings", "tights_semi_trans": "Semi-Sheer Tights",
    "tights_trans": "Sheer Tights", "trousers_jean_baggy": "Baggy Jeans", "trousers_jean_baggy_punk": "Baggy Punk Jeans",
    "trousers_leather_crafted": "Crafted Leather Pants", "trousers_suit": "Suit Pants", "trousers_track_suit": "Track Suit Pants",
    "tshirt_band_stone": "Gray Band T-Shirt", "tshirt_metal": "Heavy Metal T-Shirt", "tshirt_polo": "Polo Shirt", "tshirt_print": "Printed T-Shirt",
    "tshirt_profession_fireman": "Fire Department T-Shirt", "tshirt_profession_fireman_red": "Red Fire Department T-Shirt",
    "tshirt_profession_police": "Police Department T-Shirt", "tshirt_profession_ranger": "Ranger Station T-Shirt",
    "tshirt_profession_veteran": "Veteran T-Shirt", "tshirt_sleeve_long": "Long-Sleeve T-Shirt",
    "tshirt_sleeve_super_color_long": "Long-Sleeve Multicolor T-Shirt",
    "tshirt_super_color": "Multicolor T-Shirt", "underpants_spots": "Spotted Underpants", "vest_waistcoat": "Suit Vest",
    # Construction material.
    "adhesive_tape_box": "Box of Clear Tape", "brain": "Brain for Tanning", "ceramic_crucible_iron": "Ceramic Crucible with Iron",
    "ceramic_crucible_small_iron": "Small Crucible with Iron", "ceramic_crucible_small_steel": "Small Crucible with Steel",
    "ceramic_crucible_steel": "Ceramic Crucible with Steel", "ceramic_mortar_and_pestle_unfired": "Unfired Mortar and Pestle",
    "cheese_cloth": "Cheesecloth", "cow_angus_leather_fur_small": "Small Angus Hide with Fur",
    "cow_holstein_leather_fur_small": "Small Holstein Hide with Fur", "cow_simmental_leather_fur_small": "Small Simmental Hide with Fur",
    "duct_tape_box": "Box of Duct Tape", "firewood_bundle": "Bundle of Firewood", "hemp": "Raw Hemp Fiber", "lantern_glass": "Lantern Glass",
    "leather_crude": "Crude Leather Piece", "leather_crude_large": "Large Crude Leather Piece", "leather_crude_small": "Small Crude Leather Piece",
    "log_stacks": "Stack of Logs", "paint": "Sage-Green Paint", "paint_light": "Cream Paint",
    "ripped_sheets_sterilized_bundle": "Bundle of Sterile Ripped Sheets", "sheet": "Bed Sheet", "thread_aramid": "Aramid Thread",
    "thread_sinew": "Sinew Thread", "wooden_bar_cast_mold": "Wooden Bar Mold", "wooden_ingot_cast_mold": "Wooden Ingot Mold",
    # Cookware.
    "beer": "Jar of Beer", "beer_can_pack": "Beer Can Carton", "beer_pack": "Six-Pack of Beer", "bucket_carved": "Carved Bucket",
    "bucket_carved_cement_clay": "Carved Bucket of Clay Cement", "bucket_carved_concrete": "Carved Bucket of Concrete",
    "bucket_cement_clay": "Bucket of Clay Cement", "bucket_concrete": "Bucket of Concrete", "dull_knife_bone": "Dull Bone Knife",
    "fountain_cup_water": "Fountain Water Cup", "mugl": "White Mug", "p38": "P-38 Can Opener", "timer": "Kitchen Timer",
    # Drink.
    "curacao": "Curaçao", "fudge_ice_pop": "Fudge Soda", "hot_drink": "Mug of Coffee", "hot_drink_clay": "Clay Mug of Coffee",
    "hot_drink_metal": "Metal Mug of Coffee",
    "hot_drink_tea": "Mug of Tea", "hot_drink_tea_ceramic": "Ceramic Mug of Tea", "hot_drink_tumbler": "Tumbler of Coffee", "juice": "Orange Juice",
    "juice_box": "Orange Juice Box", "juice_box_apple": "Apple Juice Box", "juice_box_fruitpunch": "Fruit Punch Juice Box",
    "juice_fruitpunch": "Fruit Punch", "milk_chocolate_personalsized": "Small Chocolate Milk Carton", "milk_personalsized": "Small Milk Carton",
    "pop": "Blue Soda Can", "pop_bottle_rare": "Vintage Soda Bottle", "soda_can": "Yellow Soda Can", "wine_box": "Wine Carton",
    "wine_screwtop": "Screw-Top Wine",
    # Electronics.
    "receiver": "Signal Receiver", "remote": "TV Remote",
    # Farming.
    "dogfood": "Canned Dog Food", "gardening_spray": "Empty Garden Sprayer", "gardening_spray_aphids": "Aphid Garden Spray",
    "gardening_spray_cigarettes": "Tobacco Garden Spray", "gardening_spray_milk": "Milk Garden Spray", "seed_paste_bowl": "Bowl of Seed Paste",
    "sunflower_seeds": "Sunflower Seed",
    # Firearm.
    "revolver_long": "Long-Barreled Revolver", "revolver_short": "Short-Barreled Revolver", "semi_auto_rifle": "Semi-Automatic Rifle",
    # Fishing hunting.
    "broken_fishing_net": "Broken Fishing Net", "fishing_rod_break": "Broken Fishing Rod",
    # Food.
    "bagel_poppy": "Poppy Seed Bagel", "beauty_berry": "Beautyberry", "berry_poison_ivy": "Poison Ivy Berry", "buns_hotdog": "Hot Dog Buns",
    "candied_apple": "Candied Apple",
    "candy_caramels": "Caramel Candy", "candy_corn": "Candy Corn", "candy_drops": "Candy Drops", "candy_package": "Pack of Candy",
    "canned_bell_pepper": "Canned Bell Peppers", "canned_bolognese_box": "Box of Canned Bolognese", "canned_chili_box": "Box of Canned Chili",
    "canned_corn_box": "Box of Canned Corn", "canned_corned_beef_box": "Box of Canned Corned Beef",
    "canned_fruit_cocktail_box": "Box of Canned Fruit Cocktail", "canned_leek": "Canned Leeks", "canned_milk_box": "Box of Canned Milk",
    "canned_mushroom_soup_box": "Box of Canned Mushroom Soup", "canned_pineapple_box": "Box of Canned Pineapple", "canned_potato": "Canned Potatoes",
    "canned_potato_box": "Box of Canned Potatoes", "canned_radish": "Canned Radishes", "canned_tomato": "Canned Tomatoes",
    "canned_tomato_box": "Box of Canned Tomatoes", "carrots": "Carrot", "chocolate_candy": "Chocolate Candy",
    "chocolate_covered_coffee_beans": "Chocolate-Covered Coffee Beans", "chocolate_peanut_cups": "Chocolate Peanut Butter Cups",
    "chocolate_twin": "Twin Chocolate Bar", "cone": "Empty Ice Cream Cone", "cone_icecream": "Ice Cream Cone",
    "cone_icecream_toppings": "Ice Cream Cone with Toppings", "cookie_chocolate_chip": "Chocolate Chip Cookies", "cookie_jelly": "Jelly Cookies",
    "cream_ice_pop": "Cream Ice Pop", "danish": "Danish Pastry", "dogfood_box": "Box of Canned Dog Food", "four_leaf_clover": "Four-Leaf Clover",
    "fries": "Fast-Food Fries", "hemp_bundle": "Bundle of Hemp", "jam_fruit": "Fruit Jam", "jam_marmalade": "Marmalade",
    "macandcheese_box": "Box of Mac and Cheese", "meat_steam_bun": "Steamed Meat Bun", "mint_herb": "Mint Leaves",
    "mushrooms_button": "Button Mushrooms", "oil": "Olive Oil", "oil_vegetable": "Vegetable Oil", "pepper": "Black Pepper",
    "pepper_habanero": "Habanero Pepper",
    "pepper_jalapeno": "Jalapeño Pepper", "peppermint": "Peppermint Candy", "popsicle": "Ice Pop", "seasoning_chives": "Chive Seasoning",
    "seasoning_salt": "Seasoning Salt",
    "smore": "S'more", "sno_globes": "Snowball Snack Cakes", "sour": "Sour Cream", "squid_calamari": "Calamari",
    "sugar_beet_sugar_pot": "Pot of Beet Sugar", "tinned_beans": "Canned Baked Beans", "tinned_beans_box": "Box of Canned Baked Beans",
    "tinned_soup_box": "Box of Canned Soup", "tuna_tin": "Canned Tuna", "tuna_tin_box": "Box of Canned Tuna", "winter_berry": "Winterberry",
    "yoghurt": "Yogurt",
    # Furniture.
    "carved_dresser": "Dark Carved Dresser", "chestnut_tallboy": "Chestnut Highboy", "cloakroom_basin": "Powder Room Sink", "curtains": "Pleated Curtains", "elements_poster": "Periodic Table Poster",
    "drinks_machine": "Soda Machine", "extractor_hood": "Range Hood", "extractor_hood": "Range Hood", "extractor_hood": "Range Hood", "large_striped_flag": "Large Striped Flag", "larder_fridge": "Single-Door Fridge",
    "round_bin": "Round Trash Can", "seascape_painting": "Seascape Painting", "still_life_painting": "Still Life Painting",
    "street_bin": "Street Trash Can", "striped_flag": "Striped Flag", "wheelie_bin": "Wheeled Trash Can",
    "wide_drinks_machine": "Wide Soda Machine",
    # Household.
    "big": "Large Raccoon Plush", "birdie": "Badminton Birdie", "christmas_hanging": "Hanging Christmas Decoration", "dog_tag_pet": "Pet Tag",
    "drumstick": "Drumstick", "frog": "Toy Frog", "frog_scrubber": "Frog-Shaped Pot Scrubber", "hairdye_common": "Red Hair Dye",
    "hairdye_rare": "Brown Hair Dye",
    "hairdye_uncommon": "Blue Hair Dye", "hominid_skull_partial": "Partial Hominid Skull", "makeup": "Camo Makeup",
    "makeup_brave_heart": "Warrior Face Makeup", "makeup_eyes_shadow": "Jar of Eyeshadow", "makeup_eyes_shadow_light": "Jar of Light Eyeshadow",
    "makeup_eyeshadow": "Eyeshadow Compact", "makeup_stripes": "Face Stripe Makeup", "pillow_happyface": "Happy Face Pillow",
    "pillow_heart": "Heart Pillow", "pillow_star": "Star Pillow", "plushabug": "Bug Plush", "premium_fishing_line": "Premium Fishing Line",
    "scissors_blunt": "Blunt Scissors", "smoking_pipe": "Clay Smoking Pipe", "specimen_butterflies": "Butterfly Specimen",
    "tarot_card_deck": "Deck of Tarot Cards", "toy": "Raccoon Plush",
    "toy_bear_crafted_burlap": "Crafted Burlap Toy Bear",
    # Industrial material.
    "ceramic_crucible_small": "Small Ceramic Crucible", "ceramic_crucible_unfired_small": "Small Unfired Ceramic Crucible",
    "ceramic_ingot_cast": "Ceramic Ingot Mold", "ceramic_ingot_cast_unfired": "Unfired Ceramic Ingot Mold",
    "coke": "Foundry Coke", "crude_sword_blade_no_tang_short": "Tangless Crude Short Sword Blade",
    "crude_sword_blade_short": "Crude Short Sword Blade",
    "scrap_metal_industrial": "Industrial Scrap Metal", "small_bar": "Small Metal Bar", "small_sheet_metal": "Small Metal Sheet",
    "smoking_pipe_unfired": "Unfired Clay Smoking Pipe", "spear_head": "Spearhead", "spear_head_long": "Long Spearhead",
    "sword_shard_scrap": "Scrap Sword Shard",
    # Light fire.
    "blow_torch": "Blowtorch", "flash_light_angle_head": "Angle-Head Flashlight", "flash_light_angle_head_army": "Army Angle-Head Flashlight",
    "hand_torch": "Flashlight", "pen_light": "Penlight",
    # Literature.
    "book": "Hardcover Book", "book_blacksmith": "Blacksmithing Book", "book_blacksmith_set": "Blacksmithing Book Set",
    "book_electrician": "Electrical Book", "book_electrician_set": "Electrical Book Set", "book_mechanic": "Mechanics Book",
    "book_school_textbook": "School Textbook", "bs_tools_schematic": "Blacksmith Tools Schematic", "business_card_personal": "Personal Business Card",
    "card_lunar_year": "Lunar New Year Card", "card_st_patrick": "St. Patrick's Day Card", "catalog": "Catalog", "clipping": "Recipe Clipping",
    "comic_book_retail": "New Comic Book", "doodle_kids": "Kid's Doodle", "engineer_magazine": "Engineering Magazine",
    "explosive_schematic": "Explosives Schematic", "glamour_magazine": "Pin-Up Magazine", "key_mag": "Locksmithing Magazine",
    "letter_handwritten": "Handwritten Letter", "magazine": "General-Interest Magazine", "magazine_firearm": "Gun Enthusiast Magazine",
    "magazine_teens": "Teen Magazine", "mechanic_mag": "Mechanics Magazine", "paperback_age": "New Age Paperback",
    "paperback_bible": "Paperback Bible", "paperback_play": "Stage Play Paperback", "paperback_poor": "Pulp Paperback",
    "paperback_self_help": "Self-Help Paperback", "paperback_teens": "Teen Paperback", "photo_book": "Photo Book", "photo_very": "Very Old Photo",
    "scratch_ticket_loser": "Losing Scratch Ticket", "scratch_ticket_winner": "Winning Scratch Ticket", "sewing": "Sewing Pattern",
    "sheet_paper": "Sheet of Paper", "tv_magazine": "TV Magazine", "weapon_mag": "Weapon-Making Magazine",
    # Medical.
    "alcohol_bandage": "Alcohol-Soaked Bandage", "alcohol_ripped_sheets": "Alcohol-Soaked Ripped Sheets",
    "alcoholed_balls_cotton": "Alcohol-Soaked Cotton Balls", "mortar_pestle": "Stone Mortar and Pestle", "plantain": "Broadleaf Plantain",
    "sleeping_painkillers": "Sleeping Pills",
    # Melee weapon.
    "axe_cleaver_scrap": "Scrap Cleaver Axe", "axe_sawblade": "Saw Blade Axe", "axe_sawblade_hatchet": "Saw Blade Hatchet",
    "axe_stone": "Two-Handed Stone Axe", "baseball_bat_bolts_metal": "Bolt-Studded Metal Baseball Bat",
    "baseball_bat_sawblade_metal": "Saw Blade Metal Baseball Bat", "baseball_bat_sheet_scrap": "Scrap-Clad Baseball Bat", "branch": "Broken Branch",
    "branch_nails": "Nail-Studded Broken Branch", "broom_twig": "Twig Broom", "bucket_mace_metal": "Metal-Handled Bucket Mace",
    "bucket_mace_wood": "Wood-Handled Bucket Mace", "canoe_paddle_x": "Double-Bladed Canoe Paddle", "crude_sword_short": "Crude Short Sword",
    "cudgel_bone": "Bone-Studded Cudgel", "cudgel_sheet_scrap": "Scrap-Clad Cudgel", "cudgel_spike": "Spiked Cudgel", "handle": "Wooden Handle",
    "kettle_mace_metal": "Metal-Handled Kettle Mace", "kettle_mace_wood": "Wood-Handled Kettle Mace", "knife_butterfly": "Butterfly Knife",
    "la_crosse_stick": "Lacrosse Stick", "large_club_bone": "Large Bone Club", "large_club_bone_spiked": "Large Spiked Bone Club",
    "long_club_spiked": "Long Spiked Club", "metal_pipe_railspike": "Railroad Spike Metal Pipe", "pen": "Black Pen",
    "pen_multi_color": "Multicolor Pen",
    "plank_saw": "Handsaw Plank", "spear_fire_hardened_crafted": "Fire-Hardened Spear", "spear_knife_scrap": "Scrap Knife Spear",
    "spiked_bat_short": "Spiked Short Bat", "switch_knife": "Switchblade", "table_leg_chain": "Chain-Wrapped Table Leg",
    "tree_branch_bone": "Bone-Studded Branch",
    # Salvage.
    "card_deck": "Deck of Cards", "checker_board": "Checkerboard", "chess": "Chess Set", "dog_tag_pet_blank": "Blank Pet Tag",
    "frame": "Picture Frame", "money_bundle": "Bundle of Money", "pipe": "Tobacco Pipe", "straw": "Drinking Straw",
    # Tool.
    "blacksmith_anvil_assembled": "Mounted Blacksmith Anvil", "brush": "Painter's Brush", "clay_bench_vise_parts_mold_crude": "Clay Bench Vise Mold",
    "clay_bench_vise_parts_mold_unfired_crude": "Unfired Clay Bench Vise Mold", "clay_blacksmith_anvil_mold_unfired": "Unfired Blacksmith Anvil Mold",
    "clay_tool": "Clay Modeling Tool", "clay_tool_carved": "Carved Clay Modeling Tool", "compass_geometry": "Geometry Compass",
    "crude_tongs_wooden": "Crude Wooden Tongs", "heavy_chain_hook": "Heavy Chain with Hook", "knife_pocket": "Pocket Knife",
    "sheet_snips_metal": "Sheet Metal Snips", "vise_grips": "Locking Pliers", "wooden_bench_vise_parts_mold_crude": "Wooden Bench Vise Mold",
    # Vehicle part.
    "jack": "Car Jack",
    # Weapon part.
    "choke_tube_improved": "Improved Choke Tube", "gun_light": "Gun Light", "laser": "Laser Sight", "red_dot": "Red Dot Sight",
}
