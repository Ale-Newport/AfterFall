"""AFTERFALL's classification of reference item ids into families, concepts and variant tokens.

Rules only: every decision is made from the id, the reference's item type and display
category, its tags and (for clothing) its body location. See census.py.
"""
import re
from collections import namedtuple

Classified = namedtuple('Classified', 'family subfamily concept tokens states scope')

# ----------------------------------------------------------------------------- variant vocabulary

COLORS = set('''black white red blue green yellow orange purple pink brown grey gray beige tan navy navyblue darkblue
lightblue darkgreen lightgreen lime olive olivedrab khaki cream gold silver teal cyan maroon burgundy turquoise violet
magenta lightbrown darkbrown browndark brownlight brownred redblack blackred whiteblack blackwhite bluewhite whiteblue
greenwhite redwhite whitered yellowblack darkgrey lightgrey charcoal ivory mint salmon peach coral bronze copper'''.split())
PATTERNS = set('''camo camouflage desert urban woodland tigerstripe milius hunting huntingcamo plaid striped stripes
spotted floral checkered checker tint tinted texture random print pattern hawaiian argyle tartan leopard zebra
polkadot paisley tiedye ghillie flannel'''.split())
MATERIALS = set('''wood wooden stone iron steel metal copper golden silvered glass plastic clay ceramic leather hide
deerhide faunhide denim denimblack denimlight cotton burlap garbage tarp wool fur rubber aluminum aluminium brass
tin forged bone paper cardboard cloth fabric nylon silk satin linen canvas scrap scrapmetal sheetmetal titanium
porcelain wicker straw kevlar'''.split())
SIZES = set('''small large big medium mini long short knees normal tall huge little tiny thick thin wide narrow
shortsleeve longsleeve sleeveless full half quarter single double triple'''.split())
STATES = set('''open opened empty filled sealed rotten cooked burnt burned broken dirty wet dry dried raw frozen
sliced slice slices worn damaged repaired clean bloody blood used unused new old lit unlit on off triggered
loaded unloaded peeled chopped minced'''.split())
CRAFT = set('''crafted forged improvised makeshift homemade handmade spiked nailed reinforced sawnoff sawedoff
modified primitive crude'''.split())
GENDER = set('male female m f'.split())
SIDES = set('left right l r front back reverse'.split())

PACKS = set('box carton pack crate case bundle sixpack'.split())

AXES = [('color', COLORS), ('pattern', PATTERNS), ('material', MATERIALS), ('size', SIZES), ('state', STATES),
        ('make', CRAFT), ('fit', GENDER), ('side', SIDES)]


def camel_split(s):
    s = re.sub(r'([a-z0-9])([A-Z])', r'\1 \2', s)
    s = re.sub(r'([A-Z]+)([A-Z][a-z])', r'\1 \2', s)
    return [t for t in re.split(r'[\s_]+', s) if t]


def tokens_of(name):
    """Splits an id into (concept words, variant tokens)."""
    words = []
    for part in name.split('_'):
        words.extend(camel_split(part) if not part.isupper() else [part])
    concept, variant = [], []
    for i, w in enumerate(words):
        lw = w.lower()
        if i > 0 and re.fullmatch(r'\d+', lw):
            variant.append('number=' + lw)
            continue
        m = re.fullmatch(r'([a-z]+?)(\d+)', lw)
        if i > 0 and m and not concept:
            lw = m.group(1)
        axis = None
        if i > 0 and i == len(words) - 1 and lw in PACKS and len(words) > 2:
            variant.append('pack=' + lw)
            continue
        if i > 0 or len(words) == 1:
            for name_, vocab in AXES:
                if lw in vocab:
                    axis = name_
                    break
        if axis and i > 0:
            variant.append(f'{axis}={lw}')
        else:
            if m and i > 0:
                concept.append(m.group(1))
                variant.append('number=' + m.group(2))
            else:
                concept.append(lw)
    return concept, variant


# ----------------------------------------------------------------------------- families

def words_of(name):
    return [re.sub(r'\d+$', '', w.lower()) for part in name.split('_') for w in camel_split(part)]


def key_match(name, key):
    """A key matches a word of the id exactly, the start or end of a word (keys of 4+ letters), or anywhere in
    the id (keys of 6+ letters, for compounds such as 'firstaid')."""
    n = name.lower()
    if len(key) >= 6 and key in n:
        return True
    for w in words_of(name):
        if w == key or (len(key) >= 4 and (w.startswith(key) or w.endswith(key))):
            return True
    return False


def has_word(name, words):
    """True if a whole word of the id is one of words (exact words only)."""
    ws = words_of(name)
    return any(w == k for w in ws for k in words)


ALCOHOL = ('beer', 'wine', 'whiskey', 'whisky', 'vodka', 'rum', 'gin', 'tequila', 'brandy', 'liquor', 'liquer', 'champagne',
           'cider', 'bourbon', 'scotch', 'mead', 'port', 'sherry', 'vermouth', 'curacao', 'bitters', 'grenadine', 'sake')


def has(name, *words):
    return any(key_match(name, w) for w in words)


