# Placed plans, seed 20261107, parcel revision 3

## Presentation check in sector 81,95

The December 17 Mac player resolved 319 semi-detached blocks in this sector through `BuildingPlans.PlaceCityBlock`. Their former (facade, variant tint) keys produced eight combinations. The current material and base-colour pairs give sixteen finishes. Including the joinery colour and window treatment gives 229 combinations. Each live plan resolved to the same style as the merged block at that address. These are presentation choices within the same family. Repeated geometry, repeated combinations and identical room graphs remain possible. Use the [access tour](../TESTING.md#december-17-cottage-access-and-streaming-checks) to repeat the count outside the performance sample.

## Structural survey

Sampled 494 sectors at stride six from (1,1), plus imported and civic districts included in that total. Validated 28140 of 28140 plans. Excluded 0 failures from all signature counts. The legacy prop shells are outside this sample. Each placement counts once regardless of the number of dwellings.

Distinct footprints 169, interiors 10161, facades 6310, combined 11730.

Geometry uses 1.8 m bins in the local frame. Room bounds and floor label graph vertices. Sorted links distinguish street, door, open and stair connections. Include lift, stair runs, height, floors, roof form and exterior openings. Choose the least digest over all quarter turns. Exclude IDs, labels, materials, furnishings, seeds and global poses. These are lower bounds on placed designs in the sample. They do not certify physical traversal.

Largest sampled building has 1368 rooms, `cb|city_tower|40622_28508|37.8|217|28.8|7|3`.

## Most common combined designs

- 602 placements including `cb|city_semi|22004_25344|10.8|7.8|10.8|6|3`
- 514 placements including `cb|city_semi|22020_28663|12.6|7.8|10.8|1|3`
- 504 placements including `cb|city_semi|22029_25374|14.4|7.8|10.8|1|3`
- 470 placements including `cb|city_semi|22039_34717|16.2|7.8|10.8|7|3`
- 425 placements including `cb|city_semi|22026_25470|18|7.8|10.8|5|3`
- 394 placements including `cb|city_semi|22023_25340|21.6|7.8|10.8|6|3`
- 387 placements including `cb|city_semi|22041_34482|19.8|7.8|10.8|1|3`
- 219 placements including `cb|city_semi|22052_34584|12.6|7.8|12.6|2|3`
- 215 placements including `cb|city_semi|21973_34490|10.8|7.8|14.4|0|3`
- 214 placements including `cb|city_semi|22002_34591|10.8|7.8|12.6|4|3`

## Distribution without facade finishes

The same 494 owner sectors in revision 2 yielded 22,871 valid plans, 137 footprints, 2,383 interior signatures and 2,638 combined signatures. These are counts in the stated samples. The samples have different placement totals.

28140 addresses, 0 failures, 10652 footprint / layout pairs

| Placements per pair | Pairs | Placements |
|---|---:|---:|
| 1 | 9,020 | 9,020 |
| 2–5 | 1,074 | 2,999 |
| 6–20 | 374 | 3,712 |
| 21–100 | 165 | 7,331 |
| 101–500 | 15 | 2,895 |
| 501–602 | 4 | 2,183 |

| Family | Pairs in family | Placements |
|---|---:|---:|
| city_church | 24 | 114 |
| city_midrise | 6,371 | 8,174 |
| city_semi | 607 | 12,303 |
| city_shed | 105 | 292 |
| city_terrace | 3,311 | 6,942 |
| city_tower | 272 | 276 |
| other plans | 5 | 39 |

The 9,020 singletons occur once within the sample. A singleton may recur in an unsampled sector. The 10,652 structural pairs include the repeated pairs once. Neither the address nor the household label contributes an extra design. The same structural pair can occur in multiple families.

## Whole-world furniture inspection

For seed 20261107, the full run expanded all 998,841 city plans in 16,384 sectors. All had fitted rooms. RoomInspection checked 24,850,207 rooms with assigned uses and returned zero issues. An additional 6,815,915 circulation records are listed separately. Each room is counted once, regardless of its number of fixtures or occupants. The run took 997.7 seconds with four workers on the development machine under concurrent load. This is an offline generation measurement. It does not measure the player frame budget or verify travel through every door. See the [interior report](INTERIOR_GENERATION.md) for the other 59,034 buildings and exclusions.

## Furniture samples

RoomInspection checked 737,871 rooms from 28,101 city plans. The other 39 plans in the diversity sample were authored regional plans. Separate counts for circulation appear below. The audit found no stationary clearance or required-equipment errors in its scope. The [inspection notes](INTERIOR_GENERATION.md) explain exemptions, room-specific requirements and how to rerun the audit.

The same furniture check also ran on two additional seeds. These are independent generated buildings per seed. Repeated designs and locations can appear in each sample.

| Seed | City plans with inspected rooms | Rooms | Findings |
|---|---:|---:|---:|
| 20261107 | 28,101 | 737,871 | 0 |
| 737 | 29,431 | 701,634 | 0 |
| 47317 | 27,142 | 634,040 | 0 |

The sample is a subset of the full run. Both columns below refer to 20261107.

| Function | Sample | Whole world |
|---|---:|---:|
| Circulation concourse | 8 | 8 |
| Circulation corridor | 36,582 | 1,179,789 |
| Circulation hall | 98,333 | 3,365,497 |
| Circulation landing | 64,735 | 2,270,621 |
| bathroom | 202,609 | 6,701,818 |
| bedroom | 187,711 | 6,484,680 |
| café | 1,324 | 46,757 |
| front room | 42,203 | 1,491,555 |
| hotel room | 24,486 | 538,164 |
| kitchen-diner | 42,203 | 1,491,555 |
| living kitchen | 133,833 | 4,598,576 |
| lobby | 279 | 7,343 |
| main bedroom | 42,203 | 1,491,555 |
| nave | 114 | 4,042 |
| office | 15,225 | 392,729 |
| shop | 3,197 | 111,287 |
| studio | 2,087 | 73,523 |
| study | 28,876 | 1,016,752 |
| suite | 192 | 192 |
| utility | 11,037 | 389,172 |
| warehouse | 292 | 10,507 |
