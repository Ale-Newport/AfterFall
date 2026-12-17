# Kessel Basin reconstruction

## Compact reconstruction

The compact geography is the first selection on the new game screen. Both it and the original basin use version 3 and parcel revision 3. The package ID `basin3.3/plan3/catalogue3/kessel-coast1` selects a separate survey. The save mapper preserves the original selection even for unvisited sectors. Avoid moving a layout under an existing content ID. [Coverage](COVERAGE.md#kessel-coast-coast1) separates placement, room inspection and runtime testing.

Gullhaven, Saltcombe, Greater Millbrook and Kesselmouth share the southern plain. Service buildings also stand in secondary settlements. Terrain grades, reservoirs and tree cover occupy the northern half. Service desks support timed journeys and shipments between stops on the same network. The original basin keeps its freight lockers, roads and settlements.

Twenty scheduled vehicles now circulate on the coast. The simulator positions them from saved world time and the player creates nearby bodies on demand. Booking a trip still advances time at the dispatch desk. With seed 20261107 a standing capsule reached 49,137 rooms from outside the 3,407 furnished buildings in isolated physics scenes. See the [access criteria](INTERIOR_GENERATION.md#kessel-coast-verification) and [performance logs](../performance/BENCHMARKS.md#coastal-traffic-and-interior-access). The historical regional ledgers below refer to the original basin.

The [coastal player run](../performance/BENCHMARKS.md#kessel-coast-december-17) covers the timetable, a passenger and a shipment per mode, an in-memory save round trip and a coastal drive. Buses depart every ten game minutes, rail every fifteen, ferry every thirty and air every hour. Full lockers retain incoming manifests. Unvisited lockers do not force their destination to load. Journeys advance game time and check the destination terrain. Continuous vehicle motion on the transport networks and exhaustive walks to every piece of furniture are outside the verified coverage.

## Original reconstruction

This section covers the original 65.536 km Kessel Basin layout. Greater Millbrook occupies its south-west corner. The basin’s 128 × 128 sectors measure 512 m per side. Planning fixes settlement centres, the Aldwater, lakes, rails and the main road network before detailed sectors are requested. City districts choose street alignments, parcel dimensions, land use and building height. Shape, plan, floor, room, fixture and inventory data come from the same generator used by the player.

Use the residential streets near (33,300, 33,900) and the city house selected by the basin tour as visual references. Use Millbrook’s 8 × 6 m cottages as the small-building reference. Harrowgate shares those cottages, while Kesselmouth also uses terraces, semis, mansion blocks, docks and towers. The city includes playable lifts, floor-specific inventories and a skyline.

## Revision 3 acceptance ledger

| Area | Evidence | Limit |
|---|---|---|
| Identity and persistence | World version 3 and revision-specific plan addresses. The mapper keeps old contracts. The suite includes unseen sectors, damage, inventory and floor eviction. | The release does not migrate old parcel positions into a new layout. |
| Geography and streets | [Generation](BUILDING_GENERATION.md), [map reproduction](../../tools/geography/README.md) and [coverage](COVERAGE.md). | Seven imported districts. The rest is authored or procedural. Both previous 50 m flags were walked. The network nearest spawn passes within 50 m of each footprint in plan view. Both links1 reviews connect all 240,688 road and foot records. Physical clearance and access rights require separate checks. |
| Variety | [Structural sample](DIVERSITY.md) and [census](CENSUS.md). | Combined signatures count snapped footprints, room structure and elevations, independent of the colour palette. Repeated forms remain. |
| Furnishing | [Room checks](INTERIOR_GENERATION.md) and the district floor atlas. | All city plans were expanded for one seed. The remaining seeds are sampled. Small standalone buildings and authored regional rooms have separate checks. |
| Live player | [Player evidence](../performance/BENCHMARKS.md). The links1 player walked the new district paths, airport approaches and two landings. The road update passed both ground probes over 1,426 m in batch mode and at 1080p. The latter found detailed terrain ahead at 8,822 moving samples. | Scripted routes relocate between sites. An earlier rendered run on a saturated machine timed out before the sedan appeared. Whole journeys between settlements and access to every floor remain unverified. |
| Standalone buildings | 57,656 original shell placements and 1,378 regional plans. The independent furniture checks found and resolved 5,495 obstructed supply crates. | The cottages1 audit verified 20,528 independent bathroom kits. The cottage bed, settee, WC, shower and basin have actions. The player used one Millbrook bathroom and recovered the contents of the basin after reloading. |
| Outstanding scope | Station lockers, loading bays and pier storage are usable. Public transport operations, vehicle journeys, repeated exteriors, asset integration and long-distance streaming have open items. | Town12 content, comprehensive parcel-level geography, exhaustive furniture reachability and reliable frame times under load remain open. See the [repeated measurements](../performance/BENCHMARKS.md#repeated-visits). |

## Revision 2 acceptance ledger

Baseline at dedb145, December 16, 2026. “Partial” means that further implementation or verification is required. The numbered rows track the reconstruction brief.

| Scope | Baseline | Production evidence and outstanding checks |
|---|---|---|
| 1–2 Repository and audit | Sufficient | main, Unity 6000.3.28f1, URP 17.3.0, AI Navigation 2.0.14, Input 1.19.0, Newtonsoft 3.2.2. Release player matches the asset tree. |
| 3 Town12 | Absent | See reference matrix below. No Unreal content imported. |
| 4 Region | Partial | BasinWorld.DefinePlaces, CityDistricts and GenerateRegion retain the named settlements, Greater Millbrook and landscapes. The population rules extend village services. [Views and measurements at 24 centres](CITY_GENERATION.md#settlement-comparisons) show urban encroachment in Fenwick and Ashby Cross. Complete settlement budgets, service catchments and freight links remain open. |
| 5 Geographic data | Absent | Revision 2 adds [seven recuts](../../tools/geography/README.md) to the legacy grid. Three seeds validated. Physical inspection is separate. |
| 6–7 Streets and land | Partial | BasinWorld.City solves warped 104 m cells, rings and radial roads. Revision 2 adds mixed-use frontages, inferred parcels, fitted streets and airside lanes. Repeated rows, gaps and missing cadastral boundaries remain. Rail stations use sampled track positions. |
| 8–10 Building and furniture | Partial | ShapeOf and PlaceCityBlock already build accessible plans on demand. The comment about a few enterable facades is obsolete. Legacy PropBuilder cottages have separate geometry. Door clearance and use areas need wider physical checks. Most envelopes are rectangular. Shared room modules and legacy cottages still require work. |
| 11 Special uses | Partial | Flats, station, supermarket, shop, warehouse, church, clinic and hotel floors exist at differing detail. Revision 2 adds distinct floor schedules at four centres. The [street and hall sheet](../media/reconstruction/atlas-r2.jpg) shows the common corridor and frontage kit. Specialised vehicle bays, baggage systems, full campus layouts and freight functions remain incomplete. |
| 12 Diversity | Absent | The [sample](DIVERSITY.md) now groups placed room graphs, massing and facades. Household profiles and full family coverage remain open. |
| 13 Art | Partial | Shared MeshFactory and MaterialLibrary, two authored surfaces, lettering, lights and repeated facade bays. |
| 14 Persistence | Partial | WorldStateMapper and SaveService preserve mutable entities. Added revision gate, unseen-chunk tests and a round trip for an emptied, damaged and relocated baggage crate and an opened door. |
| 15 Streaming | Partial | Terrain, local NavMesh and CityInteriors stream. WorldLayout now trims derived descriptors and aggregate lists. [Measurements](../performance/BENCHMARKS.md) still show stalls and rising total allocation. |
| 16 Integrations | Partial | [Noise](../integrations/FASTNOISE.md), [surfaces](../integrations/MATERIAL_MAKER.md), [LOD](../integrations/MESHOPTIMIZER.md), [effects](../integrations/EFFEKSEER.md) ship. Retain PhysX and character playback. [Jolt](../integrations/JOLT_PHYSICS.md) and [ozz](../integrations/OZZ_ANIMATION.md) lack end-to-end parity evidence. |
| 17–19 Inspection, validation, delivery | Partial | The [district inspector](../media/reconstruction/atlas-plans.jpg), full regional map, ID lookup, movement tours and save tests have distinct scopes. Continuous travel across every settlement is unverified. |

[CARLA Town12](https://carla.readthedocs.io/en/latest/map_town12/) and [project](https://github.com/carla-simulator/carla) inform exterior organisation. The game designs its own interiors.

| Observed feature | Adaptation | Existing implementation | Baseline capture under Logs/astra-baseline |
|---|---|---|---|
| Ring highway and urban connectors | Reserve major routes before infill | BasinWorld road index | Road tour required |
| Dense centre to low-rise streets | Mixed frontages within the road hierarchy | Density and block fields | 91, 92 |
| Community facilities and parks | Give public space a frontage and leave water corridors open | City parks, water tests | 93, 94 need street review |
| Rural transition | Preserve open farmland and tracks | Biomes and villages | Harrowgate stop |

## Inspect revision 3

Start a new version-three game in Creative and select a named district in the travel list. The current contract selects revision 3. Continue older games through Load to keep revision 0, 1 or 2, including unrevealed areas. [Geographic input and licences](../../tools/geography/README.md) cover the frozen package.

```sh
dotnet build tools/dotnet/ArtPreview -c Release --no-restore
dotnet tools/dotnet/ArtPreview/bin/Release/net10.0/ArtPreview.dll atlas Builds/Cartografia/Revision3 20261107 3
dotnet tools/dotnet/ArtPreview/bin/Release/net10.0/ArtPreview.dll diversity Logs/r3-delivery 20261107 3
dotnet tools/dotnet/ArtPreview/bin/Release/net10.0/ArtPreview.dll census Logs/r3-delivery 20261107 3
dotnet tools/dotnet/ArtPreview/bin/Release/net10.0/ArtPreview.dll survey Logs/r3-delivery 20261107 3
```

Open `Builds/Cartografia/Revision3/atlas.html` locally. Pick a district, select a footprint and change floors. The lookup accepts a plan ID from one of these districts. Door coordinates and provenance appear alongside the plan. Hover a room to see its links. The exported sector view includes only buildings of the selected district and the streets owned by its sector. The game supplies the surrounding world.

In Creative, open World and paste a city plan ID into Building ID. Select Find entrance. For seed 20261107 and revision 3 try `cb|city_midrise|37060_32532.8|28.8|18.9|21.6|16|3` at Tanner Arcade. The query regenerates possible owner sectors without publishing them and compares the key with an actual placement. Travel uses the ordinary terrain and collision readiness checks. A different seed can contain the same ID at the same address.

### Build and run on macOS

Run `tools/run-unity-checks.sh playmode editmode build` with the licensed Unity 6000.3.28f1 editor. The macOS build method uses BuildOptions.None. Run the player from this checkout with `open Builds/macOS/AFTERFALL.app`. See the [recorded player commands](../performance/BENCHMARKS.md) for the home, public-room and stress routes. The tests in `dotnet test tools/dotnet/AfterfallSim.Tests/AfterfallSim.Tests.csproj -c Release` exercise the independent C# simulation.

## Inspect the map

```sh
dotnet run -c Release --project tools/dotnet/ArtPreview -- map /tmp/afterfall-map 20261107 3
dotnet run -c Release --project tools/dotnet/ArtPreview -- survey /tmp/afterfall-map 20261107 3
dotnet run -c Release --project tools/dotnet/ArtPreview -- census /tmp/afterfall-map 20261107 3
```

The survey checks every named POI-centre sector and plans sampled from those sectors. The census streams through the full generator and counts structural repetition without retaining every sector simultaneously. The playable tour also tests a smaller set of actual NavMesh positions and building interiors. A test sedan travelled 1,427 m along the Millbrook arterial using wheel physics and crossed sector boundaries. A continuous drive between all settlements remains open.

[Whole-basin census](CENSUS.md) · [Coverage and settlement routes](COVERAGE.md) · [City generation](CITY_GENERATION.md) · [Buildings](BUILDING_GENERATION.md) · [Streaming](STREAMING.md)


## Revision 1 reference

The basin has one named city, nine urban districts, three towns, eight villages and two hamlets. At 512 m centre-sample resolution, urban influence covers about 1,231 km². The other classifications include 470 km² of water and about 2,589 km² of land outside that urban classification, plus the 4 km² legacy region. These are biome classifications and include parks, streets and agricultural parcels.

The original suburban layout repeated one 10.8 × 9 m footprint on 527,961 placements, or 50.8% of all buildings. New basin games now use wider parcels along selected streets. A house 14.4 m or wider supports two independent entrances, two halls and two stairs. Cedar Rise is the reference neighbourhood. The original layout is regenerated when loading a save without a parcel revision.

The revised basin generated 909,655 placements. Its most common footprint appeared 121,775 times, or 13.4% of the total. The same systematic sample of 129 plans now contains 2,198 rooms, all reachable in the domain graph. The named-settlement sample covered 30 plans and 1,410 rooms. These checks cover the generator and its geometry. Street-level appearance, uninterrupted long-distance play and per-district navigation need additional physical visits.

## Revision 2 reference

Use Weavers Cross for the mixed block, Minster Gate for fitted geometry and Kessel Regional Airfield for airside roads. [Current census](CENSUS.md) counts 852,903 placements and 2,494,679 floors. Twenty district markers include the eleven new ones. The [linked regional export](../../tools/geography/README.md#full-map-and-linked-floor-plans) uses the same placement stream.

The dedicated player tour reaches public doors via scripted character motion. It prepares each visit with a street teleport and uses session calls for interactions. A door check, a ground-floor NavMesh sample and a floor-plan graph each test different things. The reports do not certify every residence or every route. See [test instructions](../TESTING.md#revision-2-player-checks).

### Inside public rooms

[Player captures](../media/reconstruction/suites-r2.jpg) from the suites tour, read by row.

| Left | Right |
|---|---|
| Grocer, Granary Arcade | Reception, Vine Clinic |
| Treatment, King's Hospital | Reading, Lantern Library |
| Council, Mercer Town Hall | Dining, Iron School |
| Interview, Albany Police Station | Maintenance, King's Fire Station |
| Loading, Bishop's Workshops | Reception, Harbour Barracks |
| Baggage, Union Air Terminal | Moved supply crate, same room |

All twelve scripted entries, including a return to the grocer, matched their expected room and a nearby navigation surface. The survivor collected food at the shop. An empty baggage crate moved in the terminal and the view position matched its entity. The second visit to the shop took another item. The inventory round-trip test is independent. Furnishing remains sparse, several uses share the same shelves or desks and the tests cover one selected ground-floor room per address.

### Placement review

The [map screen](../../tools/geography/README.md#street-and-footprint-checks) covered all 852,903 building placements, seed 20261107, revision 2. It found 10,690 envelope pairs involving 18,264 buildings. Of these pairs, 9,082 had more than 1 m² in common after the inset and 5,780 had more than 10 m². The full list includes 4,764 church / midrise pairs and 4,195 pairs of semis. Inspect the church at (35505.47, 37625.68) and midrise at (35514.09, 37626.64) first. They share 156.754 m² in projection. Review the late church placement in BasinWorld.City.Fill and the corners of paired housing before changing the next content contract.

| Additional screen | Distinct buildings |
|---|---:|
| Paved corridor | 67,651 |
| Unpaved corridor | 6 |
| Rail corridor | 51 |
| River or lake | 62 |
| Road axis farther than 50 m | 24,464 |

Flags overlap. Terraced rows account for 62,303 paved candidates. In Fill, the first nominal centre is only setback + depth + 1.5 m from a junction even for a row that can extend 21.6 m to either side of that centre. The reservation needs to account for the full half-width of the first unit and the intersecting street. Check road cross sections, grade, door offsets and actual wall colliders before classifying the conflicts. No placements were deleted by the screen. Existing IDs and saves are unchanged. Continuity of rail, road grades, operating freight connections and complete parcel access remain unverified.