CLOTHING_SLOTS = {
    'hat': 'head', 'fullhat': 'head', 'jackethat': 'head', 'sweaterhat': 'head', 'ears': 'head',
    'mask': 'face', 'maskeyes': 'face', 'maskfull': 'face', 'eyes': 'eyes', 'lefteye': 'eyes', 'righteye': 'eyes',
    'scarf': 'neck', 'neck': 'neck', 'necklace': 'jewelry', 'necklace_long': 'jewelry', 'nose': 'jewelry',
    'ears_texture': 'jewelry', 'earring': 'jewelry', 'eartop': 'jewelry', 'belly_button': 'jewelry', 'bellybutton': 'jewelry',
    'tshirt': 'torso_inner', 'shortsleeveshirt': 'torso_inner', 'shirt': 'torso_inner', 'tanktop': 'torso_inner',
    'sweater': 'torso_mid', 'jersey': 'torso_inner', 'torso1legs1': 'full_body', 'jacket': 'torso_outer',
    'jacket_bulky': 'torso_outer', 'jacket_down': 'torso_outer', 'jacketsuit': 'torso_outer', 'bathrobe': 'full_body',
    'boilersuit': 'full_body', 'fullsuit': 'full_body', 'fullsuithead': 'full_body', 'fullsuitheadscba': 'full_body',
    'dress': 'full_body', 'longdress': 'full_body', 'pants': 'legs', 'pants_skinny': 'legs', 'shortpants': 'legs',
    'shortsshort': 'legs', 'skirt': 'legs', 'longskirt': 'legs', 'legs1': 'legs', 'socks': 'feet', 'shoes': 'feet',
    'hands': 'hands', 'handsleft': 'hands', 'handsright': 'hands', 'right_ringfinger': 'jewelry',
    'left_ringfinger': 'jewelry', 'right_middlefinger': 'jewelry', 'left_middlefinger': 'jewelry',
    'rightwrist': 'wrist', 'leftwrist': 'wrist', 'underweartop': 'underwear', 'underwearbottom': 'underwear',
    'underwear': 'underwear', 'underwearextra1': 'underwear', 'underwearextra2': 'underwear',
    'torsoextra': 'torso_outer', 'torsoextravest': 'armor', 'torsoextravestbullet': 'armor', 'cuirass': 'armor',
    'gorget': 'armor', 'shoulderpadright': 'armor', 'shoulderpadleft': 'armor', 'sportshoulderpad': 'armor',
    'sportshoulderpadontop': 'armor', 'calf_right': 'armor', 'calf_left': 'armor', 'thigh_right': 'armor',
    'thigh_left': 'armor', 'forearm_right': 'armor', 'forearm_left': 'armor', 'knee_right': 'armor', 'knee_left': 'armor',
    'elbow_right': 'armor', 'elbow_left': 'armor', 'beltextra': 'belt', 'belt': 'belt', 'tail': 'costume',
    'vesttexture': 'torso_outer', 'calf_right_texture': 'armor', 'calf_left_texture': 'armor', 'neck_texture': 'armor',
    'back': 'back', 'ammostrap': 'belt', 'webbing': 'belt', 'satchel': 'belt', 'fannypackfront': 'belt',
    'fannypackback': 'belt', 'makeup_fullface': 'makeup', 'makeup_eyesshadow': 'makeup', 'makeup_eyes': 'makeup',
    'makeup_lips': 'makeup', 'zeddmg': 'internal', 'wound': 'internal', 'bandage': 'internal', 'malebody': 'internal',
}

FOOD_SUB = [
    ('seed', ('seed',)),
    ('beverage_ingredient', ('coffee', 'teabag', 'cocoapowder', 'cone')),
    ('sweet', ('allsorts', 'jujube', 'modjeska', 'hihis', 'plonkies', 'snoglobes', 'icing', 'smore', 'candy', 'chocolate', 'gum', 'lollipop', 'mint', 'marshmallow', 'jelly', 'caramel', 'gingerbread',
               'popsicle', 'syrup', 'honey', 'sugar')),
    ('bakery', ('bread', 'baguette', 'bun', 'biscuit', 'roll', 'croissant', 'danish', 'muffin', 'cake', 'cookie',
                'pie', 'doughnut', 'donut', 'bagel', 'dough', 'cornbread', 'pancake', 'waffle', 'toast', 'cracker')),
    ('preserved', ('pickle', 'caper', 'jerky', 'dried', 'smoked', 'cured', 'salted', 'pickled')),
    ('fish', ('bass', 'trout', 'perch', 'catfish', 'crappie', 'bluegill', 'sunfish', 'walleye', 'sauger', 'gar',
              'paddlefish', 'muskellunge', 'drum', 'salmon', 'fishfillet', 'fish', 'sardine', 'tuna', 'pike', 'carp')),
    ('seafood', ('lobster', 'shrimp', 'crayfish', 'oyster', 'mussel', 'squid', 'calamari', 'roe', 'clam', 'crab')),
    ('insect', ('caterpillar', 'centipede', 'cockroach', 'cricket', 'grasshopper', 'ladybug', 'maggot', 'millipede',
                'pillbug', 'larva', 'slug', 'snail', 'termite', 'worm', 'leech', 'tadpole')),
    ('canned', ('canned', 'tinned', 'tin', 'can', 'jar', 'jarred')),
    ('egg', ('egg',)),
    ('dairy', ('milk', 'cheese', 'butter', 'yoghurt', 'yogurt', 'cream', 'icecream')),
    ('meat', ('meat', 'beef', 'pork', 'steak', 'chicken', 'turkey', 'bacon', 'ham', 'sausage', 'salami', 'baloney',
              'pepperoni', 'mutton', 'venison', 'rabbit', 'squirrel', 'dead', 'hotdog', 'patty', 'mince', 'wings',
              'ribs', 'liver', 'heart', 'kidney', 'lamb', 'duck', 'goose', 'frog')),
    ('snack', ('chips', 'crisps', 'pretzel', 'popcorn', 'peanut', 'nuts', 'jerky', 'snack', 'bar', 'crackers',
               'sunflower', 'pistachio', 'cheesepuff', 'tortilla', 'nachos')),
    ('meal', ('fries', 'tatodots', 'maki', 'onigiri', 'perogies', 'caviar', 'soup', 'stew', 'salad', 'sandwich', 'burger', 'burrito', 'taco', 'pizza', 'omelette', 'pasta',
              'macandcheese', 'ramen', 'tvdinner', 'dinner', 'stirfry', 'fried', 'oatmeal', 'recipe', 'chili', 'curry',
              'griddle', 'bowl', 'pan', 'pot', 'roast', 'casserole')),
    ('grain', ('rice', 'oats', 'flour', 'cornmeal', 'cornflour', 'barley', 'wheat', 'rye', 'cereal', 'macaroni',
               'noodle', 'beans', 'lentil', 'chickpea', 'peas', 'soy', 'grain', 'sheaf', 'hay', 'grass')),
    ('condiment', ('dip_', 'dip', 'guacamole', 'ketchup', 'mustard', 'mayonnaise', 'remoulade', 'vinegar', 'oil', 'sauce', 'salt', 'pepper',
                   'spice', 'seasoning', 'bouillon', 'yeast', 'baking', 'cocoa', 'gravy', 'dressing', 'relish',
                   'marinara', 'pesto', 'lard', 'shortening', 'jam', 'peanutbutter', 'hummus', 'tahini', 'soysauce',
                   'hotsauce', 'wasabi', 'horseradish', 'cinnamon', 'paprika', 'oregano', 'basil')),
    ('herb', ('herb', 'basil', 'chives', 'cilantro', 'parsley', 'sage', 'rosemary', 'thyme', 'oregano', 'mint',
              'chamomile', 'lavender', 'lemongrass', 'ginseng', 'comfrey', 'plantain', 'garlic', 'nettle', 'dandelion',
              'thistle', 'violet', 'clover', 'rose', 'marigold', 'poppy', 'hops', 'hemp', 'tobacco')),
    ('mushroom', ('mushroom', 'chanterelle', 'morel', 'truffle', 'puffball', 'shiitake')),
    ('fruit', ('apple', 'banana', 'cherry', 'apricot', 'grapefruit', 'grape', 'lemon', 'lime', 'mango', 'orange',
               'peach', 'pear', 'pineapple', 'watermelon', 'melon', 'berry', 'berries', 'strawberr', 'strewberr',
               'plum', 'kiwi', 'coconut', 'avocado', 'fig', 'date', 'raisin', 'acorn', 'rosehip', 'fruit', 'olive')),
    ('vegetable', ('radish', 'tomato', 'potato', 'cabbage', 'carrot', 'broccoli', 'lettuce', 'onion', 'leek',
                   'pepper', 'eggplant', 'zucchini', 'pumpkin', 'squash', 'corn', 'cucumber', 'kale', 'spinach',
                   'cauliflower', 'beet', 'turnip', 'celery', 'asparagus', 'artichoke', 'yam', 'greenpea', 'vegetable',
                   'seaweed', 'sugarbeet', 'beans', 'brusselsprout', 'daikon', 'edamame', 'tofu', 'flax')),
]

