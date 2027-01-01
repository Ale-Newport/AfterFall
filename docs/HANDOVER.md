# Handover: where the work stands and what comes next

Updated January 1, 2027. Start with the first open item. Record new evidence here and in the progress log.

## The goal

Take AFTERFALL as far as it will go: production quality in the spirit of a big open-world game, for a survival game in the manner of Project Zomboid. Real, finished, verified features; no stubs. The owner writes and is answered in Spanish; the game, the code and these documents are in American English.

## Read first

1. `CLAUDE.md` in the main checkout (kept out of git): binding rules for architecture, code and commits. In short: finished and verified work goes straight to `main`, never force-push, no attribution to an AI anywhere, no secrets, no assets with an unclear license, never claim something was seen or tested in Unity when it was not.
2. The newest section of [PROGRESS.md](PROGRESS.md), then [ARCHITECTURE.md](ARCHITECTURE.md) and [TESTING.md](TESTING.md).
3. `.claude/handover/` in the main checkout (kept out of git): the findings, tasks, reports and tools this page names.

## January 1 · Weaver Library and a shared GPU

- [x] Check the high-precision timer, its fallback, the pressure response and equivalent shader math on the extracted Mac ZIP. The [stress runner](TESTING.md#sharing-the-mac-gpu) can run hidden with a separate 1080p Metal client. `--require-60` rejects a single late interval.
- [x] Fit the new desks, books, lamps, clocks and kitchen fittings in their original spaces. Check four orientations, compare all 42 recorded walks and run the full tour. The Mac build and comparisons are in the local `Builds/Weaver/`.
- [ ] Investigate the remaining [library, hotel and Northbridge stalls](performance/BENCHMARKS.md#january-1-2027--weaver-library-and-a-shared-gpu). The 87 ms library outlier did not recur during the extended Metal test. The six-worker replay without the Metal helper had a 62.02 ms library interval split across Update and the gap between loops. Its cause remains unconfirmed. The 103.47 ms night hotel interval included 96 ms after the timer returned. Compare elapsed time with main-thread CPU time and keep the 20-second avenue and market repeats. Test the same seeds at full scale with comparable competing GPU time. Keep the player hidden while the Mac is in use. These tests cannot establish foreground presentation times.

## January 1 · Night and load

- [x] Combine contact shading with the air pass while keeping the separate-camera fallback. Compare the same native Metal player with the engine and game limits logged separately.
- [x] Replace the furniture profiles, check all four orientations and test the original placement bounds. The [room replay](TESTING.md#interior-camera-timings) can now time both day and night under a bounded workload.
- [x] Verify the universal Mac ZIP after extraction. The full tour, 1080p streets and 28 turns with six CPU workers logged [two late frames in 50,258](performance/BENCHMARKS.md#january-1-2027--night-and-load-on-metal). Neither hitch repeated in its seven-room group. Keep the 87 ms library spike and the shared GPU run in future comparisons.
- [x] Record 42 walks on the original tracks and check the video. The package, viewer, video and raw timing reports are in `Builds/Lamplight/`. The diagnostic flag `-afterfall-engine-timer` restores the previous clock for a control.

## December 31 · Frame pacing and furniture

- [x] Batch small static casters per storey, preserve the window meshes and compare the combined indices and normals. Check the fit of bedding, curtain hems and kitchen cutouts and the effect of resting doors on their child transforms.
- [x] Add a real-time [camera rotation](TESTING.md#interior-camera-timings) to the same fourteen rooms. Separate those timings from the 30 Hz recordings.
- [x] Replayed the signed universal ZIP with the Editor closed at 100% scale. Recorded all [frame budgets](performance/BENCHMARKS.md#december-31-2026--interior-frame-times-on-metal), including loss of focus and misses. All fourteen focused room rotations had p99 below 16.67 ms. Isolated frames still exceeded it. Retest the first office and night settlement under load when changing the render path.
- [x] The local `Builds/Hearth/` contains the Mac ZIP, the before and after viewer, its 84 frames, the film and reports. The Mac player starts with a 120 FPS timer. Display sync and adaptive resolution are independent player settings. Check the actual settings before comparing against an older build.

## December 31 · Furnished interiors

- [x] Used the existing room, household and floor data to select and fit surface details, civic landmarks and guides based on the actual plan. The [survey](world/COVERAGE.md#interior-wall-survey-december-31) separates generated reservations from the player sample.
- [x] Verified immediate clearance at a lift arrival, the signed Mac build, 487 Play Mode cases, the 159-capture tour and the two [interior walks](TESTING.md#interior-walks-on-metal). Local package, recordings and comparison viewer are in `Builds/Homestead/`. Recheck the [measured limits](performance/BENCHMARKS.md#december-31-2026--furnished-interiors) when changing the room meshes.
- [x] Persisted the URP version saved by the graphical Editor after confirming that the material files were identical. The batch tests no longer trigger a material upgrade on each launch.

## December 31 · Mac Editor shutdown

- [x] Cleared all 24 Metal compiler warnings, enabled the debugger launch option for AFTERFALL on this Mac and verified an actual Hub launch on a test copy. For a new checkout use [the Hub instructions](TESTING.md#mac-editor-shutdown). GitHub marked Dependabot alert 1 fixed on the dependency change.
- [x] Traced and fixed the Mono thread notices in the pinned Apple silicon Editor. The two suites, two six-worker builds and two graphical cycles through Main.unity finished with zero notices. The local raw logs and counts are under `Builds/EditorExit/reports/`. See [the controls](performance/BENCHMARKS.md#december-31-2026--mac-editor-shutdown).
- [x] Verified the [graphical launcher and debugger behavior](TESTING.md#mac-editor-shutdown). The project launcher leaves the C# debugger listener off for that session. Recheck the native plug-in against Mono before a Unity upgrade.

## December 30 · Silo and macOS player

- [x] Reproduced the grip miss on each model, solved the wrist from the skinned arm and checked the fingers against the steel. Verified the climb and descent at three rates, on the ordinary clock and in two close views. See [the ladder tests](TESTING.md#silo-ladder).
- [x] Made the existing native player the standard Mac build. The package checks both architectures and its signature. The scene and tour commands reject Mono thread notices after shutdown. The negative control caught all 12 and the eight native runs had none.
- [x] Verified the extracted build on Metal, all 159 screenshots, the save directory and the five regional timings in focus. See [the measurements](performance/BENCHMARKS.md#december-30-2026--silo-grip-and-macos-shutdown). Local builds, motion and raw logs are under `Builds/Silo/`.

## December 30 · Second camera pass

The control for this pass is the previously delivered Mac build at `b20292e5`. Local recordings live under `Builds/Polish/`.

- [x] Measure both boots in the player camera on the first flight and both palms against the rail during the climb and the descent. Check the last 18 walking frames on either side of the landing.
- [x] Verified the close-up, axe, three weapon changes and both sets of nine recordings. The normal-clock apartment and combat scenes passed. The full Metal run passed 413 tests and the focused run passed 121 after adjusting the end of the lift. The 3,248 headless tests, lint and both compile checks passed.
- [x] Repeated both 21-walk surveys. Both office towers have four finishes. The library display and town hall sign fit their wall reservations. Replayed all three lift rides alone and after the lighting scene. Verified the door strike with all six runners. All 441 PlayMode tests on Metal passed.
- [x] Verified the extracted Mac application and the 159-capture standard tour. Repeated Ashford, Eastgate, Pinecrest and Northgate with full focus at fixed scale. Recorded all 1,558 frames of the final sample and the repeat variability in [benchmarks](performance/BENCHMARKS.md#final-tour-after-the-bedroom-door-fix). The local videos, app archives and reports live under `Builds/Polish/`.

## December 30 · Close camera review

Work in this section comes before section 5. Keep the four increments separate on main.

- [x] Record a control with the original presentation at `5ac69110` and the new capture harness. The nine 30 Hz reels per body and world coordinates are under `Builds/Astra/before/` on the build Mac.
- [x] Hands. Reviewed the four-way comparison in `Builds/Astra/hands.mp4` and the gallery. The full PlayMode run passed 327 cases before the final arm transition. The final focused run passed 77 including two new switching checks. Both compile checks, lint, 744 selected .NET tests and the apartment, carry and combat routes passed. See [measurements](performance/BENCHMARKS.md). The pistol raise is still fast. Include the switch and support hand in the weapon review.
- [x] Locomotion. The walking, obstacle, low stair camera and window comparisons are `steps`, `traverse`, `treads` and `sill` in the local viewer at `Builds/Astra/index.html`. The two principal routes passed the 30 mm limit on both bodies in 100 measured stances. Inspect the extra stair angle because the player camera loses sight of the feet on the landing. The apartment and window tours, 337 PlayMode cases with Metal, 264 headless cases, lint and both compile checks passed. See [measurements](performance/BENCHMARKS.md).
- [x] Actions and firearms. Reviewed `actions`, `work`, `weapons` and `load` on both survivors with the camera on each side of the reload. The video viewer has separate controls and the combined comparisons. The full Metal run passed 353 PlayMode cases before the last axe correction. The final focused run passed 18 cases including the two new axe checks. Lint, both compile checks, 481 headless cases and the apartment, combat and carry scenes passed. The rise into a strike is still fast. See [measurements](performance/BENCHMARKS.md).
- [x] Interiors. The two plan 6 surveys passed. Seed 20261107 passed all 150,304 collider casts, 98,824 room routes and 8,316 entrance sweeps. All 42 fixed-scale walks matched the control routes, eyes and distances. The 67.2-second comparison is in `Builds/Astra/rooms.mp4`. The [survey](world/COVERAGE.md) and [benchmarks](performance/BENCHMARKS.md) describe their scope.
- [x] Replay correction. Removed the reach back after the last stair post and spread the landing knee bend over the end of the swing. The repeated traversal measured a maximum 12.3 cm of palm travel per frame near the landings, down from 75.8 cm. The apartment scene, the six foot measurements, both compile checks, lint, 3,248 headless cases and all 381 Metal cases passed. Use `tools/check_motion.py` on both `traverse.csv` files to check for a recurrence.
- [x] Drawer correction. Replayed `actions,work,weapons,load` with both survivors in the signed Mac build. The moving face starts with the knob at the hand, and the knees and elbow take the pull. The 389 Metal cases, both compile checks and lint passed. The motion checker now rejects unresponsive input in addition to excessive travel.

The four blocks and two follow-up fixes passed lint and both C# compile checks. The verified totals for the round are 108 shader variants, 3,248 headless tests, 3,247 Unity EditMode cases and 389 PlayMode cases on Metal. The two explicit EditMode tests ran separately and passed on .NET. The standard tour at `04e88901` took 159 pictures with no errors or failed checks. Four region timing samples lost focus even on repeat. See the [limits](performance/BENCHMARKS.md). The review app, ZIP and local viewer are in `Builds/Astra/` on the build Mac. The input recordings use virtual keyboard and mouse devices, with scripted setups and some direct action triggers. A person still needs to judge controller feel in ordinary play. Resume section 4 for that review.

## Previous repair round

The five repair branches are integrated. Both desktop players built at `abee6e3b`. Both C# compile checks, all 108 shader passes, lint, 3,244 headless tests and 306 PlayMode tests passed. Unity EditMode passed 3,243 tests with two explicit skips. Both explicit tests passed separately under .NET. The initial 23 scene groups exposed six failed checks and two additional visible problems. All affected groups passed on repeat.

The repairs reached `main` at `319b90dd`. The two local review packages and 17 screenshots are in `Builds/review-abee6e3b/` on the build Mac. After the close camera work, resume the hands-on checks in section 4. The feature list in section 5 is a separate round.

## The plan

### 1. Finish the last wave of repairs

- [x] **Parked sedan.** The contact trace in the valley showed the player against `DoorCollider` while rounding its tip. The old route moved the sedan 82 cm on the repeat. Two corners keep the capsule clear. The tour now samples maximum displacement while approaching and searching (0.0 cm at 1600 × 900 on the first corrected run). The hand ended 28 cm short of the ideal point, inside the cabin.
- [x] **Ladder and palm.** Damp the correction of both folded arms and start the pull with forearm roll. Peak grip error across the last two meters was 55.2 mm in a diagnostic sweep. The door palm was 15° off at contact and 35° during the swing. The 60 mm and 40° limits are unchanged.
- [x] **Panes.** The street, shell and built room use `WindowLamps`. `WindowLampTests` compares bays, doors, shop hours and actual room fixtures in generated buildings at twelve times with six styles. `MainsTests` checks the district cuts and reload independently.
- [x] **Hands and words.** Added a route to the front of tall furniture, a hose and nozzle for filling cans, a fishing line and float, and a flame on ignition. Updated ATV and towing prompts, map labels, the belongings marker and tour cameras.
- [x] **Ground and things.** The terrain painter masks only the road carried by a bridge. Tests cover the region, its copy in the basin and the coast. Updated shorn sheep, smoke, sand, trunk trays, doorsteps, silo grating and trash cans. The haze persisted with bloom disabled and with the car lights off. Hiding tire particles removed it immediately. With the particles on it cleared three seconds after stopping. Kept the lighting settings.
- [x] **Shoes.** Removed the branded texture. All three models use plain leather at both detail levels. The exporter and manifest tests guard against its return. See [ASSET_LICENSES.md](ASSET_LICENSES.md).
- [x] **Code review.** Reviewed the house, bus and curb changes, including `1865480f` and `eceffef9`, and the interaction, terrain and window changes at integration. The vehicle tour now measures motion during the whole approach. The bridge tests count the copied region independently of streamed chunks.

### 2. See it in the game

- [x] **Player coverage.** Ran the valley tour, the complete set of 23 scene groups and both Unity suites. The initial 1,568 pictures at `546d5302` and the focused repeats are separate runs. Selecting the latest result for each group gives 1,575 pictures with zero failed checks and zero logged errors. No exception was found after those reports.
- [x] **Valley and region.** Both `546d5302` and the final macOS player at `abee6e3b` completed all 159 captures with zero failed checks and zero logged errors. The 25 previous failures did not recur. Verified the shelf, pump, match, fishing line, prize sheep, cabin, trunk, hood, tow, creative controls and Ashford crossing. The player kept focus in all nine timing windows.
- [x] **Interior and street checks.** Checked the first ten groups. The 40 approach shots cover six home windows and eight shop windows at five distances under four lighting conditions. The old Kesselmouth check found road paint at all 671 points. The crafting sequence reclaimed three planks.
- [x] **Windows, cars and driving.** Reviewed the blackout, restoration, damage, repair and driving sequences. The four driving views keep the steering wheel or handlebars clear of the HUD, including both steering limits. A day and night check covers the same avenue with sixty parked cars.
- [x] **First pass.** Inspected the changed views in all 23 groups. The six red checks were a warning and an impact in `buses`, visibility in `fire`, the cut edge in `nature`, the ambulance search in `fleet` and the last bus at Gullhaven in `evac`. The two additional problems were a settler waking in the side of a tent and a commuter landing under a parked hatchback in the rain after a clock jump.
- [x] **Follow-up checks.** At `955a97a6` the sound worker finished cleanly on exit, the bus struck the sedan with 4.5 s of warning and the cut log cleared the stump by 8 cm. At `abee6e3b` the settler and the infected stood clear of the tent, the car stayed level in the rain, both hands reached inside the ambulance and the last bus drove 25 m in 8.5 s at Gullhaven. The posed chest comparison passed in single and overlapping smoke clouds.
- [x] **Visual review.** Inspected the changed views in the 23 groups, the four rear views of the pickup and van and the 69 character pictures. The stretcher hid the hands in the ambulance close-up. The rig measurements confirmed their position. The wide view of all tools in hand was blank. See the [progress log](PROGRESS.md) for known limits.
- [x] **Frame times.** Recorded 44,712 focused frames in 49 windows across all eight requested scenes without concurrent builds or tests. See [benchmarks](performance/BENCHMARKS.md) for the comparison, the rainy boulevard hitch and the chase with 90 infected.

### 3. Publish and tidy up

- [x] Updated the test counts in the README and progress log. Pushed to `main` and checked [CI for the repairs](https://github.com/Ale-Newport/AfterFall/actions/runs/52590015192). Linux, Windows, lint and the dependency audit passed. GitHub canceled the [macOS job](https://github.com/Ale-Newport/AfterFall/actions/runs/52590015192/job/162728775636) before it acquired a runner. The same .NET test command passed locally on macOS.
- [x] Retired 72 merged local branches and their 16 worktrees after verifying ancestry against `origin/main`. Archived branch tips, builds and logs under `.claude/handover/history-20261229/`. Removed the two temporary verification worktrees. Kept the original `wave2u` comparison runs and left `claude/musing-austin-910c12` untouched.
- [x] Removed Pillow from the coast compiler and its environment. All three archived packets match byte for byte with the NumPy rasterizer. Run `tools/geography/coast/verify_packets.py` in the pinned environment when changing its masks.

### 4. What only a person can do

- [ ] Play it with mouse, keyboard and gamepad. Nobody has. The tour drives commands, not the controls.
- [ ] Listen to it. All sound is made by code and nobody has heard this state.
- [ ] Run the Windows build on a real PC.

### 5. The next round

In order of what a player would gain. Choose one, finish it, verify it, then the next.

1. **People who act.** Settlers who use windows and doors like anybody else, turn when they die of the infection, and drive; infected hunt the named people of the coast, and the survivor can save them; people are seen to board the last bus.
2. **Bodies in motion.** Infected step over or around bodies on the ground, bodies thrown by a car meet each other, fewer crossed arms in crowds.
3. **Traffic.** Level crossings, the 9 pairs of traffic lights that work against each other, the two lanes that end open, drivers who go round a fire in the street, shorter stopping distances, a tighter turn for buses.
4. **The land.** The zigzag of the coast line, rivers above their banks (about one place in a hundred), the bank over the decks of two farm bridges, world-made beds and camps that stand level on slopes.
5. **Houses.** Real rooms farther out than 17.5 m, the missing trim in the far mesh, old towers with more than one window per bay.
6. **Sound.** A V8 loop and a stream of fuel; then whatever listening shows.
7. **Settlement and industry.** Conveyors between storage and machines, a mechanic who repairs weapons, stages of construction on blueprints.
8. **A release**, once steps 1 to 4 are done.

Smaller things that are known and were left on purpose stand in the newest section of [PROGRESS.md](PROGRESS.md) under "Known and left".

## Commands

Run from a worktree. Long ones in the background; never two builds or test runs in one worktree, never change its files meanwhile.

```bash
export DOTNET_ROOT=/opt/homebrew/opt/dotnet/libexec
AFTERFALL_TEST_PARTS=4 tools/test.sh                      # headless suite; or with "ClassA|ClassB"
python3 tools/generate_meta.py --check
tools/run-unity-checks.sh build                           # also: editmode, playmode, tour, scene <a,b>
```

With `T=<main checkout>/.claude/handover/tools`:

```bash
$T/cc.sh player "$PWD"; $T/cc.sh editor "$PWD"            # compile checks without Unity
$T/lint.sh "$PWD"                                         # what the Lint job of the CI does
python3 $T/shaders/shaders.py "$PWD"                      # every shader pass; last good: 108, 0 errors
$T/full-check.sh "$PWD" x6 cars fleet buses               # build, these scene groups, valley tour, Unity suites
python3 $T/sheet3.py out.jpg 2 1300 /abs/a.png /abs/b.png # contact sheet; needs Pillow
```

`$T/slot.sh build <command>` and `$T/slot.sh unity <command>` line heavy work up when several people work at once.

Good to know: Unity rewrites `Assets/_Afterfall/Settings/*.asset` when it builds; restore them with `git checkout -- Assets/_Afterfall/Settings` and never commit that. Prefer a worktree of its own for Unity runs. Do not touch the owner's other projects or programs on the Mac.
