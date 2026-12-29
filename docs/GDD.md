# AFTERFALL: Game Design (implementation-oriented)

> **Source note.** The full design document `AFTERFALL_Game_Design_Document_v1.docx` (25 sections) was **not present** in the repository or on this machine when development started (searched 2026-11-07). This document adapts the master development brief into a concrete, implementation-facing design. When the original GDD is added, reconcile it here and record deviations in `docs/decisions/`.

## 1. Vision
A single-player 3D open-world game in which a lone survivor rebuilds technology and community after a collapse: **survival → settlement → metalworking → electrification → automation → organised colony → regional civilization**. The player keeps a physical character throughout, and gains strategic tools without losing the grounded survival experience.

Inspirations are used only as genre references (creative construction, dangerous persistent-world survival, production-chain automation, colony management). No protected content is reused.

## 2. Pillars → design rules
| Pillar | Rule in this codebase |
|---|---|
| Consequential survival | Resources are finite or slow to regrow. Death drops carried items in the world. Night and noise raise danger. |
| Transformative progression | Techs unlock new *capabilities* (smelting, power, pumps), not stat bumps. Unlocks come from world activity (`UnlockTrigger`). |
| Interconnected simulation | Inventories, machines, power, construction, AI and saves share one `WorldState`. Machines work while unrendered. |
| Accessible strategy | The strategic camera inspects, selects and configures. It has fog of war, threats are visible only when seen, and it gives no remote building or teleporting. |

## 3. Perspectives & controls
- **Third person:** see README → Controls. Movement feel tuning lives in `PlayerCharacter` (walk 2.4, run 4.6, sprint 7.2, crouch 1.7 m/s; jump 1.05 m).
- **Strategic view (Tab):** elevated angled camera (58° pitch, 18–160 m zoom). Select structures, set machine recipes, switch machines and lights, run and cut cables, plan blueprints. Execution remains physical: the survivor must deliver materials and build.

## 4. World
- **Prototype region:** 512 m × 512 m (`WorldLayout.WorldSize`), with a heightfield of 513² samples and a maximum height of 90 m. It has a lake (south-west), a northern ridge, foothills at the edges, a paved main road and three dirt roads.
- **Points of interest** (designed positions; terrain detail, vegetation and loot vary by seed):
  | POI | Risk | Purpose |
  |---|---|---|
  | Survivor's Clearing (start) | Low | supply crate, fiber, branches, stones |
  | Millbrook (4 houses, clinic) | Medium | food, water, cloth, medicine, tools |
  | Route 9 Gas Station | Low | fuel pumps (generator fuel), store food, scrap |
  | Hartley's Workshop | Medium | mechanical parts, gears, copper wire, ingots |
  | Ridge Substation | High | copper wire, batteries, circuit boards, **generator schematic** |
  | Old Quarry | Medium | iron ore seams (pickaxe), stone, mining cache |
  | Dawson Farm | Low | fiber fields, berries, rope, cloth |
- **Vegetation and resources:** about 1,000 trees (pine and birch, axe required), branch piles, rocks, iron ore, fiber plants, berry bushes, scrap heaps, car wrecks, a burnt transformer and fuel pumps.
- **Vertical slice target:** about 1 km², 8–12 POIs, streaming sectors of about 128 m (not started).

## 5. Survival model
Health, stamina, hunger, thirst, carry weight, body warmth, wounds, clothing, fatigue, nerves and the infection are implemented; 5b and 5c describe the last three and the survivor's skills.
- The day length is 48 real minutes (configurable).
- Hunger empties in 2.2 game days and thirst in 1.4 days at drain ×1. Sprinting costs 1.6× and walking 1.1×.
- At 0 hunger you lose 8 HP per game hour; at 0 thirst, 12 HP per game hour. Health regenerates 4 HP per game hour while hunger and thirst are both ≥ 50.
- Sprinting costs 13 stamina per second. Stamina regenerates at 20 per second after a 0.9 s delay (halved while hungry or thirsty).
- Carry weight: comfortable up to 35 kg, then slower, with a hard cap of 55 kg.
- **Warmth (0–100):** it falls while the felt temperature is below 10 °C (1.3 points per game hour per degree) and recovers above it. Below 30 you are cold: food and water drain 1.35× faster, stamina returns at 0.6× and health does not regenerate. At 0 you freeze, losing 10 HP per game hour. The felt temperature is the outdoor temperature (about 9 °C before dawn to 20 °C mid-afternoon, lower under clouds, rain and wind) plus up to 10 °C under a roof or inside a building, but no warmer than 20 °C (rain and wind are kept off there) plus the strongest nearby heat: a lit campfire gives up to +22 °C within 5 m, a burning furnace +12 °C within 3.5 m. Hot food (a baked potato) restores warmth.
- **Death (standard):** carried items and refunded crafting inputs drop as "Your belongings" (blue beacon). You respawn at your bed or at the start camp. **Hardcore:** permadeath.
- **Difficulty presets:** Exploration, Survival, Hardcore. Each sets enemy density, loot abundance, survival drain, enemy damage, weather severity (storm chance and cold-snap depth), tactical pause and permadeath independently (`GameSettings`).

