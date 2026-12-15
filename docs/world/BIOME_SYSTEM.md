# Biomes and terrain paint

The basin's overlapping mountain, snow, moor, badlands, marsh, beach, city, farm, forest and lake fields control local ground cover and settlement character. Height and water participate in the mix. Fixed roads, river channels and village pads retain their elevation rules. The 2 km legacy region supplies its own content.

Terrain paint samples deterministic soil and exposed-rock fields in world coordinates. Broad soil patterns feed dry grass, bare soil and peat. A higher-frequency field breaks up exposed rock. Road and settlement stamps override natural ground where the built environment requires it. Detailed trees and the distant tree cells use positions from the same harvestable node seeds.

The coverage table takes one 512 m centre sample per sector and reports the dominant field. A mixed wetland or a narrow beach can be smaller than that sampling interval. The water classification also includes inland water. [Coverage and method](COVERAGE.md) · [Noise implementation](../integrations/FASTNOISE.md)

Pines use forked whorls of needles at close range. Their reduced meshes derive from the same branches. The terrain blends the version-three asphalt and earth maps with existing biomes beyond Greater Millbrook. Each shared layer has albedo, normal and metallic/smoothness maps.
