# Kesselmouth streets and districts

`BasinWorld.City` lays streets on warped axes, grades density by district and fits frontage rows inside each block. Shops occur on busier streets, sheds concentrate near the docks, and semis have deeper setbacks and gaps between houses. The near building and the skyline take their shape from the same footprint.

Local paved avenues are 12 m wide and have 2.8 m pavement strips. Residential streets are 8 m wide and have 1.8 m strips. Terrain painting uses the existing road coordinates, so the carriageway and its borders follow the same surface as the wheel colliders. Kerbs, road markings and litter lie on top of it ([street surface](#street-surface)). Bins, benches, bus shelters and lamps use the street orientation. This pass preserves parcel positions, generated vehicles and container keys.

A trip through the named districts still shows repeated window grids and long stretches with little frontage detail. The tour’s stop labelled Aldwater faces a building, so that image cannot establish riverbank quality. [Gameplay photographs](../media/reconstruction/basin-tour.jpg) · [Street material](../integrations/MATERIAL_MAKER.md)

Cedar Rise uses independent frontage and depth profiles for its residential rows in new saves. Four sampled sectors produced multiple widths capable of two occupied homes. The domain regression validates both sets of doors and stairs and restores the original small-parcel layout for existing games.

## Street surface

The terrain paints only asphalt and paving. Everything finer comes from `StreetPlan` (Domain), a pure function of the roads that touch a chunk:

- `StreetEdge` is the one outline of the kerbed carriageways: the union of the streets with rounded corners. `WorldBuilder.PaintRoad` and the kerb stones both read it, so paint and kerb cannot drift apart. A paved edge falls from full to nothing in a straight line over most of a texel on either side (`StreetEdge.Rim`): the ground's texels are a metre wide on the coast, and a sharper edge would come out as steps. The noise that frays the borders between kinds of earth never reaches over a paved edge.
- `LeftoverGround` paves what is left over between the paving of the lots (`PavedLot`) and the pavements: a strip or wedge under 3.6 m across, or a patch shut in by three of them. It goes by the surfaces near a point alone, so it is the same on both sides of a chunk border. Two surfaces that lie the same way (lots in a row, the halves of a bend) have nothing between them, and a real lawn stays. So does a dirt track or a railway that runs through.
- Kerbs follow that outline, drop for crossings and paths, lie flat across drives and stop where a road without kerbs carries on.
- Markings are flat quads: zebra crossings, stop and give-way lines, centre dashes, edge lines, kerbside bays (never where moving traffic runs), lane arrows that show only turns the junction has, car park bays and hatched loading yards.
- Traffic lights stand where at least one street with pavements comes in, for every road of five metres and more, so a main road without pavements has them only where it meets the town. People on foot have lights where they cross a street with pavements. In the country and where only lanes meet there are none: drivers stop, take turns of four seconds and let the survivor's car go first (`StreetTraffic.Mains.cs`). Stop lines are painted on every road of five metres and more. `StreetTraffic.District.Heads` holds the lights that stand, `Approaches` every road that comes in and `Posts` all that stands at a crossing.
- Wear follows: patches (not on narrow lanes without kerbs), sealed cracks, manholes, drains, oil, tyre marks before stop lines, tree squares, leaves and litter.

Chance is seeded by place, so a street that crosses a chunk border is dressed the same from both sides. `StreetMesher` turns a plan into one flat mesh and one kerb mesh per 128 m cell on a worker thread, and `StreetViews` streams them within 440 m. All of it shares one generated sheet (`StreetAtlas`) and the `Afterfall/Street` shader, which fades litter at 72 m, covers and patches at 110 m and paint at 440 m. There are no colliders: driving and navigation do not change. Preview a chunk without Unity with `dotnet run -c Release --project tools/dotnet/ArtPreview -- street-surface <outdir>`.

Street trees (`StreetTrees`) are not objects either. Four shapes with three levels of detail are drawn as instances: bark on the surface shader, crowns of leaf sprays (`LeafAtlas`) on `Afterfall/Foliage`, both bending with the same wind. The trees of the countryside have models of their own ([woodland](WOODLAND.md)).

## Wet ground

`GroundWetness` (Domain) follows the weather while playing: heavy rain soaks dry ground in about 90 seconds, sunshine dries it in about eight minutes and a night takes far longer. It is not saved; a loaded game starts from the rain falling then. `WetStreets` publishes it as `_AfterfallWet` and `_AfterfallPuddles`. `AfterfallWet.hlsl` darkens and polishes whatever faces the sky and fills hollows on asphalt and paving. A 128 m map of roof heights around the camera, cast on worker threads, keeps rooms, porches and the cabin of the survivor's car dry. The falling rain reads it as well (`Rain.shader`): a streak shows only where all of it is above the roofs round it, so that from a dry room one sees it through the windows. While the map does not have the roof over the survivor (cast while the game was still loading), no rain is drawn and the map is soon cast again. Puddles mirror the sky from its reflection probe, which is taken again when the sun, the clouds or the glow of the city change; where a wall stands in the way of the mirrored ray, found on the same map, they show the light on a plain wall instead, by day with rows of dark windows. After dark nobody knows there which windows are lit, so none is drawn: lit ones show only where the picture of the frame before has them. Smooth surfaces (paint, glass) get a gloss in the rain, rough ones and plants only darken. The clothes, skin and hair of whoever stands in the open get wet in the same way (`AfterfallCharacter.shader`). `CloudShadows` and `GroundMist` belong to the same weather: a drifting light cookie on the sun and, when the night is cloudy, on the moon, and mist on low ground at dawn, dusk and after rain.

## The city after dark

`CityLights` publishes the hour, the night and the mains; windows, lamps, signs and signals follow them. `StreetLightPool` hands 26 real lights (12 on Medium, none on Low) to the lamps nearest to the camera. Everything else a lit city does is in `CityNight`, which has five parts. All but the light of the fires is multiplied by the mains of the place:

- **The light in the streets** (`StreetField`). `StreetLightMap` is a map of 1024 m around the camera with a cell every two metres: how much light of street lamps, evening shops, day shops and those open all night reaches it, from which side and height, and in which colour: shops and lit signs tint the pavement before them. `StreetLight.Build` works it out on a worker (about 30 ms) from the lamps of the chunks that stand and the footprints of the buildings, which throw shadows; what falls on the ground and the fronts is then spread twice for the light they send back. The result depends on the place alone, so a new map does not show when it replaces the one before. `AfterfallStreetLight.hlsl` adds it to the ambient light of everything solid: fronts, pavement, trees, cars, people and blood. Rooms have their own light. A front beyond the map gets a plain warm foot. The same map knows how much of the sky the houses leave to a place, so an alley also has less of the night's own light than a street.
- **The glow in the sky** (`CitySkyGlow`). `BasinWorld.GlowSources` lists where people live on the coast, by chunk, from the survey, without generating a chunk. `SkyGlow` turns them, each with its mains, into a ring of 32 sides: light low over the land and light overhead, weaker with distance, stronger under clouds and in rain. It lies on the sky, the haze, the mist and the water alike (on Low, which draws no air, on the pipeline's fog: `AfterfallMixFog` gives it the glow of the side it lies on, for everything solid) and on the undersides of clouds, drowns the faint stars, and lifts the ambient light a little inside the city only. Under clouds it drowns what they leave of the moon there, which would glint blue in the wet street. Among street lamps the moon's shadows are filled (`NightStreets.MoonAmong`), so that no hard edge of moonlight cuts across a lit wall; the street stays as bright on the whole.
- **Wet ground** (`WetMirrors`). Up to 14 lamps, shop fronts, signs, signals and fires (12 on Medium, 24 on Ultra, none on Low), chosen by how bright they are in the picture and whether the houses let them be seen, are mirrored on asphalt and paving as long streaks. A streak runs straight towards the eye, so `MirrorSides` sorts them by the side of the camera they stand on and a piece of the street asks only the few behind it. A lamp, a signal or a fire is a point with a strength in candela. The windows and the sign of a shop are surfaces with a brightness and their own width (two bays or one, `StreetLamp.Half`): the film shows the share of them that it mirrors at that place, spread over their height (`WetStreak`), so the pavement never outshines the shop. Where that is a shop within a few metres, the film takes no second highlight from its real lamp. The tour compares both. The light of the street farther along the mirrored ray adds a sheen from the street map, on every quality and a little weaker on dry asphalt too, which shines at a flat angle as well. On the sea a second pass of `CityGlow.shader` draws the lamps of the shore as torn streaks; it is on only near the coast, and not on Low.
- **Burning houses** (`BlazeField`). Each fire has a map of 128 m (`BlazeMap`) of what its light reaches past the houses around it, for up to four fires near the camera, with or without mains. A real light of short reach stands before the burning front only, since it casts no shadows.
- **The eye** (`NightStreets.Eye`, through `RoomLighting.Adapt`). Under lamps it closes by up to 0.42 stops within a second or two, in a dark alley beside them it opens by up to 0.22 in several, and hardly at all under a closed cloud, which hides the moon. A burning house counts as light like a lamp. How much light there is within 60 m decides whether it acts at all: outside the city, and in one without power, the night is as dark as it was. `NightStreets.Colour` gives some colour back to the night's grey grade under lamps. When the moon stands high, from about half past nine to half past three, it would light the streets like a dull day: among burning lamps the moon, the light of the sky and the sky itself are then held back (`NightStreets.HighMoon`, `Late`), and the eye opens less. The country, a city without power and one after the fall keep all of the moon.

`CityNight.Shown` switches all of it off for a comparison; the tour scene `citynight` uses it.

## Signals, ends and ways in

The three lenses of all signals and of the signs for people on foot share one set of materials (`SignalLenses`). Their light (`SignalColours`) is chosen for the film curve of the finished picture, which bends anything too bright towards white, and it does not grow with an eye that opens at night. `PictureModel` in the tests works the picture out on the processor. Junctions less than 36 m apart turn green together as far as the turns of their arms allow (`StreetTraffic.Agree`), those beside the middle junction of Northbridge with that one; all others keep the clock their place gives them.

A lane that stops on the beach is closed by a row of concrete blocks with a red and white board (`BasinWorld.LaneEnds`); the two ends where local cars turn round stay open. The strip of asphalt from the street to a house is planned from the middle of the front, and laid to the door nearest the middle that no tree or lamp stands before (`BasinWorld.LayWaysIn`, `RoadPath.Laid`). Where slabs lead to the doors through a front garden there is none.

What the picture is too coarse for is faded in the shaders: the ribs of corrugated sheet below about four pixels each (`_Ribs`), and the contrast of a kerb whose face is hardly a line any more.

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

## Settlement comparisons

[Twenty-four views at one scale](../media/reconstruction/centres-r2.jpg) · [Reproduce the measurements](../../tools/geography/README.md#settlement-comparisons)

World 3 revision 2, seed 20261107. Each square covers 16 hectares centred on a named point. Include a placement when its centre is in the square. Count an entire terrace once. Sum the widths times depths of all included envelopes, including overlaps. Multiply by floor counts for estimated gross floor area. This includes corridors and ignores cutouts. It is unsuitable for estimating residential capacity. The roles below describe the regional plan. They do not establish that every service operates.

| Centre | Role | Buildings | Per ha | Footprint m² | Floor area m² | Tallest in floors |
|---|---|---:|---:|---:|---:|---:|
| Kesselmouth | Metropolitan core | 45 | 2.81 | 17,460 | 661,517 | 60 |
| Old Quarter | Historic centre | 46 | 2.88 | 17,114 | 729,580 | 59 |
| Docklands | Port and industry | 115 | 7.19 | 30,831 | 77,050 | 3 |
| Weavers Cross | Street retail and flats | 66 | 4.13 | 21,494 | 79,360 | 7 |
| Millbrook | Legacy settlement | 10 | 0.63 | 710 | 1,094 | 3 |
| Ashford | River crossing | 101 | 6.31 | 6,078 | 6,462 | 3 |
| Eastgate District | Industry | 121 | 7.56 | 15,838 | 16,222 | 3 |
| Pinecrest | Legacy village | 10 | 0.63 | 472 | 472 | 1 |
| Harrowgate | Market and repair | 40 | 2.50 | 2,786 | 2,786 | 1 |
| Kingsmoor | Lakes road junction | 142 | 8.88 | 21,111 | 39,608 | 2 |
| Stonebridge | Foothill junction | 14 | 0.88 | 842 | 842 | 1 |
| Ashby Cross | Crossroads | 104 | 6.50 | 17,369 | 35,629 | 4 |
| Oxley | Agriculture | 14 | 0.88 | 1,064 | 1,064 | 1 |
| High Tor | Upland farms | 8 | 0.50 | 564 | 564 | 1 |
| Cragholm | Mountain valley | 14 | 0.88 | 1,048 | 1,048 | 1 |
| Redrock | Outpost | 8 | 0.50 | 674 | 674 | 1 |
| Dunmere | Lakeside services | 17 | 1.06 | 1,228 | 1,228 | 1 |
| Gullhaven | Fishing | 14 | 0.88 | 912 | 912 | 1 |
| Saltcombe | Harbour | 17 | 1.06 | 1,238 | 1,238 | 1 |
| Fenwick | Estuary hamlet | 124 | 7.75 | 20,717 | 41,667 | 4 |
| Holly Green | Village infill | 57 | 3.56 | 16,316 | 63,490 | 7 |
| Westford Civic Square | Civic and health | 70 | 4.38 | 21,966 | 80,127 | 7 |
| Briar Depot | Workshops | 62 | 3.88 | 18,950 | 66,169 | 6 |
| Kessel Regional Airfield | Regional aviation | 34 | 2.13 | 10,808 | 25,407 | 5 |

The city extends into the samples around Kingsmoor, Ashby Cross and Fenwick. All three exceed the separate settlement budgets. For example, Fenwick targets eight lots but its window includes 124 buildings. Reserve settlement edges across neighbouring sectors in a future content revision. Old Quarter still resembles the metropolitan core in height and massing. Four new districts use similar frontages. The airfield window includes nearby city blocks beyond its five designated buildings. The narrow windows exclude the outskirts of larger centres. Neither these counts nor the service budgets describe an actual NPC population.

Cartography © [OpenStreetMap contributors](https://www.openstreetmap.org/copyright), [Overture Maps Foundation](https://docs.overturemaps.org/attribution/) and Microsoft ML Buildings. [ODbL 1.0](https://opendatacommons.org/licenses/odbl/1-0/).
