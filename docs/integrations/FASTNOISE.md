# FastNoise Lite in terrain paint

Kessel Basin uses the original C# implementation from FastNoise Lite v1.1.1 (MIT). The copy in `Scripts/Domain/ThirdParty` includes its license. It compiles into the existing domain assembly on Unity and .NET and requires no native library. [Upstream release](https://github.com/Auburn/FastNoiseLite/releases/tag/v1.1.1)

`BasinSurfaceNoise` owns two immutable-after-construction OpenSimplex2S FBm fields. Soil uses seed + 501 at frequency 0.013 with three octaves. Outcrops use seed + 502 at 0.051 with two octaves. World coordinates keep adjacent tiles continuous. Tile workers sample them when painting the version-three basin outside Greater Millbrook. Rock exposure, dry grass and soil respond to the fields. The initial paint revision is 1.

Planning, height generation, interactive object placement and loot retain their existing streams. Cosmetic paint is regenerated on load. The test `TerrainPaintFieldsRepeatForASeedRegardlessOfWorkerOrder` samples a shared field concurrently and checks a separately constructed field in reverse order.
