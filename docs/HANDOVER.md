# Handover: where the work stands and what comes next

Paused on December 29, 2026, in the middle of the repairs after the third round. This page is the plan: work through it from top to bottom, tick off what is done, and keep it up to date. "Continue" means: take the first open point below.

## The goal

Take AFTERFALL as far as it will go: production quality in the spirit of a big open-world game, for a survival game in the manner of Project Zomboid. Real, finished, verified features; no stubs. The owner writes and is answered in Spanish; the game, the code and these documents are in American English.

## Read first

1. `CLAUDE.md` in the main checkout (kept out of git): binding rules for architecture, code and commits. In short: finished and verified work goes straight to `main`, never force-push, no attribution to an AI anywhere, no secrets, no assets with an unclear license, never claim something was seen or tested in Unity when it was not.
2. The newest section of [PROGRESS.md](PROGRESS.md), then [ARCHITECTURE.md](ARCHITECTURE.md) and [TESTING.md](TESTING.md).
3. `.claude/handover/` in the main checkout (kept out of git): the findings, tasks, reports and tools this page names.

## Where the work stands

- `main` holds the three rounds, the repairs after them, and everything of the last wave that its authors had finished. `integrate/wave-3` (worktree `.claude/worktrees/wave2`) is the same state.
- Checks of exactly this state: see "What was checked" below. **Most repairs of December 29 have not been seen in the running game.** That is the most important open work.
- Five branches hold work that was stopped halfway. They are local, one commit `chore(wip)` each on top of finished commits, not compiled or tested in that form. Do not merge them as they are.

| Branch | Worktree | What is in it | State |
|---|---|---|---|
| `wip/panes` | `evac` | Lamps and panes of windows, near and far by one rule (`WindowLamps`), shop fronts, wet glass | Task mostly written, the player compile had just found a missing `using` in `Facades.cs`; nothing of it is in `main` |
| `wip/valleyland` | `wild` | No asphalt under a bridge's deck (`BridgeSpan`), threshold strip, silo deck, trash can | About half; sheep, smoke dome, sand grain and trunk tray not begun. Its base holds an earlier state of `last/roads` and `last/kerbside` |
| `wip/valleyhands` | `cars` | Step before the front of a tall shelf (own commit `7ef33be9`), fuel hose and jerrycan in the hand, fishing line, small flame | Shelf finished by its author, not read by a second person; the rest half written; words and minimap mark not begun |
| `wip/houses` | `citynight` | Second reader's touches to three files | Optional; the author's work is in `main` |
| `wip/bus` | `fight` | Second reader's touches to seven files | Optional; the author's work is in `main` |

## The plan

### 1. Finish the last wave of repairs

Each area has its task in `.claude/handover/tasks/<area>.md` and the findings in `.claude/handover/findings/<set>.json` (list `checked.real`, counted from 0; each has what, pictures, cause, repair). The causes were read in the code, the repairs were not tried. The tasks name temporary folders: read `S/look/v4/` as `.claude/handover/findings/` and `S/briefs/` as `.claude/handover/briefs/`. The pictures lie in `.claude/worktrees/wave2u/Logs/x4/`.

