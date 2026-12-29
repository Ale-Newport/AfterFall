# Changelog

All notable changes, grouped by release and milestone. Dates are UTC. The project follows [Semantic Versioning](https://semver.org); until 1.0, minor versions may change save formats and gameplay.

## [Unreleased]

### Added

**Survival on the Kessel Coast**

- **The fall of Kessel Coast.** A new coast game begins on the first morning of the outbreak: districts fall one by one on a seeded timeline, streets and services empty, people run, hide, are caught and turn, and the radio tells the story, sometimes wrongly. New Game offers First days, Weeks later or No story, and the pace ([docs/OUTBREAK.md](docs/OUTBREAK.md)).
- **A finite infected population.** Every street holds a number of infected; a killed one stays dead. Noise empties the streets around it, hordes roam from the second day, and raids are made of those who live near the base. Six models in ninety looks; runners can be told apart by clothes and gait ([docs/INFECTED.md](docs/INFECTED.md)).
- **Fighting.** Announced infected attacks, stagger, knockback and knockdown; weapon classes with charged blows; shove and stomp (V), finishing blows and silent takedowns; aimed fire with a crosshair that shows the spread, head and leg hits, recoil, muzzle flash and blood with a setting.
- **A body that tires.** Sleep, fatigue, panic, pain, stress and boredom, a bite infection that kills in three days (an option), falls, wounded limbs, wet clothes, and condition icons on the HUD ([docs/CONDITION.md](docs/CONDITION.md)).
- **Somebody to be.** Fifteen skills that improve by use, eleven occupations and 26 traits with a points budget, skill manuals that train, a character window (K) and a New Game in three pages with a sandbox page for the world's rules; those that act at once can be changed from the pause menu.
- **Scavenging.** A starting house marked on the map, wooden furniture that comes apart for planks and nails, locked street doors to force, burglar alarms, boarding up doors, timed looting (an option), a window for everything within reach (G), a journal (J) and a crafting list with headings, favourites and "recipes with this".
- **Runs.** Every game keeps its own saves, with three rotating autosaves; a one-life run ends with its survivor and leaves an epitaph. The whole game can be played with a gamepad, and prompts name the buttons of the device in use.
- **People who react.** Walkers, drivers and the people who can be invited notice infected, crowds, shots, screams and alarms in every coast game: they freeze, run to a door on the far side or down the street, hide and come back, or are caught. The player is told by name when somebody they could have invited is lost.
- **Bags on the back.** 55 bags can be worn: they show on the survivor, have slots of their own and let you carry 2 to 8 kg more.
- **Windows.** They open, break, get cleared of splinters, boarded up from either side, curtained and climbed through, by the survivor and by the infected, who see through clear glass and not through curtains. A building can be marked as home, and the journal tells what of it stands open ([docs/INTERIORS.md](docs/INTERIORS.md)).
- **The dead stay.** Bodies lie where and how they fell and can be searched, dragged, buried under a marked grave or burnt. Left lying they rot, and make people ill and low.
- **Uncommon infected.** From the third day a few crawl, burst into gas, scream for others or wear armour. Each can be told apart from afar, announces what it does and has something that works against it ([docs/INFECTED.md](docs/INFECTED.md)).
- **A city that fails.** Power goes district by district with cuts before the end, and water one to three days later; fridges, taps, sockets and traffic signals follow. Shots, bells, convoys, house fires and one helicopter happen by themselves and draw the infected; smoke stands over the towns that have fallen.
- **A way out.** Three evacuation posts open and close one after the other. Leaving with the last bus ends the run; staying has its own reward.
- **A last bus one sees leave.** The screen dips to black, everybody gets on, and the bus pulls away from the kerb before the page of the run appears; any key skips it. A soldier in camouflage and a volunteer in an orange vest run the posts.
- **Doors to flee through.** People who run to a house open its door, go in one after another and let it fall shut; a locked one is tried and left for the next. Everybody near somebody who runs takes notice. On a calm day people look into shop windows, at each other or at the street.
- **Neighbours who differ.** People in the streets, at the wheel and in the settlement come in 35 looks instead of three, and keep face and clothes from the street through infection and death. Nobody else has the survivor's face and overalls.
- **People who mind the dead.** Whoever comes on foot to a body stops short of it and looks; some turn back, the others walk round it.
- **Beds that are slept in.** Colonists walk to the edge of a bed, sofa, cot, sleeping bag or tent, sit, lie down and get up again; the survivor lies down as the screen darkens.
- **People who are afraid look it.** Whoever flees runs bent forward with fear on the face and looks over the shoulder. A bite leaves blood on the ground and on the clothes, and whoever rises again still wears it (not with blood turned off).
- **Hands at the water and the fire.** To drink or fill a bottle the survivor goes to the water's edge and kneels; fires are lit with both hands, and pots are held over the flames.
- **Belongings on the map.** What you leave behind when you die is marked on the map and the minimap.
- **What the bag holds is at hand.** Crafting, cooking, building, repairs, first aid, refuelling, machines, garden and animals use the backpack first and then the bag on the back.
- **A living main menu.** The menu stands before a street of Northbridge at dusk (it can be switched off in Settings); loading pages show tips, and a game opens once the streets around the survivor stand.

**The city and its weather**

- Facades with reflective glass and furnished rooms behind it, shopfronts with displays and lit names, street lamps with real light near the camera, head and tail lights on passing cars; windows light up and go out through the night.
- Kerbs, worn road markings, manholes, drains, repairs, leaves and litter; street trees with bark, leaf crowns and wind; birches with leaf crowns in every world.
- Rooms are lit by their windows and lamps, worked out from the building's plan, with exposure that follows the eye; street doors have glazed upper halves, corners have soft contact shadows, and hotels and office towers have furnished lobbies.
- Fallen streets tell stories: a crash with tape and cases, boarded rows, a flight, a looting, a cordon with the dead laid side by side.
- Wet streets with puddles that mirror the sky, the walls and their lit windows, rain rings and splashes, dry places below roofs, drifting cloud shadows, and mist on low ground.
- **The city by night.** Street lamps, shop windows and lit signs throw their own colour on fronts, pavement, trees, cars and people. The glow of the city stands in the sky, stronger under clouds, and is seen from the hills and the coast. Wet asphalt draws lamps, signs, signals and fires out into long streaks, and the lamps of the shore lie on the sea. All of it follows the mains: a city goes dark district by district. A shop that has shut leaves a lamp on over the counter.
- **Buses that drive.** Service buses keep to the right-hand lane, stop at red lights and at the kerb of their stop, steer round parked cars and turn in three moves at the end of the line, with headlights, a lit saloon and a sign after dark. Traffic makes room for them. A bus cannot brake for you: its horn and a warning come about 4.5 seconds ahead.
- Air with depth: clear enough on a dry day to see the towers of the city from a hill, haze in the colour of the sky behind it, ground mist and beams of the sun; ground whose stones stand out of the grass, rock mapped from the side, surf that wets the beach, and reflections of what is on the screen in puddles, polished glass and water. The 3D resolution can be set apart from the interface.
- A brightness setting for the picture.

**Fire, smoke and blasts**

- One family of flames for everything that burns, from a stove window to a pyre: it flares up when lit, dies down to glowing coals, and lights the ground and walls around it. Beside a fire at night the picture keeps its warm colours.
- Smoke bombs make a cloud with a body that spreads through doorways and stops at walls and ceilings. It hides and chokes only where it gets to.
- Explosions with a flash, a fireball that turns to black smoke, dust along the ground, falling pieces and a scorched place, held in by walls and ceilings. The extinguisher blows a jet of powder, racket devices crack and spark, and lightning is a branched bolt that lights the clouds.
- A burning house lights its surroundings farther by night, but not through other houses.

**The countryside**

- Spruces, pines, birches, oaks and dead trees grown in code, with boughs, leaves and bark of their own, in forests with thickets, glades, trails, logs, stumps and boulders. Forests and hedges are seen to the horizon. Any grown tree, fallen trunk or mossy boulder can be worked, and a cut tree falls ([docs/world/WOODLAND.md](docs/world/WOODLAND.md)).
- Hedges are closed to the ground, and an old stump can be chopped out of the way.
- Crops look like what was sown at every stage of their growth, and berry bushes show whether they were picked.
- Forest floor, meadows, fields, scree and slopes are painted anew; saves from before keep clearings around everything the survivor built.

**Windows of the interface**

- Every window is laid out by one set of rules and is as big as what it holds. Machines show recipes, input, fuel, progress, output and the backpack on one page, with what can be started now first and a search.
- The thing under the pointer is described in one place per window, and the state of a vehicle is shown as bars.

**On the road**

- **Ten kinds of vehicle.** Hatchbacks, station wagons, off-roaders, panel vans, taxis, police cruisers and ambulances join the sedan, the pickup and the quad bike, parked and driving where they belong: vans at workshops, taxis at the stations, cruisers at police stations. Each has its own handling, engine, brakes, towing weight, load space and load; cruisers and ambulances have a light bar and a siren that calls the infected.
- **New bodies for every vehicle**, unbranded and of the years 1985 to 2005, with cabins behind the glass, car paint that mirrors the sky, gathers dust, chips and rusts, number plates that match the key, drops and wipers in the rain, and burnt-out wrecks made from the same bodies.
- **A view from the driver's seat**, at the near end of the mouse wheel.
- **Hands on the wheel.** Drivers hold a wheel or handlebar that turns with the steering, passing ones too; speedometer, rev counter and fuel gauge show what is so, and the mirrors show the road behind.
- Five gears and an automatic, grip by ground and rain, brakes that do not lock, a handbrake to slide with, and instruments beside the minimap.
- Bodies are pushed aside, knocked down or thrown by speed and slow the car; people of the streets jump out of the way, sooner with the horn (H).
- Dents where the car was struck, broken lamps and glass, smoke from a failing engine; one locked car in four has an alarm.

**Sound**

- Every sound has been made anew, by recipes computed while the game runs: a voice for each infected near by, steps on thirteen grounds, engines by revs and load, shots with their tail, crowds, places and weather. Walls muffle, rooms and streets echo, and a shot or a blast pushes the rest back.
- Tension music that follows the danger the survivor can know of, and a radio with four stations at home and in cars (T). Seven volume sliders ([docs/AUDIO.md](docs/AUDIO.md)).

**Earlier in this version**

- New Kessel Basin games use four suburban parcel profiles. Wider houses have separate entrances and stairs for each dwelling. Existing basin saves regenerate their previous streets.


- Kesselmouth has tiled pavements, pitched residential roofs, see-through windows, and additional kitchen and living-room details. Rural cottages have separate kitchen and bedroom spaces around their existing inventories.
- Four graphics profiles, forked pine boughs and shared foliage LODs. Pooled grit accompanies vehicle impacts, tailpipes emit exhaust and working furnaces vent smoke and embers.
- Basin highways and earth use authored terrain materials. Tiles release their generated control textures after use. The horizon mesh masks loaded terrain sectors and buildings near the survivor get priority when their chunk streams in.
- Compact saves preserve the original schema and canonical checksum. Offline tools census every basin sector and benchmark Jolt, PhysX, ozz and Unity Animator. [Performance and verification](docs/performance/BENCHMARKS.md)

- **Vehicle parts.** Every door, the trunk (or the pickup's bed and the quad's rack), the glovebox, the hood and the fuel filler is its own interaction: doors open and close separately from getting in, unlock with the vehicle's key and stay as left in the save; the trunk and glovebox have their own inventories with slot and weight limits; the hood opens onto the engine bay and its repairs. Doors, lids and hoods swing open on their hinges (docs/VEHICLE_SYSTEM.md).
- **Gas station pumps.** Each station holds its own diesel. At the pump (E), fill a vehicle within the hose's reach or a jerrycan; fuel flows over time with a progress bar and sound, stops when either side is full or empty, and explains why it cannot start. Jerrycans hold partial amounts and can be poured into a filler or siphoned from a tank (F).
- **Parked cars around the world.** Recognisable cars along the region's roads, on the basin's streets and country roads and at the valley's gas station are real vehicles (fuel, condition, locks, parts), seeded once, also in older saves.
- **Throwing stones.** A held stone is thrown with the left button where you aim; it lands as a pickup, makes a noise the infected investigate, and hurts whoever it hits.
- **Walking and strafing.** Left Alt toggles a walking pace whose footsteps carry half as far; holding the right mouse button keeps the survivor facing the view, so moving sideways or back side-steps and backpedals instead of turning round.
- **Actions with a contact moment.** Punching, swinging a bat or axe, mining, hammering, picking up, searching, opening doors, pumping and pouring fuel, eating, drinking, harvesting, repairing, throwing and getting into and out of vehicles each play their own body animation; hits, harvests, the throw's release and sitting down happen at the animation's contact moment rather than on the click (docs/ANIMATION.md).
- **Hands on handles and the wheel.** Arm IK puts both hands on the steering wheel's rim, turning with the steering (and on the quad bike's grips), and the right hand on a door's handle: the survivor steps up to it, the door stays latched until the hand has it, then swings with the hand on it. Hands land on glovebox, lid and hood latches the same way. The car's steering wheel sits closer to the driver.
- **Hands on stair rails.** Walking up or down a flight of stairs in a building, the hand on the handrail's side takes it and slides along it.
- **Climbable silo ladders.** The farm silos' caged ladders lead to a railed landing at the eaves: E at the foot (or on the landing) gets on, W climbs and S climbs down, stepping off onto the landing or the ground. The hands and feet go rung by rung, the hands taking the grab rails at the top. The cage is deeper, so a climber with a pack fits inside.
- **Taking from shelves and tables.** Opening a counter, desk, table, crate, shelf, bookcase, locker, wardrobe or fridge, the survivor steps up and puts a hand on its top or in on a shelf, then searches there; each thing taken out of the window is reached for again (from a dropped bundle, picked up off the ground again).
- **Calmer standing.** The standing idle keeps about a third of the captured sway: the chest moves ±2.3 cm and tilts up to 3°, down from ±6.5 cm and 8°.
- **Hands on what is picked up.** Gathering a branch pile or opening a dropped bundle, the survivor steps up to it, squats as low as it lies and the right hand reaches it palm down at the moment it is taken.
- **Wrists, fingers and arm swing.** The hands turn at the wrist (part of the turn shared by the forearm) so the palm faces the handle, rim or grip it holds, and the fingers close round it; hanging, the palms face the thighs and the fingers rest half curled, closing to a loose fist when running. Walking, the arms swing wider and hang straighter; running, they drive forward to chest height and back past the hip with the elbows near 90°.
- **Feet on the ground.** The survivor's feet are planted on slopes, steps and kerbs and tilted to the ground, with the hips lowered to match.
- **Controls reference.** F1 and a new Controls tab in the creative panel (F6) list every binding from the live key map, grouped and marked when they need Creative or developer tools; docs/CONTROLS.md and the Spanish docs/CONTROLES.md hold the same tables.
- **Architectural checks for interiors.** Every generated building can be checked as a room graph: every room reachable from the street, doorways at least 1.6 m wide, doors in doorways, furniture out of doorways and off stairs, bedrooms with beds and bathrooms with toilets, stairs through floor openings (docs/INTERIORS.md). 975 generated buildings of 11 kinds pass.
- **The Kessel Basin, a 64 × 64 km world** (world version 3, the new default; the 2 km region and the valley remain). Greater Millbrook sits in its south-west corner; around it the Greyspine mountains with snow, the Thornwood, the High Moor, a lake district, the red badlands of the Scar, farmland with hedgerows, estuary marshes and a coast of beaches and cliffs, twelve towns and villages, three rivers and seven lakes, a graded road and rail network with bridges, and **Kesselmouth**, a metropolis about the size of Greater London: glass towers in the Old Quarter, mansion blocks, brick terraces, suburban semis, docklands, parks and churches, with buildings to enter and search. The world is generated in 512 m chunks as you travel (on worker threads), seeded once and saved compactly (untouched trees are remade, not saved). New snow and sand ground layers, a far-terrain horizon, a city skyline out to 2.6 km, and a detailed local map on the minimap and the world map.
- **Realistic characters.** The survivor, colonists and infected are skinned human models made from MakeHuman's CC0 assets with MPFB (`tools/characters`): seven bodies with skin, hair, eyes and clothing textures, the infected greyed with glowing eyes. They are driven by the existing procedural animation (walking, running, crouching, the infected's shamble and claw, tool swings, death, sitting in vehicles), hold tools in their hands and carry the survivor's backpack. The sculpted bodies remain as a fallback.
- **Greater Millbrook, a 2 × 2 km world** (world version 2, now the default for new games; New Game → World). The valley keeps its corner unchanged; beyond it are the Kessel river (meandering, levels falling downstream, rapids where the ground drops) and its reservoir, the riverside town of **Ashford** (about 100 buildings and the Ashford Apartments either side of the river, joined by a highway bridge), the industrial **Eastgate District** (warehouses, garages, workshops, the Eastgate Apartments and a disused freight line), the mountain village of **Pinecrest**, Miller and Coldwater farms, Thornwood Lodge and the Northgate Research Station, joined by a highway, a mountain road, a river road, a research road with a second bridge and farm tracks. Roads are graded for vehicles and meet smoothly at junctions; bridges are solid and walkable. Three more vehicles: a locked sedan in Eastgate (its key is in the Eastgate Apartments), a pickup in Ashford with its key in the ignition and a quad bike in Pinecrest. The valley (version 1) stays for older saves and can still be chosen.
- **Streaming for the large world.** Terrain in 512 m tiles loaded around the survivor; trees, rocks and plants built only within 300 m; the NavMesh baked in a 512 m window that follows the survivor (only changed tiles rebuild, in the background). River and lake water surfaces at their own levels; shores, reeds, placement and safe-ground checks follow rivers and lakes.
- **Vehicles.** A sedan, a pickup and a quad bike to find, unlock with their keys or hotwire (an abstract skill check that needs a screwdriver and copper wire), drive (wheel physics, front- or four-wheel drive, handbrake), refuel with fuel cans, repair, lock, claim for the settlement and load (trunks). Fuel, condition, locks, position and the driver are saved; running engines are noise; vehicles run down the infected and take their blows. Creative players can spawn, repair, move and delete vehicles.
- **Multi-storey buildings, doors and keys.** The three-storey Millbrook Apartments: a corner shop, a storage room and two flats with stairs, rooms, furniture and loot. Doors open, close, lock with tagged keys found in the world, break under the infected's blows and are repaired with a hammer; colonists open unlocked doors on their way; the NavMesh follows door states.
- **World map and minimap.** M opens a map drawn from the world itself (terrain, water, forest, roads, buildings) with pan, zoom, labels, fog of war over unexplored land, a waypoint and custom markers (saved). A rotating or north-up minimap sits in the corner, and an on-screen marker points to the waypoint.
- **Creative mode and developer tools.** A Creative game mode (free, instant building; no harm) and developer tools that can be enabled in any game, which mark the save. F6 opens a panel with a searchable browser over every registered item, a vehicle spawner, teleports (places, coordinates, bookmarks, back), time and weather controls, infected spawning and clearing, and diagnostics overlays. F7 toggles free flight.
- **Weather.** Fronts of clear sky, cloud, rain and thunderstorms roll over the valley, decided ahead from a saved random stream, so a seed and a save always bring the same weather. The sky greys and darkens, fog thickens, rain falls around the camera and is heard (muffled under a roof), and storms add wind and lightning with thunder that arrives at the speed of sound.
- **Storms and lightning.** A storm is foretold about 1.5 game hours before it breaks. Lightning seeks out exposed poles, lamps and generators: a strike takes half a structure's health and a second breaks it, dropping it off its grid until it is repaired with a hammer. Lightning never destroys anything. A new **Lightning Rod** (Electrification) takes every strike meant for structures within 18 m. Thunder is a noise the infected hear; rain and storms shorten how far they see and hear.
- **Cold snaps and body warmth.** Every two or three days, never on the first night, a foretold cold snap drops the temperature by up to 18 °C overnight. A new Warmth vital follows the felt temperature: shelter under a roof or inside a building and heat from fires warm you; being cold drains food faster and slows stamina, and freezing costs health. The HUD shows warmth, the felt and outdoor temperature, the sky and any warning; the strategic panel shows the weather and what is coming.
- **Campfire** (Survival Basics: 4 logs, 6 stones): burns logs or charcoal (a log lasts about an hour of game time), warms everyone within 5 m, lights the night and cooks a **Baked Potato** that also warms you. The start camp's cold fire pit is now a real campfire you can light. Colonists keep a lit fire fed from storage and, when cold, walk to the nearest fire (or a bed under a roof) to warm up.
- Rain waters planter beds in the open.
- **Gathering areas.** In the strategic view, "Mark area…" places a gathering area on explored land; toggles choose wood, stone, fiber and food. Colonists with the new Gather work fetch an axe or pickaxe from storage when a node needs one, cut, mine or pick there, and carry the load and the tool back. Each area says what it found and what is missing. The colony panel shows each colonist's warmth and the Gather priority.

