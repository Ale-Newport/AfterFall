# Reconstruction benchmarks

## January 1, 2027 · Weaver Library and a shared GPU

Apple M2 Max, macOS 27.2.1, Unity 6000.3.28f1. The universal IL2CPP ZIP had SHA-256 `0aaa042d92f2c9621032b4cb4548b44ffe40c5145347eb1ab4009fa14c5a3eb4`. I extracted it, verified the signature and ran the arm64 slice with Metal. High kept the full render scale, SMAA, soft shadows, 120 m shadow distance, three cascades and a 2,048 atlas. Neither optional adaptive scaling nor VSync was enabled.

### What changed

The player puts a single non-spinning, high-precision wait at the frame deadline. In a separate alternating test of 500 waits per method on this Mac, requesting 5 ms with nanosleep took 6.26 ms at the median and 6.32 ms at p95. A one-shot nanosecond kernel event with minimum coalescing took 5.03 and 5.23 ms. Delays still occurred with both. The player discards a queue after interruption, retries with a fresh one and falls back to the previous sleep on persistent failure. It never adds another wait to the same frame. Under repeated pressure (two work intervals over 12.5 ms in eight), the next deadline uses 80 FPS for at least 40 frames to leave room for competing work. Otherwise the limit is 120. It measures work without counting its own wait. Display sync and uncapped runs bypass this policy.

Short light rays entirely inside the first shadow sphere use that transform directly. Rays near the boundary retain per-sample cascade selection. The bilateral light filters factor out one division. The contact pass reuses the symmetric screen offset and inverse lengths. Sample counts, buffer formats, texture sizes and shadow distances are unchanged.

### Measurement conditions

