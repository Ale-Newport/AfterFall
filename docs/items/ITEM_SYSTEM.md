# AFTERFALL item system

How AFTERFALL builds a large item catalogue (food, tools, clothing, bags, books, materials and the rest)
from a reference census, how items are described, how they behave at runtime, and how completeness is
measured. Counts and progress are in [ITEM_COVERAGE_REPORT.md](ITEM_COVERAGE_REPORT.md); the reference
inventory is in [REFERENCE_CENSUS.md](REFERENCE_CENSUS.md).

## Reference and licensing stance

The breadth target is the item universe of a well-known survival game (stable build 42.22.2), used as a
**checklist of real-world object kinds**, not as a source of content.

- The census (`tools/item-census/census.py`) reads the locally installed game's scripts for personal
  reference only. The committed census files (`REFERENCE_ITEMS.csv`, `REFERENCE_VARIANTS.csv`,
  `REFERENCE_CENSUS.md`) hold **reference ids, counts and our own classification** (family, concept,
  variant axes, which systems an id touches). They hold no display names, descriptions, stat values,
  recipes, loot weights or art. Full property dumps and names stay in `tools/item-census/out/`, which is
  ignored by Git.
- Every AFTERFALL item is our own: its id, name, wording, values, recipe and loot placement are chosen
  for AFTERFALL from real-world plausibility and AFTERFALL's balance, and its model and icon are generated
  by AFTERFALL's own code (art is code: see "Art" below). No artwork, texture, mesh, icon, sound, text,
  fictional brand or code from the reference game is used. Brand-like reference ids map to generic
  objects (a fictional soda brand becomes "Soda").
- The `Reference` field of an item lists the reference ids it covers: provenance for coverage counting,
  never shown to players.
- Weapons are game objects with game statistics. Nothing in the catalogue describes how to make or
  modify a real weapon; firearm and explosive families are abstracted (parts, ammunition boxes,
  condition) and carry no assembly or manufacturing steps.

## Taxonomy

`ItemDefinition.Family` is one of `ItemFamilies.All`: household, food, drink, cookware, tool,
melee_weapon, clothing, armor, accessory, bag, medical, firearm, weapon_part, ammunition, explosive,
farming, animal_product, fishing_hunting, camping, light_fire, vehicle_part, construction_material,
industrial_material, electronics, literature, security, furniture, salvage, resource.
`Subcategory` refines it (fruit, saw, torso_outer, ...). `Rarity` (common, uncommon, rare, very_rare)
scales loot weights. The original 41 items keep their ids and `ItemCategory`; the catalogue adds
families on top, so saves, recipes and the economy are unchanged.

The census assigns every reference id a family, a subfamily and a **concept** (a variant group: the
same object in other colours, patterns, sizes or states). AFTERFALL defines one item per concept where
the variants only differ in looks, and separate items where they differ in use.

## Capabilities

An item is described by optional capability blocks; systems act on the blocks an item has, never on
its id.

| Block | Type | What it enables | Rules |
|---|---|---|---|
| `consumable` | `ConsumableEffect` | instant effect when used (bandage, medkit; the original food) | `SurvivalRules.Apply` |
| `food` | `FoodStats` | eating, spoiling, cooking, food poisoning | `FoodRules` |
| `fluid` | `FluidContainerStats` | holding a fluid; fill, pour, drink, empty, boil | `FluidRules` |
| `wear` | `WearableStats` | worn in an equipment slot: insulation, wind and rain, scratch and bite protection | equipment (in progress) |
| `container` | `ContainerStats` | a bag or case with its own slots and weight limit | bag contents in `ItemState.Contents` |
| `readable` | `ReadableStats` | reading time, subject, technology and recipes taught | reading (in progress) |
| `tool` | `ToolStats` | gathering, actions (`Can("saw")`), melee: damage, swing style, knockback, critical hits | `HarvestRules`, combat |
| `art` | `ItemArt` | the shape archetype and parameters of its model and icon | item model kit |
| `loot` | `ItemLoot[]` | where it turns up: loot context (a loot table id), weight, amount | catalogue loot pass |

`CatalogValidator` (called by `ContentValidator`) enforces the rules: vessels, wearables and bags never
stack; values stay in range; returned items, fluids, technologies, recipes and loot contexts exist.

## Item state

`ItemStack.State` is an immutable `ItemState` (null for a plain item):

- `Created`: game hour it was made or found (`ItemClock.Now`, which follows the game clock). Perishable
  food is dated when it first lands in an inventory.
- `Cook`: raw, cooked or burnt.
- `Fluid`, `FluidMl`: the fluid held (`fluids.json`) and how much. Volumes are conserved by pouring.
- `Wet`, `Dirt`: 0..1 for clothing.
- `Contents`: a bag's slots, positions kept; a bag may hold a bag, but not deeper.
- `Name`, `Repairs`.

Stacks merge only when `ItemState.StackKey` matches (everything but the creation time). Merged food takes
the quantity-weighted average age. `Inventory.SpaceFor(id, state)` and `CanFitStacks` count only stacks
that would merge, so transfers and reserved deliveries fail cleanly instead of overflowing.

Food goes stale after `FreshHours` and rotten after `RottenHours` (default twice that). Stale food
nourishes less; rotten food hurts and is likely to make the eater sick. Raw meat, fish and eggs
(`UnsafeRaw`) and untreated water can cause food poisoning: `SurvivalState.Sickness` drains health for
a few game hours. Cooking at a lit campfire or stove (`ItemUseService.Cook`) makes food safe, more
filling and warming.

## Saves

`SlotDto.State` (`ItemStateDto`) stores the state with every field optional. Plain items write exactly
what they wrote before, and older saves load with no state. Unknown fluids and unknown items inside bags
are dropped with a warning, like unknown items elsewhere (`WorldStateMapper.FromDto`).

## Content files

- `Content/items.json`: the original items (unchanged ids).
- `Content/item_packs.json`: the list of catalogue packs, each in `Content/Items/<pack>.json`.
- `Content/fluids.json`: fluids (water, untreated water, milk, juice, coffee, oil, bleach, ...).
- Loot contexts are the world's loot table ids (`kitchen`, `fridge`, `wardrobe`, `toolbox`, `medical`,
  `workshop`, `store`, `counter`, `office`, `study`, `bathroom`, `barn`, `mining`, `general`, ...), so
  catalogue items appear in the containers the world already places.

## Statuses

Every in-scope reference id has one status in `REFERENCE_ITEMS.csv`; only the last counts as complete.

| Status | Meaning |
|---|---|
| DISCOVERED | In the census, in scope, no AFTERFALL item covers it yet. |
| SPECIFIED | An AFTERFALL item covering it is specified in the catalogue sources. |
| REGISTERED | The item is in the shipped content and passes `ContentValidator`. |
| VISUALIZED | Its model and icon are generated by the item model kit (not the generic fallback). |
| IMPLEMENTED | Every capability it has is backed by a working system. |
| INTEGRATED | It can be obtained in normal play: a loot context, a recipe output or a resource yield. |
| TESTED | The automated catalogue sweep exercised it (inventory, save round trip, each capability) and passed. |

Internal reference ids (wound overlays, body parts, test items) are out of scope and listed with the
reason. Nothing is counted as play-tested: no human play-test has happened.