## 5b. Body and mind
- **Fatigue** grows by 4.5 points a waking hour and falls by up to 10 an hour asleep, depending on the bed, warmth, dryness, pain and stress. The survivor sleeps in beds, sofas, tents, bedrolls, car seats or on the floor for a chosen number of hours; danger wakes them.
- **Nerves.** Panic follows the infected close by; stress follows danger, pain, hunger, dirt and the dead; boredom turns into stress. Each has four steps, and the sum of all penalties is limited, so the survivor can always walk away. Remedies: sleep, reading, music, games, sitting down, tea, alcohol, smoking, coffee, painkillers, sleeping pills, beta blockers and antidepressants.
- **The infection** (option: off, bites, bites and scratches). A bite shows nothing for 12 hours, then queasiness, fever from 36 hours, dying from 60, death at 72. Antibiotics hold it for 12 hours, once. Nothing cures it. The dead survivor rises where they fell and carries everything they had until put down.
- **Falls:** unhurt to 2.3 m; a leg may break from 3.6 m and always does from 6.5 m.
- **Defaults:** sleep and nerves on in new games; bites on Survival and Hardcore, off on Exploration; all three off in older saves. Numbers: [CONDITION.md](CONDITION.md).

## 5c. The survivor and the rules of the world
- **Skills** (levels 0 to 10): Strength, Fitness, Stealth, Blades, Blunt weapons, Firearms, Building, Crafting, Mechanics, Locks, First aid, Cooking, Farming, Fishing, Foraging. Practice is paid for finished work, not for clicks. Skills change how well something is done and never lock a recipe. Learning is scaled by the world's learning rate, the survivor's trade (×1.25), traits, and manuals (×1.5, sets ×2; the best counts).
- **Occupation and traits.** An occupation gives or costs points and brings skills, things and in two cases technologies. Strengths cost points, weaknesses give them, opposites exclude each other, and the total may not be below zero.
- **World rules:** length of a day, weather, stopping time in the strategic view, number and strength of the infected and whether they return, hunger and thirst, learning rate, death, loot, looting time and the outbreak. Difficulty sets them all and each can be changed; those that can change in a running world are also in the pause menu.
- **Runs.** A run is one survivor's game with a name and its own saves. Where one life is the rule, death ends the run: its saves are deleted and the run is remembered with the day, the cause and what was done in it. Otherwise the survivor wakes at their bed, or where they first awoke, and their belongings lie where they fell.

## 5d. The first hours (Kessel Coast)
- The survivor gets off the bus with the key to their own house nearby, which holds food, water, a dressing, matches and a bag. Everything needed for a first tool and a first barricade can be gathered or taken apart by hand.
- **Furniture.** Every cupboard, desk and shelf can be searched once; fitted furniture holds less than free-standing containers (0.4 of a normal roll in homes, 0.7 in shops). Wooden pieces give 1 to 3 planks and some nails, are heard 12 m away and never come back.
- **Doors.** About 30 % of homes and 40 % of shops are locked. A crowbar takes 6 s (18 m of noise), an axe or sledgehammer deals 15 to 35 damage a blow (25 m), and a shoulder has an 8 % chance a try (20 m, 10 stamina, can hurt). A forced lock never locks again, but a padlock still goes on the door.
- **Alarms.** 25 % of shops and 6 % of homes, until day 10. They ring for 90 s, heard at 120 m, and are silenced at the panel.
- **Planks.** Up to four on a closed door, one plank and two nails each, 100 health each. They are broken before the door is. Half come off reusable.
- **Looting** takes time: 1 to 2.5 s for a first look, 0.25 s a stack plus 0.12 s a kilogram. Stepping back, being hurt or closing the window stops it. Can be set to instant.
- **The journal** gives direction, not rewards.

## 6. Items & economy
There are 8 categories: Natural, Salvaged, Processed, Food/Medicine, Tool, Construction, Mechanical, Electrical. Each item has a stable id, name, description, stack size, weight, volume, optional durability, tags, icon code and colour, plus consumable, tool, burn-time or energy data. Economic correctness is a hard requirement (see ARCHITECTURE → Economic invariants).

## 7. Crafting & technology
- Recipes are data: inputs, outputs, station ("" for hand), required tech, duration, category.
- There are three ways to craft: hand crafting (anywhere), workbench station crafting (within 5 m of the station), and machine processing (furnace, workshop, water pump).
- Technology tree (prototype):
  | Tech | Era | Unlocked by | Grants |
  |---|---|---|---|
  | Survival Basics | I | start | tools, shelter pieces, crate, workbench, simple bed, barricade |
  | Metalworking | III | build a workbench + acquire iron ore | furnace, iron tools |
  | Electrification | IV | acquire the generator schematic + smelt 2 ingots | generator, poles, lamps, battery bank, machine workshop |
  | Water Works | V | machine 4 gears | electric water pump |
