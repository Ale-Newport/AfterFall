# Kessel Basin coverage, seed 20261107

World version 3, parcel revision 1, spans 65,536 m on each side, or 4,294.97 km² across 16,384 chunks. Each coarse land class below uses the strongest biome weight at a chunk centre, with priority for water and the legacy region. Weights below 0.35 count as open land. Area estimates have 512 m spatial resolution.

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
| district | 9 |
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
| 27, 17 | Harrowgate | 26 | 0 | 0 | 68 |
| 48, 13 | Oxley | 14 | 0 | 0 | 31 |
| 37, 42 | Stonebridge | 14 | 0 | 0 | 31 |
| 52, 35 | Ashby Cross | 30 | 190 | 0 | 74 |
| 12, 42 | Cragholm | 14 | 0 | 0 | 35 |
| 23, 10 | Redrock | 7 | 0 | 0 | 15 |
| 60, 107 | High Tor | 6 | 0 | 0 | 10 |
| 78, 97 | Kingsmoor | 56 | 214 | 0 | 109 |
| 98, 100 | Dunmere | 14 | 0 | 0 | 36 |
| 111, 85 | Gullhaven | 14 | 0 | 0 | 35 |
| 109, 17 | Saltcombe | 14 | 0 | 0 | 39 |
| 103, 37 | Fenwick | 22 | 180 | 0 | 36 |
| 78, 58 | Kesselmouth | 14 | 39 | 0 | 39 |
| 78, 59 | Old Quarter | 62 | 50 | 0 | 60 |
| 102, 56 | Docklands | 31 | 177 | 0 | 25 |
| 59, 59 | Westford | 11 | 234 | 1 | 25 |
| 77, 75 | Northfield | 20 | 224 | 0 | 52 |
| 79, 46 | Southbank | 16 | 227 | 1 | 40 |
| 91, 67 | Eastholm | 24 | 147 | 1 | 19 |
| 67, 73 | Brookmere | 14 | 234 | 1 | 34 |
| 53, 43 | Cedar Rise | 18 | 195 | 0 | 40 |
| 86, 80 | Hollin Heath | 21 | 0 | 0 | 0 |
| 11, 70 | The Greyspine | 0 | 0 | 0 | 0 |
| 58, 109 | The High Moor | 0 | 0 | 0 | 0 |
| 99, 107 | The Lake District | 0 | 0 | 0 | 0 |
| 21, 12 | The Scar | 0 | 0 | 0 | 0 |
| 37, 85 | The Thornwood | 0 | 0 | 0 | 0 |
| 105, 39 | Estuary Marshes | 15 | 225 | 0 | 30 |

The sampled chunks contain 2336 city-block buildings across 5 structural families and 229 distinct family/footprint/floor-count combinations. Colour is excluded. This metric counts repeated massing and cannot establish visual variety on its own.

- city_church — 13 buildings

- city_midrise — 896 buildings

- city_semi — 820 buildings

- city_terrace — 518 buildings

- city_tower — 89 buildings

Of 30 inspected plans, 30 passed all domain checks, including 23 multi-storey plans. 1410 of 1410 rooms connect to the outside in the plan graph. 30 inspected plans include fixtures or decoration. Physics, dynamic locks, NavMesh clearance, and chunks outside these POIs require independent checks.
