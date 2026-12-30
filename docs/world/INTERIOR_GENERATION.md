# Interior generation

## Kessel Coast verification

The game records the package in `GameSettings.BasinContent`. New Kessel Coast games use `basin3.3/plan6/catalogue3/kessel-coast3` and the plan suffix `|6c`. Earlier coast3 games keep `|5c`. Coast1 and coast2 keep `|3c` and `|4c`. The world and parcel versions stay at 3. All four packages use the same save mapper, including when a previously unvisited chunk first loads.

`LayoutKey` derives the underlying layout from the plan 5 address. The actual plan ID names the fixture, fitting and window keys. A half-bay tie in an office tower could put a corridor 3.6 m farther back on .NET than on Mono. For new offices the calculation starts from integer millimeters and rounds the half bay toward the front, matching the original macOS choice. The old plan branch retains its original arithmetic.

`BuildingPlans.CompleteRooms` runs after the original decor list is complete, so adding a seat cannot renumber an earlier item. The room fitter reserves existing bodies, approaches and door swings. A pair is accepted or rolled back together. The extra groups allow at least 1.18 m beside existing furniture and 1.48 m from the reserved door box. The lift landing pass uses only the window end of a hall with at least 4.1 m beyond the lift. The largest clear area alongside the stairs stays available for circulation.

Regenerate the survey with `dotnet run -c Release --project tools/dotnet/ArtPreview -- furnished <output-directory> 20261107`. Substitute `hillside` for the preceding plan. The per-building counts, address check and persistence round trip are in `CoastTests`. The [survey](COVERAGE.md) reports generation separately from the macOS physics sweep.

### Address-based finishes

`PlanBuilder.InteriorFor` reads the existing facade style, floor, office unit letter and building program. These visual choices live in the presentation mesh, including the floor border and the segmented wall finish. They add no fixture, furniture or decor entries. The saved plan IDs, production layout generator, mapper, colliders and navigation bake stay unchanged. `HouseShapeTests.CivicUseAndOfficeAddressChooseTheVisibleFinish` rebuilds the two tower addresses and two public buildings from the walk and checks the resulting families.

### Replaying the walk

Add `-afterfall-tour-scene room_walk -afterfall-tour-world coast -afterfall-tour-seed 20261107 -afterfall-tour-fixed-scale` to a windowed macOS tour at 1600 × 900. Repeat with seed 20261108. The second walk starts in a different part of Northbridge. Each sample records 48 frames of walking at 30 Hz, first at 11 a.m., then at 9:30 p.m. with normal supply and again after cutting the power. The route places the player inside the room before walking. The separate `room_routes` scene checks access from outside.

In the report, `Route` identifies the parcel and room. `Track` gives the start, finish and eye relative to the center of the room in meters. To compare a different layout, pass the row's nine comma-separated values as the argument to `-afterfall-tour-track-house`, substituting each room name in turn. Use a route that clears the furniture in both versions. Compare the seed, room name, nine offsets, walked distance and ground contact. The two measured frame intervals precede the fixed-step recording.

### Existing plans

On a large enough ground floor the entry turns around an enclosed WC beside the stair. The hall and entrance remain connected across an open seam. A short kitchen return requires a clear refrigerator approach as well as space for the hob and sink. If the fitted group fails, the planner rolls it back and tries a straight galley. A sitting room can place an armchair facing the coffee table where the circulation route allows it. Window blinds in the downstairs WC extend to the sill. The decoration and facade builder share the production plan geometry with the streamed shell.


The offline survey expands each building, validates its plan and inspects rooms with a functional programme. The simulator test positions the player at the transformed use point of each volume, supplies water and soiled clothing where needed and invokes the actual fitting command. It also seeds the fixed fixtures through CityInteriors, checks their keys and definitions, opens and closes doors, checks container access, sets respawn points and verifies that stoves provide the cooking station. These checks supply the correct keys after attempting locked doors without them. Each fixture is released after testing. These operations test the simulation directly. The collider tour isolates each plan below the scene, creates its production colliders on the main thread and casts at each individual target from the standing point. A direct hit on an individual collider does not prove an unobstructed camera ray or navigation route from the street.

The room tour builds one plan at a time in a local 3D physics scene. It uses the same slab openings, walls, railings, inclined stair colliders, furniture and fixture colliders as the game. The test starts 0.7 m outside each entrance, with the leaves rotated open. Each step requires a walkable ground hit and a clear capsule sweep with the standing character dimensions. The capsule is raised 0.105 m above each ground hit for the rounded foot on ramps. The search checks a 0.36 m grid and retries incomplete buildings at 0.22 and 0.095 m. A room counts only once the centre is at least one character radius inside the room rectangle, within 2 cm of the correct floor. Each row of the TSV identifies a reached point and path length in grid steps. The test records reachability with the doors open. It does not test finding a key, traversing a street or steering with a keyboard.