The [stress runner](../TESTING.md#sharing-the-mac-gpu) ran six CPU tasks and a second Metal process drawing a 1920 × 1080 pass with 128 iterations per pixel at up to 60 Hz unless specified otherwise. The helper's completed passes and GPU intervals are recorded separately. The Mac was in use. Different foreground workloads and GPU scheduling prevent attributing differences between runs to a single change. I used a background launch with the window hidden. The original 87 ms observation was in a foreground run without the synthetic GPU load. Unity can report focus even when macOS has another app in front. The observations here are elapsed Update intervals. They cannot verify which frames reached the display.

Every 12-second turn used the same seed and camera track as the previous player. The one-minute test visits the same five rooms first and then makes five continuous turns in Weaver Library. No images are encoded in the timed windows. Every individual interval above 1/60 s counts as late. The longest 60 is the maximum elapsed time for any 60 successive intervals in one window, including stalls. More than 1,000 ms fails the sustained 60 FPS check even if the overall mean passes.

### Release measurements

07 and 08 are seeds 20261107 and 20261108 at 1600 × 900. The heavier peer used 320 iterations. The CPU controls kept the six tasks and omitted the peer. The general tour used neither. The table gives the lowest scene average, highest percentiles and worst individual interval per run. At 80 counts intervals at the temporary lower limit. Peer Hz covers each complete run, including launch. The 42 fixed-step walks are separate.

| Run | Windows | Min FPS | Max p95 ms | Max p99 ms | Peak ms | Late / total | Over 50 ms | Slowest 60 ms | At 80 | Peer Hz |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 07 day | 7 | 119 | 9.0 | 12.2 | 33.5 | 2 / 10,056 | 0 | 574.17 | 12 | 57.0 |
| 08 day | 7 | 120 | 9.6 | 9.8 | 18.3 | 1 / 10,071 | 0 | 517.08 | 0 | 59.7 |
| 07 night | 7 | 120 | 9.2 | 10.5 | 13.7 | 0 / 10,069 | 0 | 511.04 | 0 | 59.4 |
| 08 night | 7 | 113 | 12.2 | 13.7 | 103.5 | 8 / 9,990 | 3 | 867.68 | 90 | 58.6 |
| 08 night repeat | 7 | 118 | 9.6 | 12.6 | 38.4 | 3 / 10,049 | 0 | 651.11 | 34 | 58.7 |
| 08 day, extended library | 7 | 102 | 13.5 | 20.4 | 53.4 | 19 / 15,610 | 1 | 852.15 | 344 | 56.3 |
| Streets | 5 | 108 | 12.8 | 21.3 | 42.6 | 39 / 6,000 | 0 | 1197.14 | 334 | 57.6 |
| Streets at fixed limit | 5 | 114 | 9.9 | 24.7 | 49.3 | 60 / 6,104 | 0 | 1229.95 | 0 | 58.7 |
| Streets repeat | 5 | 110 | 12.6 | 17.2 | 57.9 | 12 / 6,101 | 1 | 873.99 | 192 | 55.3 |
| 08 day, CPU tasks only | 7 | 117 | 10.2 | 13.7 | 62.0 | 13 / 9,990 | 1 | 770.26 | 101 | – |
| 08 day, CPU tasks and extended library | 7 | 120 | 9.6 | 9.8 | 12.1 | 0 / 15,837 | 0 | 506.29 | 0 | – |
| 08 day, heavier peer | 7 | 118 | 9.6 | 12.7 | 21.7 | 1 / 10,048 | 0 | 706.21 | 45 | 57.1 |
| General tour | 9 | 120 | 9.1 | 9.2 | 9.7 | 0 / 3,717 | 0 | 501.06 | 0 | – |

At the normal gameplay settings, 98 of 117,538 intervals exceeded 1/60 s across 82 windows. Of those windows, 81 sustained 60 FPS by the rolling measure, and 67 met every single deadline. Only the sustained market failed the rolling check. Including the fixed-limit control, 158 of 123,642 intervals were late and two windows fell below sustained 60. The combined counts give the longer samples more weight. No release run had a frontmost sample in the separate once-per-second macOS application check.

### Investigation

On the previous player, a 320-iteration peer plus other GPU clients coincided with 55 FPS in the house and 67 FPS in the flat. Focus changed during that run. A preliminary player with the more precise timer still recorded a 65.23 ms frame with 61.72 ms before the timer and no requested sleep. In a later fixed-limit control at 128 iterations, 78.29 of an 81.55 ms interval also elapsed before the timer. That control revealed that one interrupted wait could disable precise timing for the rest of the session. The final player recovers from isolated interruptions. A separate experiment with Metal Display Link made no progress to the first menu capture in the background. It remains disabled. Runs with an attached sampler, mixed focus or an incomplete tour are excluded from the release table.

On the release player, the library's five turns took 7,197 intervals with p99 9.7 ms, a 15.50 ms maximum and no misses. The slowest 60 took 509.03 ms. The separate single turn in that room peaked at 10.0 ms. On the approach to the extended test the office missed 18 intervals. The worst took 53.38 ms, including 1.14 ms waiting on a requested 1.11 ms and 44.12 ms between release and Update. In that window the GPU peak reached 49.90 ms and the separate render process also slowed down. GPU samples are asynchronous. This does not identify the cause of the historical 87 ms gap or establish a bound for an arbitrary competing workload.

I also repeated the original six CPU tasks without the extra Metal process. The 12-second library turn had one 62.02 ms outlier in 1,433 intervals. Of this, 35.50 ms fell between Update and LateUpdate, 2.42 ms in the engine tail, 22.43 ms between loops and 1.66 ms after the timer. No sleep was requested and no collection occurred. Scenery peaked at 1.48 ms. The one-minute system load average exceeded 80. This is elapsed time and cannot distinguish active work from time off the processor. With the heavier 320-iteration peer the library peaked at 10.38 ms. Only one interval missed the deadline in that entire group, in the house.

I replayed the six-task control with five continuous rotations at the library. All 15,837 intervals in that replay finished on time. The 7,199 library frames peaked at 12.10 ms, including two collections during the minute. The 62.02 ms spike did not repeat on the same approach or camera path. The two extended library tests together covered 14,396 intervals without a miss. The shorter control remains a failed frame-budget test.

The worst night hotel interval on seed 20261108 took 103.47 ms. The timer waited 4.89 ms on a 4.87 ms request. The next 96.00 ms came between the timer return and Update. Across that window no collection occurred, scenery peaked at 1.98 ms and the GPU peak was 25.67 ms. I replayed the whole group. The hotel then peaked at 38.42 ms, with 30.77 ms between Update and LateUpdate. Both intervals are late, in different phases of the loop.

### Streets at 1920 × 1080

The street route covers a front room in Gullhaven, four seconds on the avenue, another 20 on the avenue, four in the market and another 20 in the market. These three runs used the same six workers, 128-step peer, settings and route. The middle run disabled the temporary 80 FPS limit. The desktop workload varied throughout.

| 20-second window | Frames | p99 ms | Peak ms | Late | Slowest 60 ms |
|---|---:|---:|---:|---:|---:|
| Avenue, first run | 2,399 | 9.0 | 14.48 | 0 | 507.70 |
| Market, first run | 2,164 | 21.3 | 42.62 | 39 | 1197.14 |
| Avenue, fixed limit | 2,307 | 21.5 | 49.26 | 44 | 1229.95 |
| Market, fixed limit | 2,381 | 10.7 | 25.69 | 6 | 626.15 |
| Avenue, repeat | 2,304 | 13.2 | 57.93 | 7 | 873.99 |
| Market, repeat | 2,396 | 10.5 | 13.55 | 0 | 523.28 |

The first market run missed sustained 60 despite an average of 108 FPS. A 1,197.14 ms group corresponds to 50.1 FPS. The peak interval took 42.62 ms, including 34.37 ms after the timer, with no sleep requested. GPU time peaked at 67.69 ms. During this scene the aggregate Metal time for other clients rose from roughly 600 to 1,335 ms in two-second samples. The fixed-limit run also fell short on the avenue, at 48.8 FPS over its slowest 60. When I repeated the normal run the market had zero misses, and 53.81 ms of the worst avenue interval elapsed during the engine tail. The wall clock includes all these stalls. The counts do not establish that one pacing mode always wins.

### General tour and visual check

In the ordinary 159-capture tour, High ran at full resolution without a forced scale. All nine timed stages stayed within budget, including rain and night at the settlement. The longest 60 took 501.06 ms. The silo ladder had a maximum grip error of 0.06 mm over 1,797 frames. The player reported zero errors, no Mono finalization notices and no changes to the save folder.

The 42 recorded interior walks used the same two Kessel Coast seeds, camera coordinates, starting points and destinations as `0a6b189c`. All logged distances and floor errors matched. These recordings run at a fixed simulation step for visual comparison. The player created 2,016 images and left the normal saves untouched.

## January 1, 2027 · Night and load on Metal

Apple M2 Max, macOS 27.2.1, Unity 6000.3.28f1. I extracted the signed universal IL2CPP player from the ZIP with SHA-256 `4b0959f1d82e23c407568cc74a2ef53800417bd4a8f7414427a7e857cd18afb5`. It ran on arm64 with the Editor closed. High kept a 1.0 render scale, soft main shadows, three cascades, a 2,048 atlas and 120 m shadow distance. All measurements below use VSync 0 and a limit of 120. Late means more than 1/60 s from one Update to the next, including waits.

The Mac limit now runs before the engine samples elapsed time. It sleeps only for the remaining part of an interval, carries small wake-up errors forward and starts a fresh interval after a long frame. The engine timer reads -1 when the game handles this limit. Display sync, uncapped diagnostics and the engine timer control bypass the wait. The [render passes](../ARCHITECTURE.md) share the depth-aware contact resolve with the atmosphere. Rays completely outside a street light field skip its four samples.

### Real-time interior turns

I used the [stress runner](../TESTING.md#interior-camera-timings) with six additional CPU tasks, three Unity job workers and the same seven Kessel Coast tracks per seed as `ce7a6f40`. Every sample kept focus and full resolution at 1600 × 900. Each 12-second turn follows two seconds of settling. Lights have mains power at both 11:00 and 21:30. The columns give the lowest mean FPS and highest percentiles among each set of seven rooms. Counts include every frame.

| Seed | Time | Min FPS | Max p95 ms | Max p99 ms | Worst ms | Late / frames |
|---|---|---:|---:|---:|---:|---:|
| 20261107 | Day | 120 | 8.9 | 9.0 | 9.8 | 0 / 10,077 |
| 20261107 | Night | 120 | 8.8 | 9.1 | 17.4 | 1 / 10,076 |
| 20261108 | Day | 119 | 9.0 | 9.6 | 87.0 | 1 / 10,067 |
| 20261108 | Night | 120 | 8.7 | 9.1 | 11.6 | 0 / 10,079 |

Of 40,299 intervals, 40,297 finished within 16.67 ms. The two misses were in the first kitchen at night and the second library by day. The latter spent 86.51 ms between LateUpdate and the next Update. The GC count did not change on that interval, the peak scenery step was 0.17 ms and the highest reported GPU time was 11.48 ms. These counters do not identify the cause. The first office had a 9.2 ms maximum in both turns.

I repeated both complete seven-room groups with misses. The library peaked at 11.2 ms across 1,440 frames and the kitchen at 13.7 ms across 1,439. All 10,079 daylight intervals in the second seed and all 10,076 night intervals in the first seed met the budget on the repeats. Neither repeat replaces the original measurement.

With `--engine-timer` on the same release player, the seven night turns on 20261107 under the same six-task workload gave 5/10,060 late, all in the office, hotel and town hall. The maximum room p99 was slightly lower with the engine clock (8.8 ms versus 9.1 and 9.2 ms). The deadline clock missed fewer intervals in these runs. This small sample does not establish a win at every percentile.

### Northbridge at 1920 × 1080

The six-task street run kept focus, all three shadow cascades and full resolution throughout. On the prior player the same Gullhaven front room had 71/340 late, p95 25.2 ms and p99 33.8 ms. The old downtown run lost focus and was sampled by a profiler. I excluded those downtown windows from the comparison. The table shows the extracted release player.

| Scene | Seconds | Frames | p95 ms | p99 ms | Worst ms | Late |
|---|---:|---:|---:|---:|---:|---:|
| Gullhaven front room | 4 | 480 | 8.7 | 9.3 | 9.8 | 0 |
| Central avenue | 4 | 480 | 8.6 | 9.0 | 9.2 | 0 |
| Sustained avenue | 20 | 2,400 | 8.8 | 9.2 | 10.0 | 0 |
| Market | 4 | 480 | 8.6 | 8.7 | 9.1 | 0 |
| Sustained market | 20 | 2,400 | 8.6 | 8.9 | 9.3 | 0 |

### Original camera tracks

The two walks with no synthetic CPU load reproduced all 42 recorded paths from `ce7a6f40`. All 126 start, finish and camera coordinates matched, as did the reported distances and floor errors. Other characters can move independently. In the first office the four-second p99 before recording fell from 17.1 to 9.0 ms while the median triangle count grew from 2,378,539 to 2,599,790. In the second office it went from 8.6 to 8.9 ms. Both homes and offices together logged 0/1,920 late. The 67.2-second film uses fixed 30 Hz recording and is excluded from all measurements.

### Shared GPU

The standard tour took 159 screenshots, logged zero errors and left the save folder untouched. In the first four fully focused windows the start camp missed 71/413, the strategic view 36/265, rain 16/249 and the settlement at night 0/360. Their p99 values were 37.9, 33.0, 18.2 and 9.3 ms. The prior focused night measurement in `ce7a6f40` had 28/240 late, p99 19.7 ms. External load varied. During rain, two consecutive two-second samples of Metal client counters attributed 1.53 and 1.61 seconds to other processes. That load subsided during the night sample. Sampling started after the first two windows. The five regional windows lacked complete focus and are excluded here.

### Repeat of the complete tour

I ran the same 159-capture tour from that ZIP with six CPU workers active for its entire 747-second run. Other GPU clients were much quieter during rain and night. All nine timing windows kept focus and full resolution. Each averaged 120 FPS with 0/3,719 intervals over budget in total. Both full tours completed without game errors, Mono finalization notices or changes to the save folder.

| Scene | Frames | p95 ms | p99 ms | Worst ms |
|---|---:|---:|---:|---:|
| Start camp | 600 | 8.6 | 8.8 | 9.2 |
| Strategy | 360 | 9.1 | 9.4 | 9.6 |
| Settlement in rain | 359 | 8.7 | 9.0 | 9.2 |
| Settlement at night | 360 | 8.6 | 8.9 | 9.2 |
| Region start camp | 480 | 8.7 | 9.2 | 9.3 |
| Ashford | 480 | 8.9 | 9.3 | 9.3 |
| Eastgate | 360 | 8.6 | 8.9 | 9.4 |
| Pinecrest | 360 | 9.2 | 9.4 | 9.8 |
| Northgate | 360 | 9.2 | 9.6 | 10.0 |

Across the 28 turns, five street measurements and nine tour windows under six-task load, 50,256/50,258 intervals were on time. No window had p99 above 9.6 ms. These are elapsed times in the game loop. They do not measure display scanout, transitions between samples or performance with every combination of competing graphics workloads.

## December 31, 2026 · Interior frame times on Metal

Apple M2 Max, macOS 27.2.1, Unity 6000.3.28f1, universal IL2CPP player, High at 1600 × 900. The [room walks](../TESTING.md#interior-walks-on-metal) replay the same Kessel Coast survivor and the same nine coordinates per room. High kept soft main light shadows, three cascades, a 2048 atlas and a 120 m shadow distance. All comparisons here use full resolution. No test added CPU load during these windows. Other applications were active on this Mac, including video encoding. Runs were sequential and GPU load varied.

### Same display sync

Four seconds of gameplay before recording in each house and office, VSync 1 and target 120. Every sampled frame had focus. The control was `0e119f2a`. The second player included the new furniture, materials, shadow meshes, contact shader and resting door changes. It used the same frame pacing as the control. Times are milliseconds between updates. Late means over 16.67 ms.

| Seed and room | Median draws before → after | FPS before → after | p95 before → after | p99 before → after | Late before → after |
|---|---:|---:|---:|---:|---:|
| 20261107 kitchen | 1,093 → 1,005 | 113 → 82 | 12.7 → 16.2 | 20.9 → 20.8 | 8/452 → 13/330 |
| 20261107 office | 1,680 → 1,460 | 85 → 79 | 17.0 → 21.0 | 24.0 → 25.6 | 30/343 → 37/317 |
| 20261108 living room | 881 → 804 | 93 → 84 | 16.4 → 17.3 | 33.3 → 24.3 | 14/375 → 28/338 |
| 20261108 office | 1,402 → 1,274 | 66 → 92 | 21.1 → 16.6 | 30.1 → 21.6 | 66/265 → 16/368 |

Submission counts fell in all four views. Median triangle counts in the offices rose from 2,257,462 and 2,416,808 to 2,378,539 and 2,486,606. The fraction within budget rose from 91.78% to 93.05%, with higher p95 times at three stations. The worst frame went from 38.8 to 38.0 ms. Draw counts alone do not predict frame time.

In the first [camera rotations](../TESTING.md#interior-camera-timings), ten of fourteen windows kept focus throughout. The kitchen and town hall in the first seed and the store and bathroom in the second lost focus. The ten complete windows had 636 of 11,442 frames over 16.67 ms, 78 over 25 ms and none over 50 ms. The slowest p95 was 21.8 ms in Lantern Stores. In that window the peak from Update through LateUpdate was 3.08 ms. The peak from LateUpdate to the next Update was 35.19 ms.

The contact pass keeps both perpendicular slices, four steps in both directions and the 5 × 5 filter. A separate float32 check of the angular integral against its previous trigonometric form covered 3,257,475 inputs. Maximum absolute difference was 3.58 × 10⁻⁷ and mean absolute difference was 2.26 × 10⁻⁸. This measures the scalar formula. Metal image comparisons also include the new models, lighting fixtures and the change to how vertex color carries the dye.

### Mac frame pacing

The Mac player can now use Unity's 120 FPS timer with VSync 0. Display sync is available in Settings. The full-scale player with this change was extracted from the signed universal ZIP with SHA-256 `979ff74c073cb65d9f1988853053b44878508ff046169d921c26d887a4bde2a8`. The timer is the only change to how the application draws these scenes since the preceding comparison.

On the first pass with the timer the first flat lost focus. Of the 17,594 frames in the other thirteen windows, 401 exceeded 16.67 ms and 93 exceeded 25 ms. The slowest p95 was 17.6 ms at Lantern Stores. Replayed **all seven** windows of the first seed, keeping the complete second seed. All fourteen then had focus throughout and matched the original route, starting coordinates and camera tracks exactly. No editor, build, video export or artificial load from this test ran alongside them.

| 12-second turn | Seed 20261107 FPS | p95 / p99 ms | Late / frames | Seed 20261108 FPS | p95 / p99 ms | Late / frames |
|---|---:|---:|---:|---:|---:|---:|
| House | 119 | 8.7 / 9.2 | 3 / 1,429 | 120 | 8.6 / 8.8 | 0 / 1,437 |
| Apartment | 118 | 8.8 / 15.7 | 7 / 1,422 | 120 | 8.6 / 8.8 | 0 / 1,438 |
| Store | 119 | 8.7 / 9.2 | 4 / 1,426 | 120 | 8.6 / 8.7 | 0 / 1,436 |
| Office | 119 | 8.7 / 9.1 | 4 / 1,432 | 119 | 8.7 / 9.0 | 2 / 1,430 |
| Hotel | 119 | 8.7 / 9.3 | 3 / 1,426 | 119 | 8.8 / 9.1 | 6 / 1,424 |
| Civic building | 119 | 8.7 / 9.2 | 4 / 1,430 | 119 | 8.8 / 9.3 | 5 / 1,429 |
| Bathroom | 120 | 8.6 / 8.8 | 0 / 1,436 | 118 | 8.8 / 9.5 | 8 / 1,421 |

Across the 168 seconds, 19,970 of 20,016 updates met the 60 Hz budget (99.77%). Nine took over 25 ms, none over 50 ms. The worst was 42.2 ms. The store's GPU p95 varied from 18.82 to 6.63 ms on the same player between attempts. These are whole update intervals, including presentation waits. They do not measure display scanout. Variation across passes limits any estimate of the gain due to the timer alone.

### Packaged walks and streets

Replayed both seeds from the extracted player. The four short windows from the first table now ran with VSync 0, target 120. Every frame was focused and full size. The percentage within budget rose from 91.78% in the original player to 99.26% in this run. The controller walked the same distances at the same floor offsets in all 42 visits. The nine recorded track values matched exactly in all fourteen rooms. The 2,016 recorded images use the separate 30 Hz capture clock.

| Station | FPS | p95 ms | p99 ms | Peak ms | Late / frames | Median draws |
|---|---:|---:|---:|---:|---:|---:|
| 20261107 kitchen | 120 | 8.7 | 8.8 | 8.9 | 0 / 480 | 1,004 |
| 20261107 office | 113 | 16.0 | 17.1 | 25.4 | 14 / 454 | 1,460 |
| 20261108 living room | 120 | 8.7 | 8.8 | 8.9 | 0 / 480 | 804 |
| 20261108 office | 120 | 8.6 | 8.6 | 8.7 | 0 / 480 | 1,276 |

The [Northbridge test](../../tools/geography/coast/stress.py) ran separately at 1920 × 1080 with `--fixed-scale --jobs 0`. In two twenty-second samples, 4,792 of 4,794 frames were within budget. The preceding four-second checks in Gullhaven, the avenue and the market also ran with full focus and had no misses in 1,439 frames.

| Station | FPS | p95 ms | p99 ms | Peak ms | Late / frames | Median draws |
|---|---:|---:|---:|---:|---:|---:|
| Avenue | 120 | 8.5 | 8.7 | 10.1 | 0 / 2,399 | 1,000 |
| Market | 120 | 8.6 | 8.8 | 21.4 | 2 / 2,395 | 954 |

### General tour

The standard 1600 × 900 tour launched with High, VSync 0, target 120 and adaptive scaling inactive without the fixed-scale test flag. All nine windows stayed at 100%. The start camp, strategic view, rain and five regional stops kept focus. Their p95 values ranged from 8.5 to 8.8 ms. Eight of those 3,342 frames exceeded 16.67 ms and three exceeded 25 ms. The longest took 28.7 ms at Eastgate. The night settlement window was in the background for all 257 frames (p95 16.6 ms, 11 late). Excluded it from the eight foreground windows.

The separate driving sample recorded 2,489 frames at 8.3 ms median, 8.6 ms p95 and 8.8 ms p99. The largest grip error on the silo was 0.07 mm in both directions. The tour produced 159 screenshots, zero failed checks, zero logged errors and an unchanged save folder. The local comparison in `Builds/Hearth/` includes the controls, per-room reports, timings, unretouched comparison frames and the 67.2-second walk recording.

## December 31, 2026 · Furnished interiors

Apple M2 Max, macOS 27.2.1, Unity 6000.3.28f1, Metal, IL2CPP, 1600 × 900. Compared the same survivor on Kessel Coast in seeds 20261107 and 20261108 with the pre-interior build. For each of 14 rooms the route ID, all nine track coordinates, three printed walking distances and the floor height error matched the reference. Each version recorded 2,016 frames at a fixed 30 Hz. A fixed recording rate is not a frame-time benchmark.

The first control attempt found no free walk in Queen's Tower room 2B. The unchanged repeat succeeded. A separate physics test reproduced a blocked capsule above a retired shell and confirmed clearance in the same frame after deactivation. The walk now waits for the floor and its lighting, synchronizes transforms and still checks the original clearance and travel thresholds.

The packaged game was extracted from the ZIP and its signature verified. The standard tour of the same build produced 159 screenshots, zero failed checks, zero logged errors and an unchanged save folder. The 42 walks exercised a kitchen, living room, two flats, two stores, two offices, two hotel rooms, the town hall, the library and two bathrooms. This is a sample of the [two plan surveys](../world/COVERAGE.md#interior-wall-survey-december-31). The second bathroom is tight enough that the actor fills the camera near the end. The still comparison uses frame 5 for that room, 24 elsewhere, with offsets of 48 and 96 for night and outage.

The Editor had serialized the URP upgrade on the material assets but the project still recorded version 9. Compared all 20 material assets with the graphical copy and carried over the version 10 project settings it saved. The next batch run had zero upgrader reimports, unsupported shader messages or C# warnings. The resource shader test passed on Metal. Neither the final build nor its player logged shader compiler warnings or Mono finalization notices.

The first full-scale playthrough lost focus in both offices. Repeated both seeds and retained the complete four-second windows with every frame in focus at 100% render scale. The table uses the repeat for the first seed, the initial full-scale house visit for the second seed and the repeat for its office. These are elapsed wall times outside fixed-step recording.

| Seed and room | Control p95 | New p95 | New frames | Median draws before → after |
|---|---:|---:|---:|---:|
| 20261107 kitchen | 11.4 ms | 13.4 ms | 319 | 1,074 → 1,094 |
| 20261107 office | 10.0 ms | 17.7 ms | 263 | 1,633 → 1,680 |
| 20261108 living room | 12.7 ms | 21.7 ms | 298 | 871 → 881 |
| 20261108 office | 14.8 ms | 24.6 ms | 296 | 1,386 → 1,402 |

All 1,800 control and 1,176 retained candidate frames ran at full scale. None of the candidate samples exceeded 50 ms, but three p95 values exceeded the 16.67 ms target. Other applications were active during the comparison. GPU p95 in the second office ranged from 6.88 ms to 31.23 ms across visits, including the excluded background window. The measurements do not isolate the cost of the new meshes. Check the same tracks on an idle Mac before using these figures to estimate graphics headroom.

## December 31, 2026 · Metal compilation and Hub

Apple M2 Max, macOS 27.2.1, Unity 6000.3.28f1. Compared the six-worker IL2CPP build with the previous two six-worker logs. Metal reported 13 warnings in street lighting, four in wall reflections, two in car lighting, one in the character rim and four in Effekseer flipbook indexing. The new build compiled the changed shaders locally and logged zero shader warnings in 853 seconds. Both branches of the separate shader check passed across 108 pass and keyword combinations. A signed frame offset comparison covered 262,272 combinations with 1 to 128 columns. Verified the universal app signature and the absence of the Editor plug-in.

The previous graphical run with a listener enabled had one debugger socket warning at shutdown. Opened an isolated copy through Unity Hub on the Mac with the project launch argument set. Confirmed `-useHub`, `-hubIPC` and `-disableManagedDebugger` in the Editor log. Main.unity loaded, all four ordered state changes ran, Mono cleaned up and the process exited with zero debugger and thread notices. Removed the test registration and verified the launch argument for the main checkout independently. This setting stays on the Mac.

## December 31, 2026 · Mac Editor shutdown

Apple M2 Max, macOS 27.2.1, Unity 6000.3.28f1, arm64, Metal. Counted `may have been prematurely finalized` in the complete Editor logs after process exit. The first five rows compare independent empty projects from [the shutdown check](../TESTING.md#mac-editor-shutdown). The last three compare the December 30 AFTERFALL logs with the same tests and build settings on this Mac.

| Editor run | Workers | Before | With plug-in |
|---|---:|---:|---:|
| Cold import | 0 | 1 | 0 |
| Warm import | 3 | 3 | 0 |
| Warm serial | 0 | 1 | 0 |
| No graphics | 0 | 1 | 0 |
| Enter and leave Play Mode | 0 | 3 | 0 |
| EditMode, 3,247 passed and 2 explicit | 0 | 1 | 0 |
| PlayMode, 461 passed | 0 | 3 | 0 |
| Mac IL2CPP build | 6 | 8 | 0 in both runs |

A temporary thread trace matched the six job workers and the preload manager to seven messages. An eighth appeared before batch shutdown on builds where the analytics dispatcher entered Mono on a CloudJob worker. Tracing that worker in a graphical session showed the same small ID at registration, stop and exit after the fix. Removed the probes before the final test and build runs. The counts depend on which workers entered Mono.

Imported AFTERFALL without a Library cache at three workers. Verified both domain reloads in the graphical control and twice in the full project using the Mac launcher at the default worker count. A first graphical attempt waited on a modal and another timed out before Play Mode. Neither counts as a pass. The successful runs explicitly opened Main.unity and recorded all four ordered state changes, Mono cleanup and exit code zero. None of the 13 corrected Editor logs had thread notices, debugger listener errors or temporary allocator diagnostics. With the managed debugger enabled, a separate run had zero thread notices and one `Unable to listen on` message on exit. The launcher leaves the listener off for that process. The raw controls, XML, logs, scene driver and `shutdown.csv` are under `Builds/EditorExit/reports/` locally.

Both universal IL2CPP builds passed strict signature verification and excluded the Editor plug-in. Both still reported the 24 shader warnings recorded in earlier builds. The 1600 × 900 Millbrook Valley ladder run on Metal measured 0.06 mm maximum grip error in 1,750 frames up and 1,452 down. The player logged zero errors and zero thread notices and left the save folder unchanged.

## December 30, 2026 · Silo grip and macOS shutdown

Apple M2 Max, macOS 27.2.1, Unity 6000.3.28f1, Metal. The control is the game at `c5c62ec9`. Its standard tour measured a 6 cm miss and 12 Mono thread finalization notices after the last line of the report. The two 30 Hz control clips also recorded 12 notices each.

### From the first rung to the landing

Repeated the [ladder checks](../TESTING.md#silo-ladder) against both rigs. In PlayMode the 9 m ladder is rotated by 37° at (284, 18, 124). The test walks every step at 0.6 m/s in both directions at 30, 60 and 120 Hz. The values below are the maximum distances between the skinned hand’s grip marker and its target, including the hand moving to the next hold. A transfer deliberately clears the steel. The former solver could miss in either direction at a folded elbow. On the second body the brief peak at 7.51 m was easy to miss at 30 Hz.

| Model | Control up / down (mm) | New up / down (mm) | Peak palm error | Peak wrist bend |
|---|---:|---:|---:|---:|
| survivor_m | 55.358 / 55.367 | 0.066 / 0.063 | 0.03° | 59.8° |
| survivor_f | 129.609 / 132.325 | 0.062 / 0.062 | 0.03° | 62.6° |

The physical contact check bakes the visible mesh at 3 and 9 m. For each distal finger bone it takes the nearest vertex assigned to that bone against the ten-sided section drawn by the silo builder. Negative values mean penetration. The 40 samples cover both hands, both survivors and both sections. These are two planted poses, not a continuous skin collision survey.

| Model | Rung (mm) | Upright (mm) |
|---|---:|---:|
| survivor_m | −0.96 to −0.11 | −1.16 to +0.88 |
| survivor_f | −1.07 to +0.50 | −1.12 to +1.56 |

Millbrook Valley, Survival seed 20261107. At 1600 × 900 on the regular clock the isolated scene sampled 1,784 frames up and 1,796 down. From the first full support the worst errors were 0.06 and 0.07 mm, with 0.03° palm error. The largest ankle miss going up was 5.83 mm and the shoulder stayed at least 0.36 m from its hold on the uprights. The survivor stood on the landing and returned to the foot. At 1280 × 720, locked 30 Hz and full scale, both models peaked at 0.06 mm over 450 frames each way. Each recording follows the upper 2.4 m for 120 frames from each side. The landing briefly masks a hand in the reverse view. The logs include those frames.

### Packaged player and shutdown

The standard Mac build used the project’s IL2CPP entry point and three job workers. The executable, UnityPlayer and GameAssembly each contained arm64 and x86_64. Checked the ZIP checksum and verified its ad hoc signature before and after extraction. The extracted app ran on Apple silicon. The raw log reached input shutdown in all eight runs (the isolated scene before packaging, both motion studies, one full tour and four regional tours). Every run had zero failed checks, logged errors, thread finalization notices, exceptions and JobTempAlloc notices. As a negative control the new scene runner rejected the prior Mono build after a successful ladder trip with zero tour errors and 12 notices.

The 1600 × 900 tour in the extracted player decoded all 159 expected PNGs and left the save folder unchanged. It measured 0.06 mm at worst in 1,301 frames up and 1,060 down. The standalone player and the Unity Editor have separate runtimes. The Editor on this Mac still uses Mono and issued eight thread notices during the six-worker build, three in PlayMode and one in EditMode. An intermediate headless test batch also waited in `mono_domain_try_unload` after writing the XML and was stopped. Both final test batches exited successfully. The build had the same 24 shader warnings noted in earlier measurements.

### Frame times at fixed 3D scale

These are wall times at 1600 × 900. The first four intervals come from the full tour while EditMode ran in another project copy. The last five come from a single replay with the Editor closed and the same player, seed, resolution and region stages. All 1,754 replay frames had focus and full scale. The full tour and the first three regional replays lost focus in one or more regional stages. Those intervals were excluded. Background load varied, with a one-minute system load average of 49.59 just after the final replay. Treat the results as observed timings on a shared machine. They do not isolate the cost of the new backend.

| Stage | Frames | Mean ms | p95 ms | Maximum ms | Over 16.67 ms |
|---|---:|---:|---:|---:|---:|
| Valley camp | 600 | 8.3 | 8.9 | 9.5 | 0 |
| Strategic view | 357 | 8.4 | 9.4 | 15.5 | 0 |
| Settlement rain | 323 | 9.3 | 12.4 | 14.2 | 0 |
| Settlement at night | 251 | 11.9 | 17.0 | 25.4 | 26 |
| Region camp | 358 | 11.2 | 13.5 | 30.9 | 3 |
| Ashford | 456 | 8.8 | 12.2 | 43.8 | 6 |
| Eastgate | 317 | 9.4 | 13.8 | 52.0 | 11 |
| Pinecrest | 313 | 9.6 | 20.6 | 38.8 | 18 |
| Northgate | 310 | 9.7 | 15.4 | 41.8 | 15 |

## December 30, 2026 · Second camera pass

The control is the previous Mac delivery (`b20292e5`, code `04e88901`). Motion uses the same Millbrook Valley player, Survival seed 20261107, 1280 × 720, 30 Hz and input sequence. Local media, traces and reports are under `Builds/Polish/`. The recorder queues virtual input through the usual bindings even if a window loses focus. Timing runs count actual foreground frames independently.

### Stair rail and camera

In the first pass the marker approached the rail but the palm still lay flat across a sloping section. Measuring the skinned hand revealed up to 15.44 mm of intrusion at the palm. Raising the hand alone still let the thumb enter the metal on the way up. The final hold uses the normal and upper face of the actual 50 mm square section. Solve the arm after a lateral weight shift and allow 2 mm between the open grip socket and the contact surface.

The eight PlayMode combinations bake ten poses each, covering both hands, bodies and directions on a 3.2 m rise over 5.4 m. The nearest palm vertex measured −0.53 to −0.44 mm on survivor_m and +0.34 to +0.46 mm on survivor_f. No digit went deeper. These are signed distances of the nearest skin vertices, not a triangle collision test. On the normal-clock apartment walk, the right hand held for 70 measured frames and the grip marker was at most 2.8 mm from the target. A separate close camera avoids steering the survivor off the flight to take the picture.

The first framing trial still lost a toe at the foot of the stairs. After the lens and pivot adjustment all 436 follow-camera frames across the two survivors projected both toes inside the viewport. The lowest projection was 11.8% of the image height above the lower edge. This checks framing. The replay also checks for occlusion by walls and stairs. Each flight contributed 64 firm holds per body. The worst marker distances up/down were 2.02/2.11 mm on survivor_m and 2.02/2.13 mm on survivor_f. Each body had 24 loaded intervals and 170 loaded frame samples in the barrier and stair route. The peak movement of a planted ankle or toe was 0.14 mm on both bodies. The maximum palm travel per frame on release was 11.7 cm.

### Room walks in the packaged Mac build

The reference is the previous Mac delivery. The second pass ran the same seven routes in each of two Kessel Coast neighborhoods, at 1600 × 900. Each set of 2,016 frames covers daylight, night and loss of power. Across all 14 rooms the start, finish and camera coordinates matched to the precision of the report. All 42 walked distances and floor errors matched. These are walks inside the rooms. The earlier [entrance and collider survey](../world/COVERAGE.md) remains separate.

The first office comparison showed two unpainted lines above each door. The paint now reaches the jambs even where the baseboard stops early. A mesh test counts both sides of each upper corner. Another checks four finishes in each surveyed tower, including the one with only two office floors. The library display uses one enlarged wall reservation when space permits. Floor borders share the room mesh. No new colliders, saved records, navigation holes or random draws are involved.

The stand-alone Foundry Tower test exposed a sign error in the tour. In bright light the camera had −0.30 stops of adaptation both at eye level and 2.68 m above the top floor. The old check asked for more than −0.18 stops. The game exposure is unchanged. The check now limits a drop to 40% of a positive opening or 0.01 stop, whichever is larger. It still requires a valid light map at the camera. All six regression cases passed. There were zero dark transition frames out of 23 across the three rides in the isolated test. The combined lighting, lift and walls tour passed as well.

The signed release repeated both walks at fixed scale after the door correction. The four timing intervals below use the normal clock before JPEG recording. All 1,901 release frames and all 1,919 reference frames had focus and full resolution. The reference is the saved, route-matched survey from the previous delivery.

| Seed and room | Control mean / p95 | Release frames | Release mean / p95 | Release p99 / worst | GPU p95 control → release |
|---|---:|---:|---:|---:|---:|
| 20261107 kitchen-diner | 8.3 / 8.7 ms | 480 | 8.3 / 8.6 ms | 8.7 / 8.9 ms | 6.81 → 6.91 ms |
| 20261107 Tanner Tower | 8.3 / 8.9 ms | 480 | 8.3 / 8.8 ms | 9.0 / 9.1 ms | 6.87 → 6.72 ms |
| 20261108 front room | 8.3 / 8.9 ms | 477 | 8.4 / 8.9 ms | 11.6 / 13.4 ms | 6.63 → 6.97 ms |
| 20261108 Vine Tower | 8.3 / 8.9 ms | 464 | 8.6 / 11.3 ms | 13.8 / 14.1 ms | 6.73 → 7.08 ms |

The largest difference was at Vine Tower, up 0.3 ms on average and 2.4 ms at p95. No release frame in these intervals exceeded 16.67 ms. Earlier runs varied widely, including a 21.4 ms p95 at Tanner and 21.0 ms in the control front room. Two fresh attempts with the previous package failed to find a walk in North Court. Excluded those attempts. The original control and the release both walked that apartment under all three lighting conditions.

### Bedroom door contact

The first standard tour passed, then a repeat at fixed scale caught the runner withdrawing 12.0 cm short of the panel. The old swing only stopped a hand that would penetrate. Replayed the breach from 0.86 m in front of the door and 0.54 m beside its center, reflecting the stance and testing each of the six runner models at 18, 30, 60 and 120 Hz. The old worst simultaneous reach across those 48 cases left the farther marker 359.7 mm away. This measures **both** hands at once, while the tour checks the closer one.

With the weight shift and separate supports the closest approach and worst paired contact ranged from 33.7 to 35.1 mm against the 35 mm target. The target is a grip marker inside the hand. The separate finger pad test uses skinned vertices. The normal apartment scene measured 3.5 cm and the runner broke the door. The original tour limit remains unchanged. Paired 30 Hz recordings with the same runner show one frame of contact in the control. In the revised take both markers stayed at 35.0–35.1 mm through frames 3–5. The 24-frame comparison is `door.mp4` in the local viewer.

### Frame time in the signed Mac application

Apple M2 Max, Metal, Unity 6000.3.28f1. Verified the ad hoc signature again after extracting the archive. Before the door fix the standard 1600 × 900 tour produced 159 screenshots, zero failed checks, zero logged errors and an unchanged save folder. The stair marker stayed within 3.7 mm for 68 frames on the first flight and the palm aligned with the rail. The silo is a different rig contact. The worst rung error still rounded to 6 cm over 1,260 frames, as in the previous package. No hand was over 6 cm off during the 25 approach frames. The log still had 12 Mono thread finalization notices on exit.

The standard tour changed 3D scale during the strategic view and parts of the region. Ran the region separately with `-afterfall-tour-region -afterfall-tour-fixed-scale`. All 1,653 frames had window focus at full scale in the first signed repeat. The four missing samples account for 1,327 of them. Times below are wall-clock milliseconds. The control column gives p95 from the previous package measured again on the same Mac. Each value comes from a complete, focused sample.

| Greater Millbrook | Control p95 | Frames | Mean | p95 | p99 | Over 16.67 ms |
|---|---:|---:|---:|---:|---:|---:|
| Start camp | 11.5–13.1 | 326 | 12.2 | 15.2 | 17.1 | 9 |
| Ashford bridge | 12.2–13.7 | 403 | 9.9 | 13.7 | 21.3 | 7 |
| Eastgate District | 9.2–11.4 | 278 | 10.8 | 15.3 | 15.5 | 0 |
| Pinecrest | 12.6 | 327 | 9.2 | 12.3 | 12.7 | 1 |
| Northgate Research Station | 12.6 | 319 | 9.4 | 12.5 | 16.2 | 2 |

A second regional pass with both editors closed lost focus in Ashford and Eastgate. Its valid samples at camp, Pinecrest and Northgate measured 13.7, 21.2 and 21.4 ms at p95. The paired runs at Northgate had identical median draws (523) and triangles (395,986) while GPU p95 ranged from 12.57 to 30.89 ms. Load varied even with the same view. The isolated timings do not establish a sustained frame rate. The local `Builds/Polish/reports/timing-windows.csv` retains the samples, their focus and scale counts, frame budgets and rejection reasons.

### Final tour after the bedroom door fix

The signed release repeated the full 1600 × 900 tour with fixed 3D scale. All gameplay checks passed, all 159 screenshots were present and the save directory stayed unchanged. The log had zero errors and the same 12 Mono thread finalization notices on shutdown. The stair marker stayed within 5.4 mm and 1° of the rail normal through 98 held frames. On the silo ladder the worst grip error rounded to 6 cm over 1,787 rung frames, with one of 36 approach frames beyond 6 cm. The runner at the bedroom door measured 3.5 cm.

| Stage | Focused frames | Mean ms | p95 ms | p99 ms | Maximum ms |
|---|---:|---:|---:|---:|---:|
| Valley camp | 597 | 8.4 | 9.0 | 10.6 | 14.7 |
| Strategic view (repeat) | 360 | 8.3 | 8.7 | 9.0 | 9.2 |
| Settlement rain | 359 | 8.4 | 8.9 | 9.6 | 12.9 |
| Settlement at night | 359 | 8.4 | 8.7 | 9.3 | 13.1 |
| Greater Millbrook camp | 478 | 8.4 | 8.9 | 9.1 | 16.6 |
| Ashford bridge | 479 | 8.3 | 8.8 | 9.5 | 13.0 |
| Eastgate District | 360 | 8.3 | 8.6 | 9.1 | 9.3 |
| Pinecrest | 360 | 8.3 | 8.8 | 9.4 | 9.6 |
| Northgate Research Station | 359 | 8.3 | 8.6 | 9.1 | 9.5 |

All 1,558 frames at the four previously missing locations had focus at full scale, with no frame over 16.67 ms. The first strategic view sample had focus for only 217 of 358 frames. Repeated the same stage in the same signed application with fixed scale. Only the fully focused repeat appears above.

### Arm transitions

Peak travel of either grip in one frame relative to the moving body, in centimeters. For the axe, the lift spans frames 224–230 and the downswing spans frames 231–235. The side recording widens for the axe head. The gun camera crosses to the other shoulder to keep the tree out of the line of sight. Neither angle affects the world-space measurement.

| Transition | Male control | Male revised | Female control | Female revised |
|---|---:|---:|---:|---:|
| Draw and aim a pistol together | 28.6 | 15.7 | 27.7 | 15.0 |
| Raise the pistol from ready | 17.6 | 11.4 | 17.6 | 11.4 |
| Draw shotgun | 21.8 | 10.6 | 20.1 | 9.8 |
| Stow shotgun | 21.1 | 10.4 | 20.0 | 9.8 |
| Draw rifle | 24.7 | 12.1 | 22.4 | 10.9 |
| Stow rifle | 23.6 | 11.6 | 22.2 | 10.9 |
| Lift axe | 32.2 | 17.2 | 32.3 | 16.5 |
| Swing to contact | 35.0 | 20.7 | 34.6 | 20.7 |

An intermediate lift still had a 22.3 cm step on the female body in the standalone take. The forward grip position reduced the peak across eight starting phases and headings per body to 16.8 cm in PlayMode. Both standalone player captures are included above. Timing during recording and any background samples are excluded from performance results.

## December 30, 2026 · Close camera review

### Hand contact

Unity 6000.3.28f1, macOS Mono player on Apple M2 Max, Metal. Millbrook Valley, Survival seed 20261107, clear at 10 a.m. on the field. The motion scene uses 1280 × 720, with a four-second wall-clock sample before recording. Compare only matching rows. The 1600 × 900 apartment and fight checks use separate cameras and do not enter these timings.

The control has the presentation from `5ac69110` with the capture code added. Each survivor has 342 frames of hands, 319 of movement, 270 of actions and 414 of firearms. Local files are under `Builds/Astra/before` and `Builds/Astra/after`. The combined movies show the control on the left and the new player on the right, with the two survivors in separate rows.

| Bottle, normal clock | Control mean / p95 | New mean / p95 |
|---|---:|---:|
| survivor_m | 8.7 / 11.8 ms | 8.6 / 11.2 ms |
| survivor_f | 8.7 / 9.7 ms | 8.6 / 10.2 ms |

These short samples show ordinary run-to-run variation. For the bottle, the worst distal penetration in model coordinates fell from 26.5 mm to 1.0 mm on survivor_m and from 23.3 mm to zero on survivor_f. The original objects inherited body scale. The new objects have unit world scale. Across the hands reel, peak left palm displacement between adjacent frames fell from 91.5 to 37.6 cm and 90.9 to 35.1 cm respectively. The fastest motion is now the abrupt pistol raise, which needs separate attention with the weapon transitions. The selected object still appears during the opening gesture.

In PlayMode, 106 distances on the baked skin ranged from −4.81 to +9.51 mm. The low and high readings were the support thumb and little finger on the rifle. The test samples the nearest vertex assigned to each contacting distal phalanx against the grip section. It covers both bodies, nine objects and a horizontal counter. It does not bound penetration for the entire hand, every frame or every catalog item. The pistol support hand cups the other hand. The index is off the trigger in this measurement.

The apartment run opened the counter and shelf immediately and measured the grip marker 1 cm from each surface with the palm facing down. On the first flight it measured a worst marker gap of 4 cm and a 5° palm error over 233 frames at full weight. The marker is in front of the palm bones. These are separate from pad distances. The entrance knob was within 1 cm and 21°. Opening it restored a complete agent path to floor two. The gallery rendered 388 items on 65 pages. No outside model or clip is used in this change.

### Stride and traversal

Same player, field and clock as the hand study. Added a 274-frame route with a 57 cm barrier and both directions on the Millbrook stairs, plus 70 frames through window `millbrook_apartments:window:0:n-62`. Rebuilt the control with these routes before changing movement. With the jump button held for one frame both players cleared the barrier. Root rise fell from 96.2 to 75.9 cm, with 14 frames of the step-over pose. The controller stayed active. The stair route reached both landings and the window route ended on the ground outside.

For each continuous interval of at least two loaded frames, measure the greater of the visible ankle and ball displacements from their initial positions in world space. Figures are in millimeters, rounded to the CSV precision. The control column measures displacement over the corresponding frame numbers. The old motion has no support flag, so the control can include a moving foot, especially at a reversal. It is not a slip estimate from separately labeled old contacts.

| Reel and body | Intervals / samples | Matched control mean / peak | New mean / peak |
|---|---:|---:|---:|
| Steps, male | 26 / 117 | 123.01 / 617.17 | 0.05 / 0.10 |
| Steps, female | 26 / 117 | 122.89 / 625.29 | 0.04 / 0.14 |
| Traversal, male | 24 / 170 | 315.77 / 474.85 | 0.07 / 0.14 |
| Traversal, female | 24 / 170 | 315.21 / 475.06 | 0.07 / 0.10 |
| Low stair camera, male | 19 / 140 | 182.99 / 380.83 | 0.10 / 0.14 |
| Low stair camera, female | 19 / 140 | 182.13 / 378.70 | 0.09 / 0.14 |

For the low-angle comparison the controller walked all 218 frames. The camera would be outside the wall before frame 10 and at frame 190. Both encodes keep frames 10 through 189. The recorder makes the same cuts. The separate apartment tour recorded 241 frames on the railing with maximum marker error 3 cm and maximum palm angle 9°. The door, counter and shelf measured 0, 1 and 1 cm respectively.

An initial attempt passed a flat-floor test but slipped 105.79 mm on the stairs and 54.82 mm on the first backward step. Sampling the height again at contact, keeping the pelvis within reach and moving the landing point under the new direction corrected both. The check covers full support only. It cannot certify sole clearance on every rendered tread or contact through a heel roll. In the follow view the stair landing also hides part of the body.

The four-second bottle samples bracketing the traversal work went from 8.3 / 8.8 ms to 8.4 / 8.6 ms on the male body and from 8.3 / 8.5 to 8.4 / 8.8 ms on the female body (mean / p95). These are normal-clock samples. JPEG capture times are excluded.

### Reaches, tools and firearms

Added two control routes with the same original player presentation. `work` has 166 frames per body with the cabinet, fuel can and door. `load` has 240 frames and shows the other side of the three weapons. Review these along with `actions` and `weapons`. During the firearm run a branch briefly hides the rifle. The closer camera in `load` keeps the support hand visible.

| Peak palm travel in one 30 Hz frame relative to the moving root | Male, control → new | Female, control → new |
|---|---:|---:|
| Ground pickup | 43.0 → 12.1 cm | 39.0 → 12.7 cm |
| High pickup | 82.5 → 20.1 cm | 78.2 → 19.0 cm |
| Pistol sequence | 38.5 → 17.6 cm | 36.9 → 17.6 cm |
| Shotgun sequence | 51.3 → 21.8 cm | 50.8 → 20.1 cm |
| Rifle sequence | 52.2 → 24.7 cm | 51.7 → 22.4 cm |

Take the larger movement of the two grip markers, excluding cuts between cases. This measures hand speed and discontinuities together. The first drawer pull peaked at 32.5 and 30.9 cm, up from 17.7 and 17.0 cm reaching to the lid. See the corrected pull below. The closer handle changes the approach on four frames of the work route. The action clock and contact fraction are unchanged. The other three routes matched every recorded action state.

In 60 Hz PlayMode samples, the six pickup targets at 7, 90 and 182 cm came within 1.0 mm of the grip marker. The torso dropped 43 cm on the low reach. During reload the support marker came within 20.6–23.2 mm of the feed point, leaving space for the cartridge or magazine. Barrel error after settling was below 0.1°. A first pass swung the butt into the shoulder on reload. Keeping it in front of the shoulder and rotating around the stock corrected this. In the 30 Hz axe test the other hand now catches the shaft during the rise, with a peak step of 33.4 cm. The short windup and equipment changes are still quick. The test does not measure continuous finger clearance on a moving tool.

The four-second field sample preceding the firearm run measured 8.3 / 8.9 ms and 8.4 / 8.9 ms mean / p95 respectively with both survivors, against the control rows above. Capture and encoding time do not enter these figures.

### Room walks and fittings

Same Mac, Unity version and Metal player as above, 1600 × 900. Recorded the interior control from `5ce3494b` with the walk harness. Each package has 2,016 frames covering 14 spaces and three takes per space. The player starts inside each room, walks at 30 Hz and stops. The comparison uses a fixed eye with a moving look target. It samples a house, apartment, store, office, hotel room, public building and bathroom in each of two parts of Northbridge. The supply is normal at 11 a.m. and 9:30 p.m. and cut for the last take. A closed shop or a home whose lamps are off may look similar in the two night takes.

The first new pass had 147,172 fittings. Foundry Tower still had a large bare landing. Adding seating beyond the lift brought the first seed to 150,304. This includes all 131,317 in the preceding control. The [coverage table](../world/COVERAGE.md) separates generated counts from the physics checks. The `room_lift` tour held a valid room map on all 19 transition frames on the trip from floor indices 1 to 4, 19 and back.

The 16 reach samples on eight furniture types measured 3.6–17.7 mm between the grip marker and the requested point. This is a different measurement from the finger pads. A first pass missed the low armchair on survivor_f by 109.1 mm. With the new knee and shoulder bend the gap was 4.3 mm. On the store shelf, the stock used to lie on the approach at the same depth as the palm. Across four shelf meshes the closest fingertip vertex over the 60 Hz reach stayed 38.5 mm (male) and 42.7 mm (female) in front of the stock. This is clearance to background cartons, not a held item.

The normal-clock samples below last four seconds each. They exclude JPEG capture. A preliminary run allowed adaptive rendering and the new player used 75% scale throughout the first house, compared with 100% in the control. A second run locked the scale but lost focus during three samples. The final paired runs used `-afterfall-tour-fixed-scale`. All 3,834 sampled frames had focus and full resolution. The editor was running simulation tests in the background.

| Seed and room | Control mean / p95 | New mean / p95 | GPU p95 control → new |
|---|---:|---:|---:|
| 20261107 kitchen-diner | 8.3 / 8.8 ms | 8.3 / 8.7 ms | 6.75 → 6.81 ms |
| 20261107 office | 8.4 / 8.8 ms | 8.3 / 8.9 ms | 6.28 → 6.87 ms |
| 20261108 front room | 8.3 / 9.0 ms | 8.3 / 8.9 ms | 6.80 → 6.63 ms |
| 20261108 office | 8.3 / 9.3 ms | 8.3 / 8.9 ms | 6.88 → 6.73 ms |

These scenes were near the 120 Hz cap. The measurements show no appreciable increase in wall time here. The first office had a 0.59 ms increase in GPU p95. This run cannot establish equal performance at uncapped frame rates, other quality settings or during a streaming spike.

### Stair release on replay

Replaying the four increments together at `d52e72c0` showed that the elbow could reverse after the last post. In `traverse` the right palm jumped at frame 141 going up and the left at 252 coming down. The former solver kept reaching for a world point after it was behind the shoulder. A second, smaller jolt came from lowering the hips by as much as 8 cm in a single frame when the opposite heel landed.

| Peak travel of either palm relative to the body in the last 18 walking frames | Four increments | Local release and earlier knee bend |
|---|---:|---:|
| Up, male | 68.9 cm | 12.1 cm |
| Up, female | 66.4 cm | 12.2 cm |
| Down, male | 75.8 cm | 12.3 cm |
| Down, female | 72.9 cm | 12.3 cm |

These measurements use the same route, buttons, cameras and 30 Hz clock. They include the free arm swing. The 20 cm check separates a reversal from a fast but continuous return during this short window. It does not measure the initial grasp. The updated ankle and toe table above includes the repeat of the low camera. Across 138 support intervals the maximum drift remained 0.14 mm. The apartment scene measured up to 4 cm marker error and 7° of palm error over 244 frames of rail contact. The elbow can still be close to full extension.

Eight new PlayMode cases sample eight gait phases each, on both bodies, on either side of the stairs, at 30 and 90 Hz. The largest single step after release was 12.2 cm at 30 Hz and 5.1 cm at 90 Hz. The last held marker was at most 3.7 cm away. All 381 Metal tests passed. The local package passed deep strict verification after extraction.

### Pulling a drawer

The replay at `07a322a0` exposed a backward tilt of the chest when the moving knob came under the shoulder. Frame 26 on survivor_m and frame 24 on survivor_f showed the free arm traveling 32.4 and 30.9 cm in one tick respectively. The moving face also displaced the knob 36 mm on the first frame of the pull. The closed and moving knobs now start together. The character bends at the knees and draws back the elbow.

At the same 30 Hz, peaks across the entire drawer reach fell to 15.6 and 14.8 cm. Both now occur on the approach at frame 13. From frame 18 through 29, covering the pull and release, the peaks were 12.0 and 11.4 cm. The measurements use the larger root-relative displacement of the two grip markers, not the position of a fingertip. Eight PlayMode cases on both sides of the chest put the right grip within 9 mm of the knob at the gameplay contact. Peak travel after contact measured at most 11.6 cm at 30 Hz and 4.3 cm at 90 Hz. All 389 Metal cases passed.

One rejected take had zero focused frames out of 455. The trace showed the intended keys but the player stayed in place with the can and missed shots. The new response checks reject this recording. On the repeats the bottle samples preceding `actions,work,weapons,load` were fully focused with 480 and 479 frames. Mean / p95 measured 8.3 / 8.8 ms and 8.4 / 8.9 ms respectively, at full 1280 × 720 resolution. Both players moved with the can, opened the door, fired and reloaded all three weapons. The signed ZIP passed deep strict verification after extraction.

### Packaged player at `04e88901`

The standard 1600 × 900 tour finished with 159 screenshots, zero failed checks and zero logged errors. It verified that the player's save folder stayed unchanged. The counter and shelf marker gaps were both 1 cm. The rail marker peaked at 4 cm and the palm at 9° from down across 244 engaged frames. A separate apartment run measured 7°. The standard log still had 12 Mono thread finalization notices at shutdown.

| Focused wall-clock sample | Frames | Mean / p95 |
|---|---:|---:|
| Valley start camp | 596 | 8.4 / 9.0 ms |
| Strategic view | 360 | 8.3 / 8.6 ms |
| Settlement rain | 353 | 8.5 / 9.7 ms |
| Settlement at night | 341 | 8.8 / 11.8 ms |
| Region start camp, fixed-scale repeat | 479 | 8.4 / 8.8 ms |

All five rows used full resolution. The night sample included one collection and two frames over 16.67 ms, with a 30.7 ms maximum. The first four rows come from the standard run. Its region scenes lost foreground focus and used adaptive scaling. Repeated the region stage with `-afterfall-tour-region -afterfall-tour-fixed-scale`. Only the region camp had a repeat with focus throughout. The final package therefore has no comparable readings for Ashford, Eastgate, Pinecrest or Northgate. The paired interior samples above retain full focus and fixed scale. An intermediate tour with other jobs running on the Mac was excluded from the timing comparison.

### Full macOS run at `d52e72c0`

The bottle check on this packaged player measured 8.3 ms mean on both bodies, p95 9.1 ms for survivor_m and 8.8 ms for survivor_f. Both intervals had full focus. The last review replaces the hand study from the first increment with one that includes the later changes to the carry arm, grip and weapon switches.

The default valley and region tour recorded 159 screenshots, zero failed checks and zero logged errors. All nine wall-clock samples kept focus. Means ranged from 8.3 to 8.5 ms, p95 from 8.6 to 9.1 ms. The camera near the stair landing can briefly lose the legs. At the store counter and open shelf the marker was within 1 cm of its target. On the way up the rail the marker error peaked at 5 cm and the palm angle at 10° across 246 frames above 95% engagement. Ladder grips reached 6 cm error in the transition to the uprights. The support figure for a rail or rung measures a moving rig marker and is not a fingertip measurement.

Both seed pairs matched all 14 room and parcel choices, every camera and route offset at the precision of the report, and all 42 walked distances to the centimeter. Each plan received a separate use and geometry check on the first seed. Public waiting rooms and some office bays have visibly similar finishes. Details on a desk follow the desk when it is removed. Tableware and paper are part of the mesh.

The build logged 24 shader warnings, the same count as the prior repair build. The separate shader compile check passed 108 variants. The Mono shutdown messages remained after the test and tour results had been written. The general tour had 12 such messages. Signed the local copy of the bundled Effekseer library and the universal macOS app ad hoc. The extracted ZIP passed deep strict verification. This local review package has no distribution signature or notarization.

## December 29, 2026 · Final repair pass

### Millbrook Valley and Greater Millbrook

Unity 6000.3.28f1, regular macOS Mono player on Apple M2 Max, Metal, High, 1600 × 900. Seed 20261107, Survival, default tour survivor, unmodified player at `546d5302`. This was a functional run with other work on the machine. All nine sampled intervals had focus. The complete valley and region tour took 159 pictures with zero failed checks and zero logged errors.

| Tour stage | Observation |
|---|---|
| 20h, cast | The original water query included damp gravel. The new float was within 3 cm of the surface over at least 10 cm of water. |
| 52b, shelf | The survivor stepped from 0.8 m to 0.6 m, reaching the front at 1 m high. |
| 55a–c, silo | The climb sampled 926 frames on the rungs. The worst palm angle was 25°. One of 37 frames during initial engagement was more than 6 cm off. A separate sweep of the last two meters peaked at 55.2 mm. |
| 66a–b, sedan | The first contact trace found the survivor pushing the open door and moving the car 82 cm. On the final approach and search the car moved 0 cm. The palm was within 14° at contact and 32° through the swing. The hand was 49 cm from the center of the cabin and 29 cm short of the target. |
| 70, pump | The can gained 8.4 L in seven seconds and the tank lost the same amount. The survivor stood 4 cm above the base with the nozzle in hand. |
| 80–81, Ashford | No asphalt in 220 samples beneath the deck. Navigation found a path from bank to bank and the pickup crossed. Mean 8.5 ms, P95 9.1 ms, P99 15.2 ms across 470 focused frames at the bridge. |

The final player at `abee6e3b` repeated the same tour with all 159 captures, zero failed checks, zero logged errors and focus throughout all nine samples. The silo climb covered 1,791 frames on the rungs. During initial engagement one of 36 frames exceeded 6 cm. On the final uprights the largest gap was 4 mm. The sedan moved 0.0 cm during approach and search. All 220 samples beneath the bridge were clear of asphalt. The pickup crossed again. The 480 Ashford frames averaged 8.3 ms with P95 8.8 ms and P99 9.1 ms. This was a functional repeat with other work on the Mac.

The full drive at 22:30 produced a veil over the blue sedan that the shorter vehicle tour missed. A diagnostic pass at the same stop retained the veil with bloom clamped to 6, bloom intensity verified at zero and the lights switched off in turn. On the clean run, 62b shows the veil, 62c removes only tire particles and 62d shows the normal view three seconds later. The veil was gone in both later pictures. The lighting settings are unchanged.

The regional leg of the diagnostic pass lost focus. It sampled only four frames at Pinecrest, missed two travel deadlines and failed the discovery check. Its timings are excluded. The clean repeat reached all five locations. The terrain upload previously emitted four warnings about releasing the active render texture. Both the clean tour and PlayMode log recorded zero after restoring the previous render target.

### Save and balance checks

The two explicit tests ran separately under .NET 10 at `abee6e3b` during the functional review. The Survival coast save at seed 20261107 included 2,500 added crates, 2,546 structures in all and 985 nodes. The test reported 1,746 KB of serialized text. Best of eight independent samples in milliseconds were 2.8 for mapping, 1.9 for the detached snapshot, 112.1 for serialization and checksum, 7.5 for disk and 126.3 for the full single-threaded operation. Each minimum can come from a different run.

Across five valley seeds per difficulty, the bot survived a median 7.0 days on Exploration, 6.5 on Survival and 4.7 on Hardcore, with a seven-day cap. Both coast runs reached the three-day cap. These are scripted survival checks. They say little about how a player would fare.

### Visual checks in the player

At the same resolution, the approach covered six windows of a house and eight of a store at five distances between 26 and 8 m, under four lighting conditions. The same lamps stayed on throughout. The store shelves still lose contrast near 15 m during the transition from the painted room. The Low profile omits some distant trim. The Kesselmouth check found road paint at 671 of 671 points in three street samples. This measures the painted surface only.

The first bus scene logged a thread abort in the forest ambience after its report ended. The bootstrap now joins the audio worker on exit, after it finishes its current recipe. The sound checks measure computed samples and device output. The simulated device change at `955a97a6` restored ten of ten required loops. The sound and bus groups both exited cleanly. A listening test is still needed.

The first run through all 23 groups at `546d5302` took 1,568 pictures. Six checks failed in five groups. The pictures also showed a settler standing in the side of a ridge tent and a hatchback lifted by commuter traffic after advancing the clock. In the repeated collision at `955a97a6`, the warning preceded the bus by 4.5 s. The bus hit the sedan at 8.3 m/s and the body condition fell from 100 to 91.

The repeat in the woods measured the cut against the scaled stump. The end was 0.399 m from the base, 8.0 cm beyond the stump and 13 cm above the ground. All 40 sampled trunks were excluded from the walkable surface. The two rear views per vehicle showed the red pools disappearing from the road with the pickup tailgate down and the van doors open.

The character gallery recorded 69 pictures for 15 rigs. The group views and close-ups show the clothing colors and plain shoes. The single wide shot of 388 tools in hand came out blank. The four tool close-ups were visible. The gallery does not establish that all tools sit correctly in the hand.

The smoke comparison originally sampled a square 1.25 m above the feet. A leaning figure could leave that square. With the cloud thinning, only 7% of the contrast remained for an infected 2.1 m away. On the repeat from outside the cloud, a visible figure at 13.3 m retained 5%. The revised measurement follows the posed chest and compares four images with and without smoke and people. The acceptance limits remain above 8% in sight and below 16% when hidden.

At `abee6e3b`, the outside view measured 1% at the hidden figure and 17% at the visible one. With 3.5 s left in one cloud, the two visible figures retained 79% and 44%. The three hidden figures retained 14%, 2% and 4%. With two clouds the largest hidden share across three samples was 9%. Both the minimum contrast in the shader and the place sampled changed, so the difference in the two runs cannot be attributed to the shader alone. One light cast shadows during the indoor blast. Only the kitchen window lit up in the street view.

In the tent scene the settler woke up 66 cm beyond the canvas. The infected stood on the other side, 45 cm clear. These distances use local coordinates in the pitched tent at the instant of the photograph. The earlier batch run provided positions only. It had no screen and produced capture errors, so it was excluded from the visual results.

At Gullhaven at dawn the first bus advanced 11.9 m in 8.5 s and appeared in two of three departure pictures. The route check now considers traffic approaching the departure lane. Eight of the 16 candidates had traffic on the way. The selected route kept the bus in view for 96% of the check. It covered 25.0 m in 8.5 s. Northbridge in rain, Millbrook at night and the final evacuation also reached 25.0 m.

The original ambulance search canceled on a long first frame. The rig now measured both hands at least 14 cm over the ambulance threshold and 13 cm into the police trunk. The stretcher hid the hands in the ambulance picture. The rear doors swung 0.80 m with the survivor 1.12 m back.

### Desktop builds

Unity built both players at `abee6e3b`. The macOS universal build logged 24 shader warnings and the incremental Windows x64 build logged 42. Four per platform concern integer arithmetic in Effekseer. The rest concern possibly uninitialized lighting values. The previous foliage macro conflict did not recur. Mono logged one thread finalization notice on EditMode exit and three on PlayMode exit. The test XML recorded zero failures.

The local macOS review bundle uses an ad hoc signature on the copied Effekseer plug-in and app. Checked the signature again after extraction. Verified both ZIP checksums, the Windows archive contents and the x64 executable header. Windows performance and actual play on a PC remain untested.

### Frame times after the repairs

The regular macOS player at `abee6e3b` ran on the M2 Max with Metal, Unity 6000.3.28f1, 1600 × 900, Survival, coast seed 20261107 and the default tour survivor. High unless the stage changes it. No other builds or tests were running during these samples. All 44,712 frames in these 49 windows had focus. Each row is one sample window. Frame times are wall-clock milliseconds. GPU timings are separate Unity samples. Draw calls and triangles are medians where counters were available.

The prior P95 comes from the same tour stage at `6a091938`, matching the scene, stage name, player configuration, seed and resolution. A dash means no match. Background load differed, as did some visible traffic. A single pair of runs cannot isolate the cost of a repair. Some scenes run uncapped. Compare each stage with its own earlier measurement.

| Scene | Stage | Frames | Mean | P50 | P95 | P99 | Peak | GPU P95 | Draws | Triangles | Prior P95 |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| driving | the wheel on a country road | 360 | 8.3 | 8.4 | 8.8 | 9.2 | 10.6 | 7.05 | 638 | 896405 | 13.5 |
| driving | the wheel on a wet city street | 359 | 8.4 | 8.3 | 8.7 | 9.0 | 14.4 | 6.96 | 1662 | 2498769 | 13.7 |
| streets | Northbridge central avenue | 480 | 8.3 | 8.3 | 8.8 | 9.1 | 9.3 | 5.95 | 983 | 2131645 | 16.8 |
| streets | Northbridge central avenue in heavy rain | 479 | 8.4 | 8.4 | 8.8 | 9.1 | 15.9 | 6.03 | 1153 | 2124666 | 16.3 |
| streets | Northbridge market | 480 | 8.3 | 8.4 | 8.9 | 9.1 | 9.2 | 6.83 | 829 | 1987905 | 8.8 |
| atmosphere | a room by day | 1411 | 2.1 | 2.1 | 2.5 | 2.7 | 7.5 | 2.74 | 1232 | 1462226 | 3.4 |
| atmosphere | the avenue at full size | 1075 | 3.7 | 3.7 | 4.2 | 4.4 | 6.3 | 3.83 | 810 | 1729696 | 4.8 |
| atmosphere | the avenue at two thirds | 1042 | 3.8 | 3.8 | 4.4 | 4.7 | 5.2 | 4.13 | 884 | 1988985 | 5.9 |
| atmosphere | the city from a hill | 1779 | 2.2 | 2.2 | 2.4 | 2.7 | 6.9 | 4.33 | 513 | 875574 | 3.1 |
| atmosphere | the coast at dawn | 1880 | 2.1 | 1.3 | 7.0 | 12.0 | 17.4 | 2.90 | 417 | 262774 | 6.5 |
| atmosphere | the land from the summit | 1299 | 3.1 | 3.1 | 3.5 | 3.6 | 7.0 | 6.17 | 628 | 2155365 | 3.4 |
| atmosphere | the wood in the morning | 1103 | 3.6 | 2.6 | 10.1 | 13.2 | 18.5 | 4.45 | 750 | 2735910 | 7.1 |
| atmosphere | wet streets by night | 1170 | 3.4 | 3.4 | 4.0 | 4.3 | 7.3 | 3.40 | 500 | 782878 | 5.2 |
| citynight | a burning house after the fall | 1152 | 2.6 | 2.6 | 3.0 | 3.2 | 3.5 | 5.15 | 481 | 1176166 | 8.2 |
| citynight | the avenue at noon | 813 | 3.7 | 3.7 | 4.2 | 4.5 | 4.8 | 3.37 | 834 | 1934986 | 7.2 |
| citynight | the avenue by night, dry | 768 | 3.9 | 4.0 | 4.5 | 4.7 | 5.0 | 3.65 | 915 | 2046408 | 5.2 |
| citynight | the avenue by night, rain | 748 | 4.0 | 4.1 | 4.5 | 4.8 | 5.1 | 3.68 | 702 | 1167138 | 5.5 |
| citynight | the avenue in a storm by night | 686 | 4.4 | 4.4 | 5.0 | 5.2 | 5.5 | 3.83 | 677 | 1150849 | 11.5 |
| citynight | the boulevard after the fall | 1185 | 2.5 | 2.5 | 3.0 | 3.1 | 3.3 | 4.98 | 706 | 1604540 | 7.2 |
| citynight | the boulevard by night, dry | 641 | 4.7 | 4.7 | 5.3 | 5.7 | 6.1 | 4.01 | 887 | 2126633 | 6.5 |
| citynight | the boulevard by night, rain | 760 | 3.9 | 4.0 | 4.5 | 4.7 | 5.0 | 3.46 | 646 | 978403 | 8.2 |
| citynight | the boulevard in the rain on high | 728 | 4.1 | 4.1 | 4.8 | 5.1 | 5.3 | 3.38 | 596 | 904978 | 7.7 |
| citynight | the boulevard in the rain on low | 763 | 3.9 | 3.9 | 4.5 | 4.9 | 8.0 | 3.23 | 574 | 746125 | 3.9 |
| citynight | the boulevard in the rain on medium | 650 | 4.6 | 4.2 | 4.8 | 5.3 | 168.9 | 8.65 | 596 | 827659 | 5.3 |
| citynight | the boulevard in the rain on ultra | 683 | 4.4 | 4.4 | 5.1 | 5.4 | 6.2 | 8.97 | 682 | 1265120 | 5.3 |
| citynight | the junction by night, dry | 739 | 4.1 | 4.1 | 4.6 | 4.9 | 5.3 | 4.63 | 992 | 2199871 | 4.6 |
| citynight | the junction by night, rain | 719 | 4.2 | 4.2 | 4.8 | 5.1 | 5.7 | 8.53 | 691 | 1019296 | 6.0 |
| citynight | the shops by night, dry | 778 | 3.9 | 3.8 | 4.3 | 4.6 | 28.4 | 7.03 | 1380 | 2351225 | 7.1 |
| citynight | the shops by night, rain | 834 | 3.6 | 3.6 | 4.1 | 4.3 | 4.8 | 3.87 | 915 | 1179335 | 5.5 |
| horde | a horde on the avenue at night | 781 | 12.8 | 15.3 | 17.3 | 17.9 | 19.6 | 8.55 | 1353 | 3548195 | 17.7 |
| horde | avenue at night with its own 90 infected | 1199 | 8.3 | 8.4 | 8.7 | 9.0 | 15.1 | 6.50 | 1185 | 1956926 | 9.8 |
| horde | avenue by day, 0 infected standing | 1199 | 8.3 | 8.3 | 8.8 | 9.0 | 17.1 | 6.58 | 1161 | 2230360 | 17.7 |
| horde | avenue by day, 40 infected chasing | 1163 | 8.6 | 8.4 | 8.8 | 16.4 | 17.6 | 6.49 | 1399 | 2739924 | 17.1 |
| horde | avenue by day, 40 infected standing | 1193 | 8.4 | 8.3 | 8.7 | 9.1 | 16.1 | 6.38 | 1306 | 2278034 | 16.7 |
| horde | avenue by day, 90 infected chasing | 672 | 14.9 | 16.5 | 17.5 | 17.9 | 18.0 | 7.71 | 1828 | 3856205 | 17.6 |
| horde | avenue by day, 90 infected standing | 1087 | 9.2 | 8.4 | 16.1 | 16.7 | 17.6 | 7.07 | 1638 | 2766067 | 17.8 |
| horde | avenue by night, 0 infected standing | 1199 | 8.3 | 8.3 | 8.8 | 8.9 | 13.9 | 6.60 | 1212 | 2375958 | 15.7 |
| horde | avenue by night, 90 infected chasing | 660 | 15.1 | 16.5 | 17.5 | 18.0 | 18.7 | 7.71 | 1983 | 4713966 | 17.7 |
| horde | avenue by night, 90 infected standing | 910 | 11.0 | 8.8 | 16.5 | 17.0 | 43.0 | 8.00 | 1744 | 3121309 | 17.8 |
| horde | the avenue, people running from thirty infected | 718 | 8.4 | 8.3 | 8.8 | 9.0 | 18.2 | 6.80 | 812 | 1549980 | 9.7 |
| outbreak | the Northbridge avenue as it is drawn again after the fall | 957 | 8.4 | 8.3 | 8.9 | 9.2 | 25.8 | 6.91 | 1013 | 1478123 | 9.6 |
| outbreak | the Northbridge avenue, calm | 1200 | 8.3 | 8.3 | 8.7 | 8.9 | 9.1 | 6.49 | 1249 | 1924511 | 16.7 |
| outbreak | the Northbridge avenue, fallen | 1200 | 8.3 | 8.3 | 8.8 | 9.1 | 9.4 | 6.43 | 1424 | 2129914 | 9.5 |
| facades_low | Northbridge facades on High | 1310 | 3.8 | 3.8 | 4.4 | 4.7 | 8.1 | 3.93 | 965 | 2154675 | – |
| facades_low | Northbridge facades on Low | 600 | 8.3 | 8.3 | 8.6 | 8.6 | 8.7 | 4.52 | 686 | 1005449 | – |
| facades_low | Northbridge junction on High | 1301 | 3.8 | 3.9 | 4.4 | 4.6 | 5.2 | 4.42 | 992 | 2057594 | – |
| facades_low | Northbridge junction on Low | 600 | 8.3 | 8.3 | 8.6 | 8.7 | 8.8 | 4.12 | 679 | 899523 | – |
| evacuation | the evacuation post | 600 | 8.3 | 8.3 | 8.8 | 9.1 | 9.9 | 6.51 | 1680 | 2446983 | 9.4 |
| evacuation | the evacuation post at night | 599 | 8.3 | 8.3 | 9.3 | 9.5 | 15.3 | 6.67 | 2332 | 3526910 | 9.4 |

The rainy boulevard on Medium had two frames over 50 ms, peaking at 168.9 ms. The longest interval between LateUpdate and the next Update was 167.25 ms. The collection count stayed unchanged, scenery peaked at 0.15 ms and the GPU at 15.83 ms. The cause is unresolved. The wet signal reflection changed from red minus green of +76 to −25 on a 255-point scale. None of the seven wet storefronts had a brighter reflection than the glass. The hatchback stayed level at street height by day, at dusk and in rain after advancing the clock.

With 90 infected chasing the player, 210 of 672 frames by day and 197 of 660 by night exceeded 16.67 ms. None exceeded 25 ms in those two chases. Ground probes averaged 15.0 and 21.2 per frame. After 12 seconds the nearest infected was 0.7 m away in both runs and all 90 stayed on the NavMesh. In the curb tests, nine of 32 hands touched the stones with 0.0 cm maximum penetration. Twelve of 16 heads landed there, the lowest center 8.8 cm above the stones. Arms still overlap in close crowds.

### Additional samples from the functional checks

The vehicle and forest runs used `955a97a6`. Some ran alongside a Unity build or test suite. Fire and smoke ran separately at `abee6e3b`. The timing units and comparison rules are the same.

| Scene | Stage | Frames | Mean | P50 | P95 | P99 | Peak | GPU P95 | Draws | Triangles | Prior P95 |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| buses | behind a bus, day | 385 | 10.4 | 9.4 | 14.2 | 14.8 | 16.6 | 18.06 | 555 | 1363187 | 13.2 |
| buses | behind a bus, night | 474 | 8.4 | 8.3 | 9.4 | 13.0 | 14.1 | 7.08 | 561 | 1248733 | 44.7 |
| buses | behind a bus, rain | 461 | 8.7 | 8.4 | 11.1 | 14.2 | 14.6 | 7.27 | 404 | 702222 | 43.5 |
| nature_drive | the wheel on the forest road | 3320 | 3.6 | 3.6 | 4.2 | 4.9 | 12.1 | 6.68 | 741 | 1117669 | 5.1 |
| cars | the driver's seat | 360 | 8.3 | 8.4 | 8.8 | 9.1 | 9.2 | 6.89 | 509 | 466953 | 9.0 |
| cars_streets | the avenue full of parked cars | 479 | 8.4 | 8.5 | 9.7 | 9.9 | 15.9 | 6.01 | 1301 | 3119496 | 16.6 |
| cars_streets | the avenue full of parked cars at night | 463 | 8.6 | 8.5 | 10.0 | 15.6 | 16.1 | 5.98 | 1429 | 3183597 | 16.6 |
| cars_streets | the avenue full of parked cars on Low | 479 | 8.3 | 8.5 | 9.7 | 9.9 | 10.0 | 2.65 | 825 | 1193595 | 13.3 |
| fire | a blast in a room and a fire before the house at night | 411 | 3.6 | 3.6 | 4.2 | 4.5 | 4.5 | 5.85 | 1536 | 1895474 | – |
| fire | a burning patch at night | 775 | 3.9 | 2.4 | 12.0 | 16.9 | 19.5 | 5.21 | 1182 | 1850651 | 4.0 |
| fire | in the smoke | 1021 | 3.9 | 3.9 | 4.3 | 4.5 | 8.6 | 9.21 | 665 | 1030911 | 4.0 |
| fire_walls | ten clouds and a blast in view | 1248 | 3.2 | 3.2 | 3.8 | 4.1 | 4.3 | 6.48 | 1120 | 1484868 | 4.4 |

## The third round: vehicles and the city by night

Apple M2 Max, Metal, 1600 × 900, High, regular Mono player, screen unlocked, on a machine also busy with other work. Milliseconds.

**The joined round** (December 28, 2026, `951fd787`), one run of each tour scene. Other worktrees were compiling and testing beside it, up to fourteen towards the end (load 20 to 30), so the wall-clock figures are an upper bound and differ from scene to scene by what else ran; draws and triangles do not.

| Scene | Place | Frames | Mean | P95 | P99 | Peak | GPU P95 | Draws | Triangles |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| driving | the wheel on a country road | 329 | 9.1 | 13.6 | 30.0 | 30.3 | 7.05 | 655 | 851735 |
| driving | the wheel on a wet city street | 327 | 9.2 | 15.1 | 17.0 | 24.2 | 7.25 | 1703 | 2464103 |
| cars | ten vehicles in a row by noon | 344 | 8.7 | 9.0 | 29.5 | 30.4 | 6.99 | 589 | 1314684 |
| cars | the driver's seat | 358 | 8.4 | 8.9 | 9.1 | 21.7 | 6.89 | 482 | 422713 |
| cars | the avenue with its traffic | 456 | 8.8 | 9.8 | 23.5 | 29.9 | 6.90 | 1009 | 2124461 |
| cars | the avenue full of parked cars | 445 | 9.0 | 15.4 | 16.5 | 16.8 | 6.15 | 1337 | 3130746 |
| cars | the avenue full of parked cars on Low | 460 | 8.7 | 9.9 | 28.7 | 31.8 | 4.57 | 833 | 1030440 |
| cars | the avenue full of parked cars at night | 462 | 8.7 | 9.9 | 23.5 | 31.5 | 6.07 | 1365 | 2772915 |
| citynight | the avenue at noon | 651 | 4.6 | 5.6 | 6.1 | 12.1 | 3.38 | 836 | 1550108 |
| citynight | the avenue by night, dry | 541 | 5.5 | 7.2 | 8.5 | 18.5 | 6.30 | 929 | 1840628 |
| citynight | the shops by night, dry | 638 | 4.7 | 5.4 | 6.3 | 20.9 | 3.69 | 1637 | 2230594 |
| citynight | the avenue by night, rain | 819 | 3.7 | 4.4 | 4.8 | 5.2 | 2.78 | 662 | 939610 |
| citynight | the boulevard in the rain on low | 835 | 3.6 | 4.3 | 4.6 | 4.9 | 3.09 | 560 | 609675 |
| citynight | the boulevard in the rain on ultra | 815 | 3.7 | 5.2 | 5.9 | 6.6 | 4.44 | 627 | 997580 |
| citynight | a burning house after the fall | 943 | 3.2 | 3.7 | 4.0 | 12.2 | 3.52 | 1000 | 1442485 |
| streets | Northbridge central avenue | 422 | 9.5 | 13.8 | 14.1 | 22.1 | 6.80 | 981 | 1980208 |
| streets | Northbridge central avenue in heavy rain | 306 | 13.1 | 16.6 | 17.0 | 17.6 | 7.81 | 898 | 1778965 |
| streets | market night | 626 | 8.0 | 9.8 | 10.8 | 31.5 | 10.84 | 875 | 1478644 |

**The light of the lamps** (December 26, 2026, `3b60db4f`), switched off and on in turn within one run, median of the frame and of the GPU:

| Place | Frame without | Frame with | GPU without | GPU with |
|---|---:|---:|---:|---:|
| avenue, dry | 3.99 | 3.90 | 2.60 | 2.75 |
| junction, dry | 4.69 | 4.69 | 2.89 | 3.10 |
| boulevard, dry | 3.90 | 4.01 | 2.60 | 2.76 |

In the rain the mirrored lamps cost the GPU 0.13 ms at the boulevard (2.49 to 2.62) and 0.20 ms at a kerb (2.55 to 2.75). The processor needs 0.018 ms a frame. Under a closed sky the moon's shadow pass falls away, which takes a wet street by night from 878 to 525 draws. By day, where this light is off, two runs of the same place differed by up to 3.1 ms, so single wall-clock figures of that session say little.

**The new vehicle bodies** (`20b1d585` before, `8804b0bc` after), medians over the same stretch of avenue with its own traffic:

| Place | Draws before | Draws after | Triangles before | Triangles after |
|---|---:|---:|---:|---:|
| dry, on arrival | 1064 | 911 | 1837650 | 1732795 |
| dry, after the visits | 1250 | 955 | 1681007 | 1546873 |
| heavy rain, after the visits | 1334 | 1024 | 1933195 | 1721537 |
| heavy rain, beside four buildings | 2266 | 1927 | 2587284 | 2205125 |

Their GPU time is not settled: dry it went down (P95 3.47 to 2.34), in the rain one run was above the old bodies (5.38 against 4.15) and the run before it below (3.28). All meshes of the vehicles together take 10 ms on the loading screen.

## The second round at the regular player

December 26, 2026. Apple M2 Max, Metal, 1600 × 900, High, regular Mono player at `5c23d157`, screen unlocked, no build or test beside it. One run of each tour scene, on a machine also used for other things (load 9 to 14). Milliseconds.

| Scene | Place | Frames | Mean | P95 | P99 | Peak | >16.67 | >25 | >50 | Main | GPU | GPU P95 | Draws | Triangles |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| atmosphere_draws | avenue dry on arrival | 880 | 4.5 | 6.3 | 7.3 | 11.1 | 0 | 0 | 0 | 4.52 | 2.77 | 5.24 | 1103 | 1815439 |
| atmosphere_draws | avenue dry after the visits | 1119 | 3.6 | 4.3 | 4.8 | 7.0 | 0 | 0 | 0 | 3.56 | 2.36 | 2.63 | 1300 | 1716156 |
| atmosphere_draws | avenue in heavy rain after the visits | 1028 | 3.9 | 4.6 | 5.0 | 7.3 | 0 | 0 | 0 | 3.89 | 3.13 | 3.46 | 1383 | 1903126 |
| atmosphere_draws | avenue in heavy rain beside four buildings | 891 | 4.5 | 5.0 | 5.3 | 19.8 | 1 | 0 | 0 | 4.47 | 3.32 | 3.52 | 2283 | 2408096 |
| driving | the wheel on a country road | 332 | 9.0 | 14.1 | 21.6 | 27.0 | 5 | 2 | 0 | 8.52 | 4.70 | 6.75 | 691 | 772552 |
| driving | the wheel on a wet city street | 239 | 12.5 | 14.7 | 16.7 | 16.9 | 3 | 0 | 0 | 9.84 | 6.07 | 8.81 | 1763 | 2206257 |
| fire_above | the strategic view by night before the fires are lit | 342 | 8.8 | 10.1 | 22.7 | 30.2 | 7 | 2 | 0 | 7.60 | 3.92 | 6.46 | 549 | 675245 |
| fire_above | the strategic view by night with five fires | 340 | 8.8 | 9.5 | 29.4 | 30.6 | 8 | 5 | 0 | 7.52 | 4.30 | 6.45 | 559 | 677321 |
| nature_drive | the wheel on the forest road | 2636 | 4.6 | 5.5 | 8.1 | 16.6 | 0 | 0 | 0 | 4.50 | 3.03 | 3.69 | 823 | 929673 |
| outbreak | the Northbridge avenue, calm | 1164 | 8.6 | 9.7 | 15.1 | 22.5 | 1 | 0 | 0 | 6.22 | 4.99 | 6.82 | 1314 | 1575058 |
| outbreak | the Northbridge avenue as it is drawn again after the fall | 934 | 8.6 | 9.6 | 14.6 | 92.4 | 3 | 1 | 1 | 6.28 | 5.56 | 6.83 | 961 | 1156884 |
| outbreak | the Northbridge avenue, fallen | 1158 | 8.6 | 9.6 | 21.6 | 30.0 | 16 | 3 | 0 | 6.13 | 5.26 | 6.97 | 1535 | 1779627 |

The avenue drawn again after the fall still has one long frame (92.4 ms). The scene moves the clock of the outbreak on by hand just there; whether that is the cause was not traced.

Behind the car in its own dust (76 puffs at 46 km/h, `09091fd6`) the GPU needs 4.20 ms a frame with the dust and 3.75 ms without it, each the median of 128 frames; at `5c23d157` 4.48 and 4.40 ms. Sound costs the main thread 0.03 ms a frame in a street and 0.07 ms with 40 infected about. A window of a house that is broken or boarded up costs 0.14 ms once. 26 bodies on a street add about 200 draws. An open map takes 0.49 ms for each of its ten refreshes a second, every other window 0.06 ms at most.

## Streaming the city

December 26, 2026. Apple M2 Max, Metal, 1600 × 900, regular Mono player with a frame probe and the assemblies of each state put in. Three streets driven at 12.2 m/s, old (`838a1243`) and new in turn, on a machine also busy with other work. Milliseconds.

| Run | Frames | Mean | P95 | P99 | Peak | >16.67 | >25 | >50 | Collections | Peak scenery |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| old1 street 1 | 1402 | 12.8 | 22.8 | 38.7 | 317.1 | 203 | 54 | 7 | 155 | 26.26 |
| old1 street 2 | 1961 | 9.2 | 14.4 | 23.0 | 48.3 | 52 | 10 | 0 | 102 | 19.16 |
| old1 street 3 | 1898 | 9.5 | 16.6 | 25.9 | 40.8 | 91 | 21 | 0 | 93 | 7.45 |
| new1 street 1 | 1792 | 10.0 | 15.0 | 19.8 | 30.7 | 42 | 4 | 0 | 2 | 4.58 |
| new1 street 2 | 1927 | 9.3 | 15.3 | 23.9 | 38.3 | 44 | 18 | 0 | 2 | 4.06 |
| new1 street 3 | 2064 | 8.7 | 11.1 | 15.4 | 28.7 | 16 | 4 | 0 | 2 | 3.57 |
| old2 street 1 | 1384 | 13.0 | 17.1 | 25.6 | 41.5 | 86 | 25 | 0 | 170 | 14.88 |
| old2 street 2 | 2010 | 9.0 | 12.8 | 21.0 | 33.7 | 35 | 3 | 0 | 101 | 10.45 |
| old2 street 3 | 1975 | 9.1 | 13.4 | 16.9 | 24.2 | 28 | 0 | 0 | 91 | 7.16 |
| new2 street 1 | 1793 | 10.0 | 16.5 | 28.2 | 65.1 | 77 | 38 | 3 | 2 | 3.98 |
| new2 street 2 | 2023 | 8.9 | 10.5 | 26.9 | 78.3 | 35 | 23 | 3 | 2 | 3.84 |
| new2 street 3 | 2053 | 8.8 | 10.5 | 17.2 | 31.2 | 30 | 12 | 0 | 2 | 5.49 |
| old3 street 1 | 1696 | 10.6 | 17.2 | 25.6 | 34.7 | 105 | 29 | 0 | 171 | 13.28 |
| old3 street 2 | 1982 | 9.1 | 14.1 | 22.3 | 31.4 | 45 | 4 | 0 | 110 | 10.79 |
| old3 street 3 | 1841 | 9.8 | 16.7 | 27.2 | 34.8 | 93 | 32 | 0 | 95 | 7.80 |
| new3 street 1 | 1596 | 11.3 | 14.5 | 17.4 | 86.6 | 25 | 2 | 1 | 2 | 3.84 |
| new3 street 2 | 1915 | 9.4 | 14.1 | 14.7 | 27.7 | 7 | 4 | 0 | 2 | 4.34 |
| new3 street 3 | 1815 | 9.9 | 14.2 | 14.7 | 21.1 | 10 | 0 | 0 | 2 | 3.54 |

The heap grew by 1144 to 2043 MB per street before and by 21 to 41 MB after. The 99th percentile of the time from Update to LateUpdate went from 11.67 to 4.49 ms, that of scenery work from 6.89 to 1.67 ms.

Of the frames over 25 ms, 70 of the old state had a collection in them and none of the new; 52 and 2 had more than 12 ms in Update; in 57 and 104 the time lay outside the game's own Update, with no collection. The last kind was not explained. It appears in both states; in the old one mostly while another project's browsers were rendering.

The tour scenes were played with the same probe. `driving` was played once with the old code and three times with the new. The best of the three had a mean of 8.3 ms, a P99 of 9.0 and a peak of 9.5 on the wet city street, against 9.3, 16.7 and 21.5 before; the two others, on a busier machine, had means of 16.6 and 14.9 ms and peaks of 77.6 and 152.7. The avenue drawn again after the fall had a P99 of 9.3 ms and a peak of 34.0 with 4 collections, against 13.8, 75.7 and 27; a second run on a busier machine had a P99 of 21.7 ms and the same peak. So the counts of collections and the garbage are certain, the means are not.

The pool keeps its arrays: memory held while in the city rises by about 45 to 60 MB.

## The outbreak on the Kessel Coast

December 26, 2026. Apple M2 Max, Metal, Unity 6000.3.28f1, 1920 × 1080, High, VSync 1, target 120, full 3D scale. Two alternating pairs of the [cadence tour](../TESTING.md#kessel-coast-and-native-player) on seed 20261107 compare the native IL2CPP release of December 21 with the new state. **The two are not built alike:** the new one is the regular build, which runs its scripts in Mono and takes as many job workers as Unity wants, where the release has three. So the difference in main thread time is not the cost of the new features alone; graphics work can be compared. Other builds and tests ran on the machine during the runs, the most during new2.

| Run | Load | Frames | Mean | P95 | P99 | Peak | >16.67 | >25 | >50 | CPU | Main | GPU | GPU P95 | Draws | Triangles | Unity MiB | Texture MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| old1 avenue | 7–8 | 2285 | 8.8 | 12.0 | 13.4 | 22.5 | 16 | 0 | 0 | 8.75 | 5.50 | 4.10 | 6.22 | 1010 | 1484539 | 363 | 201 |
| old1 market | 7–8 | 2257 | 8.9 | 11.9 | 23.1 | 40.5 | 47 | 15 | 0 | 8.86 | 4.77 | 4.41 | 6.84 | 803 | 1553438 | 374 | 201 |
| new1 avenue | 7–11 | 2387 | 8.4 | 9.5 | 9.7 | 27.7 | 3 | 1 | 0 | 8.38 | 6.73 | 4.87 | 6.28 | 1119 | 1755423 | 338 | 241 |
| new1 market | 7–11 | 2005 | 10.0 | 16.7 | 18.1 | 42.0 | 111 | 10 | 0 | 9.97 | 8.42 | 4.85 | 7.35 | 939 | 1761500 | 344 | 241 |
| old2 avenue | 6–11 | 2393 | 8.4 | 8.8 | 9.0 | 31.7 | 2 | 1 | 0 | 8.36 | 8.32 | 4.14 | 6.61 | 1015 | 1527536 | 363 | 201 |
| old2 market | 6–11 | 2378 | 8.4 | 8.9 | 9.3 | 67.1 | 4 | 2 | 2 | 8.41 | 8.34 | 5.07 | 6.93 | 807 | 1551316 | 374 | 201 |
| new2 avenue | 9–53 | 1714 | 11.7 | 16.9 | 20.8 | 41.9 | 107 | 5 | 0 | 11.67 | 9.64 | 4.81 | 8.18 | 1098 | 1723152 | 338 | 220 |
| new2 market | 9–53 | 2094 | 9.6 | 14.6 | 16.5 | 42.3 | 15 | 4 | 0 | 9.56 | 7.27 | 5.52 | 7.62 | 924 | 1760239 | 344 | 241 |

Both show the same two streets for 20 s each. The new state draws about 100 more objects and 0.2 million more triangles there and holds 40 MiB more of textures. The GPU needs 0.4 to 0.8 ms more in each pair. Frames over 25 ms went from 18 of 9,313 to 20 of 8,200, over 50 ms from two to none; those over 16.67 ms from 69 to 236, half of them in the run with the loaded machine. A native build of the new state on a quiet machine is still to be measured.

The tour scene `streets` on the same regular build at 1600 × 900: the avenue by day had a mean of 8.3 ms, a P99 of 9.0 and a peak of 9.3, no frame over 16.67 ms, 3.06 ms on the GPU, 1115 draws and 1.79 million triangles; in heavy rain a mean of 8.8 ms, a peak of 15.8 and 3506 draws.

## Northbridge under CPU load

December 21, 2026. macOS arm64, Apple M2 Max with 12 logical CPUs, Metal and Unity 6000.3.28f1. Each native IL2CPP release ran independently via Launch Services with three Unity job workers. No launcher, extra power assertion, Editor test or compilation ran alongside the comparison. The normal profile is High at 1920 × 1080 with VSync 1, a target of 120, render scale 1, three sun shadow cascades, a 2048 atlas and a 120 m shadow distance. The display can limit throughput. Uncapped and 4K checks are separate.

Each fresh Survival session used coast3 seed 20261107 and the same player, beginning at 43 Pilgrim Avenue in Gullhaven, nine rooms. Each timed view follows a four-second sample on the [signal tour](../TESTING.md#kessel-coast-and-native-player). The 20 s sustained avenue observation precedes the vehicle handover and the 20 s market observation follows it. Traffic and pedestrians remain live. Each loaded run added eight CPU tasks during the tour. Background work from outside the test varied considerably.

Times are in milliseconds. Load gives the rounded range of one-minute system load averages sampled across the whole run, including unrelated work. Wall percentiles use Update intervals. CPU and main thread are Unity timing means. The GPU columns use the mean, P95 and maximum of positive GPU timings. Draw calls and triangles are medians of available positive readings. GC gives the change in the collection counter. Unity MiB and texture MiB are end readings and can overlap. Main thread allocation and graphics driver bytes were unavailable. For pairs, each run receives equal weight when computing medians. Counts above each budget are sums across the runs.

### Final release and matched controls

The Mac player can temporarily reduce the internal 3D resolution of the High preset to 85% and then 75% per axis. The Settings toggle defaults to on. The game restores the original scale when the player disables it, leaves gameplay or changes quality. The output window, controls and saved world do not change. At the lowest step a 1920 × 1080 window draws the scene at about 1440 × 810. This trades detail for headroom. It can also introduce a render target resize at a transition.

Each window of 45 valid GPU timings needs at least 12 samples above 16 ms and eight wall frames above 16.67 ms to step down. Recovery requires six windows per step with at least 40 samples below 10.5 ms, at most one GPU miss and at most two wall misses each. Ninety consecutive missing readings reset the scale. The [stress script](../../tools/geography/coast/stress.py) accepts `--fixed-scale` to disable the controller for one run only.

Two alternating pairs compare the final release with itself, automatic first and forced full resolution second. Both have eight extra CPU tasks. Auto2 is the extracted ZIP. Normal2 has no added CPU tasks. Free2 has eight and was measured without VSync or a target frame rate. The final player reported focus and full resolution in every frame of these sustained windows. The step-down path was verified with synthetic frame timings in Play Mode. It was never triggered during these observations.

| Run | Load | Frames | Mean | P50 | P95 | P99 | Peak | >16.67 | >25 | >50 | CPU | Main | GPU | GPU P95 | GPU max | Draws | Triangles | GC | Unity MiB | Texture MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| auto1 avenue | 114–155 | 2226 | 9.0 | 8.4 | 11.1 | 27.9 | 43.7 | 64 | 44 | 0 | 8.98 | 6.24 | 5.49 | 7.12 | 9.88 | 1016 | 1537359 | 1 | 363 | 201 |
| auto1 market | 114–155 | 2181 | 9.2 | 8.4 | 13.7 | 28.1 | 47.6 | 83 | 46 | 0 | 9.17 | 6.43 | 7.91 | 9.59 | 14.19 | 810 | 1551300 | 0 | 374 | 201 |
| fixed1 avenue | 84–130 | 2042 | 9.8 | 8.5 | 13.2 | 26.0 | 60.0 | 73 | 26 | 1 | 9.79 | 7.11 | 5.13 | 7.24 | 9.55 | 1014 | 1488602 | 1 | 363 | 201 |
| fixed1 market | 84–130 | 2056 | 9.7 | 8.5 | 13.4 | 27.7 | 72.3 | 80 | 30 | 1 | 9.71 | 6.23 | 5.40 | 7.32 | 9.90 | 806 | 1553784 | 1 | 374 | 201 |
| auto2 avenue | 99–132 | 2182 | 9.2 | 8.4 | 13.1 | 29.4 | 40.3 | 84 | 48 | 0 | 9.17 | 6.91 | 5.50 | 7.26 | 10.52 | 1014 | 1546019 | 0 | 364 | 201 |
| auto2 market | 99–132 | 2175 | 9.2 | 8.4 | 12.5 | 30.1 | 56.7 | 81 | 56 | 2 | 9.19 | 7.03 | 5.68 | 7.21 | 9.60 | 804 | 1551924 | 1 | 369 | 201 |
| fixed2 avenue | 97–148 | 2098 | 9.5 | 8.4 | 15.7 | 33.3 | 72.9 | 97 | 61 | 6 | 9.52 | 8.37 | 5.08 | 7.06 | 9.19 | 1016 | 1545995 | 1 | 363 | 201 |
| fixed2 market | 97–148 | 2155 | 9.3 | 8.4 | 12.4 | 29.1 | 62.4 | 84 | 53 | 2 | 9.28 | 8.35 | 5.16 | 7.11 | 9.35 | 807 | 1551316 | 1 | 374 | 201 |
| normal2 avenue | 36–143 | 1933 | 10.3 | 8.6 | 15.4 | 29.6 | 58.8 | 91 | 51 | 1 | 10.34 | 5.89 | 6.63 | 9.31 | 11.84 | 1014 | 1546019 | 0 | 364 | 201 |
| normal2 market | 36–143 | 1998 | 10.0 | 8.5 | 15.6 | 30.0 | 50.5 | 97 | 57 | 1 | 10.01 | 5.51 | 8.15 | 9.84 | 13.05 | 804 | 1552804 | 0 | 369 | 201 |
| free2 avenue | 32–63 | 6388 | 3.1 | 2.7 | 5.4 | 8.8 | 34.0 | 8 | 2 | 0 | 3.13 | 2.95 | 2.80 | 4.70 | 8.94 | 1016 | 1537359 | 1 | 363 | 201 |
| free2 market | 32–63 | 6361 | 3.1 | 2.8 | 5.1 | 8.7 | 25.5 | 31 | 1 | 0 | 3.14 | 3.01 | 2.79 | 3.39 | 8.29 | 806 | 1551316 | 1 | 374 | 201 |

The following comparison goes from fixed to automatic at normal pacing.

| Street | Median GPU mean (ms) | Median GPU P95 (ms) | Lower mean and P95 | Frames | >16.67 ms | >25 ms | >50 ms |
|---|---:|---:|---:|---:|---:|---:|---:|
| sustained avenue | 5.11 → 5.50 | 7.15 → 7.19 | 0/2 | 4140 → 4408 | 170 → 148 | 87 → 92 | 7 → 0 |
| sustained market | 5.28 → 6.79 | 7.21 → 8.40 | 0/2 | 4211 → 4356 | 164 → 164 | 83 → 102 | 3 → 2 |

The two automatic runs yielded 8,764 measured frames. 312 exceeded 16.67 ms, 194 exceeded 25 ms and two exceeded 50 ms. The longest took 56.7 ms. The fixed controls yielded 8,351 frames with 334, 170 and ten above those thresholds. Both modes stayed at full scale. The differences therefore cannot be attributed to rendering fewer pixels. The avenue GPU means were similar across the automatic runs. The market means varied by 2.23 ms. Neither GPU stability under all loads nor hitch-free delivery has been established.

All 194 automatic intervals above 25 ms spent more than half the time after LateUpdate. None coincided with either a collection counter change or 2 ms of recorded scenery integration. The positive GPU samples peaked at 14.19 ms in those four windows. These counters do not pinpoint the remaining waits. Coastal load to playable state took 1.0 seconds on each automatic run. This excludes application startup. No extended soak was performed.

Three of 12,749 frames in free2 exceeded 25 ms and none exceeded 50 ms. The previous uncapped build recorded 317 above 25 ms including 291 on the avenue. Neither employed a reduced resolution in these windows. Different host loads and the earlier result preclude crediting the controller or recommending a blanket change to synchronization.

### Separate 3840 × 2160 check and interrupted control

One final player run completed the same route at 3840 × 2160 with eight added CPU tasks, full scale throughout both timed windows and normal pacing. It is excluded from all 1080p comparisons.

| Run | Load | Frames | Mean | P50 | P95 | P99 | Peak | >16.67 | >25 | >50 | CPU | Main | GPU | GPU P95 | GPU max | Draws | Triangles | GC | Unity MiB | Texture MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| large avenue | 28–52 | 2386 | 8.4 | 8.3 | 9.1 | 9.5 | 33.8 | 4 | 2 | 0 | 8.38 | 5.36 | 6.75 | 7.32 | 8.36 | 1017 | 1545995 | 0 | 366 | 201 |
| large market | 28–52 | 2375 | 8.4 | 8.3 | 9.1 | 10.8 | 35.6 | 6 | 6 | 0 | 8.42 | 5.55 | 7.46 | 8.13 | 9.74 | 849 | 1569208 | 1 | 371 | 201 |

A second 4K run requested fixed scale. Its log reported loss of the WindowServer connection after starting a new game, before either timed view. macOS later recorded a watchdog panic after 120 seconds without a successful WindowServer check-in. This sequence does not establish a cause. No more load runs were launched. The earlier CPU usage diagnostic for the uncapped player recorded no action. The script now releases its CPU tasks on a logged WindowServer disconnect, loss of log progress, driver exit or workload expiration. These checks were replayed against saved logs with mocked processes.

### Rendering and streaming trials

The first three pairs compare Ritmo at fb59b0c (old1–3) with the rendering, loading and collection changes alone (new1–3). Small street furniture and shelters now share local 128 m facade cells. Close geometry switches to the distant representation at a relative screen height of 0.98, up from 0.86. Crossings, lampposts and market awnings retain distant meshes. Tiny elements can disappear sooner. Terrain with extra urban layers uses the baked colour map beyond 128 m instead of 240 m. Rural terrain keeps the original distance. Bloom starts at quarter resolution in the shared volume. Distant pavement and light halos can appear softer.

The sky rig binds colour setters once. It corrects the missing initial sky reflection capture and spreads probe work across frames. The Mac IL2CPP player limits the incremental collection slice to 1 ms. After a wall frame above 16.67 ms, ordinary play halves the scenery integration budget and admits new city work only when there is no active city job. The threshold to defer scenery falls from 1.5 to 0.6 ms. Jobs in progress continue and deferral still alternates to preserve progress. Initial loads and awaited travel retain their normal budgets. These are scheduling targets. Individual engine operations can run longer. No save keys, generated entities or simulation rules change.

| Run | Load | Frames | Mean | P50 | P95 | P99 | Peak | >16.67 | >25 | >50 | CPU | Main | GPU | GPU P95 | GPU max | Draws | Triangles | GC | Unity MiB | Texture MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| old1 avenue | 81–183 | 1880 | 10.6 | 8.5 | 21.0 | 46.4 | 95.5 | 146 | 48 | 13 | 10.69 | 8.81 | 4.93 | 7.18 | 11.50 | 1032 | 1602341 | 223 | 368 | 493 |
| old1 market | 81–183 | 2023 | 9.9 | 8.4 | 14.6 | 46.0 | 77.3 | 85 | 47 | 17 | 9.88 | 8.46 | 4.90 | 6.97 | 10.36 | 819 | 1671860 | 0 | 373 | 493 |
| new1 avenue | 186–246 | 1970 | 10.2 | 8.4 | 21.5 | 41.5 | 101.4 | 134 | 70 | 8 | 10.15 | 6.91 | 5.33 | 7.21 | 9.54 | 1021 | 1547907 | 186 | 372 | 493 |
| new1 market | 186–246 | 2056 | 9.7 | 8.4 | 15.8 | 37.5 | 76.0 | 91 | 61 | 8 | 9.73 | 6.66 | 5.59 | 7.19 | 8.34 | 808 | 1552804 | 0 | 377 | 493 |
| old2 avenue | 173–237 | 1851 | 10.8 | 8.5 | 21.4 | 43.0 | 76.9 | 132 | 60 | 10 | 10.81 | 6.87 | 5.44 | 7.38 | 10.06 | 1035 | 1616519 | 203 | 367 | 493 |
| old2 market | 173–237 | 1953 | 10.2 | 8.5 | 15.5 | 46.3 | 87.5 | 91 | 54 | 13 | 10.25 | 6.22 | 5.67 | 7.41 | 10.32 | 821 | 1673976 | 1 | 373 | 493 |
| new2 avenue | 198–265 | 1775 | 11.3 | 8.6 | 21.8 | 49.2 | 142.4 | 146 | 63 | 16 | 11.27 | 9.06 | 4.77 | 6.99 | 8.32 | 1016 | 1545995 | 217 | 367 | 493 |
| new2 market | 198–265 | 1971 | 10.1 | 8.5 | 14.2 | 45.4 | 112.7 | 75 | 40 | 17 | 10.14 | 8.44 | 4.79 | 6.79 | 8.46 | 806 | 1551316 | 0 | 377 | 493 |
| old3 avenue | 201–233 | 1663 | 12.0 | 11.5 | 21.0 | 50.3 | 90.8 | 126 | 53 | 17 | 12.07 | 8.39 | 5.24 | 7.44 | 9.69 | 1037 | 1616519 | 215 | 367 | 493 |
| old3 market | 201–233 | 2005 | 10.0 | 8.5 | 13.4 | 30.1 | 78.4 | 58 | 24 | 5 | 10.01 | 7.07 | 4.75 | 7.26 | 9.16 | 824 | 1671860 | 1 | 377 | 493 |
| new3 avenue | 196–257 | 2102 | 9.5 | 8.5 | 14.0 | 19.9 | 32.8 | 40 | 4 | 0 | 9.51 | 7.78 | 4.03 | 6.89 | 10.45 | 1016 | 1546019 | 163 | 372 | 493 |
| new3 market | 196–257 | 2102 | 9.5 | 8.7 | 13.6 | 16.2 | 20.7 | 11 | 0 | 0 | 9.51 | 7.75 | 3.90 | 6.34 | 9.28 | 987 | 1634048 | 1 | 378 | 493 |

| Street | Median GPU mean (ms) | Median GPU P95 (ms) | Lower mean and P95 | Frames | >16.67 ms | >25 ms | >50 ms |
|---|---:|---:|---:|---:|---:|---:|---:|
| sustained avenue | 5.24 → 4.77 | 7.38 → 6.99 | 2/3 | 5394 → 5847 | 404 → 320 | 161 → 137 | 40 → 24 |
| sustained market | 4.90 → 4.79 | 7.26 → 6.79 | 2/3 | 5981 → 6129 | 234 → 177 | 125 → 101 | 35 → 25 |

Median GPU means fell by 9.0% on the avenue and 2.2% in the market. The GPU P95s fell by 5.3% and 6.5%. Both measures improved in two of three pairs at each location. Median triangle counts fell by 4.4% and 7.1%. Across the two streets there were 238 frames over 25 ms out of 11,976 versus 286 of 11,375. The first pair regressed at 25 ms and the second new avenue run included a 142.4 ms frame.

### Preparing icons on demand

The next build also removed the full 3,506-item icon warm-up during exploration. The HUD queues carried items when the backpack changes. The recipe list requests icons around the visible rows. Batches of four are drawn on a worker and textures are created on the main thread. The existing direct path still handles items needed immediately. Scrolling to a new recipe may briefly show the label before its image arrives.

The next three comparisons reversed the launch order. Each fixed-scale candidate (fresh1–3) ran immediately before Ritmo (old4–6). All six candidate observations reported focus on every frame. Earlier builds lack the focus counter. Normal added no CPU tasks and free added eight and removed the display cap. These two observations are excluded from paired results. Table rows follow execution order. Arrows below go from Ritmo to the candidate.

| Run | Load | Frames | Mean | P50 | P95 | P99 | Peak | >16.67 | >25 | >50 | CPU | Main | GPU | GPU P95 | GPU max | Draws | Triangles | GC | Unity MiB | Texture MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| fresh1 avenue | 17–154 | 2180 | 9.2 | 8.4 | 15.7 | 16.6 | 20.2 | 17 | 0 | 0 | 9.17 | 7.60 | 6.45 | 8.84 | 11.80 | 1018 | 1546019 | 1 | 363 | 201 |
| fresh1 market | 17–154 | 2055 | 9.7 | 8.7 | 15.4 | 16.3 | 17.9 | 12 | 0 | 0 | 9.74 | 7.96 | 7.76 | 9.36 | 12.92 | 808 | 1552804 | 1 | 374 | 201 |
| old4 avenue | 121–228 | 1080 | 18.5 | 16.2 | 37.9 | 60.0 | 102.2 | 455 | 195 | 27 | 18.55 | 9.71 | 24.90 | 39.43 | 69.99 | 1038 | 1616519 | 171 | 367 | 493 |
| old4 market | 121–228 | 1059 | 18.8 | 16.3 | 35.0 | 78.4 | 108.6 | 438 | 190 | 32 | 18.97 | 9.55 | 26.13 | 40.35 | 55.68 | 825 | 1672683 | 0 | 377 | 493 |
| fresh2 avenue | 170–260 | 2034 | 9.8 | 8.4 | 16.6 | 40.0 | 92.5 | 101 | 52 | 11 | 9.83 | 8.46 | 5.32 | 11.90 | 29.41 | 1012 | 1546019 | 0 | 364 | 201 |
| fresh2 market | 170–260 | 1014 | 19.7 | 16.6 | 38.0 | 81.9 | 137.9 | 478 | 190 | 32 | 19.70 | 10.10 | 27.04 | 39.14 | 51.12 | 804 | 1551924 | 0 | 370 | 201 |
| old5 avenue | 211–256 | 1179 | 17.0 | 13.1 | 34.1 | 74.9 | 132.9 | 370 | 187 | 26 | 16.98 | 10.46 | 16.30 | 41.09 | 55.78 | 1040 | 1616519 | 225 | 367 | 470 |
| old5 market | 211–256 | 988 | 20.2 | 16.6 | 40.3 | 90.8 | 200.4 | 468 | 217 | 38 | 20.24 | 10.36 | 28.22 | 41.18 | 55.11 | 820 | 1673112 | 1 | 373 | 493 |
| fresh3 avenue | 159–252 | 1998 | 10.0 | 8.4 | 16.6 | 51.2 | 121.5 | 96 | 49 | 20 | 10.02 | 7.55 | 6.22 | 15.49 | 35.01 | 1018 | 1546019 | 1 | 363 | 201 |
| fresh3 market | 159–252 | 1931 | 10.4 | 8.5 | 21.3 | 34.5 | 138.9 | 154 | 56 | 10 | 10.37 | 7.73 | 7.84 | 25.14 | 39.10 | 807 | 1551924 | 1 | 374 | 201 |
| old6 avenue | 120–170 | 1622 | 12.3 | 12.0 | 21.3 | 34.4 | 72.6 | 159 | 55 | 4 | 12.35 | 9.12 | 5.30 | 7.76 | 9.95 | 1040 | 1618407 | 299 | 367 | 493 |
| old6 market | 120–170 | 1911 | 10.5 | 8.6 | 13.9 | 35.8 | 66.1 | 88 | 43 | 7 | 10.46 | 7.14 | 5.41 | 7.64 | 9.69 | 824 | 1672683 | 1 | 377 | 493 |
| normal avenue | 56–140 | 1927 | 10.4 | 8.5 | 22.5 | 44.2 | 75.7 | 113 | 76 | 14 | 10.37 | 8.51 | 4.69 | 6.91 | 9.81 | 1012 | 1545995 | 1 | 364 | 201 |
| normal market | 56–140 | 1913 | 10.4 | 8.5 | 24.2 | 46.8 | 102.0 | 131 | 87 | 18 | 10.47 | 7.15 | 6.79 | 16.89 | 40.49 | 804 | 1551924 | 1 | 370 | 201 |
| free avenue | 52–81 | 1595 | 12.5 | 4.6 | 49.0 | 71.3 | 98.7 | 363 | 291 | 76 | 12.58 | 4.45 | 4.53 | 7.75 | 14.80 | 1018 | 1546019 | 0 | 363 | 201 |
| free market | 52–81 | 5160 | 3.9 | 3.5 | 5.6 | 9.6 | 73.6 | 39 | 26 | 8 | 3.88 | 3.60 | 2.72 | 3.22 | 10.75 | 806 | 1551316 | 1 | 374 | 201 |

| Street | Median GPU mean (ms) | Median GPU P95 (ms) | Lower mean and P95 | Frames | >16.67 ms | >25 ms | >50 ms |
|---|---:|---:|---:|---:|---:|---:|---:|
| sustained avenue | 16.30 → 6.22 | 39.43 → 11.90 | 2/3 | 3881 → 6212 | 984 → 214 | 437 → 101 | 57 → 31 |
| sustained market | 26.13 → 7.84 | 40.35 → 25.14 | 2/3 | 3958 → 5000 | 994 → 644 | 450 → 246 | 77 → 42 |

The new player reported 201 MiB of current textures in all six observations, compared with 470–493 MiB. Total Unity allocation changed much less. The collection counter advanced by 0–1 per avenue observation versus 171–299. Of 347 candidate frames above 25 ms, just one spent the majority of its time before LateUpdate and none coincided with a collection count change or 2 ms of scenery work.

In old4 Unity's GPU timing exceeded the wall interval on average, so treat GPU readings as engine samples, not additive frame costs. Excluding the entire first pair leaves 242 → 101 avenue and 260 → 246 market frames above 25 ms. Median GPU means in the remaining two pairs are 10.80 → 5.77 ms on the avenue and 16.81 → 17.44 ms in the market. The respective GPU P95s are 24.43 → 13.70 and 24.41 → 32.14 ms. The apparent benefit to market GPU time depends on the runs included.

### Diagnostic controls

A six-second sample of Ritmo captured 44 of 90 main thread observations in a Mach message wait and 23 waiting on a semaphore. Background threads showed inventory icon rasterisation. The sampled run (trace) is excluded from paired timing, as are the preliminary baseline (before) and an experimental build (trial) whose distance cutoff could drop awnings.

The direct run used the first candidate and eight load tasks with `-force-gfx-direct`. The engine logged Direct in place of Threaded. It recorded 14 avenue frames above 25 ms versus four in the preceding threaded run, with zero in both market observations. A temporary application (activity) requested tighter timer precision while active. It lost activation before the tour began. Neither change ships. The light control added zero CPU tasks but had substantial background load and 161 intervals above 25 ms.

| Run | Load | Frames | Mean | P50 | P95 | P99 | Peak | >16.67 | >25 | >50 | CPU | Main | GPU | GPU P95 | GPU max | Draws | Triangles | GC | Unity MiB | Texture MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| before avenue | 37–191 | 1957 | 10.2 | 8.5 | 21.6 | 42.3 | 64.1 | 145 | 56 | 8 | 10.21 | 8.72 | 4.96 | 7.16 | 9.05 | 1032 | 1616519 | 224 | 369 | 493 |
| before market | 37–191 | 2090 | 9.6 | 8.4 | 16.4 | 32.3 | 62.1 | 102 | 60 | 5 | 9.57 | 8.39 | 5.04 | 7.05 | 8.78 | 818 | 1671860 | 0 | 375 | 493 |
| trace avenue | 101–198 | 1730 | 11.5 | 10.0 | 19.9 | 32.5 | 91.4 | 138 | 50 | 4 | 14.45 | 8.04 | 5.46 | 8.05 | 19.46 | 1039 | 1616519 | 172 | 367 | 493 |
| trace market | 101–198 | 1897 | 10.6 | 8.6 | 17.3 | 39.7 | 72.1 | 129 | 46 | 12 | 10.54 | 8.76 | 5.10 | 7.37 | 9.36 | 826 | 1674548 | 1 | 376 | 493 |
| trial avenue | 32–93 | 2341 | 8.5 | 8.3 | 9.1 | 15.9 | 28.6 | 22 | 7 | 0 | 8.54 | 8.11 | 4.69 | 6.48 | 9.08 | 986 | 1532759 | 1 | 367 | 493 |
| trial market | 32–93 | 2386 | 8.4 | 8.3 | 8.9 | 9.5 | 27.8 | 3 | 2 | 0 | 8.38 | 8.23 | 4.57 | 5.57 | 7.91 | 783 | 1548836 | 1 | 377 | 493 |
| direct avenue | 178–227 | 2219 | 9.0 | 8.4 | 15.3 | 18.7 | 33.6 | 57 | 14 | 0 | 9.01 | 8.25 | 4.76 | 6.81 | 9.68 | 1023 | 1540591 | 136 | 353 | 493 |
| direct market | 178–227 | 2238 | 8.9 | 8.5 | 13.2 | 16.0 | 20.4 | 7 | 0 | 0 | 8.94 | 7.86 | 3.20 | 4.96 | 9.51 | 994 | 1632056 | 1 | 359 | 493 |
| activity avenue | 140–262 | 2263 | 8.8 | 8.4 | 12.3 | 16.8 | 35.2 | 27 | 5 | 0 | 8.84 | 7.82 | 4.33 | 6.43 | 9.72 | 1023 | 1540591 | 160 | 369 | 493 |
| activity market | 140–262 | 2356 | 8.5 | 8.4 | 9.3 | 14.7 | 17.9 | 4 | 0 | 0 | 8.49 | 7.83 | 4.78 | 7.22 | 11.54 | 1008 | 1636300 | 0 | 375 | 493 |
| light avenue | 74–240 | 1852 | 10.8 | 8.5 | 22.8 | 52.1 | 83.0 | 147 | 77 | 23 | 10.80 | 7.55 | 5.20 | 7.12 | 8.73 | 1014 | 1546019 | 194 | 368 | 493 |
| light market | 74–240 | 1985 | 10.1 | 8.4 | 22.9 | 46.1 | 75.8 | 114 | 84 | 13 | 10.07 | 6.94 | 5.34 | 7.17 | 8.85 | 804 | 1552804 | 1 | 373 | 493 |

### Shutdown controls and release checks

The simulation suite passed 530 tests, coastal EditMode passed 35 and Play Mode passed 35. The new Play Mode checks verify local mesh bounds, icon prefetch and the GPU thresholds. The inventory test places a unique item beyond the hotbar, opens the recipe list, scrolls to the end and verifies that the first and last recipe rows have icons while the unused control item remains unloaded. The first 35-test Play Mode run failed the intermittent Tab camera check. The test now waits for the first controller update, sends one press per transition and checks release as well as both camera positions. That full rerun passed.

The trial build had one Mono premature thread finalization notice. Each of the next three builds had two, each coastal EditMode check had one and each Play Mode run had three. Two independent projects without game code or packages used the [same transition control](../../tools/check-unity-exit.sh) with zero job workers and managed debugging disabled. In the second project only, the control requested DisableDomainReload before entering Play Mode. Assembly reload markers fell from three to two and the play reload banner disappeared. Both logs still contained three notices across the two mode transitions and shutdown. Both commands exited successfully. Previous [thread samples](#macos-editor-shutdown) also identified a Unity preload thread. This remains an Editor issue. The game does not modify the installed Editor, filter messages or change project reload preferences.

All 27 completed native tours recorded zero tour errors, premature thread finalizations and temporary allocator diagnostics. The interrupted 4K control is excluded. The main release and the extracted ZIP passed ad hoc signature checks. The universal executable contains arm64 and x86_64. Only arm64 ran here. The archive passed its SHA-256 and decompression checks. Local signing does not provide notarization.

## Northbridge native startup and GPU time

December 21, 2026. macOS arm64, M2 Max, Metal, Unity 6000.3.28f1 IL2CPP, Survival on coast3 seed 20261107. Same player, 43 Pilgrim Avenue (nine rooms), High at 1920 × 1080 with VSync 1 and a target of 120. The [signal tour](../TESTING.md#kessel-coast-and-native-player) samples the avenue before taking the wheel and the market afterwards. Each 20 s observation follows its own four-second sample. The paired graphics trials ran individually without a launcher, caffeinate or a command-line sleep preference. No Editor test or build overlapped the tours.

### Separating launch and rendering

The original 7eb1583 application opened directly recorded 313 of 1,051 frames above 25 ms on the avenue and 285 of 1,110 in the market. A copy with only the new entry point recorded 0 of 2,342 and 0 of 2,199. This single comparison predates the rise in host load.

[BuildMacNative](../../Assets/_Afterfall/Scripts/Editor/AfterfallEditor.cs) uses a [small application entry point](../../tools/MacPlayer.mm) to register NSAppSleepDisabled before calling PlayerMain in the same process. It leaves the preference domain on disk alone. Covered windows may use more power. The [build step](../../tools/finish-mac-player.sh) matches the executable architectures and minimum macOS version, gives this player a default of three Unity job workers and checks its ad hoc signature. The ZIP contains the app alone. The Editor and ordinary development build keep their own startup policies.

The PC renderer reconstructs normals from depth for half-resolution ambient occlusion after opaque geometry. This removes its need for a depth-normals prepass. Intensity drops from 0.70 to 0.45 because the effect now covers direct light too. Medium and Ultra share this change. High uses a 2048 sun atlas, medium soft shadow filtering, three cascades out to 120 m and the URP 32-bit HDR buffer where supported. Ultra retains its 4096 atlas and four cascades. The change can soften shadow edges and reduce colour precision. Output resolution, render scale, the camera, simulation and saved data are unchanged.

### Alternating runs

Both controls and candidates in the graphics pairs below used the same entry code and three workers. The control was the previous graphics package rebuilt only at the application entry. GPU and geometry columns are medians of run means, P95s and per-run median counters respectively. Frame counts are sums. Use [the timing script](../../tools/geography/coast/timing.py) with `--pairs` and the logs in table order.

| Street | Graphics | GPU ms | GPU P95 ms | Draws | Triangles | Frames | >16.67 ms | >25 ms | >50 ms |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| sustained avenue | Control | 5.72 | 7.74 | 1,643 | 2,396,690 | 4,170 | 114 | 48 | 4 |
| sustained avenue | Ritmo | 5.46 | 7.12 | 1,037 | 1,613,564 | 4,704 | 23 | 0 | 0 |
| sustained market | Control | 6.40 | 7.80 | 1,258 | 2,392,346 | 4,701 | 31 | 1 | 0 |
| sustained market | Ritmo | 5.55 | 7.16 | 824 | 1,673,404 | 4,304 | 146 | 69 | 16 |

Each cell below gives frames / GPU mean ms / worst frame ms / frames over 16.67 / over 25 / over 50. Direct2 ran from the extracted archive. DirectOpen used macOS Launch Services with no worker argument. It is separate from the pairs.

| Run | Avenue | Market |
|---|---|---|
| base1 | 2389 / 5.08 / 13.2 / 0 / 0 / 0 | 2367 / 5.17 / 14.0 / 0 / 0 / 0 |
| direct1 | 2347 / 4.40 / 20.1 / 9 / 0 / 0 | 2122 / 5.55 / 70.1 / 92 / 53 / 8 |
| base2 | 1781 / 6.37 / 63.2 / 114 / 48 / 4 | 2334 / 7.64 / 26.8 / 31 / 1 / 0 |
| direct2 | 2357 / 6.51 / 18.5 / 14 / 0 / 0 | 2182 / 5.55 / 103.3 / 54 / 16 / 8 |
| directOpen | 2010 / 5.06 / 30.6 / 16 / 2 / 0 | 2009 / 5.08 / 30.7 / 23 / 5 / 0 |

High kept its render scale at 1.0 and three cascades were reported in all candidate logs. The median of run means fell by 4.7% on the avenue and 13.3% in the market. The rendering counters fell in both pairs, but only one pair per location had both a lower mean GPU time and a lower GPU P95. The test did not demonstrate a universal GPU reduction. There were zero long-window frames over 25 ms on the candidate avenue and 69 in its two market windows. Of these, 53 came from Direct1, where the peak from LateUpdate to the next Update was 69.48 ms while GPU peaked at 9.40 ms. Direct2 had a 103.3 ms peak, with 81.56 ms between Update and LateUpdate. DirectOpen confirmed a worker count of three and recorded two frames over 25 ms on the avenue and five at the market. These are wall times, including OS scheduling. Background host load changed throughout the tests.

I checked the paired avenue, front room and square views, the bookstall and the skyline at native output size or scaled previews. The house, road crossings, moving residents and market counters remain visible. Shadow contours change, particularly on the floor of 43 Pilgrim Avenue.

### Native application launches

I also measured a temporary build that requested precise timers only while the application was active. Its first run, Focused, had one and four frames over 25 ms. Two further Launch Services pairs used the same original graphics controls with the new entry point. Median GPU means were 5.46 → 4.89 ms on the avenue and 7.03 → 6.64 ms at the market. The market GPU P95 rose from 8.56 to 9.12 ms. These trials changed both graphics and scheduling relative to the control, and did not establish a consistent benefit from the additional activity. I left it out of the shipped application.

| Run | Avenue | Market |
|---|---|---|
| focused | 2385 / 4.51 / 26.3 / 4 / 1 / 0 | 2355 / 4.85 / 40.5 / 13 / 4 / 0 |
| control1 | 2309 / 5.57 / 22.7 / 6 / 0 / 0 | 2386 / 5.48 / 24.6 / 2 / 0 / 0 |
| app1 | 1924 / 5.09 / 33.5 / 39 / 4 / 0 | 1740 / 7.49 / 17.2 / 2 / 0 / 0 |
| control2 | 1866 / 5.36 / 27.3 / 12 / 2 / 0 | 1913 / 8.57 / 27.2 / 7 / 2 / 0 |
| app2 | 2388 / 4.69 / 22.7 / 1 / 0 / 0 | 2272 / 5.80 / 72.4 / 39 / 5 / 1 |

The last two pairs compare the actual original and final packages launched with `open -W -n`. Factory and Original used the previous unmodified app with three workers specified on the command line. Installed and Verified used the new app and its extracted ZIP with the three-worker default and no worker argument. Neither version used the previous launcher. These results include both startup and graphics changes.

| Run | Avenue | Market |
|---|---|---|
| factory | 2393 / 5.17 / 25.2 / 1 / 1 / 0 | 2332 / 5.46 / 46.7 / 38 / 4 / 0 |
| installed | 2347 / 5.32 / 29.2 / 32 / 1 / 0 | 2368 / 4.54 / 33.9 / 16 / 3 / 0 |
| original | 1868 / 5.76 / 39.8 / 58 / 11 / 0 | 2360 / 4.92 / 68.0 / 8 / 5 / 2 |
| verified | 2385 / 3.99 / 22.1 / 3 / 0 / 0 | 2394 / 3.86 / 12.5 / 0 / 0 / 0 |

The last two pairs had 14.8% and 19.1% lower median GPU means on the avenue and market respectively. The GPU P95 fell by 11.6% and 14.5%. The first avenue pair went from 5.17 to 5.32 ms, so the improvement did not hold on every run. Sustained frames above 25 ms fell from 12 to 1 on the avenue and from 9 to 3 in the market. None of the 9,494 final frames exceeded 50 ms. The extracted ZIP peaked at 22.1 ms and 12.5 ms respectively. System load fell during that last run. This does not establish a hitch-free guarantee for other hardware, contention levels, camera motion or traversal between districts.

### Earlier runs during concurrent system activity

The first candidate used four cascades, 64-bit HDR and the same new ambient occlusion and shadow atlas. It retained Unity's choice of workers when unspecified. Three alternating pairs had median GPU means of 5.27 → 4.94 ms on the avenue and 7.87 → 7.90 ms at the market. This was insufficient to establish a consistent GPU improvement. The separate stress run preceded the pairs. Defaults used Launch Services without a worker argument.

| Run | Avenue | Market |
|---|---|---|
| stress | 2052 / 7.10 / 22.0 / 3 / 0 / 0 | 2068 / 7.99 / 17.2 / 7 / 0 / 0 |
| stock | 2149 / 4.72 / 40.2 / 36 / 4 / 0 | 2104 / 4.96 / 142.5 / 34 / 18 / 10 |
| first | 1463 / 5.24 / 251.9 / 281 / 84 / 11 | 2113 / 8.17 / 18.0 / 4 / 0 / 0 |
| old | 1900 / 5.27 / 83.1 / 72 / 18 / 2 | 2088 / 8.29 / 32.9 / 10 / 2 / 0 |
| second | 1989 / 4.33 / 46.9 / 32 / 18 / 0 | 2229 / 3.56 / 229.2 / 12 / 7 / 3 |
| previous | 2244 / 5.37 / 17.8 / 4 / 0 / 0 | 2275 / 7.87 / 32.3 / 8 / 1 / 0 |
| shipped | 2093 / 4.94 / 66.4 / 23 / 3 / 1 | 2009 / 7.90 / 32.6 / 8 / 1 / 0 |
| defaults | 1900 / 4.65 / 82.8 / 181 / 65 / 10 | 2172 / 5.40 / 44.8 / 80 / 39 / 0 |

The host was also running other workloads. First recorded a 251.9 ms avenue frame, 243 managed collections and a 239.47 ms peak between Update and LateUpdate. Second recorded a 229.2 ms market frame, a 214.03 ms peak between those callbacks and a peak GPU time of 11.38 ms. It also had 18 avenue frames over 25 ms despite zero managed collections there. These measurements do not identify a single cause. No observations were trimmed. Run-to-run comparisons under different system loads cannot separate host scheduling, GPU frequency and game costs.

### Validation and shutdown

530 .NET and 35 coastal EditMode tests passed. The first Play Mode run failed on the second Tab in the strategic camera test. Press and release had been queued in one update. The test now leaves the key down across a frame and still requires both view changes and positions. Two consecutive 32/32 Play Mode runs passed. No player code changed for this test.

The first and second build sessions recorded one and two Mono notices respectively. The coastal EditMode run had one and each of the three Play Mode sessions had three. All 24 native player tours ended with zero reported errors, premature thread finalization notices or temporary allocator warnings. The local signatures, archive checksums and extracted applications were checked. Both architectures were linked. The Mac used for execution was Apple Silicon.

Two package-free Editor runs with the default and explicit preemptive suspend settings returned zero and each printed one premature finalization notice. Two other isolated suspend modes (hybrid and cooperative) aborted on an internal mini-trampolines.c assertion. Neither was used by the game. A fresh Editor-only control waited for Resources.UnloadUnusedAssets, managed collection, pending finalizers and two seconds of idle updates before requesting a clean exit. Both cold and warm runs exited with status zero and still reported the notice after the idle marker. The [empty project control](../../tools/check-unity-exit.sh) and the [earlier thread identification](#macos-editor-shutdown) are independent of game scripts. No mandatory collection, engine changes or console filters were added to the project.

## Northbridge street rendering and market stalls

December 20–21, 2026. macOS arm64, Apple M2 Max, Metal, Unity 6000.3.28f1 IL2CPP at 1920 × 1080 with vertical sync and three player workers. The [signal tour](../TESTING.md#kessel-coast-and-native-player) used Survival, coast3 seed 20261107, the nine-room house at 43 Pilgrim Avenue and the same camera placements. Each four-second sample precedes a separate 20-second observation. The avenue precedes the traffic handover. The market follows it. Keep the two durations separate because the extra time changes the traffic clock.

### Rendering and streaming

The scene retains its output resolution. The Medium, High and Ultra profiles share the PC renderer, which now computes ambient occlusion at half width and height with the existing bilateral filter. Contact shadows can look softer. Wall atlas patches sample the one projected colour and cavity they use. Axis-aligned faces also sample one pair of textures. Other faces use three projections with derivatives taken before branching.

Street trees, lamps, signal housings and market stalls share 128 m facade cells. Their distant meshes retain road markings, posts, foliage and the striped stalls. Lamp lenses, merchandise and small details switch out sooner. Signal phases, collision, interactive objects and residents still run independently. Recycled workspaces now include superseded and out-of-range jobs. Local cartography checks the current tile and its neighbouring sectors before collecting features and uploading another 4 MiB texture. Moving during rasterisation can discard an obsolete image before GPU upload.

The tour still reports the final frame counters. New fields give the 95th percentile of positive GPU timings and medians of nonzero render counters. A zero or doubled final counter is unreliable for geometry comparisons. The older player has no sample distributions.

### Frame pacing on macOS

The timer slowed down after the game window had been open for about 40 seconds on this Mac while other render work was running. A five-second process sample of the previous player, between the timed avenue and market windows, found 245 of 346 main-thread samples waiting on a Mach port in the event loop and 313 of 346 graphics worker samples waiting on a semaphore. The sample does not identify the cause of each slow frame.

The [optional launcher](../../tools/Jugar.command) beside the signed application adds `-NSAppSleepDisabled YES` to this process only. The argument may increase CPU use if another window covers the game. It does not write a persistent preference. Directly opening the app bypasses the argument. All wall time measurements retain normal synchronization and the same camera. No tour overlapped compilation, Editor tests or another player.

### Launch with the process argument

Active used the current player. ActiveOld used the previous package (7c8ab24) with the same argument. Retail-run used the launcher from the extracted current ZIP. This series tests launch behaviour independently of changes to the graphics code.

#### Northbridge central avenue

| Run | Frames | Mean ms | P95 ms | P99 ms | Peak ms | >16.67 ms | >25 ms | >50 ms | GPU ms | Last draws | Last triangles | Unity MiB | GPU P95 ms | Median draws | Median triangles |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| active | 428 | 9.3 | 12.2 | 12.4 | 12.6 | 0 | 0 | 0 | 5.65 | 1,628 | 2,289,602 | 367 | 7.65 | 1,766 | 2,536,234 |
| activeOld | 479 | 8.4 | 8.7 | 9.2 | 15.0 | 0 | 0 | 0 | 5.84 | 1,504 | 2,756,350 | 368 | n/a | n/a | n/a |
| retail-run | 478 | 8.4 | 8.8 | 9.3 | 13.4 | 0 | 0 | 0 | 4.91 | 1,630 | 2,289,690 | 369 | 6.50 | 1,763 | 2,534,150 |

#### Northbridge market

| Run | Frames | Mean ms | P95 ms | P99 ms | Peak ms | >16.67 ms | >25 ms | >50 ms | GPU ms | Last draws | Last triangles | Unity MiB | GPU P95 ms | Median draws | Median triangles |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| active | 442 | 9.0 | 12.1 | 12.4 | 12.5 | 0 | 0 | 0 | 6.11 | 1,241 | 2,374,250 | 378 | 7.36 | 1,242 | 2,374,250 |
| activeOld | 478 | 8.4 | 8.7 | 9.3 | 15.9 | 0 | 0 | 0 | 5.27 | 2,261 | 5,663,044 | 373 | n/a | n/a | n/a |
| retail-run | 480 | 8.3 | 9.0 | 9.2 | 9.5 | 0 | 0 | 0 | 4.14 | 1,241 | 2,377,502 | 375 | 5.44 | 1,241 | 2,377,542 |

#### Northbridge sustained avenue

| Run | Frames | Mean ms | P95 ms | P99 ms | Peak ms | >16.67 ms | >25 ms | >50 ms | GPU ms | Last draws | Last triangles | Unity MiB | GPU P95 ms | Median draws | Median triangles |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| active | 2148 | 9.3 | 12.3 | 12.7 | 15.8 | 0 | 0 | 0 | 5.59 | 1,672 | 2,387,184 | 367 | 7.49 | 1,646 | 2,400,646 |
| activeOld | 2400 | 8.3 | 8.7 | 8.8 | 9.2 | 0 | 0 | 0 | 4.79 | 1,549 | 2,866,296 | 368 | n/a | n/a | n/a |
| retail-run | 2370 | 8.4 | 8.9 | 13.7 | 22.5 | 1 | 0 | 0 | 4.29 | 1,673 | 2,387,184 | 369 | 6.27 | 1,647 | 2,392,590 |

#### Northbridge sustained market

| Run | Frames | Mean ms | P95 ms | P99 ms | Peak ms | >16.67 ms | >25 ms | >50 ms | GPU ms | Last draws | Last triangles | Unity MiB | GPU P95 ms | Median draws | Median triangles |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| active | 2137 | 9.4 | 12.3 | 12.6 | 13.6 | 0 | 0 | 0 | 5.71 | 1,277 | 2,392,039 | 378 | 7.62 | 1,259 | 2,390,554 |
| activeOld | 2399 | 8.3 | 8.7 | 8.8 | 15.2 | 0 | 0 | 0 | 4.99 | 1,162 | 2,845,663 | 373 | n/a | n/a | n/a |
| retail-run | 2380 | 8.4 | 9.0 | 11.5 | 16.7 | 1 | 0 | 0 | 4.14 | 1,274 | 2,395,243 | 375 | 5.98 | 1,260 | 2,393,806 |

With the launcher, one of 2,380 market frames exceeded 16.67 ms and the maximum rounded to 16.7 ms. The 480 frames immediately before it peaked at 9.5 ms. On the avenue one of 2,370 exceeded the threshold, at 22.5 ms. Neither street had a frame over 25 ms. All four vendors travelled their routes, four pedestrians crossed and a commuter car changed hands.

The 20-second GPU means for the extracted ZIP were 4.29 ms on the avenue and 4.14 ms at the market compared with 4.79 and 4.99 ms for the previous player under the same argument. The earlier run of the current application had higher GPU means at 5.59 and 5.71 ms. The differences between these runs and the variable background workload mean the improvement is not uniform. The two current runs together had one frame over 16.67 ms out of 4,518 on the avenue and one out of 4,517 at the market. These are stationary camera samples with live traffic and pedestrians. They cannot establish uninterrupted performance for arbitrary travel or hardware.

### Installed launcher without caffeinate

A follow-up at 7eb1583 started the installed Jugar.command directly. We then passed the same process argument to the previous player without caffeinate. Both runs completed the same tour with zero game errors, thread notices or temporary allocator warnings. The current player recorded no frames over 16.67 ms on either street. Its market P99 fell from 12.8 to 9.2 ms while mean GPU time rose from 4.93 to 5.67 ms. The avenue GPU mean fell from 5.35 to 5.10 ms. Across the two actual launcher runs including the ZIP, one of 4,780 sustained market frames and one of 4,769 sustained avenue frames exceeded 16.67 ms. Neither exceeded 25 ms. These checks support the launcher for smoother delivery on this machine. They do not demonstrate consistent GPU savings.

#### Northbridge central avenue

| Run | Frames | Mean ms | P95 ms | P99 ms | Peak ms | >16.67 ms | >25 ms | >50 ms | GPU ms | Last draws | Last triangles | Unity MiB | GPU P95 ms | Median draws | Median triangles |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| launcher | 480 | 8.3 | 9.0 | 9.3 | 9.4 | 0 | 0 | 0 | 4.16 | n/a | n/a | 367 | 5.89 | 1,766 | 2,534,326 |
| freeOld | 442 | 9.0 | 12.6 | 13.0 | 15.9 | 0 | 0 | 0 | 5.58 | 1,503 | 2,756,350 | 365 | n/a | n/a | n/a |

#### Northbridge market

| Run | Frames | Mean ms | P95 ms | P99 ms | Peak ms | >16.67 ms | >25 ms | >50 ms | GPU ms | Last draws | Last triangles | Unity MiB | GPU P95 ms | Median draws | Median triangles |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| launcher | 480 | 8.3 | 9.0 | 9.2 | 9.5 | 0 | 0 | 0 | 5.10 | 1,240 | 2,377,502 | 378 | 6.80 | 1,240 | 2,378,054 |
| freeOld | 471 | 8.5 | 9.4 | 12.8 | 13.6 | 0 | 0 | 0 | 5.34 | 1,129 | 2,831,522 | 375 | n/a | n/a | n/a |

#### Northbridge sustained avenue

| Run | Frames | Mean ms | P95 ms | P99 ms | Peak ms | >16.67 ms | >25 ms | >50 ms | GPU ms | Last draws | Last triangles | Unity MiB | GPU P95 ms | Median draws | Median triangles |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| launcher | 2399 | 8.3 | 9.1 | 9.4 | 15.0 | 0 | 0 | 0 | 5.10 | 1,672 | 2,387,184 | 367 | 6.60 | 1,646 | 2,400,646 |
| freeOld | 2304 | 8.7 | 11.5 | 13.0 | 16.0 | 0 | 0 | 0 | 5.35 | 1,548 | 2,866,296 | 365 | n/a | n/a | n/a |

#### Northbridge sustained market

| Run | Frames | Mean ms | P95 ms | P99 ms | Peak ms | >16.67 ms | >25 ms | >50 ms | GPU ms | Last draws | Last triangles | Unity MiB | GPU P95 ms | Median draws | Median triangles |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| launcher | 2400 | 8.3 | 8.9 | 9.2 | 9.6 | 0 | 0 | 0 | 5.67 | n/a | n/a | 378 | 6.86 | 1,260 | 2,394,138 |
| freeOld | 2358 | 8.5 | 9.4 | 12.8 | 14.3 | 0 | 0 | 0 | 4.93 | 1,163 | 2,845,711 | 375 | n/a | n/a | n/a |

### Ordinary direct launch

The order was current, previous, previous, current ZIP. The players used the same command line without the extra process argument. Other render workloads varied during this series.

#### Northbridge central avenue

| Run | Frames | Mean ms | P95 ms | P99 ms | Peak ms | >16.67 ms | >25 ms | >50 ms | GPU ms | Last draws | Last triangles | Unity MiB | GPU P95 ms | Median draws | Median triangles |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| first | 151 | 26.3 | 44.8 | 57.5 | 62.9 | 112 | 77 | 5 | 5.48 | 1,634 | 2,398,304 | 370 | 8.23 | 1,737 | 2,533,650 |
| previous | 211 | 18.9 | 40.0 | 42.1 | 42.7 | 95 | 58 | 0 | 6.08 | 1,503 | 2,756,250 | 365 | n/a | n/a | n/a |
| previous2 | 214 | 18.7 | 36.8 | 40.6 | 41.4 | 107 | 57 | 0 | 6.02 | 1,504 | 2,756,250 | 368 | n/a | n/a | n/a |
| repeat | 171 | 23.5 | 42.8 | 49.4 | 54.8 | 105 | 72 | 1 | 5.56 | 1,634 | 2,398,304 | 370 | 8.21 | 1,729 | 2,527,184 |

#### Northbridge market

| Run | Frames | Mean ms | P95 ms | P99 ms | Peak ms | >16.67 ms | >25 ms | >50 ms | GPU ms | Last draws | Last triangles | Unity MiB | GPU P95 ms | Median draws | Median triangles |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| first | 128 | 31.2 | 56.4 | 111.2 | 142.7 | 99 | 76 | 10 | 5.18 | 1,232 | 2,376,998 | 375 | 7.97 | 1,236 | 2,377,502 |
| previous | 243 | 16.4 | 36.3 | 40.5 | 41.7 | 90 | 46 | 0 | 6.08 | 1,129 | 2,831,346 | 375 | n/a | n/a | n/a |
| previous2 | 183 | 21.7 | 37.1 | 41.2 | 47.1 | 107 | 66 | 0 | 9.78 | 1,131 | 2,831,522 | 373 | n/a | n/a | n/a |
| repeat | 229 | 17.5 | 41.0 | 44.3 | 45.5 | 111 | 43 | 0 | 5.33 | 1,233 | 2,377,086 | 375 | 7.78 | 1,235 | 2,377,502 |

#### Northbridge sustained avenue

| Run | Frames | Mean ms | P95 ms | P99 ms | Peak ms | >16.67 ms | >25 ms | >50 ms | GPU ms | Last draws | Last triangles | Unity MiB | GPU P95 ms | Median draws | Median triangles |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| first | 868 | 23.0 | 41.0 | 47.0 | 73.4 | 541 | 344 | 5 | 5.49 | 1,653 | 2,386,992 | 370 | 7.96 | 1,641 | 2,387,184 |
| previous | 838 | 23.9 | 43.0 | 55.0 | 81.2 | 529 | 363 | 14 | 6.07 | 1,548 | 2,866,296 | 365 | n/a | n/a | n/a |
| previous2 | 861 | 23.2 | 42.0 | 49.7 | 73.0 | 514 | 368 | 8 | 6.16 | 1,549 | 2,866,296 | 368 | n/a | n/a | n/a |
| repeat | 1081 | 18.5 | 40.7 | 46.8 | 104.2 | 427 | 275 | 5 | 5.56 | 1,654 | 2,404,538 | 370 | 8.15 | 1,641 | 2,387,184 |

#### Northbridge sustained market

| Run | Frames | Mean ms | P95 ms | P99 ms | Peak ms | >16.67 ms | >25 ms | >50 ms | GPU ms | Last draws | Last triangles | Unity MiB | GPU P95 ms | Median draws | Median triangles |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| first | 894 | 22.4 | 41.3 | 52.1 | 75.2 | 540 | 328 | 13 | 5.45 | 1,271 | 2,395,435 | 375 | 7.87 | 1,256 | 2,394,138 |
| previous | 1070 | 18.7 | 40.4 | 45.0 | 59.7 | 464 | 291 | 1 | 6.04 | 1,161 | 2,845,663 | 375 | n/a | n/a | n/a |
| previous2 | 791 | 25.3 | 41.8 | 47.7 | 58.6 | 551 | 405 | 3 | 9.70 | 1,162 | 2,845,663 | 373 | n/a | n/a | n/a |
| repeat | 1026 | 19.5 | 40.8 | 45.5 | 89.0 | 508 | 304 | 8 | 5.25 | 1,269 | 2,395,387 | 375 | 7.81 | 1,256 | 2,394,031 |

With equal weight for each 20-second run, mean GPU times fell from 6.115 to 5.525 ms on the avenue and 7.87 to 5.35 ms at the market. The second market control was much slower on the GPU than the first. Even relative to 6.04 ms in the faster control, the two new market runs measured 5.45 and 5.25 ms. Both new runs recorded 1,256 median draws and approximately 2.39 million median triangles. The street cells add draw calls while reducing distant geometry. Memory at the market was 375 MiB in both new runs.

The avenue median of the two wall P99s went from 52.35 to 46.9 ms. The market went from 46.35 to 48.8 ms. The market had 696/1,861 vs 632/1,920 frames over 25 ms and 4 vs 21 over 50 ms. The initial four seconds at the market included a 142.7 ms stall on first. The extracted ZIP reached 89 ms during the long window. The graphics improvement does not establish a general wall-time improvement. In the previous milestone steady recorded 82/2,033 over 16.67 ms and 6 over 25 ms at the market. Before building, reference recorded 489/704 and 383 over those limits, with an unrelated load spike. Keep these out of the four-run comparison.

A separate experiment used a session-scoped Foundation activity in a native player. It logged two matched start/end pairs in each run, but still had 404/1,236 and 474/1,064 frames over 16.67 ms at the market. The game code for that experiment was removed. The experimental builds are excluded from the shipping comparison.

### Editor and player shutdown

The [independent control](../../tools/check-unity-exit.sh) generated a new package-free project. The four quit runs with cold import, three job workers, warm import and no graphics produced 1, 3, 1 and 1 Mono thread notices. Adding a single Editor script reproduced three more in order, one before entering Play Mode, one when returning to edit mode and one at final shutdown. The same three appeared in two independent control runs. The script now checks both mode transitions and cleanup because an explicit Editor exit omits the normal batch quit banner.

Six additional batch quits with a separate empty project produced one notice with zero job workers, three with `-no-job-workers` alone and one each with both worker counts at zero, with all three options, with graphics and package manager also disabled, and on warm restart with zero job workers. No control reported a temporary allocator warning. All eleven commands in the final control set returned zero.

All 530 simulation tests and 35 coastal EditMode tests passed. The first Play Mode run had 31 passes and one failure returning from the tactical camera after Tab. An unchanged rerun and the final pass after removing the macOS experiment passed all 32 tests, including both regressions for local coverage and street meshes. The intermittent input failure was not reproduced in either rerun. The final Metal build has no Afterfall surface shader diagnostic. Effekseer still emits four integer division and remainder performance warnings.

The final build, EditMode and Play Mode sessions had 2, 1 and 3 Mono premature thread finalization notices respectively. The problem remains reproducible outside the game. The Editor tests and build succeeded with no temporary allocator diagnostics. All ten original player runs exited with zero logged errors, thread notices or temporary allocator warnings. This includes the initial reference, four direct comparisons, the two argument controls, two runs of the experimental package and the final launcher. Each verified four crossings, four market routes, the car handover and the separate save directory. The macOS player uses IL2CPP. The Editor continues to use Mono.

## Northbridge frame times and character movement

December 20, 2026. macOS arm64, Apple M2 Max, Metal, Unity 6000.3.28f1 IL2CPP, 1920 × 1080, normal vertical sync, three player workers. Both builds used Survival, coast3 seed 20261107, starting in the same nine-room house at 43 Pilgrim Avenue. The [signal tour](../TESTING.md#kessel-coast-and-native-player) samples four seconds at the avenue before the handover and four at the market afterwards. Use `tools/geography/coast/timing.py` on complete logs. Frame intervals come from wall time between Updates. Counts above each threshold are cumulative. The previous player (`52a2131`) did not report counts. GPU time averages Unity timing samples. Draw calls and triangles are single frame readings at the end of the window. Zero readings are marked unavailable. Memory is the Unity allocation counter, excluding any unreported driver allocations.

The intermediate package already included visual detail, animation and UI changes. It preceded the shared prop deadline, scan changes and braking fix. It saw a scenery peak of 10.03 ms on the second avenue pass. The first previous run overlapped a module download. The second previous run overlapped a short traffic probe and test compilation. The third previous run overlapped a local gallery preview during the approach to Gullhaven. The first intermediate market window was close to a native sampling session. Treat these as observations under variable system load. The shared budget package added braking and streaming changes. The current build also reuses city geometry buffers. Both ran after local builds, simulation and Unity tests finished.

### Avenue before handover

| Run | Frames | Mean ms | P95 ms | P99 ms | Peak ms | >16.67 ms | >25 ms | >50 ms | GPU ms | Draw calls | Triangles | Unity MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Previous 1 | 469 | 8.5 | 8.7 | 19.4 | 25.9 | n/a | n/a | n/a | 5.99 | 1,970 | 3,212,006 | 365 |
| Intermediate 1 | 462 | 8.7 | 11.6 | 13.4 | 38.6 | 2 | 1 | 0 | 5.61 | 1,503 | 2,756,350 | 365 |
| Previous 2 | 412 | 9.7 | 17.1 | 26.1 | 47.2 | n/a | n/a | n/a | 5.63 | 1,969 | 3,211,918 | 365 |
| Intermediate 2 | 388 | 10.3 | 20.9 | 27.3 | 46.4 | 33 | 6 | 0 | 5.54 | 1,499 | 2,756,250 | 366 |
| Shared budget | 455 | 8.8 | 12.1 | 14.9 | 15.3 | 0 | 0 | 0 | 5.44 | n/a | n/a | 365 |
| Previous 3 | 356 | 11.2 | 17.0 | 24.4 | 38.3 | n/a | n/a | n/a | 5.75 | 1,969 | 3,211,918 | 365 |
| Shared budget ZIP | 342 | 11.7 | 21.0 | 30.2 | 44.7 | 36 | 6 | 0 | 5.51 | n/a | n/a | 365 |
| Current | 414 | 9.7 | 16.6 | 23.6 | 27.6 | 19 | 3 | 0 | 7.14 | 1,515 | 2,864,876 | 367 |
| Current ZIP | 429 | 9.3 | 12.8 | 13.3 | 16.7 | 1 | 0 | 0 | 5.24 | 1,499 | 2,756,438 | 368 |

### Market after handover

| Run | Frames | Mean ms | P95 ms | P99 ms | Peak ms | >16.67 ms | >25 ms | >50 ms | GPU ms | Draw calls | Triangles | Unity MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Previous 1 | 462 | 8.7 | 8.9 | 26.1 | 35.5 | n/a | n/a | n/a | 5.62 | 1,749 | 3,322,924 | 376 |
| Intermediate 1 | 278 | 14.4 | 16.0 | 18.1 | 25.9 | 6 | 1 | 0 | 10.07 | 1,289 | 2,839,152 | 376 |
| Previous 2 | 400 | 10.0 | 17.2 | 28.3 | 54.8 | n/a | n/a | n/a | 5.31 | 1,754 | 3,322,384 | 376 |
| Intermediate 2 | 451 | 8.9 | 11.1 | 22.7 | 25.1 | 14 | 1 | 0 | 5.29 | 1,408 | 2,944,220 | 371 |
| Shared budget | 430 | 9.3 | 12.6 | 13.0 | 16.3 | 0 | 0 | 0 | 8.40 | 1,411 | 2,944,044 | 375 |
| Previous 3 | 390 | 10.2 | 13.4 | 16.0 | 16.5 | n/a | n/a | n/a | 9.44 | 1,754 | 3,326,052 | 376 |
| Shared budget ZIP | 422 | 9.5 | 13.3 | 16.4 | 25.0 | 3 | 0 | 0 | 8.93 | 1,399 | 2,936,272 | 375 |
| Current | 479 | 8.3 | 9.0 | 9.2 | 9.4 | 0 | 0 | 0 | 7.56 | 1,409 | 2,937,840 | 373 |
| Current ZIP | 403 | 9.9 | 13.0 | 13.3 | 16.3 | 0 | 0 | 0 | 8.64 | 2,804 | 5,882,184 | 373 |

The medians of the individual P99 measurements changed from 24.4 to 18.45 ms on the avenue and 26.1 to 11.25 ms in the market. The P95 medians changed from 17.0 to 14.7 ms on the avenue and 13.4 to 11.0 ms in the market. These are medians of separate windows. Three previous and two current passes provide a small sample. Times include display and OS scheduling. Zero graphics counters are excluded from geometry comparisons. The avenue median of valid last-frame draw counts was 1,507 compared with 1,969 previously. The market median of valid last-frame draw counts was 2,106.5 compared with 1,754 previously. The last market readings were 1,409 draws and 2,937,840 triangles in the current player, then 2,804 and 5,882,184 in the extracted ZIP. Keep both readings. They do not support a market geometry reduction. The median GPU timing sample means rose from 5.75 to 6.19 ms on the avenue and 5.62 to 8.10 ms at the market. The shorter wall-time tail did not translate into a consistent reduction in GPU time.

Distant parked cars change renderers while keeping their door colliders, wheels and interactions. The city swaps small trim earlier, retaining rooflines and awnings. Distant character poses run on staggered frames. Nearby characters and working colonists get full updates. No pedestrians or traffic routes were removed. The minimap skips redundant work when the player and camera are still. Damage, input and aiming retain immediate feedback. Prop creation shares the remaining integration budget with navigation and ground. A busy streamer can delay a neighbourhood scan by up to 50 ms plus frame granularity.

A session reuses vertex and index buffers after copying seats and colliders. Each of three concurrent jobs can leave up to 8 MiB of detailed vertex and index arrays plus 1 MiB for skylines. No UV channel storage is populated until the first textured quad. The player, extracted ZIP and extended run reused workspaces for 38/50, 36/48, 36/48 detailed/skyline jobs respectively. These counts measure reuse events. The incremental GC counter cannot tell us which frame a collection interrupted or how many bytes the cache saved.

### Extended observation

The extended tour holds the same two views for another twenty seconds each. It changes the traffic clock going into the crossing, so its figures are reported separately. Scenery is the peak sum of measured main-thread integration work in a frame. It excludes worker computation and graphics presentation. The change in `GC.CollectionCount(0)` is a runtime counter, not a duration or evidence of a complete blocking collection.

| Run | Frames | Mean ms | P95 ms | P99 ms | Peak ms | >16.67 ms | >25 ms | >50 ms | GPU ms | Draw calls | Triangles | Unity MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Shared budget / Avenue 4 s | 434 | 9.2 | 12.7 | 15.3 | 41.1 | 2 | 1 | 0 | 5.76 | 1,503 | 2,756,350 | 365 |
| Shared budget / Avenue 20 s | 2,213 | 9.0 | 12.6 | 13.2 | 21.0 | 3 | 0 | 0 | 5.72 | 3,096 | 5,732,592 | 365 |
| Shared budget / Market 4 s | 417 | 9.6 | 13.1 | 16.3 | 21.1 | 2 | 0 | 0 | 5.47 | 1,130 | 2,831,522 | 375 |
| Shared budget / Market 20 s | 1,922 | 10.4 | 16.1 | 21.3 | 33.4 | 58 | 8 | 0 | 6.02 | 2,322 | 5,691,326 | 376 |
| Current / Avenue 4 s | 439 | 9.1 | 14.1 | 15.9 | 17.7 | 3 | 0 | 0 | 5.27 | 1,503 | 2,756,350 | 365 |
| Current / Avenue 20 s | 2,323 | 8.6 | 10.8 | 13.7 | 16.3 | 0 | 0 | 0 | 5.19 | 1,548 | 2,866,296 | 365 |
| Current / Market 4 s | 463 | 8.6 | 10.7 | 14.5 | 24.1 | 1 | 0 | 0 | 7.72 | 1,129 | 2,831,522 | 376 |
| Current / Market 20 s | 2,033 | 9.8 | 16.5 | 18.8 | 31.3 | 82 | 6 | 0 | 9.29 | 1,163 | 2,845,711 | 376 |

In the shared budget package, three avenue frames and 58 market frames exceeded 16.67 ms during the 20 s observations. The latter included eight over 25 ms. Neither exceeded 50 ms. Both recorded a counter delta of one. Peak scenery was 0.11 and 0.10 ms respectively. The initial avenue sample still had a 41.1 ms frame, including a peak of 29.06 ms between Update and LateUpdate in that window. These observations do not establish the cause of each spike. The last graphics readings in both of its extended windows are roughly double those of nearby frames and are retained as reported. The four-second and twenty-second results are separate.

These figures cover the 20 s windows in the current package. All 2,323 avenue frames took less than 16.67 ms. P99 was 13.7 ms, with a 16.3 ms peak. The GC counter changed by 1 and measured scenery peaked at 0.14 ms. The market recorded 82 of 2,033 frames over 16.67 ms, 6 over 25 ms and 0 over 50 ms. P99 was 18.8 ms, with a 31.3 ms peak. The GC counter changed by 1 and measured scenery peaked at 0.12 ms. The current market window had fewer frames above 25 ms but a higher proportion above 16.67 ms (4.0% versus 3.0%). It still shows sporadic frame delays.

An early prototype threw three exceptions before the camera was available. The final view defaults to full updates until the camera exists. The failed prototype and the first extended run with a moving driver are excluded from the tables.

### Movement and stopping

The character gallery sampled a full idle loop. Lateral chest displacement fell from ±2.3 to ±0.9 cm, fore and aft from ±0.7 to ±0.3 cm, and peak tilt from 3° to 2°. PlayMode measured 1.82 cm peak-to-peak sway and 15.2° upper-arm travel at 1.3 m/s, 49.3° at 3.6 m/s. At the 7.2 m/s sprint the revised cycle covers 3.6 m, with two cycles per second. It lengthens flight while retaining contact distance. The tests integrate complete cycles at different frame rates. Speeds, directed actions and save format are unchanged. The separate pavement recording used a fixed capture step at 30 Hz. Its 300 frames are excluded from all timing comparisons.

The first extended tour observed a signalled commuter still doing 2.6 m/s when checked. A route probe found a second stop line 27.59 m before the main lights on that approach and reproduced a late stop on another approach. The driver now checks braking distance at all crossings, and tracks a decreasing speed limit independently of route sampling. The interaction test still requires a full stop before taking the wheel. The [street survey](../../tools/geography/README.md#coast3-junctions-and-local-traffic) saw 1,468 local pedestrian groups and 796 local cars move across 408 windows, with 44,288 entries and zero non-green entries. This is a finite simulation sample. The regenerated lane and signal files matched the repository byte for byte.

### Shutdown controls

All 530 .NET, 35 coast EditMode and 30 PlayMode tests passed. Two PlayMode checks cover quitting before loading finishes and repeated quit during play. The game prevents new work before joining map, terrain and building tasks. The native IL2CPP runs recorded zero errors, Mono thread notices or temporary allocator diagnostics.

The pinned macOS Editor still emitted 2, 1 and 3 Mono thread finalization notices across the build, coast EditMode and PlayMode reloads and exit respectively. All commands exited successfully. No C# compiler, TLS allocator or JobTempAlloc diagnostics were recorded. Four additional package-free [empty project controls](../../tools/check-unity-exit.sh) also returned zero and emitted one notice apiece. All used zero job workers and the managed debugger disabled. The first was cold, the second warm, the third used `-nographics -noUpm -disable-assembly-updater` and the fourth `-force-gfx-direct -disable-assembly-updater`. This reproduces the message without AFTERFALL code. The underlying Editor issue remains open. The game does not filter the logs.

## Recruiting pedestrians in Kessel Coast

December 20, 2026. Alternating [neighbourhood and signal tours](../TESTING.md#kessel-coast-and-native-player), previous traffic package (`b68b661`) and new pedestrian package. Both used coast3 seed 20261107, Survival, 1920 × 1080, macOS arm64, M2 Max, Metal, Unity 6000.3.28f1 IL2CPP, normal vertical sync and three player job workers. Each stage measures four seconds with the same scripted camera. GPU time averages the available frame timing samples. Draw calls, triangle count and Unity allocated memory are end readings. The ZIP run rendered the avenue but returned zero for both last-frame graphics counters. Those two values are marked unavailable and excluded from geometry comparisons. The same run counted exactly twice as many market triangles as the preceding new run. That reading is retained. The order of the rows is the run order.

### Central avenue before taking the wheel

| Player | Frames | Mean ms | P95 ms | P99 ms | Peak ms | GPU ms | Draw calls | Triangles | Unity MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| New 1 | 446 | 9.0 | 14.0 | 14.6 | 14.8 | 5.38 | 1,968 | 3,211,762 | 365 |
| Previous 1 | 479 | 8.3 | 8.7 | 9.1 | 9.3 | 5.83 | 2,185 | 6,501,108 | 364 |
| New 2 | 474 | 8.4 | 8.9 | 12.3 | 17.1 | 5.46 | 1,970 | 3,212,006 | 365 |
| Previous 2 | 420 | 9.5 | 12.9 | 13.2 | 13.9 | 5.80 | 2,169 | 6,408,160 | 364 |
| New 3 (ZIP) | 455 | 8.8 | 12.2 | 13.4 | 15.5 | 5.54 | n/a | n/a | 367 |
| Previous 3 | 466 | 8.6 | 10.7 | 13.2 | 13.5 | 5.52 | 2,169 | 6,408,160 | 364 |

### Market after taking the wheel

| Player | Frames | Mean ms | P95 ms | P99 ms | Peak ms | GPU ms | Draw calls | Triangles | Unity MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| New 1 | 219 | 18.2 | 52.1 | 109.3 | 252.1 | 10.40 | 1,750 | 3,324,596 | 376 |
| Previous 1 | 480 | 8.3 | 8.8 | 9.4 | 11.2 | 5.69 | 1,985 | 7,972,628 | 374 |
| New 2 | 463 | 8.6 | 11.0 | 13.4 | 15.2 | 5.45 | 1,749 | 3,322,924 | 376 |
| Previous 2 | 376 | 10.6 | 13.0 | 13.3 | 13.6 | 6.45 | 1,991 | 7,977,452 | 374 |
| New 3 (ZIP) | 465 | 8.6 | 10.8 | 13.3 | 13.8 | 5.62 | 3,500 | 6,645,848 | 373 |
| Previous 3 | 452 | 8.8 | 12.5 | 13.8 | 15.7 | 5.82 | 1,993 | 7,974,200 | 374 |

Across the three runs per version, the median triangle count fell by 49.9% on the avenue and 58.3% in the market. Draw calls fell by 9.2% and 12.1%. Median GPU time changed from 5.8 to 5.46 ms and from 5.82 to 5.62 ms, respectively. The medians of the three run P95s changed from 10.7 to 12.2 ms on the avenue and from 12.5 to 11 ms at the market. Median Unity allocation rose by 1 MiB on the avenue and 2 MiB in the market. The first new market sample reached 252.1 ms, including 238.44 ms between Update and LateUpdate. The first repeat peaked at 15.2 ms. The cause of the spike remains unresolved. The geometry savings do not guarantee consistent frame pacing.

Two exploratory previous-player runs during Editor package preparation recorded avenue means of 16.2 and 13.6 ms and P95 of 18.0 and 24.2 ms. They are outside the alternating comparison. Traffic and the visible set vary with the clock. The player did not expose managed bytes per frame or graphics driver memory in these samples. Unity allocations exclude other process memory.

Near façades keep their detailed trim. Grouped meshes use simpler accents at distance. Distant cars use a cached silhouette with separate thresholds for entering and leaving the detailed view. The simulation still tests moving traffic and crossings. A repeat of the [junction survey](../../tools/geography/README.md#coast3-junctions-and-local-traffic) matched the previous result across 408 simulation windows. All 1,468 local crossing routes and 796 local cars moved. The survey observed 44,288 entries and zero on non-green signals. This is a finite sample with scripted positions.

### Recruitment and saves

The EditMode tests exercise 1,468 independent offers by reusing a test bed between cases, plus 42 original walkers with distinct beds. This checks individual eligibility. It does not measure a colony of 1,510 simultaneous members. The native towns tour checked the interaction target and named offer at 18 of 18 stops. Pedestrians moved over a metre at 17 stops and at least one local car did so at 14 during the brief observations. At Crown Hill the scripted player aimed a physics ray at Hana Hale, tried without a bed, then provided a bedroll and one First Aid Kit. The interaction handler produced one member and one view. The tour calls the handler directly after targeting.

A save from the previous traffic code had 29 visited chunks, 83 parked cars, an emptied stall and a pedestrian in mid-crossing. The new session retained the crossing progress, accepted Bram Fenn and kept the same member, bed and pack through two further reloads. No load warnings, duplicate pedestrian, restocked stall or moved parked cars were observed.

### Shutdown checks

All 528 .NET, 33 coast EditMode and 26 PlayMode tests passed. The shutdown test invokes the quit handler twice on a live session. It checks pending generation, map workers and terrain painting. The native player tours recorded no errors, premature thread finalization messages or temporary allocator diagnostics. The final Editor logs contained two premature thread finalization notices on building the native player, one in EditMode and three across PlayMode reloads. No C# compiler warnings or temporary allocator diagnostics were observed.

A new download of the pinned Editor matched the installed executable byte for byte. Before adding the build module, the [blank project](../../tools/check-unity-exit.sh) produced one Mono notice cold, three with three workers, one with zero and one headless. Five further zero-worker controls on the installed Editor each printed one. All nine completed successfully with no temporary allocator diagnostics. The [native thread sample](#macos-editor-shutdown) identifies engine workers and preload activity. The Editor notice remains reproducible without the game. No log filter or Editor binary change was used.

## Traffic throughout Kessel Coast

December 20, 2026. Same coast3 seed 20261107, central avenue in the neighbourhood tour, 1920 × 1080, macOS arm64, M2 Max, Metal, Unity 6000.3.28f1 IL2CPP, three player job workers. Each sample covers four seconds before the scripted handover. GPU time and allocated memory are end readings.

| Package | Frames | Mean ms | P95 ms | P99 ms | Peak ms | GPU ms | Unity allocated MiB |
|---|---:|---:|---:|---:|---:|---:|---:|
| Central signals, packaged repeat | 477 | 8.4 | 8.6 | 9.5 | 13.1 | 6.41 | 363 |
| Coast routes, first build | 469 | 8.5 | 8.8 | 15.8 | 19.8 | 5.48 | 367 |
| Coast routes, during other tests | 297 | 13.5 | 25.3 | 44.6 | 58.8 | 6.03 | 365 |
| Coast routes, repeat | 410 | 9.7 | 13.7 | 13.9 | 21.9 | 5.85 | 364 |

The first coast build preceded the Kesselmouth stop correction and the waiting pads. The first run of the final traffic layout overlapped .NET validation. With other tests finished, its repeat still took 5.1 ms longer at P95 than the previous packaged repeat and allocated 1 MiB more. These are short samples at one location. The player activated 41 agent components in the avenue sample. The 1,468 additional crossing pedestrians use local route positions and models streamed near the player. They do not all simulate on the NavMesh.

### Junction coverage and motion

The [route and signal compiler](../../tools/geography/README.md#coast3-junctions-and-local-traffic) reproduced the committed packet. The independent graph count found 1,763 junctions on one connected public road network. A route approaches each junction within 4.6 m. The 1,469 signal groups include the existing downtown controller. The first packet allowed a queue to occupy a crossing near Kesselmouth. Reserving the narrow section before the stripes cleared that crossing.

The [simulation survey](../../tools/dotnet/ArtPreview/StreetSurvey.cs) used 408 observation points, five 48-second daylight cycles each, advancing at 250 ms intervals. It saw all 796 local cars travel over 6 m, a moving pedestrian and a passing vehicle in each of 1,468 additional groups, and a stopped car at a red in 1,430 groups. All 44,288 entries across local stop lines were green. No sampled pair of local car centres came within 2.05 m. This checks sampled centres and signal entry. It does not measure continuous body contact, player obstruction, scheduled buses or every possible turn.

The [towns tour](../TESTING.md#kessel-coast-and-native-player) streamed all 18 bus stop areas. The first build saw a pedestrian move over a metre at all 18. The final camera stopped at mid-crossing and measured over a metre at 17 and 0.8 m at Gullhaven. Cars were present in all 18 and moved over a metre in 14 of these short samples on both builds. The central junction test separately observed red, amber, green, a held car and all four pedestrians travelling over 10 m on the NavMesh. A driver stopped from 8.6 m/s, left the autonomous fleet and travelled 8.0 m under scripted player input. The repeat recorded 8.2 m.

The original scripted coastal drive followed the road centre, met an oncoming car and stopped 412 m into the route. It failed the distance check even though all 4,182 eligible terrain samples were ready. The [updated driver](../../Assets/_Afterfall/Scripts/Presentation/Game/AutoTour.Expansion.cs) follows a right-hand lane, narrows the offset beside the departure bays and checks signals, pedestrians and traffic ahead. This changes only the test input. The corrected driver covered 1,813 m, finished within 1 m of the endpoint with 100% body condition and had detailed terrain 100 m ahead at all 19,827 samples above the 20 km/h threshold. Over 33,720 frames, including waits for signals and queues, wall time was 8.3 ms at P50, 8.9 ms at P95 and 9.4 ms at P99. The last build changed the scripted coastal drive only and the Editor again logged two thread notices.

An earlier save from `e8a363f` contained 29 visited chunks. Two loads retained all 83 parked cars at their saved poses, the emptied market stall with ID 793, 38 pavement survivors and four central crossing survivors. Both loaded 48 central and 796 local cars without migration warnings.

### Shutdown control and tests

The pinned macOS installer carried a trusted Unity Technologies installer signature. Its freshly extracted Editor executable matched the installed binary byte for byte. Before adding the IL2CPP module, [the empty project](../../tools/check-unity-exit.sh) again emitted 1, 3, 1 and 1 premature Mono thread finalization notices on cold, three workers, zero workers and headless exits. All four commands exited successfully. See [the earlier native sample](#macos-editor-shutdown).

The initial packaging command for the final traffic layout, coast EditMode and first PlayMode editor exits recorded two, one and three thread notices. The native player logs had zero engine errors, thread notices or temporary allocator diagnostics. No output was filtered from the raw logs. All 525 .NET tests and 30 coast EditMode tests passed. The first PlayMode suite failed to switch the camera back on Tab. A full repeat with the same code passed all 25 tests and again reported three thread notices. The intermittent input failure has no confirmed cause.

## Northbridge crossings and driving

December 20, 2026. Comparison with the preceding street traffic package at the central avenue camera, before any interaction. Both used the same coast3 seed 20261107, 1920 × 1080, Unity 6000.3.28f1 IL2CPP macOS player, M2 Max, Metal and three player workers. Each sample covers four seconds. The first signals sample predates the change to background job shutdown. The repeat uses the packaged player with that change.

| Package | Frames | Mean ms | P95 ms | P99 ms | Peak ms | GPU ms at end | Unity allocated MiB |
|---|---:|---:|---:|---:|---:|---:|---:|
| Street traffic | 479 | 8.4 | 9.4 | 9.5 | 14.1 | 5.96 | 364 |
| Signals | 468 | 8.5 | 9.4 | 13.7 | 21.8 | 6.17 | 365 |
| Signals, packaged repeat | 477 | 8.4 | 8.6 | 9.5 | 13.1 | 6.41 | 363 |

The first signal run matched the previous P95 but P99 rose 4.2 ms. The packaged repeat matched the previous P99 and reduced P95 by 0.8 ms. Both had 41 active agent components, up from 37. These short samples do not establish a sustained improvement or measure long-session performance. Thirteen of 15 nearby walkers moved more than a metre and eight of 12 nearby cars moved over five metres during the motion check. Stops and queues are expected. The later market sample follows the handover and is no longer at the same simulation time as the previous package.

The [additional tour stage](../TESTING.md#kessel-coast-and-native-player) observed green, amber, a stopped car on red and the pedestrian phase. All four crossing agents travelled over ten metres on the NavMesh. The scripted interaction stopped a commuter from 8.6 m/s, left 47 in circulation and drove 8.4 m with the player vehicle physics. The tour calls the interaction handler and supplies driving input programmatically. It does not test manual aiming. The packaged repeat reproduced the crossing count, stop, handover and driving distance. Separate tests check all approaches for five cycles, entry from outside the district and vehicle identity after reloading.

With a sedan blocking the east crossing, three people reached the opposite kerb and one waited. After removing the car, the fourth crossed in the next cycle. Both cycles included a save and reload at 39.75 seconds into the phase sequence. A separate migration check opened a save from `3380695` with 29 visited chunks. Two loads retained all 83 parked cars in place, the emptied market stall and 38 pavement walkers. Four crossing agents appeared once each when the area streamed in. Neither load reported warnings.

The companion runs reached all 98,824 room targets through 8,316 entrances and hit 130,539 furniture colliders from use points. The fleet check observed all four service types. Passenger and freight checks reached Northbridge by bus, Kesselmouth by ferry, Greater Millbrook by train and Gullhaven by air. The Strandhall drive reached the endpoint after 1,814 m with detailed terrain 100 m ahead at all 17,398 qualifying samples. The trip and drive overlapped other validation work and are excluded from timing comparisons. These runs used the first signals player.

### Shutdown controls with signals

Route planning, creative entrance selection, surface pixel generation, icon drawing and terrain preparation now finish before session or menu teardown. A regression test closes the planner during a network build. With these changes the build, coast EditMode and PlayMode logs still contained two, one and three premature thread finalization notices respectively. No JobTempAlloc or unfreed TLS diagnostics appeared. All seven native runs, including the packaged repeat, recorded zero errors, thread notices or temporary allocator diagnostics.

The [empty project control](../../tools/check-unity-exit.sh) on macOS 27.2.1 arm64 reproduced counts of 1, 3, 1 and 1 on 6000.3.28f1 for cold, three workers, zero workers and headless. A non-batch launch with zero workers and the managed debugger disabled also emitted one. With incremental GC off in a separate empty control, a default debugger launch and a headless launch with the managed debugger disabled each emitted one. All seven processes returned zero. These observations agree with the [native thread sample](#macos-editor-shutdown). The Editor issue remains open.

## Northbridge street traffic

December 20, 2026. The reference is the markets release. Both runs used seed 20261107, coast3, the [same scripted stops and cameras](../TESTING.md#kessel-coast-and-native-player), a locally signed Unity 6000.3.28f1 IL2CPP player, Apple M2 Max, Metal, three player workers and 1920 × 1080. Each timing window lasted four seconds.

| View | Frames | Mean ms | P95 ms | P99 ms | Peak ms | Unity allocated MiB |
|---|---:|---:|---:|---:|---:|---:|
| Gullhaven front room, markets | 472 | 8.5 | 9.9 | 15.3 | 17.6 | 346 |
| Gullhaven front room, traffic | 470 | 8.5 | 10.2 | 13.8 | 15.9 | 346 |
| Central avenue, markets | 476 | 8.4 | 9.0 | 10.3 | 15.4 | 362 |
| Central avenue, traffic | 479 | 8.4 | 9.4 | 9.5 | 14.1 | 364 |
| Market square, markets | 477 | 8.4 | 9.0 | 11.0 | 12.0 | 362 |
| Market square, traffic | 479 | 8.3 | 8.6 | 9.3 | 9.5 | 365 |

The avenue mean held steady with 37 active agent components. P95 rose 0.4 ms, P99 fell 0.8 ms and Unity allocation rose 2 MiB. These short samples exclude the subsequent motion captures and cannot rule out longer traversal spikes. Per-frame managed allocation and graphics driver memory were unavailable.

An early run moved four of ten nearby cars over five metres. After reserving lanes against parking, seven of seven in the final sample cleared five metres and matched their simulated position within 0.6 m. Thirteen of fourteen pedestrians on the NavMesh within 120 m moved over a metre. The square check saw four of four residents walk. These samples do not exercise all 48 cars and 38 new walkers at once. Separate isolated player tests reached all 98,824 room targets and 8,316 entrance openings and probed 130,539 fitting colliders.

### Coast3 driving and transport

The same Strandhall drive covered 1,814 m in each build. Markets recorded 18,113 frames at 8.3 / 9.4 / 10.9 ms for P50 / P95 / P99. Traffic recorded 18,180 frames at 8.3 / 9.2 / 9.6 ms. Detailed terrain 100 m ahead was available at all 17,904 qualifying samples at or above 20 km/h in the new run. The route is outside the downtown traffic area.

The fleet check observed one moving body per service type. Separate passenger and freight checks reached Northbridge by bus, Kesselmouth by ferry, Greater Millbrook by rail and Gullhaven by air. The trip reported a peak upload of 3.52 ms over 63 activations. All six final native runs exited with zero errors, Mono thread notices or temporary allocator diagnostics. This does not cover every booking or a full day of live traffic.

### Editor control across patches

The project build, coastal EditMode and PlayMode logs recorded two, one and three premature thread finalization notices respectively. The native neighbourhood, room and fitting runs logged zero. No temporary allocator diagnostics appeared in those runs. The [empty-project control](../../tools/check-unity-exit.sh) returned zero for every invocation on macOS 27.2.1 arm64.

| Editor | Cold, 0 workers | Warm, 3 workers | Warm, 0 workers | Headless, 0 workers |
|---|---:|---:|---:|---:|
| 6000.3.28f1 | 1 | 3 | 1 | 1 |
| 6000.3.31f1, separate install | 1 | 3 | 1 | 1 |

Two further .28 runs with zero job workers and `-gc-helper-count 0` printed one notice each. The second also used `-standbyWorkerCount 0 -nographics -noUpm` in the empty project. See the [thread correlation](#macos-editor-shutdown). The Editor warning remains reproducible without game code. No log filtering, engine changes or global preference changes were applied.

## Northbridge markets

December 20, 2026. Same [neighbourhood stages](../TESTING.md#kessel-coast-and-native-player), seed 20261107, Apple M2 Max, macOS IL2CPP, Metal, Unity 6000.3.28f1, three player workers, 1920 × 1080. The reference is the isolated coast3 run from December 19. Each build entered 43 Pilgrim Avenue and loaded eight detailed downtown buildings. The market is a new stage. The four-second samples exclude startup and teleport time.

| View | Frames | Mean ms | P95 ms | P99 ms | Peak ms | Unity allocated MiB |
|---|---:|---:|---:|---:|---:|---:|
| Front room, earlier coast3 | 466 | 8.6 | 10.8 | 13.8 | 16.3 | 343 |
| Front room, markets | 472 | 8.5 | 9.9 | 15.3 | 17.6 | 346 |
| Central avenue, earlier coast3 | 478 | 8.4 | 9.4 | 9.7 | 13.8 | 358 |
| Central avenue, markets | 476 | 8.4 | 9.0 | 10.3 | 15.4 | 362 |
| Market square | 477 | 8.4 | 9.0 | 11.0 | 12.0 | 362 |

The avenue used 4 MiB more than the reference. Its P95 was 0.4 ms lower and P99 was 0.6 ms higher. Front room P99 rose by 1.5 ms. These short samples cannot establish a general improvement or rule out traversal spikes. Four market residents moved more than a metre each on the live NavMesh. The route and fitting passes separately checked 98,824 room targets, 8,316 entrance openings and 130,539 solid fitting colliders.

### Session and Editor shutdown

The session now waits for outstanding chunk generation and scenery preparation, including abandoned views. Terrain painting retains its existing cancellation path. The [control script](../../tools/check-unity-exit.sh) uses an empty manifest and no game scripts. The installed Editor returned zero in all four controls and printed one Mono notice cold, three with three workers, one with zero and one with zero and graphics disabled. A separate empty project waited for asset release, garbage collection and pending finalizers before requesting exit. It still emitted one notice. No temporary allocator diagnostic appeared in these controls.

The final build log contained two Mono notices, the coast EditMode log one and the PlayMode log three across reloads. The native logs contained zero. No JobTempAlloc, TLS allocator or C# compiler diagnostics were observed in those checks. The control reproduces the [earlier native-thread finding](#macos-editor-shutdown). The project changes leave the Editor notices visible and unresolved.

## Hillside Northbridge

December 19, 2026. [Paired neighbourhood checks](../TESTING.md#kessel-coast-and-native-player) ran in one locally signed IL2CPP build on Apple M2 Max, Metal, Unity 6000.3.28f1, three player workers, 1920 × 1080, Survival seed 20261107. Both runs stage the same corner of the Gullhaven front room, then the same street camera relative to the Northbridge interchange. The coast3 run came first and overlapped a road tour in another process. Treat these four-second observations as spot checks. The samples exclude streaming into the district and cannot establish a performance change in isolation.

| View | Frames | Mean ms | P95 ms | P99 ms | Peak ms | Unity allocated MiB |
|---|---:|---:|---:|---:|---:|---:|
| Gullhaven front room, coast2 | 469 | 8.5 | 10.4 | 13.8 | 18.6 | 343 |
| Gullhaven front room, coast3 | 467 | 8.6 | 10.4 | 15.1 | 21.9 | 343 |
| Interchange, coast2 | 479 | 8.4 | 9.4 | 9.6 | 13.1 | 351 |
| Interchange, coast3 | 474 | 8.4 | 9.4 | 13.1 | 14.5 | 358 |

The downtown sample loaded eight detailed buildings in coast3 and three in coast2. P95 was the same for both packages. Downtown P99 rose by 3.5 ms and the Unity allocation sample rose by 7 MiB. A building heading survey included parcels west of X 2380 between Z 5870 and Z 8110. Rounding yaw to the nearest 10° modulo 180° put 1,001 of 1,225 coast2 parcels in the 0° or 90° bin, compared with 174 of 1,755 in coast3. The new frontages use all 18 bins. [Coverage](../world/COVERAGE.md#kessel-coast-coast3) distinguishes these generated placements from physical room routes.

A second comparison reversed the run order and started after the other player, Editor checks and archive export had finished. The same binary, scene, camera, seed and resolution produced the following isolated samples.

| View | Frames | Mean ms | P95 ms | P99 ms | Peak ms | Unity allocated MiB |
|---|---:|---:|---:|---:|---:|---:|
| Gullhaven front room, coast2 | 475 | 8.4 | 9.8 | 12.8 | 17.0 | 343 |
| Gullhaven front room, coast3 | 466 | 8.6 | 10.8 | 13.8 | 16.3 | 343 |
| Interchange, coast2 | 477 | 8.4 | 9.0 | 9.6 | 13.0 | 351 |
| Interchange, coast3 | 478 | 8.4 | 9.4 | 9.7 | 13.8 | 358 |

In this pair the downtown P99 difference was 0.1 ms. The 7 MiB difference remained, and the front room P95 increased by 1.0 ms. These observations are specific to the two four-second views.

The separate continuous Strandhall drive covered 1,814 m with full body condition and finished within 1 m. Of 17,888 frames the median was 8.3 ms, P95 was 9.6 ms and P99 was 13.6 ms. Detailed terrain was present 100 m ahead in all 17,611 samples at or above 20 km/h. During the transport tour the largest upload took 6.95 ms across 63 activations. The Gullhaven to Northbridge booking took 22.1 game minutes and retained the consignment through save and restore. All four modes delivered cargo. The rolling vehicle checks separately observed 9.7 m of bus movement, 26.9 m by rail, 8.5 m by ferry and 69.5 m by helicopter. The seven native runs and two isolated repeats reported no tour errors, temporary job allocator warnings or premature thread finalization messages.

The Editor and CoreCLR initially disagreed on seven street placements. Truncating the weighted sum of the two original segment endpoints in double precision removed the intermediate float rounding. A comparison of exported type and location found a match within 5 mm for all 1,700 street items. The native room check found 98,824 capsule routes through open doors and the fitting check hit 130,539 colliders at use points.

### macOS Editor shutdown

A control with an empty project reproduced three Mono premature thread finalization messages with three job workers, two with one worker and one with zero. A separate instrumented run correlated the thread IDs in the log with a native process sample. Two belonged to Unity job workers, the other to `PreloadManager::Run`. Disabling graphics did not resolve this. macOS batch checks now request zero workers and disable the managed debugger. Interactive settings and the standalone player are unchanged.

| Raw log | Previous batch | New batch |
|---|---:|---:|
| Editor building the IL2CPP player | 5 | 2 |
| Focused EditMode | 4 | 1 |
| PlayMode including reloads | 14 | 3 |

The remaining messages occurred in the Editor. The tooling preserves them in the raw logs. The final build and EditMode run had no C# compiler warnings. This experiment does not establish a way to eliminate the engine messages or guarantee identical counts for an interactive Editor session.

## Northbridge and Vine Avenue

December 19, 2026. The [neighbourhood runs](../TESTING.md#kessel-coast-and-native-player) use the same locally signed macOS IL2CPP application, Apple M2 Max, Metal, Unity 6000.3.28f1, 1920 × 1080, three workers, Survival, seed 20261107 and clear weather. The script starts the visit at 15:30 game time, walks through the front door and stages the camera for each room. At the same Gullhaven parcel the 12.6 × 10.8 m shell contains six rooms in coast1 and nine in coast2. The generated street name changes from 107 Elm Avenue to 45 Vine Avenue. The frame marker uses the new name in both runs.

| Four-second view | Frames | Mean ms | P95 ms | P99 ms | Max ms | Unity allocated MiB |
|---|---:|---:|---:|---:|---:|---:|
| Gullhaven front room, coast1 | 475 | 8.4 | 9.6 | 12.2 | 15.9 | 343 |
| Gullhaven front room, coast2 | 473 | 8.5 | 10.0 | 12.6 | 14.2 | 344 |
| Northbridge central avenue, coast2 | 475 | 8.4 | 9.4 | 10.9 | 13.7 | 351 |

A single fixed-camera pair cannot establish a speedup. The room P99 increased by 0.4 ms while the peak decreased by 1.7 ms. The new avenue has no coast1 equivalent. These samples exclude travel and initial scene loads. Two last-frame draw counters returned zero despite rendered captures. Those counters are excluded.

In this player, the isolated PhysX search found a standing capsule path from outside to 91,505 of 91,505 room targets and swept 7,646 of 7,646 entrances with doors open across 4,632 buildings. The independent furniture pass hit 117,443 of 117,443 solid fittings from their use points. The EditMode command test also exercised 253,189 keyed fixtures, including locked and unlocked doors, stoves, beds and containers. These checks do not establish live NavMesh traversal by an agent through every room, or traversal with locked doors or player-built obstacles. The native tour entered the sample house with the character and reached the downtown stop.

A separate `-afterfall-tour-coast -afterfall-tour-drive` run of the same signed player followed the southern road through Strandhall. Over 17,750 frames the median was 8.4 ms, P95 was 10.6 ms and P99 was 13.7 ms. Detailed terrain was present 100 m ahead in 17,477 of 17,477 samples at or above 20 km/h. The sedan covered 1,814 m, finished within 1 m, retained full body condition and had 44.8 L left. This is a continuous coastal drive, separate from the staged downtown sample. The seven standalone logs ended with zero tour errors and no JobTempAlloc or thread finalization notices.

The build log still records five Mono thread finalization notices on Editor exit. The [empty-project control](#frame-pacing-and-scene-changes) below reproduces these outside the game.

## Frame pacing and scene changes

December 17, 2026. The [reproduction steps](../TESTING.md#frame-pacing-and-editor-shutdown) use Unity 6000.3.28f1, macOS IL2CPP on Apple M2 Max, Metal, High at 1920 × 1080 windowed, three job workers, patience 2 and survival seed 20261107. Both ad hoc signed players start with a separate save directory. The control is a fresh run of d5b9146 on this machine. Earlier measurements below were taken under different host load.

### Original basin

Two circuits enter Foundry Tower, the terminal, a residential block and the market, using identical parcel 3 building keys, ground floors, room counts and navigation checks. P95 and P99 are medians of eight four-second windows. Worst is the single longest frame in those windows. Unity and texture memory are the largest samples in MiB. The floor, terrain and navigation start columns are cumulative maxima in ms and include work outside the windows. Load starts at the world switch.

| Player | VSync / cap | Load s | P95 ms | P99 ms | Worst ms | Unity | Textures | Floor ms | Terrain ms | Nav ms |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| d5b9146 | 1 / 120 | 2.7 | 8.85 | 13.65 | 18.6 | 730 | 609 | 19.57 | 11.28 | 4.98 |
| Intermediate | 1 / 120 | 8.1 | 8.70 | 8.90 | 30.7 | 625 | 609 | 5.05 | 11.61 | 3.95 |
| Final | 1 / 120 | 4.5 | 12.35 | 15.45 | 32.7 | 625 | 609 | 11.39 | 6.91 | 6.17 |
| d5b9146 repeat | 1 / 120 | 3.3 | 12.45 | 17.00 | 31.1 | 703 | 609 | 19.90 | 11.74 | 13.96 |
| Final repeat | 1 / 120 | 4.8 | 9.20 | 12.15 | 20.5 | 629 | 609 | 10.80 | 7.79 | 3.60 |
| d5b9146 | 0 / −1 | 2.8 | 3.65 | 4.85 | 24.7 | 761 | 609 | 10.43 | 12.49 | 7.20 |
| Intermediate | 0 / −1 | 2.7 | 16.60 | 19.80 | 25.6 | 623 | 609 | 10.89 | 15.39 | 4.67 |
| Final | 0 / −1 | 5.0 | 8.10 | 19.05 | 41.6 | 622 | 609 | 13.42 | 9.29 | 5.23 |
| d5b9146 repeat | 0 / −1 | 3.3 | 11.15 | 19.05 | 24.9 | 703 | 609 | 4.97 | 13.88 | 4.13 |
| Final repeat | 0 / −1 | 7.5 | 18.00 | 20.10 | 32.0 | 629 | 609 | 6.15 | 10.59 | 5.89 |

The intermediate build still uploaded a whole height field at once. Its worst normal frame was at Foundry Tower on the first entry. Unity attributed its longest terrain stage to the height import. Stage peaks and frame peaks are independent measures. They can occur at different times.

The first final run reduced the terrain peak by 39% with VSync and 26% uncapped. Peak sampled Unity memory fell by 105 and 139 MiB respectively. The texture counter did not change. Both loads were slower and the worst frames increased in both modes in this comparison. The 32.7 ms frame occurred at the terminal. In the uncapped tower window the longest frame was 41.6 ms and the largest interval from Update to LateUpdate was 39.01 ms. No single terrain step accounts for that interval. The one-minute load averages at launch for control and final were 5.99 and 10.77 in normal mode and 4.80 and 19.21 uncapped. The variation motivated consecutive control and final runs per mode.

In the consecutive VSync pair the repeated final run improved median P99 by 4.85 ms and peak sampled memory by 74 MiB. Load increased by 1.5 seconds. The one-minute load average was 17.29 for the control and 15.95 for the final player at launch. It fell to 10.16 by the end of the latter run. This variation prevents attributing the whole difference to code changes.

In the uncapped repeat, peak sampled Unity memory again fell by 74 MiB and the maximum terrain step fell from 13.88 to 10.59 ms. P99 increased by 1.05 ms, the maximum frame increased by 7.1 ms and initial loading took 4.2 seconds longer. The one-minute load averages at launch were 10.16 and 13.31 respectively. The repeat confirms reduced terrain integration peaks and sampled Unity memory in both modes. It does not establish a general improvement in frame time or startup.

### Kessel Coast

The coast1 world switch took 0.6 seconds in the control and intermediate runs and 0.7 seconds in the final run. The drive follows the same 1,814 m highway in a sedan. The road probe samples the detailed terrain 100 m ahead while travelling at 20 km/h or faster.

| Player | Frames | P50 ms | P95 ms | P99 ms | Resident / probes |
|---|---:|---:|---:|---:|---:|
| d5b9146 | 18,154 | 8.4 | 9.0 | 10.2 | 17,873 / 17,873 |
| Intermediate | 18,167 | 8.3 | 8.8 | 9.6 | 17,898 / 17,898 |
| Final | 18,039 | 8.3 | 9.1 | 11.3 | 17,774 / 17,774 |

All three runs reached within 1 m of the endpoint, retained 100% body condition and had the detailed sector 100 m beyond the stopped sedan. The final run's P99 was 1.1 ms higher than the control. These observations apply to the measured route.

The four transport trips also applied 62 terrain tiles in each of the intermediate and final players. The largest measured stage fell from 12.97 ms to 5.45 ms. These functional checks overlapped with Unity Editor activity and are separate from the timed runs. The final application's [room and furniture checks](../world/COVERAGE.md#kessel-coast-coast1) returned the same results as d5b9146.

### Allocation and fidelity checks

A serial .NET probe used the production layout, a 160² warm-up and a 2,048² overview, then a 1,024² local map. The original basin used origin (40448, 28160), the coast (1024, 3072). GC.GetAllocatedBytesForCurrentThread measured the following deltas around Render. They cover that calling thread only.

| Local raster | d5b9146 bytes | Revised bytes |
|---|---:|---:|
| Basin, first local render including height work | 65,520,368 | 23,653,096 |
| Coast, first local render including height work | 19,990,288 | 19,990,288 |
| Either, cached heights and reusable output on the revised path | 4,194,408 | 80 |

SHA-256 matched for both local maps and 12 full height arrays across the two assemblies. The visual biome approximation on the original basin had mean absolute error 0.0000020 and maximum 0.0066686 over 411,588 normalized channel comparisons in six sectors. Discrete coastal ground cover is unchanged.

### Process shutdown

The Editor and the standalone application have different runtimes. A separate empty project with no scripts and an empty package manifest emitted three `may have been prematurely finalized` messages with three workers at exit on 6000.3.28f1. Two launches of the same control on 6000.3.31f1 emitted three and four. All three exited with code 0. The string is present in the Editor’s libmonobdwgc-2.0.dylib. The public [Unity Mono source](https://github.com/Unity-Technologies/mono/blob/unity-main/mono/utils/hazard-pointer.c#L175-L185) emits this warning on a missing thread ID. The reproduction isolates a path independent of game code. It cannot identify the origin of every individual thread. The project remains on the pinned release. No log filtering or engine modifications were applied.

The final native build step recorded five thread warnings in the Editor. Focused EditMode recorded four and PlayMode recorded fourteen, including domain reload. There were no JobTempAlloc warnings in these Editor processes. All 18 reviewed standalone processes (ten district loops, three coastal drives, four coastal checks and one standard tour) reached shutdown with zero recorded tour errors, JobTempAlloc messages or early thread finalization warnings. This includes ten runs with the final player. The standard tour used 1600 × 900 and default worker settings. It exercises saves and scene changes, and is excluded from the paired frame results.

## Coastal traffic and interior access

December 17, 2026. The [scripted runs](../TESTING.md#kessel-coast-and-native-player) use Unity 6000.3.28f1, macOS IL2CPP, Metal on Apple M2 Max, High at 1920 × 1080 windowed, three job workers and patience 2. All start from survival seed 20261107. The legacy route uses the original basin, parcel 3, cottages1/links1. Coast uses the 10,240 m coast1 survey. Each player process gets a separate save folder. The new runs use the same ad hoc signed application for both maps.

### Frame delays on the original basin

The control is the [earlier native timing probe](#development-and-normal-timing-controls) at 70fdfc8. The tower, terminal, residential block and market are visited in that order twice. P95 and P99 are medians of eight four-second windows at mapped ground floors. Worst is the longest frame in those windows. Unity and textures are the highest sampled counters, in MiB. Terrain and navigation columns are cumulative maximum main-thread stage and initiation times. These counters have different scopes. Load times start at the world switch.

| Player | VSync / cap | Load s | P95 ms | P99 ms | Worst ms | Unity | Textures | Terrain ms | Nav ms | JobTempAlloc |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 70fdfc8 | 1 / 120 | 2.8 | 9.45 | 15.65 | 257.6 | 736 | 641 | 11.82 | 5.96 | 0 |
| Traffic | 1 / 120 | 4.7 | 15.60 | 16.70 | 49.2 | 674 | 609 | 15.96 | 9.60 | 0 |
| Traffic repeat | 1 / 120 | 4.6 | 12.55 | 16.75 | 50.6 | 714 | 609 | 17.35 | 5.58 | 0 |
| 70fdfc8 | 0 / −1 | 3.1 | 3.65 | 6.75 | 165.6 | 733 | 641 | 14.34 | 8.81 | 0 |
| Traffic | 0 / −1 | 4.6 | 7.35 | 11.05 | 30.6 | 654 | 577 | 15.63 | 7.26 | 0 |
| Traffic repeat | 0 / −1 | 3.4 | 9.75 | 19.55 | 38.6 | 629 | 545 | 23.85 | 6.24 | 0 |

The first two new runs passed all 16 entries. At normal pacing the return to Carver Avenue peaked at 32.2 ms. Uncapped, the return to Foundry Tower peaked at 15.1 ms. The floor loader also measured one indivisible 62.87 ms slice outside the uncapped frame windows. The corresponding maximum with normal pacing was 20.80 ms. The largest in-window stalls decreased. The load times and median upper percentiles grew. Host contention varies. In particular, the one-minute system load was 110 during the following drive versus about 17.5 at launch of the earlier controls. There is no general frame-rate or load-time guarantee.

Normal pacing activated 65 tiles and ended with 181 descriptors, estimated at 27,189,808 bytes after 117 evictions. Uncapped activated 66 tiles and ended at 228 descriptors, 29,193,808 estimated bytes and 61 evictions. Protected sectors can exceed the 224 target. The managed collection counter changed by as much as 106 in an early sample, then by two per sample in the second normal lap. These runs cannot establish long-term memory stability.

Repeating the same pair in reverse order after the functional checks gave another 16 successful entries. One-minute host loads at launch were 80.34 and 71.52. Under normal pacing the second tower visit peaked at 17.1 ms and the residential return at 50.6 ms. Uncapped, the corresponding peaks were 38.6 and 22.1 ms. Cumulative floor peaks were 36.09 and 10.72 ms. Neither repeat produced a tour error, temporary allocation warning or premature thread message. Individual terrain uploads can still exceed a 16.7 ms budget.

### Allocation and contention checks

An interim run with terrain changes alone still reached 114.4 ms on the second tower visit and logged a temporary allocation at age 12. After the map cache change an uncapped process still reported ages six and seven. A separate native stack sample during the return found the main thread waiting in PhysX while all three job workers were computing navigation tiles. The windowed surface now limits simultaneous bake workers to one on this configuration. The allocation diagnostic did not identify which subsystem originally owned the temporary memory. The timed runs exclude the profiler.

The warm map allocation probe in .NET iterated 1,048,576 points starting at (40000, 28000) on the legacy seed, summing MapHeight, MapBiome.City and MapDensity. The first full pass after warm-up measured 142,606,336 current-thread bytes before and zero after moving captured parallel delegates into grid initialization. Both runs gave the same accumulated sums on two passes. This measures a particular loop. Other threads, first-use grids, rendered terrain and native memory are outside its scope. PlayMode exercises cancellation and reuse of the sparse paint pages. See [streaming](../world/STREAMING.md#coastal-terrain-and-scene-lifetime).

### Highway controls

| Route | Player | Load s | Distance m | Ground 100 m ahead | Frames | P50 ms | P95 ms | P99 ms |
|---|---|---:|---:|---|---:|---:|---:|---:|
| Strandhall | 60f3713 | 1.0 | 1,814 | 17,137 / 17,137 | 17,367 | 8.4 | 10.8 | 15.9 |
| Strandhall | Traffic | 1.2 | 1,814 | 15,893 / 15,893 | 16,106 | 8.6 | 12.7 | 19.4 |
| Millbrook | 60f3713 | 4.2 | 1,427 | 8,640 / 8,640 | 8,848 | 8.4 | 10.9 | 18.0 |
| Millbrook | Traffic | 5.7 | 1,427 | 8,603 / 8,603 | 8,804 | 8.4 | 12.9 | 18.1 |

Both new drives used normal pacing and finished with 100% body condition. The final stopped probe passed on both roads. The coast run ended within one metre of the target, the old basin within 11 m. All 24,496 moving probes at 20 km/h and above found detailed terrain. The frame percentiles on the drives did not improve.

### Compact coast validation

Testing the first fully furnished builds with the standing capsule found routes to 45,817 of 49,137 rooms. Correcting the ramp collider raised this to 49,109. Moving 14 tables cleared the remaining bedroom and bathroom pairs in five apartment blocks. The packaged player passed 5,997 of 5,997 entrance sweeps and reached every room, including 26,651 above ground. The exported rows have distinct (plan, room index) pairs and positive step counts. The key comparison used the same seed and the prior managed assembly. All 3,407 plan IDs, fixture key sequences, interactive counts and decor kind sequences matched. [Access criteria and limits](../world/INTERIOR_GENERATION.md#kessel-coast-verification) include open doors, standing clearance, support and no other buildings or live actors.

The native fleet tour compared scene bodies and simulated positions over 1.6 s of ordinary frames after staging each departure. The bus moved 10.3 m, train 27.0 m, ferry 8.8 m and helicopter 68.8 m. These are four short moving samples. The simulation tests cover the full network and saved clock. The separate passenger and freight test uses the accelerated desk service.

The collider tour hit all 76,918 interactive pieces from prepared use points. In separate passenger tests the player reached Redrock by bus, Kesselmouth by ferry, Greater Millbrook by train and Gullhaven by air and recovered a bandage on every leg. A save round trip restored a bus shipment before delivery. The tours invoke game actions and scripted controls. Timings from the concurrent room, fleet, furnishing and travel validation processes are excluded from the frame and driving comparisons.

### Shutdown and package

The eight native processes in the first pass exited without tour failures, JobTempAlloc diagnostics or premature thread finalization messages. Unity EditMode logged four premature thread messages with three workers and PlayMode logged fourteen with the default worker count. Neither logged JobTempAlloc. The [empty editor control](#shutdown-and-memory) also reproduces thread finalization without the game. No filtering or change to the installed editor was made. The test version of the editor used a temporary local copy with the matching IL2CPP module.

The macOS Transit ZIP extracted without file differences. Its ad hoc code signature passed deep strict verification. It has no Apple notarization. SHA-256 `2026295434bc0859519ce7462727e5eb9a71b5bb602e35bbaa09bf00a7fca8d1`.

## Kessel Coast, December 17

[Reproduction](../TESTING.md#kessel-coast-and-native-player) runs survival seed 20261107 in Unity 6000.3.28f1, Apple M2 Max, Metal, High, 1920 × 1080 windowed, three job workers and tour patience 2. The shipping runs use the same signed universal macOS IL2CPP application built from 60f3713. The drives, fitting and passenger tests inherit GameBootstrap timing (VSync 1, target 120). Only AtlasTour explicitly disables VSync and the frame cap, both here and at 5df336b. This corrects the broader attribution of uncapped timing to driving in the older entry below. The ZIP extracted with no file differences and passed strict signature verification. It is signed ad hoc and has no Apple notarization. SHA-256 `e2b36019393767543e79a6d7697ab487a6503c9f92ea0ee742780b9bf2f8cb76`.

### Coastal routes and fittings

| Stage | Coast playable | Observations |
|---|---:|---|
| Passengers and freight | 1.6 s | Navigation ready. All four scripted trips delivered the passenger and one bandage. The bus leg round-tripped a consignment in memory through the save mapper. Peak terrain stage 19.09 ms over 99 activations. |
| Furniture hit test | 0.9 s | 76,918 of 76,918 direct collider rays hit the intended targets across 3,407 separate plan instances. |
| Strandhall coastal road | 1.0 s | 1,814 m displacement to within one metre of the goal, body 100%, 44.8 L left. Detailed terrain 100 m ahead at all 17,137 moving samples and after braking. |

On the coastal drive 17,367 frame intervals gave P50/P95/P99 of 8.4/10.8/15.9 ms. The driver requested 44 km/h and followed the wide-road route. The setup placed the car at the start. Loading times cover switching worlds after the initial tutorial scene. Background tests ran on the same host during part of the coastal suite. Terrain uploads can still exceed a 16.7 ms frame budget.

The dispatch screen opened at Gullhaven, Saltcombe, Gullhaven rail and Greater Millbrook air. Clock advances through the scripted arrival check were 32.1, 52.9, 28.8 and 31.0 game minutes. The elapsed times include the arrival sample delay. Boarding advances the simulation in bounded slices, then places the character at safe ground by the destination. This test never follows a moving bus, ship, train or aircraft.

### Shutdown and memory

The native travel, furnishing and driving runs exited with no tour errors, JobTempAlloc diagnostics or premature thread finalization messages. In the same editor the coastal EditMode test process logged four thread messages and PlayMode logged six. A separate project with an empty Assets directory, no package dependencies and three job workers logged three on exit. Enabling only Input System 1.19.0 and setting activeInputHandler to 1 in that control logged four. These are raw log counts. The editor condition remains reproducible independently of the game. No log filter was applied.

The High preset specifies a 512 MiB streaming mipmap budget. This does not constrain all runtime textures. The descriptor trim targets 224 entries or 48 MiB estimated, subject to protected sectors. Camera and player load and unload radii are 700 and 1,100 m. A 512² coastal weight set stores 3 MiB in three RGBA buffers, excluding heights and Unity objects. The original 1,024² sets use 12 MiB. A regression test releases a sampled height field while the sampling thread lives. This does not measure total process memory or establish leak-free extended play.

### Original basin on the same routes

The control uses the published [5df336b recovery run](#rendered-drive-after-host-load-fell). The new measurements use game commit 60f3713 with the same old content ID. The Mac, graphics preset, seed, scripted driver, tour stages and resolution match. Host loads and script backends differ. The one-minute system load was 13.71 at the reference drive start, 32.64 for the new drive and 38.98 for the new district loop. These are observations and cannot isolate a code-only speedup.

| Highway drive | Load s | Distance m | Forward checks | Frames | P50 ms | P95 ms | P99 ms |
|---|---:|---:|---:|---:|---:|---:|---:|
| 5df336b | 10.1 | 1,426 | 8,822 / 8,822 | 9,065 | 8.4 | 9.7 | 13.1 |
| 60f3713 | 4.2 | 1,427 | 8,640 / 8,640 | 8,848 | 8.4 | 10.9 | 18.0 |

Both cars stopped within 11 m with 100% body condition. The final 100 m probes passed. The native drive had no JobTempAlloc or shutdown messages. Its upper frame-time percentiles were slower even though the initial load was shorter.

Each stress process reached Foundry Tower, Tanner Air Terminal, Carver Avenue and Tanner Arcade twice. All eight ground-floor entries mapped onto the NavMesh in both native runs. The timing columns give the median of eight four-second P95 and P99 values and the single worst frame. The two memory columns are the largest sampled Unity allocated and texture-current counters in MiB. They overlap and cannot be added. Driver and managed byte counters were unavailable.

| District loop | Load s | P95 ms | P99 ms | Worst ms | Unity | Textures | Peak terrain stage ms | Nav start ms | JobTempAlloc |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 5df336b | 9.2 | 5.50 | 9.75 | 28.1 | 509 | 426 | 28.70 | 8.52 | 0 |
| 60f3713 | 3.5 | 4.95 | 9.85 | 110.8 | 699 | 609 | 14.47 | 10.60 | 1 |
| 60f3713 with allocation diagnostics | 2.7 | 3.75 | 7.40 | 113.8 | 704 | 609 | 16.98 | 5.19 | 1 |

The new runs activated 80 and 79 terrain tiles across both laps versus 24 on the prior build. The descriptor cache ended at 187 entries and 27,694,864 estimated bytes after 123 evictions, then 176 and 24,715,728 after 132 in the second process. The texture counter reached 609 MiB and stayed at or below that level on the second lap. The two visits per location do not establish a long-run plateau.

The largest hitch occurred on returning to Foundry Tower in both new runs. The first run freed a temporary allocation at age five during the second residential visit. The second freed one at age six on returning to the tower. Unity enforces a four-frame lifetime. The native release emitted no allocation stack with `-diag-job-temp-memory-leak-validation`. The logs do not establish that the allocation and the hitch share a cause. The tour error counter did not catch this warning. Neither native process emitted thread finalization messages.

### Development and normal timing controls

A separate development player (Mono, same route with allocation diagnostics) took 12.8 s to load, reached all eight interiors, activated 29 tiles, and did not reproduce the temporary allocation warning. The median P95 was 4.65 ms and the highest interval was 34.0 ms. It logged four Mono finalization messages. Its graphics counters and runtime differ from the IL2CPP release. The native build and backend switch were performed in a temporary local copy of Unity with the matching macOS IL2CPP module. The installed editor was left intact.

An additional native player records the active tile count, outstanding paints, the managed collection counter and the maximum floor slice. It can retain the launch frame pacing. Gameplay code and content are unchanged. Both measurements below use that identical executable, the same four buildings twice and the same seeds and settings. Only the request to disable frame pacing differs. The player ZIP above contains the original measured 60f3713 build. Rebuild for the [extra timing selectors](../TESTING.md#diagnosing-the-district-loop).

| Native timing probe | Load s | P95 ms | P99 ms | Worst ms | Unity MiB | Textures MiB | Peak terrain stage ms | Nav start ms | JobTempAlloc |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| VSync 1, target 120 | 2.8 | 9.45 | 15.65 | 257.6 | 736 | 641 | 11.82 | 5.96 | 0 |
| VSync 0, target −1 | 3.1 | 3.65 | 6.75 | 165.6 | 733 | 641 | 14.34 | 8.81 | 0 |

All eight entries succeeded in each run. Normal pacing had 9 to 11 terrain tiles resident at the end of each sample, no active paints at those points and 80 activations in total. The last stop retained 192 chunk descriptors, 28,457,776 estimated bytes, after 119 evictions. The return to the tower had a 55.9 ms peak with normal pacing and a 109.8 ms peak uncapped. The normal run's longest interval was at the second Carver Avenue visit. Its cumulative maximum floor slice was 21.78 ms, terrain stage 11.82 ms and navigation start 5.96 ms. None alone explains the 257.6 ms interval. The independent system load averages at launch were 17.50 and 17.56. These runs confirm loading and access on the tested routes. They do not establish consistent smoothness or resolution of the intermittent allocator warning.

## District links and freight, December 17

Game 78b8fd0 and road follow-up 5df336b, macOS, Unity 6000.3.28f1, Apple M2 Max with Metal. Each [run](../TESTING.md#district-links-and-freight) starts a new Kessel Basin survival game at seed 20261107. Both extracted players used 1920 × 1080, High, three job workers, no frame cap and no VSync. The old executable is the earlier cottages1 package. The new executable uses the same world and plan revisions with the links1 suffix.

### Repeated visits

Each process visits Foundry Tower (1,368 rooms), Tanner Air Terminal, Carver Avenue in the densest residential sector and Tanner Arcade, then repeats the route. The player relocates to the street and walks through each entrance. Each stop measures four seconds of wall time inside the building, with streaming active. A long frame can carry the sample past four seconds. Load is the separately reported Basin startup time. Travel, screenshot generation and the walk through each entrance are outside the four-second windows.

The P95, P99 and typical maximum columns are medians of eight separate window statistics, in milliseconds. Peak is the worst measured frame over all eight windows. Unity and texture columns are maxima of eight end-of-window samples in MiB. The counters overlap and exclude parts of process memory. The log comparison uses `tools/geography/cartography/timing.py`.

| Run | Load s | P95 | P99 | Typical maximum | Peak | Unity | Textures | JobTempAlloc |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| cottages1 baseline | 9.8 | 11.55 | 13.60 | 111.10 | 118.7 | 540 | 497 | 1 |
| links1 first | 9.9 | 10.65 | 21.40 | 25.35 | 56.6 | 506 | 434 | 0 |
| links1 repeat | 25.6 | 169.50 | 423.65 | 423.65 | 7,369.0 | 486 | 339 | 0 |
| links1 road follow-up | 9.2 | 5.50 | 9.75 | 19.60 | 28.1 | 509 | 426 | 0 |

The first links1 run reduced the peak in the return to Carver Avenue from 113.7 to 29.0 ms. Median P99 worsened. The second run showed that long pauses remain possible. Its first visit to the tower included an 872 ms frame. The second Carver Avenue sample collected only three frames and the 7,369 ms pause dominated that window. System load varied widely. During the repeat the one-minute host load rose from 13.9 to over 80. A six-second process sample between the tower and terminal found the main thread waiting on a semaphore in 150 of 327 stacks. It missed the worst frame and cannot establish its cause.

I ran the old executable again as a control. It took 56.4 seconds to start the basin and registered a 10,237 ms tower frame in a window of 23 frames. Transfers to the terminal and the residential stop timed out during painting. I stopped this attempt after the two failures under severe system load. It is excluded from the complete-run table. A later system sleep also interrupted work. The runs cannot isolate the effects of the code from changes in host conditions.

At the end of the first links1 attempt the streamer had activated 21 tiles and observed a peak stage of 44.42 ms. Starting navigation took up to 7.66 ms. There were 221 descriptors, 28,030,672 estimated bytes and 58 evictions against the [soft limits](../world/STREAMING.md#descriptor-lifetime) of 224 and 48 MiB. The repeat reached 12 activations, 82.89 ms, 47.46 ms, 135 descriptors, 16,446,432 bytes and no evictions. The lower texture count corresponds to fewer activated tiles. A separate system sample showed 1.7 GB of process footprint during the repeat. The Unity counters do not bound process memory. No long-session plateau has been established.

The baseline engine reported a temporary allocation released at age seven. The initial links1 package produced no JobTempAlloc messages in either timed process, the landings, freight, service visits or highway run. The service tour enabled Unity's temporary-allocation diagnostic. Both releases still logged possible premature thread finalization at shutdown. The timed processes each logged four such messages. The diagnostic cannot prove the absence of a leak.

### Continuous driving

The earlier cottages1 archive covered 1,426 m with P50/P95/P99 of 10.5/40.5/49.4 ms. The first links1 package drove 1,420 m, stopped 4 m from the endpoint, retained 100% body condition and reported 59.2/236.0/566.7 ms over 1,179 frames. The 100 m road residency test **failed**. A street-end capture showed missing near terrain. Row-order scanning could fill both ordinary paint slots behind the car. The follow-up changes the request and upload priorities, cancels abandoned row work and samples detailed ground 100 m in front of the car while moving at 20 km/h or faster. The arrival check still uses the lane direction at the endpoint.

### Road priority follow-up

The 5df336b player passed all 19 PlayMode checks, including reversing, diagonal crossings and cancellation partway through a paint. The interactive process could not capture its first frame while the macOS session was locked. I stopped that attempt and tested the extracted app with `-batchmode`. Unity reported Metal at 640 × 480 despite the 1920 × 1080 arguments. The player logged a capture request even on failure. These checks have no screenshots and their timings are excluded from the table.

The sedan covered 1,426 m, stopped within 11 m of the endpoint and retained 100% body condition. The forward probe found resident terrain at 100 m in 4,030 of 4,030 samples at or above 20 km/h. The independent arrival probe also passed. Ground clearance read –0.05 m, as in the old package. The log contained eight screenshot errors, no failed gameplay checks and no JobTempAlloc messages. These samples cover gameplay only. See the [rendered retry](#rendered-retry-of-the-road-build).

The separate batch stress run reached seven of eight ground-floor targets on the navigation mesh. The second airport transfer timed out with sector 61,39 generated, three active paints and its terrain paint still running. The remaining residential and market visits succeeded. The host slept during the tour. The exact effect on the timeout is unknown. The log had one gameplay failure and 13 failed screenshots. It recorded no JobTempAlloc warnings. Both batch tours left the user's saves untouched. This is an incomplete stress run and the comparison tool rejects it.

### Rendered retry of the road build

After the desktop unlocked, the 5df336b player wrote 1920 × 1080 screenshots on Metal. The first attempt loaded Kessel Basin in 33.3 s, then timed out transferring to the highway. The sector at 4,1 was generated but painting was in progress. The sedan failed to appear. The drive never started. The player reported zero Unity errors despite the failed gameplay assertion. The batch result cannot establish that the highway approach is ready in rendered play.

A second rendered attempt loaded the basin in 352.6 s. Unity reported 3,262 ms while unloading assets during the scene switch, of which 2,643 ms were spent marking objects. A host sample showed 226 runnable processes and 0% idle CPU. Both transfers to Foundry Tower and Tanner Air Terminal hit the 120 s allowance with sectors present and terrain still painting. The log recorded two active paints at the first timeout and one at the next. I stopped this failed run under continued saturation. There are no valid interior samples from it. Without an uninterrupted rendered run under comparable load, the queue changes cannot establish a frame-time improvement for the final executable. Neither failed rendered attempt logged JobTempAlloc.

### Rendered drive after host load fell

The same 5df336b executable ran from the verified ZIP after a host restart. A change in host conditions prevents attributing the full difference to code. The one-minute system load was 13.71 at launch. The game loaded the basin in 10.1 s and the car reached the same end of the highway. It covered 1,426 m, stopped within 11 m of the endpoint and retained 100% body condition. The running probe detected detailed terrain 100 m ahead in all 8,822 samples at 20 km/h or faster. The arrival probe passed. In the 1920 × 1080 arrival image the detailed road continued ahead where the earlier image showed a break.

Across 9,065 driving frames P50/P95/P99 were 8.4/9.7/13.1 ms. For the old cottages1 package the same route produced 10.5/40.5/49.4 ms. The new run reported zero errors, zero failed checks and no JobTempAlloc warning. Four possible premature thread finalization messages remained at shutdown. The earlier high-load failures remain relevant to reliability.

The separate 1080p stress run started with a one-minute load of 9.36. It completed both loops and entered the expected ground floor on the navigation mesh at all eight stops. The highest frame time was 28.1 ms on the first visit to the terminal. The two Carver Avenue peaks were 26.6 and 16.7 ms. The peak terrain stage was 28.70 ms and navigation initiation peaked at 8.52 ms over the entire tour. By the last stop there were 24 tile activations, 220 live sectors, 27,816,496 estimated descriptor bytes and 62 evictions. Neither process reported a delayed temporary allocation. Both printed four thread warnings at shutdown and left the player's save directory untouched.

The local `Builds/Cartografia/Autopista-ASTRA3.html` comparison embeds both highway arrival captures and the complete frame tables. An offline browser check decoded both images at 1920 × 1080, checked 12 result rows and verified that the page fits a 390 px wide viewport. This separate report was created after the map archive.

### Walking, furniture and persistence

The [plan survey](../world/COVERAGE.md#district-links-and-freight-december-17) preserved every footprint row. The first links player walked fourteen Minster Gate paths, one Beacon Terrace path, both apron lanes and the west cargo approach. All 18 navigation paths were complete and final distances were 0.04–0.38 m. The packaged build repeated the three airport legs after the marking change and stopped within 0.36 m of each target. It reached both Aldwater landings from the street in two legs each, stopping within 0.39 m of each target and opening both crates. The street and deck captures show pale simplified buildings at long range. Each route starts with a relocation. No full drive across a pedestrian connection was attempted.

The earlier links player visited the old Millbrook house. The character used the toilet, washed at the shower with a bottle, recovered the empty bottle and stored a bandage at the basin. Its identity, the bandage and open door survived the mapper round trip. The packaged service tour entered twelve expected ground-floor rooms at eleven addresses including a return to the market. It opened fitted stores at the hospital and school. The hospital trolley kept its ID and bandage after serialisation and restoration. At the airport the player moved an empty baggage crate and checked collider alignment. Movement is scripted. The tour calls interactions and inventory commands directly and tests nearby visible storage only. This does not constitute a manual playthrough or exhaustive reachability of furnishings.

### Local packages

All three archives passed integrity checks. The macOS copy of the Effekseer plug-in and the app use ad hoc signatures for local testing. The extracted app passed strict recursive signature verification. This build has no Apple notarization. The offline map includes 445 floor-plan links and 30 locations for lockers and freight. Chrome with networking disabled opened all 44 new links, reported no entries in the eight issue filters and decoded all 48 gallery views at 1920 × 1080. The gallery combines visits from several builds of this increment. The static 16K layer resolves the region at 4 m per pixel. Use the interactive overlay for individual footprints and decks.

| Archive | SHA-256 |
|---|---|
| `Builds/macOS/Links1/AFTERFALL-Kessel-Links1-macOS.zip` | `d073c52ff455573adeb68da2aa97037f1713bd5f23a3d731305075a557be2870` |
| `Builds/macOS/Links1-road/AFTERFALL-Kessel-Links1-road-macOS.zip` | `ddbd5a86bb2f2574ff64dacf851bfb8b29c020cbee0d9e85f36f283c6391c392` |
| `Builds/Cartografia/Kessel-Basin-Links1.zip` | `5555256c0120ccf140b271339c763b0a72d49a8ecf8ee0031fe6ccb1657cada1` |

## Cottage release, December 17

The [player commands](../TESTING.md#december-17-cottage-access-and-streaming-checks) use 20261107, a new survival game, High graphics, 1920 × 1080, Metal on Apple M2 Max, three Unity job workers, no VSync and no frame cap. Use a fresh process for each route. Last-frame draw and triangle counts describe a single frame. P95 is wall-clock frame time over four seconds inside each building, with streaming active. The tour relocates to the street and uses scripted movement through the entrance before measuring. Arrival time, a continuous drive and a long-term memory plateau need separate measurements.

[Street comparisons](../media/reconstruction/dec17-streets.jpg) show the same stops and angles at Foundry Tower and Carver Avenue. The older build is on the left. Each pair comes from the first tour loop. The tour requests the same position and view angles relative to the street door. In-game clock, weather shadows, player animation and streaming progress can differ at capture.

The close view drops the repeating painted windows when actual glazing arrives. A distant cottage uses a cached single-renderer exterior. Distant seeded storage can lose its renderer while its physics and inventory remain active. City rebuilds retain box colliders and update exclusions. The main thread activates at most one new plan at a time. The mesh queue allows three jobs including completed results awaiting upload. Flat box faces now use 24 vertices instead of 36 and chamfered boxes use 96 instead of 132. Both preserve their triangle counts. PlayMode checked outward normals, winding, the roof silhouette and colliders at forced low detail.

### Map and movement checks

The [independent screen](../world/COVERAGE.md#independent-plan-view-screen) completed at both tolerances. All 1,057,875 building records stayed in place. The 154 extra pedestrian segments add 4,650.08 m. The zipped offline map passed its integrity test and the viewer returned zero entries in all six filters. The [furniture survey](../world/INTERIOR_GENERATION.md) checked 59,034 standalone or regional buildings, including the 20,528 cottage kits. Neither survey measures capsule movement.

The cottage tour moved from outside the house to six successive points with 0.06–0.15 m of horizontal error. The original latch approach was close enough to the bedroom partition to keep the controller trying until its deadline. At the revised approach (−0.50, 0.19) the error was 0.12 m. The character entered the bathroom, received the sink prompt, deposited a bandage and recovered it in the loaded state. A script controls walking and sends the session commands directly. The sink test supplies one bandage. No manual menu sequence is inferred.

One combat-enabled access pass reached both doors. A subsequent pass showed infected by the Millbrook door and a dead survivor at the riverbank, 59.69 m short of the next target. A complete navigation path still existed. This logged a failed tour assertion despite a zero process exit status. The dedicated walking and cottage tours now remove infected in their temporary worlds. They leave the timed tour and production combat rules alone.

The [final access tour](../media/reconstruction/dec17-access.jpg) found four complete paths. The character reached the intermediate and final targets within 0.29 and 0.27 m at Millbrook, then 0.37 and 0.05 m at the riverbank. The latter used `cb|city_semi|28952_42683|14.4|7.8|10.8|4|3`. All 319 semi blocks in the dense sector agreed across view levels on their style. Both isolated visits reported zero errors, no failed assertions and unchanged player save files.

### Iterations and limits

The first baseline recorded 14.9 and 13.4 ms P95 at the tower and 17.5 and 17.6 ms at the residential block. The first renderer trial reduced residential stop 3 from 8,130 to 2,637 draw calls and P95 to 13.1 ms. It also produced a 461.4 ms P95 on the return to the tower. Stop 7 reported zero draw calls and triangles in its final frame, an unusable counter sample. After limiting city mesh jobs, another run showed 345.1 ms P95 on first arrival at the tower, 208.7 and 221.8 ms in the residential sector and a 1,015.2 ms worst frame at the arcade. A three-second process sample taken during this diagnostic run found 36 thread-pool workers and main-thread waits, including a managed allocator lock. Sampling can alter timing. This observation alone cannot identify the cause. The subsequent build splits each terrain paint into two disjoint row ranges, retaining the original inputs to each texel. Compare the paired runs below independently of these exploratory runs.

### Consecutive old and new players

The December 16 archive (764a09c, checksum verified before extraction) and the first December 17 player with a two-stripe paint (3eb569a) ran consecutively. One-minute host load averaged 11.07 at the start of the former and 48.26 at the start of the latter. Both reached all eight floor-zero destinations on the navigation mesh. These short samples have different numbers of active descriptors and are sensitive to other activity. Each em dash denotes zero counters in a rendered scene and is excluded from draw comparisons. MiB measures Unity allocations, sampled at the end of a stop. It excludes some native and driver memory.

| Stop | Old P95 ms | Two stripes P95 ms | Old max ms | Two stripes max ms | Old calls | Two stripes calls | Old M triangles | Two stripes M triangles | Two stripes MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 · Foundry Tower | 92.9 | 308.4 | 696.0 | 760.4 | 5,021 | 1,853 | 2.45 | 1.92 | 393 |
| 2 · Airfield | 39.3 | 90.8 | 259.8 | 240.0 | 845 | 1,483 | 1.44 | 1.48 | 414 |
| 3 · Residential | 187.4 | 193.9 | 539.0 | 511.6 | 8,138 | 2,254 | 3.69 | 2.30 | 431 |
| 4 · Arcade | 274.4 | 186.3 | 417.5 | 221.6 | 4,552 | 1,795 | 2.67 | 2.23 | 468 |
| 5 · Foundry Tower | 308.8 | 1042.6 | 358.6 | 1042.6 | 4,728 | 1,885 | 2.45 | 2.09 | 478 |
| 6 · Airfield | 287.8 | 182.7 | 401.1 | 253.2 | — | — | — | — | 488 |
| 7 · Residential | 365.5 | 297.6 | 1037.1 | 1001.1 | — | 2,160 | — | 2.38 | 493 |
| 8 · Arcade | 136.7 | 184.3 | 212.0 | 625.2 | 7,029 | 1,853 | 3.59 | 2.16 | 491 |

Calls fell 72.3% and triangles fell 37.7% at residential stop 3. Calls rose at the terminal. The largest allocation sample fell from 615 to 493 MiB. The median of the eight per-stop P95 values fell from 230.9 to 190.1 ms, while their mean rose from 211.6 to 310.8 ms. Only nine frames were measured at stop 5. The old player evicted 59 descriptors over this route and the two-stripe build evicted 270. Different streaming progress makes these figures unsuitable as a stable speedup claim.

### Near terrain first, build 3d927e9

The delivered player uses one worker per background tile and reserves splitting the rows for immediate load and destination paint. A completed paint outside the camera, player and held destination windows can leave without uploading terrain or scheduling navigation. Nearby detail goes first. Extra skyline requests select the nearest missing sectors, at most two every 12 frames or one every 30 frames while busy. The distance limits stay the same. The trade-off is later filling of distant scenery. At stop 8 this route had 147 live sectors, 18,672,928 estimated descriptor bytes and zero evictions. All eight visits resolved the expected building on floor zero and sampled the navigation mesh.

| Stop | P50 ms | P95 ms | Max ms | Frames | Last calls | M triangles | Unity MiB |
|---|---:|---:|---:|---:|---:|---:|---:|
| 1 · Foundry Tower | 149.1 | 1834.5 | 1834.5 | 13 | 1,776 | 2.53 | 378 |
| 2 · Airfield | 45.5 | 217.3 | 539.3 | 48 | 1,496 | 1.49 | 406 |
| 3 · Residential | 10.3 | 72.8 | 121.3 | 200 | 2,649 | 2.53 | 428 |
| 4 · Arcade | 6.1 | 17.2 | 68.0 | 497 | 1,915 | 2.28 | 497 |
| 5 · Foundry Tower | 5.9 | 42.0 | 274.9 | 283 | 4,138 | 4.20 | 500 |
| 6 · Airfield | 114.1 | 506.3 | 587.1 | 21 | 1,592 | 1.56 | 477 |
| 7 · Residential | 92.8 | 2772.3 | 2772.3 | 12 | 1,926 | 1.79 | 491 |
| 8 · Arcade | 7.5 | 89.5 | 260.2 | 190 | 2,028 | 2.33 | 502 |

The first residential sample went from 8,138 to 2,649 calls (−67.4%) and 3.69 to 2.53 million triangles. The largest Unity allocation sample across the tour was 502 MiB versus 615 MiB in the old build. The residential return took 2,772.3 ms for one frame, worse than the old 1,037.1 ms maximum. With only 12 frames at this stop, P95 is the maximum. The median of eight P95 values is 153.4 ms and the mean is 694.0 ms. The first tower also stalled. Video encoding and headless browser processes were active during the run. Processor sampling cannot establish their contribution. This shows a rendering reduction for particular cameras and unresolved latency under load. There is no sustained frame-rate claim.

### Same executable, second process

The repeat began after the one-minute host load fell to roughly 16. All eight checks again landed on the expected ground floor on the NavMesh, with zero failed assertions. Each dedicated tour also verified the save-folder snapshot. No code or settings changed between the two runs.

| Stop | P50 ms | P95 ms | Max ms | Frames | Last calls | M triangles | Unity MiB |
|---|---:|---:|---:|---:|---:|---:|---:|
| 1 · Foundry Tower | 15.2 | 314.1 | 1194.3 | 52 | 1,894 | 1.93 | 398 |
| 2 · Airfield | 8.7 | 53.4 | 283.4 | 232 | 1,491 | 1.49 | 409 |
| 3 · Residential | 5.2 | 17.0 | 53.6 | 576 | 2,653 | 2.57 | 429 |
| 4 · Arcade | 3.8 | 44.1 | 113.5 | 387 | 1,892 | 2.25 | 497 |
| 5 · Foundry Tower | 4.0 | 101.2 | 485.3 | 222 | 2,074 | 2.07 | 497 |
| 6 · Airfield | 4.7 | 43.5 | 75.8 | 344 | 1,577 | 1.58 | 482 |
| 7 · Residential | 5.2 | 38.7 | 135.4 | 439 | 2,679 | 2.69 | 502 |
| 8 · Arcade | 5.2 | 37.6 | 83.8 | 344 | 2,028 | 2.34 | 501 |

The median stop P95 was 43.8 ms with the same 502 MiB maximum allocation sample. Residential stop 3 again used about one third of the original calls. The residential return took 38.7 ms P95 and 135.4 ms worst in this pass. The tower still stalled for 1,194.3 ms. Use these two runs together. The difference at identical stops calls for a controlled host and a longer capture with symbols, main-thread integration, allocation, navigation and physics timings. No fixed 60 FPS target is established.

### Packaged player and continuous travel

The [archive checks](../TESTING.md#december-17-cottage-access-and-streaming-checks) ran on the same M2 Max at 1920 × 1080. The ZIP passed SHA-256, extraction and strict recursive code verification after ad hoc signing of the local copy. The managed presentation assembly matched the one in the original build. The bathroom visit ended 15 cm from the intended washbasin position. The container identity, transferred bandage and door state survived restore. All four processes reported unchanged player saves.

The [travel captures](../media/reconstruction/dec17-routes.jpg) show highway arrival, King's Hospital, the airfield and westbound flight. After placement on the Millbrook highway the sedan drove 1,426 m continuously with steering, ground contact and fuel consumption. It stopped 11 m from the target with 44.9 L, 100% body condition and a detailed road tile 100 m ahead. The 4,232 wall-clock frame intervals measured 10.5 ms at P50, 40.5 ms at P95 and 49.4 ms at P99. This is one road section.

The atlas visits placed the survivor outside each building, then used controller movement. Both runs passed ten ground-floor entries across eight distinct buildings, six public-hall checks and a seeded-floor save round trip. Each continued from the terminal in developer flight. The first flight failed the 2,200 m minimum despite reporting zero Unity errors. The repeat kept the same script, timeout and speed with the Mac held awake for this process. The screenshots from the first run are minutes apart. These observations cannot identify the cause of the shortfall.

| Packaged tour | Westward distance | Origin shifts | Sectors at second terminal | Sectors after flight | Estimated descriptor bytes after flight | Cumulative evictions |
|---|---:|---:|---:|---:|---:|---:|
| dec17-archive-flight | 2,097 m | 1 | 244 | 230 | 31,461,712 | 150 |
| dec17-archive-air | 2,727 m | 1 | 211 | 223 | 29,008,368 | 194 |

The 224-sector and 48 MiB descriptor limits are soft. The first pass exceeded the count at both samples. The repeat finished inside both targets. Unity allocation at the second arcade stop reached 621 and 670 MiB, respectively, on these longer routes. The 502 MiB maximum above applies only to the eight-stop stress route. None of these samples establishes a long-term memory plateau.

### Packaged visits to service buildings

The `dec17-archive-suites` tour on the same player completed twelve ground-floor visits to eleven buildings. The survivor went through the street door and a public hall, opened an internal door and reached the expected suite on the navigation mesh at every stop. These checks involved a grocer, clinic reception, hospital treatment room, reading room, council chamber, school dining room, police interview room, fire station maintenance room, loading area, barracks reception and baggage room. The final stop returned to the grocer. Each approach started with relocation to the street.

The player collected an empty bottle, emptied and moved a baggage crate with the view aligned to the entity, and collected canned food on return. The session restored the same seeded floor keys. The tour checked one selected room per building and used direct commands for interactions. The largest sampled sector count was 245 at the airfield. The last stop had 218 live sectors, 31,622,768 estimated descriptor bytes and 145 evictions.

The Unity log reported two late temporary job allocations, each released at six frames against a four-frame limit. The messages appeared before the fire station and workshops. The ordinary tour error count was zero. The [diagnostic command](../TESTING.md#december-17-cottage-access-and-streaming-checks) completed all twelve visits, repeated both transfers and the baggage move, and reproduced one warning between the clinic and hospital. Neither the release log nor standard output included an allocation stack. Attribution and sustained memory growth remain unresolved. The gallery's checks on tour reports cannot detect internal Unity messages outside those reports.

## Revision 3 residential traversal, December 16

Seed 20261107 in a new world, High 1920 × 1080, standalone macOS arm64, Metal on Apple M2 Max with 64 GiB. The player visits the Weavers Cross terrace first, then Tanner Court. The test relocates to the approach between destinations, moves by scripted input, toggles seeded doors through the session and checks the room under the player against NavMesh sampling. These are acceptance checks of controller movement and room identity. The tour bypasses manual interaction targeting.

The first attempt missed a kitchen door because the script assumed its Z coordinate was negative. Looking up the room on the far side fixed the selection. The next attempt found that a south-side apartment door swung into the corridor. The door moved the player to (−6.74, −0.44) in plan coordinates. After the hinge correction, 152 Weaver Row reached its kitchen at (−4.29, 0.80) and Tanner Court reached Flat 0C at (−5.58, −2.16). Both floor-zero checks sampled the NavMesh. Seeded floor keys survived serialization and restore. There were no logged errors. The pass preceded a 6 cm cooker adjustment in small village shells and the grid address change. Neither changes these two district plans.

[Exteriors, revision 2 on the left and revision 3 on the right](../media/reconstruction/r2-r3-weavers.jpg) use the same seed, player, quality, resolution and street stops. The game clocks differ slightly. [Revision 3 dwelling entries and furnished rooms](../media/reconstruction/r3-residential.jpg) show the terrace above the apartment block.

```sh
player=Builds/macOS/AFTERFALL.app/Contents/MacOS/AFTERFALL
"$player" -afterfall-tour "$PWD/Logs/astra-r3-doors" -afterfall-tour-basin -afterfall-tour-atlas -afterfall-tour-homes -afterfall-tour-patience 2 -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -logFile "$PWD/Logs/astra-r3-doors.log"
```

## Revision 3 stress selection and identity

The first cross-runtime visit at (38710.83, 32330.35) reproduced a desktop tower as a 1,048-room plan in Unity instead of 1,342. The last centimetre of the position differed and the layout RNG used that text as its seed. The grid now rounds only the identifier to a metre. In the new census, 4,856 qualifying tower plans in 120 sectors were expanded using the conservative room-count bound. The maximum was 1,368 rooms at `cb|city_tower|40622_28508|37.8|217|28.8|7|3`. The released Unity player resolved that exact key and room count. The most populated 512 m square by footprint centre was (81, 95), with 345 buildings. The street stop there is `cb|city_semi|41725_48903|21.6|7.8|12.6|5|3`.

The separate descriptor retention check regenerated the tower, terminal, dense sector and arcade over four cycles. Each cycle held 261 descriptors with 11,768,528 estimated bytes before trimming. It evicted 93 and retained 168 with 4,957,456 estimated bytes. All four destination owners were absent after trimming. Regenerated hashes matched. These are descriptor estimates only. Managed and native player memory include other allocations.

The release player used Unity 6000.3.28f1, Metal, High at 1920 × 1080 and seed 20261107. Concurrent encoding and test processes caused substantial CPU contention during this measurement. Use the measurements as a record of this run only. The first tower visit reported a 330.6 ms p95 over 32 frames, 110.13 ms main thread, 6.07 ms GPU and 406 MiB allocated by Unity.

```sh
tower='cb|city_tower|40622_28508|37.8|217|28.8|7|3'
dense='cb|city_semi|41725_48903|21.6|7.8|12.6|5|3'
player=Builds/macOS/AFTERFALL.app/Contents/MacOS/AFTERFALL
"$player" -afterfall-tour "$PWD/Logs/astra-r3-grid-extremes" -afterfall-tour-basin -afterfall-tour-atlas -afterfall-tour-extremes "$tower" "$dense" -afterfall-tour-patience 2 -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -logFile "$PWD/Logs/astra-r3-grid-extremes.log"
```

### Measurements from the grid address retest

The two cycles in Logs/astra-r3-grid-extremes ran on the 6cd5fb0 game code before the extra public furniture. All eight ground-floor checks reported the expected plan and a mapped position. Peak live descriptor count was 199, with 25,328,592 estimated bytes at stop 8 and zero player-side evictions. The standalone retention test above deliberately applied much higher pressure. The first arcade visit yielded no frame sample in the log.

| Destination | Visit | Frames | Median ms | p95 ms | Worst ms |
|---|---:|---:|---:|---:|---:|
| Largest tower | 1 | 32 | 91.1 | 330.6 | 483.7 |
| Airport | 1 | 76 | 8.2 | 256.3 | 336.0 |
| Densest square | 1 | 19 | 102.1 | 1660.4 | 1660.4 |
| Arcade | 1 | — | — | — | — |
| Largest tower | 2 | 8 | 277.3 | 762.8 | 762.8 |
| Airport | 2 | 38 | 22.4 | 421.9 | 494.4 |
| Densest square | 2 | 7 | 462.1 | 1073.6 | 1073.6 |
| Arcade | 2 | 20 | 188.1 | 473.5 | 532.3 |

These short captures include stalls and very few frames at some stops. They do not support a performance improvement over revision 2. Repeat under controlled load before attributing a regression to any one subsystem.

## Street comparisons and public rooms, December 16

[Old Quarter and terraced streets in Kesselmouth](../media/reconstruction/r2-r3-kesselmouth.jpg) show revision 2 on the left and revision 3 on the right. The street tour uses the same 20261107 seed, 1920 × 1080 player, High preset and camera stops. On the 6cd5fb0 player, the 58 frames at Millbrook had a median of 55.1 ms and a p95 of 168.9 ms. At Old Quarter those measurements were 53.5 ms and 294.9 ms over 30 frames. The next stop at (33300, 33900) yielded a screenshot but too few frames to report. The Docklands teleport timed out and the regional run was stopped. The repeated residential test in Logs/astra-r3-grid-homes also stopped after both kitchen captures. The restore evidence comes from the completed residential run above.

Logs/astra-r3-suites recorded twelve successful ground-floor room checks in eleven buildings, including a return to the grocer. The player transferred an empty bottle and later canned food, emptied and moved a baggage crate, checked the collider and compared seeded floor keys after serialization and restore. Each room check matched the expected address, room name and a nearby NavMesh sample. These were scripted walks from individual approaches. This run preceded the extra 228 pieces of public furniture. It did not exercise every floor or use manual targeting.

The first repeat with those pieces (7ed6d8d, Logs/astra-r3-public) timed out on both initial transfers. Terrain painting was still running when the controller cancelled travel after 60 seconds. At Tanner Arcade, the old test accepted a resident tile at the starting camp as evidence of arrival and subsequently reported a missing door. The screenshot shows the camp and is excluded. Concurrent machine load exceeded 400 on the one-minute average. These timeouts are real failures under that load. They do not establish that the destination door was absent.

The updated test waits for the transfer coroutine, requires its own success notification and checks the player against the entrance in the current floating origin. It grants the terrain stage 60 seconds times the tour patience factor. Ordinary travel still uses 60 seconds. A rejected destination must not inherit a previous successful transfer.

```sh
player=Builds/macOS/AFTERFALL.app/Contents/MacOS/AFTERFALL
"$player" -afterfall-tour "$PWD/Logs/astra-r3-regional" -afterfall-tour-basin -afterfall-tour-patience 2 -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -logFile "$PWD/Logs/astra-r3-regional.log"
"$player" -afterfall-tour "$PWD/Logs/astra-r3-arrival" -afterfall-tour-basin -afterfall-tour-atlas -afterfall-tour-suites -afterfall-tour-patience 2 -job-worker-count 3 -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -logFile "$PWD/Logs/astra-r3-arrival.log"
```

### Verification of the arrival fix

Unity 6000.3.28f1 passed 479 EditMode tests and 10 PlayMode tests, including a successful teleport followed by an invalid destination in the same game. The standalone .NET suite passed 479 tests. Many of the EditMode and .NET cases exercise the same code. The macOS arm64 player at cc67a49 built successfully and passed archive integrity and SHA-256 verification. These measurements preceded the small-building revisions in Greater Millbrook and the clinic desk move. The player used three Unity job workers during the repeat.

Logs/astra-r3-arrival completed all 12 ground-floor visits with zero failed checks and zero logged errors. There were 43 captures. The player reported the expected room and sampled the NavMesh at each visit. It transferred an empty bottle and canned food at the two market stops. The baggage crate was emptied and moved with the collider aligned. The restored set of seeded floor keys matched. Even with these successful visits, ordinary travel on an overloaded machine can still time out before terrain is resident.

The [final public-room sheet](../media/reconstruction/r3-public.jpg) shows, left to right, the grocer and clinic, hospital and library, council and school, interview and maintenance rooms, workshop and barracks, then airport baggage and the movable crate. Public functions share wall, window and flooring designs. Some rooms still have very similar equipment.

[Reading room and treatment room before and after furnishing](../media/reconstruction/r3-equipment.jpg) compare the original suite run on the left with the corrected arrival run on the right. The same entrance and camera stage show more tables, chairs and books at Rope Library, and two carts in the treatment room at King's Hospital. The clock advanced differently across runs. The regional comparison still shows similar high-rise shapes, repeating window grids and little detail at ground level. Variation in plan signatures does not capture these limitations.

### Greater Millbrook and clinic retest

The [Millbrook cottage](../media/reconstruction/r3-millbrook.jpg) in the updated arm64 build uses the same seed, display size and quality. The basin load screen cleared after 15 seconds. The test sampled the NavMesh inside the entrance and found complete paths to the kitchen at (−1.10, −1.43) and bedroom at (2.47, −0.38) in local coordinates. The tour moved directly to the interior camera positions for the two photographs. The bedroom view showed the wardrobe prompt and the kitchen view showed the cooker and sink next to the fridge. This test bypassed the exterior lock. It logged no errors and left the normal save directory untouched.

```sh
player=Builds/macOS/AFTERFALL.app/Contents/MacOS/AFTERFALL
"$player" -afterfall-tour "$PWD/Logs/astra-r3-millbrook" -afterfall-tour-basin -afterfall-tour-cottage -afterfall-tour-patience 2 -job-worker-count 3 -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -logFile "$PWD/Logs/astra-r3-millbrook.log"
```

The final macOS build at 764a09c passed its integrity check. The local archive AFTERFALL-Kessel-r3-764a09c-macOS.zip has SHA-256 `0f6fd8f8eae9926efcfc49b0500545859492fa56c86e4c5212c58a714f79acc6`. The final .NET run passed 481 tests with zero skipped. Nine selected EditMode tests passed after the clinic and Greater Millbrook changes. The earlier complete EditMode and PlayMode runs and the 12 public-room visits preceded those two inventory changes. The two checks on smaller buildings and the different scopes of city room validation appear in [interior generation](../world/INTERIOR_GENERATION.md).

## December 16 reference

Release arm64, Apple M2 Max, 64 GiB unified memory, Metal, 1920 × 1080. The packaged player at a586b8d matches dedb145 under Assets, Packages and ProjectSettings. Run with `-afterfall-tour "$PWD/Logs/astra-baseline" -afterfall-tour-basin -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -logFile "$PWD/Logs/astra-baseline.log"`. Wall p50/p95/p99 in ms at Millbrook 12.2/23.0/35.5 (306 frames), Old Quarter 12.9/21.4/36.0 (213), terraced streets 107.4/265.1/348.5 (24). At the latter stop CPU 135.06 ms, GPU 9.08 ms and Unity allocated 537 MiB. This pass included stalls and concurrent tool activity. Avoid inferring steady state from short stops.

## Revision 2 player, December 16

Mac Release at cb0f621, same seed 20261107, Metal, M2 Max 64 GiB, High 1920 × 1080, clear weather, unmodified player save folder. The atlas tour sets VSync off and targetFrameRate to -1. Other processes were using substantial CPU time. Four-second windows include integration stalls. CPU and GPU come from Unity's frame timing API. Allocated memory is Unity's counter, without adding textures or other overlapping unified-memory categories. No driver memory or per-frame managed byte counter was available in these runs.

| Stop | Frames | Wall p50 / p95 / p99 ms | Worst ms | CPU / GPU ms | Allocated MiB |
|---|---:|---|---:|---|---:|
| Arcade | 625 | 4.3 / 14.7 / 26.4 | 140.0 | 6.40 / 3.54 | 510 |
| Air terminal | 581 | 4.0 / 17.1 / 47.0 | 193.2 | 6.88 / 3.87 | 512 |
| Arcade return | 480 | 5.6 / 16.0 / 83.4 | 256.1 | 8.43 / 4.20 | 677 |
| Air terminal return | 571 | 4.8 / 15.9 / 43.8 | 95.5 | 6.98 / 3.65 | 654 |

The initial basin became playable in 11.0 s. Ten ground-floor entries and six public corridor checks passed. The second air terminal visit held 214 sectors with 25,783,472 estimated descriptor bytes. A continuous westbound developer flight covered 2,726 m with one origin shift. It ended at 199 live sectors, 20,416,592 estimated descriptor bytes and 60 cumulative evictions. The soft limits are 224 sectors and 48 MiB, protecting a 3.4 km neighbourhood. These are estimates for the derived sector cache. Total allocation grew between visits. Longer runs are needed to establish a plateau.

A separate highway drive used the standard display settings. The sedan moved 1,427 m, stopped 11 m from its target and loaded terrain 100 m ahead. The 4,281 driving frames measured 9.4 / 50.5 / 108.2 ms at p50 / p95 / p99. Sustained 60 FPS remains an open goal. [Reproduction commands](../TESTING.md#revision-2-player-checks).

### Tower generation

In fresh .NET 10 Release processes, run `dotnet tools/dotnet/ArtPreview/bin/Release/net10.0/ArtPreview.dll plan-cost Logs/astra-survey` after the diversity export. The most populated sampled tower warms up the generator. Measure the next 24 by room count, in order, in a single thread. Exclude file I/O and JSON encoding. The fixture loop now scans the appended suffix of the list after doorway repairs. The output digest covers rooms, fixtures, loot tables, keys, locks, decoration and plan IDs in order.

| Version | Managed allocation, bytes | Lower median ms | p95 ms |
|---|---:|---:|---:|
| cb0f621 domain | 82,602,040 | 680.22 | 2105.96 |
| Suffix scan | 36,567,664 | 29.52 | 139.76 |

Both produced 9,363 rooms and 33,628 fixtures, SHA-256 `F1D6759CB06F3838B72207A23630CA45E02785587CC877A4923C0D3BBE81CF1D`. Allocation fell 55.7%. Wall times varied with host contention and say little about end-to-end frame time.

### Repeated regional itinerary

Release comparison with the same player script, preset, hardware, seed and 1920 × 1080 resolution. Times in milliseconds. The frame cap was only explicitly disabled on the separate atlas runs. The ten regional viewpoints share coordinates and camera targets. Residential address selection depends on loaded sectors. Do not infer a causal speedup from these short observations under varying host load.

| Stage | Rev 1 p95 | Rev 2 p50 / p95 / p99 | Max | Frames | CPU / GPU | Allocated MiB |
|---|---:|---|---:|---:|---|---:|
| basin start (Millbrook) | 23.0 | 8.7 / 24.6 / 72.7 | 142.3 | 318 | 12.49 / 5.33 | 369 |
| Kesselmouth, Old Quarter | 21.4 | 15.8 / 50.3 / 137.9 | 184.0 | 143 | 20.95 / 5.81 | 415 |
| Kesselmouth, terraced streets | 265.1 | 8.9 / 49.9 / 117.6 | 234.8 | 175 | 17.09 / 5.54 | 565 |
| Kesselmouth, Docklands | 294.7 | 8.6 / 47.4 / 131.8 | 161.7 | 195 | 15.43 / 5.28 | 620 |
| the Aldwater in the city | 1166.2 | 8.6 / 45.0 / 83.4 | 126.0 | 195 | 15.60 / 5.44 | 635 |
| the Greyspine (snow) | 145.1 | 8.8 / 61.8 / 142.0 | 218.6 | 163 | 18.75 / 4.86 | 475 |
| the High Moor | 1303.3 | 8.7 / 42.2 / 67.4 | 99.5 | 208 | 14.59 / 5.22 | 494 |
| the Lake District | 123.6 | 9.4 / 49.2 / 69.4 | 142.6 | 177 | 16.85 / 5.96 | 541 |
| the Scar | 223.7 | 8.4 / 15.6 / 18.8 | 25.5 | 332 | 9.06 / 4.97 | 492 |
| the southern coast | 832.8 | 8.5 / 17.3 / 24.7 | 28.8 | 306 | 9.91 / 5.24 | 481 |
| Harrowgate | 185.3 | 8.5 / 15.5 / 18.7 | 31.7 | 314 | 9.58 / 5.18 | 475 |
| inside a tower (lift down and its floors built) | 363.6 | 25.7 / 250.3 / 368.6 | 368.6 | 51 | 60.43 / 4.34 | 726 |
| inside a tower (settled) | 1835.4 | 9.2 / 32.7 / 91.3 | 93.3 | 207 | 15.70 / 5.16 | 736 |

[Regional comparison](../media/reconstruction/regional-r1-r2.jpg) with revision 1 on the left and revision 2 on the right. From the top, map, Old Quarter, terraces, Docklands, Salt Tower entrance, floor 59, city dwelling and Millbrook cottage. The starting cottage capture is obscured. Lighting varies with elapsed game time. The [district sheet](../media/reconstruction/centres-r2.jpg) is a cartographic comparison.

The regional run in Logs/astra-regional reached the hall and corridors on Salt Tower floors 30 and 59, walked through 49–57 Tanner Row, found kitchen and bedroom routes in the legacy cottage, and restored seeded sectors and 649 vehicles. Serialisation took 146.9 ms and in-memory restore took 7,913.3 ms. An earlier run lost the cottage after evicting its owning sector. The tour now requests those sectors again. The latest regional run in this table had one failed guard and zero Unity errors. A concurrent editor test had created a temporary slot in the shared player folder. PlayMode now uses a unique editor cache folder. The isolated rerun passed all nine tests with matching player file checksums before and after. The concurrent extreme tour also passed its guard.

A second full run in Logs/astra-regional-repeat reached all ten stops on the same build and captured 35 images. No gameplay assertion failed and the tour reported zero Unity errors. The save-folder guard passed. The original baseline had missed distant trees, tower entry and the floor 59 path. All three passed on this repeat, including 271 distant tree cells in 28 chunks. The basin became playable in 20.4 s. The in-memory round trip preserved seeded sectors and 716 vehicles, with 372.6 ms to serialise and 11,311.3 ms to restore. Counts vary with streamed sectors. Old Quarter p50/p95/p99 was 8.7/47.2/137.6 ms over 186 frames, terraces 8.4/17.6/45.2 ms over 287, Docklands 8.9/53.9/142.9 ms over 172 and the settled tower 16.2/38.2/75.7 ms over 161 with 880 MiB allocated. The raw log contains thread finalisation and interrupted icon warm-up warnings at shutdown. The process exited with status zero.

### Peak destinations and re-entry

Mac Release, 1920 × 1080 High, VSync off, uncapped, four seconds per destination, concurrent editor activity. [Street captures and highway drive](../media/reconstruction/extremes-r2.jpg). The upper four images follow the first loop in order. The final two show the sedan test. The 512 m square (59,60) holds 280 building centres. A bound on possible rooms reduced the tower search to 1,470 plans across 80 candidate sectors. The maximum found was 1,044 room records across 54 floors. The desktop exporter and the Unity runtime differed by about 1 mm on two tower dimensions. Lookup resolves to the placed key using a tolerance of 2 cm for coordinates and 2 mm for dimensions. No byte-identical cross-runtime result is implied.

| Destination | Frames | Wall p50 / p95 / p99 ms | Max ms | CPU / GPU ms | Unity MiB | Sectors | Estimated bytes |
|---|---:|---|---:|---|---:|---:|---:|
| Tower 1 | 464 | 5.1 / 28.7 / 37.4 | 65.4 | 8.55 / 3.61 | 359 | 23 | 2,369,008 |
| Airport terminal 1 | 512 | 4.1 / 25.1 / 48.4 | 111.9 | 7.83 / 3.74 | 388 | 65 | 5,459,312 |
| Densest square 1 | 419 | 5.2 / 27.7 / 79.3 | 1072.3 | 9.16 / 4.13 | 521 | 103 | 9,669,456 |
| Granary Arcade 1 | 356 | 4.3 / 37.3 / 111.8 | 237.8 | 11.69 / 3.91 | 534 | 125 | 12,226,176 |
| Tower 2 | 334 | 5.1 / 30.5 / 107.0 | 504.1 | 11.99 / 3.78 | 531 | 148 | 15,376,336 |
| Airport terminal 2 | 373 | 4.0 / 40.0 / 137.0 | 189.1 | 10.74 / 4.09 | 572 | 154 | 15,713,376 |
| Densest square 2 | 220 | 6.0 / 27.8 / 161.9 | 1482.3 | 18.15 / 4.37 | 581 | 173 | 17,014,032 |
| Granary Arcade 2 | 402 | 5.2 / 26.2 / 90.4 | 212.6 | 9.75 / 3.88 | 566 | 187 | 18,857,680 |

The player opened each street entrance, crossed it with controller movement and found the expected building, floor zero and a nearby NavMesh sample on all eight visits. This did not exercise every floor. The player stayed below its descriptor targets, with zero evictions during these visits. Allocation rose between loops. The separate flight above demonstrated ordinary eviction.

A separate [Release .NET pressure check](../../tools/geography/README.md#street-and-footprint-checks) requested a 3 × 3 neighbourhood around each destination and 225 sectors around (15,15) before calling TrimDescriptors once. All four cycles started the trim with 261 owners and 11,310,160 estimated bytes. All four removed 93 sectors including all four stops and retained 168 sectors and 4,957,456 estimated bytes. On each of three re-entries the room count and SHA-256 of the ordered fixture keys matched at all four addresses. This exercised the default sector cap. It did not saturate the 48 MiB estimate, measure the Unity heap or prove a long-term memory plateau.

## Prior reconstruction

Apple M2 Max, 64 GiB unified memory, Metal, Unity 6000.3.28f1, built macOS player at 1920 × 1080, seed 20261107. The baseline uses commit `9264695`. The first reconstruction run adds new assets, four graphics profiles and terrain CPU-buffer release. The revised percentiles come from the ownership-fix build with the new asphalt, soil and prop streaming order. The table reports observed values on a display paced near 120 Hz. Tests and builds overlapped parts of these runs. Small frame-time differences cannot establish a causal speedup.

| Tour stop | Original P95 ms | First reconstruction P95 ms | Revised P50 ms | Revised P95 ms | Revised P99 ms | Revised max ms | Revised clock FPS | First allocated MiB | Revised allocated MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| basin start (Millbrook) | 9.3 | 9.3 | 8.3 | 16.3 | 16.8 | 17.1 | 112 | 375 | 375 |
| Kesselmouth, Old Quarter | 8.6 | 8.4 | 8.3 | 16.6 | 16.7 | 16.8 | 114 | 681 | 584 |
| Kesselmouth, terraced streets | 8.7 | 8.4 | 8.3 | 9.4 | 16.7 | 16.8 | 114 | 1096 | 715 |
| Kesselmouth, Docklands | 16.6 | 9.0 | 8.3 | 16.7 | 16.8 | 17.7 | 106 | 1288 | 705 |
| the Aldwater in the city | 16.7 | 9.3 | 8.3 | 16.7 | 17.5 | 21.5 | 93 | 1655 | 771 |
| the Greyspine (snow) | 8.7 | 9.0 | 8.3 | 8.4 | 9.1 | 16.7 | 120 | 1712 | 612 |
| the High Moor | 8.4 | 8.4 | 8.3 | 9.3 | 16.7 | 16.7 | 117 | 1944 | 667 |
| the Lake District | 9.3 | 9.0 | 8.3 | 9.3 | 9.3 | 13.1 | 119 | 2206 | 703 |
| the Scar | 8.4 | 9.1 | 8.3 | 9.3 | 9.3 | 9.3 | 120 | 2443 | 665 |
| the southern coast | 8.5 | 8.3 | 8.3 | 9.1 | 9.3 | 17.2 | 120 | 2625 | 605 |
| Harrowgate | 8.6 | 8.3 | 8.3 | 9.3 | 16.7 | 16.8 | 118 | 2778 | 597 |
| inside a tower (lift down and its floors built) | 16.7 | 9.2 | 8.3 | 8.3 | 8.3 | 8.3 | 43 | 3771 | 937 |
| inside a tower (settled) | 16.7 | 9.1 | 8.3 | 8.3 | 8.3 | 8.3 | 44 | 3770 | 937 |

## Terrain lifetime and rendering

A PlayMode regression found that destroying a TerrainData alone left all three generated control textures alive. Destroying the tile now releases those textures alongside its data. Shared TerrainLayers survive and can be reused by the next tile. During the first reconstruction tour, Unity allocation increased from 375 MiB at Millbrook to 3,770 MiB inside the settled tower. The first ownership-fix run measured 912 MiB at that tower. That run shared the machine with another game player and failed the station interaction check once. It still verified a NavMesh path from the rural living room to both the kitchen and bedroom.

These are Unity allocations at specific waypoints. Driver memory, process RSS and a long-session plateau need separate measurement. The number of detailed city chunks and painted tiles present at the instant of each sample can vary. The later run with the three authored terrain materials reached the same settled tower at 937 MiB. The station correctly blocked the desk through the wall. The top-floor lift reached floor 59 and seeded all 38 fittings, but its corridor path was unavailable at the fixed sample time. A subsequent run confirmed the floor-59 corridor path and 38 fixtures, and ended at 935 MiB of Unity allocation. On that run the Kingsmoor survivor check failed. The following values are from Unity FrameTimingManager. Draw calls and triangle counts come from the last available ProfilerRecorder frame, so one frame may differ from the period summarized by the CPU and GPU columns.

| Scene | Mean CPU ms | Mean main thread ms | Mean GPU ms | Draw calls | Triangles | Awake rigidbodies | Active agent components |
|---|---:|---:|---:|---:|---:|---:|---:|
| basin start (Millbrook) | 8.92 | 5.88 | 5.43 | 5,998 | 4,206,708 | 0 | 13 |
| Kesselmouth, Old Quarter | 8.82 | 6.04 | 5.66 | 4,211 | 2,312,066 | 0 | 1 |
| Kesselmouth, terraced streets | 8.81 | 6.55 | 5.58 | 3,919 | 2,997,937 | 1 | 0 |
| Kesselmouth, Docklands | 9.50 | 8.15 | 5.83 | 4,863 | 3,294,438 | 3 | 3 |
| the Aldwater in the city | 10.78 | 8.87 | 6.22 | 5,359 | 3,582,256 | 0 | 2 |
| the Greyspine (snow) | 8.38 | 8.29 | 4.85 | 442 | 376,093 | 0 | 0 |
| the High Moor | 8.55 | 5.27 | 4.84 | 472 | 461,773 | 0 | 0 |
| the Lake District | 8.40 | 3.80 | 5.33 | 2,082 | 1,869,253 | 0 | 0 |
| the Scar | 8.38 | 3.46 | 5.06 | 496 | 480,799 | 0 | 0 |
| the southern coast | 8.39 | 7.50 | 4.79 | unavailable | unavailable | 0 | 0 |
| Harrowgate | 8.53 | 6.28 | 5.52 | 2,637 | 1,140,836 | 0 | 2 |
| inside a tower (lift down and its floors built) | 23.16 | 20.22 | 6.63 | 6,065 | 3,356,903 | 0 | 2 |
| inside a tower (settled) | 22.78 | 19.90 | 7.12 | 6,065 | 3,356,903 | 0 | 2 |

The release player did not expose per-frame GC bytes or graphics-memory bytes through the available recorders. A zero draw count on a visible scene is reported as unavailable. Simulation scheduler time and physics activity vary with location.

- Basin load: playable after 9.4 s
- Basin streaming: 665 height tiles made (160 cached), 558 chunks generated, 160 seeded, 112 nodes and 2858 structures in the world, 704 infected
- Basin save round-trip preserved seeded sectors and 724 vehicles
- Basin save serialization 35586.8 ms, restore 8873.7 ms (in memory)
- A save after crossing the basin is 6011 KB

## Driving and effects

A scripted sedan followed 1,426 m of the graded road between Greater Millbrook and Kesselmouth, braking 11 m from the final waypoint. Wheel physics, steering, fuel and terrain colliders remained active. Setup placed the car on the highway. The first run, under concurrent GPU and CPU load, recorded P50 16.9 ms, P95 297.9 ms and P99 526.6 ms across 1,925 frames. The arrival image showed the coarse terrain crossing a section of road ahead of the car. The run demonstrated traversal and identified a streaming defect. It does not establish smooth frame delivery at every boundary.

A second drive covered 1,427 m and finished 12 m from the waypoint. A one-byte-per-sector mask now removes coarse geometry wherever the detailed tile has loaded. The road remained visible through the former seam and the tile 100 m ahead was resident. P50 was 34.3 ms, P95 109.3 ms and P99 824.9 ms across 1,814 frames, while editor tests ran on the same machine. Both captures below show the approach after braking.

| Original horizon | Masked horizon |
|---|---|
| ![Coarse terrain covers the highway](../media/reconstruction/highway.jpg) | ![Detailed highway continues through the loaded tiles](../media/reconstruction/highway-after.jpg) |

The rural paint experiment ran two builds in sequence at 1080p. A rural terrain tile now paints 512² texels in place of 1,024², reducing samples and byte-weight storage by 75%. The collision heightmap and material texture tiling remain at their original resolution. The legacy region and paved urban crossings retain 1,024² paint. Overlapping editor and census work varied during the pair, so these measurements include machine load.

| Highway run | Distance | Recorded frames | P50 ms | P95 ms | P99 ms |
|---|---:|---:|---:|---:|---:|
| 1,024² control | 1,427 m | 1,617 | 35.4 | 134.2 | 1,125.1 |
| 512² rural paint | 1,426 m | 9,008 | 8.3 | 9.3 | 17.2 |

Both runs reached the same waypoint with the next detailed tile present and zero Unity errors. Earlier percentiles here and in the scene tables used Unity’s unscaled delta. On Metal this sometimes reported the display interval when the wall clock measured slower frames. The arrival image still showed injury and body damage after the drive, which led to a separate investigation of collision speed. The chassis had treated tangential contact speed as impact speed. With the normal component used for collisions, the same 1,426 m run ended with the body at 100%, the driver at full health and fuel at 44.9 L. [Rural gameplay capture](../media/reconstruction/highway-rural.jpg)

On a repeat with one standalone game process and no editor tests or census running, the rural build went first. It covered 1,427 m (3,426 frames, P50 16.7 ms, P95 42.7 ms, P99 99.6 ms). The 1,024² control then covered 1,425 m (3,181 frames, P50 24.1 ms, P95 43.6 ms, P99 87.9 ms). Both runs passed. The revised median improved in both comparisons. The isolated P95 values were close, and the revised P99 was worse. The earlier large P95 difference did not repeat in isolation. These four driving samples use the same historical Unity-delta recorder.

The corrected wall-clock recorder measured 3,931 update intervals in a single-process highway run from the release package source. P50 was 17.9 ms, P95 38.6 ms and P99 50.1 ms. The sedan travelled 1,427 m, stopped 12 m from the waypoint, retained 100% body condition and carried 44.9 L. The tile 100 m ahead was resident. [Arrival with the corrected collision response](../media/reconstruction/highway-contact.jpg)

The four-second effects test accepted 250 smoke and ember bursts, exhausted the 512-particle pool and recovered all capacity after release. P95 was 9.5 ms both at the quiet camp and under load. See the linked integration reports for GPU timing, CPU workload comparisons and reproduction commands.

[Original baseline](BASELINE.md) · [Effekseer](../integrations/EFFEKSEER.md) · [Jolt and PhysX](../integrations/JOLT_PHYSICS.md) · [ozz and Unity](../integrations/OZZ_ANIMATION.md) · [Mesh bake](../integrations/MESHOPTIMIZER.md)

## Graphics settings at the camp

A second 1080p standalone effects tour submitted 260 bursts in four seconds and recovered all 512 pool slots. It then settled each quality level for two seconds and recorded four seconds of gameplay from the same campsite. Streaming and editor activity overlapped parts of the run. Texture memory comes from Unity's current texture counter. Draws and triangles describe the final sampled frame.

| Profile | P50 ms | P95 ms | P99 ms | Main-thread ms | GPU ms | Textures MiB | Draw calls | Triangles |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Low | 8.3 | 33.1 | 41.7 | 10.15 | 3.60 | 166 | 1,159 | 887,282 |
| Medium | 24.2 | 41.6 | 42.6 | 22.39 | 5.72 | 236 | 2,346 | 1,779,498 |
| High | 25.1 | 41.8 | 50.0 | 24.80 | 6.20 | 253 | 2,967 | 2,154,367 |
| Ultra | 25.0 | 41.7 | 106.0 | 26.85 | 6.20 | 271 | 3,493 | 2,466,944 |

## Measurement limits

The city still spends several thousand draw calls per view in dense districts. The census found substantial footprint repetition. The three authored material families and the three effects cover a subset of the requested visual library. The Windows x64 player includes the native effect plugin. The performance measurements here come from macOS. Full route coverage, Windows hardware timing, low-end graphics profiles and sustained city driving remain separate acceptance criteria.


## Save compatibility and cost

The batch editor loaded a pre-change basin autosave with 992 structures. Each measurement saved the same restored world to memory and restored that output. The benchmark checked seeded sector IDs and counts of structures and vehicles after each restore. The figures below are the median of three timed repeats after one warmup.

| Writer | JSON characters | Serialize ms | Restore ms |
|---|---:|---:|---:|
| Original indented envelope | 3,088,619 | 311.3 | 7209.7 |
| Compact envelope and streaming checksum | 1,639,167 | 168.1 | 7282.7 |

The new writer emits the same JSON envelope fields and canonical SHA-256 checksum. It hashes the parsed number tokens and writes the compact payload directly. Both generations use the same reader and schema. Restoring the basin still takes over seven seconds on this fixture. To repeat, set `AFTERFALL_BENCHMARK_SAVE` to a disposable tour save and run the batch editor with `-executeMethod Afterfall.EditorTools.SaveBenchmarks.Run`. It reads the source save without writing it.


## Settlement and vehicle regression tour

The December 15 1080p standalone tour exercised construction, settlement jobs, weather, fuel, animals, vehicles, the apartment and the region bridge. The first reconstruction pass recorded ten unsuccessful checks. A second full run passed the previously failing colonist, masonry, device and parking checks, and ended with three unsuccessful checks and zero Unity errors. The three remaining checks concerned the palm on the moving sedan door, the amount pumped into a can, and the amount poured into the tank. The fuel checks used a real-time wait during a simulation-time transfer. The following are observed samples from that second run, which shared the machine with editor tests.

| Stage | Mean ms | P50 ms | P95 ms | P99 ms | Maximum ms | Clock FPS |
|---|---:|---:|---:|---:|---:|---:|
| start camp | 8.6 | 8.3 | 9.4 | 15.7 | 16.6 | 117 |
| strategic view | 10.6 | 8.3 | 26.0 | 41.4 | 44.0 | 93 |
| rain at the settlement | 35.0 | 24.9 | 125.4 | 377.7 | 377.7 | 30 |
| settlement at night | 8.4 | 8.4 | 8.4 | 8.4 | 8.4 | 101 |
| region start camp | 8.3 | 8.3 | 8.3 | 8.3 | 8.3 | 35 |
| Ashford (town, river, bridge) | 8.3 | 8.3 | 8.3 | 8.3 | 8.3 | 43 |
| Eastgate District | 8.3 | 8.3 | 8.3 | 8.3 | 8.3 | 51 |
| Pinecrest | 8.3 | 8.3 | 8.3 | 8.3 | 8.3 | 36 |
| Northgate Research Station | 8.3 | 8.3 | 8.3 | 8.3 | 8.3 | 37 |

A focused vehicle-parts visit reproduced the moving-door error after the fuel tests passed. A second visit still measured 13 cm at first contact. Increasing the allowed lean for the low handle and solving the skinned hand pose through the same iterative correction used for climbing brought the contact gap to 2 cm. The grip stayed within 1 cm during the swing, with the palm at 20° and 31° respectively. The packaged game pumped fuel into the can and poured 3.6 L back into the tank.

## Concurrent standalone stress

Running the settlement and basin players together produced 30 failed checks in the settlement/region tour and eight in the basin tour. Both reported zero Unity errors. The basin player timed out on four destination arrivals, missed the station, flats and supermarket interiors, and could not find its reference house. The settlement run included blocked cooking outputs, late or missed movement, vehicle and animation checks and a region load timeout. These runs exceed the single-player workload. The results record real failure modes when the machine is saturated.

The next standalone build reserves backpack room for cooking outputs, empties the fridge into the settlement crate before packing it and samples one wall interval per update. The final door-only run and the Lantern Avenue visit each finished with zero failed checks and zero Unity errors.

## Isolated settlement and region regression

The macOS validation build completed the entire settlement and Greater Millbrook regression on its own. It produced 139 gameplay captures, zero failed checks and zero Unity errors. The player opened and tracked the sedan door, cooked and served the stew, packed the empty fridge, put Mara to bed, climbed the apartment stairs and drove through Ashford. The new recorder sampled the monotonic interval between Update calls.

| Stage | Frames | Mean ms | P50 ms | P95 ms | P99 ms | Maximum ms | Clock FPS |
|---|---:|---:|---:|---:|---:|---:|---:|
| start camp | 596 | 8.4 | 8.3 | 10.1 | 12.1 | 17.2 | 119 |
| strategic view | 306 | 9.8 | 8.4 | 27.8 | 36.0 | 41.0 | 102 |
| rain at the settlement | 130 | 23.1 | 20.5 | 42.8 | 44.3 | 44.5 | 43 |
| settlement at night | 141 | 21.3 | 20.6 | 40.3 | 43.9 | 45.3 | 47 |
| region start camp | 189 | 21.0 | 20.5 | 43.0 | 44.7 | 44.8 | 47 |
| Ashford (town, river, bridge) | 151 | 26.2 | 25.6 | 43.7 | 48.3 | 53.6 | 38 |
| Eastgate District | 109 | 27.4 | 28.5 | 42.3 | 43.9 | 45.0 | 36 |
| Pinecrest | 251 | 11.9 | 8.4 | 30.2 | 42.1 | 54.8 | 83 |
| Northgate Research Station | 360 | 8.3 | 8.3 | 9.0 | 9.2 | 9.3 | 120 |

The shipping macOS build from `a586b8d` repeated the full settlement and Greater Millbrook tour at 1920 × 1080 with 139 captures, zero failed gameplay checks and zero Unity errors. In this repeat the start camp recorded an 8.4 ms median and 12.4 ms P99 across 591 updates. Ashford recorded an 8.3 ms median and 9.5 ms P99 across 479 updates.

## Repeatability of basin travel

After the streamer began prioritising the destination tile, a separate 1080p macOS player drove 1,426 m of the Millbrook highway. It stopped 11 m from the endpoint with 100% body condition and ground loaded 100 m ahead. The 8,948 update intervals had a median of 8.4 ms, P95 of 9.9 ms and P99 of 19.1 ms. The earlier isolated drive recorded 17.9, 38.6 and 50.1 ms respectively. These individual runs do not establish a consistent speedup.

Two isolated basin tours with destination-tile priority showed substantially different city behaviour. The first reached all ten geographical stops, found complete routes on both upper tower floors and recorded 875 MiB allocated in the settled tower. The survivor routine check failed on that run. In the repeat the survivor went back to searching Kingsmoor and travelled 3.1 m. Six checks failed across the terraced district, tower and route planner. One update in the Old Quarter lasted 8.57 s, and a four-second native process sample during this tour recorded a 1.9 GB physical footprint with a 2.3 GB peak. Most of the sampled managed stack lacked method names. Unity allocations and process footprint measure different memory.

The macOS player from `3600ff4` reached all ten geographical stops, opened the station locker with line of sight, reached Salt Tower floor 59 with a complete corridor path and restored 658 vehicles. It produced 34 captures and logged zero Unity errors. Three checks failed. Sefton Court's sector had been generated but its ground paint missed the 60-second teleport deadline. The survivor missed the Salt Tower entrance check, and the navigation mesh on floor 30 was unavailable during its check. Old Quarter recorded 12.0 ms median and 21.6 ms P99 across 250 updates. The settled tower recorded 54.8 ms median and 441.2 ms P99 across 26 updates with 787 MiB allocated in Unity.

In an isolated .NET Release probe of cold sector (73, 60), eight threads simultaneously requested the same 513 × 513 height grid. Before `a586b8d`, both trials generated eight full grids and took 67 and 60 ms. Afterwards each trial generated one grid and took 30 and 35 ms. One-reader control runs took 29–43 ms. The shared grid contained the same sample height, 14.5 m. This measures only height generation. Generating the terrain's painted control map is separate work.

The first isolated macOS basin tour on `a586b8d` completed all ten geographical stops with 35 screenshots, zero failed checks and zero Unity errors. Sefton Court's stair hall contained all 47 fittings. The survivor entered Salt Tower, stood on floors 30 and 59, and found a complete navigation path from each lift landing to its corridor. P50/P99 update intervals were 8.4/14.9 ms in Old Quarter, 8.3/17.2 ms in the terraces, 11.4/17.0 ms in Docklands and 8.6/39.2 ms in the settled tower. Unity reported 833 MiB allocated there. Saving and restoring the visited world preserved 783 vehicles and took 207 ms and 7.21 s respectively.

A second isolated run on the same build reached all ten stops and again produced 35 screenshots and zero Unity errors. It reached Sefton Court and the middle-floor corridor, but two Salt Tower checks failed. The survivor opened the street door and remained outside during the walking check. On floor 59 all 38 planned doors and furnishings and the physical floor were present, but the test could not find a navigation path to the corridor. Old Quarter P50/P99 was 14.3/41.6 ms and the settled tower was 22.4/44.8 ms with 935 MiB allocated. The save restored 809 vehicles. Both runs exercised the same route and seed. Streaming and simulation timing can change which nearby sectors and entities become active. The paired captures show the hall on the first run and the survivor upright on the exterior threshold with the door visibly open on the second. [Inside the hall](../media/reconstruction/salt-tower-entered.jpg) · [At the threshold](../media/reconstruction/salt-tower-threshold.jpg)

## Windows player validation

The Windows x64 player from `3600ff4` loaded a new basin and visited 5–7 Lantern Avenue using the Microsoft Basic Render Driver (Direct3D 11, 800 × 450). It opened the two independent front doors and validated both private stairways between the occupied floors. The run produced seven screenshots, zero failed gameplay checks and zero Unity errors. The runner verified the ZIP SHA-256 before launching. [Gameplay report](windows/cedar.txt) · [Windows run](https://github.com/Ale-Newport/AfterFall/actions/runs/49520936597) · [Windows gameplay capture](../media/reconstruction/cedar-rise-windows.png)

The Windows player from `a586b8d` physically drove the sedan 1,418 m on the Millbrook highway. It stopped within 2 m of its target with 44.9 L of fuel and 100% body condition. The detailed ground extended at least 100 m beyond the car. The run produced eight screenshots, zero failed checks and zero Unity errors. The software renderer recorded a median of 834 ms between updates over 496 driving frames. A Windows GPU is still needed for hardware frame-time measurements. [Driving report](windows/drive.txt) · [Windows driving run](https://github.com/Ale-Newport/AfterFall/actions/runs/49525825866) · [Arrival capture](../media/reconstruction/highway-windows.png)

The full settlement and Greater Millbrook Windows regression used the original draft package from `78f2fa1`. It finished the tour, produced 137 captures and logged zero Unity errors. Fourteen gameplay assertions failed. The gas-station drive recorded a median of 879.5 ms between updates over 1,672 frames on the Microsoft Basic Render Driver. The report establishes these failures for that build and runner. Their behaviour on Windows graphics hardware remains unverified. [Complete gameplay report](windows/full.txt) · [Full Windows run](https://github.com/Ale-Newport/AfterFall/actions/runs/49511291330)

| Windows full-tour checks | Failures | Observations |
|---|---:|---|
| Harvest, door, handrail and ladder contact | 5 | Harvest yielded two wood but the recorded hand contact missed by 82 cm. The sedan-door swing, stair handrail sample count, ladder grip and ladder dismount also missed their checks. |
| Planting, smoke, fire, loot and salvage | 5 | The clay pot was already planted, the gas-mask comparison missed its criterion, and the flame trap had stopped burning before the extinguisher check. The shop-key pickup and held salvage interaction also missed their checks. |
| Gas-station drive | 2 | The sedan moved 51 m, recorded 72 m on the odometer and consumed 0.13 L. The route and odometer assertions both failed. |
| Ashford bridge drive | 2 | Pedestrian navigation connected both banks. The driven vehicle never recorded a deck sample and missed the east bank. The huge printed minimum height was the initial sentinel for an empty sample set. |
