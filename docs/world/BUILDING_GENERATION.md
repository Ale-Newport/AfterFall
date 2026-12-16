# Building generation

`BuildingPlans.ShapeOf` resolves a city parcel's size, floor count, facade and roof family before a full plan exists. Terraces have a slate gable and suburban semis a tiled hip. The semi’s frontage can carry a plain hip, a cross gable on either side, or a pair spanning both dwellings. Gable vents and paired chimney pots use the existing material batches. The skyline uses the same ridge geometry. Nearby roofs include masonry chimney stacks. Commercial and tall blocks retain flat roofs and plant. Generated plan IDs continue to encode the original kind, position, dimensions and variant.

`BuildingPlanValidator.Check` in the domain checks openings, room connectivity, stairs, clearance and fittings. Run the EditMode suite to exercise generated archetypes, and use ArtPreview's survey to check placed samples at a named seed. Window appearance, roof slopes and NavMesh baking also need player verification. The census counts massing by dimensions and floor count separately from colour. [Survey](COVERAGE.md) · [Interior generation](INTERIOR_GENERATION.md)

## Residential parcels in Cedar Rise

New basin games persist parcel revision 1. Each residential street edge draws one of four frontage and depth profiles inside its available block. The wider profiles admit two dwellings with a party wall, separately keyed street doors, and separate stairs. Widths snap to half-bays so that walls, windows and floor plans use the same grid. Older saves lack the revision field and continue to use revision 0 for every sector, including sectors visited for the first time after loading. The generator placed 121,775 narrow buildings and 282,103 wide pairs at seed 20261107. At two front doors per pair that gives 685,981 street entrances across this building family. The original 527,961 narrow buildings each had one. These are counts from the parcel and plan rules. The save and new-game regression samples the same four Cedar Rise sectors in both revisions.

To regenerate the original layout report, pass `0` after the seed to ArtPreview's `census` or `survey` command. The default uses the current revision.

## Revision two programmes

A city block variant carries a Programme above the original four bits. ShapeOf still supplies the dimensions of the outer shell. BuildingPlans.Programme assigns departments per floor on both sides of the core. Interior walls, doors, stairs, floor holes, containers and dressing feed the regular city floor builder. Ground-floor retail and flats use the same two-stage interior streaming as conventional city housing.

The [diversity report](DIVERSITY.md) counts real placements from the production generator. Its geometric graph labels deliberately omit room names. Repetition remains common, especially in suburban rows. A Schedule assigns the purposes of a limited set of layouts. A room label alone does not imply an implemented shop service or an NPC. The full hospital, custody, appliance bay, loading, control and support functions still require individual gameplay checks. Shells are rectangular. Connected non-rectangular wings, basements and attic programmes remain open.
