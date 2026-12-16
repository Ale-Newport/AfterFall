# Kessel Basin geography, Yorkshire v1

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