- Unlocking grants knowledge only. Every material cost still applies.
- **Tools in crafting.** Many hand, workbench and campfire recipes need tools as well as materials: a saw to cut a board, a needle to sew, a chisel or a knife to carve, an anvil, a hammer and tongs to forge, a fleshing tool to scrape a hide, a mortar and pestle to grind herbs. Tools are kept and wear a little with each job; they count when carried or in a crate within reach of the bench (an anvil is too heavy to carry about). The crafting panel names the tools a recipe needs and the missing ones. Machines need no hand tools.
- **Cooking.** A lit campfire is the kitchen. A pot boils pasta, rice and eggs and simmers stews and soups; a pan fries eggs, fish, meat, vegetables and pancakes; a baking tray bakes bread, pies, cakes, cookies, muffins and pizza; a spoon or ladle stirs, a spatula turns, and a grater, rolling pin, strainer, pizza cutter, skewers and a basting brush have their own jobs. A dish cooked in a pot keeps the pot until it is eaten or served into bowls (two from a pot, four from a bucket), and hot dishes warm. Tins are sealed: a tin opener or a knife opens them.
- **Sharpening.** Knives, axes, machetes, blades and other edged tools are sharpened from the inventory with a whetstone or a file: each sharpening brings back about a third of the edge, never more than new, and wears the sharpener.

## 8. Construction
Flow: **Blueprint → materials delivered → construction work → complete**. You can place a blueprint without having the materials. Delivering and working happen by holding E, and a hammer doubles build speed. Snapping: foundations snap edge to edge on a 3 m module, walls snap to foundation edges, and roofs snap above walls. Placement explains every failure: technology, distance, water, support, slope, obstruction, outside the map, a nearby water requirement, or a duplicate. Demolition refunds 50% and spills any contents. Repair costs a share of the build cost proportional to the damage, and needs a hammer.

## 9. Industry
Machines have explicit states: Idle, Working, WaitingForInput, OutputFull, MissingPower, MissingFuel, Damaged, RecipeNotConfigured, Disabled, Unbuilt. Each comes with a human-readable reason. Inputs are consumed at cycle start and outputs are delivered at cycle end. A machine never starts if its outputs cannot fit. Fuel burns only while the machine is working.

Automation levels:
1. **Manual:** the player carries materials (done).
2. **Semi-automatic:** furnace, workshop and pump pull inputs and fuel from player storage crates within 3.5 m and push outputs into them (done).
3. Conveyors (planned).
4. NPC logistics (planned; `ReservedTransfers` exists for it).
5. Regional routes (planned).

## 10. Electricity
Structures with power components form networks: union-find over cables, rebuilt only when the topology changes. Poles relay to everything within 14 m; other parts link to the nearest node within 5–6 m, and cables can also be run manually in the strategic view. Each tick, consumers are sorted by priority (1 critical … 5 optional) and either fully powered or shed with a stated reason. Batteries absorb surplus and cover deficits. Generators burn fuel in proportion to delivered energy (fuel can 600 kJ, charcoal 150 kJ). Lamps draw power only at night.

## 11. Threats
- **Runner** (night 25%, day 8% of spawns; leads announced groups): chase 5.0 m/s (faster than running, slower than sprinting), 35 HP, sight 26 m in a 150° cone, hearing ×1.3, 9 damage, 1.1 s attack cooldown.
- **Breaching:** infected that stop making progress for 2.5 s next to a player-built barrier (wall, doorway, window wall, barricade) batter it for 1.5× their attack damage. This makes noise (14 m), and the player is warned. Crates and machines are never targeted.
- **Prey:** the infected chase the nearest visible living target: the survivor or a recruited colonist.
- **Wanderer:** sight 22 m in a 130° cone (darkness ×0.45–1, crouching ×0.6, sprinting ×1.15), proximity sense 2.5 m (never through walls), hearing of noise events (footsteps 4.5 m, sprinting 13 m, combat 9 m, harvesting 2–10 m). Chase speed 3.1 m/s (slower than running), 12 damage, 1.6 s attack cooldown. It loses the target after 5 s out of sight, then searches the last known position for 12 s.
- **A finite population.** Each 64 m square holds as many infected as its buildings suggest; the first days are gentle and the numbers reach full strength after two and a half days. Those near the survivor step out as bodies, out of sight, and a killed one never returns. The world option "Infected return" decides whether newcomers reach cleared streets: Off, Slow (default: after six days without a visit, 5 % of the missing a day) or Normal (after two days, 25 % a day), never around the base.
- **Noise is the main lever:** anything heard 40 m away draws the streets around, turns hordes and, as gunfire or explosions, raises the threat heat; walls muffle it.
- **Hordes and raids.** Hordes of up to about 40 roam from the second day. Raids (up to 16) come out of the streets and hordes within 600 m of the loudest part of the base, so clearing the surroundings prevents them. Groups of six or more are always announced with a direction before the first one appears, and nobody appears in view, within 50 m of the survivor or within 30 m of a base.
- **Heat** comes from running generators and machines and from lit lamps at night. At heat ≥ 35 at night, a group is announced with a compass direction 30 s before it arrives (15-minute cooldown). A dusk warning is issued every day.
- From the third day some infected crawl, burst into gas, scream for others or wear armour ([INFECTED.md](INFECTED.md)). Wild animals and human factions are planned (sheep are kept as livestock: 11q).

