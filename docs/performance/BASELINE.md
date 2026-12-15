# Kessel Basin baseline

Production macOS arm64 player from `9264695`, Unity 6000.3.28f1, Metal on an Apple M2 Max with 64 GiB unified memory. The tour ran at 1920 × 1080 on December 14, 2026, with seed 20261107. Each row measures three seconds at a named stop, except Millbrook, which measures four. Display pacing clusters around 8.3 ms. The full route includes teleports, a road-planning check, interiors, a lift and a save. It takes a warm sample after arrival and misses some spikes from the transition itself.

| Stage | Mean ms | P95 ms | Maximum ms | Frames | Clock FPS |
|---|---:|---:|---:|---:|---:|
| basin start (Millbrook) | 8.5 | 9.3 | 17.6 | 472 | 118 |
| Kesselmouth, Old Quarter | 8.4 | 8.6 | 16.7 | 359 | 119 |
| Kesselmouth, terraced streets | 8.5 | 8.7 | 16.7 | 353 | 118 |
| Kesselmouth, Docklands | 8.9 | 16.6 | 17.6 | 337 | 112 |
| the Aldwater in the city | 10.9 | 16.7 | 200.6 | 275 | 92 |
| the Greyspine (snow) | 8.4 | 8.7 | 16.7 | 360 | 120 |
| the High Moor | 8.3 | 8.4 | 9.3 | 361 | 120 |
| the Lake District | 8.3 | 9.3 | 11.1 | 361 | 120 |
| the Scar | 8.3 | 8.4 | 9.3 | 361 | 120 |
| the southern coast | 8.3 | 8.5 | 9.3 | 360 | 120 |
| Harrowgate | 8.3 | 8.6 | 9.3 | 361 | 120 |
| inside a tower (lift down and its floors built) | 10.9 | 16.7 | 25.1 | 275 | 92 |
| inside a tower (settled) | 10.0 | 16.7 | 17.6 | 300 | 100 |

The valley began in 2.8 s and the basin in 10.0 s. The start had 8 generated chunks, 4 seeded chunks, 3,841 resource nodes, 243 structures and 53 infected. At the map and save check the run had generated 619 chunks and 724 height tiles. The height cache held 160 tiles. The save was 2,477 KB as reported by the tour. All basin checks passed, with zero logged errors. The player occupied 218,772 KiB on disk. The release .NET suite passed all 459 cases before reconstruction.

The original basin recorder measured frame duration, stage duration, generation counts and save size. CPU/GPU separation, draw counts, per-stage memory and upper percentiles beyond P95 were added after this run. The older December 8 settlement tour used 1600 × 900. At the start and in the strategic view it reported 117 and 118 clock FPS. It reported 38 in rain and 37 at night despite an 8.3 ms mean for both. Clock FPS and Unity's frame delta can diverge under simulation speed changes.

Run a baseline build with the following arguments and compare the same scene, resolution and player settings. Keep separate output directories for each run.

```sh
Builds/macOS/AFTERFALL.app/Contents/MacOS/AFTERFALL -afterfall-tour "$PWD/Logs/baseline-basin" -afterfall-tour-basin -screen-width 1920 -screen-height 1080 -screen-fullscreen 0
```

[Reconstruction benchmarks](BENCHMARKS.md) · [World census](../world/CENSUS.md)
