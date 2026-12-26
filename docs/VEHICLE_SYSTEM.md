# Vehicle system

Vehicles are real, saved world entities that can be found, unlocked or hotwired, driven, refuelled, repaired, loaded with cargo, parked and found again after a reload.

## Vehicles, wrecks and scrap
The controls depend on what you find.

| Kind | What it is | Looks like | E / LMB |
|---|---|---|---|
| Coast3 commuter | A car on a downtown circuit or a local street | Moving wheels and working brake lights | **E** signals the driver, **E** beside the stopped car takes the wheel |
| Working vehicle | A `VehicleState` that can be driven (fuel, key or hotwire) | Painted body, glass, wheels, interior | Per part: doors, trunk, glovebox, hood, filler, seat |
| Abandoned vehicle | A `VehicleState` that needs fuel, a battery, its key or repairs | The same, dirtier | Per part; the window says why it will not start |
| Burnt-out wreck | A `wreck_car` resource node ("Burnt-Out Wreck") | Stripped, burnt, rusted shell: no glass, no wheels, dark corrosion | **Hold E** for 1.2 s to salvage scrap; LMB does nothing |
| Salvage prop | Decorative scenery | — | Nothing |

**The scrap bug.** Before this change, `wreck_car` nodes were drawn with the same body as a parked car and harvested on E or a left click, so clicking what looked like a normal car gave scrap. Now wrecks are drawn burnt and stripped, salvaging them is a deliberate hold with its own prompt ("[Hold E] Salvage for scrap — burnt out, not a working vehicle"), and recognisable cars across the world are real vehicles: the valley's gas station has a cream sedan (`vehicle:route9_sedan`, its key in its glovebox, an empty jerrycan in the trunk), the 2 km region parks cars along its roads (`vehicle:parked:{road}:{n}`, about one per 650 m, deterministic from the seed), and the basin parks them on city streets (`vehicle:park:{bi}:{bj}`) and country roads (`vehicle:road:{cx}_{cz}:{n}`). They are keyed seeds, created once, also in older saves (chunks seeded before they existed get them when next visited). A seeded car whose spot turns out to be inside a building or another vehicle is moved by its view to the nearest clear, level ground, and that position is saved.

## Northbridge traffic

On foot, aim at a car within 18 m and press **E**. Let it clear the junction first. A driver waits for up to 12 seconds. Move beside the stopped car and press **E** when the prompt says “Take the wheel”. A car already stopped at a light can be taken directly at close range. The key stays in the ignition and the engine is running. Use W/S to accelerate and brake, A/D to steer and E to get out. Scheduled public transport keeps its passenger and freight controls.

The interaction also works in the other coast3 towns. There are 48 downtown cars and 796 local cars. On narrow sections drivers reserve the whole overlapping stretch before entering. Signals are staggered between nearby streets and the pedestrian phase is exclusive.

A successful handover removes one autonomous car, reconnects any queue and keeps the model, paint and original key on a normal vehicle. The eight older circuits retain `commuter:<circuit>:<slot>`. Local cars use `commuter:local:<x>:<z>` with the service origin in centimetres. The existing vehicle save record keeps its fuel, cargo and condition. When restoring the timetable, the game skips keys already in the vehicle collection. A wave to a passing driver is temporary.

## Types (Resources/Content/vehicles.json)
| Id | Category | Drive | Tank | Use | Doors | Trunk | How it starts in the valley |
|---|---|---|---|---|---|---|---|
| `sedan` | Car | front-wheel | 45 L, 0.08 L/km | 130 km/h, 1350 kg | 4 | 12 slots, 120 kg | Locked beside Millbrook Apartments; its key ("Blue sedan · MB-2187") is in flat 2's kitchen cabinet. A fuel can in the trunk. |
| `pickup` | Pickup | 4x4 | 70 L, 0.12 L/km | 115 km/h, 1850 kg | 2 | 24 slots, 400 kg | Unlocked at Hartley's Workshop, key lost: hotwire it. Scrap and parts in the bed. |
| `atv` | Quad bike | 4x4 | 12 L, 0.045 L/km | 75 km/h, 330 kg | 0 | 6 slots, 45 kg (rack) | At Dawson Farm with its key in the ignition and 2.5 L of fuel. |

