# Whole-basin generation census

Seed 20261107, world version 3, parcel revision 2. The production chunk source generated all 16,384 sectors offline. Four workers read the same regional plan. Sector contents were counted and discarded. The player continues to stream only its surroundings.

| Building family | Placements |
|---|---:|
| city_semi | 354,891 |
| city_midrise | 224,605 |
| city_terrace | 204,868 |
| house | 39,513 |
| shop | 8,024 |
| city_shed | 7,386 |
| city_tower | 5,424 |
| city_church | 3,716 |
| clinic | 2,058 |
| flats | 1,140 |
| warehouse | 675 |
| garage | 443 |
| supermarket | 80 |
| shack | 39 |
| station | 23 |
| barn | 15 |
| apartments | 3 |

The generator placed 852,903 building placements, including 790,931 multi-storey placements and 2,494,679 floors. Each placement counts once, including terraces containing several units. Footprint, family and floor count distinguish 1,800 combinations. The commonest is city_semi, 10.8 × 10.8 m, 2 floors, repeated 43,483 times. Colours, names and seeds do not contribute to this measure.

| Suburban footprint (width × depth) | Placements |
|---|---:|
| 10.8 × 10.8 m | 43,483 |
| 16.2 × 12.6 m | 31,277 |
| 18.0 × 10.8 m | 30,019 |
| 14.4 × 9.0 m | 25,990 |
| 10.8 × 12.6 m | 13,562 |
| 12.6 × 10.8 m | 13,053 |
| 10.8 × 14.4 m | 13,053 |
| 14.4 × 10.8 m | 12,427 |
| 12.6 × 12.6 m | 12,380 |
| 12.6 × 14.4 m | 12,021 |
| 10.8 × 16.2 m | 11,969 |
| 14.4 × 12.6 m | 11,678 |
| 16.2 × 10.8 m | 10,933 |
| 12.6 × 16.2 m | 10,707 |
| 14.4 × 14.4 m | 10,418 |
| 14.4 × 16.2 m | 9,937 |
| 16.2 × 14.4 m | 9,681 |
| 18.0 × 12.6 m | 9,459 |
| 19.8 × 10.8 m | 9,428 |
| 19.8 × 12.6 m | 9,334 |
| 18.0 × 14.4 m | 9,104 |
| 16.2 × 16.2 m | 9,044 |
| 19.8 × 14.4 m | 8,775 |
| 18.0 × 16.2 m | 8,730 |
| 19.8 × 16.2 m | 8,378 |
| 12.6 × 9.0 m | 13 |
| 10.8 × 9.0 m | 11 |
| 9.0 × 10.8 m | 11 |
| 9.0 × 9.0 m | 7 |
| 16.2 × 9.0 m | 4 |
| 9.0 × 12.6 m | 2 |
| 14.4 × 19.8 m | 1 |
| 9.0 × 14.4 m | 1 |
| 10.8 × 18.0 m | 1 |

Generated sectors contain 3,308,407 harvestable nodes, 32,561 vehicle seeds, 132,514 container seeds and 74,473 fixture seeds. City-block interiors materialize on approach and are excluded from those seed counts. 392 land-centred sectors contained no local props, nodes, fixtures, vehicles, containers or streets. Fixed highways, waterways and terrain are global features excluded from that last count.

4,498 sectors contain at least one building. Of 14,590 land-centred sectors, 2.7% lack the local contents counted above. The dominant massing accounts for 5.1% of all placements. This coarse grouping excludes interiors. Run the diversity survey for room graphs and openings.

## Spatial sample of interiors

Within each 8 × 8 sector square, the census checks the first city block of every family and every authored plan in the sector at offset (4, 4). Of 171 actual placed plans, 171 passed the validator, including 139 multi-storey plans. The room graphs connect 2,778 of 2,778 rooms to an entrance. 171 plans contain fixtures or dressing. This systematic sample complements the named-POI survey.

![Population by 512 m sector](population.png)

North is up. Ochre pixels contain buildings, with red intensity increasing with their count. Green increases with harvestable-node density. Blue marks water at the sector centre. The accompanying coverage survey tests routes and a bounded sample of interior room graphs. This census measures generation and repetition; it does not certify navigation or visibility in every placement.