DRINK_WORDS = ('drink', 'juice', 'soda', 'pop', 'cola', 'beer', 'wine', 'whiskey', 'whisky', 'vodka', 'rum',
               'gin', 'tequila', 'brandy', 'liquor', 'coffee', 'tea', 'milk', 'water', 'lemonade', 'cider', 'champagne',
               'cocktail', 'bourbon', 'scotch', 'mead', 'kombucha', 'beverage')

TOOL_SUB = [
    ('axe', ('axe', 'hatchet', 'tomahawk')), ('saw', ('saw',)), ('hammer', ('hammer', 'mallet', 'sledge')),
    ('screwdriver', ('screwdriver',)), ('wrench', ('wrench', 'spanner', 'ratchet', 'tirewrench', 'lugwrench')),
    ('pliers', ('plier', 'tongs', 'cutter', 'snips')), ('crowbar', ('crowbar', 'prybar')),
    ('shovel', ('shovel', 'spade', 'trowel')), ('pickaxe', ('pickaxe', 'pick')),
    ('farming_tool', ('hoe', 'rake', 'scythe', 'sickle', 'pitchfork', 'fork', 'shears', 'trimmer', 'handscythe')),
    ('welding', ('weld', 'blowtorch', 'torch')), ('smithing', ('anvil', 'tong', 'smith', 'crucible', 'mould', 'mold', 'bellows', 'chisel', 'file')),
    ('drill', ('drill',)), ('sewing', ('needle', 'thread', 'sewing', 'knitting', 'scissors', 'thimble', 'awl')),
    ('measuring', ('tape', 'ruler', 'level', 'square', 'yardstick', 'compass', 'gauge', 'multimeter')),
    ('sharpening', ('whetstone', 'sharpen', 'strop')), ('mechanical', ('jack', 'jaw', 'socket', 'creeper')),
    ('electrical', ('solder', 'stripper', 'electrical')), ('knife', ('knife', 'scalpel', 'blade', 'razor', 'cleaver')),
]

WEAPON_SUB = [
    ('bat', ('bat', 'baseballbat')), ('club', ('club', 'cudgel', 'mace', 'flail', 'morningstar', 'nightstick',
                                                'baton', 'truncheon', 'blackjack', 'stick', 'branch', 'plank', 'board', 'leg', 'cane')),
    ('axe', ('axe', 'hatchet', 'tomahawk')), ('pipe', ('pipe', 'rod', 'bar', 'crowbar', 'tirelever')),
    ('hammer', ('hammer', 'mallet', 'sledge')), ('knife', ('knife', 'dagger', 'shiv', 'cleaver', 'scalpel', 'blade',
                                                           'stiletto', 'bayonet', 'scissors', 'screwdriver', 'icepick')),
    ('machete', ('machete', 'kukri', 'parang', 'bolo')), ('sword', ('sword', 'katana', 'sabre', 'saber', 'rapier',
                                                                    'cutlass', 'gladius', 'longsword', 'scimitar')),
    ('spear', ('spear', 'pike', 'pitchfork', 'trident', 'halberd', 'glaive', 'pole', 'harpoon')),
    ('polearm_tool', ('shovel', 'rake', 'hoe', 'broom', 'mop', 'scythe', 'pick')),
    ('instrument', ('guitar', 'violin', 'banjo', 'flute', 'saxophone', 'trumpet', 'keytar', 'drum', 'instrument')),
    ('sports', ('golf', 'hockey', 'lacrosse', 'tennis', 'racket', 'cricket', 'pool', 'cue', 'paddle', 'ski')),
    ('household', ('pan', 'pot', 'rolling', 'frying', 'kettle', 'ladle', 'spatula', 'fork', 'spoon', 'plunger',
                   'umbrella', 'chair', 'stool', 'lamp', 'iron', 'vase', 'statue', 'trophy')),
]