### Changed
- Nights are easier to see in under every sky, and dusk is no longer the darkest hour of a clouded evening. At night in a city the eye takes a moment to settle between a lit street and a dark alley.
- An amount is written after the name of an item everywhere: "Log ×3" instead of "3 Log" or "1 Nails". Texts are spelled the American way, and numbers and dates look the same on every machine.
- The wooden bed is called "Simple Bed", and the battery of the settlement's battery banks "Storage Battery".
- The forecast on the screen and on the radio is given in whole hours.
- The crafting page names what stands within reach and what does not work now. The slot in hand has a bar at its foot, so that the bright frame means the focus of the gamepad alone.
- The keys at the wheel leave the screen once the vehicle has been rolling for a while, and come back when it stands.
- Towing goes by weight and can be refused: a quad bike pulls only another quad bike, a sedan no van. Low cars are slower off the road, and most cars are off the road at night.
- Traffic lights stand only where a street with pavements comes in; elsewhere drivers stop, take turns and let your car go first.
- The hands show what the work is done with, whatever is picked on the hotbar, and work with the hands puts a book down. In a vehicle a carried light is put down.
- Whoever hides behind a door in a fallen district says from which side they call.
- Asphalt and paving look dry and grey instead of blue and shiny; nights away from lamps are properly dark; facades keep their colour in the sun.
- **Smoother streets.** Walking and driving through the city no longer stops many times per street for the garbage collector: the arrays of street meshes are used again, houses leave and join the merged street without it being made anew, and new streets are raised over several frames.
- Torches, lanterns and headlights light what lies ahead, and whoever stands in the beam keeps their face and clothes. A rainy afternoon is no longer as dark as evening.
- The guide and the controls table are easier to read, and with a gamepad windows name its buttons. Warnings of what kills stand on a dark plate.
- Autosaves and quicksaves are written on another thread, and pausing stops physics as well as the simulation.
- Blows no longer pass through walls, weapon damage follows the weapon's class, and shotguns fire eight or nine pellets.
- Raids stay away once the surroundings of the base are cleared; walls muffle noise; the strategic view draws only infected the survivor has seen.
- Infected come in twelve bodies in dyed and stained clothes; runners wear soaked ones. The fallen lie on the slope of the ground, face down under a pack, and blood soaks into the ground, dries and never piles up.
- The messages of a fight are joined into one line, at most four show at a time with dangers first, and the journal keeps them all. Prompts give one short line for each key. Signs have smooth lettering.
- The valley holds more infected, and Hardcore has more of them and less to find.
- Cars no longer drive into fallen districts.
- What named people on the coast say and ask for follows the state of their district.
- A machine, generator, battery, lamp or pole at or below 30 % health is broken: it stops and leaves its grid until repaired. Broken equipment can be repaired from its prompt or panel.

