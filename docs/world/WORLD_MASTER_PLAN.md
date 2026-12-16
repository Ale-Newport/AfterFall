# Kessel Basin reconstruction

Kessel Basin is the authoritative version-three world. Greater Millbrook occupies its south-west corner. The basin’s 128 × 128 sectors measure 512 m per side. Planning fixes settlement centres, the Aldwater, lakes, rails and the main road network before detailed sectors are requested. City districts choose street alignments, parcel dimensions, land use and building height. Shape, plan, floor, room, fixture and inventory data come from the same generator used by the player.

Use the residential streets near (33,300, 33,900) and the city house selected by the basin tour as visual references. Use Millbrook’s 8 × 6 m cottages as the small-building reference. Harrowgate shares those cottages, while Kesselmouth also uses terraces, semis, mansion blocks, docks and towers. The city includes playable lifts, floor-specific inventories and a skyline.

## Revision 2 acceptance ledger

Baseline at dedb145, December 16, 2026. “Partial” means that further implementation or verification is required. The numbered rows track the reconstruction brief.

| Scope | Baseline | Production evidence and outstanding checks |
|---|---|---|
| 1–2 Repository and audit | Sufficient | main, Unity 6000.3.28f1, URP 17.3.0, AI Navigation 2.0.14, Input 1.19.0, Newtonsoft 3.2.2. Release player matches the asset tree. |
| 3 Town12 | Absent | See reference matrix below. No Unreal content imported. |
| 4 Region | Partial | BasinWorld.DefinePlaces, CityDistricts and GenerateRegion retain the named settlements, Greater Millbrook and landscapes. Local service demand and transit links need work. |
| 5 Geographic data | Absent | Revision 2 adds [seven recuts](../../tools/geography/README.md) to the legacy grid. Three seeds validated. Physical inspection is separate. |
| 6–7 Streets and land | Partial | BasinWorld.City solves warped 104 m cells, rings and radial roads. Repeated rows, gaps, no cadastral boundaries. Rail stations use sampled track positions. |
| 8–10 Building and furniture | Partial | ShapeOf and PlaceCityBlock already build accessible plans on demand. The comment about a few enterable facades is obsolete. Legacy PropBuilder cottages have separate geometry. Door clearance and use areas need physical checks. |
| 11 Special uses | Partial | Flats, station, supermarket, shop, warehouse, church, clinic and hotel floors exist at differing detail. No verified hospital, mall, airport, civic or emergency programme. |
| 12 Diversity | Absent | Earlier massing counts omit room graph equivalence. |
| 13 Art | Partial | Shared MeshFactory and MaterialLibrary, repeated facade bays. |
| 14 Persistence | Partial | WorldStateMapper and SaveService preserve mutable entities. Added revision gate and unseen-chunk tests. |
| 15 Streaming | Partial | Terrain, local NavMesh and CityInteriors stream. WorldLayout.Integrate retains descriptors and aggregate lists. |
| 16 Integrations | Partial | [Noise](../integrations/FASTNOISE.md), [surfaces](../integrations/MATERIAL_MAKER.md), [LOD](../integrations/MESHOPTIMIZER.md), [effects](../integrations/EFFEKSEER.md) ship. Retain PhysX and character playback. [Jolt](../integrations/JOLT_PHYSICS.md) and [ozz](../integrations/OZZ_ANIMATION.md) lack end-to-end parity evidence. |
| 17–19 Inspection, validation, delivery | Partial | ArtPreview, AutoTour and tests exist. Keep domain validation, NavMesh and actual travel separate. |

