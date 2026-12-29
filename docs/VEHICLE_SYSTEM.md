# Vehicle system

Vehicles are real, saved world entities that can be found, unlocked or hotwired, driven, refuelled, repaired, loaded with cargo, parked and found again after a reload.

## Vehicles, wrecks and scrap
The controls depend on what you find.

| Kind | What it is | Looks like | E / LMB |
|---|---|---|---|
| Coast3 commuter | A car on a downtown circuit or a local street | Moving wheels and working brake lights | **E** signals the driver, **E** beside the stopped car takes the wheel |
| Working vehicle | A `VehicleState` that can be driven (fuel, key or hotwire) | Painted body, glass, wheels, interior | Per part: doors, trunk, glovebox, hood, filler, seat |
| Abandoned vehicle | A `VehicleState` that needs fuel, a battery, its key or repairs | The same, dirtier | Per part; the window says why it will not start |
| Burnt-out wreck | A `wreck_car` resource node ("Burnt-Out Wreck") | The burnt shell of one of the same bodies: no glass, bare rims, doors and lids hanging or gone, soot and rust | **Hold E** for 1.2 s to salvage scrap; LMB does nothing |
| Salvage prop | Decorative scenery | — | Nothing |

**The scrap bug.** Before this change, `wreck_car` nodes were drawn with the same body as a parked car and harvested on E or a left click, so clicking what looked like a normal car gave scrap. Now wrecks are drawn burnt and stripped, salvaging them is a deliberate hold with its own prompt ("[Hold E] Salvage for scrap — burnt out, not a working vehicle"), and recognisable cars across the world are real vehicles: the valley's gas station has a cream sedan (`vehicle:route9_sedan`, its key in its glovebox, an empty jerrycan in the trunk), the 2 km region parks cars along its roads (`vehicle:parked:{road}:{n}`, about one per 650 m, deterministic from the seed), and the basin parks them on city streets (`vehicle:park:{bi}:{bj}`) and country roads (`vehicle:road:{cx}_{cz}:{n}`). They are keyed seeds, created once, also in older saves (chunks seeded before they existed get them when next visited). A seeded car whose spot turns out to be inside a building or another vehicle is moved by its view to the nearest clear, level ground, and that position is saved.

## Northbridge traffic

On foot, aim at a car within 18 m and press **E**. Let it clear the junction first. A driver waits for up to 12 seconds. Move beside the stopped car and press **E** when the prompt says “Take the wheel”. A car already stopped at a light can be taken directly at close range. The key stays in the ignition and the engine is running. Use W/S to accelerate and brake, A/D to steer and E to get out. Scheduled public transport keeps its passenger and freight controls.

The interaction also works in the other coast3 towns. There are 48 downtown cars and 796 local cars; which kind each is follows from the world's seed, its slot and the streets of its round (see "Which kinds stand and drive where"). On narrow sections drivers reserve the whole overlapping stretch before entering. Signals are staggered between nearby streets and the pedestrian phase is exclusive. The surveyed rounds lie close to the middle of streets eight to ten meters wide, to pass what is parked. Where nothing is parked on its side, a local car keeps to the middle of its own half (`Car.Right`, `StreetTraffic.Lanes.cs`) and is back on its round well before a bend or a parked car. This follows from the place alone, so no save holds it, and it stays so when the infected are about: drivers steer round them from there. Whatever leads a car away from it at once, an alarm or somebody who parks, is steered by hand (`DriverNerve`, which is saved), so a car never jumps aside. The car the survivor drives counts as traffic here, not as parked.

A successful handover removes one autonomous car, reconnects any queue and keeps the model, paint and original key on a normal vehicle. The eight older circuits retain `commuter:<circuit>:<slot>`. Local cars use `commuter:local:<x>:<z>` with the service origin in centimetres. The existing vehicle save record keeps its fuel, cargo and condition. When restoring the timetable, the game skips keys already in the vehicle collection. A wave to a passing driver is temporary.

## Service buses (Domain/World/BusRun.cs, BasinWorld.Buses.cs, StreetTraffic.Buses.cs, Services/GameSession.Buses.cs)

A bus runs by the clock: `TransitLine.Pose(time)` says where it is, which way it points, how fast it goes and whether its driver brakes, and boarding, the map, the timetable and a loaded save all ask the same function.

- **The round** is planned once per content (`BusRun`): the right-hand lane both ways with rounded corners, the kerb at the stop, a turn in three moves at each end, and the lights on the way. It is driven once with a driver's rules, and the position is written down every quarter second. The lights and the round share one clock, so the bus finds the same lights in every round. A line whose way and lights take longer than its timetable gets four more minutes for each way, so all rounds together repeat after 96 minutes.
- **The ends** (`BasinWorld.EndOf`) are chosen near the stop, where the turn fits between the kerbs, off the zebras, away from where cars queue at a red light and apart from the stands of other lines. The path from the stop stays clear. The departures in `*Lines.cs` (and in `routes.py`) were found with this plan, so that no two buses are ever in one place.
- **Everybody else minds it**, because it cannot brake for anybody. Every step the traffic looks ten seconds ahead along each bus near the survivor. Drivers pull over for one that comes from behind, keep right for one that comes towards them, follow one that goes ahead, pass one that stands at its stop if the other lane is free and the light beside it green, and stay out of the whole circle where it turns round, from forty metres before it (`BusRun.Sweeps`). Walkers let it cross first, and whoever is where its body will be jumps aside. The bus itself swings up to 1.9 m out of its lane around what stands at the kerb, less where another bus comes the other way. It steers there at 2 m/s at most and only as it moves ahead, so it never slides or jumps; how far aside it is, and when it last sounded its horn, are saved (`WorldState.TrafficDelays`, keys that begin with `bus:`).
- **The survivor in its way** hears the horn and reads a warning 4.5 seconds ahead (`BusWarns`). Whoever stays is struck once (at most 65 of 100 health, less for somebody who stepped out right before it) and thrown clear; beside the bus they are only pushed aside. A driver is judged by where they will be, so nobody is told off who goes along before the bus; a vehicle that stays in its way is pushed aside and damaged as in a crash at that speed (`GameSession.BusRam`). Infected are run down like in front of a car, and colonists are hurt.
- **Lamps** (`PropBuilder.Bus.cs`, `BusLights`): the headlights with their pool on the road, tail and marker lamps and the saloon behind its windows burn after dark and in a storm; what the windows show of the saloon is a few flat sheets with seats before the wall and the dark windows across the aisle, in colors worked out through the grading of the night, so that it is a lit room and not a white sheet (`BusSaloon`, `BusSaloonTests`), and what they throw on the road is a band as long as the row of them (`MeshBuilder.LightBand`, `CityGlow.shader`). Whoever drives it is seen at the wheel at any hour, through the windscreen and the pane beside it. The brake lamps and the boards with the next stop show at any hour, too; indicators and brake lamps are lenses that follow the eye like those of the traffic signals, so they stay orange and red (`SignalColours`). The four nearest vehicles with headlights get a real spot light (`TransitFleet.Headlamps.cs`). A line that has ended stands dark at its stop, with nobody at the wheel.
- **On the wet road** a bus, a truck or a van keeps the streaks of the lamps and signals behind it from the road before it (`TallVehicles`, `StreakShade`): a streak is no picture of the lamp where it hangs, so without this it would run on through the bus.