## 11a. Fighting
- **Blows are announced.** An infected raises its arms before it strikes (0.5 s, runners 0.3 s); being out of reach or behind a wall when they come down avoids the blow.
- **Force against poise** decides whether a hit staggers, and a stagger breaks off an attack; after two in a row the infected stands firm for a moment.
- **Weapon classes:** stab (one body, deep critical), slash (two or three), chop (one, may fell), bash, heavy (three, often fells), thrust (long reach). Big weapons can be drawn back for 1.6 times the damage and stamina. Below a quarter of full stamina blows are weaker and slower. A shove does no harm but makes room; an infected on the ground takes double damage.
- **Stealth.** Crouching shortens how near the infected sense the survivor, most of all from behind. A takedown needs a crouched approach from behind: a blade kills, anything else fells.
- **Firearms.** Shots stray by accuracy, aim, movement and rate of fire; head 3.5 times, legs 0.7 times the damage. Blood can be Full, Reduced or Off.

## 11a2. The outbreak (Kessel Coast)
- The city is alive when the game begins and falls while the player watches. Every named place has an hour at which it falls: St Anne with its hospital first, then Northbridge, the port and the wards on the second day, the towns on the third, the last villages on the fifth; at least one hill village holds out. A place goes from calm to uneasy, evacuation, falling and fallen, and the number of infected follows.
- The player learns this only by being there or by radio, and the radio is sometimes wrong. People run, hide, get caught and turn; drivers flee or leave their cars; buses, trains, ferries and flights stop before a district falls.
- On a calm day few people want to leave home; later all they ask for is a bed. Some of those the player does not take in leave, some die, some turn, a few survive.
- Options: First days (default on the coast), Weeks later, No story; and the pace. Details: [OUTBREAK.md](OUTBREAK.md).
- **The city at night** still runs on mains power: windows, shops, signs and street lamps burn, and go out as the night goes on. Places without mains (open country, the valley, old Kesselmouth) stay dark. In a game with an outbreak each district's mains fail while it falls and go off for good 8 to 30 hours after it has fallen; places that hold out keep theirs.

