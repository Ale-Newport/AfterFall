# Material Maker pavement

The Kesselmouth pavement derives from the Material Maker 1.8 floor2 example. The editable graph and MIT notice are in `tools/materials`. Install Material Maker 1.8 and run the exporter with its executable. [Upstream authoring tool](https://github.com/RodZill4/material-maker)

```sh
python3 tools/materials/export_paving.py "/path/to/Material Maker"
```

The command exports the Unity/URP target in a temporary directory, validates all three PNG dimensions and copies the outputs into Resources. `PavingTextureImport` imports a 512² sRGB albedo, tangent-space normal and linear metallic/smoothness texture with streaming mipmaps. The terrain layer reads metallic from red and smoothness from alpha, with neutral occlusion and height. Its maps are shared across the city. The player ships the maps. The desktop authoring tool runs offline.

The additional splat channel is allocated only when the tile contains streets with pavements. Review the bench and pavement edge at the terraced-streets tour stop. The remaining material families continue to use the game's existing surface generators.