## Types (Resources/Content/vehicles.json)
| Id | Category | Drive | Tank | Use | Doors | Trunk | How it starts in the valley |
|---|---|---|---|---|---|---|---|
| `sedan` | Car | front-wheel | 45 L, 0.08 L/km | 130 km/h, 1350 kg | 4 | 12 slots, 120 kg | Locked beside Millbrook Apartments; its key ("Blue sedan · MB-2187") is in flat 2's kitchen cabinet. A fuel can in the trunk. |
| `pickup` | Pickup | 4x4 | 70 L, 0.12 L/km | 115 km/h, 1850 kg | 2 | 24 slots, 400 kg | Unlocked at Hartley's Workshop, key lost: hotwire it. Scrap and parts in the bed. |
| `atv` | ATV | 4x4 | 12 L, 0.045 L/km | 75 km/h, 330 kg | 0 | 6 slots, 45 kg (rack) | At Dawson Farm with its key in the ignition and 2.5 L of fuel. |
| `hatchback` | Car | front-wheel | 38 L, 0.06 L/km | 120 km/h, 1020 kg | 4 | 10 slots, 90 kg | — |
| `wagon` | Car | front-wheel | 55 L, 0.09 L/km | 125 km/h, 1480 kg | 4 | 20 slots, 220 kg | — |
| `suv` | Car | 4x4 | 80 L, 0.14 L/km | 125 km/h, 2050 kg | 4 | 20 slots, 300 kg | — |
| `van` | Car | front-wheel | 70 L, 0.12 L/km | 110 km/h, 1950 kg | 2 | 36 slots, 800 kg | — |
| `taxi` | Car | front-wheel | 60 L, 0.085 L/km | 130 km/h, 1420 kg | 4 | 12 slots, 120 kg | — |
| `police` | Car | front-wheel | 68 L, 0.115 L/km | 165 km/h, 1650 kg | 4 | 14 slots, 150 kg | — |
| `ambulance` | Car | front-wheel | 85 L, 0.15 L/km | 110 km/h, 2850 kg | 2 | 30 slots, 600 kg | — |

