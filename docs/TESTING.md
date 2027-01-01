# Testing

AFTERFALL is tested at three levels. Run the first two on every change; run the third whenever a licensed Unity Editor is available.

## 1. Headless simulation tests (.NET) — always available
The EditMode test sources in `Assets/Tests/EditMode` are pure NUnit. `tools/dotnet` compiles the simulation exactly as Unity does (netstandard2.1, C# 9) and runs those same files:

```bash
dotnet test tools/dotnet/AfterfallSim.Tests/AfterfallSim.Tests.csproj
```

Faster, the same tests split into parts that run side by side, with one total at the end:

```bash
tools/test.sh                       # everything
tools/test.sh "Threat|Persistence"  # only the classes whose name contains one of these words
```

`AFTERFALL_TEST_PARTS=2` lowers the number of parts on a busy machine. The parts are balanced with the rough seconds in `tools/dotnet/test-weights.txt`; a class missing there still runs.

Requirements: .NET SDK 10 (`brew install dotnet`). On macOS Homebrew installs you may need `export DOTNET_ROOT=/opt/homebrew/opt/dotnet/libexec`. CI runs this on every push to `main` (`.github/workflows/ci.yml`).

| Suite | Covers |
|---|---|
| InventoryTests | stacking, capacity, weight, filters, durability and wear, atomic add/consume, move/merge/split/compact, transfers |
| ReservationTests | item and space reservations, single-use tokens, two-phase transfer tickets, a **3,000-step randomised conservation test** |
| ContentTests | shipped content validates; prototype scope; the industrial chain is reachable; deterministic loot |
| CraftingTests / TechnologyTests | missing ingredients, station requirement, tech locks with explanations, queue consume/deliver/refund, unlock cascade |
| SchedulerTests | per-system tick rates, hitch capping, the 48-minute day |
| ConstructionTests | placement reasons, blueprint delivery and work, cancel and demolish refunds, overflow to the ground, repair cost, destruction spills |
| MachineTests / PowerTests | every machine blocking reason, fuel pause and resume, output full, automation pull/push, missing power, out-of-fuel stop and refuel resume, load-proportional fuel use, priority shedding, batteries, topology rebuild, cable range and poles |
| SurvivalTests / ZombieBrainTests | needs drain, starvation, stamina, consumables, encumbrance; wander, investigate, chase, attack cooldown, search, perception (FOV, darkness, crouch, walls) |
| WorldGeneratorTests | determinism, seed variation, prototype content counts, terrain flattening, exploration |
| ZombieIntegrationTests / ThreatDirectorTests | detect, chase, damage and kill; stealth; fair spawning; announced raids |
| PersistenceTests | full round trip (items, ids, machines mid-cycle, generator burner, reservations, blueprints, durability, tech, exploration), production continues after load, stable re-save, tamper/truncation/newer-schema rejection, migrations, atomic writes and **backup recovery**, slot listing |
| BreachTests / ArchetypeTests | barricade stops, is battered, breaks, then the zombie reaches the player; crates are never targeted; Runner tuning and night spawn mix |
| ColonyTests / ColonySafetyTests | recruiting rules, furnace supply with **item conservation**, blueprint delivery and building, destination destroyed mid-haul (**no loss, no orphaned reservations**, failure recorded), no duplicate job ownership, eating, disabled job types, save/load mid-haul, infected hunting colonists, fleeing, death drops |
| FarmingTests / FarmJobTests | seeds unlock agriculture, growth only while watered, bottle returned, harvest, pump irrigation, crop save/load; grass cuttings mulch a plot once, its soil dries at half a bare plot's pace, the mulch is saved and ends with the harvest, and the rubbish bag comes back; pet food feeds a person, the tin only once opened (the tin kept), dry food leaves them thirsty, none of it spoils; a colonist plants, waters, harvests and replants from storage |
| ToolCraftingTests | a recipe that needs a saw says so, then crafts with one and wears it (kept); a tool in a crate within reach counts and one 30 m away does not; alternatives (a knife carves without a chisel); forging needs an anvil, a hammer and tongs and wears each once; every tool requirement is on a hand, bench or campfire recipe and some item meets it; a blade sharpened with a whetstone up to its full edge, only edged things and only with a whetstone or file; a mortar and pestle grinds herbs and is kept |
| ComfortTests | each comfort kind adds its points once (two decks and dice are one "games"); comforts count in the settlement's crate, not the survivor's backpack, and are missed when taken away; the catalogue has every kind and only known kinds; money and pinecones burn, a magnifying glass inspects, a T-square measures, a magnesium block lights fires, a goblet holds a drink; screens cheer only while a generator runs and go dark when its fuel runs out, films only with a screen in store, a pager is parts and no comfort; make-up, a violin and (with an instrument) a pick cheer, an electric guitar only with the generator running, and a whistle is no comfort; tobacco cheers the smokers and a pipe only with tobacco, rolling papers roll cigarettes |
| OutdoorsTests | a rod is refused away from water and with nothing on its line, then catches a fish from the lake's edge using one worm per cast; a net takes only small fish, and the lightest fish bite far more often than the heaviest; baited snares catch more in 16 hours than bare ones and the catch takes the bait; a snare set from the backpack (not buildable from the menu) catches as days pass, holds one catch and leaves its bait, and packs up with the catch and the bait; a tent refused in water stays in the backpack, pitched it is a dry bed and a respawn point (not beside it), and packs up as worn as it was; a colonist claims a laid-out sleeping bag and names "a warm sleeping bag"; a trap is not settlement storage (no designation, its bait is not food in store); a save keeps the gear set up and a trap rolls the same after the load; every sleeping bag, tent and trap sets up as a non-buildable structure (beds, tents shelter, traps hold their catches) |
| WallFinishTests | paint needs a brush (refused without one, saying so), uses a tin per wall and wears the brush, the same finish twice is refused and another colour replaces it, and the finish survives a save; spray paint needs no brush; wallpaper needs a bucket of paste, which is used up and comes back as an empty bucket; plaster needs a trowel and mends a damaged wall to full health; finishes go on from inside the room only (from outside no wall is in reach and finishing is refused) and only on walls; a colonist's bed among two finished walls adds "a room with finished walls" to their morale, one is not enough |
| TowingTests | a tow chain is refused without one and with nothing parked in front; hitched, it leaves the backpack worn once, the towed car cannot be got into or hitched twice; pulled 20 m, round a corner and on, it follows at the chain's length and turns after the tower, its odometer running and its tank untouched; towing burns more fuel than the same drive alone while the odometer counts only metres; the tow survives a save with the tower's side rebuilt; unhitched, the chain comes back with its wear and the car stays put; a running car is refused, a worn-through hook snaps, a third vehicle cannot join, the creative panel will not move a towed car, and a tow whose tower is gone from a save is let go with its chain in the trunk |
| LivestockTests | every world version has its flocks on its farms (the valley's three at Dawson Farm, nine in the region, High Tor's four in the basin), placed the same for a seed with their own keys; a new game seeds them after everything else, and a save from before there were animals gets the same flock once on load; a leash is needed to lead a sheep, one at a time, which follows at a walk, slips over 16 m or in a vehicle with the leash trailing (taken up again with none in the backpack), grazes where it is let go out in the world and is kept when let go by the settlement's crate; a kept sheep gets hungry and thirsty at its rates, walks to a feed bag and a water dish set down and eats and drinks (the dish filled from bottles of water, refused with none and when full), the last feed leaves no bag, and both pack up with what is left; a neglected sheep wanders off and a stray needs nothing; the fleece grows back in three days kept, half as fast stray, none while hungry; both hand shears give four wool and wear, half a fleece half the wool, under a quarter is too short, electric shears give five and spend a tenth of their batteries, refuse flat and are refitted with a box of batteries; a kept sheep cheers the colonist and one in a bow tie is a prize (refused on a stray, untied again); every sheep, the lead and the feed and water set down survive a save |
| VehiclePartTests | a wheel needs a jack and a wrench (refused without them, naming them), fills the tyres and wears the tools, and is refused on sound tyres or with the engine running; brakes, suspension, muffler and fuel tank change the brake torque, crash damage, engine noise and fuel capacity, a smaller tank waits until the fuel is below it; doors, glass, seats, cargo tubs and the glovebox go on only where they suit (four doors, a cargo floor, a glovebox), door glass replaces a smashed window, a smaller tub waits for the load to fit and fold-flat seats add cargo; the foot pump adds 20 points up to 60 % and refuses worn or shredded tyres; the light bar lures the infected from 55 m and drains the battery until it goes out; the charger needs the hood open and power within 8 m, draws 300 W from a generator, charges about 100 points a game hour, stops when full, comes back off, and waits when the generator runs dry; fitted parts, the light bar and the charger survive a save |
| WoundTests | the infected's blows leave scratches, cuts and deep gashes, the same from the same stream; a cut bleeds 4 health a game hour until dressed, and a bandage is used; a deep gash refuses an adhesive bandage, bleeds at a quarter under a dressing and clots after 6 h, or is stitched with a suture needle held in a needle holder (refused without one, naming it; the needle used, the holder worn), and a needle from the backpack serves the holder; glass refuses a dressing until tweezers take it out, and using a bandage dresses the most pressing wound; a wound left dirty goes bad, does not show until examined with a stethoscope, grows past 10 by itself, stops healing and gives fever; antibiotics clear it; a scalpel lances one that shows and it bleeds again; a wound cleaned and dressed stays clean and heals; a broken leg slows to ×0.6, refuses a bandage and a tongue depressor, splinted walks at ×0.85 and knits; a broken hand doubles a swing's stamina, a tongue depressor splints it; a dirty dressing must be cut off with medical scissors or a knife before a fresh one; wounds survive a save, bleeding kills, and waking up starts unhurt |
| LockTests | a keyed padlock goes on a crate, its key comes into the backpack and opens it, without the key the crate refuses saying what it needs, a second padlock is refused, it unlocks and comes off with its key going with it; a keyed padlock keeps colonists out and hanging open it does not, a combination's three-digit code is told and the settlement knows it; a padlocked door opens for the survivor's key and a colonist carrying it, a door's own lock takes no padlock; bolt cutters cut a padlock off and wear, a crowbar prises one, a door's own lock has no shackle, anything else says what would do; a credit card slips a door's latch in a few tries and has no latch to slip on a padlock; a key blank and a file copy a key, the copy opens the door; a car key and an old plain key both open their car; padlocks, codes and the count survive a save |
| RadioTests | a radio switched on forecasts the storm and the cold snap a day ahead where none is known without it, only a day ahead, and a walkie-talkie hears no broadcast; batteries run down while on, a flat radio goes off and says so, refuses to come on and fresh batteries put it back; a ham radio refuses without a car battery, runs one down 4 % an hour, hears the broadcast and goes off when it is flat; calling out reaches the survivors within the ham radio's range (not beyond), marks each on the map once, takes a few seconds, and a walkie-talkie cannot call; a recruited colonist with an infected by them calls on the walkie-talkie only while the settlement keeps one in storage, once an hour and not out of range; siphoning needs a hose; a car battery swaps into a car with its charge and the old one comes out with the car's; the portable generator sets up as gear, powers a lamp at night and packs away; radios on and survivors heard survive a save |
| WhistleTests | a whistle blown draws an infected 28 m behind the survivor (out of sight) to where it was blown, which it was not coming to before; a bone whistle carries less far and one beyond its reach does not hear it; out of breath, no blast, and a stone is not a whistle; a bullhorn carries further and is shouted through |
| PurifierTests | tablets treat a bottle of lake water without a fire, one tablet a litre, and say so when nothing carried holds untreated water; a big vessel takes more tablets, too few left refuse and change nothing, and the tube is gone with its last tablet |
| DeviceTests | a thrown pipe bomb lies with its fuse lit and goes off after it, killing the infected beside it and sparing the survivor 15 m away, and three metres away it hurts the survivor; a sensor device arms, ignores the survivor and goes off when an infected comes close; a remote one waits for a radio trigger within its range, and its racket is heard; smoke hides the survivor from an infected that saw them in the open; a fire bottle burns where it breaks and goes out; a set device is saved with its times, picked up again before it goes off and not thrown; no recipe makes a device |
| ExtinguisherTests | a burst puts out the campfire in front of the survivor, leaving its fuel to light again, and spends a sixth of the extinguisher; a fire behind the survivor or out of reach is left burning and costs nothing; a burst puts out a fire bottle's burning fuel; the sixth burst empties it |
| FurnitureTests | every piece of furniture has a kind, a real size and is set down as `placed_furniture` with no comfort in store; a chair is set down whole and packed up whole; an armchair, a round table and a fern set down by the settlement's crate cheer its colonist (somewhere to sit, a table, something green) and stop when taken away, while an armchair in the crate cheers nobody; a chair far from the settlement cheers nobody and two chairs are one comfort; a wooden chair is built at the workbench, a small pot is not solid and a long table is; a painting is refused with nothing to hang it on, hangs on a wall whatever the ground, at the height it was hung, and is taken down whole, while a chair aimed at a wall is still set down; a seascape and a mirror hung by the crate cheer the colonist (pictures on the walls, decorations) until the painting is taken down; a cow skull is mounted at the workbench and a mounted one is not broken up; a wheelie bin set down by the crate is solid but cheers nobody, and an arched headstone gives the colonist a place to remember the dead; a chest of drawers set down by the crate holds as many stacks as it says under its own name, is the settlement's storage (designated, padlocked), keeps its planks through a save, and is packed up only when emptied and unpadlocked; a wall cabinet is refused on thin air, hangs on a wall holding its stacks and is taken down; a floor lamp set down by a generator is wired to it, is off by day and dark without fuel, lights at night once the generator is fuelled (drawing its watts, and the colonist has lamplight in the evening), goes dark switched off, stays on the grid through a save and is packed up with its cable; 7 m from a generator a floor lamp is out of a cable's reach where a lantern post is not, and the post carries the cable on to a floor lamp 7.5 m beyond it; a kitchen fridge and a chest freezer set down by a generator are wired to it and are not cold without fuel; fuelled, they draw their watts and, a hundred hours on, bread in the crate is stale while the fridge's has aged a quarter as much and the freezer's not at all; a save keeps the bread's age and the grid; with the generator emptied the freezer's bread goes stale too; the fridge comes up only empty, with its cable; a colonist carries bread from the crate to a cold larder fridge and leaves the planks; the catalogue validator catches a fridge too heavy to carry; a kitchen range set down by a generator is wired to it and, with the survivor at it but no fuel, has no power and bakes no potato; fuelled, it draws its watts and the potato can be baked; walked away from, it is idle and draws nothing; a save keeps it on the grid and it comes up with its cable; a brazier is set down unlit, will not light without fuel, is fed logs and lit with matches, burns, warms at its full warmth a metre off and bakes a potato; burning it will not pack up, and put out it comes up with the log left in it; a coffee maker at the settlement cheers its colonist only once the generator has fuel; a porcelain toilet, a kitchen sink, a washer-dryer and a chemical toilet set down by the settlement: without water or power only the chemical toilet cheers, a fuelled generator alone brings no washroom, a water pump on its grid brings the washroom and the laundry, and switching the pump off or emptying the generator takes the washroom away again; an arcade cabinet, a guitar amplifier, a film projector and a multi-gym set down by the settlement: without power only the multi-gym cheers, a fuelled generator brings the arcade and the screen but no stage until a snare drum is set down beside them, and emptying the generator takes the arcade and the stage away while the drum and the gym still count; a single mattress set down by the settlement is a bed, the free one while the colonist has the bed, and once the colonist sleeps in it they count a proper bed; the survivor resting on it from close by makes it the respawn point; a microscope by the crate makes a sickbay; packed up, the mattress comes back whole; a bench grinder and a key cutting machine set down by a generator are wired to it and, with no fuel, sharpen nothing and copy no key; fuelled, with the survivor at them, they draw their watts, sharpen a dull blade with no whetstone and copy a key from a blank with no file, and walked away from they are idle; a blower forge set down by the generator, given a furnace recipe, its inputs and charcoal, smelts nothing while the generator is empty and makes the recipe once it runs; all three are packed up whole; a raised plant bed set down is a plot, planted and watered it grows and will not be packed up until it is harvested, then comes up whole; a sash window taken apart at a workbench gives a glass panel and planks only with a screwdriver, a sliding window two panels, and six shards of broken glass melt into a crucible of glass at the furnace |
| UtilityTests | a camera gives a photograph a shot until its roll runs out, then is loaded with a new roll; a disposable camera is used up with its roll; an umbrella held in the rain keeps its chill off like a waterproof coat, but not in a storm; an alarm clock set down rings after its time, is heard by the infected, stops and is picked up, also while ticking; a rake gathers compost, a propane tank fills four canisters, a pipe is a comfort and a snow shovel digs |
| MasonryTests | a brick wall takes more than twice a wooden wall's blows (twenty blows bring the wooden one down, not the brick one) and stands only on a foundation; tiled and shingled roofs shelter what is under them; a lit brick fireplace warms 5.5 m away where a campfire does not, makes the same logs last longer and cooks, and cooks nothing cold; a quern mills ten wheat sheaves into flour and corn into corn flour (no quern, no milling), and a mortar does it by hand, needing the `grind` tool and four times as long; a sandbag wall needs no foundation and the infected batter it; barbed wire across an infected's path cuts it to death before the fence breaks, and it never reaches the survivor; a clay pot under a roof gets no rain while one outside does, and grows potatoes watered by hand; a folding barricade is set up from the backpack, holds an infected back while it is battered, and folds up again |
| WorkshopTests | nuts and bolts are refused without a wrench, then turned into mechanical parts with one, and the wrench wears; a drawer is pried apart with a crowbar (not by hand) for planks and nails; iron poured into a ceramic cast gives two ingots and the cast and crucible back; a powered workshop welds scrap into sheet metal only with welding rods; paper clips and a cork make a hook and a float, and epoxy mends a broken rod; a compass gives the heading to the degree only while carried; a blower fan breaks down into an electric motor and odds and ends into paper clips and a rubber band; starter fluid burns, a fire board lights fires less surely than a match, a glazed jar holds two litres |
| KitchenTests | a sealed tin is refused without an opener, eaten with a tin opener (the empty tin and the opener kept) and with a knife (worn); a colonist eats a bowl of stew from the crate, keeps the bowl and remembers a hot meal; colonists leave rotten bread, raw beef and a tin nobody can open, and eat the tin once an opener is in the crate; catalogue food counts as food in store; a beef stew is refused without a spoon, cooked at a campfire, served into two bowls with the pot given back, and a bowl eaten with the bowl kept; every cooking action has a tool, a recipe and a name; dishes give back their pot, pan, saucepan, bucket or bowl, a pot holds two servings, and every tin is sealed |
| CropTests | every catalogue seed names a crop; a seed grows its own crop at its own pace; what E plants (last crop, then the bed's seed, then any seed); fertiliser speeds growth and a spray adds to the harvest until it; a sprayer empties after its uses; grain reaped by hand gives half; a tilled plot needs a tool, costs nothing and wears it; colonists do not till and replant what grew last; the new crop state saved |
| AcceptanceLoopTests | **organic early game** (bare hands → tools → workbench → planks → foundation → drink → save/load → continue) and the **industrial chain** (workbench → metalworking → furnace smelting → electrification → generator + workshop → gears → water works → fuel outage → refuel → resume) |
| PerformanceTests | busy-settlement simulation budget (prints per-system timings) |
| ProgressionTests | on eight generated worlds, a fixpoint over what a new game actually contains (kit, rolled loot, resource nodes, POIs) proves every technology, core building, core recipe (recipes.json) and the items they require **reachable**; every content reference resolves |
| CatalogSweepTests | every catalogue item through an inventory and a save, and each capability through the game's commands (eat, drink, use, swing, harvest, wear, break down, read, carry in a bag, fuel; load, shoot and unload a firearm, its rounds and magazines; fit and remove an accessory; switch on, drain and refill a light; light a campfire; refill with each refill item; plant a seed, fertilise, mulch or spray a plot (mulched soil drying at half the pace); break ground with a tool that tills or digs; reap grain; for each crafting tool action, the cheapest recipe that needs it, refused without the tool and crafted with it, the tool worn; sharpen a dull blade; keep a comfort in a settlement's crate and see a colonist name it (a powered one not until a generator runs, one that needs another with it); a sealed tin refused before it is eaten with an opener, and each tin opener used on one; each piece of tackle cast until a fish bites, each trap set until it catches, each sleeping bag and tent set up as a bed and packed up; each finish put on a wall and each brush and trowel used; each vehicle part fitted to a vehicle it suits, each jack used to change a wheel, each foot pump to pump tyres, and the battery charger charging from a generator; a wound made for each first-aid supply and instrument action and treated with it; every padlock fitted, opened and taken off, every key opening a door labelled for it, every blank cut into a copy, every card slipping a latch, the bolt cutters cutting a padlock off; every radio switched on and doing its work: a broadcast set brings the forecast, a ham radio reaches a survivor within its range, a walkie-talkie brings a colonist's call from the settlement's set; a whistle blown, a blast as loud as the item says; water purification tablets treating a bottle of lake water; every device thrown or set down and set off, with its blast, fire, smoke or racket; every fire extinguisher putting out a campfire in front of the survivor; every camera taking a photograph and every film loading one; every umbrella keeping the rain off; every mask worn in a smoke bomb's cloud keeping the survivor's stamina while its filter is used, and letting the smoke through once it clogs; every filter fitted into a mask it suits; every piece of furniture set down (or hung on a wall, refused without one) by the settlement's crate, its kind named among the colonist's reasons (and not while it is only stored; a fixture names none), a storage piece holding its stacks as the settlement's and refused while a stone is in it, a lamp a light on the grid whose lamplight is named only once the settlement has power, a fridge or a freezer a cold store that, wired to a running generator, draws its watts and keeps bread put in it for four hours, then packed up whole; each cooker that, wired to a running generator with the survivor at it, draws its watts and bakes a potato, and draws nothing once they walk away; each fire set down unlit, lit with matches, burning, warming, baking a potato, refusing to pack up burning and put out; each washroom and laundry piece cheering the colonist only once a water pump by the settlement runs on a fuelled generator; each stage piece cheering only once the settlement has power and an instrument in its crate; each bed a respawn point for the survivor resting on it, and its rest counted by the colonist who sleeps in it; each workshop machine wired to a generator of its own doing its work only once the generator runs: the forge smelting a furnace recipe with charcoal, the grinder sharpening a dull blade, the key cutter copying a key and the concrete mixer able to mix its batch; every raised bed planted, watered, refused packing up while the crop grows, and harvested; the car battery swapped into a car; the hose siphoning a tank it could not without; each tow chain hitching the sedan behind the pickup (refused without it), pulling it 11 m behind 12 m of driving on a taut chain and coming back worn; a jerrycan filled at a fuel pump and poured into a car's tank, and the funnel making a can pour twice as fast; jerrycans found in the world's car trunks; the portable generator set up and giving its watts; at a pasture, a sheep led home 40 m on each leash and kept there, each feed bag and water dish set down (the dish filled from bottles of water) and eaten or drunk from by a hungry or thirsty sheep, then packed up with what is left, each bow tie making the colonist proud of a prize animal, and a full fleece sheared with each pair of shears into four wool, five with the electric ones, which spend a charge); writes `docs/items/evidence/item_sweep.json` with `AFTERFALL_ITEM_EVIDENCE` |
| SmokeTests | bare-faced in a smoke bomb's cloud the survivor loses stamina and gets none back, coughs at once and every few seconds and is hurt only after a few seconds; a gas mask with its filter keeps all of that off and uses its filter; a clogged filter lets the smoke through; a new filter is refused with none or one that does not fit, fitted from the backpack, refused while fresh, and its wear saved with the mask; out of the smoke it stops; each mask takes its own filters and every filter fits a mask |
| GearTests | firearms: loading from a magazine or loose rounds, one round per shot, the shot heard by an infected 30 m away, cooldown, unloading with every round kept, the fullest magazine swapped in, worn weapons jamming more and reloading clearing a jam, shotgun pellets, accessories (one per slot, only where they fit, a weapon light), saving all of it and older saves; lights draining over game time, going out or burning away, refilled, a carried light letting the infected see at night; a new campfire laid unlit, lit with matches (not from afar), a burnt-out fire going cold, rain blowing out more flames |
| RecipeGraphTests | every catalogue recipe can be made from what loot, catalogue loot, resource yields, crops, leftovers, breaking down and other reachable recipes provide; the main chains (clay, steel and tools, bone, leather, yarn) run end to end; a catalogue recipe crafts through the game; every catalogue building (`BuildingDefinition.Pack`: brick walls, clay roofs, the fireplace, the quern…) costs things the player can obtain |
| WearTests / ReadingTests / BagTests | clothing warmth, rain and wind, protection, saved and dropped on death; reading time, relaxing, stopping when moving or hurt, manuals teaching their technology, saved mid-read; bags holding items by slots and weight, carrying them lighter, refusing themselves and non-empty bags |
| SoakTests | a settlement with two colonists, a furnace, crops and threats runs **two in-game days** with a save and reload every quarter-day (validation, reservations, weight, positions); a reloaded game evolves **byte-identically** to the unsaved one for ten minutes |
| RegressionTests | one test per fixed review finding: saved random streams and infected timers, beds of dead colonists, emptied drops, watering with a full pack, clearing a recipe mid-cycle, rerouted raids, saves after content changes (#5), fuel vs ingredient hauls (#6) |

Last result: **155 passed, 0 failed** (see docs/PROGRESS.md for the date and environment).

## 2. Unity compile check — no Unity license required
`tools/unity-compile-check/compile_check.py` compiles every asmdef assembly (runtime, editor, EditMode and PlayMode tests) with the .NET SDK against **Unity's own reference assemblies** and the **source** of the pinned packages, using Unity-like scripting defines. It runs in two passes: `player` (no `UNITY_EDITOR`) and `editor`.

```bash
python3 tools/unity-compile-check/compile_check.py \
  --unity "/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents" \
  --packages "Library/PackageCache"
```

- `--unity` takes either an installed editor or the `Contents` folder extracted from the official installer. Download `https://download.unity3d.com/download_unity/8f082d2fe476/MacEditorInstallerArm64/Unity-6000.3.28f1.pkg` (5.2 GB), then `pkgutil --expand` it and extract `Payload` with `gunzip -c | cpio -id '*Contents/Resources/Scripting/*' '*Contents/Resources/PackageManager/BuiltInPackages/*'`.
- `--packages` takes either the project's `Library/PackageCache` (after Unity has opened the project once) or a folder of registry tarballs extracted as `<name>/package/...` (inputsystem 1.19.0, cinemachine 3.1.7, splines 2.8.2, mathematics 1.3.2, ai.navigation 2.0.14, nuget.newtonsoft-json 3.2.2 from `https://download.packages.unity.com/<name>/-/<name>-<version>.tgz`).
- Limitations: optional integrations (URP inside Cinemachine, uGUI inside the Input System) are compiled out. This checks types and APIs only; it does not run code, import assets or validate scenes and serialization.

It caught two real Unity 6.3 issues before Unity was ever opened: the new `UnityEngine.EntityId` type, and `VisualElement.Add` returning void.

## 3. Unity Test Runner (EditMode + PlayMode) — needs a licensed editor
In the editor, use **Window → General → Test Runner**. From the command line, `tools/run-unity-checks.sh [editmode|playmode|build|tour]` runs any or all steps. It writes XML results, logs and screenshots to `Logs/unity-checks/` and prints a summary with failing tests. Close the project in the editor first, because Unity locks it. The underlying commands are:

```bash
UNITY="/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/MacOS/Unity"
"$UNITY" -batchmode -projectPath . -runTests -testPlatform EditMode -testResults Logs/editmode.xml -logFile -
"$UNITY" -batchmode -projectPath . -runTests -testPlatform PlayMode -testResults Logs/playmode.xml -logFile -
```

PlayMode smoke tests (`Assets/Tests/PlayMode/GameSmokeTests.cs`) load `Main.unity`, start a new game through `GameBootstrap`, and use the Input System test fixture:
- `NewGame_BuildsCoherentWorld`: terrain, camera and more than 300 resource views exist; the player stands on the ground and does not fall through.
- `Keyboard_MovesPlayer`: holding W moves the character more than 2 m; the simulation receives the position.
- `Tab_SwitchesToStrategicCameraAndBack`
- `Harvesting_AddsItemsToInventory`
- `SaveAndLoad_RestoresPlayerAndInventory`

Last result (2026-11-07, 6000.3.28f1): **EditMode 122/122, PlayMode 5/5** (plus the Input System's 2 integration tests, included through `testables`).

The first Unity run failed 7 save tests that pass on .NET. Unity's Mono formats some re-read doubles differently, which broke the save checksum. Engine-specific behaviour like this is why the in-Unity run matters even with a green .NET suite. `PersistenceTests.Checksum_DoesNotDependOnNumberFormatting` now covers it.

### Scripted tour of a build
`-afterfall-tour <dir>` makes the game drive itself (`Presentation/Game/AutoTour.cs`). It:
- captures the main menu;
- starts a Survival game with seed 20261107 and waits for the NavMesh;
- harvests a branch pile and opens the backpack and build menu;
- shows a foundation placement preview;
- spawns a Wanderer and a Runner, then opens the strategic view;
- builds a settlement next to Dawson Farm through the real placement path: bed, crate, workbench, furnace, generator, workshop, lamp, planter beds;
- smelts iron, unlocks Electrification, runs the powered workshop, switches the generator off and on;
- recruits Mara, who stores output, builds a second crate from hauled materials, plants, waters and harvests; puts a deck of cards, a toothbrush and a plate in the crate and checks that she names them among the reasons for her mood (`14_colony_panel`);
- builds a shelter (foundation, walls, doorway, roof). It checks the doorway is passable and that a barricade seals it, then hides inside while an infected batters the wall. It repairs with a hammer, demolishes the barricade and kills the infected with a stone axe;
- lets an infected chase Mara (she flees), makes her hungry (she eats), and recruits Eli, who walks 245 m to the settlement;
- builds a pump outpost on the lake (bottles filled, a bed irrigated);
- runs a pole and cable to a distant lamp (cuts and reconnects it) and adds a battery and two more workshops. At night it switches the generator off to watch the lamp being shed, then back on;
- marks a gathering area over trees in the strategic view and puts a stone axe in the crate; a colonist fetches the axe, chops, and brings the logs and the axe back;
- breaks ground for a tilled plot with a garden hoe (no materials, the hoe wears), fertilises it with manure, plants cabbage seeds, sprays them and mulches the plot with grass cuttings from the inventory (the plot's prompt names the mulch, the rubbish bag comes back), harvests the cabbages, then grows wheat in it (`20d`, the camera on the clearest side of the plot) and cuts it with a scythe for the full harvest;
- at the settlement's workbench opens the crafting panel on a cutting board, which needs a saw (`20e`, the saw marked missing; `20e2` with one carried), makes it (the saw wears), then shows a dull kitchen knife's details (edged, a Sharpen button because a whetstone is carried; `20f`) and sharpens it (`20g`);
- turns on the weather (every other scene keeps a clear sky): rain over the settlement waters the planter bed; in a thunderstorm lightning damages and then breaks an exposed conductor, which is repaired with a hammer, and a lightning rod then takes the strikes near it; a cold snap brings frost, a campfire is built and fed (it stays unlit), lit by hand with matches (the survivor crouches and strikes; `21c2`), warms the survivor and bakes a potato;
- leads one of Dawson's flock home on a leash (`21m_sheep_grazing_by_the_farm`, `21m_sheep_on_the_lead`: it follows on the NavMesh), lets it go by the settlement's crate to keep it, sets down a feed bag and a water dish and pours bottles of water into the dish, watches the sheep eat and drink when hungry and thirsty (`21m_sheep_at_the_feed_bag`), checks Mara is glad of an animal to look after, ties a bow tie on it (`21m_prize_sheep_in_a_bow_tie`) and shears it with electric shears for five wool (`21m_sheep_shorn_for_wool`), then unties the bow tie and packs up the bag and the dish (the sheep stays kept);
- at night switches a torch on with the light key (`23`), equips a pistol, loads it by hand from a magazine (R), and shoots an infected coming out of the dark along the crosshair until it falls (`23b`, `23c`), then switches the torch off;
- checks that Mara sleeps at night, then dies, respawns and recovers the belongings;
- opens the pause menu and the F3 overlay;
- saves and reloads, checking structures, colonists, the crop, the recipe, power links and battery charge;
- checks that the player's own save folder was not touched (the tour saves into `<dir>/Saves`);
- then runs the world-expansion scenes (`AutoTour.Expansion.cs`) in the reloaded game: the creative panel's locked state, enabling developer tools, searching and spawning items into the backpack, the ground and a container, a free flight of more than 200 m without body animation, landing on safe ground, a teleport to the quarry and back, creative building, the diagnostics overlay and the Creative save label (see CREATIVE_DEBUG_MODE.md).
- and finally starts a new game in **Greater Millbrook** (world version 2, `AutoTour.Region.cs`): load and NavMesh times, that the NavMesh is baked in a window and only nearby nodes have views, frame times at the start camp, a teleport to the Ashford bridge (NavMesh over the deck and across it from bank to bank), a drive in the Ashford pickup over the bridge, and visits to Eastgate, Pinecrest and the research station with a screenshot and frame times at each.

Before the game starts it also shows the New Game, Load Game, Settings and Controls screens.

It writes a PNG for each step and `tour-report.txt`, then quits. The report has load times, frame times, a line per check and every error logged. A check that does not hold starts with `FAIL`. Building materials are granted, and the report lists them. Everything else goes through the normal game commands.

`-afterfall-tour-region` runs only the Greater Millbrook scene (about two minutes). `-afterfall-tour-basin` starts a game in the 64 km Kessel Basin and teleports through the city (Old Quarter, terraces, docklands, the river), the snowy Greyspine, the moor, the lake district, the Scar, the coast and Harrowgate, with a screenshot, a streaming check and frame times at each stop, the local map in the city and the world map at the end (about six minutes). `-afterfall-tour-expansion` skips the settlement chapters and runs only the expansion scenes after the new game loads (about a minute), for quick iteration on new features.

`tools/run-unity-checks.sh tour` prints the report and exits non-zero on any `FAIL` line or logged error. It runs the build under `caffeinate -diu`: several checks are timed by the clock, and a sleeping display drops the frame rate to about 40 fps and fails them. `-afterfall-tour-diag` adds:
- lighting comparisons and a scan for large shadow casters;
- a NavMesh path probe through every POI doorway.

```bash
open -W -n Builds/macOS/AFTERFALL.app --args -afterfall-tour "$PWD/Logs/tour" -screen-fullscreen 0 -screen-width 1600 -screen-height 900
```

### Focused scenes
`tools/run-unity-checks.sh scene <a,b,…>` (or `-afterfall-tour <dir> -afterfall-tour-scene <a,b,…>`) tours only the named scenes, on the coast unless `AFTERFALL_TOUR_WORLD` (`-afterfall-tour-world`) says `valley`, `region` or `basin`. `AFTERFALL_BUILD_DIRECTORY` sets where the app is built and toured. The report is written line by line; a scene that throws or reports nothing for 480 s (times the patience) is failed by name and left, and after four the tour ends. `AFTERFALL_TOUR_QUIET_MINUTES` (20) is how long the report may stand still before the app is closed. A failed build ends the run with exit code 1; an older app is never toured in its place.

| Scene | What it shows |
|---|---|
| `runs` | load screen, typing, pause at the wheel, waking up 2 km away, gamepad, the end of a one-life run |
| `combat` | each weapon class at contact, shove, knockdown, stomp, takedown, aimed fire, an infected pushed down a slope (valley or coast) |
| `horde` | bystanders who run, hide and come back; 0, 40 and 90 infected on the Northbridge avenue with frame times; a row of the looks; a street with its own population, a blast that empties the streets, an announced horde |
| `condition` | icons, panic, the sleep window, a night asleep, a fall |
| `skills` | the character window, a level-up, reading, the world rules, stopped time |
| `scavenging` | the arrival, the own house, timed looting, furniture taken apart, planks, the nearby window, the journal, crafting, a forced door, an alarm |
| `outbreak` | a crossing before, during and after the fall; a walker who runs, is caught, lies, rises and has turned; an abandoned car, a bulletin, the stories of a fallen street, the map |
| `facades_approach` | a home and a shop from 26 m to 8 m by day, at dusk, at night and in a power cut; fails if the light of their windows jumps between two steps |
| `facades`, `facades_shops`, `facades_wilds`, `facades_blackout`, `facades_low` | the city by day and night, shopfronts, dark country, a power cut, the Low profile; `facades_old` needs the basin. Run `facades` first when comparing frame costs: buildings visited earlier in the same run add draws |
| `menu` | the living main menu, its pages, leaving it by a load at three moments, its frame cost |
| `screens` | worn bags, inventory and controls at an interface scale of 1.6, the messages of a fight, the journal's log, the map, name plates |
| `room_light`, `room_lift` | one light on the survivor, tools, figures and blood in a room by day, in a storm and under a moon; the light of each storey on lift rides |
| `streets` | roads, kerbs and trees by day, dawn and dusk, in the rain and after it (also valley and region) |
| `bodies`, `kinds` | a street with its dead, and what can be done with them; each uncommon infected alone |
| `windows` | easing open, breaking, clearing, boarding, curtains and climbing, for the survivor and for the infected; a key held at a window while one climbs in, and a plank nailed up while one beats at it; the home page |
| `blackout`, `events`, `fallensky`, `evacuation` | one street and one tap before and after the mains; every city event; smoke over fallen towns by day and night; the post, the list and the last bus. `evacuation` ends the run, so it comes last |
| `cars`, `cars_streets` | the ten vehicles in a row by noon, in low sun, rain and at night, from three sides and with everything open; tired, rusty and damaged ones, a taxi with a found light bar, wrecks, every change of a level of detail on High and on Low; the view from the seat of four of them, also with a flashlight left on; whether each stands on its wheels, the hand finds every handle and the keys at the wheel stand in their row. Then the avenue with sixty more parked cars, by day, by night and on Low, with its cost |
| `fleet` | a street of homes, downtown, a station with taxis, workshops, two barns, a hospital and a police station; what an ambulance and a cruiser hold; three light bars at night and who they call; 0 to 60, braking and a swerve in several kinds, and how high each rides |
| `driving` | a country road through the gears, braking, the verge, the handbrake; bodies at three speeds and a crowd; a damaged car; a wet street and a car alarm |
| `citynight` (parts `citynight_streets`, `_sky`, `_fall`, `_quality`) | avenue, junction, boulevard, shops, an alley, the market, a park and a flat by night, dry and in rain, in a storm and before dawn; the boulevard on all four qualities; the city from a hill and from the coast with and without power; a district losing its power; a burning house; three places at noon. It checks that an alley is darker than the dimmest lit street but not black, that the glow reaches down to the land, that a wet road takes the colour of its signal and that no lamp shines after the fall. About 22 minutes |
| `effects` | for the valley: unexplored land in the strategic view, crowns before the camera, the settlement and a wood at 19:30, 20:00 and 22:00 under a clear sky, clouds and a storm, the brightness setting, lamps. It checks that the ground is never black, that dusk is no dark gap before the night and that no sky with clouds is lighter than a clear one |
| `street_edges` | the edge of the pavement by day, by night and from above, lights for people on foot, crossings with and without lights and how long drivers stand there, oaks beside a road; with the world `valley` the posts of the pump island |
| `fronts` | the same houses through the same cameras from afar (`_far`) and near (`_near`): only the lettering, the door panes and what is seen behind the glass may differ |
| `hud` | what stands on the screen where it is crowded: the lines under the minimap, the waypoint in every direction and behind messages, being carried off from the end of the way, the names over a settlement, messages under a low window, a placement, prompts at a tree, at the dead and at a device going off, the keys at the wheel, a death with the belongings beside the body (coast and `region`) |
| `in_hand` | things carried by their handles, a book read, a jerrycan emptied, and building, mending, tilling and sowing with a tool from the backpack while a tin is picked |
| `sound` | which voices play, on which bus and with which caption, case by case; it writes what it heard and cannot judge how it sounds |
| `sound_car` | the part of `sound` at the wheel alone: rubber, tyre smoke, dust and what the dust costs the GPU |
| `atmosphere`, `atmosphere_draws` | air, mist, beams, ground, surf and mirrors by hour and weather; the draws of the avenue with and without them |
| `fire` (all of it), `fire_flames`, `fire_smoke`, `fire_blast`, `fire_more`, `fire_rooms`, `fire_devices` | every kind of fire lit and dying by day and night, a smoke bomb from outside, inside and walking out, blasts at held moments, extinguisher and lightning, each indoors too; at the end of each part nothing may be left in the air |
| `fire_sight`, `fire_walls`, `fire_above` | five infected in the smoke at 1 to 5 m, with how much of each is left in the picture and whether the simulation hides them; smoke and blasts by a fence, a wall and a house, ten clouds at once; fires from the strategic view at 30, 65 and 130 m |
| `nature`, `nature_drive`, `nature_work`, `nature_crops` | the forest at four hours, every tree and its bark, slopes, a summit, farmland, Low to High and a flight at 80 km/h; a car on a forest road; felling; crops and berries |
| `nature_arrive`, `nature_night` | the first look after a journey and after loading (it checks that the woods stand; look at `nature_80` for what the camera sees); how much lighter a torch and headlights make the way ahead, and that an infected 3 and 6 m before the torch and 6 and 15 m before a car is lit without being burnt out |
| `windows_ui` | 52 windows and pages, each at 14 sizes (three screens, interface scales 0.8 to 1.6, then with a gamepad): nothing cut off, covered or out of reach, no text that asks for a click while the gamepad is used. It leaves a full backpack and built machines behind, so run it by itself or last |

Run `horde` before `outbreak` (its bystanders need streets that still stand), and `scavenging` by itself. Straight after `room_lift` two checks of `outbreak` failed once, for a reason not found.

Do not raise `-afterfall-tour-patience` above 1.6 for the expansion scenes: the steps of the salvage check then last longer than a held key is allowed to pause.

A tour needs an unlocked screen for anything about time or sound: while it is locked, macOS holds frames back and the machine takes no sound. Captures, counts and checks are still good.

Scenes start a new game with `TourRules()` (unlocked street doors, instant looting) unless they are about those rules.

`dotnet test tools/dotnet/AfterfallSim.Tests/AfterfallSim.Tests.csproj -c Release --filter "Name=TheLongMatrix" --logger "console;verbosity=detailed" -- NUnit.ExplicitMode=Relaxed` lives 15 weeks in the valley and two short lives on the coast and prints a balance table (about 3 minutes). Run it before and after changing needs, loot, weather or the infected, and compare the tables: it shows change, not whether the balance is right.

`SaveCoverageTests` fails for a new state property that is not saved; `BackgroundSaveTests` fails when a save shares live objects with the simulation.

### Visual review: model gallery and art previews
Art changes are judged by looking at them. Two tools make that quick:

- **Model gallery** (`Presentation/Game/ModelGallery.cs`, flag `-afterfall-gallery <dir>`). It photographs every model in a lit studio that uses the game's own lighting and post-processing:
  - `structures/`: every building and world container, with machines running and lamps lit, plus placement ghosts and a blueprint;
  - `vehicles/`: every vehicle from the front, side and back, open, worn and in its four levels of detail, and the wrecks;
  - `nodes/`: every resource node, intact and depleted, and side-by-side variants;
  - `props/`: every point-of-interest building and prop;
  - `characters/`: the survivor, colonists and infected (front, back, walking) and every tool in hand;
  - `items/`: every shape of the item model kit at its real size, a page per group, and some in a survivor's hand;
  - `icons/sheet_NN.png`: the in-engine item icons, 144 per sheet;
  - `world/`: a new game (camp, backpack, hotbar, midday, dusk, night, dawn, eye level) and every point of interest from a raised view.

  `tools/gallery.sh [sections] [outdir]` (sections: structures, vehicles, nodes, props, characters, items, icons, world) builds the macOS player and runs it (default: all sections into `Logs/gallery`). It prints `gallery-report.txt` and fails if any error was logged. It also works in a git worktree: the first run clones the main checkout's `Library`. At most `AFTERFALL_UNITY_SLOTS` (default 3) runs build at once.

  ```bash
  tools/gallery.sh structures,characters
  ```

- **ArtPreview** (`tools/dotnet/ArtPreview`) renders the procedural textures and item icons from `Presentation/Art` to PNG without Unity. For each surface it writes a lit 2×2 tile preview (seams, relief), the albedo and the normal map. It writes every item icon at 128 px and a sheet at 128 and 56 px.

  ```bash
  dotnet run -c Release --project tools/dotnet/ArtPreview -- all Logs/art
  ```

  `-- cars <outdir> "van,sedan,l1,front,seat"` draws the vehicle bodies (views front, side, rear, wheel, door, seat, open, lamp, back, pillar, hood, post, mirror, round, dent, jamb, gate, window, plate, plate4, plate12). Use `dented` for damage, `l1`, `l2` or `l3` for the level and `wrecks` for burned vehicles. `-- catalog <outdir>` also names item icons that hardly stand out from their slot.

## Manual playtest script (acceptance scenario)
1. Launch → **New Game** (Survival). You spawn at a camp beside a crate and a cold campfire. Put logs in the campfire (E) and light it: you should feel warmer (HUD warmth bar and "feels … °C").
2. Move (WASD) and rotate the camera (mouse). Explore the forest edge and walk to Millbrook (north-east).
3. Search the crate (E). Gather fiber, branches and stones (E or LMB). Open the backpack (I) and inspect the items.
4. Craft rope ×2 and a stone axe. Equip it (right-click or 1–8). Chop trees.
5. Press B → Workbench → place it (LMB) → hold E to build. At the workbench: Saw Planks.
6. Press B → Foundation, then walls and a doorway. Check that the invalid-placement reasons make sense (slope, trees, no foundation).
7. Craft a stone pickaxe. Mine iron ore at the Old Quarry. You should see the "New technology: Metalworking" toast.
8. Build a furnace, set Smelt Iron Ore, load ore and wood, and collect ingots.
9. Loot the Ridge Substation lockers (dangerous). Getting the schematic plus 2 ingots unlocks Electrification.
10. Build a generator and a workshop within 6 m (they auto-connect). Fuel the generator with a fuel can (gas station pump) or charcoal. Machine gears.
11. Remove the generator's fuel: the workshop shows "No power: generator out of fuel". Refuel: it resumes.
12. Meet an infected: fight (LMB), crouch-sneak or run. Watch the vitals.
13. Tab → strategic view. Select the workshop, change the recipe, inspect the grid, run a cable to a lamp.
13a. In the strategic view, "Mark area…" over nearby trees, put an axe in a crate and check that a colonist with Gather work chops there and brings logs back (the area's line in the panel explains any wait).
13b. Play on into day 2 (or longer): watch for a storm warning, then the storm (rain, wind, lightning, thunder delay). If a pole, lamp or generator is struck, repair it with a hammer (E). From the evening of day 2 or 3 a cold snap is announced three hours ahead: check that a campfire and a roof keep you warm and that colonists warm up at the fire.
14. Esc → save. Quit to desktop. Relaunch → Continue. Check the world, inventories, structures and machines.

Record results, issues and timings (time to first construction, time to first machine output) in docs/PROGRESS.md.

## Known coverage gaps
- No in-engine verification yet: rendering, physics feel, NavMesh baking time, UI layout and scaling, and performance in builds.
- There are no UI automation tests; UI is covered only indirectly by the PlayMode smoke tests.
- The threat director's spawn validity uses distance as a proxy for "out of sight"; it does not check the camera frustum.

## Reconstruction player checks

Run the built player with `-afterfall-tour <new-output-directory>` and one of these mode switches. For matching desktop captures add `-screen-width 1920 -screen-height 1080 -screen-fullscreen 0`. Each mode uses a private tour-save directory.

| Switch | Workload |
|---|---|
| `-afterfall-tour-basin` | Seeded 64 km basin, streaming, station sight lines, upper-floor navigation, cottage rooms and save round trip |
| `-afterfall-tour-scene <a,b,…>` | Only the named focused scenes (`AutoTour.Scenes.cs`; an unknown name lists the ones there are). `-afterfall-tour-world coast\|valley\|region\|basin` picks the world (default coast) |
| `-afterfall-tour-cedar` | Opens both street doors of a paired Cedar Rise house, probes the two independent stairs and captures the frontage |
| `-afterfall-tour-vehicle-parts` | Isolated gas-station vehicle parts, door grip, key, fuel transfer and salvage checks |
| `-afterfall-tour-drive` | A 1.4 km wheel-physics drive along the highway leaving Greater Millbrook, with fuel and an endpoint check |
| `-afterfall-tour-effects` | Stationary baseline, pooled smoke and ember stress, distance culling and capacity recovery |
| `-afterfall-tour-effects -afterfall-tour-profiles` | The effects workload followed by a steady sample on each of the four graphics profiles |

Results appear in `tour-report.txt`. A line beginning with `FAIL` marks an unsuccessful gameplay check. The separate error total counts Unity errors. Save, physics, animation and full-basin census benchmarks have reproducible commands in their [performance](performance/BENCHMARKS.md) and [world](world/WORLD_MASTER_PLAN.md) reports.

New frame-time measurements use the monotonic interval between successive Unity Update callbacks. This includes pauses during streaming or player-loop work. Older reports used Unity's unscaled delta and list the independently measured clock FPS where available. The driver and flight recorders also measure each update while waypoint logic and screenshot captures are active.

The Windows player workflow accepts a draft release tag, an optional package identifier and a tour selection. The default runs the original full regression. Select `cedar` to exercise both entrances and stairways at Lantern Avenue, `drive` for the physical highway route or `basin` for the geographical tour. The workflow checks the ZIP checksum, extracts it using native PowerShell and retains the report and screenshots on the run.

## Revision 2 player checks

From the project root on the licensed Mac, compile the player and use the following editor commands separately. Exit any interactive editor in this checkout before launching another. Use `open Builds/macOS/AFTERFALL.app` for normal play. Choose Kessel Basin, seed 20261107, Creative. [Visit Granary Arcade by ID](world/WORLD_MASTER_PLAN.md#inspect-the-eleven-new-districts).

```sh
UNITY=/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/MacOS/Unity
"$UNITY" -batchmode -projectPath "$PWD" -quit -executeMethod Afterfall.EditorTools.BuildCommands.BuildMacOS -logFile "$PWD/Logs/astra-candidate-build.log"
"$UNITY" -batchmode -job-worker-count 2 -projectPath "$PWD" -runTests -testPlatform EditMode -testFilter 'Basin_BaggageRoom|Basin_PublicCentres|Basin_Atlas|Basin_Eviction|Basin_ParcelContract|Basin_CedarRise' -testResults "$PWD/Logs/astra-verify-edit.xml" -logFile "$PWD/Logs/astra-verify-edit.log"
"$UNITY" -batchmode -job-worker-count 2 -projectPath "$PWD" -runTests -testPlatform PlayMode -testResults "$PWD/Logs/astra-isolated-play.xml" -logFile "$PWD/Logs/astra-isolated-play.log"
```

Run the tours on the built Mac player, from the project root. Keep each report in its own directory. The flag for the atlas selects ten visits, including two returns, followed by a continuous Creative flight. The drive uses a spawned sedan and the normal physics controller. The basin comparison visits the same scripted stops as revision 1.

```sh
APP=Builds/macOS/AFTERFALL.app/Contents/MacOS/AFTERFALL
"$APP" -afterfall-tour "$PWD/Logs/astra-release" -afterfall-tour-basin -afterfall-tour-atlas -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -logFile "$PWD/Logs/astra-release.log"
"$APP" -afterfall-tour "$PWD/Logs/astra-drive" -afterfall-tour-drive -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -logFile "$PWD/Logs/astra-drive.log"
"$APP" -afterfall-tour "$PWD/Logs/astra-regional" -afterfall-tour-basin -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -logFile "$PWD/Logs/astra-regional.log"
```

Use a fresh output name such as `astra-regional-repeat` for each rerun. Read each tour-report.txt for FAIL lines as well as the error count. Entrance visits teleport to the street, open a door via the session within range, then use controller movement. The test checks building membership, floor and the local NavMesh. It exercises the same ID lookup as Creative in a worker. It does not type into the panel. A successful deserialisation only checks the set of seeded floor keys here.

### Suite and high-density checks

Run with the same Mac executable as the other revision-two checks. The suite tour uses scripted controller movement between entrance, corridor and public room. It transfers loot via the inventory API and calls the container window's slide operation in the terminal. The extreme tour takes two city IDs generated from the [regional cartography export](../tools/geography/README.md#full-map-and-linked-floor-plans). It alternates the tower, terminal, dense square and arcade twice.

```sh
APP=Builds/macOS/AFTERFALL.app/Contents/MacOS/AFTERFALL
"$APP" -afterfall-tour "$PWD/Logs/astra-suites" -afterfall-tour-basin -afterfall-tour-atlas -afterfall-tour-suites -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -logFile "$PWD/Logs/astra-suites.log"
tower=$(sed -n 1p "$work/extremes.txt")
dense=$(sed -n 2p "$work/extremes.txt")
"$APP" -afterfall-tour "$PWD/Logs/astra-extremes" -afterfall-tour-basin -afterfall-tour-atlas -afterfall-tour-extremes "$tower" "$dense" -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -logFile "$PWD/Logs/astra-extremes.log"
```

## December 17 cottage, access and streaming checks

Build with Unity 6000.3.28f1. Use separate log and capture destinations, because the player starts a new seeded world on each run. From the project root on macOS, run the following commands in order.

```sh
/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/MacOS/Unity -batchmode -job-worker-count 3 -projectPath "$PWD" -quit -executeMethod Afterfall.EditorTools.BuildCommands.BuildMacOS -logFile "$PWD/Logs/dec17-build.log"
APP=Builds/macOS/AFTERFALL.app/Contents/MacOS/AFTERFALL
tour_basin() {
    label=$1
    shift
    "$APP" -afterfall-tour "$PWD/Logs/$label" -afterfall-tour-basin "$@" -afterfall-tour-patience 2 -job-worker-count 3 -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -logFile "$PWD/Logs/$label.log"
}
tour_basin dec17-verified-bath -afterfall-tour-cottage
tour_basin dec17-verified-paths -afterfall-tour-access
tour_basin dec17-priority -afterfall-tour-atlas -afterfall-tour-extremes 'cb|city_tower|40622_28508|37.8|217|28.8|7|3' 'cb|city_semi|41725_48903|21.6|7.8|12.6|5|3'
tour_basin dec17-repeat -afterfall-tour-atlas -afterfall-tour-extremes 'cb|city_tower|40622_28508|37.8|217|28.8|7|3' 'cb|city_semi|41725_48903|21.6|7.8|12.6|5|3'
```

Check each player log for the save-folder guard, failures, exceptions and logged errors. The player can exit with code zero after a failed gameplay assertion. Search explicitly for `[Tour] FAIL:`. The isolated cottage and access routes remove infected in their disposable test worlds. The timed tour keeps its original behaviour. The access tour starts each approach on a street, checks a complete NavMesh path via each waypoint and follows the corners with the character controller. It measures the semi-detached finishes separately after both walks. The timed tour alternates the large tower, terminal, residential sector and arcade twice. Give the player exclusive access to the project save folder while touring.

The verified local packages from build `3d927e9` are `Builds/macOS/AFTERFALL-Kessel-Dec17-macOS.zip` and `Builds/Cartografia/Kessel-Basin-Dec17.zip`. Verify each from its parent folder with `shasum -a 256 -c filename.zip.sha256`, substituting the archive name. Extract the map folder together and open `Kessel-Basin-zoom.html`. Use `Kessel-Basin-16K.png` for the uninterrupted raster and `Kessel-Basin-revision.html` for the geometry and network filters. The binaries and archives stay out of Git.

Run the packaged player with the same `tour_basin` function. The original plug-in in the Unity output failed strict arm64 signature verification. Its SHA-256 matched the tracked library. The archive uses an ad hoc signature on the copied Effekseer plug-in and application for local use. The source plug-in was left unchanged. This package has no Apple notarization.

```sh
archive=Builds/macOS/AFTERFALL-Kessel-Dec17-macOS.zip
unpacked=$(mktemp -d)
ditto -x -k "$archive" "$unpacked"
codesign --verify --deep --strict --verbose=1 "$unpacked/AFTERFALL.app"
APP="$unpacked/AFTERFALL.app/Contents/MacOS/AFTERFALL"
tour_basin dec17-archive -afterfall-tour-cottage
tour_basin dec17-archive-drive -afterfall-tour-drive
tour_basin dec17-archive-flight -afterfall-tour-atlas
tour_basin dec17-archive-air -afterfall-tour-atlas
tour_basin dec17-archive-suites -afterfall-tour-atlas -afterfall-tour-suites
tour_basin dec17-archive-diag -afterfall-tour-atlas -afterfall-tour-suites -diag-job-temp-memory-leak-validation
tour_basin dec17-archive-homes -afterfall-tour-atlas -afterfall-tour-homes
```

The [travel notes](performance/BENCHMARKS.md#packaged-player-and-continuous-travel) distinguish the two flights. The offline gallery uses the second flight, `dec17-archive-air`, and the first service-building tour. Check the player logs separately for `JobTempAlloc`. Internal engine warnings can appear outside the tour report.

To rebuild the gallery, prepare the comparison captures with the older `764a09c` player and the same settings. Run the following in the same shell after the current visits. The saved older ZIP stays in the local builds directory. A fresh checkout needs the previous build or those baseline captures. Use Node.js and ImageMagick 7 with the `magick` executable on the path.

```sh
previous=$(mktemp -d)
ditto -x -k Builds/macOS/AFTERFALL-Kessel-r3-764a09c-macOS.zip "$previous"
APP="$previous/AFTERFALL.app/Contents/MacOS/AFTERFALL"
tour_basin dec17-before -afterfall-tour-atlas -afterfall-tour-extremes 'cb|city_tower|40622_28508|37.8|217|28.8|7|3' 'cb|city_semi|41725_48903|21.6|7.8|12.6|5|3'
APP="$unpacked/AFTERFALL.app/Contents/MacOS/AFTERFALL"
mkdir -p Builds/Cartografia
node tools/geography/cartography/visits.cjs Logs/dec17 Builds/Cartografia/Recorrido-ASTRA3.html
```

Open the resulting HTML offline. Each view retains the full player frame. In the facade section the first two images have a comparison slider. The generator checks the two plan addresses, display settings, content versions and saved tour reports before writing the file. The game clock and streaming progress can differ between the two captures.

Run the inventory and geometry checks outside Unity. The atlas, raw export and both independent map screens are described in [cartography](../tools/geography/README.md).

```sh
dotnet build tools/dotnet/ArtPreview -c Release
dotnet tools/dotnet/ArtPreview/bin/Release/net10.0/ArtPreview.dll furniture Logs/dec17-clearance 20261107 3 other
```

## District links and freight

Run the normal EditMode, PlayMode and macOS build steps. Use the player commands from the checkout root. Each run writes its own temporary save and checks the player's existing save directory. Use a new output prefix for a repeat.

```sh
player="$PWD/Builds/macOS/AFTERFALL.app/Contents/MacOS/AFTERFALL"
run_basin_route() {
    name="$1"
    shift
    caffeinate -i "$player" -afterfall-tour "$PWD/Logs/links-$name" -afterfall-tour-basin "$@" \
        -afterfall-tour-patience 2 -job-worker-count 3 -screen-fullscreen 0 \
        -screen-width 1920 -screen-height 1080 -logFile "$PWD/Logs/links-$name.log"
}
diag=-diag-job-temp-memory-leak-validation
run_basin_route cottage -afterfall-tour-cottage "$diag"
run_basin_route walk -afterfall-tour-links "$diag"
run_basin_route landings -afterfall-tour-landings "$diag"
run_basin_route freight -afterfall-tour-freight "$diag"
run_basin_route suites -afterfall-tour-atlas -afterfall-tour-suites -afterfall-tour-fittings "$diag"
run_basin_route drive -afterfall-tour-drive
run_basin_route stress -afterfall-tour-atlas -afterfall-tour-extremes \
    'cb|city_tower|40622_28508|37.8|217|28.8|7|3' 'cb|city_semi|41725_48903|21.6|7.8|12.6|5|3'
```

Read both the player log and tour-report.txt. Require zero errors, no FAIL markers, and the final save directory check. Inspect the log separately for JobTempAlloc, delayed releases, exceptions and shutdown messages. The exit code alone does not establish success. The walking checks relocate to the beginning of each independent route, clear hostiles and use the ordinary movement controller for each leg. Only the stress command measures the four-second windows inside each destination. The terrain and navigation timing counters are cumulative maxima.

The cottage command exercises the WC and shower through the views. It supplies a water bottle and a bandage. The links command exercises 15 district paths, both apron connections and the west loading bay. Freight repeats just the airport section. The landing command follows the access path and the deck, then opens each cargo container. The fittings option exercises visible storage in the suite visits and validates the saved store identity.

To reproduce the package checks, use the extracted executable in place of the editor output. Open the app directly from the checkout with the first command to play. For automation set `player` and use the function above. Keep the old player for the baseline run, and use separate names for the repeated stress tours.

```sh
open Builds/macOS/Links1-road/unpacked/AFTERFALL.app
player="$PWD/Builds/macOS/Links1-road/unpacked/AFTERFALL.app/Contents/MacOS/AFTERFALL"
run_basin_route road-drive -afterfall-tour-drive
run_basin_route road-stress -afterfall-tour-atlas -afterfall-tour-extremes \
    'cb|city_tower|40622_28508|37.8|217|28.8|7|3' 'cb|city_semi|41725_48903|21.6|7.8|12.6|5|3'
python3 tools/geography/cartography/timing.py Logs/links-baseline.log Logs/links-stress.log Logs/links-repeat.log
```

The comparison accepts one or more complete player logs. It checks the reported Unity version, device, workers, graphics settings, order, building keys, room counts, floor and navigation hits. The basin tour fixes the seed and survival mode in the new game. Each measurement window has its own frame count, P95, P99 and maximum. The summary takes the median of the eight values in each timing column. The last columns count engine messages in the full logs. A log can pass the movement checks and still contain warnings.

Use the labels `visible-drive` and `visible-stress` with the two road commands above to reproduce the subsequent rendered retry. A transfer timeout followed by a missing vehicle fails the drive, even if Unity logs no engine errors.

The rendered follow-up uses the same road build, settings and routes. Run the drive and stress commands again under `recovery-drive` and `recovery-stress`. The visual check compares `90j_highway_arrival.png` in the original `links-drive` and updated `links-recovery-drive` capture folders. Reproduce the four complete timing rows from the checkout root with the following command.

```sh
python3 tools/geography/cartography/timing.py Logs/links-baseline.log Logs/links-stress.log Logs/links-repeat.log Logs/links-recovery-stress.log
```

For the gameplay-only checks on a locked Mac, use the same executable and working directory. In the shell function above add `-batchmode` immediately after `"$player"`. Use separate labels, as below.

```sh
run_basin_route batch-drive -afterfall-tour-drive
run_basin_route batch-stress -afterfall-tour-atlas -afterfall-tour-extremes \
    'cb|city_tower|40622_28508|37.8|217|28.8|7|3' 'cb|city_semi|41725_48903|21.6|7.8|12.6|5|3'
```

The batch player reported Metal at 640 × 480 and failed to capture the screen. A line beginning with `Captured` only confirms that the tour requested the screenshot. Check the files, every error and the arrival, navigation and terrain assertions separately. The timing comparison rejects these logs. Use an unlocked desktop for a full acceptance run.

## Silo ladder

Run `AFTERFALL_TOUR_WORLD=valley tools/run-unity-checks.sh scene ladder` for a round trip on the normal clock. The report measures every sampled frame from full support through the last rung, with separate peaks for the climb, the uprights and the descent. A hand must be within 1 mm of the moving hold with its palm within 1°. `LadderTests` checks both directions at 30, 60 and 120 Hz. `GraspTests.FingersWrapSiloSteel` measures all five pads against the polygonal steel on each hand of each survivor.

For a close side view, run the following from the project root after building. Set `body=survivor_f` for the other model. The two JPEG sequences run at 30 frames per second.

```sh
body=survivor_m
out="$PWD/Logs/ladder-$body"
mkdir -p "$out"
"${AFTERFALL_BUILD_DIRECTORY:-Builds/macOS}/AFTERFALL.app/Contents/MacOS/AFTERFALL" \
  -afterfall-tour "$out" -afterfall-tour-world valley -afterfall-tour-seed 20261107 \
  -afterfall-tour-scene ladder_motion -afterfall-tour-body "$body" -afterfall-tour-fixed-scale \
  -afterfall-tour-patience 2 -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile "$out.log"
```

## Kessel Coast and native player

Use Unity 6000.3.28f1 with the macOS IL2CPP module and Xcode command line tools. Set `UNITY` to that editor executable. The standard Mac menu, `BuildMacOS`, `BuildMacNative` and `tools/run-unity-checks.sh build` all select IL2CPP for this build and restore the prior scripting backend afterwards. For a development build with the configured backend, use `BuildMacDiagnostic`. Run the [geography checks](../tools/geography/README.md#kessel-coast-world-version-3) to export the same seed, plans and route graph.

```sh
mkdir -p Logs/coast
dotnet test tools/dotnet/AfterfallSim.Tests -c Release
"$UNITY" -batchmode -job-worker-count 0 -disableManagedDebugger -projectPath "$PWD" -runTests -testPlatform EditMode \
    -testFilter Afterfall.Tests.EditMode.CoastTests -testResults "$PWD/Logs/coast/edit.xml" -logFile "$PWD/Logs/coast/edit.log"
"$UNITY" -batchmode -job-worker-count 0 -disableManagedDebugger -projectPath "$PWD" -runTests -testPlatform PlayMode \
    -testResults "$PWD/Logs/coast/play.xml" -logFile "$PWD/Logs/coast/play.log"
AFTERFALL_BUILD_DIRECTORY="$PWD/Builds/macOS/Coast-native" "$UNITY" -batchmode -job-worker-count 0 -disableManagedDebugger \
    -projectPath "$PWD" -quit -executeMethod Afterfall.EditorTools.BuildCommands.BuildMacNative -logFile "$PWD/Logs/coast/native.log"

player="$PWD/Builds/macOS/Coast-native/AFTERFALL.app/Contents/MacOS/AFTERFALL"
run_coast_check() {
    name="$1"
    shift
    caffeinate -i "$player" -afterfall-tour "$PWD/Logs/coast/$name" -afterfall-tour-basin "$@" \
        -afterfall-tour-patience 2 -job-worker-count 3 -screen-fullscreen 0 \
        -screen-width 1920 -screen-height 1080 -logFile "$PWD/Logs/coast/$name.log"
}
run_coast_check before -afterfall-tour-coast -afterfall-tour-neighbourhood -afterfall-tour-coast2
run_coast_check city -afterfall-tour-coast -afterfall-tour-neighbourhood -afterfall-tour-signals
run_coast_check towns -afterfall-tour-coast -afterfall-tour-towns
run_coast_check trip -afterfall-tour-coast -afterfall-tour-services
run_coast_check fit -afterfall-tour-coast -afterfall-tour-fittings
run_coast_check rooms -afterfall-tour-coast -afterfall-tour-rooms
run_coast_check fleet -afterfall-tour-coast -afterfall-tour-fleet
run_coast_check drive -afterfall-tour-coast -afterfall-tour-drive
run_coast_check legacy -afterfall-tour-drive
run_coast_check stress -afterfall-tour-atlas -afterfall-tour-extremes \
    'cb|city_tower|40622_28508|37.8|217|28.8|7|3' 'cb|city_semi|41725_48903|21.6|7.8|12.6|5|3'
```

Read each tour-report.txt and the corresponding log through shutdown. Look for assertions, missing captures, timeouts, exceptions, JobTempAlloc and thread finalization messages. A clean exit code alone is insufficient. The first seven player commands use Kessel Coast. The last two use the original basin. Compare repeated stages on the same player before drawing conclusions from timings.

### Interior walks on Metal

Use the same player, seed, camera, scale and lighting for both versions. The following Bash procedure runs a first pass and can replay its exact tracks from the nine offsets in each `Track` line. Use a fresh output directory for every pass. Let each player close before opening the next one.

```bash
walk_interiors() {
  local app="$1" seed="$2" dir="$3" control="${4:-}" tag room offsets
  local -a tracks=()
  mkdir -p "$dir" || return 1
  if [[ -n "$control" ]]; then
    while read -r tag room offsets; do
      if [[ "$tag" == Track ]]; then tracks+=("-afterfall-tour-track-$room" "$offsets"); fi
    done < "$control/tour-report.txt"
    [[ ${#tracks[@]} == 14 ]] || return 1
  fi
  caffeinate -diu open -W -n "$app" --args -afterfall-tour "$dir" -afterfall-tour-scene room_walk \
    -afterfall-tour-world coast -afterfall-tour-seed "$seed" -afterfall-tour-fixed-scale "${tracks[@]}" \
    -screen-fullscreen 0 -screen-width 1600 -screen-height 900 -logFile "$dir.log" || return 1
  grep -q '^Errors logged: 0$' "$dir/tour-report.txt" && ! grep -q '^FAIL' "$dir/tour-report.txt" &&
    [[ $(grep -c '^Walked ' "$dir/tour-report.txt") == 21 ]]
}
# Set CONTROL and CANDIDATE to absolute .app paths.
for seed in 20261107 20261108; do
  walk_interiors "$CONTROL" "$seed" "$PWD/Logs/base-$seed" || break
  walk_interiors "$CANDIDATE" "$seed" "$PWD/Logs/candidate-$seed" "$PWD/Logs/base-$seed" || break
done
```

Check the route IDs, the nine offsets within 1 mm, the distance and floor error for each walk and the save-folder check. Each room should contain 144 images at 30 Hz. Frames 0–47 show daylight, 48–95 show night with the local lamp schedule, and 96–143 show loss of power. The script tests walking before applying the recorded camera. Compare frame times only when the focus and full-scale counts match the total frame count.

The URP project version must agree with the material upgrade that Unity saved. Test mode can run the upgrader without saving it. After a URP update open a graphical copy and inspect the material and project changes together before committing. The Play Mode suite checks that the actual resource shaders are supported on the active graphics device.

### Interior camera timings

On a new profile High keeps the selected resolution. Existing profiles keep the switch saved in Settings. Always include `-afterfall-tour-fixed-scale` for comparisons and check the pipeline scale as well as the per-frame counters. A saved 3D resolution below 100% is still a lower baseline.

The Mac player uses a 120 FPS timer by default. To compare against display synchronization, turn on **Sync to display (VSync)** in Settings. Check the value in the log after a quality change. Unity presets supply their own sync count, so the preference must be applied after selecting the preset. The Editor and other platforms keep the existing presentation timing.

Add `-afterfall-tour-room-timing pan` to the interior walk command with the same seven track arguments and a fresh output directory. In this mode expect seven `Wall frame time at interior pan` lines instead of the walk and image counts in the helper. Each sample starts at the saved position and heading, settles for two seconds and turns the gameplay camera 360 degrees in twelve seconds. The survivor stays in place. The normal clock runs throughout. There is no second active camera, frame capture or JPEG encoding during measurement.

Keep the game in front and run builds and the Editor separately. Verify High, the original render scale, the reported frame count at full scale, focus on every frame, the save check and the error count. Report slow frames including any wait after LateUpdate. P95 below 16.67 ms still allows missed frames. The native Northbridge cadence run below adds two twenty-second exterior samples.

Use `-afterfall-tour-room-timing night` to repeat the rotation at 21:30 with power on. The camera test checks supply before starting the timer. The stress runner reads the seed and all seven tracks from an earlier Kessel Coast walk. Give each run a fresh directory.

```sh
python3 tools/geography/coast/stress.py Builds/Lamplight/AFTERFALL.app Logs/day-load \
  --jobs 6 --fixed-scale --rooms pan --replay Builds/Lamplight/reports/after-7.txt
python3 tools/geography/coast/stress.py Builds/Lamplight/AFTERFALL.app Logs/night-load \
  --jobs 6 --fixed-scale --rooms night --replay Builds/Lamplight/reports/after-7.txt
```

Change the reference to `after-8.txt` for the other seven rooms. Use `--jobs 0` for an idle control or `--engine-timer` to put the Mac frame limit back on Unity's timer. The report lists both the engine timer and the effective game limit. Check `Focused at` against the entire sample and reject an expired workload. The runner compares every replay coordinate within 1 mm and rejects a different route, missing frame count, incomplete focus or unexpected adaptive scaling.

#### Sharing the Mac GPU

The stress runner can render a separate 1920 × 1080 Metal pass at up to 60 Hz. It compiles the helper with Xcode in a temporary directory. The step count controls how many times the fragment shader evaluates its loop. It is not a percentage of the GPU. The helper submits one buffer at a time and skips catch-up work. Each line in the adjacent `.metal` file gives elapsed seconds, completed passes since the previous line and their total GPU interval in milliseconds. This interval includes scheduling delays. Check the peer's throughput alongside the game's. Compare runs with similar external workloads. The peer and CPU tasks stop on exit and expire after six minutes.

```sh
python3 tools/geography/coast/stress.py Builds/Weaver/AFTERFALL.app Logs/library-load \
  --background --jobs 6 --metal-steps 128 --fixed-scale --rooms pan \
  --repeat-room public --replay Builds/Lamplight/reports/after-8.txt
```

This leaves the approach intact and turns for one minute in Weaver Library. Remove `--repeat-room public` for the standard seven turns. Use `--rooms night` and the other seed for the kitchen. Omit both room and replay arguments for the 1080p street route. To launch the general tour behind other apps, use `AFTERFALL_TOUR_BACKGROUND=1 tools/run-unity-checks.sh tour`.

Background tests use `open -g -j` to ask macOS to launch the player hidden and without activation. Unity can report focus at launch even with another app in front. Keep the focus counts and reject transitions within a measurement. Report these tests separately from foreground runs. They measure actual Update intervals and cannot verify which frames reached the display.

The `Slowest 60` line gives the largest sum over **all** overlapping groups of 60 intervals, before sorting. Above 1,000 ms, one such group failed to sustain 60 FPS. Count individual intervals over 1/60 s separately. For the worst one, compare Update through LateUpdate, work until the next TimeUpdate, the actual timer wait and the remaining time until Update. The requested wait is included in the actual wait. FrameTimingManager can return delayed or missing GPU readings. Do not assign a GPU time to a particular stall from an independent peak.

Add `--require-60` for a strict regression test. It prints every measured stage before failing if even one interval exceeded 1/60 s. A completed run without this flag can still have misses. Keep the log in both cases.

Use `--fixed-limit` to hold the 120 FPS limit under pressure or `--coalesced-timer` to compare with the previous sleep. Use both for the old pacing on the same player. Check the pressure count and precise timer flag in the report. The `Before timer` line splits the first wait into the rest of the frame through the last PostLateUpdate hook and the gap until TimeUpdate. An interruption count is cumulative since launch.

### Mac Editor shutdown

For a graphical session in Unity Hub, open the menu for AFTERFALL, choose [Add command line arguments](https://docs.unity.com/en-us/hub/project-manage), add [`-disableManagedDebugger`](https://docs.unity3d.com/6000.3/Documentation/Manual/EditorCommandLineArguments.html) and save. Hub stores this setting per local project path. It does not travel with a Git checkout. Remove that argument and reopen the project when attaching a C# debugger. Other projects keep their own settings.

The [Mac launcher](../tools/open-mac-editor.command) uses the same argument and checks the raw session log in `Logs/` after exit. With the listener enabled and no client attached, the [Mono debugger agent](https://github.com/Unity-Technologies/mono/blob/7b6365aa/mono/mini/debugger-agent.c) can print `Unable to listen on` when shutdown interrupts its wait. This is separate from thread finalization.

On Apple silicon, Unity 6000.3.28f1 uses Mono even when the game targets IL2CPP. The first import runs [prepare.sh](../tools/mac-editor/prepare.sh) with the Xcode command line tools and the running Editor's plug-in headers. The batch runner also prepares the binary before launching the Editor. Both the local dylib and its importer settings are ignored by Git. After changing the native source with Unity open, close the Editor, run `tools/mac-editor/prepare.sh` and reopen the project. A domain reload keeps the loaded native code.

The [plug-in](../tools/mac-editor/MonoThreadExit.cpp) watches Unity's thread registrations. Its thread-local destructor detaches a worker that is still registered with Mono while its small thread ID is valid. In a diagnostic trace, the later pthread cleanup saw the same registration with ID −1. See [Mono's thread teardown](https://github.com/Unity-Technologies/mono/blob/7b6365aa/mono/utils/mono-threads.c) and [the source of the warning](https://github.com/Unity-Technologies/mono/blob/7b6365aa/mono/utils/hazard-pointer.c). The plug-in requires that exact Mono build. Recheck the runtime, importer constraints and raw controls on a Unity upgrade.

Run `tools/check-unity-exit.sh --baseline` and then `tools/check-unity-exit.sh --interactive` on the same Mac. Each creates a new package-free project under `Logs/`. Only the second includes the plug-in. Both cover a cold start, three workers, a warm serial start, no graphics and two domain reloads on entering and leaving Play Mode. The baseline reports the original count. The corrected run requires zero notices. Both reject incomplete batch exits and temporary allocator diagnostics. The second command also starts the graphical Editor and verifies all four Play Mode state changes. Omit `--interactive` to run only the five batch cases.

On macOS, `tools/run-unity-checks.sh` waits for the Editor to exit after each test suite and build. It checks the full log for thread notices, Mono cleanup and connection cleanup. Apple silicon also requires plug-in registration. A passing test XML alone is insufficient. Batch runs default to zero workers and disable the managed debugger. Set `AFTERFALL_EDITOR_WORKERS=3` to exercise three workers. Interactive preferences are unchanged.

### Mac player shutdown

The Mac build check also rejects `Shader warning in` in the complete build log. When checking shader changes, inspect the target graphics API, the pass counts and the number of variants compiled locally. A cache-only build cannot demonstrate that the changed source compiles cleanly.

On macOS, both standard build commands invoke [the native entry build](../tools/finish-mac-player.sh) after the IL2CPP build. It requires the Xcode command line tools. The universal executable calls Unity's PlayerMain directly, after registering a process-local App Nap preference. This may increase power use behind another window. Explicit command-line and user preferences take precedence. The packaged native player uses three Unity job workers by default in boot.config. An explicit project value takes precedence at build time. Confirm the job queue count in the player log before comparing runs. The package script checks the native assembly, both architectures and the signature. The scene and tour commands wait for shutdown, then reject a missing log or any Mono thread finalization notice in the player log. The batch Editor has its own Mono log.

For native measurements run `Contents/MacOS/AFTERFALL` directly, without `Jugar.command`, `caffeinate` or extra preference arguments. Use the same entry point for both graphics profiles. Retain the unmodified player as an additional control for launch behaviour. The [Mac packaging script](../tools/package-macos.sh) ships the application alone. Verify the extracted bundle with `codesign --verify --deep --strict AFTERFALL.app`. Local ad hoc signing does not provide notarization.

To compare repeated 20-second windows, run `python3 tools/geography/coast/timing.py --pairs old1.log new1.log old2.log new2.log old3.log new3.log`. Supply complete cadence tours in the order shown. The summary gives each run equal weight for the median GPU mean and P95, counts pairs where both fell and sums the frame counts for each budget. Verify the quality preset, render scale, sync and shadow settings against the configuration under test. Older logs can omit these fields. Keep default worker runs separate. See [Northbridge results](performance/BENCHMARKS.md#northbridge-native-startup-and-gpu-time).

For [CPU contention measurements](performance/BENCHMARKS.md#northbridge-under-cpu-load) on a Mac with spare capacity, use the same release player and launch method in each pair. The [stress script](../tools/geography/coast/stress.py) opens one application at a time through Launch Services with three job workers and a 1920 × 1080 window. Use a fresh output name per run. Start with the zero-load control below. A positive `--jobs` value adds the specified number of CPU tasks. Reserve these runs for dedicated test hardware. The separate 4K session described in the benchmarks lost WindowServer during its second run.

```sh
python3 tools/geography/coast/stress.py --jobs 0 path/to/previous/AFTERFALL.app Logs/old1
python3 tools/geography/coast/stress.py --jobs 0 path/to/current/AFTERFALL.app Logs/new1
```

The stress script expects VSync 0 and target 120 by default. Add `--expect-vsync` when testing a previous player with VSync 1 or after enabling display sync in Settings. This verifies the actual setting and leaves it unchanged. Keep it the same across pairs when comparing rendering changes.

For a full-resolution control of the same adaptive Mac build, pass `--fixed-scale`. This applies only to the tour. Check the activation line and the 3D scale counts for each observation. The High preset can adjust the internal 3D resolution independently of the output window. The Settings toggle controls normal play.

Use `--uncapped` with the stress script to pass `-afterfall-tour-uncapped` for a separate throughput run. This requires a player that supports the flag. The change starts after the aerial capture and the player exits at the end of the tour. Confirm VSync 0 and target -1 in the log. Keep those measurements separate from normal pacing. Check the focus count in each window before interpreting unattended tours as foreground performance.

Each task has a six-minute deadline and exits if its parent disappears. The driver stops its CPU tasks when the player exits, when the log reports a WindowServer disconnect or after 90 seconds without log progress. The driver does not terminate the game or other applications. Discard a run if a task ends early or the player fails. The adjacent `.load` file records elapsed seconds, the one-minute system load average and active task count every two seconds. System load includes unrelated work and can lag by a minute. Check the player log for the graphics profile, worker count and clean shutdown. For frames above 25 ms the new tour counts changes in the collection counter, frames spending at least half the interval between Update and LateUpdate, and frames with at least 2 ms of recorded scenery work. Events can overlap. They do not establish which work caused the delay.

Both neighbourhood commands enter the Gullhaven parcel at X 952, Z 3657, walk through the entrance and sample the front room for four seconds. The previous package uses 45 Vine Avenue. In coast3 the address is 43 Pilgrim Avenue. Both continue to the Northbridge bus stop and use the same aerial and street cameras. The new package adds the boulevard and skyline views after timing. It then takes the player to the Northbridge market at (1465, 7069), checks for four agents on the NavMesh and four storage counters, captures the bookstall and square, records frame times and requires every resident to walk more than one metre. Run the measurement without another player or Editor test competing for resources. To inspect coast1 at 107 Elm Avenue use `-afterfall-tour-coast1` instead of `-afterfall-tour-coast2`. The first package lacks the city. To play the new survey choose **New Game**, **Kessel Coast (10 km)** and use the Gullhaven departures crate to take a bus to Northbridge.

Use `python3 tools/geography/coast/timing.py Logs/people/avenue.log Logs/people/previous.log Logs/people/repeat.log` with the full native logs from alternating signal tours in run order. The script compares the Unity version, device, resolution, worker count and starting house, then reports the avenue and market separately. It rejects a missing handover, missing measurements and failed tours. The commands must use the same world seed, revision, graphics settings and camera script. These settings are only partially recorded in older logs. The render columns retain the last reading and add the GPU P95 and median positive draw and triangle counts when recorded. Older players have no sample distribution. Inspect the sample counts in the raw log when counters are missing. See the [pedestrian comparison](performance/BENCHMARKS.md#recruiting-pedestrians-in-kessel-coast).

The optional `-afterfall-tour-signals` stage runs after the avenue measurement. Check the green, amber, red and walk captures. The tour must see a stopped queue on red and four pedestrians crossing more than ten metres on the NavMesh. It signals a moving commuter, waits for a complete stop, takes the wheel via the interaction handler and measures travel under player control. Inspect `at_wheel.png`. The coast EditMode suite separately tests all four approaches over five cycles, entry from an unloaded district, a blocked crossing with mid-crossing saves and a save/load while driving. Leave the flag off when repeating the older player.

For a longer frame sample, repeat the signal run with `-afterfall-tour-cadence`. It retains the four-second measurements and adds a twenty-second observation at each camera. Pass the extended logs separately to `tools/geography/coast/timing.py`. The script rejects comparisons between regular and extended runs because waiting on the avenue changes the traffic clock. Older logs lack the time threshold counters and show `n/a` in those columns. Read the total frames, the counts above 16.67, 25 and 50 ms, the peak recorded scenery integration time, the GC counter delta and the largest available GPU timing together. GPU timings arrive asynchronously. The intervals between Update, LateUpdate and the next Update do not identify a particular thread or function.

The motion shot uses the player's movement input on the pavement, fixes the capture step to 30 Hz and writes 300 frames. Exclude these runs from performance comparisons. Inspect the weight shift, foot contact, arm swing and stops. The character gallery also reports standing movement over an entire clip.

```sh
run_coast_check cadence -afterfall-tour-coast -afterfall-tour-neighbourhood -afterfall-tour-signals -afterfall-tour-cadence
run_coast_check motion -afterfall-tour-coast -afterfall-tour-neighbourhood -afterfall-tour-motion
```

The towns tour visits a broad junction near each of the 18 bus stops at fixed seed 20261107. Check that each walker has an interaction trigger and a named offer. At the final stop the scripted player targets the pedestrian from the kerb. The tour first attempts an invitation without a bed, then supplies a completed bed and the requested item in its isolated world. Inspect `invitation.png` and `settler.png` alongside the one-member and one-view check. The interaction test uses a physics ray and the interaction handler. It does not simulate a human pressing the key. It waits for the streamed signal and pedestrian model, advances the clock to pedestrian release, checks movement and records the camera view. These are brief local observations with teleports between towns. The [street survey](../tools/geography/README.md#coast3-junctions-and-local-traffic) checks all controlled groups over longer intervals in the simulation. The two tests answer different questions.

For an avenue comparison against the markets build, run the same coast3 neighbourhood command in both players and keep the earlier output under `before`. The traffic player checks motion after the central avenue measurement. It snapshots live pedestrians on the NavMesh and active car bodies within 120 m of X 1360, Z 6970. Look for at least two pedestrians travelling over a metre and two cars travelling over five metres within 0.6 m of their simulated poses. Inspect `junction.png`, `pavement.png` and `commute.png` with both motion counts. The [geometry audit](../tools/geography/README.md#northbridge-street-traffic) covers the rest of each route.

The room tour writes `rooms/routes.tsv`. Check the positive step count for each plan and room index and the final count of outside entrances. Positions in the last two columns are local metres. The test uses the standing capsule and open doors in an isolated PhysX scene. The fitting tour separately probes the collider of every interactive furnishing. See [interior verification](world/INTERIOR_GENERATION.md#kessel-coast-verification).

The fleet tour starts at 09:00, moves the test character to each dispatch point and advances the disposable simulation clock to a departure. It then samples the active vehicle body for 1.6 seconds of normal frames, compares world and scene positions and saves four screenshots. The route test in CoastTests covers the original 20 lines and the 23 lines in each Northbridge package, including save recovery. The timetable test checks the 234 or 330 directed passenger and freight bookings for each network. Those bookings use the dispatch desk and advance the clock. They do not depend on hitting a passing vehicle.

For manual testing, choose Kessel Coast and seed 20261107. At the Gullhaven dispatch crate press E, load an item, then use Send next to a destination. Save before departure, reopen the save, then board the same service on foot. Check the arrival locker. Repeat with a full destination crate and free a slot after arrival. The pending item should transfer only once. The automated transport tour calls the station view, dispatch and travel commands and round-trips the save in memory. It does not click through a manual save slot.

To assemble a local comparison sheet, place the earlier Millbrook and district captures under `Logs/links-recovery-drive` and `Logs/links-recovery-stress` and run `python3 tools/geography/coast/evidence.py Logs/coast Builds/Cartografia/Costa Logs` after the tours and cartographic export. Omit the last argument if earlier captures are unavailable. Place the optional 8K image beside the interactive map as `Kessel-Coast-8K.png`. See [observations and limits](performance/BENCHMARKS.md#coastal-traffic-and-interior-access).

### Diagnosing the district loop

The original Atlas tour explicitly requests uncapped throughput. Add `-afterfall-tour-game-timing` to its arguments on a newly built player to retain the launch settings. The two drives never enter AtlasTour. To probe a temporary allocation warning, repeat the identical district IDs with `-diag-job-temp-memory-leak-validation`. Read the process log even when the tour reports zero errors. The release runtime can print an allocation age without a stack. A diagnostic build uses the configured scripting backend and Unity's development runtime.

```sh
AFTERFALL_BUILD_DIRECTORY="$PWD/Builds/macOS/Coast-diagnostic" "$UNITY" -batchmode -job-worker-count 3 \
    -projectPath "$PWD" -quit -executeMethod Afterfall.EditorTools.BuildCommands.BuildMacDiagnostic -logFile "$PWD/Logs/coast/devbuild.log"
player="$PWD/Builds/macOS/Coast-diagnostic/AFTERFALL.app/Contents/MacOS/AFTERFALL"
run_coast_check dev-stress -diag-job-temp-memory-leak-validation -afterfall-tour-atlas -afterfall-tour-extremes \
    'cb|city_tower|40622_28508|37.8|217|28.8|7|3' 'cb|city_semi|41725_48903|21.6|7.8|12.6|5|3'
```

For paired cadence tests, build the native player in a separate output directory with the same editor command and `AFTERFALL_BUILD_DIRECTORY="$PWD/Builds/macOS/Coast-probe"`. Run one process at a time. Keep the two IDs quoted to preserve the pipe characters.

```sh
player="$PWD/Builds/macOS/Coast-probe/AFTERFALL.app/Contents/MacOS/AFTERFALL"
run_coast_check normal -afterfall-tour-game-timing -afterfall-tour-atlas -afterfall-tour-extremes \
    'cb|city_tower|40622_28508|37.8|217|28.8|7|3' 'cb|city_semi|41725_48903|21.6|7.8|12.6|5|3'
run_coast_check unlimited -afterfall-tour-atlas -afterfall-tour-extremes \
    'cb|city_tower|40622_28508|37.8|217|28.8|7|3' 'cb|city_semi|41725_48903|21.6|7.8|12.6|5|3'
```

To repeat with the packaged build, set `player="$PWD/Builds/macOS/ASTRA3/AFTERFALL.app/Contents/MacOS/AFTERFALL"` in the same shell. Use `confirmnormal` and `confirmstress` as the output names for the second pair. Run the evidence exporter afterwards to include their individual reports. The frame peak line records the longest Update to LateUpdate and LateUpdate to next Update intervals independently. The two maxima may belong to different frames.

The Atlas line reports the effective VSync and target frame rate. Streaming lines show the current resident terrain and painting counts at the end of each interval, the change in `GC.CollectionCount(0)` during sampling and the cumulative floor peak. Collection counts are runtime counters, not measurements of pause length or bytes reclaimed.

### Frame pacing and editor shutdown

For the December 17 comparison the control is `Builds/macOS/ASTRA3/AFTERFALL.app` (d5b9146), the intermediate player is `ASTRA3-Pacing` and the final package is `ASTRA3-Fluid`. To repeat, use the three runs below for each available version, changing both the label and the directory. Wait for the Editor and other players to exit. Run from the repository root.

```sh
label=bands
player="$PWD/Builds/macOS/ASTRA3-Fluid/AFTERFALL.app/Contents/MacOS/AFTERFALL"
mkdir -p Logs/pacing
measure_pacing() {
    name="$label$1"
    shift
    caffeinate -i "$player" -afterfall-tour "$PWD/Logs/pacing/$name" -afterfall-tour-basin "$@" \
        -afterfall-tour-patience 2 -job-worker-count 3 -screen-fullscreen 0 \
        -screen-width 1920 -screen-height 1080 -logFile "$PWD/Logs/pacing/$name.log"
}
measure_pacing normal -afterfall-tour-atlas -afterfall-tour-extremes \
    'cb|city_tower|40622_28508|37.8|217|28.8|7|3' 'cb|city_semi|41725_48903|21.6|7.8|12.6|5|3' -afterfall-tour-game-timing
measure_pacing stress -afterfall-tour-atlas -afterfall-tour-extremes \
    'cb|city_tower|40622_28508|37.8|217|28.8|7|3' 'cb|city_semi|41725_48903|21.6|7.8|12.6|5|3'
measure_pacing coast -afterfall-tour-coast -afterfall-tour-drive
```

For the control, set `label=base` and point player to the control executable. The optional intermediate logs use `label=new`. For the consecutive repeat, run the same normal command with the control (`label=againbase`) followed immediately by the final player (`label=againbands`). Repeat this pairing with the stress command. With the control and final logs present run

```sh
python3 tools/geography/cartography/timing.py Logs/pacing/basenormal.log Logs/pacing/bandsnormal.log
python3 tools/geography/cartography/timing.py Logs/pacing/basestress.log Logs/pacing/bandsstress.log
python3 tools/geography/cartography/timing.py Logs/pacing/againbasenormal.log Logs/pacing/againbandsnormal.log
python3 tools/geography/cartography/timing.py Logs/pacing/againbasestress.log Logs/pacing/againbandsstress.log
```

Check the individual floor breakdowns and the named costliest terrain step. The cumulative maxima include work between frame windows. A result of `n/a` means a player predates a counter. The frame comparison rejects mixed settings, incomplete visits and failed navigation. Inspect the raw process logs for warnings through shutdown.

To isolate editor shutdown, start with an empty project that contains no game assemblies or package dependencies. Set UNITY to the applicable Unity executable. For the second control use `version=6000.3.31f1`, `revision=52445af23368` and that editor's path. Keep AFTERFALL on its pinned version.

```sh
version=6000.3.28f1
revision=8f082d2fe476
mkdir -p Logs/pacing
blank=$(mktemp -d "$PWD/Logs/pacing/empty-XXXXXX")
mkdir -p "$blank/Assets" "$blank/Packages" "$blank/ProjectSettings"
printf '{"dependencies": {}}\n' > "$blank/Packages/manifest.json"
printf 'm_EditorVersion: %s\nm_EditorVersionWithRevision: %s (%s)\n' "$version" "$version" "$revision" > "$blank/ProjectSettings/ProjectVersion.txt"
"$UNITY" -batchmode -job-worker-count 3 -projectPath "$blank" -quit -logFile "$blank.log"
grep -E 'prematurely finalized|JobTempAlloc|Exiting batchmode' "$blank.log"
```

Read the exit code and the log independently. The last command only selects lines from the saved file. The [measurements](performance/BENCHMARKS.md#frame-pacing-and-scene-changes) distinguish Unity Editor from the packaged IL2CPP application.
