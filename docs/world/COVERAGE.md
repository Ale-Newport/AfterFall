# Kessel Basin coverage, seed 20261107

## Kessel Coast, furnished coast3

New games keep world version 3 and parcel revision 3. The package is `basin3.3/plan6/catalogue3/kessel-coast3`. Existing games continue to select their original plans. The parcel map and transit network stay in place.

| Production survey | 20261107, plan 5 control | 20261107, plan 6 | 20261108, plan 6 |
|---|---:|---:|---:|
| Buildings | 5,162 | 5,162 | 5,162 |
| Floors | 12,190 | 12,190 | 12,190 |
| Rooms | 98,824 | 98,824 | 99,078 |
| Keyed fixtures | 269,095 | 269,095 | 269,879 |
| Interactive fittings | 131,317 | 150,304 | 150,368 |
| Decorative placements | 84,173 | 84,173 | 84,166 |
| Plan and room inspection issues | 0 | 0 | 0 |

The control includes the lobby work completed after the original coast3 survey below. The new pass added 18,987 usable pieces across 2,676 buildings in seed 20261107. None lost a fitting. Surface details batched with the furniture are outside the placement counts.

The macOS player tested the first seed with the production colliders. Individual casts from the use points hit 150,304 of 150,304 fittings. With doors open a standing capsule swept 8,316 entrances and reached 98,824 of 98,824 distinct rooms. These checks cover geometric clearance. They do not prove that every live agent can unlock a door, avoid moving obstacles or choose the same route. The second seed received plan validation and the sample walks only.

### Interior wall survey, December 31

The comparison uses the same version 3 generator, furnished plan 6, room uses and household keys. These are counts of selected wall rectangles, including the framed prints. One rectangle may hold a row of books, a towel rail or a whole sign. It adds no new searchable container.

| Selection | 20261107 | 20261108 |
|---|---:|---:|
| Buildings | 5,162 | 5,162 |
| Floors | 12,190 | 12,190 |
| Rooms | 98,824 | 99,078 |
| Rooms with a display before | 70,287 | 70,533 |
| Rooms with a display now | 92,477 | 92,760 |
| Wall rectangles before | 106,086 | 106,135 |
| Wall rectangles now | 154,328 | 154,579 |
| Of which floor guides | 3,388 | 3,260 |
| Of which towel shelves | 21,666 | 21,682 |
| Of which crockery rails | 21,206 | 21,413 |
| Plan, room and reservation issues | 0 | 0 |

For this count a local .NET harness ran the production generator and plan validators. It used the wall selection code from `c15b5755` and the new revision, replacing the draw calls with counters and the scalar Unity math calls with their .NET equivalents. It checked the chosen spans against openings, furniture reservations, other wall selections and the ceiling. Totals exclude cabinets and the household's pre-existing pictures. Empty stretches are expected where doors, windows, stairs, tall furniture or small rooms leave no useful space.

