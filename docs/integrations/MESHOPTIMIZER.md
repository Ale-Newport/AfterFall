# meshoptimizer foliage bake

The editor's **Afterfall → World → Bake shared render meshes** command invokes gltfpack 1.3 (MIT). Install the executable on PATH or set `GLTFPACK` to its absolute path. The export starts with the game's actual sedan wheel rim and gable. [Upstream releases](https://github.com/zeux/meshoptimizer/releases)

`tools/mesh/pack.py` converts handedness and winding on both sides of glTF. The process retains vertex colours, normals and UVs. It sets a target ratio of 0.4, an error limit of 0.012 and disables quantization. The importer checks for required extensions, empty geometry, increased triangle count and displaced bounds. The player loads Unity Mesh assets directly. Rebuild artifacts and source glTF are under Logs/mesh-bake.

| Mesh | Source vertices | Baked vertices | Source triangles | Baked triangles |
|---|---:|---:|---:|---:|
| Pine 0 | 4,385 | 3,009 | 1,473 | 1,123 |
| Pine 1 | 4,493 | 3,105 | 1,509 | 1,157 |
| Pine 2 | 3,467 | 2,655 | 1,167 | 999 |
| Pine 3 | 4,007 | 2,903 | 1,347 | 1,089 |
| Birch 0 | 3,600 | 2,851 | 1,200 | 1,012 |
| Birch 1 | 4,080 | 3,151 | 1,360 | 1,124 |
| Birch 2 | 3,600 | 3,055 | 1,200 | 1,068 |
| Birch 3 | 4,080 | 3,299 | 1,360 | 1,170 |
| Sedan rim | 258 | 150 | 132 | 132 |
| Gable | 24 | 18 | 8 | 8 |

These mesh counts measure geometry reductions, not a frame-rate gain. The rim and gable results did not justify another runtime LOD. The reduced crowns were in use until the trees were grown in code with levels of detail of their own ([woodland](../world/WOODLAND.md)); no reduced mesh ships any more.