CONTAINER_SUB = [
    ('backpack', ('backpack', 'schoolbag', 'hikingbag', 'rucksack', 'alicepack', 'packsack', 'sportsbag_back', 'army')),
    ('duffel', ('duffel', 'dufflebag', 'sportsbag', 'gymbag', 'weaponbag', 'toolbag')),
    ('handbag', ('purse', 'handbag', 'clutch', 'wallet', 'tote', 'shopping', 'grocery', 'paperbag', 'plasticbag')),
    ('briefcase', ('briefcase', 'laptop', 'attache')), ('toolbox', ('toolbox', 'tackle', 'toolchest')),
    ('kit', ('firstaid', 'medical', 'doctor', 'sewingkit', 'kit')), ('ammo_box', ('ammo', 'magazine', 'cartridge')),
    ('pouch', ('pouch', 'fannypack', 'satchel', 'belt', 'holster', 'sheath', 'scabbard', 'quiver', 'keyring')),
    ('sports_bag', ('golf', 'bowling', 'tennis', 'baseball', 'dancer')),
    ('case', ('case', 'box', 'crate', 'lunchbox', 'tin', 'jar', 'bucket', 'cooler', 'parcel', 'present')),
    ('duffel_work', ('survivor', 'worker', 'breakdown', 'inmate', 'burglar', 'police', 'sheriff', 'swat', 'military', 'money', 'treasure')),
    ('sack', ('sack', 'basket', 'bundle', 'garbage', 'sandbag', 'laundry', 'gunny', 'trash', 'mail', 'lunchbag', 'dead')),
]

LOOT_CONTEXTS = [
    ('kitchen', ('kitchen', 'fridge', 'freezer', 'counter', 'pantry', 'cupboard', 'oven', 'microwave', 'dishes', 'cutlery',
                 'baking', 'cook', 'restaurant', 'diner', 'cafe', 'bakery', 'pizza', 'burger', 'chinese', 'sushi', 'deli', 'bar')),
    ('store_food', ('grocery', 'grocer', 'gigamart', 'market', 'shelf', 'food', 'produce', 'candy', 'bakery', 'butcher',
                    'liquor', 'beer', 'wine', 'drink', 'soda', 'snack', 'gas', 'convenience', 'zippee')),
    ('bedroom', ('bedroom', 'wardrobe', 'dresser', 'closet', 'sidetable', 'bed', 'nightstand', 'clothing', 'clothes')),
    ('bathroom', ('bathroom', 'medicine', 'cabinet_bathroom', 'toilet', 'shower', 'hygiene')),
    ('garage', ('garage', 'car', 'auto', 'mechanic', 'gloveb', 'trunk', 'vehicle', 'tire', 'fuel')),
    ('workshop', ('tool', 'workshop', 'carpent', 'construction', 'hardware', 'metal', 'weld', 'smith', 'industrial',
                  'factory', 'warehouse', 'crate', 'locker', 'electronic', 'electric', 'plumb', 'janitor')),
    ('medical', ('medic', 'pharmac', 'hospital', 'clinic', 'doctor', 'nurse', 'ambulance', 'firstaid', 'morgue')),
    ('police', ('police', 'sheriff', 'security', 'prison', 'jail', 'evidence', 'gun', 'armory', 'army', 'military', 'ammo', 'hunt')),
    ('farm', ('farm', 'barn', 'garden', 'seed', 'nursery', 'greenhouse', 'animal', 'feed', 'stable', 'ranch', 'orchard')),
    ('library', ('library', 'book', 'magazine', 'school', 'classroom', 'office', 'desk', 'filing', 'post', 'news', 'comic')),
    ('camping', ('camp', 'outdoor', 'fishing', 'hunting', 'sport', 'gym', 'lake', 'cabin', 'tent', 'survival')),
    ('clothing_store', ('clothesstore', 'fashion', 'boutique', 'shoe', 'jewel', 'department', 'mall', 'costume')),
]


def loot_context(list_name):
    n = list_name.lower()
    for ctx, words in LOOT_CONTEXTS:
        if any(w in n for w in words):
            return ctx
    return ''


def first_match(name, table, default):
    for sub, words in table:
        if any(key_match(name, w) for w in words):
            return sub
    return default


