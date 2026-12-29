# Handover: where the work stands and what comes next

Updated December 29, 2026. Start with the first open item. Record new evidence here and in the progress log.

## The goal

Take AFTERFALL as far as it will go: production quality in the spirit of a big open-world game, for a survival game in the manner of Project Zomboid. Real, finished, verified features; no stubs. The owner writes and is answered in Spanish; the game, the code and these documents are in American English.

## Read first

1. `CLAUDE.md` in the main checkout (kept out of git): binding rules for architecture, code and commits. In short: finished and verified work goes straight to `main`, never force-push, no attribution to an AI anywhere, no secrets, no assets with an unclear license, never claim something was seen or tested in Unity when it was not.
2. The newest section of [PROGRESS.md](PROGRESS.md), then [ARCHITECTURE.md](ARCHITECTURE.md) and [TESTING.md](TESTING.md).
3. `.claude/handover/` in the main checkout (kept out of git): the findings, tasks, reports and tools this page names.

## Where the work stands

The five repair branches have been integrated. Both desktop players built at `abee6e3b`. The two explicit checks passed separately under .NET after the full Unity EditMode run passed 3,243 tests with two skips. The macOS player at `546d5302` passed the valley tour. All 23 scene groups ran. Six checks in five groups failed, and the pictures revealed two further problems. The focused repeats below cover the corrections. Both C# compile checks, all 108 shader passes, lint and all 3,244 headless tests passed.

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

- [ ] Build and run all scene groups, the valley tour and both Unity suites: `.claude/handover/tools/full-check.sh <worktree> <folder>`. About four hours on a quiet Mac with the screen unlocked; single groups can be named.
- [x] **Valley and region.** The clean macOS player at `546d5302` completed all 159 captures with zero failed checks and zero logged errors. The 25 previous failures did not recur. Verified the shelf, pump, match, fishing line, prize sheep, cabin, trunk, hood, tow, creative controls and Ashford crossing. The player kept focus in all nine timing windows.
- [x] **Interior and street checks.** Checked the first ten groups. The 40 approach shots cover six home windows and eight shop windows at five distances under four lighting conditions. The old Kesselmouth check found road paint at all 671 points. The crafting sequence reclaimed three planks.
- [x] **Windows, cars and driving.** Reviewed the blackout, restoration, damage, repair and driving sequences. The four driving views keep the steering wheel or handlebars clear of the HUD, including both steering limits. A day and night check covers the same avenue with sixty parked cars.
- [x] **First pass.** Inspected the changed views in all 23 groups. The six red checks were a warning and an impact in `buses`, visibility in `fire`, the cut edge in `nature`, the ambulance search in `fleet` and the last bus at Gullhaven in `evac`. The two additional problems were a settler waking in the side of a tent and a commuter landing under a parked hatchback in the rain after a clock jump.
- [ ] **Follow-up checks.** Repeat those scenes, the new rear light comparisons and the worked surfaces in the windowed player. Check the log past the last report line as well. A background sound was interrupted on exit after the first bus scene. The repeats of `sound` and `buses` at `955a97a6` passed with clean exits. All 306 PlayMode tests passed at `4170bc32`. The comparison at the edge of a smoke cloud showed a second visibility problem. The next pass checks the animated chest position. The cut end of the fallen tree cleared the stump by 8.0 cm. Verified the four rear views of the pickup and van and inspected the 69 character pictures. The wide view of all tools in hand was blank.
- [ ] Look at every picture of what changed. The reports (`.claude/handover/reports/*.json`, field `lookAt`) say which picture shows what. First: buses by night and their driver, windows and shutters near and far, streets of Kesselmouth in the old region, feet of infected and colonists near the camera, hands in trunk, hood and glovebox, light of a blast indoors, leaves before the camera, dyed suits, the last bus leaving at Gullhaven at dawn.
- [ ] Repair what is plain to a player, note the rest. No endless rounds: after this one, publish.
- [ ] Frame times on a quiet machine (streets, driving, city at night, atmosphere, outbreak, horde, facades on Low, evacuation at night), into [BENCHMARKS.md](performance/BENCHMARKS.md). The last figures are older than these repairs, which touch terrain painting, wet reflections, car paint and the light of explosions.

### 3. Publish and tidy up

- [ ] Correct the numbers of tests in the README and in PROGRESS, note the results there, push to `main` and look at the CI once.
- [ ] Remove the merged branches and their worktrees (`tail/*`, `last/*`, `fix6/*` to `fix9/*`, `final/*`, `work/*`, later `wip/*` and `integrate/*`). Leave `claude/musing-austin-910c12` alone. `Builds/wave1-review.app` and old pictures in `wave2u/Logs` can go too.
- [ ] Update Pillow in `tools/geography/coast/requirements.txt` when a patch is available. The [advisory](https://github.com/advisories/GHSA-rr9w-vmjp-9cg9) still listed no patched release on December 29. The coast compiler imports only `Image` and `ImageDraw` and does not call `ImageMath`.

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