- [ ] **A parked car is pushed away.** Major, measured on December 29: while the survivor stands in the opening of the sedan's front door to reach the glovebox, the car moved 94 cm sideways, so the hands end 89 cm short. Likely cause, not proven: the door's `DoorCollider` or the body (`VehicleView.cs`, a dynamic rigidbody near the survivor) overlaps the character's capsule, which leaves 3 cm of air there (`CarReach.Opening`), and the physics push the car out. Find out which, keep a parked car still, and give the car a test that it stays where it is. To see it: the player with `-afterfall-tour <folder> -afterfall-tour-vehicle-parts`, two minutes; the report prints every place in the car's own space. The hands go there by `VehicleView.HoldWithin`, which could not be judged yet.
- [ ] **Two hair's breadths.** `LadderTests.OverTheLastRungs_TheHandsCloseRoundTheUprights_WithTheArmsNotFoldedUp` misses by 0.3 mm, the palm on the sedan's door stands at 40° where less than 40° is asked. Look at the pictures; repair the pose or the limit, whichever is wrong.
- [ ] **Panes** (`wip/panes`). Major: a lamp goes on in a window as one walks up to the house. The painted decision and the room's lamp must agree for every kind of building, at every hour, in a power cut and after loading, with a test over many houses.
- [ ] **Hands and words** (`wip/valleyhands`). Major: the forearm goes through the closed side of a tall shelf. Then can and nozzle at the pump, fishing line and float, a flame at the match, "get on/off" for the ATV, the place named twice under the minimap, the tow chain's wording, three prompts, the blue mark of one's belongings, two camera places of the tour.
- [ ] **Ground and things** (`wip/valleyland`). Major: the road painted down the gorge and into the river under the Ashford bridge, for every world version and in any order of chunks. Then the shorn sheep (legs, bow tie, collar, leash), the arc on top of a smoke cloud, the cut grain of sand on slopes, the trunk tray of the sedan family, the brick strip under apartment doors, the silo's grating, the lid of the trash can. The haze over one's own car at night has only a guessed cause: take one picture with the bloom off before changing anything.
- [ ] **A sports brand's logo on a shoe texture.** `shoes06_diffuse.png` shows a real logo; `survivor_m`, `colonist_f3` and `infected_m3` wear it. The rules forbid this. Paint it out or change the shoes, and record it in [ASSET_LICENSES.md](ASSET_LICENSES.md). Do this before any release.
- [ ] **Second reading.** Every other area was read critically by a second person. Still to be read: `last/houses`, `last/bus` (author's commits only), the two last commits of `last/kerbside` (`1865480f`, `eceffef9`) and everything finished from the three branches above.

For each: merge `integrate/wave-3` into the branch first, finish, run the headless checks below, then merge into `integrate/wave-3`.

### 2. See it in the game

- [ ] Build and run all scene groups, the valley tour and both Unity suites: `.claude/handover/tools/full-check.sh <worktree> <folder>`. About four hours on a quiet Mac with the screen unlocked; single groups can be named.
- [ ] The valley tour failed 25 checks on December 29. Nearly all came from one cause, a sack where the tour set furniture down, which then filled the backpack. That, the fridge without power and the line of keys are repaired; expect a clean run and look into whatever is left.
- [ ] Look at every picture of what changed. The reports (`.claude/handover/reports/*.json`, field `lookAt`) say which picture shows what. First: buses by night and their driver, windows and shutters near and far, streets of Kesselmouth in the old region, feet of infected and colonists near the camera, hands in trunk, hood and glovebox, light of a blast indoors, leaves before the camera, dyed suits, the last bus leaving at Gullhaven at dawn.
- [ ] Repair what is plain to a player, note the rest. No endless rounds: after this one, publish.
- [ ] Frame times on a quiet machine (streets, driving, city at night, atmosphere, outbreak, horde, facades on Low, evacuation at night), into [BENCHMARKS.md](performance/BENCHMARKS.md). The last figures are older than these repairs, which touch terrain painting, wet reflections, car paint and the light of explosions.

### 3. Publish and tidy up

- [ ] Correct the numbers of tests in the README and in PROGRESS, note the results there, push to `main` and look at the CI once.
- [ ] Remove the merged branches and their worktrees (`tail/*`, `last/*`, `fix6/*` to `fix9/*`, `final/*`, `work/*`, later `wip/*` and `integrate/*`). Leave `claude/musing-austin-910c12` alone. `Builds/wave1-review.app` and old pictures in `wave2u/Logs` can go too.
- [ ] Dependabot reports Pillow (up to 13.0.0, `ImageMath`) for `tools/geography/coast/requirements.txt`. The function is not used and there was no fixed version on December 29; raise the version when there is one.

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

## What was checked

The state at `d7d6959a` on December 29, on the Mac: compile checks for player and editor, 108 shader passes, the lint and 3,063 of 3,063 headless tests passed. The macOS player builds. In Unity 301 of 302 PlayMode tests passed; the one failure is a hand on a ladder 0.3 mm over its limit of 60 mm (`LadderTests.OverTheLastRungs…`). The short tour of the car at the gas station logged no error and failed two checks: the palm on the door at 40°, just at its limit, and the glovebox (a car that moves; first point of the plan). Unity's own EditMode run was stopped before its end and has no result for this state.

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
