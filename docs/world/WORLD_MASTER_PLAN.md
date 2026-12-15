# Kessel Basin reconstruction

Kessel Basin is the authoritative version-three world. Greater Millbrook occupies its south-west corner. The basin’s 128 × 128 sectors measure 512 m per side. Planning fixes settlement centres, the Aldwater, lakes, rails and the main road network before detailed sectors are requested. City districts choose street alignments, parcel dimensions, land use and building height. Shape, plan, floor, room, fixture and inventory data come from the same generator used by the player.

Use the residential streets near (33,300, 33,900) and the city house selected by the basin tour as visual references. Use Millbrook’s 8 × 6 m cottages as the small-building reference. Harrowgate shares those cottages, while Kesselmouth also uses terraces, semis, mansion blocks, docks and towers. The city includes playable lifts, floor-specific inventories and a skyline.

## Inspect the map

```sh
dotnet run -c Release --project tools/dotnet/ArtPreview -- map /tmp/afterfall-map 20261107 3
dotnet run -c Release --project tools/dotnet/ArtPreview -- survey /tmp/afterfall-map 20261107
dotnet run -c Release --project tools/dotnet/ArtPreview -- census /tmp/afterfall-map 20261107
```

The survey checks every named POI-centre sector and plans sampled from those sectors. The census streams through the full generator and counts structural repetition without retaining every sector simultaneously. The playable tour also tests a smaller set of actual NavMesh positions and building interiors. A test sedan travelled 1,427 m along the Millbrook arterial using wheel physics and crossed sector boundaries. A continuous drive between all settlements remains open.

[Whole-basin census](CENSUS.md) · [Coverage and settlement routes](COVERAGE.md) · [City generation](CITY_GENERATION.md) · [Buildings](BUILDING_GENERATION.md) · [Streaming](STREAMING.md)


## Measured coverage and remaining work

The basin has one named city, nine urban districts, three towns, eight villages and two hamlets. At 512 m centre-sample resolution, urban influence covers about 1,231 km². The other classifications include 470 km² of water and about 2,589 km² of land outside that urban classification, plus the 4 km² legacy region. These are biome classifications and include parks, streets and agricultural parcels.

The original suburban layout repeated one 10.8 × 9 m footprint on 527,961 placements, or 50.8% of all buildings. New basin games now use wider parcels along selected streets. A house 14.4 m or wider supports two independent entrances, two halls and two stairs. Cedar Rise is the reference neighbourhood. The original layout is regenerated when loading a save without a parcel revision.

The revised basin generated 909,655 placements. Its most common footprint appeared 121,775 times, or 13.4% of the total. The same systematic sample of 129 plans now contains 2,198 rooms, all reachable in the domain graph. The named-settlement sample covered 30 plans and 1,410 rooms. These checks cover the generator and its geometry. Street-level appearance, uninterrupted long-distance play and per-district navigation need additional physical visits.

The next architectural milestone is a furnished city block with a mix of townhouses, shops and flats opening onto the same pavement. Check entry from the street, usable storage and travel between floors in the player before extending that template.