In Greater Millbrook (world version 2) three more wait in the region: a locked grey sedan in Eastgate ("Grey sedan · EG-7730", its key in the Eastgate Apartments' flat 2 kitchen), a pickup on an Ashford street with its key in the ignition, and a quad bike in Pinecrest with 6 L of fuel. Roads there are graded for driving (tested: no 4 m stretch rises more than 0.35 m per metre) and two bridges cross the Kessel.

Each definition sets mass, torque, brakes, top speed, steering lock, fuel use, seats, doors, trunk size, body size and wheel layout, hotwiring time and difficulty, engine noise and paint options.

## Domain (Domain/Vehicles, Services/VehicleService.cs)
`VehicleState` (saved in `WorldDto.Vehicles`): position and yaw, paint, fuel, engine/body/tyres/battery condition (0–100), lock and lock name, key in the ignition, hotwired, smashed window, engine on, doors open, known (shown on the map), claimed (the settlement's), odometer, trunk inventory, creative-spawned flag and layout seed key. `PlayerState.VehicleId` records who is at the wheel, so a game saved while driving reloads at the wheel.

Rules (`VehicleRules`), all with a reason when they refuse:
- **Getting in**: a locked vehicle opens only with its key (a `key` item tagged with the vehicle's lock name); otherwise smash a window (X held for a second: loud, a little body damage, the doors can no longer be locked).
- **Starting**: needs its key, the key in the ignition, or a hotwired ignition; a battery above 5 %, an engine above 10 % and fuel.
- **Hotwiring** (an abstract skill check, no real-world procedure): hold F at the wheel for the vehicle's hotwiring time (5–8 s). It needs a screwdriver and uses a length of copper wire per attempt. The chance (10–95 %) improves with the Electrification technology, a charged battery and a sound engine, and drops with the vehicle's difficulty. Success lets it start without a key from then on; failure sparks, sets the horn off (a 32 m noise the infected follow) and chips the engine and battery. Rolled from the saved session random stream, so it is deterministic.
- **Fuel**: litres = km × L/km × (0.6 + 0.4 × throttle) × (1 + wear) + idling time. The engine stalls when the tank is empty. A sealed fuel can adds 12 L; if the tank cannot take it all, the rest goes into a carried jerrycan with room, and without one the can is not opened (fuel is never spilled).
- **Repairs** (hammer needed except for the battery): engine +40 % for 2 mechanical parts, body +35 % for 4 scrap metal, tyres +50 % for 1 part and 2 scrap, battery replaced with a battery. With a **car battery** in the backpack the battery repair swaps it in instead: the vehicle takes the car battery's charge and its old battery comes out into the backpack with the vehicle's old charge.
- **Siphoning** a tank into a jerrycan needs a hose (an item with the `siphon` tool action, the rubber hose).
- **Crashes**: impacts above 4 m/s damage the body, and the engine once the body is weak; a crash above 14 m/s hurts the driver.
- **The infected**: running one down kills it from about 25 km/h; infected attacking someone in a vehicle tear at its body instead until it gives way; a running engine is noise heard up to 22–30 m.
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
| seat | Car Seat, Fold-Flat Rear Seats | a wrench | body +5; fold-flat seats add a quarter to the cargo weight (four-door vehicles) |
| door, lid, hood | Front and Rear Car Door, Rear Van Doors, Trunk Lid, Car Hood | a wrench | body +12 to +20 |
| window, windshield | Front and Rear Door Glass, Windshield, Rear Window | a screwdriver | body +3 to +10; door glass replaces a smashed side window (the doors lock again) |
| glovebox | Glove Compartment | a screwdriver | the glovebox holds half as much again |
| lightbar | Light Bar | a screwdriver | needs a roof; switched on it flashes red and blue and lures the infected from 55 m, taking 10 points of battery a game hour |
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

## Presentation (Presentation/World/VehicleView.cs, Rendering/MeshFactory.Vehicles.cs)
- **Models**: sedan and pickup bodies reuse the wreck's lofted shell in good paint with light rust; the door openings are dark and the doors are separate hinged panels carrying their windows; seats, dashboard and steering wheel inside. The quad bike is built from parts (frame, fenders, tank, seat, racks, handlebars, lights). Wheels are separate meshes that turn and steer.
- **Physics**: a rigidbody on four `WheelCollider`s (Unity's built-in Vehicles module, now enabled in the manifest), lowered centre of mass, speed-sensitive steering, front-wheel or four-wheel drive, brakes and reverse, handbrake, downforce and a self-righting torque; a vehicle stuck on its side is set back on its wheels after a few seconds. Engine condition scales torque and tyre condition scales grip. Away from the survivor (over 90 m) a vehicle is kinematic and still.
- **Layer**: vehicles use a new `Vehicle` physics layer: solid for people, placement and interaction, but left out of the NavMesh bake and ignored by the camera. A parked vehicle carves the NavMesh with an obstacle so agents walk around it.
- **Driving**: E gets in (the driver's door swings open and the survivor sits at the wheel in a seated pose), W/S throttle and brake/reverse, A/D steer, Space handbrake, F engine on/off (hold F to hotwire), E gets out beside the driver's door (or the other side, or behind, wherever a person fits), R opens the vehicle window. A chase camera swings behind the vehicle when the mouse is left alone. A status line shows speed, fuel, the engine and how it starts, and condition.
- **Lights and engine**: two headlights (one on the quad bike) and red tail lights come on with the engine at dusk, at night and in rain or storms; L switches them between automatic, always on and off. Engine, tyres, wind, skids, springs and the siren of a light bar are heard through `CarVoices`, fed by `IVehicleSound` (docs/AUDIO.md). Bodies and paint are mapped in the vehicle's own space, so nothing of the ground shows on them.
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

## Fuel: pumps and jerrycans (Domain/Vehicles/Fuel.cs, Services/FuelService.cs)
- **Gas station pumps** (`fuel_pump` nodes) hold a station tank: the first time a pump is used it gets 160–700 L from the seed (basin stations are dry one time in five; a pump siphoned in an older save keeps what was left). The amount is saved (`NodeDto.FuelLitres`). E at a pump opens the **pump window**: the litres left, every vehicle whose filler is within the hose's 5.5 m and every jerrycan in the backpack, each with its level and a Fill button (disabled with the reason as a tooltip), the transfer's progress and Stop. Closing the window or walking away stops the pump.
- **Jerrycans**: `jerrycan_empty` (1.6 kg) and `jerrycan` (20 L). A can holds any amount: the fill is the stack's durability in decilitres, so it survives saves, transfers and trunks; slots and tooltips show "fuel 12.4 / 20 L" and an amber bar.
- **Transfers** run over time (`FuelService`, 10 Hz): the pump's hand crank 1.2 L/s, pouring from a can 0.8 L/s (1.6 L/s through a funnel carried in the backpack: tool action `pour`, `FuelService.ThroughFunnel`), siphoning 0.4 L/s. Whole decilitres are taken from one end and given to the other, so fuel is conserved. A transfer stops by itself, with the reason, when the target is full, the source is empty, the pump runs dry or the survivor walks out of reach (2.6 m from the pump or the filler). While it runs the prompt shows the progress and E stops it; the survivor holds the nozzle or the can at the filler (`BodyAction.Pump` / `Pour`); the pump window plays the crank as it starts.

## Towing (Domain/Vehicles/Towing.cs)
- **Hitching**: from the vehicle window's parts page ("Hitch behind the vehicle in front (tow chain)"), a vehicle with its engine off is hitched behind the vehicle whose back is within 4.5 m of its front, with a tow chain from the backpack (tool action `tow`: a heavy chain, a chain with a hook, a large hook). The survivor crouches at its front; the chain is worn once and stays on the hitch. Refused, with the reason, without a chain, with nothing parked in front, with the engine running, from inside, or when either vehicle is already in a tow.
- **Pulling**: as the tower reports its driving, `TowRules.Follow` keeps the towed vehicle's front 3 m from the tower's back and swings it round its own back toward the pull, like a trailer; its odometer runs and its tank is untouched. The tower burns 1.6 times the fuel per kilometre and its engine gives nothing above 50 km/h.
- **The towed vehicle** cannot be got into, moved from the creative panel or joined to a third vehicle. In the scene its body is kinematic and put on the ground under its axles each physics step (pitched with the slope, wheels rolling), the NavMesh obstacle is off, and 40 links hang between the hitches, sagging when the chain is slack.
- **Unhitching** from either vehicle's end gives the chain back with its wear. The tow is saved on the towed vehicle (`TowedBy`, `TowChain`, `TowChainDurability`); the tower's side is rebuilt on load, and a tow whose tower is gone is let go with the chain in the towed vehicle's trunk.

## Creative panel → Vehicles
A searchable list of every vehicle type with its specification; spawn options for fuel (0/25/100 %), condition (25/60/100 %), locked, "give me its key" and paint. Spawning finds clear, level ground ahead with a physics box test (never inside buildings, on steep slopes, in water or on the survivor). The nearest creative vehicle can be refuelled and repaired, moved in front of you or deleted (its trunk spills on the ground).

## Tests
- Headless (`VehicleCompartmentTests`, 10): doors open, close, lock and unlock with the key, and locking shuts them; the trunk, bed, rack and glovebox with their limits and reasons; the hood and engine repairs; pumping over time with fuel conserved; jerrycan fill, partial pours, trunk round trips, siphoning and stopping when walking away; a funnel doubling a can's pour, and no funnel for a pump's hose; a sealed can overflowing into a jerrycan; the new state through a save, and an older save gaining a glovebox; parked cars along the region's roads (deterministic) and in the basin's chunks; the wreck's deliberate salvage.
- Headless (`VehicleTests`, 7): seeded placement and how each vehicle is reached; locked cars, keys and smashed windows; hotwiring needs, chance, consumption, consequences and determinism; fuel burn, stalling and refuelling; crashes, the infected and repairs; save and load with the trunk, keys and the driver; creative spawn, reset and delete.
- Headless (`VehiclePartTests`, 7): wheels need a jack and a wrench and fill the tyres; brakes, suspension, muffler and tank change their figures and a smaller tank waits for the fuel to drop; panels, glass, seats, cargo tubs and the glovebox, with the vehicles each suits; the foot pump's gain, cap and refusals; the light bar's lure and drain until the battery is flat; the charger from a powered network, stopping when full and waiting without power; the fitted parts, the light bar and the charger through a save.
- Headless (`TowingTests`, 2): hitching and its refusals, pulling round a corner on a taut chain, fuel and the odometer, saving, unhitching with the chain's wear, a worn hook snapping, no third vehicle, a missing tower in a save.
- In the build (tour `TowScene`, `64b`, `64c`): on the road west of the gas station a sedan with an empty tank is hitched behind a pickup with a heavy chain, pulled more than 30 m along the road on the chain, and unhitched from the pickup's back.
- In the build (tour `VehicleFittingScene`, `20o`): a battered sedan by a fuelled generator gets its tyres pumped, three wheels, a front door, door glass, a windshield, vented brakes, a quiet muffler, a light bar and a hood ornament; its battery charges from the generator and the light bar flashes.
- In the build (tour `VehicleScene`): the sedan is locked; its key is found in the apartments; get in seated; start; drive more than 100 m along the road to the gas station (fuel and odometer change, upright); get out on safe ground; lock it; save, reload and find it where it was parked with the same fuel, locked, key in the backpack; get into the pickup, fail to start it, hotwire it, start it, run down an infected; ride the quad bike; spawn a pickup from the creative panel.

## Not done yet
Passengers and colonists driving, motorcycles, bicycles, trucks, buses and tractors, tyre sounds, damage visuals, towing with a rigid bar or a tow truck, per-door locks (all doors lock together), opening the hood from inside. (Routes by road to the waypoint are in MAP_SYSTEM.md.)
