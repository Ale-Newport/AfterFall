# Kessel Basin geography

The coast compiler uses NumPy for all four 8 m masks. The scanline boundaries and stroke widths preserve the previous [raster conventions](https://github.com/python-pillow/Pillow/blob/13.0.0/src/libImaging/Draw.c). Run `Logs/coast/env/bin/python -B tools/geography/coast/verify_packets.py` in the pinned coastal environment to compare all three generated C# files with their published versions without overwriting them. The optional poster and cartography tools use their own environment.

## Coast3 junctions and local traffic

Build the [coast3 export](#northbridge-on-the-hills) with the pinned Python environment. The compiler reads actual public streets, widths, building envelopes, parallel parking, station positions, approaches and the eight existing driving loops. It groups close nodes, reserves crossing landings, joins suitable streets into return routes and projects stop lines onto the arclength of each incoming path. The output contains only compact geometry and control data. The `streets` survey below exercises the live traffic code independently of the atlas.

```sh
dotnet build tools/dotnet/ArtPreview -c Release
dotnet tools/dotnet/ArtPreview/bin/Release/net10.0/ArtPreview.dll hillside Logs/network 20261107
Logs/coast/env/bin/python -B tools/geography/coast/check.py Logs/network/coast.json
Logs/coast/env/bin/python -B tools/geography/coast/junctions.py Logs/network/coast.json Logs/network/baked.cs
cmp Logs/network/baked.cs Assets/_Afterfall/Scripts/Domain/World/CoastSignals.cs
dotnet tools/dotnet/ArtPreview/bin/Release/net10.0/ArtPreview.dll streets Logs/network 20261107
python3 tools/geography/coast/publish.py Logs/network/coast.json Logs/network/view.html
```

After a route change, regenerate the existing lanes first, then the junction packet. Rebuild ArtPreview and repeat the geometry and simulation checks. Local vehicle keys derive from their service origins. Treat removal or relocation of those origins as a save compatibility change.

Choose **Tráfico** and select a town, or open `#trafico=Gullhaven`. Local cars and crossing pedestrians replay four recorded cycles from separate simulation windows. The clock and offsets drive the signal heads. Existing pavement walks and movement at the original central crosswalks have illustrative timing.

## Northbridge street traffic

After the [coast3 survey](#northbridge-on-the-hills), verify the derived driving and pavement paths in the same pinned environment.

```sh
Logs/coast/env/bin/python -B tools/geography/coast/streets.py Logs/height/coast.json Logs/height/NorthbridgeLanes.cs
cmp Logs/height/NorthbridgeLanes.cs Assets/_Afterfall/Scripts/Domain/World/NorthbridgeLanes.cs
```

The script reads the road union and eight city blocks, samples car footprints every third of a metre and checks parked cars, kerb fixtures, approaches and pedestrians. It excludes the exported walkers themselves when regenerating their routes. Omitting the output path updates the runtime table. Rebuild ArtPreview and repeat the survey and clearance checks after a road change.

Use `#trafico` to open the central crossing at normal speed. Use `#semaforos` to jump to the pedestrian phase. Each circuit exports its geometry, car phases, models and paint indices. The atlas replays 192 seconds of the production simulation sampled four times per second, then repeats from the first sample. The four pedestrian routes use the exported kerbs and an illustrative walking speed. The traffic layer draws parked cars in grey. The purple dots use the same path endpoints as the game, with illustrative timing. The viewer has no running simulation of threats or delays. Compare against the gallery's junction and commute captures for actual play. When `before` and `city` contain the same coast3 house and the new player captured the junction, `evidence.py` also bundles `Comparativa.html`. It reveals the original PNGs with a draggable divider. Keep the whole output directory together.

## Northbridge markets

The current coast3 viewer reads ten keyed stalls and ten residents from the same production export. The `#mercado` link zooms to Northbridge Common. Select a striped roof to see the stock category or use the buttons for West Common and the junction. The dashed line indicates the daytime aisle. The street survey also tests the aisle with a 45 cm clearance and the full canopy envelope against buildings and traffic.

Build the survey and pack the map as below. For a same-package comparison in the gallery, put the earlier coast3 neighbourhood run in `before`, the current run in `city`, and keep the matching room, fitting and transport runs alongside them. The 8K and 4K exports show the overall street and parcel maps. The detail layer is available in the interactive viewer.

## Northbridge on the hills

Kessel Coast now selects the coast3 packet for new games. Use the [pinned coastal environment](#kessel-coast-world-version-3). With the archived southern Isle of Man input, the compiler retains the 3,407 existing coastal sites and adds a new version of Northbridge. Its original roads use cubic splines sampled at intervals of up to 33 m along the chord parameter. Junctions are inserted before road routing and the lot planner aligns each frontage with a nearby street. Three gateways join the regional network. The adapted database uses the same ODbL attribution as the original survey.

For a reproducibility check, build in a scratch tree. The service compiler reads the packet relative to the current working directory.

```sh
root="$PWD"
world=Assets/_Afterfall/Scripts/Domain/World
mkdir -p "Logs/height/rebuild/$world"
(
  set -e
  cd Logs/height/rebuild
  "$root/Logs/coast/env/bin/python" -B "$root/tools/geography/coast/compile.py" "$root/tools/geography/coast/south.json.gz" "$world/HillsideGeography.cs" --hillside
  "$root/Logs/coast/env/bin/python" -B "$root/tools/geography/coast/routes.py" --hillside
  cmp "$world/HillsideGeography.cs" "$root/$world/HillsideGeography.cs"
  cmp "$world/HillsideLines.cs" "$root/$world/HillsideLines.cs"
)
dotnet build tools/dotnet/ArtPreview -c Release
dotnet tools/dotnet/ArtPreview/bin/Release/net10.0/ArtPreview.dll hillside Logs/height 20261107
Logs/coast/env/bin/python -B tools/geography/coast/check.py Logs/height/coast.json
python3 tools/geography/coast/publish.py Logs/height/coast.json Builds/Cartografia/Hillside/Northbridge.html Logs/height/rooms/routes.tsv
python3 tools/geography/coast/evidence.py Logs/height Builds/Cartografia/Hillside --northbridge
```

Run the [native checks](../../docs/TESTING.md#kessel-coast-and-native-player) with `Logs/height` as the output root before the last two commands. Omit the TSV argument for a map without physical evidence. Export the 8K overview and the 4K district map next to the HTML before creating the gallery. The street layer shows the planted verges, lighting, street furniture and signals at close zoom. The optional survivor layer reports starting positions. It does not track a running save.

## Northbridge and household plans

Use the [coast environment and snapshot](#kessel-coast-world-version-3) below. The new survey is an adapted database under the same ODbL licence. The Northbridge street plan, parcels, district names, household layouts and programmes are original. The source geography for the rest of the coast comes from the archived Isle of Man extract. No other game's street or building data is required.

From the repository root run the following commands. These commands reproduce the previous coast2 packet for existing saves. The route compiler reads that packet from the production directory. For an independent geography check, use `Logs/metro/rebuild/NorthbridgeGeography.cs` as the compiler output and compare with the production file using `cmp`.

```sh
mkdir -p Logs/metro
Logs/coast/env/bin/python -B tools/geography/coast/compile.py tools/geography/coast/south.json.gz Assets/_Afterfall/Scripts/Domain/World/NorthbridgeGeography.cs --northbridge
Logs/coast/env/bin/python -B tools/geography/coast/routes.py --northbridge
dotnet build tools/dotnet/ArtPreview -c Release
dotnet tools/dotnet/ArtPreview/bin/Release/net10.0/ArtPreview.dll northbridge Logs/metro 20261107
Logs/coast/env/bin/python -B tools/geography/coast/check.py Logs/metro/coast.json
python3 tools/geography/coast/publish.py Logs/metro/coast.json Builds/Cartografia/Northbridge/Northbridge.html
```

For the comparison gallery, collect the neighbourhood, previous neighbourhood, rooms, fittings, fleet and transport runs in `Logs/metro/{city,before,rooms,fit,fleet,trip}` respectively. Include the continuous road test in `Logs/metro/drive` for the driving comparison. Run `python3 tools/geography/coast/evidence.py Logs/metro Builds/Cartografia/Northbridge --northbridge` to package the unedited player screenshots, tour reports and room evidence.

Append `Logs/metro/rooms/routes.tsv` to the last command after running the [native room tour](../../docs/TESTING.md#kessel-coast-and-native-player) with that output directory. Publication with evidence requires one positive route for every room. The offline HTML contains one gzip packet per building from the same plans that spawn in the player. In a browser with DecompressionStream, select **Northbridge**, **Ver vivienda**, or any footprint and **Ver plano amueblado**. Switch floors in the plan and select a furnishing for its name. Blue marks denote windows and ochre lines denote openings. Symbols show local positions and footprints rounded to centimetres. Surface decoration and wall hangings are omitted. The 8K export draws the regional map.

## Kessel Coast, world version 3

Geography © [OpenStreetMap contributors](https://www.openstreetmap.org/copyright), supplied by [Geofabrik](https://download.geofabrik.de/europe/isle-of-man.html). The [snapshot](coast/south.json.gz), the [compiled geography](../../Assets/_Afterfall/Scripts/Domain/World/CoastGeography.cs) and the derived geographic database in exports are available under [ODbL 1.0](https://opendatacommons.org/licenses/odbl/1-0/). The game and offline map keep the attribution visible. Keep the notice when redistributing maps.

The source was Isle of Man, replication 4996 at 2026-12-16T21:21:18Z. The PBF SHA-256 is `9e2db0a1e94967179bff7b5a668e2455a95da6c21a8c9d1c760dca4f43a2fbdd`. The archived subset retains projected geometries, road classes and building types with their way IDs. To extract again from that PBF pass the input file, output CS file and optional output snapshot to `compile.py`. The snapshot SHA-256 is `b6db49f4d9eecc0a1910b3668d5ffa488ddcbe493ed717ef7dac63ae617a66cb`.

Run from the repository root with Python 3.12 and the .NET SDK. The snapshot takes the place of the network download. Use a scratch directory for regenerated source until you intend to introduce a new content contract.

```sh
uv venv --python 3.12 Logs/coast/env
uv pip install --python Logs/coast/env/bin/python -r tools/geography/coast/requirements.txt
Logs/coast/env/bin/python tools/geography/coast/compile.py tools/geography/coast/south.json.gz Logs/coast/rebuilt.cs
cmp Logs/coast/rebuilt.cs Assets/_Afterfall/Scripts/Domain/World/CoastGeography.cs
Logs/coast/env/bin/python tools/geography/coast/routes.py
dotnet run -c Release --project tools/dotnet/ArtPreview -- coast Logs/coast 20261107
Logs/coast/env/bin/python tools/geography/coast/check.py Logs/coast/coast.json
python3 tools/geography/coast/publish.py Logs/coast/coast.json Builds/Cartografia/Costa/Kessel-Coast.html
```

The route compiler reads the committed geography and rewrites `CoastLines.cs`. The bus and rail links span the stations in each mode, using shortest paths on paved roads or rails. Signed indices point to production segments. The departure search checks spacing every half second over a shared 48-minute cycle. Ferry waypoints skirt the headland. The flight connects the two marked pads. The offline viewer interpolates one-second position samples from the game. It does not read a live save. Select a line, click a moving arrow, or pause and change playback speed.

After the [room tour](../../docs/TESTING.md#kessel-coast-and-native-player), optionally append `Logs/coast/rooms/routes.tsv` to the publish command to include the room-by-room evidence. The publisher rejects missing and duplicate room indices or zero-step routes.

The viewer works offline. Choose a locality or dispatch stop, search for a building by row number or plan ID, or enter two space-separated metre coordinates. The 8K button redraws all layers into an 8,192 × 8,192 PNG including the attribution. A 2D canvas of that size needs at least 256 MiB for pixels. A device with a smaller canvas limit can use the interactive map or the pre-rendered file.

The local origin is UTM 30N (384000, 5990500) in EPSG 32630. Both axes use a 0.90 scale. The chosen window ends at 10,240 game metres per axis. The importer clips streets, preserves junctions during simplification and joins nearby components only over land. The retained road and rail networks each form one component. Roads include tracks and service roads. OSM settlement locations anchor fictional names. Port Erin, Port St Mary, Castletown and Ballasalla supply the anchors for Gullhaven, Saltcombe, Kesselmouth and Greater Millbrook. Ronaldsway supplies the runway axes. Platforms, stops, taxiways, two ferry decks and airport approaches are adapted for play.

The fitter starts with OSM building centroids, faces the nearest street and leaves the floor module, an access path and clearance for other lots. It may move a building back or discard a footprint. Public lots have priority. An 8 m field stores five-centimetre height increments and two land-cover bits. Water follows the shoreline and seven inland pond centres. Grades, hill shapes, additional woods, service schedules and parcel programmes are authored for the game. Seed changes affect interiors, paint variants, vehicles and resources. Streets and plot geometry are fixed. The Unity session reads one immutable survey and requests lots by sector. ArtPreview expands the same sectors and plans offline. The viewer consumes the resulting JSON.

## Yorkshire v1

Map data © [OpenStreetMap contributors](https://www.openstreetmap.org/copyright), [Overture Maps Foundation](https://docs.overturemaps.org/attribution/) and Microsoft ML Buildings. The extract database and generated BasinAtlas.Data.cs data are offered under [ODbL 1.0](https://opendatacommons.org/licenses/odbl/1-0/). Keep these credits with maps and exports. The source records list the original datasets, versions, property-level contributions, licenses and confidence where available. No addresses, private household profiles or OSM editor details are needed.

Use CPython 3.12. The game embeds the data in the domain assembly. It makes no network calls and needs no Python installation. Rebuild from all seven checked-in filtered extracts with

```sh
uv venv --python 3.12 /private/tmp/af-geo
uv pip install --python /private/tmp/af-geo/bin/python -r tools/geography/requirements.txt
/private/tmp/af-geo/bin/python tools/geography/compile.py
git diff --exit-code -- tools/geography/report.json Assets/_Afterfall/Scripts/Domain/World/BasinAtlas.Data.cs
```

Only when preparing a **new** package, run the following with a new empty cache and bump the game content contract. OSM live responses change. Regeneration of an existing world always uses the frozen data.

```sh
/private/tmp/af-geo/bin/python tools/geography/fetch.py /private/tmp/astra-source
/private/tmp/af-geo/bin/python tools/geography/compile.py /private/tmp/astra-source
```

[Sources](extracts/sources.json) records dates, WGS84 boxes, release, URL and uncompressed SHA-256 before and after filtering. Overture hashes cover selected attributes and WKB in canonical JSON. [Report](report.json) records counts, rejection reasons and the output hash. Each extract uses its own EPSG:32630 origin at the projected box midpoint. X east, Z north, one Unity metre per metre, no stretch, north at zero yaw. Districts have a 372 m square inner window and a connecting collector at 207 m. A deterministic search locates an owner near the target district while excluding water and major corridors. In creative play use **Go to a place** and select the fictional name.

| District | Reference | Use | Fitted envelopes |
|---|---|---|---:|
| Minster Gate | Micklegate, York | urban centre | 27 |
| Copper Row | South Bank, York | compact | 31 |
| Willow Gardens | Heworth, York | suburban | 61 |
| Holly Green | Haxby | village | 52 |
| Kiln Works | Clifton Moor | employment | 33 |
| Beacon Terrace | Whitby | coastal form | 29 |
| Mill Pastures | Askham Richard | tracks and fields | 0 |

[OSMnx](https://osmnx.readthedocs.io/en/stable/) ([source](https://github.com/gboeing/osmnx)) reads the OSM street graph. Retain directed ground-level edges, skip duplicate reverse edges, preserve restriction and grade tags in the source and reject bridges and tunnels from this flat infill. Ground vehicle edges form blocks by polygonisation. OSM is the sole street authority. The [Overture transport model](https://docs.overturemaps.org/guides/transportation/) would duplicate the same network here. No extra transport geometry is merged. [Overture buildings](https://docs.overturemaps.org/guides/buildings/) and parts from the [pinned release](https://docs.overturemaps.org/getting-data/) are the sole building source. Parts supply floor estimates, never separate placements. Intersections above 85% of the smaller polygon count as duplicates. Multipart components and holes participate in fitting. Joined terraces can yield one design with multiple staircases.

A parcel is inferred from block, access line and envelope. The observed polygons stay in the extracts. The playable footprint is a rectangular fit oriented towards a nearby edge, quantised down in 1.8 m increments and checked against road buffers, previous buildings and approaches. It may extend beyond the polygon by up to 28% of the fitted area. Reject narrow or obstructed sites after four attempts. Floors use observed counts, inferred heights or a district default. Uses, internal walls, furniture, street collectors and entrances are game designs. The player does not reconstruct actual private homes. Pedestrian connections represent approaches to a frontage, with no guarantee of a baked route to each door. One-way affects vehicle routing. Access tags and turn restrictions are not fully enforced. These source areas inform seven neighbourhoods within the basin, leaving the remainder procedural.

## Full map and linked floor plans

Run from the repository root. The cartography tool targets world 3, parcel revision 3 and seed 20261107. The release count and legend read the export metadata. It consumes the production assembly. The GIS and rendering dependencies stay outside Unity. The tested macOS environment uses .NET 10, clang++, pkg-config, Cairo 1.18.4, libpng 1.6.59, Python 3.12, numpy 2.3.5 and Pillow 13.0.0. The poster uses the Mac system fonts Avenir Next and Georgia Italic. Use a scratch directory on a local disk for sector rows and the 4096² relief grid.

```sh
root="$PWD"
tool="$root/tools/geography/cartography"
out="$root/Builds/Cartografia/Revision3"
work=$(mktemp -d)
dotnet build tools/dotnet/ArtPreview -c Release
dotnet tools/dotnet/ArtPreview/bin/Release/net10.0/ArtPreview.dll atlas "$out" 20261107 3
dotnet build "$tool/Carto.csproj" -c Release -p:NuGetAudit=false
cd "$work"
dotnet "$tool/bin/Release/net10.0/Carto.dll"
dotnet "$tool/bin/Release/net10.0/Carto.dll" extremes
dotnet "$tool/bin/Release/net10.0/Carto.dll" freight
sh "$tool/render.sh" "$out"
cd "$root"
```

Open Kessel-Basin-zoom.html with a current browser supporting DecompressionStream. Keep atlas.html beside it. The map stores building centres at 1/16 m, local dimensions to 1 cm, angles to 0.01° and all road vertices as floats. It draws individual footprints at street scale. Only the 445 envelopes in the eleven inspected districts have deep links into floor plans. Kessel-Basin.jpg labels the region. The 16K PNG is an unlabelled map layer at 4 m per pixel. Distribute the attribution at the top of this file with the raw layer. Neither static raster resolves the smallest structures as well as the zoom viewer.

The extremes command finds the most populated 512 m square by actual footprint centres, with ties south first, then west. It chooses a city building near the centre for player review. It bounds the possible number of room records by bay width, strip count and floor count, expands every qualifying tower and compares the results with the 1,100-room lower bound confirmed in the sample. The two addresses for the player are written to extremes.txt in the scratch directory. Room records include circulation and treat some partitioned flats as single units.

## Links and freight

Run the freight command in the current raw export folder before rendering. It reconstructs the 23 station lockers, five centre cargo sites and two landings for seed 20261107. The interactive viewer includes these in its place picker. A landing appears as an 11 × 42 m deck in the vector layer. The static map uses the original set of footprint classes.

To reproduce the added-route layer, keep the raw cottages1 export from 3bdbafd in another directory. After the full screen and connectivity commands, run the following in the current raw directory.

```sh
for row in houses???; do cmp "$row" "$previous/$row" || exit 1; done
python3 "$tool/review.py" "$out" "$previous"
```

Set `previous` to the absolute path of that older export. The comparison reads binary records as multisets so that the loss of a duplicated record fails the check. It validates the metadata and refuses a comparison that removes or edits an old path. Omitting the third argument produces the ordinary review. The current differential layer includes 44 additions. Select it to see the route length and cycle through the records.

For the offline gallery, run `node tools/geography/cartography/access.cjs Logs/links Builds/Cartografia/Landings/Recorrido.html` in the checkout after the four [player checks](../../docs/TESTING.md#district-links-and-freight). The generator requires ImageMagick and uses real frame captures. Keep the review viewer and atlas beside the gallery.

## Street and footprint checks

Run these additional commands in the shell from the map export. The retention check uses the .NET simulation. The footprint and connectivity checks use the pinned geography environment and read the complete raw map. The review tool builds a separate local inspection view with six footprint filters and, when the connectivity output is present, two filters for the road network at spawn. These last two use the width projection. Use the previous and next buttons to follow detached segments. Keep the attribution with the results.

```sh
cd "$work"
dotnet "$tool/bin/Release/net10.0/Carto.dll" retention
/private/tmp/af-geo/bin/python "$tool/screen.py"
cp screen.csv inset.csv
cp screen.json inset.json
/private/tmp/af-geo/bin/python "$tool/screen.py" --full
/private/tmp/af-geo/bin/python "$tool/test_connectivity.py"
/private/tmp/af-geo/bin/python "$tool/connectivity.py"
python3 "$tool/review.py" "$out"
cd "$root"
```

`retention.csv` records descriptor pressure after loading the four extreme destinations and a distant square. [Benchmarks](../../docs/performance/BENCHMARKS.md) distinguish this test from the player tour. `overlaps.csv` records contacts between oriented rectangles and intersection areas in square metres. `screen.csv` records candidates and flags at X east and Z north in metres. `screen.json` counts each building once per filter. Open `Kessel-Basin-revision.html` locally to check individual sites against the production export.

The index uses the first 17 building kinds in the revision 3 export. The default test shrinks each edge by 30 cm for continuity with the previous report. The --full pass uses the entire envelope. Both passes read unquantized production coordinates. Use --pairs-only to check building contacts independently of the network. Test the same rectangles against half-width corridors around street, rail and river polylines, and against the lake disks. The distance check uses the nearest road centreline. It ignores entrances, access rights and paths shorter than a mapping segment. This screen has no vertical information. It cannot establish a blocked entrance, an impassable bridge or an actual 3D collision. See the [regional findings](../../docs/world/WORLD_MASTER_PLAN.md#placement-review).

`connectivity.py` excludes rail and water. It finds the road nearest the spawn and follows intersecting polylines in both directions. The centreline pass allows a 2 cm gap. The width pass uses the recorded half-width on each side with a 38 cm inset, leaving room for a nominal 76 cm pedestrian. This can join roads at a grade-separated crossing. Each pass asks how far full building envelopes lie from the connected set of centrelines. `connectivity.json` counts route records and components, `detached.csv` lists routes outside either spawn component and `approaches.csv` records buildings over 50 m away in either projection. Group numbers refer to records in this export only.

## Settlement comparisons

With Node.js, Playwright 1.62.1 available to Node and a local Chrome installation, run `node tools/geography/cartography/centres.cjs Builds/Cartografia/Revision3` after rendering the zoom map. The script opens the file locally and uses its existing spatial index, road renderer and coordinates. It exports `Kessel-Basin-centros.png` and `centres.csv` beside the viewer. Use the same map attribution when distributing the sheet or figures. [Read the results](../../docs/world/CITY_GENERATION.md#settlement-comparisons).
