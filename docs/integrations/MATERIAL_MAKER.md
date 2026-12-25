# Material Maker terrain materials

The Kesselmouth pavement derives from the Material Maker 1.8 floor2 example. The editable graph and MIT notice are in `tools/materials`. Install Material Maker 1.8 and run the exporter with its executable. [Upstream authoring tool](https://github.com/RodZill4/material-maker)

```sh
python3 tools/materials/export_paving.py "/path/to/Material Maker"
```

The command exports the Unity/URP target in a temporary directory, validates all three PNG dimensions and copies the outputs into Resources. `PavingTextureImport` imports a 512² sRGB albedo, tangent-space normal and linear metallic/smoothness texture with streaming mipmaps. The terrain layer reads metallic from red and smoothness from alpha, with neutral occlusion and height. Its maps are shared across the city. The player ships the maps. The desktop authoring tool runs offline.

The additional splat channel is allocated only when the tile contains streets with pavements. Review the bench and pavement edge at the terraced-streets tour stop. BasinEarth adapts the release’s dry_earth graph. A warped cellular field defines fissures, with separate aggregate noise, roughness and normal strength. Beyond Greater Millbrook, the terrain samples the earth every 2.7 m on the existing terrain paint channel; asphalt is generated (`TextureSynth.Terrain`), as its cracks read as ripples at driving height. The exporter validates every image. Pass `--material BasinEarth` to re-export one graph.

## Public interiors and entrance piers in parcel revision 2

ArcadeCeramic and QuayBrick adapt the same MIT floor2 graph. Re-export using the Material Maker 1.8 executable, then update the [input and output hashes](../../tools/geography/manifest.json).

```sh
python3 tools/materials/export_paving.py "/path/to/Material Maker" --material ArcadeCeramic
python3 tools/materials/export_paving.py "/path/to/Material Maker" --material QuayBrick
python3 tools/geography/manifest.py
```

PlanBuilder uses these shared CitySurfaces on public floors and brick piers. MaterialLibrary loads sRGB colour and raw linear tangent XY for AfterfallSurface. Its custom shader reads those channels directly. Metallic is zero and the two smoothness constants (0.36 and 0.15) approximate the exported alpha averages. Keep the third PNG for re-authoring. The packaged player uses a procedural fallback if either runtime map is unavailable. Inspect the arcade street and concourse during the atlas tour.