The survey measures plan fit. Unity tests separately inspect mesh dimensions, orientation and repeatability. The Mac player walked a sample of 14 rooms under three lighting conditions. See [the comparison](../performance/BENCHMARKS.md#december-31-2026--furnished-interiors).

## Kessel Coast, original coast3

**Kessel Coast (10 km)** originally started on version 3, parcel revision 3, package `basin3.3/plan5/catalogue3/kessel-coast3`. The map remains 10,240 m square. The save mapper selects the recorded coast1, coast2 or coast3 packet, transit paths and plan keys, even in unvisited sectors. Those addresses end in `|5c`. See [reproduction and attribution](../../tools/geography/README.md#northbridge-on-the-hills).

| Survey | Seed 20261107 |
|---|---|
| Placements | 5,162 buildings, 12,190 floors and 220 parked vehicles |
| Northbridge | 1,755 sites including 810 semis, 329 terraces, 503 mid-rise blocks, 70 sheds and 43 towers. Heights reach 20 floors at three sites |
| Streets | 14,054 road segments covering 342.64 km and 14.06 km of rail. Each graph is connected. There are 5,191 approaches to buildings or stations |
| Public space | Two small parks, 487 trees, 663 lamps, 209 benches, 147 planters, 68 telephone boxes, 60 signs, 62 bins, eight central signal heads, 2,713 more at 984 other crossings, lights for people on foot at 837 of them and ten covered stalls with keyed exterior counters |
| People and transport | 18 ward survivors, ten market residents, 38 pavement walkers, four central crossing survivors, 1,468 recruitable local crossing pedestrians and 18 bus porters. 844 initial commuters, 27 stops, 23 moving services and 330 directed bookings |
| Interiors | 98,824 rooms, 268,999 keyed fixtures, 130,539 solid fittings and 83,358 decorative placements |
| Domestic plans | 7,341 front rooms paired with main bedrooms. 7,057 kitchen-diners and 284 separate kitchens and dining rooms. 1,169 additional downstairs toilets, 3,345 utility rooms and 1,095 dressing rooms |

A separate count of the exported floor plans found a toilet and basin inside each of the 1,169 downstairs WCs. All 17,098 full bathrooms had both fixtures and a shower or bathtub. The preparation surface was perpendicular to the stove in 2,049 kitchens or kitchen-diners. In 1,035 studies, an armchair and side table form a reading area.

Northbridge has eight clockwise driving circuits on wide streets. The [lane compiler](../../tools/geography/coast/streets.py) sweeps 4.60 × 1.86 m footprints against the actual road union, buildings and parallel parking. Its 38 pavement paths avoid road surfaces and fixed street furniture. A path may cross a driveway, but both waiting positions clear the approach. The check covers geometry for this seed. Threats, conversation and local avoidance can interrupt a walk in play.

The parking generator tries the opposite kerb when a moving lane occupies a bay. For this seed, 21 of 241 former placements had no safe alternative. The original random draw precedes the clearance check, keeping subsequent parked vehicle keys and contents stable. Vehicles already present in saved games retain their positions and can cause queues. A commuter becomes a [persistent, drivable vehicle](../VEHICLE_SYSTEM.md#northbridge-traffic) when the player takes the wheel. The timetable skips that vehicle on reload.

The four central circuits meet at (1360, 6970). All four approaches have stop lines. In each 48-second cycle opposite approaches get 12 seconds of green and three of amber. All approaches show red for two seconds between directions and four seconds before the pedestrian phase. Daytime walkers can set off in seconds 36–38 if their crossing is clear. Nine seconds remain to finish crossing. Queued cars leave space for the car ahead and yield to people still on the road. The same clock controls the other junctions with a position-dependent offset.

The [traffic compiler](../../tools/geography/coast/junctions.py) counts every public road graph vertex with three or more neighbours. There are 1,763, including 144 in the Northbridge survey window (X below 2410 and Z between 5900 and 8100). Short forks within 18 m share a controller. The original central junction retains four crossings. The 1,468 other groups each have a marked crossing and two verified waiting positions. Traffic lights stand at the 984 where a street with pavements comes in, for every incoming road of five metres and more, and people on foot have lights where they cross such a street. At the other 484, in the country and where only lanes meet, drivers stop and take turns. Private approaches, bends, railway tracks and quays do not contribute to the junction count. Very short dead ends can share the through street's approaches.

There are 796 return routes in addition to the 48 cars on the original eight circuits. Cars wait before entering shared sections of narrow streets. The coverage test requires a passing route within 4.6 m of every public junction and a controlled approach in each group. This does not imply a car travelling along every possible turn. The compact survey uses the same public geometry across seeds. Parking and the independent ground checks refer to seed 20261107.

Local traffic and pedestrians advance in a window around the player. Vehicle route clocks and the pedestrian's crossing progress persist through unloading and saving. All 1,510 walkers can be recruited. The 1,468 local crossing routes use a stable survivor key derived from the junction coordinates. Names, trades and requests come from the normal survivor generator. On acceptance the game takes the agreed supplies, assigns the bed, retires the crossing route and creates a persistent colony member. The 38 pavement survivors and four central walkers already have colony identities. The [coverage tests](../../Assets/Tests/EditMode/CoastTests.cs) invite every walker independently. The [player tour](../TESTING.md#kessel-coast-and-native-player) samples one target at each of the 18 bus stops and tests an invitation at the final stop. A timetable export uses separate simulation windows, so the atlas does not predict delays caused by a live player.

Market checks use the existing coast3 packet. Northbridge Common and West Common each have four stalls. The central junction has two. The ten shelter envelopes and 4.8 m aisles were checked against roads, buildings and approaches. The simulation test covers daytime movement, stopping for conversation, return at night, old visited tiles and inventory persistence. The native tour checks the four central square agents. The atlas shows starting positions and intended aisles.

The independent geometry check compares rotated footprints to each other, road surfaces and approaches. It also checks the base of street props and initial survivor positions against those three layers. It reported zero issues. The production floor-plan validator and furnishing checks reported zero issues at seeds 20261107, 1123 and 77777 with 98,824, 99,156 and 99,078 rooms respectively. Only the first seed received a complete physical sweep.

The native player found a standing-capsule route with open doors to all 98,824 targets and swept 8,316 entrance openings. Its separate collider pass hit 130,539 fittings from use points. Live play checked the Gullhaven front door and downtown arrival. These isolated PhysX checks do not cover live AI navigation through every floor, closed doors, later player construction or moving obstacles. Street benches use the seat interaction and stall counters use persistent storage. The canopies, garlands, exterior ironwork and wall finishes are visual details.

## Kessel Coast, coast2

Saved coast2 games use world version 3, parcel revision 3 and package `basin3.3/plan4/catalogue3/kessel-coast2`. Existing coast1 saves still select their original geography, schedules and `|3c` plan keys, including in unvisited chunks. Only coast2 resolves the new `|4c` addresses. The 64 km basin remains separately selectable. [Data and reproduction](../../tools/geography/README.md#northbridge-and-household-plans) describe the offline pipeline.

| Survey | Result |
|---|---|
| Generated placements | 4,632 buildings, 11,353 floors, 171 parked vehicles |
| Northbridge | 1,225 additional buildings across the central ward and seven named districts, including 47 towers of 9 to 24 storeys, 544 mid-rise blocks, 560 residential blocks and 74 sheds |
| Network | 14,113 road segments, 352.05 km in one component, 14.06 km of connected rail and 4,661 frontage or station paths |
| Transport | 18 bus, five rail, two ferry and two air stops, 23 moving services and 330 directed station pairs on the same mode |
| Generated interiors | 91,505 rooms, 253,189 fixtures including doors, stoves, beds and storage, 117,443 solid fittings and 77,260 decorative elements |
| Semi-detached and terraced homes | 6,622 domestic units, each with a front room, a main bedroom and a bathroom. 6,366 kitchen-diners and 256 kitchens with separate dining rooms. 2,756 utility rooms and 643 walk-through dressing rooms |

The new city occupies the north-west of the existing 10,240 m square. Freight End connects to Harrowgate by bus. Local buses link Northbridge to Freight End and Crown Hill. The central hospital, civic buildings, schools and shops use the same production plan and inventory system as other settlements. The street trees and facade trim are render geometry. A station pair can have a timetable without a dedicated vehicle running directly between it and every other stop.

The rotated footprint and street screen found no overlaps, traffic-surface intrusions or obstructed access lines. Floor-plan validators returned zero issues on seeds 20261107, 1123 and 77777 (91,505, 91,838 and 91,992 rooms respectively). Repeating the reference seed produced a byte-identical survey. [Physical checks and limits](../performance/BENCHMARKS.md#northbridge-and-vine-avenue) are separate from these counts.

## Kessel Coast, coast1

The first compact version-three package remains available to existing saves. [Reproduction and attribution](../../tools/geography/README.md#kessel-coast-world-version-3) cover the offline snapshot, compiled database and map. All figures in this section use seed 20261107.

| Survey | Result |
|---|---|
| Geometry | 20 × 20 sectors, 512 m each, 104.8576 km² including sea |
| OSM input | 6,864 candidate footprints and 2,194 clipped ways or way parts after class filtering |
| Generated buildings | 1,853 semis, 1,195 terraces, 196 mid-rise blocks, 148 sheds and 15 churches |
| Road graph | 12,760 edges, 12,414 vertices, 304.06 km, one connected component including unpaved tracks |
| Rail graph | 402 edges, 399 vertices, 14.06 km, one component |
| Access | 3,407 front paths, 24 dispatch paths and two pier connectors |
| Floor expansion | 7,037 floors and 49,137 rooms. No BuildingPlanValidator or RoomInspection issues |
| Interactive decor | 76,918 volumes across 26 kinds. The separate 42,828 surface and wall details have no volume |
| Fixed objects | 130,861 keyed fixtures including 42,139 doors, 10,394 beds, 7,843 stoves and 70,485 storage fixtures |
| Transport | 141 parked vehicles, 15 bus stops, five rail stations, two ferry stops and two air stops |
| Moving fleet | 14 buses, four reversible railcars, one ferry and one helicopter, with all 24 stops served |
| PhysX room search | 5,997 entrance sweeps and 49,137 distinct rooms reached from outside across all 3,407 buildings |

The independent Python screen rotates actual footprints, buffers road, rail and airport centrelines by each half-width and checks the access paths against all footprints. It found no overlapping buildings, intersections with traffic surfaces or obstructed or missing approach lines. A 1 cm tolerance covers the float conversion. The pier connectors terminate at the deck. Other paths meet the road network.

The nearest named settlement to each building gives 701 for Gullhaven, 556 for Greater Millbrook, 517 for Kesselmouth, 395 for Saltcombe, 346 for Harrowgate, 337 for Ashford, 154 for Stonebridge and 401 shared across the other eight localities. These are proximity counts, including rural buildings. Physical travel is reported [separately](../performance/BENCHMARKS.md).

The simulator warmed all 24 stops, verified access to their crates and accepted 234 directed journeys between distinct stops on the same service. Each of the four modes has a save and full-locker test. The native tour boarded one route per mode. Its [physical furniture test](INTERIOR_GENERATION.md#kessel-coast-verification) checks the collider on every volume separately. The corresponding simulation test runs each action and checks doors, storage, beds and stoves. The [capsule search](INTERIOR_GENERATION.md#kessel-coast-verification) began just outside the entrance of each furnished building and used open doors. It excluded surrounding terrain, road approaches and live actors. No keyboard tour entered every room from the street.

The 20 moving lines form the local service network. Each has a stable vehicle key. Its position, direction and terminal layover follow the saved simulation clock, independently of which sectors are loaded. They appear on the map when nearby or when a serving stop is known. The 234 passenger and freight combinations form a separate booking network. Boarding and shipping still use the dispatch desk, including trips that cross multiple local lines.

## Original 65,536 m basin

World version 3, parcel revision 3, spans 65,536 m on each side, or 4,294.97 km² across 16,384 chunks. Each coarse land class below uses the strongest biome weight at a chunk centre, with priority for water and the legacy region. Weights below 0.35 count as open land. Area estimates have 512 m spatial resolution.

| Dominant class | Centre samples | Approx. km² |
|---|---:|---:|
| Badlands | 303 | 79.4 |
| Beach | 20 | 5.2 |
| Farms | 1897 | 497.3 |
| Forest | 1147 | 300.7 |
| Greater Millbrook | 16 | 4.2 |
| Lake district | 706 | 185.1 |
| Marsh | 105 | 27.5 |
| Moor | 1876 | 491.8 |
| Mountains | 2391 | 626.8 |
| Open land | 1166 | 305.7 |
| Snow | 266 | 69.7 |
| Urban influence | 4697 | 1231.3 |
| Water | 1794 | 470.3 |

The fixed road graph has 23491 nodes and 23568 edges before local street streaming. Routes below start at the player spawn. Off-road distance includes endpoint connectors. A routed path still needs road-surface and bridge collision testing in the player.

| POI type | Count |
|---|---:|
| badlands | 1 |
| camp | 1 |
| city | 1 |
| district | 20 |
| farm | 3 |
| forest | 1 |
| fuel | 1 |
| hamlet | 2 |
| industrial | 1 |
| lake | 1 |
| lakes | 1 |
| lodge | 1 |
| marsh | 1 |
| moor | 1 |
| mountains | 1 |
| outpost | 1 |
| quarry | 1 |
| research | 1 |
| residential | 1 |
| substation | 1 |
| town | 3 |
| village | 8 |
| workshop | 1 |

| Settlement | Route km | Off-road km | Direct fallback |
|---|---:|---:|---|
| Ashford | 0.96 | 0.07 | False |
| Pinecrest | 1.66 | 0.08 | False |
| Harrowgate | 16.91 | 0.05 | False |
| Oxley | 28.09 | 0.05 | False |
| Stonebridge | 31.05 | 0.05 | False |
| Ashby Cross | 46.32 | 0.05 | False |
| Cragholm | 22.99 | 0.05 | False |
| Redrock | 13.24 | 0.05 | False |
| High Tor | 82.39 | 0.05 | False |
| Kingsmoor | 71.64 | 0.05 | False |
| Dunmere | 82.26 | 0.05 | False |
| Gullhaven | 82.71 | 0.05 | False |
| Saltcombe | 60.78 | 0.05 | False |
| Fenwick | 60.13 | 0.05 | False |
| Kesselmouth | 55.55 | 0.05 | False |

## Detailed POI chunks

Each distinct POI-centre chunk is generated once. Props include infrastructure and scenery. Every city block contributes to the structural counts. To bound validation cost, the first block of each archetype per chunk and every authored plan in the chunk receive room-graph and fixture checks.

| Chunk | POIs | Props | City buildings | Authored plans | Seeded containers |
|---|---|---:|---:|---:|---:|
| 0, 0 | Survivor's Clearing, Millbrook, Route 9 Gas Station, Hartley's Workshop, Ridge Substation, Old Quarry, Dawson Farm | 61 | 0 | 1 | 31 |
| 1, 0 | Ashford | 29 | 0 | 0 | 70 |
| 3, 1 | Eastgate District | 84 | 0 | 1 | 116 |
| 1, 3 | Pinecrest | 6 | 0 | 0 | 10 |
| 2, 2 | Kessel Reservoir | 0 | 0 | 0 | 0 |
| 3, 3 | Northgate Research Station | 10 | 0 | 0 | 6 |
| 2, 0 | Miller Farm | 34 | 0 | 0 | 81 |
| 3, 0 | Coldwater Farm | 28 | 0 | 0 | 68 |
| 1, 1 | Thornwood Lodge | 20 | 0 | 1 | 47 |
| 27, 17 | Harrowgate | 40 | 0 | 0 | 201 |
| 48, 13 | Oxley | 14 | 0 | 0 | 59 |
| 37, 42 | Stonebridge | 14 | 0 | 0 | 71 |
| 52, 35 | Ashby Cross | 14 | 0 | 0 | 76 |
| 12, 42 | Cragholm | 14 | 0 | 0 | 65 |
| 23, 10 | Redrock | 8 | 0 | 0 | 14 |
| 60, 107 | High Tor | 8 | 0 | 0 | 31 |
| 78, 97 | Kingsmoor | 54 | 0 | 0 | 208 |
| 98, 100 | Dunmere | 17 | 0 | 0 | 82 |
| 111, 85 | Gullhaven | 14 | 0 | 0 | 67 |
| 109, 17 | Saltcombe | 17 | 0 | 0 | 81 |
| 103, 37 | Fenwick | 8 | 0 | 0 | 28 |
| 78, 58 | Kesselmouth | 4 | 63 | 1 | 10 |
| 78, 59 | Old Quarter | 51 | 76 | 1 | 40 |
| 102, 56 | Docklands | 23 | 183 | 0 | 0 |
| 59, 59 | Westford | 20 | 270 | 1 | 95 |
| 77, 75 | Northfield | 9 | 302 | 1 | 40 |
| 79, 46 | Southbank | 20 | 279 | 1 | 95 |
| 91, 67 | Eastholm | 27 | 206 | 1 | 55 |
| 67, 73 | Brookmere, Holly Green | 0 | 52 | 0 | 0 |
| 53, 43 | Cedar Rise | 4 | 212 | 0 | 6 |
| 86, 80 | Hollin Heath | 21 | 0 | 0 | 0 |
| 11, 70 | The Greyspine | 0 | 0 | 0 | 0 |
| 58, 109 | The High Moor | 0 | 0 | 0 | 0 |
| 99, 107 | The Lake District | 0 | 0 | 0 | 0 |
| 21, 12 | The Scar | 0 | 0 | 0 | 0 |
| 37, 85 | The Thornwood | 0 | 0 | 0 | 0 |
| 105, 39 | Estuary Marshes | 20 | 236 | 0 | 76 |
| 76, 61 | Minster Gate | 0 | 27 | 0 | 0 |
| 64, 65 | Copper Row | 0 | 31 | 0 | 0 |
| 54, 44 | Willow Gardens | 0 | 61 | 0 | 0 |
| 93, 58 | Kiln Works | 0 | 33 | 0 | 0 |
| 99, 61 | Beacon Terrace | 0 | 29 | 0 | 0 |
| 58, 34 | Mill Pastures | 0 | 0 | 0 | 0 |
| 72, 63 | Weavers Cross | 0 | 68 | 0 | 0 |
| 65, 58 | Westford Civic Square | 0 | 70 | 0 | 0 |
| 93, 62 | Briar Depot | 0 | 69 | 0 | 0 |
| 61, 39 | Kessel Regional Airfield | 0 | 5 | 0 | 0 |

The sampled chunks contain 2272 city-block buildings across 6 structural families and 640 distinct family/footprint/floor-count combinations. Colour is excluded. This metric counts repeated massing and cannot establish visual variety on its own.

- city_church — 15 buildings

- city_midrise — 1018 buildings

- city_semi — 405 buildings

- city_shed — 37 buildings

- city_terrace — 658 buildings

- city_tower — 139 buildings

Of 56 inspected plans, 56 passed all domain checks, including 45 multi-storey plans. 2076 of 2076 rooms connect to the outside in the plan graph. 56 inspected plans include fixtures or decoration. Physics, dynamic locks, NavMesh clearance, and chunks outside these POIs require independent checks.

## Independent plan-view screen

The screen reads all 128 unquantized rows before building the spatial index. It counts pairs of intersecting oriented rectangles and distinct buildings touching the buffered network or lying more than 50 m from a mapped street or path. The 30 cm inset maintains comparability with revision 2. The second pass preserves each rectangle in full.

| Measure | R2, 30 cm inset | R3, 30 cm inset | R3, entire footprint | Cottages1, 30 cm inset | Cottages1, entire footprint |
|---|---:|---:|---:|---:|---:|
| Buildings | 852,903 | 1,057,875 | 1,057,875 | 1,057,875 | 1,057,875 |
| Pairs of buildings | 10,690 | 0 | 0 | 0 | 0 |
| Paved route | 67,651 | 0 | 0 | 0 | 0 |
| Unpaved route | 6 | 0 | 0 | 0 | 0 |
| Railway | 51 | 0 | 0 | 0 | 0 |
| River or lake | 62 | 0 | 0 | 0 | 0 |
| More than 50 m from a mapped line | 24,464 | 2 | 2 | 0 | 0 |

The original R3 flags were Millbrook Apartments at (206.00, 322.00), 52.00 m from the nearest mapped line, and a semi at (28952.22, 42682.89), 54.27 m away. The December 17 export preserves all 128 placement rows byte for byte and every previous street record. Across 16,384 sectors it adds 154 two-metre pedestrian paths with 4,650.08 m of centreline. The 24 centre counts in the offline viewer are unchanged.

The distance test uses the nearest point of a footprint to a line. The projections exclude terrain grade, coast, vehicle clearance, foliage, steps and door swings. A separate [player check](../performance/BENCHMARKS.md) walked both flagged approaches via four complete navigation legs. The game relocated the survivor to the beginning of each route. No inference about other doors follows from these two walks.

### Proximity to the road network at spawn before links1

The [connected road check](../../tools/geography/README.md#street-and-footprint-checks) tested all 1,057,875 full envelopes a second way. It excluded rail and water and counted a route only when a chain of roads or paths connected it to the line nearest the spawn point. The two projections gave the same result.

| Connection rule in plan view | Components | Routes in spawn component | All routes | Buildings over 50 m from that component |
|---|---:|---:|---:|---:|
| Centrelines within 2 cm | 17 | 240,607 | 240,644 | 0 |
| Strips with 38 cm removed from each side | 17 | 240,607 | 240,644 | 0 |

In cottages1 the 37 detached records included the runway, four taxiway records and the apron at Kessel Regional Airfield. The other records lie near Minster Gate (23) and Beacon Terrace (8). The newer package retains those records and connects them. None of the buildings depends on those 37 records to pass the distance check. The graph is undirected, includes pedestrian links and joins projected crossings even when their heights differ. It cannot establish a driving route or clearance between the last street and a door.

See the [census](CENSUS.md) for full-world placement counts, the [structural report](DIVERSITY.md) for the 494-sector sample and the [player log](../performance/BENCHMARKS.md) for physical traversal. A room-graph edge can be present even when the open door's collider interferes with the player.

### District links and freight, December 17

The independent links1 export of seed 20261107 compared all 128 binary rows of footprints with cottages1. Every row matched byte for byte. Multiset comparison of the old and new route files preserved all 240,644 original road and path records, including duplicates. The 44 additions total about 1,640 m. The two projections now give the following results.

| Projection | Groups | Connected records | Detached records | Footprints beyond 50 m |
|---|---:|---:|---:|---:|
| Centreline, 2 cm tolerance | 1 | 240,688 | 0 | 0 |
| Strip inset by 38 cm at both edges | 1 | 240,688 | 0 | 0 |

Fourteen paths connect the Minster Gate groups and one connects Beacon Terrace. Two service roads meet the airfield apron. Airside and foot-only records remain excluded from vehicle directions. The service loops, parking and goods lanes at four centres bring this increment to 42 new records, with two more access paths to the north bank of the Aldwater. Full envelopes returned zero overlapping pairs and zero contacts with paved roads, tracks, rivers, lakes or rail. The screen measures buildings, excluding individual props such as deck piles and freight crates.

The seed has 23 station platforms with lockers, five inland freight crates and two landing crates. The east and west landings use the seed's water level and test for an approach clear of local buildings, props and resources. The three test seeds produced two, one and two landings respectively. The new [player checks](../performance/BENCHMARKS.md) treat navigation and distance to the target separately from this projection.
