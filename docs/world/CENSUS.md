# Whole-basin generation census

Seed 20261107, world version 3, parcel revision 1. The production chunk source generated all 16,384 sectors offline. Four workers read the same regional plan. Sector contents were counted and discarded. The player continues to stream only its surroundings.

| Building family | Placements |
|---|---:|
| city_semi | 403,878 |
| city_midrise | 217,687 |
| city_terrace | 215,060 |
| house | 42,715 |
| shop | 8,595 |
| city_shed | 7,733 |
| city_tower | 5,540 |
| city_church | 3,828 |
| clinic | 2,160 |
| flats | 1,147 |
| warehouse | 702 |
| garage | 452 |
| supermarket | 81 |
| shack | 38 |
| station | 23 |
| barn | 13 |
| apartments | 3 |

The generator placed 909,655 buildings with an enterable representation, including 843,315 multi-storey placements and 2,606,214 floors. Each placement counts once, including terraces containing several units. Footprint, family and floor count distinguish 1,723 combinations. The commonest is city_semi, 10.8 × 10.8 m, 2 floors, repeated 121,775 times. Colours, names and seeds do not contribute to this measure.

| Suburban footprint (width × depth) | Placements |
|---|---:|
| 10.8 × 10.8 m | 121,775 |
| 14.4 × 9.0 m | 109,036 |
| 16.2 × 12.6 m | 87,630 |
| 18.0 × 10.8 m | 85,437 |

Generated sectors contain 3,320,911 harvestable nodes, 34,018 vehicle seeds, 142,613 container seeds and 74,857 fixture seeds. City-block interiors materialize on approach and are excluded from those seed counts. 392 land-centred sectors contained no local props, nodes, fixtures, vehicles, containers or streets. Fixed highways, waterways and terrain are global features excluded from that last count.

4,451 sectors contain at least one building. Of 14,590 land-centred sectors, 2.7% lack the local contents counted above. The dominant massing accounts for 13.4% of all placements. The requested architectural-diversity criterion fails on this measure.

## Spatial sample of interiors

Within each 8 × 8 sector square, the census checks the first city block of every family and every authored plan in the sector at offset (4, 4). Of 129 actual placed plans, 129 passed the validator, including 96 multi-storey plans. The room graphs connect 2,198 of 2,198 rooms to an entrance. 129 plans contain fixtures or dressing. This systematic sample complements the named-POI survey.

![Population by 512 m sector](population.png)

North is up. Ochre pixels contain buildings, with red intensity increasing with their count. Green increases with harvestable-node density. Blue marks water at the sector centre. The accompanying coverage survey tests routes and a bounded sample of interior room graphs. This census measures generation and repetition; it does not certify navigation or visibility in every placement.