Stair ramps now end flush with their upper slabs. The previous collider overshot the landing by about 8 cm vertically. The fourteen blocked kitchens in five mid-rise buildings retain their dining tables. A turning space beyond the open leaf moves the table away from the entrance without changing the order of fitted objects.

The original coast uses the `|3c` plan suffix and integer metre cell coordinates in keys. Full precision is retained for placement. A five-bay semi had different party walls under Mono and .NET because the midpoint fell on a rounding tie. The new plans use integer millimetres to select the split and round unit boundaries to a millimetre. The other plan IDs keep their original generation rules. CoastTests compares a checksum of the sorted plan IDs and both counts for each individual building in addition to the world totals.

## Furniture actions in links1

All 26 kinds with a volume in `PlanDecor.TryVolume` map to an action in `GameSession.ActionFor`. The existing plan colliders carry an interaction component when a floor materialises. Its key uses the plan ID, the ordinal in the complete decor list and the kind. A future change to that order or geometry must version the plan. There is no global inventory per placement. Opening a fitted surface or cabinet creates a store with its own owner and inventory IDs. The normal mapper preserves those IDs across save and reload. Withdrawal checks range and vertical separation. The presentation checks line of sight on opening. Fixture keys for beds, cookers, doors and searchable furniture are unchanged.

| Furniture | Effect |
|---|---|
| Desks, prep counters, kitchen units, tables, carts, mailboxes, displays, racks, pallets, TV cabinets, sideboards, nightstands | Three, eight or sixteen slots depending on the piece. These start empty and remain at their original address. |
| Workbench | Opens crafting and supplies the workbench station for up to a minute within reach. |
| Beds, seats, reading areas, pews, altars and plants | Restore stamina. Registered beds also retain their respawn action. Platform and shelter seats use triggers. |
| Toilet, basin, bath, shower, washer | Relieve the bladder, restore hygiene or clean worn items. A powered pump within 30 m supplies water, otherwise washing exchanges a filled bottle for an empty one. A searchable basin retains E for storage and adds R for hand washing. |
| Player-placed equipment | Existing fire, lighting, refrigeration, machine, planting, repair and packing commands still apply. Fitness, diagnostic, entertainment and small powered appliances have contextual actions. Power for small comfort items uses the existing settlement-wide availability check. |

Hygiene and bladder accrue in new links1 games. Worn items accumulate dirt and dry at hourly boundaries. These are status cues, with no new damage or disease penalty. Set dressing without a use volume remains visual. A screen cabinet stores items and has no simulated broadcasts. Built-in storage does not grant a portable copy of the furniture. Only pieces supported by the slide, pack or demolition systems can move. The new actions reuse the existing reach and search poses.

## Standalone cottage bathrooms, December 17

A new revision-three game reserves the west side of each 8 × 6 m cottage for a private bathroom. The divider, high privacy window, threshold and lounge share the shell's frame. A 1.6 m hinged interior door opens out towards the lounge. The settee clears the leaf. The cubicle has a low tray, fixed screen and shower head. The toilet and shower screen have solid colliders. The mirrored washbasin is a searchable bathroom container. The toilet and shower are furnishings without hygiene or running-water actions.

The key prefix `bath:<east>_<north>` uses the home centre. The door and basin are appended after placement with independent, stable suffixes and no extra calls on the parcel random stream. The full secondary audit checked dimensions, ownership, identifiers, yaw and local coordinates for 20,528 cottages and 41,056 new fixtures, with no duplicate cottage keys. The second pass compared each original inventory body's footprint and approach with the sink, shower tray, toilet and settee. It reserved the swing and a 1.65 × 0.8 m threshold. No body intersected either reservation and no equipment blocked the measured use areas. All 59,034 non-city buildings passed their applicable checks. The 1,378 authored plans went through the plan validator. The other 57,656 shells went through the independent inventory checks. The survey does not simulate a walk through each house.

[Millbrook player captures](../media/reconstruction/dec17-cottage.jpg) show the bedroom, kitchen, open doorway and washbasin. A separate approach put the survivor 13 cm from the intended standing point by the basin. The game displayed `[E] Search Bathroom Sink`. The tour supplied one test bandage, transferred it with the game session, serialized the world and restored the same storage entity, new bandage count and open door. The tour used scripted movement from outside the house, direct session commands for the latch and transfer, and no combat. It checked access from the living room to the kitchen and bedroom on the navigation mesh.

## Revision 3 room fitting