In Greater Millbrook (world version 2) three more wait in the region: a locked grey sedan in Eastgate ("Grey sedan · EG-7730", its key in the Eastgate Apartments' flat 2 kitchen), a pickup on an Ashford street with its key in the ignition, and a quad bike in Pinecrest with 6 L of fuel. Roads there are graded for driving (tested: no 4 m stretch rises more than 0.35 m per metre) and two bridges cross the Kessel.

Seven more stand and drive in the Kessel worlds:

| Id | Drive | Tank | Use | Doors | Cargo | What it is for |
|---|---|---|---|---|---|---|
| `hatchback` | front-wheel | 38 L, 0.06 L/km | 120 km/h, 1020 kg | 4 | 10 slots, 90 kg | the thriftiest and the quietest |
| `wagon` | front-wheel | 55 L, 0.09 L/km | 125 km/h, 1480 kg | 4 | 20 slots, 220 kg | a family's room, often with camping things in it |
| `suv` | 4x4 | 80 L, 0.14 L/km | 125 km/h, 2050 kg | 4 | 20 slots, 300 kg | the fastest across a field, tows the most |
| `van` | front-wheel | 70 L, 0.12 L/km | 110 km/h, 1950 kg | 2 | load bay, 36 slots, 800 kg | carries the most; tall, leans, long to stop |
| `taxi` | front-wheel | 60 L, 0.085 L/km | 130 km/h, 1420 kg | 4 | 12 slots, 120 kg | a sedan with a bigger tank; little in it |
| `police` | front-wheel | 68 L, 0.115 L/km | 165 km/h, 1650 kg | 4 | 14 slots, 150 kg | the quickest on a road, poor off it, hard to hotwire; light bar |
| `ambulance` | front-wheel | 85 L, 0.15 L/km | 110 km/h, 2850 kg | 2 | treatment room, 30 slots, 600 kg | medical supplies, a high cab, light bar; slow and thirsty |

Each definition sets mass, torque, brakes, top speed, steering lock, fuel use, seats, doors, trunk size, body size and wheel layout, hotwiring time and difficulty, engine noise and paint options. The rest has defaults that fit a sedan:

| Field | Meaning |
|---|---|
| `trunkDoor` | `Lid`, `Hatch` (one tailgate) or `Doors` (two rear doors); which parts suit it and what the prompts call it |
| `cargoName` | what the cargo space is called when it is no trunk ("load bay", "treatment room") |
| `engineSound` | `four`, `six` or `single`: the recorded engine (`EngineSoundRules.KindOf`) |
| `tyreGrip` | the tyres' share of a sedan's grip: braking and corners |
| `massHeight` | height of the centre of mass (m) |
| `lean` | how much the body rolls and dives against a sedan: softer springs and weaker roll bars (`HandlingRules.SpringRate`, `RollBar`, `LeanDegrees`) at the same ride height |
| `softGround` | how much soft ground holds it back against a sedan; low for the off-road ones |
| `towMass` | the heaviest vehicle it pulls (kg) |
| `factory` | parts it leaves the factory with (`"lightbar": "lightbar"`), copied into `Fitted` when it comes into the world |

What the rules make of them (`DrivingFeelTests.EachVehicle_DrivesDifferently_AndEachIsBestAtSomething` prints and holds this table):

| | 0–60 km/h | stands from 60 km/h in | across a dry field | wet field after 10 s | tows | heard |
|---|---|---|---|---|---|---|
| Hatchback | 6.0 s | 10.9 m | 74 km/h | 52 km/h | 1100 kg | 21 m |
| Sedan | 5.7 s | 10.9 m | 77 km/h | 52 km/h | 1500 kg | 24 m |
| Taxi | 6.0 s | 10.9 m | 75 km/h | 52 km/h | 1500 kg | 24 m |
| Station Wagon | 6.1 s | 10.9 m | 74 km/h | 52 km/h | 1800 kg | 25 m |
| Pickup Truck | 6.3 s | 10.9 m | 77 km/h | 63 km/h | 3000 kg | 30 m |
| SUV | 6.5 s | 11.8 m | 92 km/h | 67 km/h | 3200 kg | 30 m |
| Cargo Van | 7.3 s | 14.0 m | 62 km/h | 36 km/h | 2100 kg | 29 m |
| Police Cruiser | 4.3 s | 10.4 m | 82 km/h | 49 km/h | 2000 kg | 31 m |
| Ambulance | 8.7 s | 15.1 m | 49 km/h | 31 km/h | 2300 kg | 33 m |
| ATV | 7.1 s | 10.9 m | 63 km/h | 60 km/h | 450 kg | 22 m |

A heavier body also takes less from the same crash and less from a body on the bumper (`ImpactRules.CrashShare`, `InfectedShare`: the hands of the infected reach less of a high cab), and dents spread over its real length (`DentRules`).

## Which kinds stand and drive where (Domain/Vehicles/FleetRules.cs, BasinWorld.Fleet.cs, StreetTraffic.Fleet.cs)
`FleetRules` holds two tables, in per cent, of what stands and what drives in each of six kinds of place: homes, centre, works, station, town, country. Small cars and estates stand among homes, vans and pickups by the sheds, taxis at the stations, pickups and off-roaders in the country.

- **Parked ones** (version 3 worlds): the old draw still says where a vehicle stands, its heading, paint, condition, fuel share, lock and key. Its kind comes afterwards, once the chunk is finished, from a stream of its own (`fleet:` + key), and only a kind that has room is taken: clear of walls, trees, lamps, doors, foot paths and other vehicles by its own length and width. The region and the valley (versions 1 and 2, also where they lie inside the basin) keep their three kinds.
- **Vehicles of a building** (coast with Northbridge and the hillside only; keys `vehicle:service:…`): two or three police cars at a police station, ambulances at a hospital and some clinics, vans and pickups at workshops, an off-roader at the barracks, taxis at stations, landings, airfields and hotels, a van behind some stores, a pickup, off-roader or quad bike at about half of the barns (a shed with fewer than four buildings within 150 m; any other shed is a workshop). They are locked more often than others and better kept. None stands before a door (the doors the building has, `BuildingPlans.FrontOf`), in a street corner or where passengers arrive. A taxi waits within reach of a road (its edge is never more than 7 m away), on asphalt laid for it (the prop `taxi_rank`, painted by `WorldBuilder`); a stop with no such place has none.
- **The ends of the tracks** (`BasinWorld.Rails`, `WorldGenerator.Region`): in every world with a railway a buffer stop (`rail_end`) stands where a rail ends and no other goes on, and the railcars of the coast that turn round there halt with their nose before it. Rails and stops are pitched along the slope, so that one length of track goes on from the other.
- **What is in them** (`VehicleLoot`, tables `vehicle_*` in loot_tables.json): each is loaded once, when it comes into the world, from a stream of its own key. Police: rounds in most, a gun in about one of four, a vest in one of three, a radio, a nightstick. Ambulance: bandages nearly always, a first aid kit or antibiotics in more than half. Van: tools and materials, or goods from the shops. Estate and off-roader: camping things in about half. Taxi: next to nothing.
- **Traffic**: each kind is spread evenly over the streets it belongs in. A van drives only where every street of its round is at least 5 m wide, an ambulance 6 m. By the hour, in every game: from 21:00 on the vans go home first, then most private cars, and at 03:00 about a third of the traffic is left, nearly all patrols and ambulances and half of the taxis among it. They are also the last to leave when a district falls.
- **Room by size**: the stopping line, the queue, what a driver yields to, the kerb a driver pulls up on, the stretches too narrow for two, and the crossings that wait all count the real length and width (`Car.HalfLength`, `Overhang`). `FleetTrafficTests` runs 90 minutes with nothing but vans and ambulances: nothing locks up and nothing touches.
- **Sirens**: the emergency vehicles of the city events are a police car and an ambulance, or two police cars, by the event's number.
- **Older saves**: a vehicle that is in the save keeps its kind, place, paint, load and lock. Chunks not yet visited get the mix. A building's own vehicles also come in chunks seen before, but never onto something the player built or into another vehicle, and only while the survivor is more than 230 m away; until then the place stays empty, in a loaded game as in one that is played on (`ChunkStreaming.ParkMissing`). The passing traffic was never saved: an older save shows the new kinds at the same places on the same rounds, and a car that was taken over or left behind stays what it was. Nothing was added to the save format.
- **New games on a known seed** have the same people as before: the ids of a building's own vehicles follow from their keys (`IdAllocator.Keyed`), and an ordinary vehicle uses up as many counted ids as the old draw did, so nobody made after them gets another id, and with it other clothes or another voice.

## Domain (Domain/Vehicles, Services/VehicleService.cs)
`VehicleState` (saved in `WorldDto.Vehicles`): position and yaw, paint, fuel, engine/body/tyres/battery condition (0–100), lock and lock name, key in the ignition, hotwired, smashed window, engine on, doors open, known (shown on the map), claimed (the settlement's), odometer, trunk inventory, creative-spawned flag and layout seed key. `PlayerState.VehicleId` records who is at the wheel, so a game saved while driving reloads at the wheel.

Rules (`VehicleRules`), all with a reason when they refuse:
- **Getting in**: a locked vehicle opens only with its key (a `key` item tagged with the vehicle's lock name); otherwise smash a window (X held for a second: loud, a little body damage, the doors can no longer be locked).
- **Starting**: needs its key, the key in the ignition, or a hotwired ignition; a battery above 5 %, an engine above 10 % and fuel.
- **Hotwiring** (an abstract skill check, no real-world procedure): hold F at the wheel for the vehicle's hotwiring time (5–8 s). It needs a screwdriver and uses a length of copper wire per attempt. The chance (10–95 %) improves with the Electrification technology, a charged battery and a sound engine, and drops with the vehicle's difficulty. Success lets it start without a key from then on; failure sparks, sets the horn off (a 32 m noise the infected follow) and chips the engine and battery. Rolled from the saved session random stream, so it is deterministic.
- **Fuel**: litres = km × L/km × (0.6 + 0.4 × throttle) × (1 + wear) + idling time. The engine stalls when the tank is empty. A sealed fuel can adds 12 L; if the tank cannot take it all, the rest goes into a carried jerrycan with room, and without one the can is not opened (fuel is never spilled).
- **Repairs** (hammer needed except for the battery): engine +40 % for 2 mechanical parts, body +35 % for 4 scrap metal, tyres +50 % for 1 part and 2 scrap, battery replaced with a battery. With a **car battery** in the backpack the battery repair swaps it in instead: the vehicle takes the car battery's charge and its old battery comes out into the backpack with the vehicle's old charge.
- **Siphoning** a tank into a jerrycan needs a hose (an item with the `siphon` tool action, the rubber hose).
- **Crashes**: impacts above 4 m/s damage the body (from 5 m/s they leave a dent), and the engine once the body is weak; a crash above 14 m/s hurts the driver.
- **The infected** attacking someone in a vehicle tear at its body until it gives way. Bodies on the bumper have their own section below.
- **Getting out**: only below 3 m/s; the engine is switched off.

`VehicleSystem` (1 Hz) makes running engines noisy and lets an engine left running idle its fuel away.

## Parts and fittings (Domain/Vehicles/VehicleParts.cs, Services/VehicleService.cs)
Vehicle parts from the item catalogue are fitted from outside the vehicle, engine off, with the tools each part names
(`vehicleFit` on the item: slot, factor, body and tyre points, tools, what the vehicle must have). Every refusal says why.

| Slot | Parts | Tools | What it changes |
|---|---|---|---|
| tyre | Worn Wheel, Wheel, Performance Wheel | a jack and a wrench | tyres +20 / +25 / +30 points |
| brakes | Worn Brakes, Brakes, Vented Brakes | a jack and a wrench | brake torque × 0.85 / 1.0 / 1.2 |
| suspension | Shock Absorbers, Heavy-Duty Suspension | a jack and a wrench | crash damage × 0.85 / 0.7 |
| muffler | Rusted, plain and Quiet Muffler | a jack and a wrench | how far the engine is heard × 1.15 / 0.85 / 0.7 |
| tank | Small, plain and Long-Range Fuel Tank | a jack and a wrench | fuel capacity × 0.75 / 1.0 / 1.4 (a smaller tank is refused until the fuel is below it) |
| trunk | Shallow and Deep Cargo Tub, Cargo Tub, Cargo Box | a wrench | cargo weight × 0.8–1.6, body +4 (not on the quad bike's rack; a smaller tub is refused until the load fits) |
| seat | Car Seat, Fold-Flat Rear Seats | a wrench | body +5; fold-flat seats add a quarter to the cargo weight (vehicles with rear seats) |
| door, lid, hood | Front and Rear Car Door, Rear Van Doors, Trunk Lid, Car Hood | a wrench | body +12 to +20 |
| window, windshield | Front and Rear Door Glass, Windshield, Rear Window | a screwdriver | body +3 to +10; door glass replaces a smashed side window (the doors lock again) |
| glovebox | Glove Compartment | a screwdriver | the glovebox holds half as much again |
| lightbar | Light Bar | a screwdriver | needs a roof; police cars and ambulances have one from the factory; switched on it flashes red and blue and lures the infected from 55 m, taking 10 points of battery a game hour |
| ornament | Hood Ornament | none | needs a hood; it claims the vehicle for the settlement |

Remembered slots (brakes, suspension, muffler, tank, trunk, seat, glovebox, light bar, ornament) are saved in
`VehicleState.Fitted` (`VehicleDto.Fitted`) and the figures follow them: `VehicleFitRules.FuelCapacity`, `BrakeTorque`,
`CrashFactor`, `EngineNoise`, `CargoWeight` and `GloveboxWeight`, which every refuel, pump, filler, crash, engine
noise and trunk uses. An older save loads with the vehicle's own parts; an unknown part id is dropped with a warning.

- **Foot pump** (`inflate`): soft tyres come up 20 points a go, never past 60 %; worn treads need new wheels and
  shredded tyres (below 5 %) cannot be pumped.
- **Battery charger**: with the hood open and a structure with power to give within 8 m (a running generator or a
  charged battery bank on its network), the charger is clipped to the battery and plugged in: it draws 300 W from the
  network (`PowerSystem.Plug`; served after the consumers) and charges 100 points a game hour while the network carries
  it. A full battery stops it; the lead pulls out if the vehicle moves away; unclipping puts it back in the backpack.
  A flat battery's start refusal names the charger.
- **In the world**: the vehicle window's "Parts and fittings" page lists every part in the backpack with "Fit the …"
  (disabled with the reason) and the pump, light bar and charger buttons; fitting crouches at the wheel, door,
  window or hood (`BodyAction.Repair`, the part going on at the contact moment) and is a 9 m noise. The light bar and
  the ornament are drawn with their own item models on the roof and the hood (`VehicleView.Fitted.cs`, no colliders).

## Car keys

A car's own key is a `car_key` (`VehicleRules.CarKeyItem`), found in its glovebox or given with a spawned car; any key
item labelled with the car's lock name opens it (`LockRules.HasKey`), so plain keys from older saves still work.

## Presentation (Presentation/World/VehicleView.cs, Presentation/Art/Vehicles)
- **Models** (`Presentation/Art/Vehicles`, free of the engine, so that a worker thread builds them and the tests measure them): ten bodies of the years 1985 to 2005 without a brand, one `CarPlan` each. `CarForge` cuts a curved shell along the outlines of the plan into doors, lids, windows and lamps, and adds the cabin, the engine bay, the load space, the wheels, liveries and signs. The skin, the turned-in edge of a panel and the lining all give way around an opening; a rubber seal on the frame of each door covers the gap towards the cabin, or whoever sits inside would see the paint of the frame in it. One mesh kit for each kind (`VehicleKit`), built while the game loads, serves every vehicle of that kind, driven, parked or passing by.
- **Levels of detail** (`Bodywork`): four meshes, of about 50,000 to 64,000, 14,000 to 18,500, 3,000 to 4,900 and at most 1,350 faces (the quad bike has fewer). The next one takes over at 6.8, 19 and 56 m for a lens of 60 degrees, times the level bias of the graphics quality: 0.65 on Low (4.4, 12 and 36 m), 1.2 on Medium, 2 on High, 3 on Ultra. On Low the camera behind a vehicle already shows the second mesh, so it keeps the creases of the waistline, the mirrors and a lining in the doors, in high cabs and in the box of the ambulance; the third still has the mirrors and the tall letters, and its wheels and grille are as bright as the finer ones look as a whole. The last mesh (`CarFew`) is the third with its edges folded in, the most harmless first; lamps, windows, plates and wheels weigh more, so they stay. One level fades into the next; a wreck changes at once, as its levels have the same outline: what hangs open or is missing near by does so across the street too.
- **Shaders** (`AfterfallCar`, `AfterfallCarGlass`): one material each for all vehicles and wrecks. The mesh says what a spot is made of (`CarStuff`) and which lamp lights it; the 32 bits of the renderer (`CarBits`) hold the paint, condition, dirt, seed, lamps and breakage of the one vehicle. Dust, chips, bared primer and rust grow as **Body** falls. A shut line finer than a pixel is drawn one pixel wide and fainter (`CarStuff.Line`), so that it does not break up, and an aerial never gets finer than a pixel (`CarStuff.Thread`; `AfterfallThin.hlsl`, which barbed wire and guy lines use as well): of what it is drawn wider than it is, it shows what stands behind it (the picture of the frame before, with the haze and mist from there to the rod), or it would be a thick stick.
- **Number plates** (`NumberPlates`): each vehicle wears its own number, the one in the name of its lock when it has one ("Blue sedan · MB-2187"), otherwise one drawn from its key. It is not saved. The board is aluminium, over which no rust grows, and print finer than a pixel pales into it. Cabs and patrol cars also show its last three figures on their sides (`CarFigures.Badges`), as the number they have in their fleet. The signs are a small mesh of their own for each part that carries some, drawn at the first two levels; what all of a kind have in common (POLICE, AMBULANCE) is on the shared shape and, if it is tall enough, also on the third.
- **Rain**: drops stand and run on the panes and show from within as small lenses. With the lamps on, the wipers sweep the windscreen while it rains, each vehicle at its own beat (`CarWipers`; the shader swings them), and the drops come back behind the blade.
- **Wrecks** (`CarForge.Wreck`): eight burnt shells, from the hatchback, the station wagon, the pickup, the off-roader, the van, the taxi and twice the sedan, and the same eight picked clean. Each has the color of a car under its soot (`CarForge.WreckPaint`). Which one stands at a place comes from the key of the resource node (`ResourceNodeState.LookOf`), so it is the same after loading or a long walk.
- **Physics**: a rigidbody on four `WheelCollider`s (Unity's built-in Vehicles module, now enabled in the manifest), lowered centre of mass, speed-sensitive steering, front-wheel or four-wheel drive, brakes and reverse, handbrake, downforce and a self-righting torque; a vehicle stuck on its side is set back on its wheels after a few seconds. Engine condition scales torque and tyre condition scales grip. Away from the survivor (over 90 m) a vehicle is kinematic and still.
- **Layer**: vehicles use a new `Vehicle` physics layer: solid for people, placement and interaction, but left out of the NavMesh bake and ignored by the camera. A parked vehicle carves the NavMesh with an obstacle so agents walk around it.
- **Driving**: E gets in (the driver's door swings open and the survivor sits at the wheel in a seated pose), W/S throttle and brake/reverse, A/D steer, Space handbrake, F engine on/off (hold F to hotwire), E gets out beside the driver's door (or the other side, or behind, wherever a person fits), R opens the vehicle window. A chase camera swings behind the vehicle when the mouse is left alone; the mouse wheel brings it closer and, at the end, into the driver's seat, and back out again (the line of keys at the wheel says so). From the seat the view looks 10 degrees down (21 on the quad bike), at the road, the wheel and the dials. The steering wheel (the quad's handlebar) turns with the hands, and the needles of the two large dials show the speed (a stroke every 20 km/h) and the engine's revs (every 1,000 a minute), a small one beside them what is in the tank: near by they are parts of their own (`CarModel.Turning`, `Bodywork.Turn`), farther off the wheel belongs to the body. A status line shows speed, fuel, the engine and how it starts, and condition.
- **Lights and engine**: two headlights (one on the quad bike) and red tail lights come on with the engine at dusk, at night and in rain or storms; L switches them between automatic, always on and off. Every tail lamp and indicator throws a light of its own (`CarGlow`), from just before its glass and before the bumper, away from the body and down, in a cone that leaves the body behind it dark (`CarBeamTests`), and none once it is smashed. The back doors of a van and the tailgate of a pickup, standing open, come right before the lamps beside them and take that light from the road. On Low a light bar throws no shadow, as a dot of the shadow map is as large as the bar is high (`Bodywork.ShadeBar`). A light cookie (`CarBeam`) takes back what the beams throw steeply down, so that the road is about evenly lit from the bumper to ten meters ahead and unchanged beyond (`CarBeamTests`). Engine, tyres, wind, skids, springs and the siren of a light bar are heard through `CarVoices`, fed by `IVehicleSound` (docs/AUDIO.md). Bodies and paint are mapped in the vehicle's own space, so nothing of the ground shows on them. Before a wall or another car the beams are turned down, as the eye gets used to the glare (`LampGlare`): by the mean of seven rays over the width of the road, so one post ahead takes only its own part, while whatever stops three of them counts by its own distance. The nearest four cars of the traffic have the same beam with one lamp for both (`CarBeam.TrafficStrength`), turned down in the same way; farther off, on Low, and faintly near by, a drawn pool from the bumper on stands for it (`CityGlow.shader`). A lamp a meter above the road lights every slope of its grain from the side, and for whoever faces it the road would look like crumpled leather with bright ridges for cracks: after dark the ground shader takes most of the grain and the shine of oil spots back from dry asphalt (`AfterfallNightRoad`, `RoadAtNightTests`); a wet road and the pavement stay as they are. The torch in the hand goes by the mean of its five rays. People do not turn a lamp down, so the way behind them stays lit: what is too much for a face or a jacket by night the shader of the characters takes back, each color for itself so that cloth keeps its own, and darker where the body turns away from the lamp, so that it keeps its shape (`AfterfallGlare.hlsl`, `GlareTests`; vehicles, what somebody carries and the posts of lamps use it too).
- **Marks and dust** (`TyreMarks.cs`, rules in `TyreRules`): rubber behind a skid on dry asphalt, ruts in loose ground, dust from it at speed and smoke from a full skid. One mesh of 640 pieces; a piece fades after 90 s. Dust and smoke are `TyreDust.cs`, 192 puffs in one mesh.
- **Radio**: T turns through the stations (docs/AUDIO.md). The quad bike has none. With the engine off it uses the battery, 1.1 points a game hour, and stops at 3 %; the infected hear it at 14 m. The station is saved (`VehicleState.RadioStation`).
- **Parts** (`VehicleView.Parts.cs`): the prompt names the part under the crosshair, found in the vehicle's local space (`PartAt`): driver and passenger doors (left/right, front/rear on the sedan), the trunk lid (sedan), the tailgate and bed (pickup), the rack (quad bike), the hood, the fuel filler, the seat (through an open door, or the quad bike's saddle), the glovebox (through an open passenger door) and the body. **E** does the part's main thing, **F** its second:

| Part | E | F |
|---|---|---|
| Closed door | Open it (unlocks with the key; says when it is locked or blocked by a wall or another car) | — |
| Open driver door / seat | Get in (the survivor ducks in, then sits) | Close the door |
| Open passenger door | Open the glovebox and look inside | Close the door |
| Trunk / bed / rack | Open the lid or drop the tailgate, then look inside | Close it / raise the tailgate |
| Hood | Open it (the release is inside: a locked car needs its key), then the engine bay | Close it |
| Fuel filler | Pour the fullest jerrycan in | Siphon the tank into a jerrycan with room |
| Body | The vehicle window (condition, key, claim) | — |

  Doors, lid, tailgate, hood and glovebox are hinged panels that ease open and shut; open doors stick out and are solid (opening one checks the swing for walls and vehicles first). Locking closes the doors, the glovebox and a lidded trunk. Their state is saved (`DoorsOpen` bits, `TrunkOpen`, `HoodOpen`, `GloveboxOpen`).
- **Compartments**: the trunk (sedan 12 slots, 120 kg), the pickup's open bed (24 slots, 400 kg, reachable over the side without dropping the tailgate) and the quad bike's rack (6 slots, 45 kg, open) are the `Storage` inventory; the glovebox is its own small inventory (4 slots, 3 kg, items up to 1.5 kg; none on the quad bike). `GameSession.CanAccess` refuses a closed or locked compartment with the reason, and the glovebox is reachable only through an open front door or from a seat.
- **Repairs** of the engine and the battery need the hood open on vehicles with a hood; the body and tyres are repaired from outside. Repairs are refused from inside.
- **Vehicle window**: R at or inside a vehicle, or E on its body, opens the overview (condition, how it starts, key and lock, claim, doors, the glovebox from inside, body and tyre repairs). Opening the trunk or the hood opens it in its compartment mode (trunk/bed/rack beside the backpack with "Take everything"; engine bay with the engine and battery repairs); the glovebox mode is the same for the glovebox. Walking away closes it.
- **Map**: vehicles the survivor has been in, inspected or claimed appear on the map and minimap ("yours" when claimed).
- **Persistence**: the moving vehicle's transform is written back while driven, and while it settles or is pushed when parked.

## How it drives (Domain/Vehicles/DrivetrainRules.cs, SurfaceRules.cs, HandlingRules.cs)
The rules are plain figures tested without Unity; `VehicleView.Drive.cs` brings them to the wheels once a physics step.

- **Engine and gears** (`Gearbox`): five gears and reverse, a torque curve with its peak in the middle of the revs, an
  automatic that shifts up later with the foot down and lets go of the engine while it shifts, engine braking off the
  throttle. Air and rolling resistance set the pace, not a fixed damping. A worn engine pulls less.
- **Ground** (`RoadSurface`: asphalt, gravel, dirt, grass, sand, snow, rock): each has a grip dry and wet, a rolling
  resistance and a roughness. `TerrainStreamer.SurfaceAt` answers from a 2 m grid each terrain tile works out on its
  loading thread; anything that is not terrain is a road or a floor. Four-wheel drive finds more traction on loose ground.
- **Steering** turns at the speed of hands and comes back faster; the lock shrinks to what the tyres can hold at a speed.
- **Brakes** let go of a wheel that locks (ABS) and the drive lets go of one that spins, except on the quad bike. The
  handbrake locks the rear wheels and takes most of their side grip: a flick of the wheel with it slides the car round.
- **Instruments** (`DriveDial`): speed, revs with the red end, gear, fuel, and lamps for the lights, the handbrake,
  the engine and the battery, beside the minimap while somebody drives. The view widens by 10 degrees between 40 and 110 km/h, falls back a
  little and trembles on rough ground (`CameraRig.Driving.cs`; not with the camera shake switched off).
- **For sound and effects**: `VehicleView.Rpm`, `Revs`, `Gear`, `Throttle`, `Slip` (0 rolling to 1 a skid), `Surface`,
  `Wet`, `WheelsDown`, `Braking`.

## Bodies on the bumper (Domain/Vehicles/ImpactRules.cs)
A vehicle that is driven, or still rolls, goes through people instead of stopping at them as if they were posts; a parked
one is as solid as before.

| Closing speed | What happens |
|---|---|
| below 0.8 m/s | they are pushed aside |
| from 0.8 m/s | shoved: they stagger, unhurt |
| from 3 m/s (11 km/h) | knocked down, hurt with the square of the speed |
| from 6 m/s (22 km/h) | thrown: they fly, slide and lie where they come to rest |

Each body takes its share of the vehicle's speed by its mass, wears the body and the tyres a little, and leaves blood in the
combat area's pool. A crowd holds the car back by up to half a g, so it bogs down in a horde. The same holds for colonists
and for the people of the streets, who see a car coming and leap out of its way when there is time, sooner with the horn.
Someone run over there stays down or dead in the save (`StreetPersonDto.Hurt`). A person killed by a car stays dead, whether
they had a name or not: only whom the infected caught gets up again. Whoever is thrown stops at a wall, a tree or a parked
vehicle, and the gas of a bloated one goes with its body. The people at an evacuation post are not hit: they step aside
(docs/OUTBREAK.md).

## Horn, alarms and noise (Domain/Vehicles/CarAlarmRules.cs, Services/VehicleService.Noise.cs)
- **Horn**: hold **H** at the wheel. It is heard 45 m away and needs a battery.
- **Car alarms**: one locked car in four has one, the same ones in every game of a seed. A smashed window, a failed hotwiring
  or a knock from another car sets it off while the battery holds more than 20 points: it rings for 40 s, is heard 60 m
  away and flashes the indicators. Starting the engine or a flat battery silences it. What is left of the ringing is saved
  (`VehicleDto.AlarmUntil`).
- **Engine**: quieter than its figure when it idles, louder with the revs. **Crashes** are heard from 23 m upwards, with speed.
- A noise that goes on counts once for the streets (`InfectedPopulation.GoesOn`); alarms and crashes nearby wake a sleeper.

## Damage that shows (Domain/Vehicles/DentRules.cs, VehicleView.Damage.cs, World/Bodywork.cs, Art/Vehicles/CarDents.cs)
- **Dents**: a crash from 5 m/s leaves a mark where it struck, up to 25 cm deep; one near an old mark deepens it. The metal folds in a few long creases (`CarDents`). A vehicle
  keeps at most 24, one number each (`VehicleDto.Dents`; absent when there are none). The panels they reach get
  their own mesh, bent on a worker thread for each level of detail, with the paint scraped off; undamaged vehicles go on
  sharing theirs. Each body repair hammers out the worse half.
- **Lamps**: a mark beside a lamp smashes it: its beam and its glow stay dark. Working lamps glow, brake lamps by day too.
- **Glass**: a smashed side window leaves its shards in the frame; the windscreen cracks below 50 % body and is crazed below 25 %.
- **Smoke** comes from under the hood of a running engine below 30 %, thicker below 15 %.

## Fuel: pumps and jerrycans (Domain/Vehicles/Fuel.cs, Services/FuelService.cs)
- **Gas station pumps** (`fuel_pump` nodes) hold a station tank: the first time a pump is used it gets 160–700 L from the seed (basin stations are dry one time in five; a pump siphoned in an older save keeps what was left). The amount is saved (`NodeDto.FuelLitres`). E at a pump opens the **pump window**: the litres left, every vehicle whose filler is within the hose's 5.5 m and every jerrycan in the backpack, each with its level and a Fill button (disabled with the reason as a tooltip), the transfer's progress and Stop. Closing the window or walking away stops the pump.
- **Jerrycans**: `jerrycan_empty` (1.6 kg) and `jerrycan` (20 L). A can holds any amount: the fill is the stack's durability in decilitres, so it survives saves, transfers and trunks; slots and tooltips show "fuel 12.4 / 20 L" and an amber bar.
- **Transfers** run over time (`FuelService`, 10 Hz): the pump's hand crank 1.2 L/s, pouring from a can 0.8 L/s (1.6 L/s through a funnel carried in the backpack: tool action `pour`, `FuelService.ThroughFunnel`), siphoning 0.4 L/s. Whole decilitres are taken from one end and given to the other, so fuel is conserved. A transfer stops by itself, with the reason, when the target is full, the source is empty, the pump runs dry or the survivor walks out of reach (2.6 m from the pump or the filler). While it runs the prompt shows the progress and E stops it; the survivor holds the nozzle or the can at the filler (`BodyAction.Pump` / `Pour`); the pump window plays the crank as it starts.

## Towing (Domain/Vehicles/Towing.cs)
- **Hitching**: from the vehicle window's parts page ("Hitch behind the vehicle in front (tow chain)"), a vehicle with its engine off is hitched behind the vehicle whose back is within 4.5 m of its front, with a tow chain from the backpack (tool action `tow`: a heavy chain, a chain with a hook, a large hook). The survivor crouches at its front; the chain is worn once and stays on the hitch. Refused, with the reason, without a chain, with nothing parked in front, with the engine running, from inside, or when either vehicle is already in a tow.
- **Pulling**: as the tower reports its driving, `TowRules.Follow` keeps the towed vehicle's front 3 m from the tower's back and swings it round its own back toward the pull, like a trailer; its odometer runs and its tank is untouched. How hard it is follows from the towed one's mass against the tower's `towMass` (`TowRules.Load`): fuel per kilometre up to 2.3 times, and nothing from the engine above 40 to 60 km/h. A vehicle heavier than `towMass` is refused with the reason: a hatchback pulls no van.
- **The towed vehicle** cannot be got into, moved from the creative panel or joined to a third vehicle. In the scene its body is kinematic and put on the ground under its axles each physics step (pitched with the slope, wheels rolling), the NavMesh obstacle is off, and 40 links hang between the hitches, sagging when the chain is slack; what does not hang free lies on the road in a lazy curve (`CarChain`).
- **Unhitching** from either vehicle's end gives the chain back with its wear. The tow is saved on the towed vehicle (`TowedBy`, `TowChain`, `TowChainDurability`); the tower's side is rebuilt on load, and a tow whose tower is gone is let go with the chain in the towed vehicle's trunk.

## Creative panel → Vehicles
A searchable list of every vehicle type with its specification; spawn options for fuel (0/25/100 %), condition (25/60/100 %), locked, "give me its key" and paint. Spawning finds clear, level ground ahead with a physics box test (never inside buildings, on steep slopes, in water or on the survivor). The nearest creative vehicle can be refuelled and repaired, moved in front of you or deleted (its trunk spills on the ground).

## Tests
- Headless (`VehicleCompartmentTests`, 10): doors open, close, lock and unlock with the key, and locking shuts them; the trunk, bed, rack and glovebox with their limits and reasons; the hood and engine repairs; pumping over time with fuel conserved; jerrycan fill, partial pours, trunk round trips, siphoning and stopping when walking away; a funnel doubling a can's pour, and no funnel for a pump's hose; a sealed can overflowing into a jerrycan; the new state through a save, and an older save gaining a glovebox; parked cars along the region's roads (deterministic) and in the basin's chunks; the wreck's deliberate salvage.
- Headless (`VehicleTests`, 7): seeded placement and how each vehicle is reached; locked cars, keys and smashed windows; hotwiring needs, chance, consumption, consequences and determinism; fuel burn, stalling and refuelling; crashes, the infected and repairs; save and load with the trunk, keys and the driver; creative spawn, reset and delete.
- Headless (`VehiclePartTests`, 7): wheels need a jack and a wrench and fill the tyres; brakes, suspension, muffler and tank change their figures and a smaller tank waits for the fuel to drop; panels, glass, seats, cargo tubs and the glovebox, with the vehicles each suits; the foot pump's gain, cap and refusals; the light bar's lure and drain until the battery is flat; the charger from a powered network, stopping when full and waiting without power; the fitted parts, the light bar and the charger through a save.
- Headless (`DrivingImpactTests`, `DrivingFeelTests`, `DrivingNoiseTests`, `DrivingDamageTests`): blows by speed, what bodies take from the car, crowds, walkers and colonists; gears, torque, ground, rain, steering, ABS and stopping distances; the horn, which cars have an alarm, what sets it off and silences it, saving while it rings; dents, broken lamps, hammering out and their saves.
- Headless (`CarShapeTests`, `NumberPlateTests`): every body at every level is closed, looks outwards and keeps to its budget of faces; wheels turn free in their arches; the hand reaches every door by its handle; lamps, dents and shut lines; the farthest mesh keeps shape, lamps and plates; the driver sees the road and the dials and no paint around the shut doors; wipers stay on the pane; numbers of plates. `CarGripTests`: a driver's fists close round every rim and handlebar at every turn of it, the wheel turns exactly as far as the hands, the needles go round their dials and are seen from the seat, over the boss and the spokes of the wheel.
- In the build (`-afterfall-tour-scene cars`, `cars_streets`): the ten vehicles in a row by noon, in rain and at night, each from around and open; number plates; every change of a level on High and on Low; worn and dented ones; wrecks; the view from the seat; an avenue with sixty more parked cars, by day, at night and on Low.
- In the build (`-afterfall-tour-scene driving`): a country road through the gears, braking, the verge and the handbrake; infected at three speeds and a crowd; a crash and the damaged car by day and night; a wet city street at dusk and a car alarm.
- Bodies (`CarShapeTests` and the scene `cars`): head rests, door pockets, lamps and racks sit on what holds them; light, lamps, mirrors and tall letters stay in place from one level to the next; no paint shows on the inside of a door; two cabs and two patrol cars carry numbers of their own.
- Headless (`FleetTests`, `FleetWorldTests`, `FleetTrafficTests`): names, parts, towing weights, dents by size, the factory light bar; the mix by place, room round every parked vehicle and every lane, the old draw unmoved in every world version, older saves, loads over 400 vehicles each; the mix of the traffic, stopping lines by length, 90 minutes with long vehicles, sirens and a police car taken over.
- In the build (`-afterfall-tour-scene fleet`): a residential street, downtown, taxis at the station and the end of its track, the police station, the hospital, a farm; what a police car and an ambulance hold; the van and the off-roader driven with their figures; the light bar at night.
- Headless (`TowingTests`, 2): hitching and its refusals, pulling round a corner on a taut chain, fuel and the odometer, saving, unhitching with the chain's wear, a worn hook snapping, no third vehicle, a missing tower in a save.
- In the build (tour `TowScene`, `64b`, `64c`): on the road west of the gas station a sedan with an empty tank is hitched behind a pickup with a heavy chain, pulled more than 30 m along the road on the chain, and unhitched from the pickup's back.
- In the build (tour `VehicleFittingScene`, `20o`): a battered sedan by a fuelled generator gets its tyres pumped, three wheels, a front door, door glass, a windshield, vented brakes, a quiet muffler, a light bar and a hood ornament; its battery charges from the generator and the light bar flashes.
- In the build (tour `VehicleScene`): the sedan is locked; its key is found in the apartments; get in seated; start; drive more than 100 m along the road to the gas station (fuel and odometer change, upright); get out on safe ground; lock it; save, reload and find it where it was parked with the same fuel, locked, key in the backpack; get into the pickup, fail to start it, hotwire it, start it, run down an infected; ride the quad bike; spawn a pickup from the creative panel.
- Headless (`BusTests`): the right-hand lane both ways, no jumps in place or heading, the stand at the kerb and the free path to the stop, no two buses in one place, red lights, cars and buses apart at six towns, no jump and no two buses in one place as they are shown, a save in the middle of a swing, the warning before the blow on foot and at the wheel, nobody hurt beside it or told off before it, infected run down.
- In the build (`-afterfall-tour-scene buses`): a bus at its stop, under way and turning round by day, by night and in heavy rain, and somebody who stays in its way.

## Not done yet
Passengers and colonists driving, motorcycles, bicycles, trucks and tractors, buses to drive oneself, street furniture that breaks, commuters that swerve or crash, towing with a rigid bar or a tow truck, per-door locks (all doors lock together), opening the hood from inside. (Routes by road to the waypoint are in MAP_SYSTEM.md.)