def classify(name, props, lines=()):
    itype = props.get('ItemType', '').replace('base:', '')
    dc = props.get('DisplayCategory', '')
    tags = (props.get('Tags', '') or '').lower()
    body = props.get('BodyLocation', '').replace('base:', '').lower()
    n = name.lower()
    concept_words, tokens = tokens_of(name)
    fluid = any("FluidContainer" in line for line in lines)
    scope = 'item'
    states = []

    def done(family, sub, concept=None):
        c = concept or '_'.join(concept_words) or n
        if family == 'internal':
            sc = 'internal'
        elif family == 'furniture':
            sc = 'placeable'
        else:
            sc = scope
        return Classified(family, sub, f'{family}.{c}', tokens, states, sc)

    # Engine-internal: wound and zombie-damage overlays, worn bandage overlays, stubble, corpses, test items.
    if dc in ('ZedDmg', 'Wound', 'Bandage', 'MaleBody', 'Corpse') or body in ('zeddmg', 'wound', 'bandage') or \
            n.startswith('testing_') or n.endswith('debug') or n in ('stairs', 'waterdrop', 'testhotdrink', 'testwatermug', 'animal_item_dummy'):
        return done('internal', dc.lower() or body or 'test')
    if dc == 'Hidden':
        return done('internal', 'hidden')
    if re.fullmatch(r'book[a-z]+set', n):
        states.append('read_progress')
        return done('literature', 'skill_book_set')
    if n.startswith('animal_'):
        return done('farming', 'animal_supply')
    if itype in ('normal', 'drainable') and fluid and dc in ('Food', 'Water', 'WaterContainer', 'Cooking', 'Household', ''):
        states.extend(['fluid_contents', 'temperature'])
        if dc == 'Food':
            if has_word(name, ALCOHOL):
                return done('drink', 'alcohol')
            return done('drink', first_match(name, [('soft_drink', ('pop', 'soda', 'cola', 'lemonade', 'syrup')),
                                                ('juice', ('juice', 'fruitbeverage')), ('milk', ('milk',)),
                                                ('water', ('water',))], 'other'))
        return done('cookware', 'fluid_container')
    if itype == 'animal':
        return done('animal_product', 'live_animal')

    # Furniture and fixtures carried as items.
    if itype == 'moveable' and dc == 'Material':
        states.append('placement')
        return done('animal_product', 'hide' if has(name, 'hide', 'leather', 'fur') else 'mineral')
    if itype == 'moveable' and dc == 'Camping':
        states.append('placement')
        return done('camping', 'tent' if has(name, 'tent') else 'sleeping')
    if itype == 'moveable' and dc == 'Tool':
        states.append('placement')
        return done('tool', 'smithing')
    if itype == 'moveable' or dc == 'Furniture' or n.startswith('mov_'):
        states.append('placement')
        sub = first_match(name, [('appliance', ('stove', 'oven', 'microwave', 'fridge', 'freezer', 'toaster', 'washer',
                                             'dryer', 'tv', 'television', 'radio', 'computer', 'generator', 'heater')),
                              ('lighting', ('lamp', 'light', 'chandelier', 'lantern')),
                              ('seating', ('chair', 'sofa', 'couch', 'bench', 'stool', 'armchair')),
                              ('table', ('table', 'desk', 'counter')), ('bed', ('bed', 'mattress', 'crib')),
                              ('storage', ('shelf', 'shelves', 'cabinet', 'cupboard', 'dresser', 'wardrobe', 'locker',
                                           'crate', 'drawer', 'bin', 'box', 'rack')),
                              ('plant', ('plant', 'flower', 'tree', 'bush', 'pot')),
                              ('decor', ('painting', 'poster', 'sign', 'clock', 'mirror', 'rug', 'curtain', 'statue',
                                         'picture', 'frame', 'vase'))], 'other')
        return done('furniture', sub)

    # Clothing, armour, accessories.
    if itype in ('clothing', 'alarmclockclothing'):
        slot = CLOTHING_SLOTS.get(body, '')
        if slot == 'internal':
            return done('internal', body)
        states.extend(['condition', 'wetness', 'dirt', 'blood', 'holes'])
        if itype == 'alarmclockclothing' or slot == 'wrist' and has(name, 'watch'):
            states.append('time')
            return done('accessory', 'watch')
        if slot in ('jewelry', 'wrist') or dc == 'Accessory' and slot not in ('head', 'face', 'eyes', 'hands', 'feet', 'belt', 'back', 'neck'):
            if slot in ('', 'jewelry', 'wrist'):
                return done('accessory', 'jewelry' if slot != 'eyes' else 'eyewear')
        if slot == 'eyes':
            return done('accessory', 'eyewear')
        if slot == 'makeup' or dc == 'Appearance':
            return done('household', 'cosmetic')
        if slot == 'belt' or has(name, 'holster', 'sheath', 'scabbard', 'bandolier', 'webbing'):
            states.append('contents')
            return done('bag', 'belt_gear')
        if dc == 'ProtectiveGear' or slot == 'armor' or has(name, 'helmet', 'armor', 'armour', 'vest_bullet', 'bulletproof', 'gasmask', 'hazmat'):
            return done('armor', slot or 'body')
        return done('clothing', slot or 'other')

    # Bags and containers.
    if itype == 'container':
        states.append('contents')
        if dc in ('Bag', 'Container') or has(name, 'bag', 'pack', 'case', 'box', 'kit', 'purse', 'sack', 'basket', 'tote'):
            sub = first_match(name, CONTAINER_SUB, 'case')
            if has(name, 'keyring'):
                sub = 'pouch'
            if has(name, 'bucket', 'jar', 'tin', 'cooler', 'lunchbox', 'cookiejar'):
                return done('cookware', 'storage_container')
            return done('bag', sub)
        if dc == 'Memento' or has(name, 'keyring'):
            return done('bag', 'pouch' if has(name, 'keyring') else first_match(name, CONTAINER_SUB, 'case'))
        return done('bag', first_match(name, CONTAINER_SUB, 'case'))

    # Literature.
    if itype in ('literature', 'map'):
        if itype == 'map' or dc == 'Cartography' or has(name, 'map'):
            states.append('annotations')
            return done('literature', 'map')
        states.append('read_progress')
        if dc == 'SkillBook' or re.search(r'book[a-z]+\d', n):
            return done('literature', 'skill_book')
        if dc == 'RecipeResource':
            if has(name, 'seed'):
                return done('farming', 'seed_packet_empty')
            return done('literature', 'recipe_magazine')
        if has(name, 'magazine', 'mag'):
            return done('literature', 'magazine')
        if has(name, 'newspaper', 'news'):
            return done('literature', 'newspaper')
        if has(name, 'comic'):
            return done('literature', 'comic')
        if dc in ('Junk', 'Memento') or has(name, 'photo', 'card', 'note', 'letter', 'flier', 'brochure', 'receipt', 'ticket', 'id', 'passport', 'document', 'paper'):
            return done('literature', 'document')
        return done('literature', 'book')

    # Weapons.
    if itype in ('weapon', 'weaponpart'):
        states.append('condition')
        if itype == 'weaponpart' or dc == 'WeaponPart':
            return done('weapon_part', first_match(name, [('scope', ('scope', 'sight', 'lens', 'laser')), ('stock', ('stock', 'recoil', 'pad')),
                                                      ('barrel', ('barrel', 'choke', 'suppress', 'silenc', 'muzzle')),
                                                      ('sling', ('sling', 'strap')), ('magazine', ('mag', 'clip'))], 'other'))
        if dc == 'Explosives' or has(name, 'bomb', 'molotov', 'grenade', 'firecracker', 'trap'):
            return done('explosive', 'device')
        if 'base:firearm' in props.get('Categories', '').lower() or props.get('AmmoType') or has(name, 'pistol', 'revolver',
                                                                                                 'shotgun', 'rifle', 'carbine', 'smg', 'uzi', 'm16', 'm14', 'ar15', 'capgun'):
            if not props.get('AmmoType') and not has(name, 'pistol', 'revolver', 'shotgun', 'rifle'):
                pass
            else:
                states.extend(['loaded_rounds', 'chambered', 'jam', 'attachments'])
                if has(name, 'capgun'):
                    return done('household', 'toy')
                sub = first_match(name, [('revolver', ('revolver',)), ('pistol', ('pistol', 'handgun')),
                                      ('shotgun', ('shotgun',)), ('rifle', ('rifle', 'carbine', 'm14', 'm16', 'ar15', 'assault', 'hunting', 'varmint'))], 'firearm')
                return done('firearm', sub)
        if dc == 'BrokenWeapon' or has(name, 'broken'):
            return done('melee_weapon', 'broken')
        if dc in ('ToolWeapon', 'GardeningWeapon', 'CookingWeapon', 'HouseholdWeapon', 'VehicleMaintenanceWeapon',
                  'FishingWeapon', 'FirstAidWeapon', 'SportsWeapon', 'InstrumentWeapon', 'AnimalPartWeapon',
                  'MaterialWeapon', 'JunkWeapon', 'WeaponImprovised', 'WeaponCrafted', 'Weapon', 'Memento'):
            if dc == 'ToolWeapon' or dc == 'GardeningWeapon' or dc == 'VehicleMaintenanceWeapon':
                return done('tool', first_match(name, TOOL_SUB, 'multi'))
            if dc == 'CookingWeapon':
                return done('cookware', first_match(name, [('pan', ('pan', 'skillet', 'wok', 'griddle')), ('pot', ('pot', 'kettle')),
                                                       ('knife', ('knife', 'cleaver')), ('utensil', ('fork', 'spoon', 'ladle', 'spatula', 'rolling', 'whisk', 'tongs'))], 'utensil'))
            if dc == 'FirstAidWeapon':
                return done('medical', 'instrument')
            if dc == 'FishingWeapon':
                return done('fishing_hunting', 'fishing_tool')
            if dc == 'InstrumentWeapon':
                return done('household', 'musical_instrument')
            if dc == 'Memento':
                return done('household', 'collectible')
            return done('melee_weapon', first_match(name, WEAPON_SUB, 'improvised'))
        return done('melee_weapon', first_match(name, WEAPON_SUB, 'improvised'))

    # Keys, clocks, radios.
    if itype == 'key' or dc == 'Security':
        return done('security', first_match(name, [('padlock', ('padlock', 'lock')), ('car_key', ('car',)), ('key', ('key',))], 'key'))
    if itype == 'alarmclock':
        states.append('time')
        return done('household', 'clock')
    if itype == 'radio' or dc == 'Communications':
        states.extend(['charge', 'on_off', 'channel'])
        return done('electronics', first_match(name, [('walkie_talkie', ('walkie', 'ham', 'radio_', 'transmitter')), ('television', ('tv', 'television')),
                                                  ('radio', ('radio',))], 'radio'))

    # Food (and drinks with the food type).
    if itype == 'food':
        if dc == 'Junk' and has(name, 'dung'):
            return done('farming', 'fertilizer')
        if has(name, 'cigar', 'cigarette', 'tobacco', 'pipe'):
            return done('household', 'tobacco')
        if dc == 'Corpse':
            return done('internal', 'corpse')
        if dc == 'AnimalPart':
            states.extend(['freshness', 'cook_state'])
            return done('animal_product', 'head' if has(name, 'head') else 'organ')
        if dc == 'FirstAid':
            return done('medical', 'herbal' if has(name, 'mallow', 'herb', 'plantain', 'comfrey') else 'medicine')
        if dc == 'Fishing':
            return done('fishing_hunting', 'bait')
        if dc == 'Memento':
            return done('household', 'collectible')
        if props.get('DaysFresh'):
            states.append('freshness')
        if props.get('IsCookable', '').lower() == 'true':
            states.append('cook_state')
        states.extend(['temperature', 'portion'])
        if dc == 'Gardening' or has(name, 'seed'):
            return done('farming', 'seed')
        if has(name, 'catfood', 'dogfood', 'cattreat', 'birdseed', 'animalfeed', 'fishfood'):
            return done('farming', 'animal_feed')
        if (has(name, 'hotdrink') or has_word(name, ('coffee', 'tea', 'cocoa'))) and not has(name, 'cocoapowder', 'teabag', 'coffee2', 'beans'):
            return done('drink', 'hot_drink')
        if has_word(name, DRINK_WORDS + ALCOHOL) and not has(name, 'teabag', 'coffee2', 'cocoapowder', 'powder', 'butter',
                                                              'canned', 'dried', 'cheese', 'beans', 'egg', 'cake', 'bread', 'popcorn', 'popsicle'):
            if has_word(name, ALCOHOL):
                return done('drink', 'alcohol')
            return done('drink', first_match(name, [('soft_drink', ('pop', 'soda', 'cola', 'lemonade')), ('juice', ('juice', 'fruitbeverage')),
                                                ('milk', ('milk',)), ('water', ('water',))], 'other'))
        sub = first_match(name, FOOD_SUB, 'other')
        if has(name, 'dried') and sub in ('herb', 'fruit', 'vegetable', 'grain'):
            sub = sub
        return done('food', sub)

    # Drainables: fluids, consumable supplies with uses.
    if itype == 'drainable':
        states.append('uses_left')
        if dc == 'Paint':
            return done('construction_material', 'paint')
        if dc in ('FirstAid', 'Bandage') or has(name, 'disinfect', 'alcohol', 'bandage', 'iodine', 'antisep'):
            return done('medical', 'supply')
        if dc in ('WaterContainer', 'Water') or has(name, 'bottle', 'canteen', 'flask', 'jug', 'gascan', 'petrol', 'jerrycan', 'bucket', 'mug', 'cup'):
            states.append('fluid_contents')
            return done('cookware', 'fluid_container')
        if dc in ('LightSource', 'FireSource') or has(name, 'lighter', 'matches', 'candle', 'lantern', 'flashlight', 'torch'):
            states.extend(['charge', 'on_off'])
            return done('light_fire', 'fire_starter' if has(name, 'lighter', 'matches') else 'light')
        if dc == 'Electronics' or has(name, 'battery', 'tape', 'solder'):
            return done('electronics', 'consumable')
        if dc in ('Household', 'Junk', 'Appearance') or has(name, 'soap', 'bleach', 'cleaning', 'detergent', 'towel', 'cloth'):
            return done('household', 'consumable')
        if dc in ('Gardening',) or has(name, 'fertilizer', 'compost', 'spray', 'pesticide', 'insecticide', 'fungicide'):
            return done('farming', 'treatment')
        if dc in ('Cooking', 'Food') or has(name, 'oil', 'sugar', 'flour', 'salt', 'spice', 'syrup', 'honey', 'ketchup', 'mustard'):
            return done('food', 'condiment')
        if dc == 'VehicleMaintenance':
            return done('vehicle_part', 'consumable')
        if dc == 'Material' or has(name, 'glue', 'tape', 'thread', 'twine', 'wire'):
            return done('construction_material', 'consumable')
        return done('household', 'consumable')

    # Everything else (normal items): by display category first.
    sub_by_dc = {
        'VehicleMaintenance': ('vehicle_part', None), 'FirstAid': ('medical', None), 'Bandage': ('medical', 'dressing'),
        'Gardening': ('farming', None), 'Fishing': ('fishing_hunting', 'fishing'), 'Trapping': ('fishing_hunting', 'trap'),
        'Camping': ('camping', None), 'LightSource': ('light_fire', 'light'), 'FireSource': ('light_fire', 'fire_starter'),
        'Electronics': ('electronics', None), 'Ammo': ('ammunition', None), 'Cooking': ('cookware', None),
        'WaterContainer': ('cookware', 'fluid_container'), 'Tool': ('tool', None), 'AnimalPart': ('animal_product', None),
        'Bug': ('household', 'collectible'), 'Entertainment': ('household', 'media'), 'Instrument': ('household', 'musical_instrument'),
        'Sports': ('household', 'sports'), 'Household': ('household', None), 'Appearance': ('household', 'cosmetic'),
        'Memento': ('household', 'collectible'), 'Junk': ('salvage', None), 'Material': (None, None),
        'Communications': ('electronics', 'radio'), 'Cartography': ('literature', 'map'), 'Security': ('security', 'key'),
        'Paint': ('construction_material', 'paint'), 'Teddy Bear': ('household', 'toy'), 'Animal': ('farming', 'animal_supply'),
        'Explosives': ('explosive', 'component'), 'Water': ('cookware', 'fluid_container'), 'Food': ('food', None),
        'RecipeResource': ('literature', 'recipe_magazine'), 'Wound': ('internal', 'wound'),
    }
    fam, sub = sub_by_dc.get(dc, (None, None))
    if dc in ('Raccoon', 'Fox', 'Bunny', 'Duck', 'Frog', 'Badger', 'Eye', 'Squirrel', 'Beaver', 'Mole', 'Hedgehog',
              'Dog', 'Goblin', 'Spider', 'Bear', 'Generic'):
        fam, sub = 'household', 'toy'
    if fam == 'vehicle_part':
        states.append('condition')
        sub = first_match(name, [('battery', ('battery',)), ('tire', ('tire', 'tyre', 'wheel')), ('brakes', ('brake',)),
                              ('suspension', ('suspension', 'shock')), ('muffler', ('muffler', 'exhaust')),
                              ('gas_tank', ('gastank',)), ('window', ('window', 'windshield', 'windscreen')),
                              ('door', ('door',)), ('seat', ('seat',)), ('hood', ('hood',)), ('trunk', ('trunk', 'lid')),
                              ('engine', ('engine', 'radiator', 'spark', 'belt', 'filter', 'alternator', 'carburetor')),
                              ('light', ('light', 'headlight', 'lamp')), ('tool', ('jack', 'wrench', 'lug', 'pump')),
                              ('fluid', ('oil', 'coolant', 'fluid'))], 'other')
        return done(fam, sub)
    if fam == 'food':
        states.extend(['freshness', 'portion'])
        if has_word(name, ALCOHOL):
            return done('drink', 'alcohol')
        return done(fam, first_match(name, FOOD_SUB, 'other'))
    if fam == 'medical':
        states.append('uses_left')
        return done(fam, sub or first_match(name, [('dressing', ('bandage', 'bandaid', 'dressing', 'gauze', 'plaster', 'sheet')),
                                               ('disinfectant', ('alcohol', 'disinfect', 'iodine', 'antisept', 'wipe')),
                                               ('medicine', ('pill', 'antibiotic', 'antidep', 'betablock', 'vitamin', 'sleeping', 'painkill', 'aspirin', 'ibuprofen', 'cold', 'medicine', 'tablet', 'syrup')),
                                               ('instrument', ('scalpel', 'tweezer', 'forceps', 'suture', 'needle', 'splint', 'stethoscope', 'thermometer', 'syringe', 'tongue')),
                                               ('herbal', ('poultice', 'herb', 'plantain', 'comfrey', 'garlic', 'wild', 'ginseng'))], 'supply'))
    if fam == 'farming':
        sub = sub or first_match(name, [('seed', ('seed',)), ('fertilizer', ('fertilizer', 'compost', 'dung', 'manure')),
                                     ('tool', ('hoe', 'rake', 'trowel', 'shears', 'scythe', 'sickle', 'pitchfork', 'spade', 'can')),
                                     ('treatment', ('spray', 'pesticide', 'insecticide', 'fungicide', 'slugrepel')),
                                     ('container', ('pot', 'tray', 'planter', 'bag')), ('plant_material', ('sapling', 'cutting', 'bulb', 'flower', 'sheaf', 'tuft'))], 'other')
        if sub == 'seed':
            states.append('quantity')
        return done(fam, sub)
    if fam == 'electronics':
        states.extend(['charge', 'condition'])
        return done(fam, sub or first_match(name, [('battery', ('battery',)), ('wire', ('wire', 'cable')),
                                               ('component', ('component', 'amplifier', 'receiver', 'transmitter', 'timer', 'scanner', 'motion', 'sensor', 'board', 'chip', 'resistor', 'capacitor', 'led', 'bulb', 'fuse', 'switch')),
                                               ('motor', ('motor', 'engine', 'generator', 'fan')), ('appliance', ('tv', 'radio', 'computer', 'phone', 'player', 'console', 'clock', 'calculator', 'camera', 'speaker', 'headphone', 'remote', 'mp3', 'walkman', 'cd')),
                                               ('light', ('flashlight', 'torch', 'lamp', 'lantern'))], 'device'))
    if fam == 'ammunition':
        states.append('quantity')
        return done(fam, first_match(name, [('box', ('box', 'carton')), ('magazine', ('clip', 'mag')), ('shell', ('shell', 'shotgun')),
                                         ('round', ('bullet', 'round', 'cartridge', 'arrow', 'bolt'))], 'round'))
    if fam == 'cookware':
        if sub == 'fluid_container':
            states.append('fluid_contents')
        return done(fam, sub or first_match(name, [('pot', ('pot', 'saucepan', 'kettle', 'cauldron')), ('pan', ('pan', 'skillet', 'griddle', 'wok', 'tray', 'dish')),
                                               ('bowl', ('bowl',)), ('plate', ('plate',)), ('cup', ('mug', 'cup', 'glass', 'tumbler')),
                                               ('bottle', ('bottle', 'jug', 'flask', 'canteen', 'thermos')), ('cutlery', ('fork', 'spoon', 'knife', 'chopstick')),
                                               ('utensil', ('ladle', 'spatula', 'whisk', 'grater', 'peeler', 'opener', 'corkscrew', 'rolling', 'sieve', 'colander', 'masher')),
                                               ('storage_container', ('jar', 'tin', 'can', 'box', 'container', 'tupperware', 'lid'))], 'other'))
    if fam == 'tool':
        states.append('condition')
        return done(fam, first_match(name, TOOL_SUB, 'multi'))
    if fam == 'animal_product':
        return done(fam, first_match(name, [('hide', ('hide', 'pelt', 'skin', 'fur', 'leather')), ('wool', ('wool', 'fleece')),
                                         ('feather', ('feather',)), ('bone', ('bone', 'skull', 'horn', 'antler', 'tooth', 'claw', 'hoof')),
                                         ('fat', ('fat', 'tallow', 'lard')), ('organ', ('liver', 'heart', 'kidney', 'brain', 'gut', 'intestine', 'sinew', 'stomach', 'bladder')),
                                         ('egg', ('egg',))], 'other'))
    if fam == 'camping':
        return done(fam, first_match(name, [('tent', ('tent', 'shelter', 'tarp')), ('sleeping', ('sleeping', 'bedroll', 'blanket', 'pillow')),
                                         ('navigation', ('compass', 'map', 'gps')), ('fire', ('fire', 'flint', 'tinder', 'match', 'kindling', 'charcoal', 'firestarter', 'drill', 'bow')),
                                         ('cookware', ('stove', 'pot', 'kettle', 'grill', 'tripod'))], 'other'))
    if fam == 'light_fire':
        states.extend(['charge', 'on_off'])
        return done(fam, sub)
    if fam:
        return done(fam, sub or first_match(name, [('toy', ('toy', 'doll', 'plush', 'ball', 'cube', 'yoyo', 'kite', 'puzzle', 'game', 'dice', 'card', 'chess', 'checker')),
                                               ('stationery', ('pen', 'pencil', 'marker', 'crayon', 'eraser', 'notebook', 'notepad', 'paper', 'stapler', 'clipboard', 'ruler')),
                                               ('hygiene', ('tooth', 'soap', 'comb', 'brush', 'razor', 'shampoo', 'deodor', 'perfume', 'cologne', 'tissue', 'toilet', 'towel')),
                                               ('cleaning', ('bleach', 'sponge', 'mop', 'broom', 'clean', 'detergent', 'duster')),
                                               ('tobacco', ('cigar', 'cigarette', 'tobacco', 'pipe', 'lighter')),
                                               ('valuable', ('money', 'coin', 'gold', 'silver', 'jewel', 'diamond', 'ring', 'watch', 'credit', 'stock')),
                                               ('scrap', ('scrap', 'unusable', 'splinter', 'lint', 'empty', 'broken', 'shard', 'debris')),
                                               ('decor', ('ornament', 'christmas', 'wreath', 'trophy', 'medal', 'specimen', 'globe', 'crystal', 'frame', 'pillow', 'vase', 'statue')),
                                               ('media', ('vhs', 'disc', 'cd', 'tape', 'cassette', 'record'))], 'misc'))

    # Material and the remaining normal items: by keywords.
    if dc == 'Material' and has(name, 'head', 'blade', 'shard', 'sawblade', 'tang'):
        return done('industrial_material', 'forged_component')
    if dc == 'Material' and has(name, 'anvil', 'bellows', 'drawplate', 'vise'):
        return done('tool', 'smithing')
    if dc == 'Material' and has(name, 'coke', 'quicklime', 'dye', 'paste'):
        return done('industrial_material', 'chemical')
    if dc == 'Material' and has(name, 'flax', 'hemp', 'dogbane', 'braintan'):
        return done('construction_material', 'plant_fiber')
    if dc == 'Material' and has(name, 'button', 'buckle', 'bead', 'latch', 'paperclip', 'packframe', 'fan', 'drawer'):
        return done('construction_material', 'component')
    if dc == 'Material' and has(name, 'pillow', 'sparkler'):
        return done('household', 'misc')
    mat_sub = [
        ('wood', ('log', 'plank', 'board', 'stick', 'branch', 'twig', 'handle', 'wood', 'lumber', 'beam', 'firewood', 'sapling', 'bark')),
        ('fastener', ('nail', 'screw', 'bolt', 'rivet', 'hinge', 'doorknob', 'staple', 'bracket', 'clamp', 'washer', 'nut')),
        ('stone_earth', ('stone', 'rock', 'brick', 'gravel', 'sand', 'clay', 'dirt', 'soil', 'cement', 'concrete', 'mortar', 'plaster', 'limestone', 'flint', 'chert', 'quartz')),
        ('metal', ('sheetmetal', 'metal', 'iron', 'steel', 'copper', 'aluminum', 'aluminium', 'bar', 'rod', 'pipe', 'wire', 'ingot', 'scrap', 'tin', 'lead', 'brass', 'bronze', 'chain', 'spring', 'gear', 'bearing', 'ore', 'nugget', 'slag')),
        ('glass', ('glass', 'pane', 'lens', 'bottle')),
        ('textile', ('fabric', 'cloth', 'sheet', 'rag', 'denim', 'leather', 'cotton', 'thread', 'yarn', 'twine', 'rope', 'string', 'cord', 'burlap', 'tarp', 'wool', 'canvas', 'garbage', 'tape', 'strip')),
        ('plastic_rubber', ('plastic', 'rubber', 'tire', 'tube', 'hose', 'foam')),
        ('chemical', ('glue', 'adhesive', 'resin', 'tar', 'wax', 'lye', 'charcoal', 'ash', 'sulfur', 'saltpeter', 'potash', 'acid', 'gunpowder', 'fuel')),
        ('ceramic', ('ceramic', 'pottery', 'kiln', 'crucible', 'mould', 'mold', 'glaze', 'porcelain')),
    ]
    if dc == 'Material' or itype == 'normal':
        sub = first_match(name, mat_sub, '')
        if sub in ('metal', 'ceramic', 'chemical'):
            return done('industrial_material', sub)
        if sub:
            return done('construction_material', sub)
        if dc == 'Material':
            return done('construction_material', 'other')
    return done('unclassified', dc.lower() or itype)
