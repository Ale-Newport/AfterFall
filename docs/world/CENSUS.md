# Whole-basin generation census

Seed 20261107, world version 3. The production chunk source generated all 16,384 sectors offline. Four workers read the same regional plan. Sector contents were counted and discarded. The player continues to stream only its surroundings.

| Building family | Placements |
|---|---:|
| city_semi | 527,961 |
| city_midrise | 217,687 |
| city_terrace | 215,060 |
| house | 48,768 |
| shop | 8,972 |
| city_shed | 7,733 |
| city_tower | 5,540 |
| city_church | 3,828 |
| clinic | 2,248 |
| flats | 1,147 |
| warehouse | 702 |
| garage | 452 |
| supermarket | 81 |
| shack | 38 |
| station | 23 |
| barn | 13 |
| apartments | 3 |

The generator placed 1,040,256 buildings with an enterable representation, including 967,398 multi-storey placements and 2,860,898 floors. Each placement counts once, including terraces containing several units. Footprint, family and floor count distinguish 1,720 combinations. The commonest is city_semi, 10.8 × 9.0 m, 2 floors, repeated 527,961 times. Colours, names and seeds do not contribute to this measure.

Generated sectors contain 3,320,779 harvestable nodes, 34,034 vehicle seeds, 159,103 container seeds and 74,857 fixture seeds. City-block interiors materialize on approach and are excluded from those seed counts. 392 land-centred sectors contained no local props, nodes, fixtures, vehicles, containers or streets. Fixed highways, waterways and terrain are global features excluded from that last count.

4,451 sectors contain at least one building. Of 14,590 land-centred sectors, 2.7% lack the local contents counted above. The dominant massing accounts for 50.8% of all placements. The requested architectural-diversity criterion fails on this measure.

## Spatial sample of interiors

Within each 8 × 8 sector square, the census checks the first city block of every family and every authored plan in the sector at offset (4, 4). Of 129 actual placed plans, 129 passed the validator, including 96 multi-storey plans. The room graphs connect 2,024 of 2,024 rooms to an entrance. 129 plans contain fixtures or dressing. This systematic sample complements the named-POI survey.

![Population by 512 m sector](population.png)

North is up. Ochre pixels contain buildings, with red intensity increasing with their count. Green increases with harvestable-node density. Blue marks water at the sector centre. The accompanying coverage survey tests routes and a bounded sample of interior room graphs. This census measures generation and repetition; it does not certify navigation or visibility in every placement.