## 11b. Colony (Phase 6 foundation)
- Two survivors (Mara Voss at Dawson Farm, a hauler; Eli Brandt at Hartley's Workshop, a builder) can be recruited by talking to them when you have a free bed. The bed becomes their home.
- In the larger worlds more survivors wait to be found: five around the 2 km region, one on the square of every town and village of the basin, and someone in about one railway station in three. Each has two trades they are good at and a line about themself; some ask for something first (food, clean water, bandages, a medkit), which they take from your backpack when they join.
- In Kessel Coast, aim at a pedestrian on foot and press **E** within four metres. The offer shows their name, the spare bed they need and any supplies they request. A successful invitation transfers them to the settlement under their street identity. If they decline they can finish crossing, wait to talk on the kerb and resume their route.
- **Before they are found** survivors go about their day around their hideout (where they were met): by day they search for food, look for anything useful and keep watch within 6 m of it, an errand every 90 game seconds; at night or with infected hunting within 20 m they stay at it; they stop when someone comes within 5 m to talk. Only near the survivor and on the NavMesh; elsewhere they wait where they are.
- **Morale (0–100):** needs (fed, thirsty, warm, hurt), comforts (a bed of their own, under a roof), company, food in store and memories (a death in the settlement, a new member, finding a home, a hot meal, a night in a bed, an attack) set the mood it moves toward, 6 points per game hour. Work speed runs from 0.7× (no morale) through 1× (50) to 1.15× (100); below 15 a colonist refuses work until morale is back above 30 (they still eat, sleep and warm up). Twelve game hours on strike in a row bring a warning ("If nothing changes, I'm leaving"); at 24 they leave: their job fails cleanly, what they carry is left in a drop, their bed is free again and they walk 70 m away from it, where they become a survivor who can be talked round with a free bed. The others take it badly (−6 for a day).
- **Planner (every 2 s):** creates jobs from base state: deliver missing blueprint materials, build fully supplied blueprints, keep machine inputs at three cycles' worth, keep fuel stocked, carry finished products to storage, refuel generators, and plant (what grew last, else the bed's seed, else any seed in storage), water and harvest planter beds and tilled plots (Farm); breaking the ground for a tilled plot is the survivor's job.
- **Assignment:** urgency bucket (P0–P4) → personal work priority per job type (0 = never, 1–4) → skill-weighted distance. Each job has exactly one owner. Personal needs come first: put away carried items, eat or drink from storage below 35%, sleep in their bed at night.
- **Execution is physical:** walk, pick up, carry (6 slots, 30 kg), deliver, build at the colonist's skill multiplier. Every haul holds a source reservation and a destination reservation (capacity, or a blueprint quota) from claim to delivery. A failure (target destroyed, items gone, fled) releases them, leaves the items with the colonist (later put away), and records the reason for the strategic UI.
- **Safety:** colonists flee infected that are hunting within 9 m (their job fails cleanly), can be wounded and killed, and drop their pack where they fall.
- **Guards** (a profession, off unless set) fight infected within 30 m of the settlement with the best weapon in storage near it. Every blow wears the weapon as the survivor's own do; a broken one is gone (with a notice) and the guard fetches the next, and one worn below 20 % is swapped for a fresh one of the same strength, the worn one going back into storage.
- **Gathering areas (strategic order):** up to six circles (6–30 m, default 14 m) marked on explored land, each allowing any of wood, stone, fiber and food. Colonists with Gather work take one node each (one job per gatherer): they fetch the best suitable tool from storage when the node needs one (an axe for trees, a pickaxe for ore), walk out, harvest up to six times (1.3× the player's time per harvest, scaled by skill; the tool wears and noise is made), and bring the load and the tool back to storage. Salvage (scrap heaps, wrecks, fuel pumps) stays the survivor's job. Each area reports what it found and what is missing ("needs an axe in storage", "no colonist has Gather work"). Removing an area cancels work not yet started there.

- **Comforts.** Games, toys, sports gear, decorations, tableware, things to wash with, curiosities and writing things kept in the settlement's storage cheer its colonists: each kind adds a few points of morale once (games and washing things 3, sport, decorations and tableware 2, the rest 1), so a varied store matters more than a big one. Colonists name them among the reasons for their mood.
- **Meals.** Colonists eat what the settlement stores, the most filling food that will not go to waste first; they leave rotten food, raw meat that needs cooking and tins with nothing to open them, keep the bowl, and are cheered by a hot meal. A stale meal can still upset a stomach.

## 11c. Agriculture
- Seed potatoes (start cache, barn, kitchens) unlock **Agriculture** (era II): planter beds (4 planks + 6 fiber) and tilled plots (no materials, but the ground is broken with a hoe, garden fork or spade, which wears).
- Every seed in the world grows its own crop (cabbages, carrots, wheat, corn, pumpkins, herbs, flowers and some fifty more), each at its own pace, yield and look (leafy, grain, tall, vine or flowering). A plot plants what grew there last, else its own seed, else any seed carried; a seed in the inventory can be planted in the nearest plot. Seed packets are opened for their seeds.
- A crop grows only while *watered*; soil water drains at 0.08 per second. Water with a water bottle (the empty bottle is returned) or irrigate automatically within 10 m of an enabled electric water pump on a powered grid. Seed potatoes grow in 15 minutes of watered time.
- Fertiliser, compost or manure on a plot makes the next crop grow half as fast again; a crop spray (mixed in an empty sprayer), insect repellent or rat poison adds one to its harvest; grass cuttings raked into a rubbish bag mulch a plot, so its soil dries at half the pace until the harvest.
- A harvest gives the crop and some seeds back (potatoes: 3–5, +16 food each, and 1–2 seeds). Grain cut by hand gives half its crop; a scythe or sickle gives all of it.

## 11e. The outdoors
- **Fishing.** At the edge of a lake or river a rod is cast with a hook or a lure carried for its line; bait (worms, chum, guts, roe, a bait fish), a lure and a float bring more bites. Small fish bite often and big ones rarely, a net takes only small fish, and a fish can take the hook with it. Whole fish are cleaned with a knife into fillets.
- **Trapping.** Snares and box, crate, cage and mouse traps are set on the ground and baited with food; in the hours that pass they catch a rabbit, a squirrel, a bird, a mouse or a rat, sooner when baited, and keep it until checked.
- **Camping.** A sleeping bag is laid out and a tent pitched anywhere as a bed: the survivor wakes up there after death, and a colonist can make it their bed. A tent keeps the rain and snow off. Everything packs up again whole, with whatever a trap caught.

## 11f. The workshop's odds and ends
- **Hardware and stock have uses.** Nuts and bolts are turned into mechanical parts with a wrench; hinges and a latch make a wooden toolbox; small iron bands hoop a wooden bucket; a drawer is pried apart with a crowbar for its planks and nails; copper sheet becomes wire; molten iron is poured into a ceramic cast that is used again; a powered workshop welds scrap into sheet with welding rods.
- **Improvising.** A paper clip bends into a hook, a cork into a float, a plastic spoon taped over a hook into a lure; epoxy mends a broken rod; tyre rubber and twine make sandals; a buckle and leather strips make a belt.
- **A compass** in the backpack gives the exact heading under the minimap. A fire board lights fires with nothing from before, slowly and not every time.

## 11g. Masonry, milling and earthworks
- **Brick, glass and clay.** Fired bricks make walls more than twice as strong as wooden ones; a glass panel glazes a window wall; clay tiles and shingles make roofs that do not rot.
- **A fire indoors.** A brick fireplace with a clay-pipe chimney warms a whole room, burns its logs slower than a campfire and cooks like one.
- **Flour.** A quern of two millstones grinds the grain from the fields (wheat, barley and rye sheaves, corn) into flour; a mortar does it by hand, slowly.
- **Earthworks and wire.** Sandbags stack into a wall that needs no foundation; barbed wire cuts the infected that tear at it, so a fence can kill a lone wanderer before it falls; a folding barricade is carried in the backpack and set up across a gap.
- **A pot plant.** A clay pot of earth grows one plant indoors, watered by hand.

## 11h. Wall finishes
- **Making a house a home.** Paint, wallpaper and plaster go on the inside of a settlement's walls: a brush for paint and wallpaper (with a bucket of paste), a trowel for plaster, nothing for spray paint. Plaster fills a damaged wall's cracks.
- **Morale.** A colonist whose bed stands among finished walls is happier for it: a room that looks lived in is one reason more to stay.

## 11i. Vehicle parts
- **Keeping a car on the road.** Wheels go on with a jack and a lug wrench; doors, a hood, a trunk lid, seats and cargo tubs with a wrench; glass with a screwdriver. A foot pump gets soft tyres home but not worn ones.
- **Choosing parts.** Vented brakes stop harder, heavy-duty suspension takes crashes better, a quiet muffler lets the engine be heard less far, a long-range tank and a deep cargo tub carry more; worn parts do less.
- **A flat battery** charges from a running generator through a battery charger clipped on under the hood.
- **A light bar** on the roof flashes and draws the infected from far off, a lure that eats the battery; a hood ornament marks the car as the settlement's.
- **Towing it home.** A car that will not start (no fuel, a dead battery, no key) is hitched with a heavy chain or a hook behind one that does and pulled home on the chain, turning after it like a trailer; the tow drinks fuel and holds the speed down, and nobody can sit in the towed car until it is unhitched.

## 11j. Wounds and first aid
- **Wounds that matter.** The infected's teeth and nails leave scratches, cuts and deep gashes; glass and crashes do their share. A wound bleeds, can go bad, and keeps the body from mending until it is seen to.
- **First aid.** Dress a cut, clean a wound before it goes bad, stitch a gash with a needle and a holder, pull glass out with tweezers, splint a broken leg to walk again; antibiotics or a herbal poultice for an infection, a scalpel to lance one, a stethoscope to catch one early.
- **Choices.** A survivor with no needle can still live through a gash: dressed, it clots in the end. Infection is the slow danger of wounds left dirty.

## 11k. Locks and keys
- **Padlocks.** A padlock on a crate keeps the settlement's hands off the private stock; a combination lets everyone in who should be. A padlocked door keeps colonists without the key on their side of it.
- **Getting past them.** Bolt cutters cut a padlock in seconds, a crowbar prises the hasp off loudly, and a credit card slips a cheap door latch if the survivor is patient.
- **Keys.** Every key opens what its label says; a key blank and a file make a spare to hand a colonist. Car keys come with the car.

## 11l. Radios and portable power
- **The emergency broadcast.** A radio switched on reads the weather a day ahead: the storm tomorrow afternoon, the cold snap tonight. Batteries run down; fresh ones are loot worth carrying.
- **Calling out.** A ham radio on a car battery reaches survivors kilometres away; whoever answers is marked on the map, so the next recruit is a journey, not a search.
- **Walkie-talkies.** Leave one in the settlement's storage and carry the other: your people call you when the infected are on them.
- **Power you carry.** A car battery swapped into a dead car starts it; a portable generator set up anywhere powers a lamp or a workbench; a hose siphons a stranger's tank, and a jerrycan carries fuel from a pump to a car parked out of the hose's reach (twice as fast through a funnel).

## 11m. Screens and music
- **Evenings with power.** A television, a film, a CD player: the settlement's people cheer up while the generator runs, and notice when the fuel runs out. Films need a screen and headphones a player.
- **The dead networks.** Pagers, phones and alarms have nobody on the other end: they are parts.

## 11n. Make-up, instruments and whistles
- **A settlement that feels like home.** Make-up and a mirror, a guitar or a fiddle in the store cheer the settlement's people; an electric guitar needs the generator running, and picks and drum sticks need something to play.
- **A whistle is a lure.** A blast draws the infected within earshot to where it was blown: use it to pull them off something, then move.

## 11o. Tobacco, clean water and a bullhorn
- **Tobacco** keeps the settlement's smokers happier; grow it, cure it, roll it. A pipe wants tobacco.
- **Water** is filled at the lake, boiled at a fire or treated with tablets when there is no fire, all from the backpack.
- **A bullhorn** calls the infected from further off than a whistle.

## 11p. Found devices
- **Thrown, set down or set off from afar.** Pipe bombs, flame traps, smoke bombs and noise makers turn up in workshops.
  Throw one, leave one with a sensor on a path, or set one down and walk away with the radio trigger.
- **Smoke** covers a retreat, **noise** draws a crowd somewhere else, **fire** and **blasts** thin it, and hurt the
  survivor who stands too close.
- **Breathing smoke.** Standing in a smoke cloud bare-faced, the survivor coughs (the infected hear it) and tires, and
  after a few seconds it hurts. A gas mask, an improvised one or a builder's respirator with a filter fitted keeps it
  out until the filter clogs; a new filter is screwed in from the backpack, and a rag or tin filter is packed by hand
  with charcoal.
- **Found, not made.** AFTERFALL has no recipes for devices.
- **An alarm clock** set down rings half a minute later, a lure for the infected that can be picked up and set again.
- **A camera** takes photographs to keep, a roll of film at a time; **an umbrella** held in the rain keeps its chill off.
- **Furniture** set down at the settlement makes it a home: somewhere to sit, a table to eat at, a counter to prepare
  food on and something green growing each cheer the colonists once; a chair left in a crate cheers nobody. Wooden
  chairs, armchairs, stools, benches, tables and counters are built at the workbench; plastic and office chairs and pot
  plants are found.
- **Pictures, mirrors, curtains, clocks, trophies, signs and flags** are hung on a wall where they are aimed, flush on
  it; paintings, posters and maps cheer the colonists as pictures on the walls, the rest as decorations. A skull found
  in a barn is mounted on a shield at the workbench.
- **Yard and street pieces**: garden ornaments cheer the settlement as decorations, and a headstone gives it a place to
  remember the dead; bins, barrels, hay bales, road blocks, cones and pallets cheer nobody but can be set down where
  they are wanted, and the big ones block the infected's way.
- **Storage furniture**: a chest of drawers, a cabinet, a locker, shelves or a safe set down at the settlement is its
  storage like a crate, holding as much as the piece does; colonists use it and a padlock fits it. It is packed up only
  when it is empty.
- **Lamps**: a floor lamp, a lantern or globe post, a garden globe, a bollard or a builder's work light set down within a
  cable's reach of the settlement's grid is wired in and lights at night while the grid has power, drawing its watts
  and, like any lit lamp, the infected's attention; a lamp post carries the cable on. With power at the settlement,
  lamplight in the evenings cheers the colonists.
- **Fridges and freezers**: a fridge or a freezer set down within a cable's reach of the grid is the settlement's
  storage and runs day and night on its power: while it has power, food in a fridge spoils at a quarter of the pace
  and food in a freezer not at all. Colonists put the food that spoils in a cold one before anywhere else. Without
  power it is a cupboard.
- **Cookers and fires**: a kitchen range, a catering range, a fryer or a microwave set down within a cable's reach of
  the grid cooks what a campfire cooks while it has power, drawing it only while someone stands at it to cook. A
  brazier, a kettle grill or a cast-iron wood stove is set down unlit; fed with logs or charcoal and lit with a flame,
  it warms those near it (the stove a room) and cooks like a campfire, and it comes up only once it is out. A toaster,
  a coffee maker, an espresso machine, a hot-dog roller or a popcorn machine at the settlement cheers the colonists
  while it has power.
- **Washrooms and laundry**: sinks, wall basins, flushing toilets, a urinal, a shower set and a towel dispenser at the
  settlement cheer the colonists only while it has running water: an electric water pump with power near its storage.
  A dishwasher or a washer-dryer needs power as well; a camper's chemical toilet needs neither.
- **Amusements, a stage and a gym**: an arcade cabinet, a pinball table or a jukebox set down at the settlement cheers
  the colonists while it has power, and a film projector is a screen to watch. Drums are instruments to play; speakers,
  a guitar amplifier and a microphone stand make a stage that cheers only with power and an instrument to play. A
  multi-gym or a folding mat is somewhere to keep fit. Drinks machines keep food cold on the grid like a fridge, and a
  snack machine holds the settlement's goods.
- **Beds and a sickbay**: a mattress, a folding cot or a hospital gurney set down is a bed: a new recruit can be given
  it, the survivor rests on it to make it the respawn point, and a colonist who sleeps in it is happier for a proper
  bed. A microscope, a drip stand or a medical scale makes a sickbay. A cash register is a small till for goods; a
  turnstile and a satellite dish stand where they are put.
- **Workshop machines on the grid**: an electric blower forge set down by the settlement smelts what a stone furnace
  smelts, fed charcoal or wood, while its blower has power. A bench grinder sharpens a blade with no whetstone, a key
  cutting machine copies a key with no file, and a concrete mixer mixes three buckets of concrete at once, each while it
  has power and someone works at it. A desktop computer, a security console and a bank of security monitors are
  screens; an extractor hood and an air conditioner are fans that freshen the air while there is power. Telephones are
  decorations now the lines are dead; a studio camera on its tripod stands where it is put.
- **A raised plant bed** set down is a plot like a built planter bed: plant any seed in it and keep it watered, by hand
  or from a running pump within 10 m. It is packed up only when nothing grows in it.
- **Salvaged windows** (a sash window, a bathroom window, an aluminium casement, a sliding window) are carried whole and
  taken apart at a workbench with a screwdriver for their glass and frame: the quick way to glaze a window wall without
  a furnace. **Broken glass** melts down in a crucible at a furnace like bottles.
- **A fire extinguisher** from a kitchen or workshop puts out a campfire, a stove or burning fuel a few metres in front
  of the survivor: six bursts, then it is empty.

## 11q. Livestock
- **Sheep graze** by the farms: three at Dawson Farm in the valley, three more at each of the region's two farms, and
  flocks at High Tor on the moor, Oxley, Cragholm and Ashby Cross in the basin. Each has a name, its own fleece colour and
  face, and wanders slowly round where it grazes. It does not block the survivor, and the infected pay it no attention.
- **A leash** clipped to a sheep's collar ([E]) leads it: it follows the survivor at a walk, trots to keep up and runs
  when left behind. One sheep is led at a time. Walking more than 16 m ahead of it or getting into a vehicle lets the
  lead slip: the leash trails from its collar until it is taken up again. Let off the lead within 30 m of a store the
  survivor built, the sheep is **kept** there; anywhere else it grazes where it stands.
- **Kept sheep** get hungry over 16 game hours and thirsty over 10. A **bag of animal feed** set down within 20 m of
  where a sheep is kept feeds it its fill twelve times, and a **water dish** set down and filled (from a bottle of
  water or any vessel of water, [E] at the dish) gives it a drink of 400 ml; a hungry or thirsty sheep walks over, eats or drinks a while
  and goes back to grazing. The empty bag is gone; a bag packed up early keeps what is left. A sheep left a day without
  food or water wanders off from the settlement and is a stray again.
- **The fleece** grows back over three game days while a kept sheep is fed and watered (half as fast for a stray).
  Grown at least a quarter, it is sheared ([R]) crouched at the sheep's side with **sheep shears** (which wear, like a
  blade) or **electric shears** (ten sheep to a box of batteries, refitted from the backpack, and one more wool for a
  closer shave): a full fleece is four wool. Wool spins into yarn.