### Fixed

- A survivor going around the open door to search the glovebox leaves the parked car in place. The survivor steps in front of tall shelves and steadies both hands on the last ladder rungs.
- Settlers walk around the canvas to the opening of a ridge tent and come back out the same way.
- The evacuation bus favors a street that approaching cars will leave clear. Changing the time of day keeps cars in their queue.
- Opening a vehicle inventory on a slow frame no longer cancels the search as the survivor reaches the vehicle.
- People still in sight through thinning smoke remain visible from the shoulder camera. Closing the game lets the current sound finish rendering.
- The fuel hose now runs from the pump to the nozzle in your hand. A cast rod has a line and a bobber, and a match flares when it lights a fire.
- A window and the room behind it follow the same lighting schedule. Asphalt stops under the ends of a bridge, leaving the banks and stream visible below.

**After looking at every scene** (297 faults were noted in the 1,495 pictures of the third round; what is left stands in [docs/PROGRESS.md](docs/PROGRESS.md))

- **Houses from afar and near.** Curtains and blinds hang in the same place and colour from both, and a painted window fades into the real one as you walk up. Awnings, balconies, coloured corners and street doors no longer vanish a block away on Low, flat roofs keep their colours, and trim breaks up less into bright dashes. Hanging signs say what is sold.
- **Rooms.** Window openings and doorways are lined, no picture hangs over another or across a door, elevator doors lie flat on their wall, shut doors show no gap, and the walls beside them no line. Rain is seen through the windows. A roof keeps warmth in without heating a room to 30 °C on a warm day.
- **Crowns of trees.** In the built game leaves could blaze as solid bright cards; every shader with holes now cuts them in one place.
- **Night.** Wet pavements and puddles mirror only windows that are there, and softly; moon shadows no longer cut across lamplit walls; far towers fade into the glow on Low; rainy nights leave the ground around you to be seen, and clear late nights in a city are darker than its lamps. Clothes keep their colour beside a fire or in headlights.
- **Streets.** Lane arrows show the streets that really go off, neighbouring traffic lights agree, their colours stay readable, local drivers keep to their half of the road, and lanes that ended in the sand end at a barrier. Railway tracks lie in gravel, follow the slope and end at buffers. Taxis wait on asphalt.
- **Vehicles.** Door pockets, head rests, light bars and number plates sit where they belong, AMBULANCE reads right in a mirror, far cars keep their mirrors and lose their white shine, lamps light the road from where they are, and a smashed window looks like broken glass. To search a glovebox the survivor reaches in through the open door.
- **Fighting and the fallen.** Shoves put the palms on the chest, a sledgehammer lands on the skull, crawling and falling bodies keep hair, hands and shadow when seen from above, and people who die among other bodies come to lie beside them. Whoever is thrown by a car tumbles.
- **Fire, smoke and blood.** Burnt ground is char, ash and soot with embers that die down; smoke hides whom it seems to hide; blasts break windows within reach and stop at walls and doors; blood no longer paints over hands and shoes, and small flames end softly.
- **Figures and things.** Long hair lies over jackets and inside hats, straps and helmets fit, and buckets, bowls and cups have an inside. Books and boards lie flat in the hand, long tools are carried by their balance, and food in the hand looks like its picture.
- **The guide and the map.** The route says "Turn around" when you travel away from it, names each turn once, and is planned anew when you wake up elsewhere. The map shows the houses of every town and the names of all districts in the news, with a scale of a round distance.
- **Windows and words.** The help line for the gamepad names what a button does in that window, buttons that can do nothing are grey and most say why, machines count what a cycle makes, prompts wrap behind their key and name only what you look at. The game speaks American English throughout, with floors counted from 1; older saves keep their keys and locks.
- **People.** By day the eyes of the infected show iris and pupil and glow only at night, eyebrows and lashes no longer break up into dots, arms hang loosely, and pack straps lie over whatever is worn. In old saves your people get a face that fits their name.
- **Camp and building.** Sleeping bags, tents, campfires and other low things lie on a slope as the ground does, crates and machines stand upright on a little levelled earth, and the outline shows a piece exactly as it will stand. Nothing can be set down inside a sack, a bed or a tent. Walls stand on a beam with corner posts. Road bridges join their roads.
- **Doors under attack.** The infected stand squarely before a door they batter, and their hands come down on it instead of going through.
- **Plants and ground.** Young trees and bushes keep their shape from a few steps away, tall plants stand on stalks, garden paths keep off the pavement, far kerbs and metal sheets no longer shimmer, and nothing to gather grows out of the pavement in new games.

