# Jolt physics experiment

**PhysX owns gameplay bodies.** The Jolt 5.7.0 release was compiled and executed as an isolated macOS arm64 process. The experiment uses the upstream release's Pyramid scene. Install a C++ compiler and CMake, then run the following against the unpacked source. [Jolt Physics v5.7.0, MIT](https://github.com/jrouwe/JoltPhysics/releases/tag/v5.7.0)

```sh
tools/integrations/jolt/pyramid.sh /path/to/JoltPhysics-5.7.0 /tmp/afterfall-jolt 1
"$UNITY" -batchmode -quit -projectPath . -executeMethod Afterfall.EditorTools.ReconstructionBenchmarks.Run -logFile Logs/physics-gait.log
```

Both tests drop 1,240 two-metre cubes onto a 100 m square floor in 15 pyramid layers, simulate 600 steps at 60 Hz with discrete collision, and suppress sleeping. Setup is outside the timer. The batch editor constructs a fresh empty scene each pass. The two engines use their own contact and solver defaults. PhysX uses the editor's default dispatcher. Jolt was limited to one thread. CPU throughput is configuration-specific.

| Run | Jolt steps/s | PhysX steps/s | PhysX final top cube height, m |
|---|---:|---:|---:|
| 1 | 64.96 | 212.41 | 28.982 |
| 2 | 68.73 | 247.32 | 28.981 |
| 3 | 57.16 | 225.90 | 28.980 |

Jolt returned replay hash `0x4e370770897b5317` on all three passes. PhysX settled the stack on every pass. This establishes a working native prototype, a reproducible workload and an endpoint check. It does not isolate the effect of solver choice. The shared collision workloads below cover additional shapes, joints and continuous motion. Native interop in the game and Windows reliability remain open. The player ships a single physics authority.


## Shared collision workloads

A second harness passes identical dimensions, initial world poses, velocities, mass and joint anchors to both engines. Each case begins in an empty scene, uses gravity and a 60 Hz fixed step, disables sleeping and runs for 240 steps. The timer excludes parsing, allocation and endpoint checks. The table gives the median of three repeats, in milliseconds per simulation step. Replay counts refer to distinct hashes of the final positions across those three repeats within one engine.

| Workload | Jolt ms | PhysX ms | Jolt replay hashes | PhysX replay hashes |
|---|---:|---:|---:|---:|
| Chassis proxy into barrier | 0.0026 | 0.0620 | 1 | 1 |
| Fast ball against thin barrier | 0.0022 | 0.0663 | 1 | 1 |
| 128 stacked crates | 0.2288 | 0.2244 | 1 | 3 |
| 169 dropped bodies | 0.0802 | 0.1326 | 1 | 3 |
| Six linked segments on stairs | 0.0104 | 0.0636 | 1 | 3 |
| 140 pieces of loose masonry | 0.1571 | 0.1299 | 1 | 3 |
| 196 mixed boxes and spheres | 0.2948 | 0.2013 | 1 | 3 |
| 13 thrown spheres | 0.0102 | 0.0578 | 1 | 3 |

Both engines kept the bodies above the floor and the three barrier cases on the starting side. The fast ball used continuous collision. The ragdoll uses five point joints. The chassis is a rigid collision proxy and loose masonry starts detached. Wheel suspension, anatomical swing limits and runtime fracture generation lie outside these workload timings. Peak whole-process resident memory was 9 MiB for the native executable and 1044 MiB for the batch editor. Those figures include the respective runtimes. The native harness uses one thread, while PhysX uses the default Unity dispatcher.

Reproduce after building the Jolt release above. The native harness consumes its exported CMake target so its ABI and compile definitions match the library. The generator writes the fixtures outside Assets.

```sh
python3 tools/integrations/jolt/workloads.py /tmp/afterfall-scenes
cmake -S tools/integrations/jolt/scenes -B /tmp/afterfall-scenes-build -DJolt_DIR=/tmp/afterfall-jolt -DCMAKE_BUILD_TYPE=Release
cmake --build /tmp/afterfall-scenes-build --config Release
/tmp/afterfall-scenes-build/afterfall_scenes /tmp/afterfall-scenes/*.scene
AFTERFALL_PHYSICS_SCENES=/tmp/afterfall-scenes "$UNITY" -batchmode -quit -projectPath . -executeMethod Afterfall.EditorTools.PhysicsSceneBenchmarks.Run -logFile Logs/physics-scenes.log
```
