# Testing

AFTERFALL is tested at three levels. Run the first two on every change; run the third whenever a licensed Unity Editor is available.

## 1. Headless simulation tests (.NET) — always available
The EditMode test sources in `Assets/Tests/EditMode` are pure NUnit. `tools/dotnet` compiles the simulation exactly as Unity does (netstandard2.1, C# 9) and runs those same files:

```bash
dotnet test tools/dotnet/AfterfallSim.Tests/AfterfallSim.Tests.csproj
```

Requirements: .NET SDK 10 (`brew install dotnet`). On macOS Homebrew installs you may need `export DOTNET_ROOT=/opt/homebrew/opt/dotnet/libexec`. CI runs this on every push to `main` (`.github/workflows/simulation-tests.yml`).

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
| FarmingTests / FarmJobTests | seeds unlock agriculture, growth only while watered, bottle returned, harvest, pump irrigation, crop save/load; a colonist plants, waters, harvests and replants from storage |
| ToolCraftingTests | a recipe that needs a saw says so, then crafts with one and wears it (kept); a tool in a crate within reach counts and one 30 m away does not; alternatives (a knife carves without a chisel); forging needs an anvil, a hammer and tongs and wears each once; every tool requirement is on a hand, bench or campfire recipe and some item meets it; a blade sharpened with a whetstone up to its full edge, only edged things and only with a whetstone or file; a mortar and pestle grinds herbs and is kept |
| ComfortTests | each comfort kind adds its points once (two decks and dice are one "games"); comforts count in the settlement's crate, not the survivor's backpack, and are missed when taken away; the catalogue has every kind and only known kinds; money and pinecones burn, a magnifying glass inspects, a T-square measures, a magnesium block lights fires, a goblet holds a drink; screens cheer only while a generator runs and go dark when its fuel runs out, films only with a screen in store, a pager is parts and no comfort; make-up, a violin and (with an instrument) a pick cheer, an electric guitar only with the generator running, and a whistle is no comfort; tobacco cheers the smokers and a pipe only with tobacco, rolling papers roll cigarettes |
| OutdoorsTests | a rod is refused away from water and with nothing on its line, then catches a fish from the lake's edge using one worm per cast; a net takes only small fish, and the lightest fish bite far more often than the heaviest; baited snares catch more in 16 hours than bare ones and the catch takes the bait; a snare set from the backpack (not buildable from the menu) catches as days pass, holds one catch and leaves its bait, and packs up with the catch and the bait; a tent refused in water stays in the backpack, pitched it is a dry bed and a respawn point (not beside it), and packs up as worn as it was; a colonist claims a laid-out sleeping bag and names "a warm sleeping bag"; a trap is not settlement storage (no designation, its bait is not food in store); a save keeps the gear set up and a trap rolls the same after the load; every sleeping bag, tent and trap sets up as a non-buildable structure (beds, tents shelter, traps hold their catches) |
| WallFinishTests | paint needs a brush (refused without one, saying so), uses a tin per wall and wears the brush, the same finish twice is refused and another colour replaces it, and the finish survives a save; spray paint needs no brush; wallpaper needs a bucket of paste, which is used up and comes back as an empty bucket; plaster needs a trowel and mends a damaged wall to full health; finishes go on from inside the room only (from outside no wall is in reach and finishing is refused) and only on walls; a colonist's bed among two finished walls adds "a room with finished walls" to their morale, one is not enough |
| VehiclePartTests | a wheel needs a jack and a wrench (refused without them, naming them), fills the tyres and wears the tools, and is refused on sound tyres or with the engine running; brakes, suspension, muffler and fuel tank change the brake torque, crash damage, engine noise and fuel capacity, a smaller tank waits until the fuel is below it; doors, glass, seats, cargo tubs and the glovebox go on only where they suit (four doors, a cargo floor, a glovebox), door glass replaces a smashed window, a smaller tub waits for the load to fit and fold-flat seats add cargo; the foot pump adds 20 points up to 60 % and refuses worn or shredded tyres; the light bar lures the infected from 55 m and drains the battery until it goes out; the charger needs the hood open and power within 8 m, draws 300 W from a generator, charges about 100 points a game hour, stops when full, comes back off, and waits when the generator runs dry; fitted parts, the light bar and the charger survive a save |
| WoundTests | the infected's blows leave scratches, cuts and deep gashes, the same from the same stream; a cut bleeds 4 health a game hour until dressed, and a bandage is used; a deep gash refuses an adhesive bandage, bleeds at a quarter under a dressing and clots after 6 h, or is stitched with a suture needle held in a needle holder (refused without one, naming it; the needle used, the holder worn), and a needle from the backpack serves the holder; glass refuses a dressing until tweezers take it out, and using a bandage dresses the most pressing wound; a wound left dirty goes bad, does not show until examined with a stethoscope, grows past 10 by itself, stops healing and gives fever; antibiotics clear it; a scalpel lances one that shows and it bleeds again; a wound cleaned and dressed stays clean and heals; a broken leg slows to ×0.6, refuses a bandage and a tongue depressor, splinted walks at ×0.85 and knits; a broken hand doubles a swing's stamina, a tongue depressor splints it; a dirty dressing must be cut off with medical scissors or a knife before a fresh one; wounds survive a save, bleeding kills, and waking up starts unhurt |
| LockTests | a keyed padlock goes on a crate, its key comes into the backpack and opens it, without the key the crate refuses saying what it needs, a second padlock is refused, it unlocks and comes off with its key going with it; a keyed padlock keeps colonists out and hanging open it does not, a combination's three-digit code is told and the settlement knows it; a padlocked door opens for the survivor's key and a colonist carrying it, a door's own lock takes no padlock; bolt cutters cut a padlock off and wear, a crowbar prises one, a door's own lock has no shackle, anything else says what would do; a credit card slips a door's latch in a few tries and has no latch to slip on a padlock; a key blank and a file copy a key, the copy opens the door; a car key and an old plain key both open their car; padlocks, codes and the count survive a save |
| RadioTests | a radio switched on forecasts the storm and the cold snap a day ahead where none is known without it, only a day ahead, and a walkie-talkie hears no broadcast; batteries run down while on, a flat radio goes off and says so, refuses to come on and fresh batteries put it back; a ham radio refuses without a car battery, runs one down 4 % an hour, hears the broadcast and goes off when it is flat; calling out reaches the survivors within the ham radio's range (not beyond), marks each on the map once, takes a few seconds, and a walkie-talkie cannot call; a recruited colonist with an infected by them calls on the walkie-talkie only while the settlement keeps one in storage, once an hour and not out of range; siphoning needs a hose; a car battery swaps into a car with its charge and the old one comes out with the car's; the portable generator sets up as gear, powers a lamp at night and packs away; radios on and survivors heard survive a save |
| WhistleTests | a whistle blown draws an infected 28 m behind the survivor (out of sight) to where it was blown, which it was not coming to before; a bone whistle carries less far and one beyond its reach does not hear it; out of breath, no blast, and a stone is not a whistle; a bullhorn carries further and is shouted through |
| PurifierTests | tablets treat a bottle of lake water without a fire, one tablet a litre, and say so when nothing carried holds untreated water; a big vessel takes more tablets, too few left refuse and change nothing, and the tube is gone with its last tablet |
| DeviceTests | a thrown pipe bomb lies with its fuse lit and goes off after it, killing the infected beside it and sparing the survivor 15 m away, and three metres away it hurts the survivor; a sensor device arms, ignores the survivor and goes off when an infected comes close; a remote one waits for a radio trigger within its range, and its racket is heard; smoke hides the survivor from an infected that saw them in the open; a fire bottle burns where it breaks and goes out; a set device is saved with its times, picked up again before it goes off and not thrown; no recipe makes a device |
| ExtinguisherTests | a burst puts out the campfire in front of the survivor, leaving its fuel to light again, and spends a sixth of the extinguisher; a fire behind the survivor or out of reach is left burning and costs nothing; a burst puts out a fire bottle's burning fuel; the sixth burst empties it |
| FurnitureTests | every piece of furniture has a kind, a real size and is set down as `placed_furniture` with no comfort in store; a chair is set down whole and packed up whole; an armchair, a round table and a fern set down by the settlement's crate cheer its colonist (somewhere to sit, a table, something green) and stop when taken away, while an armchair in the crate cheers nobody; a chair far from the settlement cheers nobody and two chairs are one comfort; a wooden chair is built at the workbench, a small pot is not solid and a long table is; a painting is refused with nothing to hang it on, hangs on a wall whatever the ground, at the height it was hung, and is taken down whole, while a chair aimed at a wall is still set down; a seascape and a mirror hung by the crate cheer the colonist (pictures on the walls, decorations) until the painting is taken down; a cow skull is mounted at the workbench and a mounted one is not broken up; a wheelie bin set down by the crate is solid but cheers nobody, and an arched headstone gives the colonist a place to remember the dead; a chest of drawers set down by the crate holds as many stacks as it says under its own name, is the settlement's storage (designated, padlocked), keeps its planks through a save, and is packed up only when emptied and unpadlocked; a wall cabinet is refused on thin air, hangs on a wall holding its stacks and is taken down; a floor lamp set down by a generator is wired to it, is off by day and dark without fuel, lights at night once the generator is fuelled (drawing its watts, and the colonist has lamplight in the evening), goes dark switched off, stays on the grid through a save and is packed up with its cable; 7 m from a generator a floor lamp is out of a cable's reach where a lantern post is not, and the post carries the cable on to a floor lamp 7.5 m beyond it |
| UtilityTests | a camera gives a photograph a shot until its roll runs out, then is loaded with a new roll; a disposable camera is used up with its roll; an umbrella held in the rain keeps its chill off like a waterproof coat, but not in a storm; an alarm clock set down rings after its time, is heard by the infected, stops and is picked up, also while ticking; a rake gathers compost, a propane tank fills four canisters, a pipe is a comfort and a snow shovel digs |
| MasonryTests | a brick wall takes more than twice a wooden wall's blows (twenty blows bring the wooden one down, not the brick one) and stands only on a foundation; tiled and shingled roofs shelter what is under them; a lit brick fireplace warms 5.5 m away where a campfire does not, makes the same logs last longer and cooks, and cooks nothing cold; a quern mills ten wheat sheaves into flour and corn into corn flour (no quern, no milling), and a mortar does it by hand, needing the `grind` tool and four times as long; a sandbag wall needs no foundation and the infected batter it; barbed wire across an infected's path cuts it to death before the fence breaks, and it never reaches the survivor; a clay pot under a roof gets no rain while one outside does, and grows potatoes watered by hand; a folding barricade is set up from the backpack, holds an infected back while it is battered, and folds up again |
| WorkshopTests | nuts and bolts are refused without a wrench, then turned into mechanical parts with one, and the wrench wears; a drawer is pried apart with a crowbar (not by hand) for planks and nails; iron poured into a ceramic cast gives two ingots and the cast and crucible back; a powered workshop welds scrap into sheet metal only with welding rods; paper clips and a cork make a hook and a float, and epoxy mends a broken rod; a compass gives the heading to the degree only while carried; a blower fan breaks down into an electric motor and odds and ends into paper clips and a rubber band; starter fluid burns, a fire board lights fires less surely than a match, a glazed jar holds two litres |
| KitchenTests | a sealed tin is refused without an opener, eaten with a tin opener (the empty tin and the opener kept) and with a knife (worn); a colonist eats a bowl of stew from the crate, keeps the bowl and remembers a hot meal; colonists leave rotten bread, raw beef and a tin nobody can open, and eat the tin once an opener is in the crate; catalogue food counts as food in store; a beef stew is refused without a spoon, cooked at a campfire, served into two bowls with the pot given back, and a bowl eaten with the bowl kept; every cooking action has a tool, a recipe and a name; dishes give back their pot, pan, saucepan, bucket or bowl, a pot holds two servings, and every tin is sealed |
| CropTests | every catalogue seed names a crop; a seed grows its own crop at its own pace; what E plants (last crop, then the bed's seed, then any seed); fertiliser speeds growth and a spray adds to the harvest until it; a sprayer empties after its uses; grain reaped by hand gives half; a tilled plot needs a tool, costs nothing and wears it; colonists do not till and replant what grew last; the new crop state saved |
| AcceptanceLoopTests | **organic early game** (bare hands → tools → workbench → planks → foundation → drink → save/load → continue) and the **industrial chain** (workbench → metalworking → furnace smelting → electrification → generator + workshop → gears → water works → fuel outage → refuel → resume) |
| PerformanceTests | busy-settlement simulation budget (prints per-system timings) |
| ProgressionTests | on eight generated worlds, a fixpoint over what a new game actually contains (kit, rolled loot, resource nodes, POIs) proves every technology, core building, core recipe (recipes.json) and the items they require **reachable**; every content reference resolves |
| CatalogSweepTests | every catalogue item through an inventory and a save, and each capability through the game's commands (eat, drink, use, swing, harvest, wear, break down, read, carry in a bag, fuel; load, shoot and unload a firearm, its rounds and magazines; fit and remove an accessory; switch on, drain and refill a light; light a campfire; refill with each refill item; plant a seed, fertilise or spray a plot; break ground with a tool that tills or digs; reap grain; for each crafting tool action, the cheapest recipe that needs it, refused without the tool and crafted with it, the tool worn; sharpen a dull blade; keep a comfort in a settlement's crate and see a colonist name it (a powered one not until a generator runs, one that needs another with it); a sealed tin refused before it is eaten with an opener, and each tin opener used on one; each piece of tackle cast until a fish bites, each trap set until it catches, each sleeping bag and tent set up as a bed and packed up; each finish put on a wall and each brush and trowel used; each vehicle part fitted to a vehicle it suits, each jack used to change a wheel, each foot pump to pump tyres, and the battery charger charging from a generator; a wound made for each first-aid supply and instrument action and treated with it; every padlock fitted, opened and taken off, every key opening a door labelled for it, every blank cut into a copy, every card slipping a latch, the bolt cutters cutting a padlock off; every radio switched on and doing its work: a broadcast set brings the forecast, a ham radio reaches a survivor within its range, a walkie-talkie brings a colonist's call from the settlement's set; a whistle blown, a blast as loud as the item says; water purification tablets treating a bottle of lake water; every device thrown or set down and set off, with its blast, fire, smoke or racket; every fire extinguisher putting out a campfire in front of the survivor; every camera taking a photograph and every film loading one; every umbrella keeping the rain off; every piece of furniture set down (or hung on a wall, refused without one) by the settlement's crate, its kind named among the colonist's reasons (and not while it is only stored; a fixture names none), a storage piece holding its stacks as the settlement's and refused while a stone is in it, a lamp a light on the grid whose lamplight is named only once the settlement has power, then packed up whole; the car battery swapped into a car; the hose siphoning a tank it could not without; the portable generator set up and giving its watts); writes `docs/items/evidence/item_sweep.json` with `AFTERFALL_ITEM_EVIDENCE` |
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
- breaks ground for a tilled plot with a garden hoe (no materials, the hoe wears), fertilises it with manure, plants cabbage seeds and sprays them from the inventory, harvests the cabbages, then grows wheat in it (`20d`, the camera on the clearest side of the plot) and cuts it with a scythe for the full harvest;
- at the settlement's workbench opens the crafting panel on a cutting board, which needs a saw (`20e`, the saw marked missing; `20e2` with one carried), makes it (the saw wears), then shows a dull kitchen knife's details (edged, a Sharpen button because a whetstone is carried; `20f`) and sharpens it (`20g`);
- turns on the weather (every other scene keeps a clear sky): rain over the settlement waters the planter bed; in a thunderstorm lightning damages and then breaks an exposed conductor, which is repaired with a hammer, and a lightning rod then takes the strikes near it; a cold snap brings frost, a campfire is built and fed (it stays unlit), lit by hand with matches (the survivor crouches and strikes; `21c2`), warms the survivor and bakes a potato;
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

### Visual review: model gallery and art previews
Art changes are judged by looking at them. Two tools make that quick:

- **Model gallery** (`Presentation/Game/ModelGallery.cs`, flag `-afterfall-gallery <dir>`). It photographs every model in a lit studio that uses the game's own lighting and post-processing:
  - `structures/`: every building and world container, with machines running and lamps lit, plus placement ghosts and a blueprint;
  - `nodes/`: every resource node, intact and depleted, and side-by-side variants;
  - `props/`: every point-of-interest building and prop;
  - `characters/`: the survivor, colonists and infected (front, back, walking) and every tool in hand;
  - `items/`: every shape of the item model kit at its real size, a page per group, and some in a survivor's hand;
  - `icons/sheet_NN.png`: the in-engine item icons, 144 per sheet;
  - `world/`: a new game (camp, backpack, hotbar, midday, dusk, night, dawn, eye level) and every point of interest from a raised view.

  `tools/gallery.sh [sections] [outdir]` (sections: structures, nodes, props, characters, items, icons, world) builds the macOS player and runs it (default: all sections into `Logs/gallery`). It prints `gallery-report.txt` and fails if any error was logged. It also works in a git worktree: the first run clones the main checkout's `Library`. At most `AFTERFALL_UNITY_SLOTS` (default 3) runs build at once.

  ```bash
  tools/gallery.sh structures,characters
  ```

- **ArtPreview** (`tools/dotnet/ArtPreview`) renders the procedural textures and item icons from `Presentation/Art` to PNG without Unity. For each surface it writes a lit 2×2 tile preview (seams, relief), the albedo and the normal map. It writes every item icon at 128 px and a sheet at 128 and 56 px.

  ```bash
  dotnet run -c Release --project tools/dotnet/ArtPreview -- all Logs/art
  ```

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