**On a second look at the repaired scenes**

- **At the wheel.** Aerials are thin dark rods again, dents look like creased metal, doors close on a black rubber seal, and a blinking lamp no longer burns a patch into the bumper. Neither neck nor hair gets before the eyes in the driver's view, wrists bend less on the wheel, and the dial of the quad bike can be read.
- **Hands in the trunk.** Whoever searches a trunk or a load space or works under a hood steps up to it and has both hands inside, instead of reaching for the raised lid. Tailgates and rear doors no longer swing through the body.
- **Blows and bodies.** Wrists stay straight in a shove and in a punch, and the fist stops at the face. Whoever searches a body kneels beside its arms and legs and not on them, and low work while sneaking keeps the knees out of the ground. Pistols show no gap under the slide, digging throws up dark earth, and an extinguisher stays in the hand until it is empty.
- **Fire indoors.** The light of a blast stays in its room and falls out through open doors and windows only (on Low and Medium it ends a short way behind the walls). The inside of a lit fireplace is lit by its fire, the ring of dust round a blast closes, and the ash of a pyre lies as a grey heap.
- **Woods and fields.** A felled trunk lies before its stump and not through it, with a sawn end. Boughs before the camera give way as a whole and are no longer cut as if with scissors. Hedges stay closed from afar, and a bed that has just been sown is bare earth.
- **Light on people.** Whoever stands in the beam of a torch or of headlights keeps their shape instead of turning into a flat bright figure. Dark paint and cloth beside a lamp keep their colour.
- **Feet, beds and tents.** Infected and colonists near the camera stand on the ground and not a few centimetres above it, also on steps and slopes. The simple bed is solid, sleepers put their bag aside, and the tents have an open door and a groundsheet.
- **People in the street** no longer look as if in uniform: striped shirts come in three colours, and two of the same build near each other wear different ones.
- **Ground and signs.** No lone patches of paving lie between asphalt yards, and a front path ends at the pavement. Lit signs are mirrored in puddles without breaking up into specks. One can see into telephone boxes and bus shelters.
- **Windows and words.** Titles and names on the map are shown whole, "Take all" and "Collect all" are grey when there is nothing to take, the resting mouse pointer lights nothing up while a gamepad is used, and colonists say that there is no work only after looking for some.
- **Streets.** Asphalt goes on whole where another way meets a road, curbs go round the tips of traffic islands, and streets no longer turn into meadow along a straight edge. The map of the whole coast shows streets again, with brown houses. The dead lie on a curb and not inside its stones.
- **Houses.** Windows have one pair of shutters, clear of sill and guard; frames, curtains and corner posts no longer show rows of bright dots, and no flight of stairs runs across a window on the newest coast. Street doors keep their color when they stand open, and nobody waits in the way of whoever opens one.
- **Buses.** Somebody sits at the wheel, the lit inside is a room with rows of seats, mirrors hang on arms, indicators are orange, and the windows light the road beside them. The sign over the door can be read from farther away. The evacuation bus leaves down a street where nothing holds it up.
- **On wet roads and paint.** Signals and lamps no longer mirror through a bus or a truck, and lit signs mirror softly in the paint of cars.
- **At the settlement.** What is set down is wired to a grid with power before a nearer thing without. The hands go to the glovebox. The key of a vehicle spawned with the creative panel lies at the feet when the backpack is full, and the line of keys in free flight stays in one line where it has room.

