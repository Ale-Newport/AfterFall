# Building generation

## Revision 3

New games use `basin3.3/plan3/catalogue3/yorkshire-20261118-v1/cottages1`. The previous revision-three package retains its original cottage partitions, fixtures and footpaths even in sectors loaded for the first time. Both tags are explicit in the save mapper. Unknown packages are rejected. Revisions zero through two retain their own generation branches. The current city plan key ends in `|3`. Warped Kesselmouth grid blocks use their metre cell for the coordinates in that key. The mesh, terrain, physics and map still use the unrounded centre. The fixed districts and imported frontages retain their own coordinates. This reduces seed changes near centimetre boundaries across runtimes. Points very close to a half-metre boundary still require cross-platform testing. Both reconstruction from a key and location by the inspector validate the format. The current save envelope still stores the selected basin contract.

In the generated grid, one field coordinate has one solver start independent of the asking sector. A street edge is a pair of line segments. A parcel must clear the inward half-planes of both, including the station and split-lane exclusions. A separating-axis test then checks previously reserved oriented plots in the same development. The principal street gets its corner first. The second street can use the remaining frontage. Empty frontage remains empty when no admissible width and depth fit. Mixed-use rows reserve all three shapes before publishing any. Kesselmouth's small retail units and cottages replace a subset of reserved building sites with a smaller footprint, keeping the street edge fixed.

At the low-density fringe a block supplies a missing north or east street when the next block has no owner. Imported parcel paths start outside the facade along its normal to account for the round end of the pavement brush. The generator preserves the imported access endpoint. The map diagnostic uses the plan origin and the actual snapped footprint instead of the parcel dimensions.

The released footpath revision also treats a wet midpoint between dry grid junctions as a pair of riverbanks. Each walk follows the warped street towards its bend, samples at intervals of at most one metre with a two-metre water margin and stops before the first wet sample. Walks shorter than four metres are omitted. The two banks remain separate. Millbrook Apartments gets an authored path to the south and a connection to the highway. The paths have pedestrian classification and do not add shortcuts to the fixed vehicle graph.

The presentation layer derives finish, joinery and roof treatment from the same address cell for the skyline, merged sector and live plan. Close floors use the masonry component of the facade texture. Actual openings supply the glazing. The tiled window grid is reserved for unbuilt floors and merged blocks. Joinery, lintels, shutter slats, Juliet guards, address boards, door panels and tower crowns vary without extra plan IDs or inventory keys.

See the [reconstruction ledger](WORLD_MASTER_PLAN.md) for limits and [cartography tools](../../tools/geography/README.md) for a repeatable independent screen.

## Earlier revisions

`BuildingPlans.ShapeOf` resolves a city parcel's size, floor count, facade and roof family before a full plan exists. Terraces have a slate gable and suburban semis a tiled hip. The semi’s frontage can carry a plain hip, a cross gable on either side, or a pair spanning both dwellings. Gable vents and paired chimney pots use the existing material batches. The skyline uses the same ridge geometry. Nearby roofs include masonry chimney stacks. Commercial and tall blocks retain flat roofs and plant. Generated plan IDs continue to encode the original kind, position, dimensions and variant.

`BuildingPlanValidator.Check` in the domain checks openings, room connectivity, stairs, clearance and fittings. Run the EditMode suite to exercise generated archetypes, and use ArtPreview's survey to check placed samples at a named seed. Window appearance, roof slopes and NavMesh baking also need player verification. The census counts massing by dimensions and floor count separately from colour. [Survey](COVERAGE.md) · [Interior generation](INTERIOR_GENERATION.md)

## Residential parcels in Cedar Rise

New basin games persist parcel revision 1. Each residential street edge draws one of four frontage and depth profiles inside its available block. The wider profiles admit two dwellings with a party wall, separately keyed street doors, and separate stairs. Widths snap to half-bays so that walls, windows and floor plans use the same grid. Older saves lack the revision field and continue to use revision 0 for every sector, including sectors visited for the first time after loading. The generator placed 121,775 narrow buildings and 282,103 wide pairs at seed 20261107. At two front doors per pair that gives 685,981 street entrances across this building family. The original 527,961 narrow buildings each had one. These are counts from the parcel and plan rules. The save and new-game regression samples the same four Cedar Rise sectors in both revisions.

To regenerate the original layout report, pass `0` after the seed to ArtPreview's `census` or `survey` command. The default uses the current revision.

## Revision two programmes

A city block variant carries a Programme above the original four bits. ShapeOf still supplies the dimensions of the outer shell. BuildingPlans.Programme assigns departments per floor on both sides of the core. Interior walls, doors, stairs, floor holes, containers and dressing feed the regular city floor builder. Ground-floor retail and flats use the same two-stage interior streaming as conventional city housing.

The [diversity report](DIVERSITY.md) counts real placements from the production generator. Its geometric graph labels deliberately omit room names. Repetition remains common, especially in suburban rows. A Schedule assigns the purposes of a limited set of layouts. A room label alone does not imply an implemented shop service or an NPC. The full hospital, custody, appliance bay, loading, control and support functions still require individual gameplay checks. Shells are rectangular. Connected non-rectangular wings, basements and attic programmes remain open.

## Structural frequency in the regional sample

[Revision 2 sample](DIVERSITY.md), seed 20261107. After the [diversity export](WORLD_MASTER_PLAN.md#inspect-the-eleven-new-districts) run `python3 tools/geography/cartography/frequencies.py Logs/astra-survey`. The resulting frequency.csv contains every pair, its count and a placed example. Exclude failed plans and reject duplicate IDs. Group by sorted footprint dimensions and the canonical floor-labelled room and circulation graph, including stair runs and lift presence. This ignores facade and roof differences. The 1.8 m grid tolerates variation within a bin. Two measurements on opposite sides of a rounding boundary can still produce different signatures.

The 22,871 valid placements yield 2,577 pairs, compared with 2,638 signatures when including massing and exterior openings. Each pair can occur in multiple families. The last frequency bin ends at the largest observed count.

| Placements per pair | Pairs | Placements |
|---|---:|---:|
| 1 | 2,056 | 2,056 |
| 2–5 | 281 | 699 |
| 6–20 | 101 | 1,169 |
| 21–100 | 99 | 3,838 |
| 101–500 | 32 | 9,239 |
| 501–1118 | 8 | 5,870 |

| Family | Pairs in family | Placements |
|---|---:|---:|
| city_church | 1 | 114 |
| city_midrise | 2,155 | 6,363 |
| city_semi | 61 | 9,877 |
| city_shed | 92 | 234 |
| city_terrace | 48 | 6,025 |
| city_tower | 215 | 223 |
| other plans | 6 | 35 |

Eight designs account for 5,870 placements. The most frequent occurs 1,118 times, including `cb|city_semi|21976.68_34495.55|11|6.6|10.9|5`. One rectangular church design covers all 114 sampled churches. Much of the variety comes from the apartment blocks. The pair count exceeds 2,000 in this sample, but it cannot prove complete family coverage, furnishing quality, distinct households or individualisation of 10,000 buildings. Legacy house props are outside this validation.