Every new city plan is generated from its saved address. A terrace or semi has an independent stair core and a stable household profile for each home. A flat has a living kitchen, a separate wet room and, where its bay has enough space, a separate bedroom. The smaller unit combines living and sleeping in a studio. Hotel rooms have their own bathroom. Partitions, door openings, door structures, locks and storage keys are in the same plan. Corridor doors swing inward on both sides, since the open leaf retains its collider.

The fitter reserves the 0.85 m threshold on each side of a doorway, the oriented footprint of each solid item, and a 0.76 m square in front of a usable item. Two people may use the same space at different times. A cabinet cannot occupy that space. These rectangles check stationary clearance. They do not establish the full sweep of a leaf, reachability from all other points, or a continuous Unity path. A small bathroom has a shower tray with a screen, a basin and a toilet along one wall. In the larger rooms, the fitter tries a bath first. House kitchens have a service wall and, where space permits, a freestanding dining table and a separate worktop.

Public suites keep their scheduled counters, displays and keys. The fitter accounts for these pieces before adding equipment such as ward storage, kitchen fixtures, classroom shelving or station benches. A second pass tries two banks of room-specific furniture while keeping a path down the middle. The district atlas contains 126 shared reading tables, 48 wheeled clinical carts, 46 workbenches and eight additional retail displays. These pieces have visual geometry and collision. The interactive inventory remains in the original desks, cabinets, shelving and other seeded containers. Standalone shops, cafés, offices, warehouses, lobbies and naves use the same reservation system. The single-storey cottage, shop and clinic shells in villages and small infill sites retain the earlier rendering path. Their new fittings are added to the chunk seed list in deterministic order. New games use the same equipment list in Greater Millbrook. Existing cupboards and appliances move along the service wall to fit the sink and cooker. Original items retain their source index, definition and loot table. The service station keeps its toolbox on the right and puts the sales counter on the left. Extra items use a separate key beginning with `r:c3:`, anchored to the first original item in the same building.

An early compatibility check compared r:c50 in revision 2 with r:c50 in revision 3. The road refit changes the original parcel sequence before furniture placement, so those indices refer to different objects. The revised test obtains the unmodified Greater Millbrook list from GenerateBasinRegion for each respective contract. It verifies every original key, definition, loot table and POI. It also checks the earlier positions for revision 2, the absence of additional items there and the separate keys for additions in revision 3. Load continues to select the saved revision. A new layout never replaces an old save's parcel list.

RoomInspection reads back positions from the finished plan. The spatial test checks furniture intersections, boundaries, thresholds, standing room and required items by use. Public suites have the spatial checks and a nonempty check. Decorative details without a volume, stair halls, landings, concourses, corridors, standalone prop shells and pre-authored regional plans are outside the room-level furniture report. The broader BuildingPlanValidator also checks connectivity, stairs and openings. Neither report proves a physical tour of the entire basin.

```sh
dotnet build tools/dotnet/ArtPreview -c Release
a=tools/dotnet/ArtPreview/bin/Release/net10.0/ArtPreview.dll
dotnet "$a" furniture Logs/r3-delivery 20261107 3
dotnet "$a" furniture Logs/r3-all-rooms 20261107 3 full
dotnet "$a" furniture Logs/r3-other-final 20261107 3 other
dotnet "$a" furniture Logs/r3-region 20261107 3 region
dotnet "$a" diversity Logs/r3-delivery 20261107 3
python3 tools/geography/cartography/frequencies.py Logs/r3-delivery
dotnet "$a" survey Logs/r3-delivery 20261107 3
dotnet "$a" census Logs/r3-delivery 20261107 3
```

The default scope samples 494 sectors. Use `centres` to check just the eleven district owners or `full` to expand every city building in the world. The latter reports every 512 completed sectors and discards each plan after use. Each failing room appears in furniture-errors.tsv with address, floor, size and reason. Missing all fitted rooms in a city building counts as a failure. The command exits nonzero on a failed check.

The `other` scope runs BuildingPlanValidator on the authored regional plans. It also checks inventory seeds for every freestanding house, clinic, shop, garage, warehouse, barn and shack. It pools Greater Millbrook seeds before matching because a seed and its building may straddle a sector boundary. For each local envelope, the audit projects the item centres and orientations into the building frame. It checks missing inventory, envelope containment, pairs of solid items and blocked use areas, with 1 cm tolerance for round trips through the world coordinate system. The result separates houses, shops and clinics by the presence of a core set of fittings. Earlier kits remain a distinct count. These checks do not model the full Unity mesh, hand-placed partitions, decorative objects, windows or door swings. See other-buildings.tsv and other-issues.tsv.

The offline floor atlas shows interactive footprints in addition to static decor and reports the household profile on hover.

### Small buildings and regional checks