[CARLA Town12](https://carla.readthedocs.io/en/latest/map_town12/) and [project](https://github.com/carla-simulator/carla) inform exterior organisation. The game designs its own interiors.

| Observed feature | Adaptation | Existing implementation | Baseline capture under Logs/astra-baseline |
|---|---|---|---|
| Ring highway and urban connectors | Reserve major routes before infill | BasinWorld road index | Road tour required |
| Dense centre to low-rise streets | Mixed frontages within the road hierarchy | Density and block fields | 91, 92 |
| Community facilities and parks | Give public space a frontage and leave water corridors open | City parks, water tests | 93, 94 need street review |
| Rural transition | Preserve open farmland and tracks | Biomes and villages | Harrowgate stop |

## Inspect the eleven new districts

Start a new version-three game in Creative and select a named district in the travel list. The new contract selects revision 2. Continue older games through Load to keep revision 0 or 1, including unrevealed areas. [Geographic input and licences](../../tools/geography/README.md) cover the frozen package.

```sh
dotnet build tools/dotnet/ArtPreview -c Release --no-restore
dotnet tools/dotnet/ArtPreview/bin/Release/net10.0/ArtPreview.dll atlas Builds/Cartografia/Revision2 20261107 2
dotnet tools/dotnet/ArtPreview/bin/Release/net10.0/ArtPreview.dll diversity Logs/astra-survey 20261107 2
dotnet tools/dotnet/ArtPreview/bin/Release/net10.0/ArtPreview.dll census Logs/astra-survey 20261107 2
dotnet tools/dotnet/ArtPreview/bin/Release/net10.0/ArtPreview.dll survey Logs/astra-survey 20261107 2
```

Open `Builds/Cartografia/Revision2/atlas.html` locally. Pick a district, select a footprint and change floors. The lookup accepts a plan ID from one of these districts. Door coordinates and provenance appear alongside the plan. Hover a room to see its links. The exported sector view includes only buildings of the selected district and the streets owned by its sector. The game supplies the surrounding world.

In Creative, open World and paste a city plan ID into Building ID. Select Find entrance. For seed 20261107 and revision 2 try `cb|city_midrise|37060_32532.8|28.8|18.9|21.6|16` at Granary Arcade. The query regenerates possible owner sectors without publishing them and compares the key with an actual placement. Travel uses the ordinary terrain and collision readiness checks. A different seed can contain the same ID at the same address.

## Inspect the map

```sh
dotnet run -c Release --project tools/dotnet/ArtPreview -- map /tmp/afterfall-map 20261107 3
dotnet run -c Release --project tools/dotnet/ArtPreview -- survey /tmp/afterfall-map 20261107
dotnet run -c Release --project tools/dotnet/ArtPreview -- census /tmp/afterfall-map 20261107
```

The survey checks every named POI-centre sector and plans sampled from those sectors. The census streams through the full generator and counts structural repetition without retaining every sector simultaneously. The playable tour also tests a smaller set of actual NavMesh positions and building interiors. A test sedan travelled 1,427 m along the Millbrook arterial using wheel physics and crossed sector boundaries. A continuous drive between all settlements remains open.

[Whole-basin census](CENSUS.md) · [Coverage and settlement routes](COVERAGE.md) · [City generation](CITY_GENERATION.md) · [Buildings](BUILDING_GENERATION.md) · [Streaming](STREAMING.md)


## Measured coverage and remaining work

The basin has one named city, nine urban districts, three towns, eight villages and two hamlets. At 512 m centre-sample resolution, urban influence covers about 1,231 km². The other classifications include 470 km² of water and about 2,589 km² of land outside that urban classification, plus the 4 km² legacy region. These are biome classifications and include parks, streets and agricultural parcels.

The original suburban layout repeated one 10.8 × 9 m footprint on 527,961 placements, or 50.8% of all buildings. New basin games now use wider parcels along selected streets. A house 14.4 m or wider supports two independent entrances, two halls and two stairs. Cedar Rise is the reference neighbourhood. The original layout is regenerated when loading a save without a parcel revision.

The revised basin generated 909,655 placements. Its most common footprint appeared 121,775 times, or 13.4% of the total. The same systematic sample of 129 plans now contains 2,198 rooms, all reachable in the domain graph. The named-settlement sample covered 30 plans and 1,410 rooms. These checks cover the generator and its geometry. Street-level appearance, uninterrupted long-distance play and per-district navigation need additional physical visits.

Weavers Cross is the revision-two reference for the mixed block. The previous counts above apply to revision one.
