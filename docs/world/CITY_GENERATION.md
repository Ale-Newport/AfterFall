# Kesselmouth streets and districts

`BasinWorld.City` lays streets on warped axes, grades density by district and fits frontage rows inside each block. Shops occur on busier streets, sheds concentrate near the docks, and semis have deeper setbacks and gaps between houses. The near building and the skyline take their shape from the same footprint.

Local paved avenues are 12 m wide and have 2.8 m pavement strips. Residential streets are 8 m wide and have 1.8 m strips. Terrain painting uses the existing road coordinates, so the carriageway and its borders follow the same surface as the wheel colliders. Arterial centre dashes and transverse pedestrian crossing stripes occupy the same terrain paint as the road and thin out with worn pavement. Bins, benches, bus shelters and lamps use the street orientation. This pass preserves parcel positions, generated vehicles and container keys.

A trip through the named districts still shows repeated window grids and long stretches with little frontage detail. The tour’s stop labelled Aldwater faces a building, so that image cannot establish riverbank quality. [Gameplay photographs](../media/reconstruction/basin-tour.jpg) · [Street material](../integrations/MATERIAL_MAKER.md)

Cedar Rise uses independent frontage and depth profiles for its residential rows in new saves. Four sampled sectors produced multiple widths capable of two occupied homes. The domain regression validates both sets of doors and stairs and restores the original small-parcel layout for existing games.

## Revision two

Kesselmouth receives seven fitted extracts and four designed neighbourhoods. Minster Gate uses Overture building geometry and OSM ground edges. Weavers Cross puts terrace entrances, a shop with housing above and an apartment building on the same pavement. Westford Civic Square concentrates health, education and civic programmes. Briar Depot has workshops and appliance sheds. Kessel Regional Airfield reserves a 350 × 24 m strip, apron, taxiways, terminal, two sheds and a landside road. These are compact fictional sites. The hangars use warehouse interiors. There is no aircraft operation or air traffic simulation.

A further mixed row is eligible on one in four arterial blocks between 0.18 and 0.60 density. The fit needs an edge of at least 87 m, an adjacent edge of at least 82 m and five free samples across the frontage. The row gives three frontages a common setback and keeps a green behind them. The remaining city continues to use warped cells. This does not guarantee polygon clearance at every corner.

| Settlement role | Design catchment | Target lots | First services |
|---|---:|---:|---|
| Harrowgate and Kingsmoor | 3,900 and 3,200 | 40 | Shop, clinic, garage |
| Dunmere and Saltcombe | 950 | 17 | Shop and clinic |
| Other basin villages | 650 | 14 | Shop |
| Hamlets and outpost | 180 | 8 | Local farm or outpost mix |

The catchment drives a placement budget. Actual counts depend on clearance. Rural house doors face a nearby road or the square. The generator tests driveway centre lines against earlier plots, and subsequent plots against driveways. Greater Millbrook keeps its existing generators. This is a planning assumption, not an NPC count or a settlement census.
