# Whole-basin generation census

Seed 20261107, world version 3, parcel revision 3. The production chunk source generated all 16,384 sectors offline. Four workers read the same regional plan. Sector contents were counted and discarded. The player continues to stream only its surroundings.

| Building family | Placements |
|---|---:|
| city_semi | 451,182 |
| city_midrise | 288,085 |
| city_terrace | 237,685 |
| shop | 30,661 |
| house | 20,528 |
| city_shed | 10,507 |
| city_tower | 7,340 |
| clinic | 5,501 |
| city_church | 4,042 |
| flats | 1,147 |
| warehouse | 558 |
| garage | 357 |
| supermarket | 205 |
| shack | 36 |
| station | 23 |
| barn | 15 |
| apartments | 3 |

The generator placed 1,057,875 building placements, including 985,442 multi-storey placements and 3,538,759 floors. Each placement counts once, including terraces containing several units. Footprint, family and floor count distinguish 3,594 combinations. The commonest is shop, 10.0 × 7.0 m, 1 floors, repeated 30,661 times. Colours, names and seeds do not contribute to this measure.

| Suburban footprint (width × depth) | Placements |
|---|---:|
| 10.8 × 10.8 m | 23,534 |
| 10.8 × 12.6 m | 19,896 |
| 12.6 × 10.8 m | 19,862 |
| 14.4 × 10.8 m | 18,949 |
| 10.8 × 14.4 m | 18,186 |
| 12.6 × 12.6 m | 17,657 |
| 14.4 × 12.6 m | 17,191 |
| 16.2 × 10.8 m | 17,170 |
| 12.6 × 14.4 m | 16,918 |
| 10.8 × 16.2 m | 16,557 |
| 14.4 × 14.4 m | 16,237 |
| 18.0 × 10.8 m | 16,090 |
| 12.6 × 16.2 m | 15,914 |
| 16.2 × 14.4 m | 15,910 |
| 16.2 × 12.6 m | 15,880 |
| 14.4 × 16.2 m | 15,459 |
| 18.0 × 14.4 m | 15,132 |
| 18.0 × 12.6 m | 15,057 |
| 16.2 × 16.2 m | 14,761 |
| 18.0 × 16.2 m | 14,367 |
| 19.8 × 10.8 m | 14,323 |
| 19.8 × 12.6 m | 14,092 |
| 19.8 × 14.4 m | 14,067 |
| 21.6 × 10.8 m | 14,019 |
| 19.8 × 16.2 m | 13,823 |
| 21.6 × 12.6 m | 13,484 |
| 21.6 × 16.2 m | 13,324 |
| 21.6 × 14.4 m | 13,262 |
| 12.6 × 9.0 m | 13 |
| 10.8 × 9.0 m | 11 |
| 9.0 × 10.8 m | 11 |
| 14.4 × 9.0 m | 10 |
| 9.0 × 9.0 m | 7 |
| 16.2 × 9.0 m | 4 |
| 9.0 × 12.6 m | 2 |
| 14.4 × 19.8 m | 1 |
| 9.0 × 14.4 m | 1 |
| 10.8 × 18.0 m | 1 |

The census counted 3,243,597 harvestable nodes and 33,837 vehicle seeds. The inventory pass changed the fittings in small standalone shells after the placement census. Container totals from that earlier pass are omitted. The city plan population is deferred until a building is approached. There were 394 land-centred sectors without local props, nodes, fixtures, vehicles, containers or streets. Fixed highways, waterways and terrain are global features.

4,491 sectors contain at least one building. Of 14,590 land-centred sectors, 2.7% lack the local contents counted above. The dominant massing accounts for 2.9% of all placements. This coarse grouping excludes interiors. Run the diversity survey for room graphs and openings.

## Separate interior measurements

The [structural report](DIVERSITY.md) uses a stride of six sectors and adds the district owners. The [coverage survey](COVERAGE.md) samples plan graphs at points of interest. Neither table multiplies the number of buildings by the number of flats. A floor in the census is one storey in a physical placement.

![Population by 512 m sector](population.png)

North is up. Ochre pixels contain buildings, with red intensity increasing with their count. Green increases with harvestable-node density. Blue marks water at the sector centre. The accompanying coverage survey tests routes and a bounded sample of interior room graphs. This census measures generation and repetition; it does not certify navigation or visibility in every placement.