**Before that**

- A house keeps the places of its windows, its shutters and its gable when the survivor comes near, and no half windows or stray marks show on it from afar. Curtains and the brightness of the panes still change at 22 m.
- Pavements end in a straight edge, without stubs of kerb in the road or loose slabs in the grass.
- Nobody abandons a car in a traffic light or a tree. Oaks beside a road no longer hang into the lane.
- The route says "Arrived" only at the waypoint itself. Marker, names and messages keep clear of each other and of the minimap, and names over the settlement no longer lie on one another.
- Prompts offer only what the survivor looks at. In a fight the dead are left alone, and a key held stays with the thing it was pressed at. Windows can be boarded up while infected beat at them.
- With a gamepad no window names keyboard keys any more.
- Leaves and branches no longer fill the view when the camera is in a tree. Trees in the distance no longer float, dissolve or lose their trunks. Unexplored land in the strategic view no longer shows its treetops.
- A swollen infected swells as one belly. Those who are killed or knocked down where others lie come down beside them. Arms no longer go through a door being struck, and a broken door hangs away from whoever broke it, also after loading.
- Both hands grip two-handed weapons, the spear no longer passes through the ribs, and the boot lands on the body.
- Things with a handle are carried by it, worn bags lie against the back, and skirts hang and lie as one cloth.
- People who turn get up over hands and feet. Animals stand before their feed, not on it.
- The sun and the moon no longer shine through a closed sky.
- The muzzle flash sits on the barrel; flames and raindrops close to the camera no longer smear over the view; reflections no longer end in hard lines.
- No picture hangs across a doorway, a broken window shows the dim room behind it instead of black, and plants no longer grow through a finished floor.
- Repairing a vehicle in creative mode also takes out its dents.
- A box of torch batteries that was being opened when an older game was saved is given back.
- Canned tuna keeps like other tins, a box of torch batteries no longer opens into four storage batteries, and a jar lid no longer holds water.
- Bodies that are thrown, or drop from a jump, lie on the ground where they stop, also on slopes and steps, and can be hit where they are seen to lie; bodies on a foundation no longer sink into it after loading.
- Drivers past their stop line did not see people on a crossing more than three metres above sea level.
- Walkers caught far from the survivor never turned, and people turned although the infection was switched off.
- 1,110 items had names in the wrong order or half a name ("Hatchet Bone", "Stud", "Straps Hide Bra"). Every name now reads like a label, no two items share one, and descriptions and recipes follow.
- LB + A opens the construction menu; windows and lists fit at an interface scale of 1.6; day and time are no longer doubled.
- The sky's reflection probe never rendered, so roads and walls mirrored a daytime sky at night.
- Typing in a text field no longer triggers hotkeys, opening a window at the wheel no longer pulls the handbrake, and waking up far from the bed waits for the ground.
- A failed save no longer quits or returns to the menu, and a save of a newer version is reported instead of its backup being loaded.
- Infected no longer appear in view, and raids aim at the base instead of the average of all structures.
- After every two kilometres or so of travel the camera was left behind for a moment, and the strategic view could open over another place.
- Infected, animals and colonists no longer walk through trunks within 200 m, and a stump no longer blocks building.
- An infected set alight or cut by barbed wire goes on with what it was after instead of standing still in the flames, and a door breaking far away is no longer reported as nearby.
- What was put on a body vanished with it. Nothing can be put there any more, and the game says why.
- Offering to finish an infected on the ground no longer throws a fire bottle or pipe bomb at one's own feet.
- Dying with a window open shows the death page alone.
- Food in the stores of a closed evacuation post has aged since the last bus.
- Captions tell only of what is near enough to be heard, and show what a television says.
- The first look after a journey or a loading page no longer shows bare land.
- Plugging headphones in or out, or unlocking the screen, no longer silences the game: every sound is computed again and what was playing goes on.
- The arrow and distance to a destination no longer lie over the vitals, the instruments of a car or the minimap.
- The crafting window no longer looks round every structure for every recipe ten times a second.
- **Ordinary cars no longer give scrap.** Burnt-out wrecks (`wreck_car`) were drawn with the same body as a parked car and harvested on E or a left click, so clicking what looked like a normal car gave scrap. Wrecks are now drawn burnt and stripped, salvaging one takes holding E (a tap or a left click takes nothing), and intact-looking cars are real vehicles.
- Colonists collecting from a machine or crate now stop at its edge instead of trying to reach within 1.8 m of its centre, so a workshop boxed in by its neighbours no longer keeps a colonist walking in place.
- A loaded game with colonists could plan their jobs half a second apart from the unsaved game: the colony planner's beat and each colonist's next assignment time were not saved. They are now (regression test included).

