# meshoptimizer foliage bake

The editor's **Afterfall → World → Bake shared render meshes** command invokes gltfpack 1.3 (MIT). Install the executable on PATH or set `GLTFPACK` to its absolute path. The export starts with the game's actual pine and birch crown meshes, sedan wheel rim and gable. [Upstream releases](https://github.com/zeux/meshoptimizer/releases)

`tools/mesh/pack.py` converts handedness and winding on both sides of glTF. The process retains vertex colours, normals and UVs. It sets a target ratio of 0.4, an error limit of 0.012 and disables quantization. The importer checks for required extensions, empty geometry, increased triangle count and displaced bounds. The player loads Unity Mesh assets directly. Rebuild artifacts and source glTF are under Logs/mesh-bake.

| Mesh | Source vertices | Baked vertices | Source triangles | Baked triangles |
|---|---:|---:|---:|---:|
| Pine 0 | 4,043 | 3,398 | 1,359 | 1,193 |
| Pine 1 | 4,151 | 3,430 | 1,395 | 1,211 |
| Pine 2 | 3,143 | 2,860 | 1,059 | 989 |
| Pine 3 | 3,719 | 3,212 | 1,251 | 1,121 |
| Birch 0 | 3,600 | 2,851 | 1,200 | 1,012 |
| Birch 1 | 4,080 | 3,151 | 1,360 | 1,124 |
| Birch 2 | 3,600 | 3,055 | 1,200 | 1,068 |
| Birch 3 | 4,080 | 3,299 | 1,360 | 1,170 |
| Sedan rim | 258 | 150 | 132 | 132 |
| Gable | 24 | 18 | 8 | 8 |

Only crowns ship as reduced meshes. A standing tree uses one of two crown renderers at a time, switching at relative screen height 0.16 before quality bias. The trunk and harvest colliders stay active, and FarTrees supplies the existing distant representation. The extra renderer and LODGroup have CPU and memory costs. These mesh counts measure geometry reductions, not a frame-rate gain. The rim and gable results did not justify another runtime LOD.
