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

Jolt returned replay hash `0x4e370770897b5317` on all three passes. PhysX settled the stack on every pass. This establishes a working native prototype, a reproducible workload and an endpoint check. It does not isolate the effect of solver choice. Vehicles, ragdolls, projectile sweeps, destruction, interop, memory use and Windows reliability need separate matched tests before a runtime migration. The player ships a single physics authority.