### Removed
- **The dynamic grass.** The instanced grass, flowers, ferns, reeds and pebbles around the camera, their shader, material and ground-tint texture are gone, with nothing running in their place.
- Local AI-assistant configuration and promotional drafts are no longer tracked (they stay on the maintainer's machine and are git-ignored), along with the obsolete pre-overhaul screenshots in `docs/screenshots` (replaced by `docs/media`).

### Changed
- Farm planning drops an always-false check (CodeQL).

## [0.1.1] - 2026-11-20

A Windows build, save-compatibility and colony fixes, and much deeper automated play testing. Saves from 0.1.0 load in 0.1.1.

### Added
- A Windows (64-bit) build next to the universal macOS build. The `Windows player` workflow runs the scripted tour of it on a GitHub-hosted Windows runner; `tools/package-windows.sh` packages it.
- Progression tests: on eight generated worlds, everything a new game can reach is worked out from what the world actually contains (starting kit, rolled loot, resource nodes, points of interest), and every technology, building, recipe and required item must be reachable. Another test checks that every content reference points at an existing definition.
- Soak tests: a settlement with two colonists, a furnace, crops and threats runs for two in-game days with a save and reload every quarter-day, checking validation, reservations, carry weight and positions throughout. A reloaded game must evolve exactly like the game that was never saved, compared over ten in-game minutes.
- Regression tests for every fix below (155 EditMode tests in total).

### Fixed
- A content update that removes an item or lowers its stack size no longer makes saves with in-progress hauls unloadable: reservations that no longer fit are dropped with a warning, and the haul is planned again ([#5](https://github.com/Ale-Newport/AfterFall/issues/5)).
- Colonists no longer hold back fuel while ingredients are on their way to a machine, and wood hauled as fuel no longer counts toward a recipe that also takes wood ([#6](https://github.com/Ale-Newport/AfterFall/issues/6)).
- After a load, systems that tick slowly (farming, the threat director, resource regrowth) lost up to one tick of time. Each system's progress toward its next tick is now saved.
- Actions taken while dead (building, crafting, transfers) now say why they fail instead of failing silently.
- Scripted tour: `-afterfall-tour-patience <factor>` for slow machines; the infected screenshot is taken as soon as they close in; the power check fails only on a consumer that is denied power.
- Code quality ([#4](https://github.com/Ale-Newport/AfterFall/issues/4)): unused assignments removed (rendered textures and icons are byte-identical), explicit null checks for harvesting without a tool, farm plots without a farm definition, unpowered machines and generator rows in the strategic panel, and a documented empty `catch` in save-slot listing.

### Changed
- Version 0.1.1 in the player settings.

## [0.1.0] - 2026-11-19

The first public release: an early playable prototype of the whole survival → industry → settlement loop. A universal macOS build is attached; the Windows build is untested, and nobody has played the loop by hand yet.

### Highlights
- A deterministic 512 m valley with six points of interest, harvestable forest, a lake and roads.
- Third-person survival: hunger, thirst, stamina, carry weight, death with recoverable belongings.
- 36 items, 20 recipes, 17 buildable structures with snapping and explained placement rules.
- Furnace, machine workshop and electric pump; generators, poles, lamps and batteries on a power grid with priority load shedding.
- Two recruitable colonists who haul, build, farm, eat, sleep and flee, directed from a strategic view without omniscience.
- Wanderer and Runner infected with vision, hearing and barrier breaching, and a fair threat director.
- Versioned, checksummed JSON saves with migrations and backup recovery.
- Verified by 131 EditMode tests (headless on Linux, Windows and macOS, and in Unity), 7 PlayMode tests, and a scripted tour of the macOS build with 0 failed checks and 0 logged errors.

### Added
- Visual overhaul (2026-11-09): a textured surface shader with procedural textures; illustrated icons for every item; sculpted low-poly characters with procedural animation and held tool models; crafted models for every structure, machine and container; weathered architecture and world props; textured terrain, instanced ground cover and a lake shader; a dynamic sky with sun, moon, stars and clouds, time-of-day lighting and a filmic grade.
- `tools/gallery.sh` and the `ArtPreview` tool for visual review of every model, icon and texture.
- Open-source project files: MIT license, contributing guide, code of conduct, security policy, issue forms, pull request template, CODEOWNERS and `.editorconfig`.
- CI on Linux, Windows and macOS with lint (warnings as errors, formatting, `.meta` files, actionlint, shellcheck) and a NuGet vulnerability audit; CodeQL for C# and workflows; a gitleaks history scan and pull-request dependency review; Dependabot for actions and NuGet; a release workflow that publishes notes from this changelog.
- `tools/package-macos.sh` packages the macOS build with a SHA-256 checksum and attaches it to a release.
- README demo GIF, screenshots and social preview image from the scripted tour (`docs/media`, kept out of Git LFS).

### Changed
- Test tooling: Microsoft.NET.Test.Sdk 18.12.0 and NUnit3TestAdapter 6.3.1. NUnit stays on 3.x and Newtonsoft.Json on 13.0.2 to match Unity.
- The CI workflow is now `ci.yml` (it was `simulation-tests.yml`).

### Fixed
- Loaded games now continue the same random sequences: the player, infected, threat and farming streams are saved (before, a load restarted harvest yields, loot, crop yields, wandering and spawns from the start of the game). Infected attack cooldowns and idle and search timers are saved too, so an attacking infected no longer strikes the instant a save loads. Older saves still load and start those streams fresh.
- A dead colonist no longer keeps their bed, so a new survivor can be recruited into it.
- Taking the last stack out of a ground drop one slot at a time removes the empty bag, as Take All already did.
- Watering a crop with a full backpack destroyed the empty bottle; it now asks you to make room first.
- Clearing a machine's recipe during a cycle locked the machine; it now waits for the cycle like changing the recipe does.
- An announced raid spawned at its original point even if the player had walked up to it or built next to it in the meantime. The group now changes course with a fresh warning, or the raid is called off when no fair point exists.
- Seven regression tests cover these fixes (131 EditMode tests in total).
- Mesh normals on millimetre bevels (NaN lighting showed as white blobs); new games start in 2.4 s instead of 3.3 s thanks to background texture warm-up.
- `tools/run-unity-checks.sh` and `tools/gallery.sh` stop if they cannot change to the repository root.

### Security
- Branch and tag rulesets: changes from anyone but the maintainer need a pull request with code-owner approval; force pushes and deletions are blocked.
- Secret scanning with push protection, Dependabot alerts and security updates, private vulnerability reporting, read-only workflow tokens, SHA-pinned actions and approval before workflows run for outside contributors.
- `.gitignore` excludes signing keys, certificates and provisioning profiles; `.env.example` documents the optional tool variables.

## [0.1.0-dev.3] - First runs in Unity (2026-11-07)

### Added
- The tour covers every system: menus, a shelter with a barricade the infected breach, repair, demolish, melee, fleeing, eating and sleeping colonists, a second survivor's long walk, a pump outpost with irrigation, poles and cables, batteries, priority shedding, death and recovery, pause and the F3 overlay.
- The tour builds and runs a settlement: construction, technology unlocks, smelting, a powered workshop, a power outage and recovery, a recruited colonist hauling, building and farming, and a save and reload that keeps all of it. Checks print `FAIL` lines, and `tools/run-unity-checks.sh` fails on them.
- `BuildController.PlanAt` (planning through the interactive placement rules) and `CameraRig.Look` for tools.
- `-afterfall-tour <dir>`: a scripted tour of a build. It visits the main screens, captures screenshots, logs rendering state and frame times, counts logged errors, then quits.
- `tools/run-unity-checks.sh`: EditMode and PlayMode tests, a macOS build and the tour in one command.
- In-engine screenshots in the README.

### Fixed
- Saves were rejected as corrupt under Unity's Mono runtime: the checksum depended on number formatting.
- Terrain was invisible, then unlit and glossy, in player builds (instanced terrain variants stripped; smoothness read from texture alpha).
- Illegible HUD bar labels, an empty banner, an overflowing panel heading, see-through windows, and the wording of the crafting-station message.
- A URP warning on every new game (`Camera.layerCullSpherical`).
- Survivors hiding indoors snapped onto roofs (roofs, ceilings and canopies are no longer walkable).
- Most POI buildings were unreachable for colonists and infected (NavMesh agent 0.35 m, doors 1.6 m).
- Colonists walked forever toward unreachable targets; they now give up with a reason.
- Colonists burned building planks as fuel; automatic refuelling uses only items tagged `fuel`.
- Raw machine state names in the UI, overflowing recipe buttons, toasts over the strategic panel, and "Idle: Idle" in colonist cards.
- Player-built doorways and foundations sealed the NavMesh (one carve box per footprint); each blocking part now carves on its own.
- Walls could not meet at foundation corners, so shelters could not be closed.
- New recruits idled at their hideout; idle colonists far from their bed walk home.
- Infected never breached barriers in the game: the end of a partial path counted as arrival.
- Each death was handled twice (two events, two messages, a doubled death count).
- White text fields hid typed text; movement bindings read "Move Up/Down".
- Tour runs autosaved into the player's save folder.

### Changed
- Unity 6000.3.28f1 serialization upgrades of project settings and URP assets; `Packages/packages-lock.json` is committed.

## [0.1.0-dev.2] - Phase 6 groundwork (2026-11-07)

### Added
- Colony: recruitable survivors, a job board (haul, build, farm, eat, rest), assignment by priority, preference, skill and distance, reservation-backed hauling with failure reasons, needs, fleeing, death, saves, and a strategic colony panel.
- Agriculture: seed potatoes, planter beds, watering, pump irrigation, harvests, the Agriculture technology.
- Runner infected archetype; infected batter barriers that block them and hunt colonists.
- Repair (E on damaged barriers, panel buttons) and demolish (hold X) controls.
- Procedural audio with captions and a master volume setting.

### Fixed
- Twelve runtime issues in the never-run Unity layer, found by an independent code review. They include a crash that would have frozen new games on the loading screen, hidden main-menu windows, inside-out roofs, build fog stripping, agents moving while paused, and editor-only tooltips.

### Changed
- Simulation performance: the busy-settlement frame cost dropped from 0.030 ms to 0.007 ms after caching the structure order.
- The loading screen is shown before world generation and save loading.

## [0.1.0-dev.1] - Phase 0–5: prototype foundation (2026-11-07)

### Added
- Unity 6000.3.28f1 project with pinned packages, URP settings from the official 3D (URP) template, Git LFS rules, a repository-local commit-msg hook that blocks AI attribution, and project Claude Code settings with attribution disabled.
- Engine-independent simulation core: ids, deterministic RNG, typed events, 48-minute day clock, fixed-rate tick scheduler.
- Transactional inventory: weight limits, filters, durability, item and space reservations, two-phase transfer tickets.
- Crafting queue, 20 recipes, technology unlocks driven by world activity (4 technologies).
- Construction: placement rules with explanations, blueprints, delivery, work, cancel, demolish, repair, no item loss.
- Industry: furnace, machine workshop, water pump; explicit machine states; semi-automatic adjacent-storage transfer.
- Electricity: generators, poles, lamps, batteries, priority load shedding, load-proportional fuel use.
- Survival needs, death drops and respawn; Wanderer infected AI with perception and noise; threat director with fair spawning and announced raids.
- Deterministic 512 m world: lake, ridge, roads, ~1,000 trees, six POIs and a start camp.
- Versioned saves with checksums, migrations, validation, atomic writes and backup recovery.
- Unity presentation: runtime-built world (terrain, props, nodes, structures), third-person character with procedural animation, Cinemachine third-person and strategic cameras, NavMesh zombies, build mode with snapping, strategic view with fog of war and power overlay, UI Toolkit HUD, windows, menus and key rebinding, day/night lighting, performance overlay.
- Editor tooling (scene bootstrap, content validation, benchmark, command-line builds), PlayMode smoke tests, and a Unity compile-check harness that needs no license.
- 100 EditMode tests (run headlessly via .NET and in CI).

### Known limitations
- Not yet run in a licensed Unity Editor; in-engine behaviour is unverified (see docs/PROGRESS.md).

[Unreleased]: https://github.com/Ale-Newport/AfterFall/compare/v0.1.1...HEAD
[0.1.1]: https://github.com/Ale-Newport/AfterFall/releases/tag/v0.1.1
[0.1.0]: https://github.com/Ale-Newport/AfterFall/releases/tag/v0.1.0
