# Kessel Basin coverage, seed 20261107

World version 3, parcel revision 2, spans 65,536 m on each side, or 4,294.97 km² across 16,384 chunks. Each coarse land class below uses the strongest biome weight at a chunk centre, with priority for water and the legacy region. Weights below 0.35 count as open land. Area estimates have 512 m spatial resolution.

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

The fixed road graph has 23495 nodes and 23575 edges before local street streaming. Routes below start at the player spawn. Off-road distance includes endpoint connectors. A routed path still needs road-surface and bridge collision testing in the player.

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
| Pinecrest | 1.66 | 0.05 | False |
| Harrowgate | 16.91 | 0.05 | False |
| Oxley | 28.09 | 0.05 | False |
| Stonebridge | 31.05 | 0.05 | False |
| Ashby Cross | 46.32 | 0.05 | False |
| Cragholm | 22.97 | 0.05 | False |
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
| 1, 0 | Ashford | 33 | 0 | 0 | 83 |
| 3, 1 | Eastgate District | 106 | 0 | 1 | 176 |
| 1, 3 | Pinecrest | 6 | 0 | 0 | 10 |
| 2, 2 | Kessel Reservoir | 0 | 0 | 0 | 0 |
| 3, 3 | Northgate Research Station | 10 | 0 | 0 | 6 |
| 2, 0 | Miller Farm | 40 | 0 | 0 | 91 |
| 3, 0 | Coldwater Farm | 35 | 0 | 0 | 90 |
| 1, 1 | Thornwood Lodge | 23 | 0 | 1 | 57 |
| 27, 17 | Harrowgate | 40 | 0 | 0 | 103 |
| 48, 13 | Oxley | 14 | 0 | 0 | 35 |
| 37, 42 | Stonebridge | 14 | 0 | 0 | 35 |
| 52, 35 | Ashby Cross | 28 | 173 | 0 | 68 |
| 12, 42 | Cragholm | 14 | 0 | 0 | 36 |
| 23, 10 | Redrock | 8 | 0 | 0 | 14 |
| 60, 107 | High Tor | 8 | 0 | 0 | 15 |
| 78, 97 | Kingsmoor | 66 | 194 | 0 | 131 |
| 98, 100 | Dunmere | 17 | 0 | 0 | 48 |
| 111, 85 | Gullhaven | 14 | 0 | 0 | 37 |
| 109, 17 | Saltcombe | 17 | 0 | 0 | 47 |
| 103, 37 | Fenwick | 25 | 162 | 0 | 41 |
| 78, 58 | Kesselmouth | 14 | 39 | 0 | 39 |
| 78, 59 | Old Quarter | 62 | 50 | 0 | 60 |
| 102, 56 | Docklands | 32 | 165 | 0 | 22 |
| 59, 59 | Westford | 11 | 234 | 1 | 25 |
| 77, 75 | Northfield | 20 | 224 | 0 | 52 |
| 79, 46 | Southbank | 16 | 227 | 1 | 40 |
| 91, 67 | Eastholm | 24 | 147 | 1 | 19 |
| 67, 73 | Brookmere, Holly Green | 0 | 52 | 0 | 0 |
| 53, 43 | Cedar Rise | 18 | 176 | 0 | 36 |
| 86, 80 | Hollin Heath | 21 | 3 | 0 | 0 |
| 11, 70 | The Greyspine | 0 | 0 | 0 | 0 |
| 58, 109 | The High Moor | 0 | 0 | 0 | 0 |
| 99, 107 | The Lake District | 0 | 0 | 0 | 0 |
| 21, 12 | The Scar | 0 | 0 | 0 | 0 |
| 37, 85 | The Thornwood | 0 | 0 | 0 | 0 |
| 105, 39 | Estuary Marshes | 18 | 184 | 0 | 30 |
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

The sampled chunks contain 2423 city-block buildings across 6 structural families and 334 distinct family/footprint/floor-count combinations. Colour is excluded. This metric counts repeated massing and cannot establish visual variety on its own.

- city_church — 11 buildings

- city_midrise — 828 buildings

- city_semi — 877 buildings

- city_shed — 37 buildings

- city_terrace — 581 buildings

- city_tower — 89 buildings

Of 60 inspected plans, 60 passed all domain checks, including 51 multi-storey plans. 1945 of 1945 rooms connect to the outside in the plan graph. 60 inspected plans include fixtures or decoration. Physics, dynamic locks, NavMesh clearance, and chunks outside these POIs require independent checks.