- **Morale.** A sheep kept at the settlement is "animals to look after" for its colonists (+2); one in an **animal bow
  tie** is a prize (+1). A bow tie goes on a kept or led sheep from the backpack and comes off with Hold X.

## 11d. Audio
All sound is synthesised at runtime: footsteps by distance travelled, harvest impacts by material, combat, infected groans and lunges, machine and generator loops tied to their state, wind and night ambience, UI and warning cues. **Captions** (on by default) describe important sounds with a direction ("[Infected groaning to your left]").

## 11b. Weather and environmental events
- **Fronts:** clear (5–12 game h), overcast (2–6 h), rain (2–5 h) and thunderstorms (1–2.5 h) follow a fixed Markov chain from a saved random stream. Clear skies always cloud over first; storms grow only out of clouds or rain, never in the first 10 game hours. Weather severity scales the storm chance.
- **Warnings:** a storm is foretold about 1.5 game hours before it breaks (thunder from a compass direction); a cold snap three game hours before it sets in. Both appear as toasts, in the HUD and in the strategic panel. The weather is never foretold further ahead than these signs.
- **Rain** waters planter beds in the open, makes fires in the open burn faster and shortens the infected's sight and hearing.
- **Thunderstorms** add wind and throw lightning every 12–40 s. A strike hits the settlement's exposed conductors (poles, lamps, generators, rods; taller ones more often) with a chance of 10 % plus 4 % per exposed conductor (at most 40 %), otherwise open ground. A strike takes half a structure's health; a second breaks it until it is repaired with a hammer. Lightning never destroys anything. A lightning rod takes every strike meant for structures within 18 m. Thunder is a noise the infected hear.
- **Cold snaps** come every two or three days, starting in the evening (never the first night) and lasting 10–16 game hours, dropping the temperature by up to 18 °C at weather severity 1. Countermeasures: campfires (logs or charcoal; colonists keep a lit fire fed and warm up at it), roofs, hot food.
- **Implementation deviation:** disasters other than storms and cold snaps (fires, floods, industrial accidents, disease) are not started.

## 12. Strategic UI
Shows the stockpile, electricity per grid, threat (heat, recently seen infected, announced groups), known locations, the selected structure's status, health and power with actions, world labels for machines, blueprints, POIs and seen infected, and fog of war over unexplored 16 m cells.

## 13. Persistence
Everything listed in the brief's §22 that exists in the prototype is saved: seed and settings, time, player, inventories (with reservations and durability), structures (blueprint progress, machine progress and fuel, generator burner, batteries, power state), cables, resource depletion, drops, zombies, tech progress, exploration, threat state, weather (fronts, cold snaps, warnings), campfires and metrics. The terrain and props are regenerated from the seed.

## 14. Out of scope for the prototype (tracked in the roadmap)
Further NPC professions, work zones, conveyors and pipes, fires, floods and other disasters, factions, wild animals and livestock other than sheep, recorded audio, multiplayer, localisation.