The first pass found 5,495 conflicts in small clinics. In local coordinates the original desk extended to x = 2.75 m, overlapping the supply crate use area starting at 2.56 m. Its new centre at 1.69 m puts the edge at 2.39 m. The equipment identifiers, rotation and inventory order stay unchanged. A test checks a 10 cm margin at actual Harrowgate clinics.

The `region` mode limits the same audit to Greater Millbrook. It covered the 16 sectors affected by the final inventory additions. All 208 buildings passed, including the 73 houses, 30 shops and six clinics which lacked the full kit. It found three authored plans, four barns, 27 garages, 30 shacks and 35 warehouses in the same area. These numbers are included in the regional and small-building population, so do not add them twice.

The complete second `other` run, after the desk adjustment, checked 59,034 buildings with zero issues. It still classified the original 109 as earlier kits. The last `region` run above replaces those results for the 16 affected sectors. The two checks cover 1,378 regional plans and 57,656 standalone buildings. No changes to the city plan generator followed the [full city furniture audit](DIVERSITY.md).

| Standalone type | Count | Inventory checked |
|---|---:|---|
| House | 20,528 | Cupboard, refrigerator, kitchen sink, stove, wardrobe, bathroom basin and door |
| Shop | 30,661 | Shelving, counter and storage crate |
| Clinic | 5,501 | Medical storage, sink and desk |
| Garage | 357 | Inventory presence and placement |
| Warehouse | 558 | Inventory presence and placement |
| Barn | 15 | Inventory presence and placement |
| Shack | 36 | Inventory presence and placement |

The second pass checks the emitted bathroom door and basin separately from the kitchen inventory. The simple shells continue to use their own partitions and fixtures. The specialised public suites have no exhaustive activity checklist. A single room visit cannot establish usability of every furnishing.

## Previous interior work

City interiors use the existing placed plan, including floor-relative room bounds, wall openings, fixtures and stable inventory keys. A close floor builds in slices and instantiates only the fittings needed nearby. The living-room reference now uses separately shaped sofa cushions, and the kitchen counters have visible cabinet details. Transparent panes show the building across the street while retaining the window collision.

An 8 × 6 m legacy cottage now has an open living and entrance area in front, a kitchen behind the west partition, and a bedroom behind the east partition. Doorway spans exceed 1.6 m. Render geometry and collision come from the same measured divider spans. A bed fits beside the existing wardrobe position. Kitchen cupboards, refrigerator, wardrobe or toolbox retain their original inventory identities.

The cottage bed is static furniture. The city's multi-storey houses use their original stairs, fixture-backed storage and doors. The domain room-graph counts in the survey cover BuildingPlan structures, so they exclude these simpler cottage partitions. [House before](../media/reconstruction/home-before.jpg) · [House after](../media/reconstruction/home-after.jpg) · [Gameplay and persistence](../INTERIORS.md)

The basin player tour found complete NavMesh paths from the Millbrook cottage living room to both the kitchen and bedroom. [Cottage gameplay capture](../media/reconstruction/cottage.jpg) · [City frontage](../media/reconstruction/frontage.jpg)

At 5–7 Lantern Avenue, the packaged player walked between the street entrances, opened both doors independently, and found a complete NavMesh route up each dwelling's own staircase. The garden paths use separate slabs from the two front steps. [Cedar Rise gameplay capture](../media/reconstruction/cedar-rise.jpg)

## Street access and furnishing inspection

PlanDecor.TryVolume owns the local dimensions of twenty solid decoration types formerly declared in PlanBuilder. The Unity collider and the offline floor viewer use these values. A ring in the viewer marks a candidate standing point 50 cm ahead of the front edge. Rings do not certify clearance. Orange points are keyed structures. A decorative oven or a medical bed does not implement additional gameplay beyond the linked definition. Public programmes use the existing storage, rest and door rules. The household simulation, occupied area solver for all fixtures and appliance interactions remain partial.

## Moving loose storage

Containers from suite schedules can expose **Slide left** and **Slide right** in the inventory window. Empty and unlock a supply crate, chest of drawers or locker first. Stand in the same room within 2.5 m. Each move translates 0.65 m along the face, preserves yaw, verifies the room corners and a 0.8 m approach strip, and checks nearby doors and fixtures. The Unity caller checks the swept box before moving the view and marking the local navigation region dirty.

SlideStorage preserves the inventory owner and entity key. It updates StructureGrid and the mutable position. The immutable floor plan retains the original position. A touched floor stays seeded after deactivation. Basin_BaggageRoom_PreservesMovedDamagedStorageAndDoorAcrossReentry tests a blocked move, an accepted move, a 17-point health change, an opened door, eviction, save and reload. This test supplies the collision query and injects damage. Other placed furniture, loose dressing and built-in retail shelves keep their existing interaction rules.
