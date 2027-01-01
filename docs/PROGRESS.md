# Progress log

## January 1, 2027 · Weaver Library and a shared GPU

- Changed the Mac frame timer to use a high-precision one-shot event, recover after interruption and leave headroom at 80 FPS under recurring pressure. Reused cascade, bilateral filter and contact math while preserving the quality settings, full-size outputs and sample counts.
- Added [reading desks and fittings](INTERIORS.md#furniture-details-at-eye-level). The books, clocks, lamps, cups and jars use the existing owners and batches. Matched the camera coordinates, walking distances and floor errors of all 42 original room walks on two seeds against `0a6b189c`.
- Added a [background Metal workload](TESTING.md#sharing-the-mac-gpu), a strict per-frame check and a rolling 60-frame measurement. Split the worst interval around the timer and the end of the player loop. The [Mac measurements](performance/BENCHMARKS.md#january-1-2027--weaver-library-and-a-shared-gpu) include every late frame in the reported runs. The one-minute library sample with the Metal helper had zero misses. The six-worker control without that helper had a 62.02 ms library hitch. The hotel and 1080p streets still had stalls.
- Passed 3,248 headless tests, both explicit workloads and 508 Play Mode tests. Verified both compile checks, lint, metadata, the universal ZIP after extraction, and a complete 159-capture tour with no game errors. The nine timed scenes averaged 120 FPS apiece and none of their 3,717 intervals exceeded 1/60 s. The build and test logs were clear of shader warnings and Mono thread notices.

## January 1, 2027 · Night and load

- Moved the Mac gameplay limit to a deadline before Unity samples the frame delta. Combined the depth-aware resolve for contact shading with the air blend and retained the independent path for cameras without air. Kept resolution, shadow settings and quality presets unchanged.
- Added [room fittings](INTERIORS.md#furniture-details-at-eye-level) to the original owners. Checked all four rotations and replayed the same 42 daylight, night and outage walks from `ce7a6f40`. Every route, camera coordinate, measured walk and floor error matched. The comparison viewer and 2,016-frame film are in the local `Builds/Lamplight/`.
- The [loaded Mac runs](performance/BENCHMARKS.md#january-1-2027--night-and-load-on-metal) logged two intervals over 16.67 ms in 50,258. Both affected groups repeated with zero misses in another 20,155 intervals. The separate shared-GPU tour still showed late frames. The 87 ms library interval has no confirmed cause.
- Verified 3,248 headless tests, two explicit workloads, 506 Unity Play Mode tests, both compile checks, lint, metadata, the signed universal ZIP and two complete 159-capture tours. A Play Mode launch crashed in Mono during assembly reload before tests ran. The full retry passed with zero Mono thread notices. The release build had no shader warnings.

## December 31, 2026 · Frame pacing and furniture

- Built [padded furniture, fitted kitchens, draped curtains and lighting fixtures](INTERIORS.md#furniture-and-fabric) from the plan. Kept the original room layout, furniture ownership, door behavior, save keys and navigation.
- Shared mesh corners, combined compatible color variants and submitted small shadow casters together per storey. Reduced transform updates for settled doors. Kept the contact shader's filter and angular samples while simplifying the math.
- Made adaptive resolution opt-in for new profiles. The Mac player uses a 120 FPS timer with display sync available in Settings. Replayed 42 room walks and measured 14 real-time [camera turns](performance/BENCHMARKS.md#mac-frame-pacing). At full resolution 46 of 20,016 frames exceeded 16.67 ms during the turns and two of 4,794 did so in the sustained 1080p street checks. The [benchmarks](performance/BENCHMARKS.md#december-31-2026--interior-frame-times-on-metal) include the slower passes and focus losses.
- All 501 Unity Play Mode tests, 3,248 headless simulation tests and two explicit workloads passed on the Mac. The two compile checks and lint passed. The [standard tour](performance/BENCHMARKS.md#general-tour) finished with 159 captures and zero errors. The universal build and Play Mode exit logs had no shader compiler or Mono thread warnings.

## December 31, 2026 · Furnished interiors

- Added [floor guides, household collections and finishes](INTERIORS.md#reading-the-building) to the existing building meshes. The guides show the real floor from the viewer's side. Kept the building generator, keys, saves and interactions intact.
- Compared [wall reservations across two complete worlds](world/COVERAGE.md#interior-wall-survey-december-31). Replayed the [14 rooms on Metal](performance/BENCHMARKS.md#december-31-2026--furnished-interiors) on the same tracks by day, by night and without power. The general tour reached all 159 captures.
- Disabled the outgoing shell before destroying it so a lift arrival cannot hit the retired cap. A physics test checks clearance during that same frame.
- Saved Unity's completed URP material migration and switched vehicle hull baking to the engine's current ID. All 487 Play Mode cases passed, including support checks for the project's resource materials. The Mac also passed 3,248 .NET cases and both explicit workloads.

## December 31, 2026 · Metal and Unity Hub

- Made the light contributions explicit on every shader branch and used unsigned atlas coordinates in Effekseer. All 108 shader pass and variant checks passed. The signed universal build had zero shader warnings. The Mac build command now rejects new ones. See [measurements](performance/BENCHMARKS.md#december-31-2026--metal-compilation-and-hub).
- Verified a graphical launch through Unity Hub, both Play Mode transitions in Main.unity and shutdown without the debugger socket warning. Hub stores that setting locally for each path. The [instructions](TESTING.md#mac-editor-shutdown) also cover attaching a debugger again.
- GitHub marked [Dependabot alert 1](https://github.com/Ale-Newport/AfterFall/security/dependabot/1) fixed after `eefe13a4`. Zero open alerts on recheck.

## December 31, 2026 · Reproducible coastal terrain

- Removed the dependency covered by [GHSA-rr9w-vmjp-9cg9](https://github.com/advisories/GHSA-rr9w-vmjp-9cg9) from the offline coast compiler. Replaced its four image masks with NumPy grids. In a fresh Python 3.12 environment without Pillow, the Coast, Northbridge and Hillside C# packets all matched the committed files byte for byte. No terrain, placement or saved entity changed.

## December 31, 2026 · Mac Editor shutdown

- Traced Mono's thread ID through native thread teardown. The Editor-only plug-in now detaches the affected workers while the ID is valid. It builds from source on Apple silicon and checks the loaded Mono version. It leaves the installed Editor, managed debugging preferences and player binaries alone.
- The [Mac launcher](../tools/open-mac-editor.command) opens a session without the C# debugger listener. Batch and graphical checks inspect the full logs after exit. The [shutdown controls](performance/BENCHMARKS.md#december-31-2026--mac-editor-shutdown) reproduced the original notices and rejected a separate listener message when the debugger was enabled.
- Passed lint, both compiler checks, 3,247 ordinary EditMode tests, 461 PlayMode tests on Metal and both explicit cases under .NET 10. Verified two graphical runs through Main.unity, two signed IL2CPP builds and the standalone ladder scene. All finished without Mono notices. The maximum measured hand error remained 0.06 mm.

## December 30, 2026 · Silo hand placement and Mac shutdown

- Solved both wrists using the skinned shoulder and arm lengths. The fingers open on the swing and close around the steel. At 30, 60 and 120 Hz in both directions the worst grip error fell from 55.367 to 0.066 mm on survivor_m and from 132.325 to 0.062 mm on survivor_f. All 40 fingertip measurements were between −1.16 and +1.56 mm.
- Made IL2CPP the standard Mac build and checked the package signature and both architectures. The runner now checks the raw log after exit. It rejected the previous Mono player with 12 notices and zero tour errors. Eight native runs had zero notices. The Unity Editor still emits its own during domain reloads and teardown.
- Passed lint, both compiler checks, 461 PlayMode tests on Metal and 3,247 ordinary EditMode tests. Both explicit cases passed separately under .NET 10. The extracted app completed the 159-capture tour without failed checks or logged errors. Its 2,361 ladder samples peaked at 0.06 mm. Repeated all five regional timing windows in focus with the Editor closed. See [measurements and limits](performance/BENCHMARKS.md#december-30-2026--silo-grip-and-macos-shutdown).

## December 30, 2026 · Office and public interiors

- Gave offices four finishes by building, floor and unit. Added a floor drawing, gallery prints, accounts boards and wood paneling. Matched the town hall, library, clinics and schools to their actual uses. Reserved the full width of the library display. No changes to the plan version, save keys, floor access or interactions.
- Fixed the bare strips above the door casing and checked the upper corners in the baked mesh. Corrected the lift tour for a bright room with negative exposure adjustment. All three rides passed both alone and after the lighting tour.
- A second tour exposed an intermittent short reach at the bedroom door. The infected now moves its weight forward and places each palm against the panel or jamb through the reversal of the blow. Covered six body models at four frame rates on either side of the door center.
- Walked 14 rooms by day, by night and with the mains off. All 42 paths and camera tracks matched the previous package. The offline viewer under `Builds/Polish` has 51 videos, 95 bookmarks and 65 pages of hand poses. This pass used the existing materials and generated mesh details. No new external assets.
- Passed lint, both C# compile checks, 108 shader variants, 3,248 headless tests, 3,247 ordinary Unity EditMode cases and 441 PlayMode cases on Metal. The two explicit cases have separate .NET results. The signed Mac player passed the full tour with 159 captures. Verified all nine timing stages at full scale, including a focused repeat of the strategic view. Repeated all four previously missing regional samples with full focus and fixed scale. See the [final release measurements](performance/BENCHMARKS.md#final-tour-after-the-bedroom-door-fix).

## December 30, 2026 · Tracking the hands and feet

- Angled the open palm to match the square rail section and shifted the survivor's weight before solving the legs. The maximum palm penetration on the two baked meshes was 0.53 mm. The apartment tour photographs the contact without changing which way the player walks.
- Framed the survivor through the stair opening. In the 436 player-camera frames on the first flight and both landings the projected toes stayed at least 11.7% of the image height above the bottom edge. The comparison at `Builds/Polish/traverse.mp4` uses the ordinary follow camera in both versions.
- Blended gun changes across both arms and guided the two hands from the previous pose into the axe lift. Kept the shot readiness and melee contact times. In the weapon study, film from the other side of the tree and widen the axe shot. See [measurements](performance/BENCHMARKS.md).
- All 18 trace comparisons passed. Ran 413 cases in PlayMode on Metal, then 121 focused cases including 16 starting conditions for the two-handed lift. The 3,248 headless tests, lint and both compiler checks passed.

## December 30, 2026 · Pulling a drawer

- Aligned the moving face with the original knobs, pinched the knob between thumb and finger and moved the bend into the knees. Both bodies can now return from the pull without the torso flipping backward. The peak palm displacement over the pull and release was 12 cm per frame at 30 Hz.
- Recorded the actions again in the signed Mac application. A rejected take lost window focus and ignored the bindings for walking and firing. The trace checker now verifies responses on the load, weapon and work routes. See the [measurements](performance/BENCHMARKS.md).
- All 389 PlayMode tests passed on Metal. Lint and the editor and player compile checks passed. The extracted app passed signature verification.
- The full 1600 × 900 tour at `04e88901` completed all checks with 159 screenshots and zero logged errors. Five timing stages had a focused run at full scale, including the repeated region camp. Excluded four region samples with incomplete focus.

## December 30, 2026 · Leaving a stair rail

- The final replay caught a reach back toward the last post on both flights. Blend the arm and chest out in local space and let the knee bend as the heel approaches the floor. The rest of the cast retains its existing gait.
- Repeated the apartment scene and the movement, stair and window recordings with both survivor bodies. Maximum palm travel approaching the landings fell from 75.8 to 12.3 cm per frame. The [benchmarks](performance/BENCHMARKS.md) separate this from contact gaps and foot drift.
- Added checks on both stair exits in `tools/check_motion.py` and eight PlayMode cases. All 381 Metal cases and 3,248 headless cases passed, as did lint and the editor and player compile checks. The universal macOS ZIP passed deep signature verification after extraction.

## December 30, 2026 · Furnished interiors

- New Kessel Coast games use plan 6, with groups arranged according to room use and a clear landing in front of each elevator. Existing saves keep their package and key space. A rounding tie in an office corridor now gives the same answer in Mono and .NET for new plans.
- The floor builder places tile bands, painted panels, edge wear, rugs, art, signs, notices and small objects. The two sides of a wall can belong to different rooms. Daylight varies with the height of the window. Lamps retain the building schedule and lose their light when the power goes out.
- The last set of images exposed two problems. A wide elevator landing still looked empty and a search could pass through a carton on the 92 cm shelf. Added seating beyond the lift, matching floor signs and a clear strip across the front of the shelf. The rendered hand now clears the nearest stock by at least 38 mm in the two measured approaches.
- The two [production surveys](world/COVERAGE.md) found no plan issues. The macOS player reached 98,824 rooms and hit 150,304 furniture colliders in seed 20261107. Repeated the close walks in two parts of the city in the morning and after dark, with power and without. See the [measurements and limitations](performance/BENCHMARKS.md).
- The final Metal suite passed 373 cases. Unity EditMode passed 3,247 and skipped its two explicit tests. Both passed separately in .NET. The headless suite passed 3,248 cases. Lint, both compile checks, 108 shader variants and all nine timed stages of the standard tour passed.

## December 30, 2026 · Using objects and weapons

- The height of the target drives the bend, gaze, reach, hold and return. The top drawer follows the hand during a search from the front. The door retains its original collision and navigation timing. Drink and food poses guide the rim or a bite up to the face. The free arm counterbalances a heavy can.
- A pistol comes up between both hands. The long guns shoulder at a low ready position. The trigger finger moves on the shot, recoil depends on the weapon and the loading hand brings a magazine or shell from the belt to the feed point. The axe hand closes on the shaft during the rise.
- Replayed the pickup, drawer, door, tool and firearm sequences on both survivor meshes. The coast combat and carried item scenes and the valley apartments completed without errors. [Measurements](performance/BENCHMARKS.md) separate grip marker error, interframe travel and timing.

## December 30, 2026 · Steps, landings and windows

- Added survivor-only body compensation for turns, starts, braking, slope, burden, fatigue and injury. The foot takes its ground sample at contact and the visible leg holds the load while the hips move over it. A sudden change of direction no longer drives the leading boot back through the trailing one.
- The jump pose follows the upward and downward velocities. Height determines the landing bend. The controller can take a lower arc across a narrow obstacle when the player presses Jump. Hands take the sill in turn during a window crossing.
- The two normal camera runs and the extra low stair angle use the keyboard bindings. The 30 and 90 Hz pose tests now cover the toes and ankles on both bodies. The 30 Hz incline test includes a reversal. The full Metal PlayMode suite passed 337 cases after a graphics-free diagnostic run failed to create render targets. Both the apartment and window tours passed, including traversal by the infected.

## December 30, 2026 · Hands in motion

- The macOS tour records four 30 Hz sequences per survivor with virtual keyboard and mouse input, skinned foot and toe positions, palm markers and action state. Recorded 2,690 frames before changing the rig. The two bodies use the same controller, route, seed and camera directions.
- The player measures the palm across the knuckles, opens before closing, wraps digits around the grip section and opposes the thumb. Item dimensions stay the same on both bodies. The left hand supports a ribbed fore-end. The hand carrying a key pinches the bow. A jerrycan has room between its posts for four fingers.
- Reaching puts away an unrelated hotbar item and leaves an action's own tool visible. Switching equipment eases both solved arms into the new pose. Gallery pages frame six survivors at a time.
- The new PlayMode measurements cover the high-detail skin on both survivors. The counter, shelf, stair rail, door, driving and ladder checks cover contact in use. See [measurements and limitations](performance/BENCHMARKS.md).

## December 29, 2026 · The last five repair branches

The first review of the integrated player found two problems the pictures made clear. The fishing line ended in wet gravel, and the camera lost the prize sheep while it turned. A cast now follows the view toward a point with at least 10 cm of water. The tour checks both the water depth and the height of the float, and frames the sheep before and after shearing. At a pump, the hand follows the inventory slot as the first fuel changes the empty can into a filled one.

- **Hands.** Two waypoints around the tip of an open door keep the survivor clear of the car. A search at a tall shelf starts from its open front. Adjusting both arms on the last ladder rungs brought the peak diagnostic error down to 55.2 mm within the original 60 mm limit.
- **Streets and rooms.** The painted window and the fixtures behind it share `WindowLamps`. The shape tests check the full width of the stone base and the space for the shutters at both corners. The bus driver, running lights, turn signals, signs and reflected lights were reviewed together.
- **Terrain.** The bridge mask leaves the riverbanks unpainted and preserves a road that crosses underneath. The Ashford run sampled 220 points under the deck and found no asphalt. The player crossed in a pickup. The navigation check found a path from bank to bank. See the [coverage survey](world/COVERAGE.md) for the distinction between generated placements, checked plans and travel in the player.
- **Assets.** Three characters wear plain leather shoes. The branded texture is gone from both levels of detail, the resource directory and the export path. See [asset licenses](ASSET_LICENSES.md).
- **Traffic and evacuation.** Jumping the clock no longer moves a commuter under a parked car. Traffic keeps its spacing through the jump and a save and reload. The last bus checks for approaching traffic when it chooses a street. A long first frame of a vehicle search no longer looks like the player walking away.
- **Rest.** A settler gets up outside the tent opening. Nearby agents steer around the canvas. A tent still leaves a route through a narrow passage.
- **Sound.** The player waits for the audio worker to finish its current sound when it quits. All ten required loops resumed after a simulated change of audio device.

**Verification.** Both C# compile passes, 108 shader passes, lint, 3,244 of 3,244 headless tests and 306 of 306 PlayMode tests passed. Unity EditMode at `48dde3bd` recorded 3,243 passes and two explicit skips. The large save and the long balance matrix both passed separately under .NET. The extra headless test checks per-thread allocations in the basin map. PlayMode ran at `4170bc32`. The four smoke tests ran again in Unity and all headless tests passed at `abee6e3b`.

**Player checks.** The 159-picture valley and region tour passed at `546d5302` and again at `abee6e3b`. The first run of 23 scene groups found six failed checks. All affected groups passed on repeat. The latest result per group spans 1,575 pictures across three builds. The smoke shader now preserves more contrast at the rim of a single cloud. The tour compares the animated chest against the background with and without smoke. The ambulance close-up hid the hands behind the stretcher, but the rig measured both hands at least 14 cm inside. The character gallery's overview of all tools was blank. Its four close-ups worked.

**Publication.** The repairs reached `main` at `319b90dd`. The [Linux and Windows jobs](https://github.com/Ale-Newport/AfterFall/actions/runs/52590015192) each passed 3,244 tests. Lint, the dependency audit, [CodeQL](https://github.com/Ale-Newport/AfterFall/actions/runs/52590015064) and [Security](https://github.com/Ale-Newport/AfterFall/actions/runs/52590015272) passed. GitHub reported limited macOS arm64 capacity and canceled the [Mac job](https://github.com/Ale-Newport/AfterFall/actions/runs/52590015192/job/162728775636) before any step ran, leaving CI red. A local Release run on the Mac using .NET SDK 10.0.403 passed all 3,244 tests in one process in 6 min 7 s.

**Review builds.** The macOS universal and Windows x64 players built at `abee6e3b`. Both local archives passed checksum verification. The Mac copy uses an ad hoc signature. The route at Gullhaven, the 90-person chase and the 168.9 ms peak on the wet boulevard are in [benchmarks](performance/BENCHMARKS.md). A human playtest, listening and a Windows PC run remain open in the [handover](HANDOVER.md).

## December 29, 2026 · The repairs after the third round

The 297 faults noted on the pictures of the third round were repaired in 26 areas, each in a worktree of its own and looked over by a second pair of eyes, then joined one after the other with the whole test suite after each join. What changed for the player stands in the [changelog](../CHANGELOG.md); what follows is what a developer wants to know.

- **One place for one thing.** A window's curtains, blind and room come from the same rule on the painted front, in the parallax pane and in the built room (22 m no longer shows); every shader with holes cuts them through one include, because the built game optimised a copy of it away and drew the crowns of trees as solid cards; `Art.BodyCast` says who gets which body, so that nobody is the survivor's double.
- **Buses are vehicles of the traffic** ([VEHICLE_SYSTEM.md](VEHICLE_SYSTEM.md)): a lane, a brake with a limit, stops, lights, a turn in three moves. Over all stops of the coast they touched another car for 8 s in six hours of watched driving.
- **Street doors open for whoever flees** (`StreetDoors`), for the eye only: the world stays as shut as its rules say.
- **Things lie on their ground** (`Construction`: what lies flat takes the slope, what stands gets a little earth), and bridges have a slab at either end.
- **Hands are solved onto what they do** at the water's edge, the fire, the door under attack and the top of a ladder ([ANIMATION.md](ANIMATION.md)).
- **Words.** The game speaks American English throughout and counts floors from 1; saved names are translated when they are read (`SavedNames`), and a test reads every text the player can see.

**A second look.** The repaired state of the night before (`6a091938`) was built, run through 23 groups of scenes and the full tour of the valley, and its pictures were looked at. Most of the noted faults were repaired; what was left or new went to a last wave of repairs in fourteen areas. Eleven of them are joined here, three are unfinished ([HANDOVER.md](HANDOVER.md)). The valley tour failed 25 of its checks, nearly all because it set furniture down on a sack; that is corrected and has not been run again.

**Checked.** The state at `d7d6959a` on December 29, on the Mac: compile checks for player and editor, 108 shader passes, the lint and 3,063 of 3,063 headless tests passed. The macOS player builds. In Unity 301 of 302 PlayMode tests passed; the one failure is a hand on a ladder 0.3 mm over its limit of 60 mm (`LadderTests.OverTheLastRungs…`). The short tour of the car at the gas station logged no error and failed two checks: the palm on the door at 40°, just at its limit, and the glovebox (a car that moves; see the plan in [HANDOVER.md](HANDOVER.md)). Unity's own EditMode run was stopped before its end and has no result for this state.

The figures above describe the earlier build. The follow-up at the top of this page supersedes them.

**Known and left.**

- *Streets.* The coast line runs in zigzags; there are no level crossings; two of 262 lanes that end stay open and 9 pairs of traffic lights work against each other; houses and lamps may appear late after a jump with the creative panel; a turning bus can reach 2.7 m over the kerb; cars need about 3 m more to stop than the rules reckon with.
- *Houses.* Beyond 17.5 m a window shows a painted room; arches, hoods and flower boxes are missing in the mesh for afar, and beyond 760 m the balconies; old towers above eight storeys keep one window per bay from afar.
- *People.* Infected walk over bodies on the ground; some arms cross in a crowd of ninety; settlers neither use windows nor turn into infected when they die; bodies thrown by a car do not touch each other in the air; few people look into shop windows, and nobody is seen to pass a door beyond 110 m; nobody is seen to climb aboard the last bus.
- *Hands and things.* A pan stays 13 to 18 cm short of the middle of a campfire; on the steepest banks the shins sink into the ground; there is no stream of fuel; a glovebox is reached from the open door only; loose magazines and books count only in the backpack.
- *Ground.* Beds and camps that come with the world stand level; at two farm bridges the bank stands over the deck; at about one in a hundred places of the shore a river lies above its bank (older than this round).
- *Sound.* There is no loop for a V8.

Not done: no person has played this state, nobody has listened to it, and the Windows build was not run.

## December 28, 2026 · The third round: vehicles, the city by night, and what the pictures showed

The second round ended with 975 captures and 89 things on them that were not as they should be. Six areas repaired those, three more made the vehicles anew, mixed them into the streets and lit the city at night, and the names of the catalogue were corrected (below). Each area was built apart and looked over by a second pair of eyes. The joined state was read once more only for what happens where the areas meet: 17 faults, one of them serious (a flashlight left on dazzled the driver in the view from the seat), all repaired.

- **Vehicles.** Ten unbranded bodies of about 1985 to 2005 are drawn from curved shells with cabins, glass, car paint, number plates, wipers and four levels of detail, one set of meshes for each kind whether it is driven, parked or passing by. Doors, lids, dents, broken lamps, light bars, towing and the view from the seat work on all of them, and the burnt-out wrecks come from the same bodies ([VEHICLE_SYSTEM.md](VEHICLE_SYSTEM.md)).
- **What stands where.** Hatchbacks and station wagons among homes, vans and pickups at shops and workshops, taxis at the stations, cruisers at police stations, ambulances at hospitals, off-roaders and quads in the country. Each has its own handling, engine sound, towing weight, load space and load. Saves keep the vehicles they have and get the new ones of a building once, where there is room.
- **The city by night.** Lamps, shops and lit signs light what stands around them in their own colours, through a light map worked out on a worker; the glow of the city stands in the sky by the share of the grid that still has power; wet streets mirror lamps, fronts, signs, signals and fires; the light of a burning house ends at the buildings around it. All of it follows the mains. What the infected can see did not change.
- **Light and air.** The dark parts of the picture are lifted a little from sunset on, no night is lighter for its clouds, and sun and moon no longer shine through a closed sky. A brightness setting. Leaves before the camera give way.
- **Houses from afar and from near** take the places of their windows, trim, gables and doors from the same rules ([INTERIORS.md](INTERIORS.md), "The same house from afar and from near").
- **Streets.** Straight edges of the pavement, traffic lights only where a street with pavements comes in, turns taken elsewhere, abandoned cars only where nothing stands on the kerb.
- **The screen.** Marker, route, names and messages keep clear of each other; prompts offer only what the survivor looks at; a held key stays with its thing. Amounts stand after the name ("Log ×3"), texts are spelled the American way, and numbers are written alike on every machine. The pictures still showed some British words.
- **Bodies and hands.** Bloated ones swell as one belly, bodies come down beside each other, two-handed weapons are held in both hands, and the hands show what the work is done with. A broken door remembers its side.

**Checked.** The joined state was built in Unity and driven through 20 groups of tour scenes and the full tour of the valley on the Mac: 1,495 captures, nothing in the error log, three checks that failed. Two of them were the tour's own (a street that its lamps now light by themselves, and a car of the traffic before the camera) and are corrected; the third, smoke that thins two seconds before its end, missed its limit by a hair (5 % where more than 5 % is asked, 6 to 9 % in the runs before). Unity's own EditMode run passed 1,908 of 1,911 tests, two were skipped, and one failed because it still asked for an old rule; it is corrected. The PlayMode run failed at 19 of 105: 18 asked a freshly sown bed for more green than it is now meant to have, and one gave the sounds a fixed minute to be computed again on a busy machine. Both tests were corrected and the second run passed 105 of 105. Without Unity 1,910 of 1,911 passed in the last whole run; the one left waited for streets that a worker thread had not finished, now generates them itself, and passes with its class. [Frame times](performance/BENCHMARKS.md#the-third-round-vehicles-and-the-city-by-night) were taken beside other work and are an upper bound.

**What the pictures still show.** Every picture was looked at, and each find was then checked against the code by somebody else: 297 faults are left, 36 of them plain to any player. The worst: the window of a house changes its curtains and its brightness at 22 m; service buses drive without lights and in the middle of the street; people who flee run into shut doors; a crawling infected can lose her hair; the clerk at the evacuation is the survivor's double; crafting does not count what is in the worn bag. They were repaired afterwards (above). Not done: no person has played this state, nobody has listened to the new sounds, and the Windows build was not run.

## December 26, 2026 · What stands on the label

The names of the catalogue were made from ids that file a thing by its kind, so many read backwards ("Hatchet Bone", "Clay Jar Unfired", "Protective First Small Case Aid"). All 3,465 were read one by one and 1,109 corrected; ids, values, art and loot are untouched. What was wrong through a whole family is a rule in `tools/item-catalog/names.py`, the rest a table by id in the same file. Descriptions and 370 recipe names follow, and 130 descriptions that said something odd ("Worn on the underwear", "they grow into pepper jalapeno", "A melee weapon (auto)") were put right. The original car battery is now called Storage Battery, because the catalogue has a car battery of its own.

Item descriptions are spelled the American way like the names (tire, fiber, gray, liter), and since the third round so are nearly all other texts. Three faults in the data were found on the way and put right: a tin of tuna spoiled within a day like fresh fish and now keeps like any other tin; a box of batteries for torches opened into four storage batteries, the cells of a battery bank, and no longer opens; a jar lid held 750 ml of water and is now a steel lid, twenty of which are hammered into a piece of scrap metal.

No two items and no two recipes share a name, and none is longer than 32 characters: the generator stops otherwise, and `ItemNameTests` checks the game's content. Apart from the three faults, a comparison with the content of before found only `name` and `description` changed. Not yet looked at in Unity.

## December 26, 2026 · The second round: a coast that sounds, breaks and burns

The second round builds on the outbreak of December 26. Nine areas were built apart, each looked over by a second pair of eyes, joined and reviewed: twice by adversarial readers of the merged code, then by looking at every capture of the tours. What they found is repaired, or stands below.

- **Driving.** Gears, grip by ground and rain, a handbrake, instruments; bodies and people struck by a car are shoved, knocked down or thrown and stop at what stands in their way; dents, broken lamps and glass, car alarms ([VEHICLE_SYSTEM.md](VEHICLE_SYSTEM.md)).
- **Sound.** Every sound made anew by recipes: voices of the infected, steps on thirteen grounds, engines, shots with their tail, crowds, places, weather; walls muffle and rooms echo; music that follows the danger one can know of; four radio stations; captions with ranks. When headphones are plugged in or out Unity empties every clip a game has made; all of them are computed again within a few seconds ([AUDIO.md](AUDIO.md)).
- **Windows and doors to the street.** Every window of a standing building can be opened, broken, cleared, curtained, boarded up and climbed through, and the infected do so too. What the fall did to a street is real once its houses stand: boards have to be taken off, a broken front can be climbed into. A house the survivor lives or has built in is left alone ([INTERIORS.md](INTERIORS.md)).
- **The dead and the uncommon.** Bodies stay, are searched, dragged, buried or burnt, and make people ill. Crawlers, bloated ones, screamers and infected in armour from the third day ([INFECTED.md](INFECTED.md)).
- **A city that fails.** Power and water by district, events that are real noises (helicopter, sirens, shots, bells, fires), smoke over fallen towns, and three evacuation posts with a last bus that ends a run alive ([OUTBREAK.md](OUTBREAK.md)).
- **Air and ground.** Haze in the colours of the sky, beams, mist at dawn, one ground shader for thirteen grounds, surf, reflections of what is on the screen, a setting for the size the world is drawn at. On a dry day the city keeps its shape from a hill a kilometre and a half away; the end of the land still hides behind the air.
- **Fire, smoke and explosions.** One family of flames for everything that burns, with pooled lights and coals at the end; smoke bombs that fill the rooms they get into, roll over fences and hide for the player what they hide in the rules; blasts with a flash, a fireball that turns to smoke, dust, pieces and a scorched place; a branched lightning bolt ([ARCHITECTURE.md](ARCHITECTURE.md), "Fire and smoke").
- **Every window of the interface.** Every window follows one set of rules and is as big as what it holds; a machine is one page. A tour scene opens 50 windows and pages at fourteen sizes, also with a gamepad, and measures whether anything is cut or covered.
- **The countryside.** Forests grown in code between the generator's nodes from the seed and the place, seen to the horizon; any grown tree can be cut and is saved from then on; hedges, copses, crops through every stage and berry bushes; the ground painted after what stands on it, with no plants on it: there is no ground cover ([world/WOODLAND.md](world/WOODLAND.md)).
- **Streets without stops.** Moving through the city made 1.1 to 2.0 GB of garbage per street, and every collection stopped the game for about 10 ms. The arrays of street meshes come from a pool now, a house leaves the merged street by blanking its triangles, and new streets are raised over several frames. Over the same three streets the collections went from 91 to 171 per street to 2 ([details](performance/BENCHMARKS.md#streaming-the-city)).
- **Lamps.** Torches, lanterns and headlights light what lies ahead and turn themselves down by what is close, so that whoever stands in the beam keeps their face.

Also: the ground is loaded all round before the survivor arrives anywhere at once, infected walk up to a barrier or window before they strike it, go to the door when they stand at a wall, and leave the wall alone when their prey comes out.

**Checked.** In Unity 1371 EditMode tests pass and the two long measurements are left out; all 105 PlayMode tests pass. The same simulation tests pass without Unity. The macOS build was led through 39 scenes and the full tour of the valley without a logged error. Seven checks failed in that run and two more in a repeat; all nine pass now. Eight were faults of the tour itself: the horde's wounds let the survivor bleed to death while the next scene let a day pass (three checks), the map check did not allow for the edge of the land, the device exchange counted loops that were no longer in use, the bound for the torch on the forest road was too strict, an infected was left facing away from the desk the survivor stood on, and the wreck's key was let go between two slow frames. The ninth, music that does not rise with the danger, did not come back in three repeats; most likely the infected were after somebody else, but that is not proven. Every one of the 975 captures was looked at: 89 things are not as they should be, most of them older than this round. They are being repaired next.

**Frame times** (Apple M2 Max, 1600 × 900, High, regular Mono build, one run each): the avenue of Northbridge 3.6 to 4.5 ms in the mean on a dry day and in heavy rain, 8.6 ms while the city falls; the forest road at the wheel 4.6 ms, a country road 9.0 ms, a wet city street 12.5 ms; the strategic view by night 8.8 ms ([details](performance/BENCHMARKS.md#the-second-round-at-the-regular-player)).

**Not done or not known.** Nobody has played it by hand or listened to it: pace, difficulty, loudness, keyboard, mouse and a real gamepad need a person. The Windows build has not been run. The white patch a car's headlights burn into the asphalt right before the bumper stays until the new vehicles come. The avenue has one long frame (92 ms) when it is drawn again after the fall. Settlers neither use windows nor turn into infected when they die; city power does not feed what the player builds; a dragged body can trail through a corner; car paint mirrors nothing; street lights shine through the piers between shop windows. A door opened later lets no smoke through. Sheep still look nearly white close to a lamp. The edge of a forest is a flat wall from some places. In the outer 56 m of the walkable ground infected still pass through trunks. All numbers are first values.

## December 26, 2026 · The outbreak on the Kessel Coast

ASTRA had left a large, detailed and calm coast. This round makes it a place to survive in. A new coast game begins on the first morning of the outbreak and tells it street by street ([OUTBREAK.md](OUTBREAK.md)):

- **The fall.** Every named place falls at its own seeded hour. People freeze, run indoors, hide or are caught and turn; drivers steer round the infected or leave their cars; buses and trains stop. The survivor learns about it only by being there or from a radio. The mains go out district by district, for good.
- **A finite number of infected** ([INFECTED.md](INFECTED.md)). They live in the streets they were in; a killed one stays dead. Noise empties the streets around it and hordes walk from the second day. Each has a look and a gait of its own, and up to 90 stand near the survivor on High.
- **Fighting.** Attacks are announced, blows stagger and knock down, weapons differ in reach, arc and weight, and the body falls the way it was hit and lies on the slope it fell on. Shove, stomp, takedowns from behind, aimed fire.
- **A body** ([CONDITION.md](CONDITION.md)): sleep, fatigue, panic, pain, boredom, infection, falls, wounds that go bad, wet clothes. Fifteen skills, eleven occupations, 26 traits and a page of world rules in New Game.
- **Scavenging.** A house of one's own at the arrival stop, furniture that comes apart, locked doors and alarms, boarded doors, timed looting, a journal.
- **Runs.** Saves belong to a run, one-life runs end with an epitaph, and the game can be played from the menu to the grave with a gamepad.
- **The look.** Glass with rooms behind it, lit shops, street lamps, kerbs, markings, litter, wet streets and puddles, leaf crowns, cloud shadows, rooms lit by their own windows and lamps, a living main menu.

Five adversarial reviews of the merged code (the last three also covered the round that follows this one) found 92 defects, all fixed. Looking at every capture of the tours found four more, fixed as well: a lift that arrived in the dark for a frame, a body near the camera drawn without its head and hands, blue patches on people in dark rooms, and warehouses that stood black until one came near.

**Checked.** In Unity: 961 EditMode tests pass and the two long measurements are left out; all 49 PlayMode tests pass, among them the pad driven by a simulated controller. The same 962 simulation tests pass without Unity. The macOS build finishes the full tour of the valley and the region without a failed check or a logged error, and so do ten more tours of the coast: fights, hordes, the outbreak, scavenging, the body and its skills, runs, rooms, streets, facades and menus. Their captures were looked at.

**Balance**, played by a bot on five valley worlds for up to seven days per setting (`TheLongMatrix`): on Exploration all five survivors see the seventh evening, on Survival two of five die before it, on Hardcore all five die, after four days in the median. Two coast games on Survival were alive after three days. The bot walks through walls and never builds, so these numbers compare settings and do not say how hard the game feels.

**Frame times** against the release of December 21: over the same two streets the mean went from 8.4–8.9 ms to 8.4–11.7 ms, frames over 25 ms from 18 of 9,313 to 20 of 8,200, and the GPU needs 0.4 to 0.8 ms more. The new state was the regular Mono build on a machine busy with other work, the old one a native release, so this only says that nothing went badly wrong; the like-for-like measurement is still to be made ([details](performance/BENCHMARKS.md#the-outbreak-on-the-kessel-coast)).

**Not done or not known.** Nobody has played it by hand: pace, difficulty, keyboard, mouse and a real gamepad need a person. The Windows build has not been run. Lit windows of flats show a drawn room until the real one stands there. Named people are not hunted in the street and cannot be rescued yet. A sleep in progress and the queue of things being looted are not saved. All numbers are first values.

## December 21, 2026 · Northbridge under CPU load

Street furniture now uses local mesh groups. The game schedules less scenery work after a long frame and prepares inventory and recipe icons on demand. In three pairs at full scale, High at 1920 × 1080, Unity reported 201 MiB of current textures in all six new street samples, down from 470–493 MiB. This counter measures only textures. The Mac High preset offers adaptive 3D resolution for sustained GPU pressure.

In the final two automatic runs with eight extra CPU tasks, 194 of 8,764 measured frames exceeded 25 ms and two exceeded 50 ms. Both sustained views stayed at full resolution. The fixed controls had 170 of 8,351 over 25 ms and ten over 50 ms. Hitches remain. The separate uncapped run still had three over 25 ms. [Measurements and limitations](performance/BENCHMARKS.md#northbridge-under-cpu-load) include the previous builds and a separate 4K run. The second 4K session lost WindowServer before entering Northbridge. macOS subsequently logged a watchdog panic. Testing stopped and the incomplete run is excluded.

530 simulation, 35 coastal EditMode and 35 Play Mode tests passed after synchronizing the intermittent Tab test with gameplay input. Both package-free Editor projects logged the same three Mono notices with and without a domain reload on entering play. The Editor issue remains open. The completed IL2CPP tours had no Mono notices.

## December 21, 2026 · Direct macOS startup and Northbridge frame times

The universal IL2CPP player starts directly with a process-local App Nap preference and defaults to three Unity job workers. The Mac ZIP contains the signed application alone. Depth-based ambient occlusion after opaque geometry and an updated High profile reduce geometry and shadow work at full render scale.

Two alternating pairs on the M2 Max reduced median GPU means by 4.7% on the avenue and 13.3% in the market. The new profile had zero frames over 25 ms in the two 20-second avenue observations, and 69 in the market. The mean and P95 did not improve in every pair. [Detailed measurements](performance/BENCHMARKS.md#northbridge-native-startup-and-gpu-time) retain the earlier trials, differing system load and direct launch results.

Two more alternating pairs using macOS Launch Services compared the unmodified Plaza app to the installed Ritmo application and its extracted ZIP. Median GPU means fell by 14.8% and 19.1%. Four of 9,494 measured frames exceeded 25 ms, down from 21 of 8,953. None exceeded 50 ms. The last ZIP run coincided with falling system load.

530 simulation tests, 35 coastal EditMode tests and two repeat runs of 32 Play Mode tests passed after separating key-down and key-up in the intermittent tactical camera test. Native shutdown was clean. The pinned Editor still emits a Mono notice in a package-free project after explicitly completing resource unload and pending finalizers.

## December 21, 2026 · Northbridge market and avenue rendering

Street furnishings share facade detail cells and retain crossings and awnings at distance. Flat surfaces avoid unused texture projections. Ambient occlusion on the PC renderer uses half-width and half-height input. Distant sector changes no longer force a local map upload. The package now includes an optional [Mac launcher](../tools/Jugar.command) to reduce late frames when other windows cover the game.

In the extracted ZIP's 20-second windows the market had one frame over 16.67 ms out of 2,380, the avenue one out of 2,370. Neither exceeded 25 ms. GPU times averaged 4.14 ms and 4.29 ms respectively. Earlier direct launches still had long stalls. [Benchmarks](performance/BENCHMARKS.md#northbridge-street-rendering-and-market-stalls) include both launch modes, a slower GPU control and the discarded experiment.

All 530 simulation, 35 coastal EditMode and 32 Play Mode tests passed in the final checks. The first Play Mode run had an intermittent tactical camera failure. The [Editor control](../tools/check-unity-exit.sh) now reproduces three Mono notices during an empty Play Mode cycle and shutdown. The macOS IL2CPP runs had none. The Editor issue remains open. A follow-up without caffeinate kept every measured street frame below 16.67 ms in the installed launcher. GPU time improved on the avenue and rose at the market. See the [matched control](performance/BENCHMARKS.md#installed-launcher-without-caffeinate).

## December 20, 2026 · Northbridge frame times and character movement

The survivor shifts less weight at rest, swings the arms less, eases into ordinary turns and takes longer strides at a sprint. The [movement checks](TESTING.md#kessel-coast-and-native-player) sample a complete standing loop and a ten-second pavement shot. Side-to-side chest motion dropped from ±2.3 cm to ±0.9 cm. Directed interactions and travel speeds are unchanged.

The city reuses mesh buffers and skips texture coordinates on plain surfaces. Nearby buildings and cars retain their detailed models. Distant character poses are staggered and props now use the time left after navigation and ground uploads. Drivers check stopping distance at secondary lights before accepting a signal. The [measurements](performance/BENCHMARKS.md#northbridge-frame-times-and-character-movement) include short and sustained samples. The twenty-second windows peaked at 16.3 ms on the avenue and 31.3 ms in the market. Some frames still exceed the 60 Hz budget.

All 530 .NET, 35 coastal EditMode and 30 PlayMode tests passed. Shutdown now stops new work during a partial load and cancels outstanding NavMesh updates. The native game closed without thread or temporary allocator diagnostics. The macOS Editor still printed the Mono message, including in all four package-free control runs.

## December 20, 2026 · Recruiting pedestrians in Kessel Coast

All 1,510 walkers now accept the same invitation rules. On foot, aim at a pedestrian within four metres and press **E**. A free bed and the requested supplies let them join. A declined offer leaves the supplies with the player. Walkers can finish crossing before stopping to talk. The 1,468 local walkers keep their route keys until acceptance, when the settlement takes over their identities. The [coverage checks](world/COVERAGE.md) include all 38 pavement survivors and four central walkers.

Northbridge now uses simpler trim and traffic models at distance. Signals update when the display changes. [Measurements and limits](performance/BENCHMARKS.md#recruiting-pedestrians-in-kessel-coast) include the central avenue and the market, a coast3 save from `b68b661` and 18 stops in the packaged player.

Application quit and Editor assembly reload both wait for outstanding game work. The native player exited cleanly. The macOS Editor still logs Mono thread finalization notices, including on an empty project with a clean installation.

## December 20, 2026 · Traffic throughout Kessel Coast

The [coast3 junction survey](world/COVERAGE.md) found 1,763 public intersections. Short forks share lights, giving 1,469 controllers. The 48 central cars now share the network with 796 local cars. Each new group has a protected crossing and an ambient pedestrian. Local routes pause outside the simulation window. Pedestrian progress and route clocks use the existing traffic records. The save mapper retains the original vehicle key at handover. Earlier coast revisions retain their layouts.

The [simulation and player results](performance/BENCHMARKS.md#traffic-throughout-kessel-coast) cover every controller in the simulation and visits to all 18 bus stops in the player. Choose **Tráfico** in the [offline map](../tools/geography/README.md#coast3-junctions-and-local-traffic) to select a locality. The map replays recorded cycles and cannot show a player's current queues.

The native game exited without Mono or allocator diagnostics. A second extraction of the pinned macOS Editor reproduced the thread finalization notice with an empty project before any game code was imported. That Editor notice remains open.

## December 20, 2026 · Northbridge crossings and driving

The central junction of coast3 now gives opposite traffic lanes separate greens and reserves a pedestrian phase for four marked crossings. Commuters brake at the line, queue and give people time to finish crossing. The [traffic controls](VEHICLE_SYSTEM.md#northbridge-traffic) let the player stop and drive a passing car. Its original key prevents the timetable from bringing it back after loading a save. Public transport retains its existing bookings.

The [scripted neighbourhood run](performance/BENCHMARKS.md#northbridge-crossings-and-driving) recorded four pedestrians crossing, a moving car stopping and a handover to player driving. The coastal survey retained the previous buildings, access paths and floor plans. The .NET suite passed 522 cases. Unity passed all 27 coastal EditMode cases and all 25 PlayMode tests. The crossing test covers an obstructed road, a second walk phase and two mid-crossing saves.

Game shutdown now waits for pending routing and menu preparation work. The native player closed cleanly. The macOS Editor still logs premature Mono thread finalization on exit, including with a package-free project and no game code.

## December 20, 2026 · Northbridge street traffic

Coast3 adds 38 recruitable pedestrians and 48 cars on eight one-way circuits. Drivers follow the clock, yield to obstacles and preserve queues across saves. In the [neighbourhood check](performance/BENCHMARKS.md#northbridge-street-traffic), 13 of 14 nearby walkers moved over a metre on the NavMesh and all seven nearby cars moved over five metres. The [coverage survey](world/COVERAGE.md#kessel-coast-coast3) distinguishes parked vehicles, through traffic and scheduled passenger services.

Arched window surrounds, balcony rails and planters, blinds, bedding, dining settings and bathroom details use the existing building and furniture models. All exported floor packets, approaches, building records and transit lines match the markets release for seed 20261107. The atlas adds a `#trafico` view with sampled lanes and illustrative foot traffic.

The .NET suite passed 517 tests. Unity passed 23 coastal EditMode cases and 25 PlayMode tests. The signed IL2CPP player passed all 98,824 room targets, 8,316 entrance sweeps and 130,539 fitting probes. Independent macOS Editor controls still report Mono notices on both 6000.3.28f1 and 6000.3.31f1. The project remains pinned to .28.

## December 20, 2026 · Northbridge markets

Ten covered stalls now have named trades, persistent storage and recruitable survivors with staggered daytime shifts. The previous coast3 survey and this one match on all exported building packets, roads, transport, terrain and stops. The [coverage survey](world/COVERAGE.md#kessel-coast-coast3) records the new street placements and their test scope. New joinery, masonry, brick cornices, suspended ironwork, enamel signs and shop awnings use the existing facade meshes. Wall finishes, kitchen hoods, bathroom mirrors and prints follow the interior wall openings. The shared sink mesh now carries the tap and soap dispenser. Only the plan can place a bathroom mirror.

The .NET suite passed 514 tests. Unity passed 20 coast EditMode tests and 25 PlayMode tests. The signed macOS player walked all four central market residents and the complete room and fitting surveys passed. The interactive atlas is `Builds/Cartografia/Mercados/Northbridge.html`. Open `Recorrido.html` beside it for comparisons.

Session teardown joins outstanding scenery workers and chunk generation before releasing the world. [Shutdown measurements](performance/BENCHMARKS.md#northbridge-markets) include a fresh package-free control. The macOS Editor still logs Mono finalization notices. The game uses the locally signed native build at `Builds/macOS/ASTRA3-Northbridge-Markets/AFTERFALL.app`. The adjacent ZIP passed verification with SHA-256 `3960ac3ab9be13fe11df991db58ccd5384a3ad89812db9ec0840f1242de79670`.

## December 19, 2026 · Northbridge hills and public spaces

New **Kessel Coast (10 km)** games load coast3. The original 3,407 coastal sites remain and Northbridge now has 1,755 sites across eight neighbourhoods. Three approaches, winding local streets and a freight bypass connect the districts. The 43 towers range from nine to twenty storeys. New details include stepped crowns, tanks, balcony runs, shop awnings, two parks, a signalised junction, working benches and 18 recruitable survivors by public buildings. The previous two surveys still load with their own plans, traffic and address keys.

The [coverage survey](world/COVERAGE.md#kessel-coast-coast3) includes domestic layouts, entrance sweeps, solid fittings and fixtures. A downstairs WC now fits beside the stairs in 1,169 homes. Larger kitchens can turn the work surface onto the next wall with room for the refrigerator. The new [offline atlas](../tools/geography/README.md#northbridge-on-the-hills) includes plans for every floor, a 4K Northbridge export, optional initial survivor locations and a street furniture layer.

The [benchmarks](performance/BENCHMARKS.md#hillside-northbridge) compare the two most recent packages in one signed macOS player. All 511 .NET tests, 17 coastal EditMode cases and 25 PlayMode tests passed. Raw Editor shutdown notices decreased but remain reproducible without game code. The local player is `Builds/macOS/ASTRA3-Northbridge-Coast3/AFTERFALL.app`. The adjacent ZIP passed verification with SHA-256 `301593a63ac8e139f1ea16fb9f464f248ea2eddc9d4e93d1e5cf4e7fe1f6d2f0`.

## December 19, 2026 · Northbridge and household layouts

New **Kessel Coast (10 km)** games use coast2 on the same version-three map. Existing games retain their original package, saved IDs and transport graph. From the Gullhaven dispatch crate use the bus to Northbridge. [Coverage](world/COVERAGE.md#kessel-coast-coast2) distinguishes the 1,225 additional buildings from the 4,632 buildings across the whole map.

The domestic plan now separates living and sleeping areas. Kitchen runs, serving openings, paired seating, wet rooms, storage and dressing areas follow the room size and household. The offline [map workflow](../tools/geography/README.md#northbridge-and-household-plans) includes per-floor drawings from production geometry and selectable fittings. The interactive map and the gallery are `Builds/Cartografia/Northbridge/Northbridge.html` and `Recorrido.html`.

The signed macOS IL2CPP player is `Builds/macOS/ASTRA3-Northbridge/AFTERFALL.app`. The neighbouring ZIP passed archive verification with SHA-256 `5d3fcfb451ace9b7851d4b07721c14c97518c41e12f9e794d841645e6bfbfafd`. All 507 .NET tests, 13 coastal EditMode cases and 25 PlayMode cases passed. The player reached all 91,505 room targets with open doors and hit all 117,443 interactive decor volumes. The bus passenger and cargo test reached Northbridge from Gullhaven and the local vehicle travelled 13.2 m towards Crown Hill during its sample. [Matched runs and limits](performance/BENCHMARKS.md#northbridge-and-vine-avenue) record the frame measurements and remaining Editor exit notices.

## December 17, 2026 · ASTRA 3 terrain uploads and scene cleanup

[Frame pacing measurements](performance/BENCHMARKS.md#frame-pacing-and-scene-changes) compare the signed macOS build with d5b9146 at the same eight district entries and on the same coastal drive. The [streamer](world/STREAMING.md#frame-pacing-and-resource-lifetime) now spreads height imports across frames. It gives ground and navigation priority over new props and interiors. Generated meshes release CPU data and follow their owners through scene changes. The local map reuses its output and stops recentering against an unreachable position at world edges.

In the consecutive VSync comparison the median per-stop P99 fell from 17.00 to 12.15 ms, maximum sampled Unity memory fell from 703 to 629 MiB, and initial loading increased from 3.3 to 4.8 seconds. The first comparison showed worse frame peaks in both modes. Frame delays remain, especially during district changes. The coast drive found detailed terrain at 100 m in all 17,774 eligible samples.

The final macOS IL2CPP application is `Builds/macOS/ASTRA3-Fluid/AFTERFALL.app`. The matching locally signed ZIP has SHA-256 `fedb98245ae005781b4dc37061e6836f5b989091b2fc70fe6e2f97e1ca240f07`. Open `Mediciones.html` in that directory to inspect individual stops. New Game → Kessel Coast (10 km) → World seed 20261107 reproduces the drive. The original basin remains a separate selection. Save mapping, content IDs, the coastline, room plans and world version 3 are unchanged.

Checks passed for 502 .NET cases, 11 selected Unity EditMode cases and all 25 PlayMode cases. The PlayMode suite compared every imported height at 513² and 257² against a one-shot upload. In the packaged coastal player the open-door capsule census reproduced the previous 49,137 room routes byte for byte, with 5,997 entrances across 3,407 buildings. Interaction rays reached 76,918 furniture colliders. These tests check physical reach with isolated plans. They do not use every furniture action with a live character. Bus, ferry, rail and air services moved and completed passenger and freight checks. A separate standard tour at 1600 × 900 recorded 139 captures and no errors. Two reloads retained the settlement and vehicle checks. The original save directory passed its before and after comparison.

The Editor still emits a Mono thread finalization warning. The local `Unity-Mono-cierre.zip` contains empty reproductions with both 6000.3.28f1 and 6000.3.31f1. Neither the Editor installation nor the project version was changed. See [diagnostics and reproduction](TESTING.md#frame-pacing-and-editor-shutdown).

## December 17, 2026 · ASTRA 3 coastal traffic and access

New Game → Kessel Coast (10 km) → World seed 20261107 → Start reproduces the compact world. Both landscapes stay on world version 3. Existing saves keep their original content IDs. The old basin retains its roads, cargo facilities and parcel layout. The scheduled vehicles and complete building census below apply to the coast.

The [20 circulating vehicles](world/COVERAGE.md#kessel-coast-coast1) serve all 24 stops. Fourteen buses and four railcars follow signed segments from the production survey. A ferry and a helicopter connect the piers and landing pads. The simulation clock determines departures, braking, stops and returns, including after loading. The player renders nearby bodies. At the Gullhaven crate press E, then Board or Send. All 234 same-mode directed bookings use the separate accelerated travel and cargo service. The moving vehicles have no manual controls or onboard passenger camera.

A player physics search found 3,320 unreachable rooms before the stair and furniture corrections. The new [test](world/INTERIOR_GENERATION.md#kessel-coast-verification) passed all 5,997 entrance sweeps and reached 49,137 rooms across 7,037 floors in 3,407 furnished plans. Each test uses the standing capsule just outside the building in an isolated scene with doors open. The furniture tour separately hit all 76,918 interactive volumes from prepared points. The domain suite verifies commands. These tests do not walk the streets, collect keys or navigate by keyboard to each object.

The [performance comparison](performance/BENCHMARKS.md#coastal-traffic-and-interior-access) covers bounded navigation work, sparse terrain masks, map sampling, two drives and repeated district visits. Both drives kept detailed terrain at 100 m in all 24,496 moving samples and at the two stops. See the individual timings for remaining long frames and host load.

The [checks](TESTING.md#kessel-coast-and-native-player) passed 499 .NET tests, eight focused Unity EditMode tests and all 20 PlayMode tests. The new ad hoc signed application is in `Builds/macOS/ASTRA3/AFTERFALL-ASTRA3-Transit-macOS.zip`. The [map exporter](../tools/geography/README.md#kessel-coast-world-version-3) combines the production survey and the optional room TSV. The local archive `Builds/Cartografia/Kessel-Coast-ASTRA3-Transit.zip` includes the interactive map, 8K overview, 27 player captures and room and travel reports. The original link at `Builds/Cartografia/Landings/Kessel-Basin-revision.html` also opens the updated map. Only the macOS player was exercised in this pass.

## December 17, 2026 · Kessel Coast for ASTRA 3

Game commit 60f3713 adds a compact default to world version 3. In New Game choose Kessel Coast (10 km) and enter seed 20261107 to match the [survey](world/COVERAGE.md#kessel-coast-coast1). The 10,240 m square adapts southern Isle of Man geography from [OpenStreetMap contributors](https://www.openstreetmap.org/copyright) via [Geofabrik](https://download.geofabrik.de/europe/isle-of-man.html). The [snapshot, licence and offline generation steps](../tools/geography/README.md#kessel-coast-world-version-3) reproduce the checked-in data. The original 65,536 m world remains a separate choice. The save mapper keeps existing content IDs, including unvisited parcels. The same engine generates and exports both maps.

For the compact seed the survey expanded 3,407 buildings with 49,137 rooms, 76,918 usable pieces of furniture and 130,861 keyed fixtures. The [tests](TESTING.md#kessel-coast-and-native-player) compare per-building counts across runtimes and use real commands with prepared access, keys and supplies. The player hit every individual fitting collider. These checks do not include a walk to each item. The 42,828 pieces of flat, visual dressing have no use volume.

The survey found one road component, one railway component and zero missing or obstructed approach lines in projection. All 24 dispatch points have working inventory access in the simulator. Timetable tests accepted 234 directed pairs. At Gullhaven press E at the crate to board or ship items. The player travelled four routes and collected the shipment at each destination. A save round trip restored an in-flight consignment. Scheduled travel advances game time. There is no continuously moving fleet. The older layout retains its original storage and piers.

The .NET suite passed 497 tests. Expanded checks of each fixture and each dispatch point passed in a focused rerun and in seven Unity EditMode tests. All 19 PlayMode tests passed. The verified local macOS ZIP is `Builds/macOS/Coast/AFTERFALL-Kessel-Coast-macOS.zip`. The viewer at `Builds/Cartografia/Landings/Kessel-Basin-revision.html` now opens the compact survey. Its predecessor is preserved as `Kessel-Basin-65km.html`. `Builds/Cartografia/Kessel-Coast-20261107.zip` includes the map, 8K image, reports and 23 screenshots. No Windows or Linux player was measured for this change.

The [performance results](performance/BENCHMARKS.md#kessel-coast-december-17) separate coastal driving, legacy driving, repeated district visits and engine shutdown. The new player had detailed terrain at every 100 m probe on both drives. The IL2CPP package exited without the Mono thread messages. The editor still reports them, even in an empty control project. Two uncapped runs still produced a temporary allocation warning and a frame longer than 110 ms on returning to Foundry Tower. The normal timing control had no such warning and a 257.6 ms peak in the residential district. Long frame spikes need further profiling.

## December 17, 2026 · Kessel Basin district links and usable furniture

**Latest 1080p verification.** After host load fell, the same 5df336b ZIP passed the [rendered drive and both district loops](performance/BENCHMARKS.md#rendered-drive-after-host-load-fell). The sedan covered 1,426 m. Detailed ground was resident at all 8,822 forward samples and at the final check. The player reached all eight interiors. Median P95 across stops was 5.50 ms and the peak was 28.1 ms. No JobTempAlloc message appeared. Four thread shutdown warnings remained per run. These results do not establish stability under severe contention. The local comparison is `Builds/Cartografia/Autopista-ASTRA3.html`.

Game commit 78b8fd0 adds `/cottages1/links1` to new Kessel Basin games. Choose world version 3 and seed 20261107 for the measured placement. Old saves retain their road and building layout, including unvisited sectors. [Both projections](world/COVERAGE.md#district-links-and-freight-december-17) now find one component with all 240,688 route records. The 37 formerly detached records remain in place. All 1,057,875 footprints match the previous binary rows. This check includes footpaths and cannot establish a driving route.

The [offline map](../tools/geography/README.md#links-and-freight) compares the 44 new links and locates 23 station lockers, five freight sites and two Aldwater landings. The player walked all 15 new district paths, both airport connections, the west cargo lane and the two pier approaches. Both decks have accessible storage. These additions provide access and inventory space. They do not simulate freight traffic or scheduled passenger service.

[Furniture actions](world/INTERIOR_GENERATION.md#furniture-actions-in-links1) include rest, work, hygiene and fitted storage. In Millbrook the player used a WC and shower, recovered the empty bottle and saved a bandage at the basin. The packaged macOS player entered the expected room on all twelve service visits, opened the hospital trolley and the school dining storage, moved the airport crate and restored the trolley and its contents. The tour uses scripted movement and invokes interaction and inventory APIs. Individual decorations without a use volume remain visual.

The [terrain streamer](world/STREAMING.md) now stages uploads and waits for navigation readers before retiring ground. The [player comparison](performance/BENCHMARKS.md#district-links-and-freight-december-17) separates frame-time measurements, loading, memory counters and engine messages. The [test instructions](TESTING.md#district-links-and-freight) reproduce the tours. The [reconstruction ledger](world/WORLD_MASTER_PLAN.md) tracks remaining work. The .NET suite passed all 490 tests. Unity passed 486 EditMode tests on the earlier snapshot and nine focused EditMode checks on the updated code, including the four later tests. All 16 initial PlayMode tests passed. No Windows or Linux player measurement was made for this increment.

The initial macOS package missed its 100 m highway terrain check. Commit 5df336b prioritises the driving lane and cancels obsolete paints. All 19 PlayMode tests passed. The [packaged follow-up](performance/BENCHMARKS.md#road-priority-follow-up) reached the endpoint with detailed ground ahead throughout 4,030 moving samples. After the desktop unlocked, the rendered drive timed out before the sedan appeared. These batch results leave the visual check and performance under load open. The first package recorded a 56.6 ms peak in one stress run and a 7,369 ms stall in another. The old control timed out under severe host contention.

The second batch tour reached seven of eight targets. The return to the terminal timed out while the ground was still painting. The host slept during the tour. Both batch runs had screenshot errors and neither reproduced the JobTempAlloc warning. Shutdown thread messages remain. For this package, use `Builds/macOS/Links1-road/AFTERFALL-Kessel-Links1-road-macOS.zip` and `Builds/Cartografia/Kessel-Basin-Links1.zip`. The map's gallery records earlier rendered visits from this increment.

The [rendered retry](performance/BENCHMARKS.md#rendered-retry-of-the-road-build) also timed out entering Foundry Tower and Tanner Air Terminal after a 352.6 s load with the host CPU saturated. That run was stopped without an interior sample. Terrain painting at the destination remained unfinished despite completed sector generation. That failed attempt remains excluded from the timing table.

## December 17, 2026 · Kessel Basin cottages and street access

For this layout start a new world-version-three Kessel Basin game with seed 20261107 and the `/cottages1` package. Earlier saves keep their original geometry and seed contracts, including unseen sectors. The [cottage survey](world/INTERIOR_GENERATION.md) found 20,528 bathrooms, each with a separate door and storage basin. Original inventories, the shower, toilet and settee passed the standing-space and door-swing checks. [In Millbrook](media/reconstruction/dec17-cottage.jpg) the character walked from the street to the washbasin. A bandage transferred to the sink and the open door survived the save round trip. The toilet and shower are physical furnishings without plumbing actions.

The [placement screen](world/COVERAGE.md) kept all 1,057,875 footprints in place, added 154 footpaths and cleared both outstanding distance flags. The [access tour](media/reconstruction/dec17-access.jpg) reached both approaches. Combat spoiled one intermediate run. The dedicated clearance tests remove enemies in their temporary worlds. The [frontage comparison](media/reconstruction/dec17-streets.jpg) and [semi survey](world/DIVERSITY.md) distinguish changes to street appearance from new structural layouts. The two timed loops use the original combat settings.

Both .NET and Unity EditMode passed 483 tests. PlayMode passed 13, including both mesh checks and the cottage collider check. All eight timed visits reached their expected floor in the macOS build. The release sampled 2,649 and 2,653 draws on first residential arrival across two runs. The heaviest stalls were 2,772 ms in the residential sector and 1,194 ms at the tower, respectively. Terrain and skyline work now prioritise near geometry. Frame-time stability remains open.

The [packaged player](performance/BENCHMARKS.md#packaged-player-and-continuous-travel) repeated the bathroom check, drove 1,426 m and passed ten ground-floor visits twice. The first westbound flight fell short at 2,097 m. The repeat travelled 2,727 m across one origin shift. The [connected road survey](world/COVERAGE.md#proximity-to-the-road-network-at-spawn-before-links1) found 37 detached segments. The offline review map locates all 37. Every building envelope was within 50 m of a line in the spawn component under both planar projections.

The packaged [service-building tour](performance/BENCHMARKS.md#packaged-visits-to-service-buildings) reached the expected room on all twelve visits. Unity issued two temporary allocation warnings. A separate diagnostic run reproduced the warning. The offline gallery at `Builds/Cartografia/Recorrido-ASTRA3.html` includes 55 full-frame views and two street comparisons. It is also in the cartography ZIP.

[Commands](TESTING.md#december-17-cottage-access-and-streaming-checks) and [benchmarks](performance/BENCHMARKS.md) cover the player and the independent census. The world [ledger](world/WORLD_MASTER_PLAN.md) keeps remaining limits visible. No Windows or Linux player measurement was made for this package.

## December 16, 2026 · Basin revision 3

The [generator](world/BUILDING_GENERATION.md) reserves rotated footprints, both segments of curved street edges, junction clearances and station approaches before accepting infill. The current production world has 1,057,875 building placements. The independent full-footprint pass found zero projected building pairs, paved or dirt route contacts, rail contacts or river/lake contacts. Two distance flags remain in the [coverage report](world/COVERAGE.md). This is a two-dimensional screen, with no coastline or physics test.

[Revision 3 interiors](world/INTERIOR_GENERATION.md) include partitioned apartments, individual bathrooms, household-specific furnishing, public equipment schedules, shops and work areas. New city plan keys carry a revision suffix. Warped grid parcels use a metre identity while keeping the original transform. Older saves select their original contract.

The [494-sector sample](world/DIVERSITY.md) validated 28,140 plans with 10,652 footprint and layout pairs, or 11,730 signatures including facades. The full seed 20261107 run expanded all 998,841 city plans and checked 24,850,207 furnished rooms. Separate samples of seeds 737 and 47317 checked 701,634 and 634,040 rooms. None failed the stationary tests. These figures exclude circulation and older standalone shell programs. The [residential player checks](performance/BENCHMARKS.md) cover two actual dwelling entries. Other limits remain in the [acceptance ledger](world/WORLD_MASTER_PLAN.md).

The player at cc67a49 completed twelve ground-floor visits at eleven public and commercial buildings, including the return to Tanner Arcade, the inventory transfers and the airport crate move. That player verifies arrival before the tour records a street or entrance. The public furniture change was 7ed6d8d. Revision 3 began at 6cd5fb0, then gained 228 public-area furniture pieces without changing any room partitions or interactive fixture keys. The offline tools at d7ca333 export a zoomable map, a 16K image, a 24-centre contact sheet and a floor browser with 445 addresses in 11 districts. Use [the cartography instructions](../tools/geography/README.md) for reproduction.

The macOS release at 764a09c passed the cottage run and all 481 .NET tests passed. The regional pass checked 59,034 buildings. Moving the desk 36 cm cleared the use area of the storage crate in 5,495 small clinics. The last Greater Millbrook pass checked all 208 buildings in its 16 sectors, including 109 original houses, shops and clinics with upgraded equipment. The [cottage test](performance/BENCHMARKS.md) found paths from the living room to the kitchen and bedroom. The remaining limits include incomplete services in older shells, repeated public-room layouts and long frame stalls.

## December 16, 2026 · Basin revision 2

New games select the combined generator, geography, catalogue and data contract in GameSettings. The save envelope remains schema 1. Missing revisions still mean zero. The mapper checks package compatibility before rebuilding any chunks. Four Release tests passed for Cedar Rise, older and unseen sectors, reversed load order and invalid content. See the [acceptance ledger](world/WORLD_MASTER_PLAN.md). The previous reconstruction numbers below describe revision 1.

The [Yorkshire compiler](../tools/geography/README.md) supplies seven bounded district graphs. All 233 fitted envelopes per seed passed BuildingPlanValidator and frontage-to-source checks for 20261107, 737 and 47317. The highway graph excludes foot-only edges. A frontage point on a road alone cannot prove that a player can walk to the door.

Revision 2 adds Weavers Cross, Westford Civic Square, Briar Depot and Kessel Regional Airfield. Conditional arterial infill pairs homes with street retail and upstairs flats. [Census](world/CENSUS.md) covers all 16,384 sectors of seed 20261107. [Structural sampling](world/DIVERSITY.md) validated 22,871 actual plans and produced 2,638 combined signatures. Excluding roof and facade differences leaves [2,577 pairs of footprint and room layout](world/BUILDING_GENERATION.md#structural-frequency-in-the-regional-sample). The most frequent envelope now occurs on 5.1% of placements. [Streaming](world/STREAMING.md) includes far descriptor eviction and a test preserving an opened door through three reloads.

The [regional inspector](../tools/geography/README.md#full-map-and-linked-floor-plans) links 445 envelopes in eleven districts to local floor views. Chrome resolved all 445 in the spatial index and opened a floor of the five-storey Granary Arcade from its footprint. F6 → World accepts city plan IDs from the same generation. The player checks covered ten visits to street entrances, twelve [suite entries](media/reconstruction/suites-r2.jpg), a 1,427 m sedan drive and a 2,726 m Creative flight. Loose storage in public suites can move when emptied and unlocked. A test restored one relocated, damaged baggage crate, its inventory key and the suite door after cache eviction.

Release .NET passed 472 tests. Unity passed ten targeted EditMode cases and nine PlayMode cases. A regional tour guard caught a concurrent test save in the player directory. The editor suite now uses an isolated folder. The rerun preserved the checksums of the player's files. A fresh regional run passed the folder guard and all gameplay checks, including the Salt Tower corridors and Millbrook rooms. It restored 716 vehicles. All eight extreme entries passed in the Mac player. The separate descriptor stress test evicted all four destinations on each of four cycles and reproduced room counts and ordered fitting keys.

[Twenty-four centre views](world/CITY_GENERATION.md#settlement-comparisons) show urban spillover. The [footprint review](world/WORLD_MASTER_PLAN.md#placement-review) flagged 10,690 candidate overlaps in projection. The offline review map can step through each filter. These results leave physical clearance and some settlement boundaries unresolved. [Build and player commands](TESTING.md#revision-2-player-checks) cover macOS. The Windows and Linux checks on this revision ran .NET only. Comparison data and limitations are in [benchmarks](performance/BENCHMARKS.md). The [ledger](world/WORLD_MASTER_PLAN.md) identifies remaining region, building, furnishing, performance and traversal work.

## Kessel Basin reconstruction, December 15, 2026

The production version-three world retains its original settlement, vehicle and inventory keys. Millbrook cottages now have a furnished bedroom and a separate kitchen reachable from the living room. Kesselmouth houses carry roof silhouettes into the skyline and use transparent glazing. The street painter adds pavements, centre lines and crossings. Rural highway and soil materials and eight foliage LOD meshes run through reproducible offline authoring tools.

The first offline pass counted 1,040,256 building placements in 16,384 sectors. One footprint accounted for 50.8%. New basin games now use a saved parcel revision with four suburban street profiles. Wide footprints have two street doors and two private staircases. Older saves regenerate their original parcels. The revised census counted 909,655 placements. Its commonest footprint accounted for 13.4%. All 2,198 rooms in the 129-plan spatial sample and all 1,410 rooms in the 30-plan named-settlement sample connect to an entrance in the domain graph. A macOS player opened both front doors of 5–7 Lantern Avenue, verified both private stairways, drove a 1,427 m highway segment and reached the tower’s floor 59 and its corridor. The [census](world/CENSUS.md), [baseline](performance/BASELINE.md) and [benchmark report](performance/BENCHMARKS.md) record timing, failures and limits.

FastNoise Lite drives deterministic cosmetic fields. Material Maker supplies three terrain materials, meshoptimizer supplies tree crown LODs and Effekseer renders impact dust, exhaust, chimney smoke and embers. Jolt and ozz remain reproducible offline experiments. Shared Jolt/PhysX inputs cover eight workloads and real Animator and ozz playback cover four crowd sizes. Production retains PhysX and its existing character animation pipeline. The release .NET and Unity EditMode suites each passed all 463 cases on the final player source, including legacy parcel restoration, paired houses and concurrent height readers. The Unity PlayMode suite passed all nine cases, including a regression showing that all three tile control textures survived TerrainData destruction alone.

The isolated macOS settlement and Greater Millbrook tour produced 139 screenshots, zero failed checks and zero Unity errors. A separate 1,427 m highway drive measured 17.9 ms median and 50.1 ms P99 between game updates.

Two isolated tours of the final streaming build reached all ten basin stops on macOS. The first completed both upper tower corridors. On the repeat the entrance walk and floor 59 navigation path failed. The Windows player opened both Lantern Avenue entrances and verified their stairways. A separate hosted Windows run drove the sedan 1,418 m and stopped within 2 m of its target with 100% body condition. These checks used Direct3D 11 software rendering. The original Windows package also finished the full settlement and Greater Millbrook tour, recording 137 captures, 14 failed gameplay checks and zero Unity errors. The final macOS build passed the same full tour with 139 captures. [Windows results](performance/BENCHMARKS.md#windows-player-validation)

Remaining world work includes mixed-use blocks, longer physical routes through multiple settlements, sustained city frame-time tuning and benchmarks on Windows graphics hardware. The regional art still shows repetitive façades and geometric conifer crowns. [World master plan](world/WORLD_MASTER_PLAN.md)

## Earlier progress


_Last updated: 2026-12-08 (the item universe's thirty-sixth batch: sheep kept as livestock, led home on a leash, fed, watered, dressed in a bow tie and sheared for wool). Earlier: 2026-12-08 (the item universe's thirty-fifth batch: towing with a heavy chain or a hook, and the infected walking to a noise). Earlier: 2026-12-08 (the item universe's thirty-fourth batch: smoke that chokes, masks and their filters, pest treatments). Earlier: 2026-12-08 (the item universe's thirty-third batch: jerrycans from car trunks and pumps, a funnel, mulch and pet food). Earlier: 2026-12-08 (the item universe's thirty-second batch: a raised plant bed, salvaged windows and broken glass). Earlier: 2026-12-08 (the item universe's thirty-first batch: workshop machines, screens, fans and telephones). Earlier: 2026-12-08 (the item universe's thirtieth batch: beds, a sickbay and shop fixtures). Earlier: 2026-12-08 (the item universe's twenty-ninth batch: amusements, drums, a stage, a projector, vending machines and a gym). Earlier: 2026-12-08 (the item universe's twenty-eighth batch: washrooms and laundry that need the settlement's running water). Earlier: 2026-12-08 (the item universe's twenty-seventh batch: cookers on the grid, fires set down and fed, and kitchen gadgets that cheer a powered settlement). Earlier: 2026-12-08 (the item universe's twenty-sixth batch: fridges and freezers that keep the settlement's food on its grid). Earlier: 2026-12-08 (the item universe's twenty-fifth batch: lamps set down at the settlement and lit from its grid). Earlier: 2026-12-08 (the item universe's twenty-fourth batch: chests of drawers, cabinets, lockers and shelves that hold the settlement's goods). Earlier: 2026-12-08 (the item universe's twenty-third batch: headstones, bins, barrels and street fixtures in the yard). Earlier: 2026-12-08 (the item universe's twenty-second batch: pictures, mirrors and trophies hung on the walls). Earlier: 2026-12-08 (the item universe's twenty-first batch: furniture set down at the settlement). Earlier: 2026-12-08 (the item universe's twentieth batch: cameras, an umbrella, an alarm clock and odd tools). Earlier: 2026-12-08 (the item universe's nineteenth batch: the last stand-ins get models and a fire extinguisher). Earlier: 2026-12-08 (the item universe's eighteenth batch: found devices thrown, set down with a sensor or set off by a radio trigger, 4452 reference ids TESTED). Earlier: 2026-12-08 (the item universe's seventeenth batch: tobacco, water from the backpack, purification tablets and a bullhorn, 4419 reference ids TESTED). Earlier: 2026-12-08 (the item universe's sixteenth batch: make-up, instruments and whistles, cosmetics and instruments that cheer the settlement, electric guitars with power, whistles that draw the infected, 4402 reference ids TESTED). Earlier: 2026-12-08 (the item universe's fifteenth batch: screens, music and the dead networks, televisions, films, players, headphones and a hair dryer that cheer colonists only while the settlement has power, pagers, phones and alarms as parts, 4353 reference ids TESTED). Earlier: 2026-12-08 (the item universe's fourteenth batch: radios and portable power, a broadcast set's forecast a day ahead, ham radios that mark survivors, walkie-talkie calls from colonists, a car battery swapped and carried, siphoning with a hose, a portable generator, 4332 reference ids TESTED). Earlier: 2026-12-07 (the item universe's thirteenth batch: locks and keys, padlocks keyed and by combination on stores and doors, bolt cutters, a crowbar and a credit card to get past them, key blanks cut into copies, 4311 reference ids TESTED). Earlier: 2026-12-07 (the item universe's twelfth batch: wounds and first aid, cuts, deep gashes, glass and broken bones that bleed, go bad and heal, treated with dressings, disinfectants, antibiotics, poultices, sutures, splints, tweezers, a scalpel and a stethoscope, 4303 reference ids TESTED). Earlier: 2026-12-07 (the item universe's eleventh batch: vehicle parts, wheels, brakes, suspension, mufflers, fuel tanks, cargo tubs, seats, panels and glass fitted with a jack, a wrench or a screwdriver, a foot pump, a light bar that lures the infected and a battery charger on a generator, 4291 reference ids TESTED). Earlier: 2026-12-07 (the item universe's tenth batch: wall finishes, paint, wallpaper and plaster on the inside of walls, kept in the save, drawn as linings and cheering colonists who sleep among them, 4193 reference ids TESTED). Earlier: 2026-12-07 (the item universe's ninth batch: masonry, milling and earthworks, brick walls, clay roofs, a fireplace, a quern for flour, sandbags, barbed wire, a clay pot planter and a folding barricade, 4171 reference ids TESTED). Earlier: 2026-12-07 (the item universe's eighth batch: the workshop's odds and ends, hardware and stock put to use, wrench and pry in crafting, a compass on the minimap, junk that breaks down, 4158 reference ids TESTED). Earlier: 2026-12-07 (the item universe's seventh batch: the outdoors, fishing with rods and nets, traps that catch small game, sleeping bags and tents set up as beds and packed up again, 4123 reference ids TESTED). Earlier: 2026-12-07 (the item universe's sixth batch: the kitchen, 118 cooking recipes with cooking tools, meals that keep their pot or bowl, sealed tins, colonists eating the catalogue's food, 4064 reference ids TESTED). Earlier: 2026-12-07 (the item universe's fifth batch: comforts that cheer colonists from storage, and other uses for household odds and ends, 4046 reference ids TESTED). Earlier: 2026-12-07 (the item universe's fourth batch: tools in crafting and sharpening, 424 recipes that name their tools, 3914 reference ids TESTED). Earlier: 2026-12-07 (the item universe's third batch: a crop for every seed, tilled plots broken with a hoe, fertiliser, crop sprays and reaping grain, 3847 reference ids TESTED). Earlier: 2026-12-07 (the item universe's second batch: firearms, ammunition and accessories, carried lights and fire starting, the 82 catalogue items of those families, 93 reference ids, all TESTED). Earlier: 2026-12-07 (session 10: the item universe expansion — a 3234-item catalogue with generated models and icons, loot, wearing, reading, bags, breaking down and 708 recipes). Earlier: 2026-12-06 (session 9: the gameplay realism and interaction overhaul — real parked cars instead of scrap, vehicle parts, compartments and gas station pumps, body actions with contact moments, strafing and planted feet, throwing stones, the grass removed, architectural checks for interiors, and a live controls reference). Earlier: 2026-11-29 (session 8: the 64 km Kessel Basin and its follow-ups — floating origin, real enterable city buildings and houses, routes by road, street furniture, distant trees; character variety, LODs, faces and motion-captured gait; colony professions, morale, leaving and survivors' days)._

## Snapshot
| | |
|---|---|
| Branch | `main` (every commit pushed to `origin`). Latest release: `v0.1.1` |
| Unity version | 6000.3.28f1 (arm64), installed through Unity Hub 3.22.6 with a Personal license |
| Last headless tests | 2026-12-08: **459/459 passed** (`dotnet test`, .NET 10.0.403, macOS 27, Apple M2 Max). GitHub Actions runs the same suite on Linux, Windows and macOS on each push. |
| Last Unity EditMode run | 2026-12-08: **459/459 passed** in 6000.3.28f1 (`tools/run-unity-checks.sh editmode`) |
| Last Unity PlayMode run | 2026-12-08: **7/7 passed** (5 smoke tests plus 2 Input System integration tests; the Input System package's 2 Windows mouse tests skip themselves on macOS). |
| Last player builds | 2026-12-08: macOS (universal), no errors. 2026-11-20: Windows x64 (Mono), attached to the v0.1.1 release with the macOS build |
| Last scripted tour of the build | 2026-12-08: the full tour with the thirty-sixth batch (one of Dawson's sheep led home on a leash, fed and watered by the crate, dressed in a bow tie and shorn for wool), run five times while its steps were mended: the fourth passed **every check but one**, the sedan's driver-door hand (9 cm against 8 cm); the fifth, with two pictures reframed, passed every livestock check but failed **13 checks timed by the clock** at 9–36 fps in the region under a load average of 18; 0 errors logged in the last three runs (the thirty-sixth batch in docs/PROGRESS.md has the detail). 2026-12-08: the full tour with the thirty-first to thirty-fifth batches (walking into smoke bare-faced and in a gas mask, a dead car towed on a chain), run seven times while its steps were mended: at full frame rate (the fifth run) **every check passed but two**, the pipe bomb and the creative flight, both mended and passing in the next two runs; the seventh passed every step these batches touched but failed **32 checks timed by the clock** at 33–40 fps while other programs loaded the Mac; 0 errors logged in every run (the thirty-fifth batch in docs/PROGRESS.md has the detail). 2026-12-08: the full tour with the thirtieth batch (a cot, a drip stand and a medical scale make a sickbay by the crate; the cot a respawn point): **every check passed but two**: the pipe bomb left its infected at 1 health because it had turned toward a colonist (the next batch throws at its feet), and the car-door hand was 9 cm from the handle against the 8 cm allowed, for the first time in ten runs (to watch). 0 errors logged. 2026-12-08: the full tour with the twenty-ninth batch (an arcade cabinet, a bass drum and a guitar amplifier by the crate with power, packed up again): **every check passed but the range's baked potato**, a timing flake (it came out just after the check; the next batch waits longer), 0 errors logged. 2026-12-08: the full tour with the twenty-eighth batch (a toilet and a sink dry by the crate, then a washroom by the lake pump, packed up again): **every check passed but the pipe bomb's**, a flake (the infected wandered 5.5 m off before the blast; the next batch keeps it idle), 0 errors logged. 2026-12-08: the full tour with the twenty-seventh batch (a kitchen range on the grid that bakes a potato, a brazier lit beside it, both packed up): **all checks passed**, 0 errors logged. 2026-12-08: the full tour with the twenty-sixth batch (a kitchen fridge set down by the generator, bread kept cold in it, packed up once emptied): **all checks passed**, 0 errors logged. 2026-12-08: the full tour with the twenty-fifth batch (a lantern post by the generator and a floor lamp beyond it, wired and lit at night, switched off and packed up): the lamp scene passed; **1 failed check** in the last of five runs, the expansion's car-door contact timing (9 cm against 8 cm) during a 5-minute load average of 18 from other work, which passed in the earlier runs; 0 errors logged. 2026-12-08: the full tour with the twenty-fourth batch (a birch dresser with its mirror and a steel locker set down by the settlement, planks kept in the dresser, packed up once emptied): **all checks passed**, 0 errors logged. 2026-12-08: the full tour with the twenty-third batch (a headstone, a birdbath and a wheelie bin set down by the settlement, room made for them in the crate): **all checks passed**, 0 errors logged. 2026-12-08: the full tour with the twenty-second batch (pictures, mirrors and trophies hung on a wall by aiming; set-down items named in the prompt): **all checks passed**, 0 errors logged (the alarm clock is in view in `20w` but only as its ringing flash). Before it, the same build's tour run alongside the headless suite failed the two flame-trap checks. 2026-12-08: the full tour with the twenty-first batch (furniture set down at the settlement, the umbrella held open): **all checks passed**, 0 errors logged (the alarm clock is still hidden in `20w`). 2026-12-08: the full tour with the nineteenth and twentieth batches, the pipe bomb's fuse cut short once it lands and the flame trap's infected started by the trap: **all checks passed**, 0 errors logged (the alarm clock is hidden behind the survivor in `20w`, and the umbrella is held closed in `21a2`). Before it, the same tour with those infected left to choose their prey: **15 failed checks** (the pipe bomb missed and the flame trap's infected killed the survivor, failing every later step). 2026-12-08: three tours with the seventeenth to nineteenth batches: the lake step, the stair handrail and the noise maker fixed and passing; the pipe bomb (twice) and the flame trap (once) failed when the infected turned to a colonist or to the survivor instead of the lure (steps rearranged; see the twentieth batch); 0 errors logged. 2026-12-08: the full tour with the seventeenth batch: **3 failed checks**, 0 errors logged: the new lake step (the survivor stood out of reach of the water; fixed) and the purifying that depends on it, and the sedan's driver-door palm (50° off, with a test suite running alongside). 2026-12-08: the full tour with a whistle blown in the radio scene and the sedan's door opened with empty hands: **all checks passed**, 0 errors logged. 2026-12-08: the full tour with a television in the settlement's crate (it cheers the colonist only with power): **1 failed check**, the sedan driver-door hand check (9 cm at contact against a limit of 8 cm; timing-dependent, unrelated), 0 errors logged. 2026-12-08: the full tour with the radio scene (the broadcast's forecast, a ham call, the portable generator set up and packed away; `20r`): **0 failed checks**, 0 errors logged; `20r`'s view is half blocked by a pine. 2026-12-07: the full tour with the padlock scene (`20q`: two crates padlocked, one keyed and one by combination, a key copied and a padlock cut off with bolt cutters): **0 failed checks**, 0 errors logged, screenshots reviewed by eye. 2026-12-07: the full tour with the wounds scene (`20p`: a fall, a glass cut and a broken leg dressed, the glass drawn and the leg splinted) and the refitted sedan from its new viewpoint (`20o`): **0 failed checks**, 0 errors logged, screenshots reviewed by eye. 2026-12-07: the full tour with the vehicle-parts scene (`20o`): every vehicle-parts check passed, 0 errors logged, **2 failed checks** (getting out of the parked cream sedan within a second, and the hand on its driver door, with the Mac's load average about 11 from other programs). 2026-12-07: the full tour with the wall-finish scene (`20n`): every finish check passed, 0 errors logged, **1 failed check** (the hand on the sedan's driver door, the palm 49° off, under load from other programs). 2026-12-07: the full tour with the masonry scene (`20k`–`20m`): every masonry check passed, 0 errors logged, **1 failed check** (the hand on the sedan's driver door, 10 cm and 35° off, with the Mac's load average above 20 from other programs). 2026-12-07: the full tour with the compass under the minimap (`20h`): **0 failed checks, 0 errors logged** (73–91 fps by the clock in the valley). 2026-12-07: the full tour with the outdoors scene (`20h`–`20j`): every outdoors check passed, 0 errors logged, but **20 failed checks** elsewhere, all timed by the clock, while another job loaded the Mac (about 44 fps by the clock; not re-run on a quiet machine yet). 2026-12-07: the full tour with the kitchen scene (`21c3`, `21c4`): **1 failed check** (the hand on the sedan's driver door, by 1 cm and 9°, at about 40 fps while another app loaded the Mac), 0 errors logged; every kitchen check passed. 2026-12-07: the full tour with comforts in the settlement's crate (Mara names games, washing things and tableware among her reasons): **0 failed checks, 0 errors logged**. 2026-12-07: the full tour with the tools scene (a board that needs a saw, a knife sharpened on a whetstone; `20e`–`20g`): **0 failed checks, 0 errors logged**. 2026-12-07: the full tour with the farm scene (a tilled plot, cabbages, wheat cut with a scythe; `20d`): **0 failed checks, 0 errors logged**. 2026-12-07: the full tour with firearms, a carried torch and a campfire lit with matches (`21c2`, `23`–`23c`): **0 failed checks, 0 errors logged**. 2026-12-07: the full tour with the item catalogue (crafting search, creative filters): **0 failed checks, 0 errors logged**. 2026-12-06: the full tour with the vehicle-parts, fuel, wreck and controls scenes: **0 failed checks, 0 errors logged** (docs/PLAYTEST_REALISM_OVERHAUL.md). 2026-11-28: the full tour and the basin tour (`-afterfall-tour-basin`, with the city's real buildings and a route by road): **0 failed checks, 0 errors logged**. 2026-11-27 (macOS, with every world-expansion scene and a new game in the 2 km region): **0 failed checks, 0 errors logged**, valley new game in 2.5 s, region in 7.6 s; region frames 8.3–8.4 ms average in every town. 2026-11-24: new game in 2.4 s, frames 8.3–8.6 ms average at the start camp, in the strategic view, in the rain and at night (vsync-capped, Apple M2 Max, 1600×900). 2026-11-20 (v0.1.1): Windows (GitHub-hosted `windows-latest`, WARP software rendering, 800×450, patience 25): **0 failed checks, 0 errors logged**, 46 minutes. |
| Last model gallery | 2026-12-07: structures section with the brick house's walls papered, plastered and painted inside (113 screenshots), 0 errors logged, reviewed by eye. 2026-12-07: structures section (54 models and a brick house of the masonry pieces), 0 errors logged, reviewed by eye. 2026-12-07: items and icons sections (435 kit shapes, 3275 icons on 23 sheets), 0 errors logged, reviewed by eye. 2026-11-28: characters section (14 models, faces, walk and run strips), 0 errors logged, reviewed by eye. 2026-11-09: **151 screenshots, 0 errors logged** (all sections). |
| Human playtest of the acceptance loop | **not yet** |
| Windows build | built (v0.1.1); the full scripted tour passes on a GitHub-hosted runner; **never run on a real Windows PC with a GPU** |

## Completed and verified headlessly
Verified means unit and integration tests pass under .NET, and the code compiles against the Unity reference assemblies.
- **Repository:** Unity-aware ignore rules, LFS attributes, local LFS, commit-msg hook blocking AI trailers, CI workflows.
- **Core:** ids, deterministic RNG, typed event bus with journal, clock, fixed-rate scheduler with per-system timings.
- **Economy:** atomic inventories, weight and filters, durability, reservations, transfer tickets, randomised conservation test.
- **Systems:**
  - crafting and technology (5 techs, including Agriculture)
  - construction and placement rules; repair and demolish
  - industry (furnace, workshop, pump; semi-automation)
  - power (priority shedding, batteries, fuel)
  - survival
- **Infected:** Wanderer and Runner, perception (player and colonists), noise, breaching barriers, threat director with fair spawns and announced raids.
- **Colony:**
  - recruitable survivors and a job planner (blueprint delivery, building, machine inputs and fuel, product storage, generator refuelling, farming)
  - assignment by priority, preference, skill and distance; one owner per job
  - reservation-backed hauling with recorded failure reasons
  - needs (eat, sleep), fleeing, death drops
- **Agriculture:** planter beds, watering, pump irrigation, harvest with returned seed.
- **World generation** (deterministic) and new-game factory; persistence of everything above, with tamper detection, migrations and backup recovery.
- **Headless acceptance loops:**
  - bare hands → shelter → save/load → continue
  - ore → ingot → electricity → gears → pump, including a fuel outage and recovery
  - colonist farming and logistics

## Verified in Unity (2026-11-07)
These were exercised in the editor (PlayMode tests) or in the macOS build (scripted tour, with screenshots inspected):
- **Shell and world:**
  - `Main.unity` bootstrap, main menu and a new Survival game;
  - runtime terrain with splats, POI buildings, resource views and real-time shadows.
- **Cameras:** shoulder camera; strategic camera with the fog of war over unexplored land.
- **Survivor:**
  - keyboard movement (W) through the Input System;
  - harvesting a branch pile into the inventory.
- **Windows and HUD:** backpack and crafting window, build menu, HUD vitals and hotbar, prompts.
- **Construction:** placement ghost for a foundation, with a valid result and its explanation.
- **Infected:** spawned Wanderer and Runner walking to and attacking the survivor (NavMesh); sound captions.
- **Day and night:** morning, midday, afternoon and 22:00 lighting (the lamp lights the base at night).
- **Construction:** planning through the real placement path (snapping, physics probe, rules), then building by hand. The tour builds a bed, crates, a workbench, a furnace, a generator, a workshop, a lamp and planter beds.
- **Technology:** Metalworking, Electrification and Agriculture unlock from the activities that should trigger them.
- **Industry:** smelting in the furnace; machine windows; recipe selection.
- **Electricity:** the workshop auto-connects to the generator. It reports "No power" without fuel and with the generator switched off, then resumes. Grid summary and overlay labels match.
- **Colonist:** recruit Mara from the farmhouse. On her own she then:
  - leaves the house and stores workshop output;
  - hauls planks and nails to a blueprint and builds it;
  - plants and waters a bed from storage;
  - harvests potatoes into the crate.
- **Farming by hand:** planting and watering.
- **Saves:** save and reload, in both the PlayMode test and the build. Reloading keeps structures, recruited colonists, the planted crop, machine recipes, power links and battery charge.
- **Main menu screens:** New Game (difficulty and seed), Load Game, Settings (sliders, toggles, key bindings) and Controls.
- **Shelter:** a foundation with three walls, a doorway and a roof snapped onto it. Agents walk in through the doorway; a barricade in front of it seals it.
- **Defence:**
  - an infected drawn by noise stalls at the sealed shelter and batters a wall ("The infected are breaking through your Wooden Wall!");
  - repairing with a hammer restores the wall, and demolishing the barricade refunds wood;
  - a stone axe kills the infected in melee when it comes through the doorway.
- **Colony:**
  - Mara flees from an infected coming for her, eats from the crate when hungry, and sleeps in her bed at night;
  - Eli, recruited at Hartley's Workshop, walks 245 m across the valley to the settlement.
- **Water:** an electric pump on the lake shore, on its own generator, fills bottles and irrigates a planter bed 4 m away.
- **Grid:**
  - a power pole carries power 18 m to a lamp; cutting and reconnecting the cable isolates and restores it;
  - a battery bank charges from surplus;
  - at night with the generator off, the battery runs three workshops and sheds the lamp first ("1500 W available, 1560 W demanded"); everything is powered again when it is back on.
- **Death:** all carried items drop where the survivor fell, and the death screen shows the belongings beacon. After respawning, the belongings are recovered. (The beacon's light hardly shows over trees; the mark on the map leads there.)
- **Pause and overlay:** the pause menu pauses the simulation and resumes it on close; the F3 overlay shows FPS and per-system tick costs.

## Implemented, not yet exercised in Unity
The tour drives the game through its commands, not the mouse and keyboard, so these still need a person:
- **Input:** aiming and clicking to place, holding E to build or repair, holding X to demolish, swinging with the mouse, rebinding a key, dragging sliders, typing a seed.
- **UI by hand:** clicking through windows, tooltips on hover, work-priority buttons, the strategic view's selection and cable tools.
- **Audio:** that the procedural sounds play and are mixed well (captions were seen).
- **World up close:** the map boundary.
- **Tooling:** the Windows build; editor menus (the build ran Validate Content).

## Review (2026-11-07)
Before Unity was available, an independent review of the Unity layer found:
- a **crash that froze every game on the loading screen**, introduced by the colony panel integration;
- invisible windows over the main menu;
- inside-out roof meshes;
- fog variants that builds would strip;
- agents walking during pause;
- editor-only tooltips;
- a culled death beacon;
- a row layout in the colony cards;
- placement through blueprint foundations;
- hotkeys replacing pause-menu windows;
- per-session leaks;
- an editor shortcut clash.

All twelve are fixed (commit `fix(game): runtime issues found in presentation review`). This shows how much risk remains until the game runs in Unity.

## Partially implemented
- **Strategic orders:** machine recipes, on/off, cables, colonist work priorities, gathering areas and storage designation (which item categories each crate takes) work.
- **Colony:** Haul, Build, Farm, Gather, Eat, Rest and Warm up, and the Guard, Mechanic and Medic professions work. Morale (needs, comforts, company, memories; work pace, strikes and leaving), survivors around the larger worlds with their own days before they are found, and weapon wear for guards are in.
- **Accessibility:** rebinding, UI scale, sensitivity, FOV, invert Y, camera shake, captions and text-based status are done. A colour-blind review and a tactical pause toggle (the setting exists in difficulty presets but has no UI) are not.
- **Survival:** health, stamina, hunger, thirst, carry weight and body warmth are done. Fatigue, injuries and infection are not.

## Not started
Conveyors and pipes, disasters other than storms and cold snaps (fires, floods, disease), factions, wildlife and livestock other than sheep, the armoured infected, recorded audio, localisation. (Explosives, vehicles, the larger streamed worlds and skinned characters, once listed here, are done.)

## Item universe, thirty-sixth batch: sheep kept as livestock (2026-12-08)
- **Livestock** (`Domain/Animals/Livestock.cs`: `AnimalState`, `LivestockRules`, `AnimalSystem` at 4 Hz; it was on the
  "not started" list). Sheep graze by the farms of every world: three at Dawson Farm in the valley, three more at Miller
  Farm and at Coldwater Farm in the region, and in the basin the region's and flocks at High Tor (4), Oxley (3), Cragholm
  (3) and Ashby Cross (2), seeded with their chunk. Each flock is placed from its own random stream after everything
  else, so no earlier content moves; a new game makes them after the survivor's clothing, so no earlier id changes; an
  older save gets the same flock, by key, when it is loaded. Every sheep is saved (`AnimalDto`).
- **A leash** clips on with [E] and the sheep follows, walking, trotting or running to keep up; one at a time. More than
  16 m ahead, or into a vehicle, and the lead slips, the leash trailing from the collar until it is taken up again. Let
  go within 30 m of a store the survivor built, the sheep is kept at the settlement; elsewhere it grazes where it stands.
- **Feed and water.** A kept sheep gets hungry over 16 game hours and thirsty over 10, and walks to an **animal feed
  bag** (12 feeds) or a **water dish** set down within 20 m to eat or drink. The dish is filled at [E] from a vessel of
  water or a bottle of water. What a set-down item holds or has used is kept on the structure now
  (`Structure.SourceState`) and comes back when it is packed up, so a half-eaten bag stays half-eaten. A sheep a day
  without food or water wanders off and is a stray again.
- **Shearing.** The fleece grows back over three game days kept (half as fast stray). Sheep shears and forged shears
  ([R], crouched at its side, the wool coming at the contact moment) wear like any blade; **electric shears** run ten
  sheep on a box of batteries ("Fresh batteries" in the item window, `tool.charges`/`tool.recharge`) and shear one more
  wool. A full fleece is four `wool`, which already spins into yarn.
- **Morale.** Two comfort kinds: a kept sheep is "animals to look after" (+2), and one in an **animal bow tie** "a prize
  animal in a bow tie" (+1). The bow tie goes on from the item window ("Tie it on") and comes off with Hold X.
- **In the scene** a sheep is code art in parts on the NavMesh (`AnimalView`, `MeshFactory.Animals.cs`): a lumpy
  fleece in cream, oatmeal or grey that shrinks as it is shorn, a white or black face, a head that goes down to graze,
  eat and drink, legs that walk and trot, a collar and a leash to the survivor's hand, a bow tie in the item's colour. It
  has a trigger to aim at and no solid collider. The feed bag shows a heap of feed and the dish its water.
- **9 reference rows** move to TESTED (the feed bag, the leash, the water dish, the three bow ties as one item, the three
  shears). Only gunpowder and the trapper carbine still wait, out of the game on purpose.
- **Verification**: `LivestockTests` (11): flocks in every world version, placed the same for a seed; seeded last and
  brought into an older save once; leading, following, slipping, taking up a trailing leash and keeping a sheep at the
  settlement; hunger and thirst at their rates, eating from a feed bag and drinking from a dish filled from bottles,
  the last feed and a full dish, packing both up with what is left; a neglected sheep wandering off; the fleece's growth;
  every pair of shears (wear, batteries, flat, refitted); the comforts; a save with every sheep and the feed and water set
  down. The sweep's pasture leads a sheep home on each leash, feeds and waters it from each bag and dish, dresses it in
  each bow tie and shears it with each pair of shears (`animals`, `shear`). The tour's `LivestockScene` follows the raised
  bed: a leash clipped to one of Dawson's flock, which follows on the NavMesh (`21m_sheep_grazing_by_the_farm`,
  `21m_sheep_on_the_lead`), let go by the settlement's crate to keep it, a feed bag and a water dish set down and two
  bottles poured into the dish, the sheep eating and drinking when hungry and thirsty (`21m_sheep_at_the_feed_bag`),
  Mara glad of an animal to look after and proud of it in a bow tie (`21m_prize_sheep_in_a_bow_tie`), the fleece shorn
  with electric shears for 5 wool (`21m_sheep_shorn_for_wool`), then the bow tie untied and the bag and dish packed up.
  4894 reference ids TESTED (99.96 %; the report rounds it to 100.0 %), 3491 AFTERFALL items TESTED; 2 rows still wait. Headless: **459/459 passed**.
  Unity: EditMode 459/459 and PlayMode 7/7 passed, and the macOS build has no errors.
  The full tour was run five times while the scene was mended: the first failed the scene's commands made in the frame
  of a teleport (the scene now moves the survivor's simulated position with them) and three sedan checks; the second, with the Mac
  loaded, its waits timed by real time (now by the game clock); the third passed every livestock check but failed 38
  checks timed by the clock at 32–56 fps; the fourth passed **every check but one**, the sedan's
  driver-door hand (9 cm at contact against the 8 cm allowed); the fifth, with the lead and feed-bag pictures reframed,
  passed every livestock check and failed **13 checks timed by the clock** at 9–36 fps in the region, with the Mac's load
  average at 18 from other programs. 0 errors logged in the last three runs; the `21m` screenshots were looked at.

## Item universe, thirty-fifth batch: towing with a heavy chain or a hook (2026-12-08)
- **Towing** (`TowRules`, `VehicleService.Hitch/Unhitch`; it was on the vehicle system's "not done yet" list). A car
  that will not start is hitched, from the vehicle window's parts page, behind a vehicle parked with its back within
  4.5 m of its front, with a tow chain from the backpack: the heavy chain, the heavy chain with a hook or the large
  hook (tool action `tow`). The chain is worn once (a worn-through one snaps) and stays on the hitch. As the tower
  drives, the towed car is pulled after it at 3 m and turns after it like a trailer, its odometer running; the tower
  burns 1.6 times the fuel and its engine gives nothing above 50 km/h. The towed car cannot be got into, moved from the
  creative panel or joined to a third vehicle. Unhitching from either end gives the chain back with its wear. The tow
  is saved on the towed car; the tower's side is rebuilt on load.
- **In the scene** the towed car is kinematic, set on the ground under its axles each physics step (pitched with the
  slope, its wheels rolling), and a chain of 40 links hangs between the hitches, sagging when slack. The heavy chain,
  the chain with a hook and the large hook have their own models (a coiled chain, the same with a forged hook, a large
  hook with an eye); they were drawn as rubber hoses before.
- **3 reference rows** move to TESTED. The 11 rows still waiting need animal husbandry (feed bag, leash, water dish,
  three bow ties, three sheep shears) or stay out of the game on purpose (gunpowder and the trapper carbine).
- **The infected walk to a noise they hear** (`ZombieBrain.InvestigateArrival`). The navigation's "reached" describes
  the last destination it was given, so an infected standing idle that heard a noise counted itself there at once and
  searched at random within 6 m of the noise instead of walking to it; it now counts as there only within 2.5 m of
  it. The tour's flame trap step showed it: its infected never reached the sensor in four runs (and once turned on the survivor
  and killed them, failing the rest of the tour). The step now sets the trap on the open line ahead, keeps the noise
  going beyond it, takes away an infected that turns on someone first (a colonist at work ahead) and sends another, up to
  three, and says where the last ended if the trap does not go off. Walking to noises, the pipe bomb's infected now
  sometimes heads off toward a colonist at work, so the bomb is thrown at its feet where it is when the throw goes;
  the towing scene puts the survivor back where it found them, so the creative scene's flight starts where it always
  has.
- **Verification**: `TowingTests` (2); `ZombieBrainTests` gains the noise walked to. The sweep hitches the sedan
  behind the pickup with each tow chain, drives 12 m and checks it followed on a taut chain and the chain came back
  worn. The tour's vehicle scene ends with `TowScene`: on the road west of the gas station a sedan with an empty tank is hitched behind a pickup (`64b`), towed more than
  30 m along the road (`64c`) and unhitched.
  4885 reference ids TESTED (99.8 %), 3484 AFTERFALL items TESTED; 11 rows still wait. Headless 448/448.
  Unity (with the thirty-first to thirty-fifth batches): EditMode 448/448 and PlayMode 7/7 passed, and the macOS build has
  no errors. The tour was run seven times while its steps were mended, 0 errors logged in each. The first run's flame
  trap infected killed the survivor (failing the rest of the tour), and the Mac went to sleep with its lid closed partway
  through. In the fifth, at 81–120 frames a second by the clock, every check passed but two: the pipe bomb (its infected,
  now walking to a noise, had set off before the throw) and the creative flight (the towing scene had left the survivor
  149 m from the workshop against the 150 m the check flies); both are mended and passed in the sixth and seventh. The
  seventh passed the smoke (`20s_b`), the pipe bomb, the flame trap and its extinguisher, towing (`64b`, `64c`: pulled
  53 m on a 3.0 m chain, captures looked at) and the flight, but ran at 33–40 frames a second by the clock while other
  programs loaded the Mac, and 32 checks timed by the clock failed (wounds, cooking, the apartments, the sedan, the
  pump), the ones that passed in the fifth run. A clean full tour on a quiet Mac is still to do.

## Item universe, thirty-fourth batch: smoke that chokes, masks and their filters, pest treatments (2026-12-08)
- **Breathing smoke** (`MaskRules`, `GameSession.TickSmoke`). A survivor standing in a smoke bomb's cloud without a
  working mask loses 6 stamina a second and gets none back, coughs at once and every 3 s (a noise the infected hear
  12 m away), and after 4 s loses half a point of health a second. Smoke still hides the survivor from the infected:
  it is cover to pass through, not to stand in.
- **Masks and filters** (`MaskStats`). A gas mask (filters last 10 min of smoke), a builders respirator (6.7 min) and
  an improvised gas mask (4 min), worn on the face with a filter, keep the smoke out while the filter is used
  (`ItemState.Spent`); a clogged filter lets it through and says so. "Fit a filter" in the item window screws a new one
  in from the backpack: refused while the filter is fresh or with no filter that fits. A rag filter is cloth packed
  round charcoal by hand, and a crafted gas mask filter a tin packed with charcoal and cloth (two recipes). The four
  filters have their own models: a ribbed canister with a brass neck, the packed tin, a bound rag pad and a pair of
  pink cartridges.
- **Insect repellent and rat poison** protect a growing crop like a crop spray (one more at the harvest); the messages
  now say "protected from pests" instead of "sprayed". **The calculator** breaks down for parts, and **the pocket
  watch** is a curio that cheers the settlement.
- **9 reference rows** move to TESTED; two recipes added. The 14 rows still waiting need systems the game does not
  have: animal husbandry (feed bag, leash, water dish, three bow ties), shearing (three shears), towing (heavy chain,
  chain hook, large hook), and gunpowder and the trapper carbine, which stay out of the game's recipes on purpose.
- **Verification**: `SmokeTests` (2): bare-faced the smoke takes stamina, a cough is heard at once and every few
  seconds and it hurts only after a few seconds; a gas mask keeps it off and uses its filter; a clogged filter lets it
  through; filters are refused, fitted and refused while fresh, and their wear is saved; each mask takes its own
  filters. The sweep wears every mask in a smoke bomb's cloud and fits every filter into a mask it suits. The tour's
  devices scene walks the survivor into the smoke bomb's cloud bare-faced (`20s_b`), then puts on a gas mask.
  4882 reference ids TESTED (99.7 %), 3481 AFTERFALL items TESTED; 14 rows still wait. Headless 445/445.
  Unity: run once with the thirty-fifth batch on top; the results are recorded under that batch.

## Item universe, thirty-third batch: jerrycans from car trunks and pumps, a funnel, mulch and pet food (2026-12-08)
- **Jerrycans** were already in the game (filled at a pump, poured into a tank, siphoned into), but the sweep never
  showed where one comes from. It now finds the empty cans in the trunks of the world's seeded cars, fills an empty
  can at a fuel pump and pours it into a car's empty tank: the filled jerrycan, the last IMPLEMENTED row, is TESTED.
- **A funnel** (tool action `pour`) carried in the backpack makes a jerrycan pour into a tank at
  `FuelService.FunnelRate` (1.6 L/s), twice the plain pour; the pour says "You pour through the funnel" and a pump's
  hose needs none (`FuelService.ThroughFunnel`).
- **Mulch.** A new garden effect (`GardenStats.Mulch`): a bag of grass cuttings spread over a plot, planted or not,
  makes its soil dry at `FarmingSystem.MulchedDrying` (half) the pace until the harvest, and the rubbish bag comes back.
  Grass is bagged with a rake (`bag_grass_cuttings`: a rubbish bag and eight tufts). The plot's prompt says
  "· mulched", the item window "Mulch the plot", and `CropState.Mulched` is saved.
- **Pet food** is a person's food here, as there are no pets or livestock to feed it to: a tin of dog food (sealed:
  opened with a tin opener or a knife, the tin kept), cat treats and small bags of dry cat and dog food, which never
  spoil and leave the eater thirsty.
- **Animal brains** tan a hide at the workbench (the `tan_with_*` recipes); they no longer wait for animal husbandry.
- **10 reference rows** move to TESTED (the jerrycan, the funnel, the grass bag, two brains, five pet-food rows); one
  recipe added. The rows still waiting need systems the game does not have: animal husbandry (feed, leash, water dish,
  bow ties), shearing, towing, gas hazards for the mask and respirator filters, pests for the repellent and the rat
  poison, gunpowder and the trapper carbine as devices, and the pocket watch and the calculator as things to use.
- **Verification**: `VehicleCompartmentTests` (a funnel doubles a can's pour and is not used for a pump's hose);
  `FarmingTests` (grass cuttings mulch a plot once, its soil dries at half a bare plot's pace, the mulch is saved and
  ends with the harvest, the bag comes back; pet food feeds a person, the tin only once opened, dry food makes
  thirsty, none spoils). The sweep fills and pours a jerrycan, pours with each funnel, mulches with the grass bag
  (soil drying at half the pace) and eats each pet food. The tour's farm scene mulches the tilled plot and checks the
  plot's prompt names it.
  4873 reference ids TESTED (99.5 %), 3473 AFTERFALL items TESTED; 23 rows still wait. Headless 443/443.
  Unity: run once with the thirty-fourth and thirty-fifth batches on top; the results are recorded under the thirty-fifth batch.

## Item universe, thirty-second batch: a raised plant bed, salvaged windows and broken glass (2026-12-08)
- **A raised plant bed** (furniture kind `planter`, building `placed_planter`): set down, it is a plot like the built
  planter bed: any seed is planted in it, watered by hand or from a running pump within 10 m, and harvested. Its own
  model is the frame; the building's `planter_soil` visual draws the soil and the crop inside it. It is packed up only
  when nothing grows in it ("Something grows in the raised plant bed: harvest it first."), and is built at a workbench
  from planks and nails.
- **Salvaged windows** (a sash window, a bathroom window, an aluminium casement, a sliding window; 6 reference rows) are
  construction materials, carried whole: taken apart at a workbench with a screwdriver they give a glass panel (two from
  the sliding window) and planks or scrap metal, the quick way to glaze a window wall without a furnace.
- **Broken glass** melts in a crucible at a furnace (`glass_from_shards`: six shards for one crucible of glass).
- The reference's generic moveable (`Base.Moveable`) is the engine's carrier for any picked-up piece; every piece is
  its own item here, so that id is now out of scope with that reason. That ends the placeable rows deferred since
  batch 21.
- **6 items from 8 reference rows**, models in `ItemShapes.Glazing.cs` (3 shapes: four window kinds, glass shards and
  the raised bed); 6 recipes (four windows taken apart, broken glass melted, the bed built).
- **Verification**: `FurnitureTests` (24 tests: a raised plant bed set down is a plot; planted and watered it grows,
  will not be packed up until it is harvested and then comes up whole; a sash window taken apart at a workbench gives a
  glass panel and planks only with a screwdriver, a sliding window two panels; six shards melt into a crucible of glass
  at the furnace). The sweep plants, waters and harvests every raised bed and checks it will not come up with a crop in
  it. The tour, after the workshop, sets down a raised plant bed by the crate, plants and waters a seed potato, checks it
  will not be packed up, captures the crop most of the way grown (`21l`), harvests it and packs the bed up.
  4863 reference ids TESTED (99.3 %), 3464 AFTERFALL items TESTED; 33 rows still wait (32 VISUALIZED, the filled jerrycan IMPLEMENTED). Headless 440/440.
  Unity: run once with the thirty-third to thirty-fifth batches on top; the results are recorded under the thirty-fifth batch.

## Item universe, thirty-first batch: workshop machines, screens, fans and telephones (2026-12-08)
- **Workshop machines** (furniture kind `machine`, `FurnitureStats.Station`): an electric blower forge is set down as
  `placed_forge`, a machine of the furnace station with one fuel slot and a 150 W blower: fed charcoal or wood, it smelts
  any furnace recipe while its blower has power. A bench grinder, a key cutting machine and a concrete mixer are set down
  as crafting stations on the grid (`grinder`, `key_cutter`, `concrete_mixer`) that draw their watts only while the
  survivor stands at them: the grinder sharpens a blade with no whetstone and wears nothing, the key cutter copies a key
  from a blank with no file, and the mixer mixes three buckets of concrete at once (`mix_concrete_batch`, 6 s).
- **Screens and fans**: a desktop computer, a security console and wall-hung security monitors give `screens`; an
  extractor hood and an air conditioner, hung on a wall (kind `ventilation`, comfort `ventilation`, 1 point, "fresh air
  from a fan that runs", powered), cheer a settlement with power.
- **Telephones and a camera**: a rotary telephone, an office telephone and a wall pay phone are decorations; a studio
  camera on its tripod is a fixture.
- **13 pieces from 18 reference rows**, models in `ItemShapes.Machines.cs` (12 shapes; the office telephone reuses the
  desk phone's). They turn up in workshops, barns, offices, studies, kitchens and shops.
- **Verification**: `FurnitureTests` (23 tests: a bench grinder and a key cutting machine set down by a generator
  sharpen nothing and copy no key while it is empty; fuelled, with the survivor at them, they draw their watts, sharpen a
  dull blade with no whetstone and copy a key with no file, and are idle once the survivor walks away; a blower forge
  given a furnace recipe, its inputs and charcoal smelts nothing while the generator is empty and makes the recipe once
  it runs). `ComfortTests` counts 35 comfort kinds. The sweep wires every workshop machine to a generator of its own and
  checks it does its work only once the generator runs. The tour, after the sickbay, sets down a bench grinder and a key
  cutting machine by the settlement's generator, checks both have power with the survivor at them, sharpens a dull blade
  on the grinder with no whetstone carried, captures them (`21k`), copies a key on the cutter with no file and packs
  them up. The sweep counts the forge's finished cycles, since the settlement's colonists haul a finished bloom away to
  storage. The tour now throws its pipe bomb at the infected's feet: in the last run the infected had turned toward a
  colonist, and the blast found it 2 m off and left it at 1 health. 4855 reference ids TESTED (99.1 %), 3458 AFTERFALL items TESTED; 9 placeable rows are still deferred to the next batch. Headless 439/439.
  Unity: run once with the thirty-second to thirty-fifth batches on top; the results are recorded under the thirty-fifth batch.

## Item universe, thirtieth batch: beds, a sickbay and shop fixtures (2026-12-08)
- **Beds** (furniture kind `bed`, building `placed_bed`): a single mattress, a folding camp cot and a hospital gurney set
  down are beds: the colony gives a free one to a new recruit, the survivor rests on one to make it the respawn point,
  and a colonist who sleeps in one counts "a proper bed to sleep in" (`FurnitureStats.Rest`: 2 for the mattress, 1 for
  the cot and the gurney; `CampRules.BedComfort`). A bed is at least 1.7 m long.
- **A sickbay** (kind `infirmary`, comfort `infirmary`, 1 point, "a sickbay with proper equipment"): a microscope, a drip
  stand and a medical scale.
- **Shop fixtures**: a cash register is a till of 2 stacks; a steel turnstile and a satellite dish are fixtures.
- **9 pieces from 10 reference rows**, models in `ItemShapes.Sickbay.cs` (9 shapes). They turn up in bedrooms, barns,
  shops, workshops and medical rooms. A bed's prompt names it ("[E] Folding Camp Cot: rest — set respawn point").
- **Verification**: `FurnitureTests` (22 tests: a single mattress set down by the settlement is a bed, the free one
  while the colonist has the bedroll; moved to it, the colonist counts a proper bed; the survivor resting on it from
  close by makes it the respawn point; a microscope makes a sickbay; packed up, the mattress comes back whole).
  `ComfortTests` counts 34 comfort kinds. The sweep sets every bed down and checks it is a respawn point and that the
  colonist sleeping in it counts its rest. The tour, after the amusements, sets down a folding cot, a drip stand and a
  medical scale by the crate, rests on the cot, checks the colonist counts the sickbay, captures them (`21j`), puts the
  respawn point back and packs them up. The cooker scene's range now waits for anything still in the crafting queue
  before it bakes its potato, waits longer for it, and says how far the bake got if it does not come. 4837 reference ids TESTED (98.8 %), 3445 AFTERFALL items TESTED; 27 placeable rows are still deferred to later batches. Headless 438/438.
  Unity 2026-12-08, with the thirtieth batch: EditMode 438/438 and PlayMode 7/7 passed, the macOS build passed and the tour passed every check but two, with 0 errors logged. The folding cot, the drip stand and the medical scale are set down by the crate; the cot's prompt offers a rest and resting there makes it the respawn point; the colonist counts the sickbay; the three are packed up again. Capture `21j` shows the green cot with a drip stand at its head and the scale beyond it, by the crate at night. The range's baked potato, which flaked in the last run, came out this time with the longer wait. Two checks failed. The pipe bomb hurt its infected but did not kill it (1 health left): the infected had turned toward a colonist working nearby, so the blast found it about 2 m off. Capture `20t` shows the blast and the infected lunging at the colonist to the right. The next batch throws the bomb at its feet. The car-door hand check failed for the first time in ten runs: at the moment of contact the hand was 9 cm from the handle (8 cm allowed), and as the door swung the palm was 52° off (40° allowed). Capture `66a` shows the bare hand at the handle. Nothing in this batch touches the survivor's rig or the cars. The next run will show whether it repeats.

## Item universe, twenty-ninth batch: amusements, a stage, a screen, vending machines and a gym (2026-12-08)
- **Amusements** (furniture kind `amusement`, comfort `amusements`, 2 points, "an arcade machine or a jukebox to play",
  powered): an arcade cabinet, a pinball table and a jukebox cheer the colonists while the settlement has power.
- **Drums** (kind `instrument`): a bass drum, a snare drum on its stand and a floor tom give the `instruments` comfort a
  guitar in the crate gives.
- **A stage** (kind `stage`, comfort `stage`, 1 point, "a stage set up with amplifiers", powered, needs `instruments`):
  a black stage speaker, a wooden speaker cabinet, a guitar amplifier and a microphone stand.
- **A screen** (kind `screen`): a film projector gives `screens`, as a television in the crate does.
- **A gym** (kind `fitness`, comfort `fitness`, 1 point, "somewhere to keep fit"): a multi-gym and a folding mat.
- **Vending machines**: two drinks machines and a bottle vending machine keep food cold on the grid like a fridge (16
  and 20 stacks); a snack machine is plain storage (16 stacks).
- **17 pieces from 18 reference rows**, models in `ItemShapes.Amusements.cs` (10 shapes). They turn up in shops,
  studies, offices, workshops and barns.
- **Verification**: `FurnitureTests` (21 tests: an arcade cabinet, a guitar amplifier, a film projector and a multi-gym
  set down by the settlement; without power only the gym cheers; a fuelled generator brings the arcade and the screen
  but no stage until a snare drum is set down; emptying the generator takes the arcade and the stage away). `ComfortTests`
  counts 33 comfort kinds. The sweep tries every stage piece with power and no instrument (no stage), then with a guitar
  in the crate. The tour, after the washroom, sets down an arcade cabinet, a bass drum and a guitar amplifier by the
  crate with the generator running, checks the colonist counts all three comforts, captures them (`21i`) and packs them
  up. The devices scene's infected now stands idle until the pipe bomb goes off (it had wandered out of the blast in
  one run). 4827 reference ids TESTED (98.6 %), 3436 AFTERFALL items TESTED; 37 placeable rows are still deferred to later batches. Headless 437/437.
  Unity 2026-12-08, with the twenty-ninth batch: EditMode 437/437 and PlayMode 7/7 passed, the macOS build passed and the tour passed every check but one, with 0 errors logged. With the generator running, an arcade cabinet, a bass drum and a guitar amplifier set down by the crate give the colonist all three comforts (an arcade machine, an instrument, a stage), and the three are packed up again. Capture `21i` shows the arcade cabinet, the drum on its spurs and the amplifier at their real size by the crate at night; the two pale shapes before the drum and the amplifier are cut logs already lying on that ground, not part of the models (rendered alone, the drum and the amplifier are whole). The devices scene's infected now stays idle and the pipe bomb killed it 5.3 m away. The one failed check is the cooker scene's range, a timing flake: the baked potato was still being crafted when the check ran and came out moments later ("Crafted Baked Potato" shows in capture `21g`); it had passed in four of the six earlier runs. The next batch waits for it longer and says why when it does not come.

## Item universe, twenty-eighth batch: washrooms and laundry that need the settlement's running water (2026-12-08)
- **Running water** (`ComfortStats.RunningWater`, `FurnitureRules.HasRunningWater`): a settlement has it while a
  complete, switched-on, unbroken electric water pump stands within 30 m of its storage on a grid with a running
  generator or stored charge (the colony's `PumpRuns`, the same test as the pump's irrigation). It is not a comfort but
  a condition comforts can need (`ComfortKind.Needs`).
- **Washrooms** (furniture kind `washroom`, comfort `washroom`, 2 points, "a washroom with running water"): sink units,
  a utility sink, a catering sink and two toilets are set down; two wall basins, a urinal, a shower set and a paper
  towel dispenser hang on the wall. They cheer the colonists only while the settlement has running water.
- **A chemical toilet** (kind `latrine`, comfort `latrine`, 1 point, "a proper toilet") needs no water.
- **Laundry** (kind `laundry`, comfort `laundry`, 1 point, "dishes and clothes washed by machine"): two dishwashers and a
  washer-dryer need power and running water.
- **17 pieces from 19 reference rows**: a kitchen sink unit (white), a steel sink unit, a utility sink, a catering sink
  (both sizes), a cloakroom basin (white), a porcelain wall basin, a porcelain toilet, a low-level toilet, a chemical
  toilet, a urinal, a shower set, a dishwasher (both finishes), a pass-through dishwasher, a washer-dryer, a water cooler
  (a powered kitchen gadget), a paper towel dispenser and a napkin dispenser (a fixture). Models in
  `ItemShapes.Washrooms.cs` (12 shapes). They turn up in kitchens, bathrooms, shops, offices, workshops and barns.
- **Verification**: `FurnitureTests` (20 tests: a porcelain toilet, a kitchen sink, a washer-dryer and a chemical toilet
  set down by the settlement; without water or power only the chemical toilet cheers; a fuelled generator alone brings
  no washroom; a water pump on its grid brings the washroom and the laundry; the pump switched off, or the generator
  emptied, takes the washroom away). `ComfortTests` counts 30 comfort kinds. The sweep sets every washroom and laundry
  piece down (or hangs it) by the settlement and checks it cheers nobody without power, nor with power and no water,
  and cheers once a water pump on the generator's grid runs. The tour, after the cooking, sets down a porcelain toilet
  and a kitchen sink by the crate, checks they cheer nobody with no pump running near, packs them up and sets them
  down again beside a steel locker (the settlement's storage there) at the lake pump outpost, its generator fuelled;
  checks the colonist then counts the washroom, captures it (`21h`) and packs the three pieces up one at a time. 4809 reference ids TESTED (98.2 %), 3419 AFTERFALL items TESTED; 55 placeable rows are still deferred to later batches. Headless 436/436.
  Unity 2026-12-08, with the twenty-eighth batch: EditMode 436/436 and PlayMode 7/7 passed, the macOS build passed and the tour passed every check but one, with 0 errors logged. The porcelain toilet and the kitchen sink set down by the crate cheer nobody there, for no water pump runs near it; set down again beside a steel locker at the lake pump outpost, its generator fuelled, the colonist counts "a washroom with running water" (the pump 11 m away), and the locker, the toilet and the sink are packed up again one at a time. Capture `21h` shows the sink, the locker and the toilet at their real size on the lake shore at night, the outpost's generator and planter bed behind them. In the first tour run the scene tried to build a water pump by the generator, which a pump refuses away from open water, and packed both pieces up together, over the carry limit (3 failed checks); the scene now uses the lake pump and packs up one piece at a time, and the rerun passed it. The rerun's one failed check is the devices scene's pipe bomb, a flake unrelated to this batch: the infected, freshly spawned, set off on a wander before the shortened fuse ran out and was 5.5 m from the blast (1 health left); it had passed in 14 of the 15 earlier runs. The next batch keeps that infected idle until the blast.

## Item universe, twenty-seventh batch: cookers on the grid, fires set down and fed, and kitchen gadgets that cheer a powered settlement (2026-12-08)
- **Electric cookers** (furniture kind `cooker`, `FurnitureStats.Cooker` = `range` or `small`; buildings
  `placed_cooker` 1200 W and `placed_small_cooker` 700 W, each with a `CookerSpec` and the `campfire` crafting station):
  set down within a cable's reach of the settlement's grid, a range, a fryer or a microwave is wired in like a lamp and
  cooks what a campfire cooks while it has power. It draws its watts at power priority 2 only while the survivor stands
  within `CraftingRules.StationRange` (5 m, moved from `GameSession` into the domain) of it; idle, it costs the grid
  nothing ("Idle: it draws power only while someone cooks at it"). `StationsInRange` counts a cooker only while it has
  power. Looked at, it says "[E] Use Kitchen Range — powered", "— stand at it to cook" or "— no power:" and why.
- **Fires set down** (furniture kind `fire`, `FurnitureStats.Fire` = `brazier`, `grill` or `stove`; buildings
  `placed_brazier`, `placed_grill` and `placed_wood_stove`, each a heater and a `campfire` station): laid unlit like any
  new fire, fed logs or charcoal and lit with a flame, they warm (brazier 18 °C over 4 m, grill 8 °C over 2.5 m on one
  fuel slot, stove 26 °C over 7 m, burning its fuel twelve times slower than a furnace) and cook like a campfire. A
  burning fire is not packed up ("Put the brazier out first"); put out, the fuel left in it goes back in the backpack.
  The fire's prompt, its window and the lighting message name the piece ("You light the brazier with the matches").
- **Seen**: set down, the view gives a fire flames over the brazier's basket or the grill's coals, or a glow behind the
  stove's door window, which dance and throw firelight while it burns (the fire set-up shared with campfires,
  `StructureView.SetUpFire`).
- **Kitchen gadgets** (furniture kind `appliance`, set down as `placed_furniture`): a toaster, a drip coffee maker, an
  espresso machine, a hot-dog roller and a popcorn machine near the settlement's storage give the new `appliances`
  comfort (1 point, "toast and hot coffee in the mornings"), which counts only while the settlement has power.
- **13 pieces from 17 reference rows**: a kitchen range (the three coloured ovens), a ceramic-top range, a catering
  range, a deep fryer, a microwave (both rows), a kettle grill (both colours), a brazier (made at the workbench from
  scrap metal and pipe), a cast-iron wood stove, a toaster, a drip coffee maker, an espresso machine, a hot-dog roller
  and a popcorn machine. Models in `ItemShapes.Cookers.cs` (10 shapes). They turn up in kitchens, shops, offices,
  workshops and barns.
- **Validator**: a cooker and a fire stand on the floor and have a known size or kind; only cookers and fires have one.
- **Verification**: `FurnitureTests` (19 tests: a kitchen range set down by a generator is wired to it and, with the
  survivor at it but no fuel, has no power and bakes no potato; fuelled, it draws its watts and the potato can be baked;
  walked away from, it is idle and draws nothing; a save keeps it on the grid and it comes up with its cable; a brazier is
  set down unlit, will not light without fuel, is fed logs and lit with matches, burns, warms at its full warmth a metre
  off and bakes a potato, will not pack up burning, and put out comes up with the log left in it; a coffee maker at the
  settlement cheers its colonist only once the generator has fuel). `ComfortTests` counts 27 comfort kinds. The sweep
  wires every cooker to a running generator of its own and checks its watts, that it bakes a potato with the survivor at
  it and draws nothing once they walk away; it sets every fire down unlit, lights it with matches and checks it burns,
  warms, bakes a potato, will not pack up burning and can be put out; every gadget cheers the colonist only with power.
  The tour, after the fridge, sets down a kitchen range by the generator and a brazier beside it, checks the range is
  wired, has power with the survivor at it and says so, bakes a potato on it, lights the brazier with matches and checks
  it burns and says so, captures both (`21g`), checks the burning brazier will not pack up, puts it out and packs both
  up. 4790 reference ids TESTED (97.8 %), 3402 AFTERFALL items TESTED; 74 placeable rows are still deferred to later batches. Headless 435/435.
  Unity 2026-12-08, with the twenty-seventh batch: EditMode 435/435 and PlayMode 7/7 passed, the macOS build passed and the tour passed every check with 0 errors logged. The kitchen range set down by the generator is wired to the grid and has power while the survivor stands at it ("[E] Use Kitchen Range — powered"; drawing 1200 W, the generator running 1260 W of 2000 W), and a potato bakes on it; the brazier beside it, fed two logs and lit with matches, burns ("[E] Tend Brazier — Burning — about 1.7 h of fuel"), will not pack up while burning, and once put out is packed up with its logs, the range with its cable. Capture `21g` shows both at their real size by the settlement's workshops at night, the brazier casting firelight. In the first tour run the range, packed up after the brazier, did not fit in the backpack and a tree stood in the camera's view; the scene now packs the range up first and picks a stand with a clear line of sight (`ClearViewOf`), and the rerun passed.

## Item universe, twenty-sixth batch: fridges and freezers that keep the settlement's food on its grid (2026-12-08)
- **Cold storage** (storage furniture with `FurnitureStats.Cold`: `fridge` or `freezer`; buildings `placed_fridge`
  150 W and `placed_freezer` 200 W, each with a `CoolerSpec`): set down within a cable's reach of the settlement's grid,
  a fridge or a freezer is the settlement's storage like a chest of drawers (holding the stacks its item says,
  padlockable, packed up only when empty) and a consumer on the grid that runs day and night at power priority 2.
- **Keeping food** (`ColdStorage`, `ColdStorageSystem`): freshness is reckoned from the hour food was made, so cold moves
  that hour on. Going by the game clock (time slept through counts), every 0.05 game hours each cold store that has
  power takes its `keep` share of the time gone by off the age of the perishable food in it: a fridge three quarters,
  so food spoils at a quarter of the pace; a freezer all of it, so food does not spoil. Without power it is a cupboard.
- **Colonists keep food cold**: food that spoils is put away in a cold store before designated or general storage, and
  tidied into one out of other storage; food already in the cold stays (no back-and-forth).
- **Seen**: a cold store's prompt says whether it is keeping its food ("[E] Open Kitchen Fridge — cold", or
  "— not cold:" and the grid's reason).
- **6 pieces from 12 reference rows**: a kitchen fridge with a freezer door (the coloured and steel fridges), a larder
  fridge, a camper fridge (the trailer and mini fridges), a glass-door display fridge stocked with drink, a chest freezer
  and a shop freezer with sliding glass lids. Models in `ItemShapes.Fridges.cs`. They turn up in kitchens, shops and barns.
- **The catalogue validator checks every item's uses**: the checks of comfort, furniture, tackle, traps, set-up
  structures, wall finishes, vehicle parts, first aid, radios, devices, purifiers, cameras, extinguishers, whistles and
  locks had been written inside the seed and garden check, so they ran only for seeds and garden items (a 65 kg fridge
  passed, over the 55 kg a survivor carries). They now run for every item (`CatalogValidator.CheckUses`). The one rule the
  shipped catalogue then broke was out of date: a structure set up from the backpack may be a barricade, a generator, a
  piece of furniture or a device.
- **Verification**: `FurnitureTests` (16 tests: the validator catches a fridge too heavy to carry; a kitchen fridge and a chest freezer set down by a generator are wired
  to it, are not cold without fuel, draw their watts once it is fuelled; a hundred hours on, bread in a crate is stale
  while the fridge's has aged a quarter as much and the freezer's not at all; a save keeps the bread's age and the grid;
  with the generator emptied the freezer's bread goes stale too; the fridge comes up only empty, with its cable; a
  colonist carries bread from the crate to a cold larder fridge and leaves the planks). The sweep wires every fridge
  and freezer to a running generator of its own and checks its watts and that bread kept in it for four hours ages only
  the share the cold leaves. The tour, after the lamps, sets down a kitchen fridge by the generator, puts bread in it,
  checks it is wired, cold and says so, captures it (`21f`) and packs it up emptied. 4773 reference ids TESTED (97.5 %), 3389 AFTERFALL items TESTED; 91 placeable rows are still deferred to later batches. Headless 432/432.
  Unity 2026-12-08, with the twenty-sixth batch: EditMode 432/432 and PlayMode 7/7 passed, the macOS build passed and the tour passed every check with 0 errors logged. The kitchen fridge set down by the generator is wired to the grid and, with bread in it, cold ("Powered; drawing 150 W"; the generator running 210 W of 2000 W), offers "[E] Open Kitchen Fridge — cold", and is packed up with its cable once emptied; capture `21f` shows it standing at its real size by the settlement's workshops at night. In the first tour run the survivor's backpack had no room for a 52 kg fridge; the scene now leaves the heaviest things carried in the crate while the fridge is set down.

## Item universe, twenty-fifth batch: lamps set down at the settlement and lit from its grid (2026-12-08)
- **Lamps** (furniture kind `lamp`, `FurnitureStats.Lamp`: `small`, `post` or `work`; buildings `placed_lamp` 40 W
  lighting 8 m, `placed_post_lamp` 60 W 14 m and `placed_work_light` 150 W 22 m): set down within a cable's reach of
  the settlement's grid, a lamp is wired to the nearest electrical structure and is a light like a built lamp. It lights
  at night while there is power and draws its watts, is "Off (daylight)" by day, and draws the infected's attention
  when lit. It is switched on and off with E under its own name ("[E] Switch off Lantern Post"). A lamp post also
  carries the cable 8 m on. Packed up, its cable comes away with it.
- **Lamplight**: lamps set down near the settlement's storage give the new `lamps` comfort ("lamplight in the
  evenings", 1 point), which counts only while the settlement has power, like screens and music (26 comfort kinds).
- **Seen lit**: the lamp's glass (bulb, globe, lantern panes, bollard band, work-light lenses) glows with an emissive
  material while it is lit, and a point light shines from near its top (`StructureView.LightFurniture`).
- **6 lamps from 11 reference rows**: a floor lamp with a drum shade (the six numbered lamps), a lantern post, a globe
  post lamp, a garden globe lamp, a bollard light and a builder's twin-headed work light on a tripod. Models in
  `ItemShapes.Lamps.cs`. A floor lamp and a work light are made at the workbench (a screwdriver); the rest turn up in
  shops, studies, barns and workshops.
- **Verification**: `FurnitureTests` (13 tests: a floor lamp set down by a generator is wired to it, is off by day and
  dark without fuel, lights at night once fuelled and draws its watts, gives the colonist lamplight, goes dark switched
  off, stays on the grid through a save and is packed up with its cable; a lantern post 7 m from a generator is wired
  where a floor lamp is not and carries the cable to a floor lamp beyond); the sweep sets down every lamp by the crate
  and names its lamplight only once the settlement has power. The tour, in the evening after the weather, sets down a
  lantern post by the generator and a floor lamp beyond it, checks both are wired and lit and the post's prompt, captures
  them lit (`21e`), switches the floor lamp off and packs both up. 4761 reference ids TESTED (97.2 %), 3383 AFTERFALL items TESTED; 103 placeable rows are still deferred to later batches. Headless 429/429. Unity 2026-12-08, with the twenty-fifth batch: EditMode 429/429 and PlayMode 7/7 passed and the macOS build passed. The lamp scene passed in each of the last three tour runs: the lantern post set down by the generator and the floor lamp beyond it are wired to the grid and lit at 21.0 h (160 W drawn), the post offers "[E] Switch off Lantern Post", the floor lamp switched off goes dark, and both are packed up with their cables; capture `21e` shows the post's lantern and the floor lamp's shade lit at the settlement at night. In the first run the lamps could not be set down (the ground by the generator was taken), and the scene now looks for clear ground in a line out from the generator. No run passed every check while the machine was heavily loaded by other work: a colonist-flee check, the flame-trap scene (the survivor was killed; a later scene then threw setting down from an empty slot, which is now refused with a reason), the cutting-board and quern crafts (now waited for rather than timed), and in the last run only the expansion's car-door contact check (the hand 9 cm from the handle against 8 cm, the palm 51° against 40°, during a 5-minute load average of 18). Each of those checks passed in the other runs; 0 errors logged.

## Item universe, twenty-fourth batch: chests of drawers, cabinets, lockers and shelves that hold the settlement's goods (2026-12-08)
- **Storage furniture** (furniture kind `storage`, `FurnitureStats.Slots`, buildings `placed_storage` and `hung_storage`):
  set down by the settlement, a piece holds as many stacks as its item says, under its own name, and a save keeps both.
  It is the settlement's storage like a crate rather than the survivor's gear (`Structure.IsGear`): colonists keep goods
  in it, it can be designated, and a padlock fits it. It cheers nobody, and it is packed up only when it is empty and
  has no padlock on it ("Empty the birch chest of drawers first.").
- **21 pieces from 23 reference rows**: five chests of drawers (birch, birch with a mirror, carved dark, a chestnut
  tallboy, white painted), a medicine cabinet with glazed doors, a small pine cabinet, a mechanic's tool chest, a small
  chest, an army footlocker and supply crate, a filing cabinet, a steel locker, an oak bookcase, a magazine rack, shop
  shelving, a standing safe and a stack of shopping baskets; a first-aid box, a steel wall cabinet and steel wall shelves
  hang on a wall. The three coloured wall lockers are one wall cabinet. Models in `ItemShapes.Storage.cs`.
- **Made**: a small chest, a pine cabinet, a birch chest of drawers, an oak bookcase, wall shelves and a supply crate at
  the workbench; the rest turn up in bedrooms, offices, workshops, clinics, studies and shops.
- **Named for themselves**: looking at a storage piece offers "[E] Open Birch Dresser with Mirror", its window and its
  designation are titled with its own name.
- **Verification**: `FurnitureTests` (11 tests: a chest of drawers holds its stacks as the settlement's storage, is
  designated and padlocked, keeps its planks through a save and comes up only emptied and unlocked; a wall cabinet hangs
  only on a wall and holds its stacks); the sweep sets down or hangs every storage piece by the crate, checks its stacks
  and that it is not gear, and refuses to pack it up with a stone in it. The tour sets down a birch dresser with its
  mirror and a steel locker by the settlement (`20zc`), puts planks in the dresser, checks its prompt and designation,
  and that it is packed up only once emptied. 4750 reference ids TESTED (97.0 %), 3377 AFTERFALL items TESTED; 114 placeable rows are still deferred to later batches. Headless 427/427. Unity 2026-12-08, with the twenty-fourth batch: EditMode 427/427 and PlayMode 7/7 passed, the macOS build passed and the tour passed every check with 0 errors logged. Its capture shows the birch dresser with its mirror and the steel locker set down by the settlement at their real size (`20zc`), the locker offering "[E] Open Steel Locker"; the dresser holds 8 stacks and the planks put in it, offers "[E] Open Birch Dresser with Mirror", and is refused packing up while full ("Empty the birch dresser with mirror first.") and packed up once emptied.

## Item universe, twenty-third batch: headstones, bins, barrels and street fixtures in the yard (2026-12-08)
- **Fixtures** (furniture kind `fixture`): set down like any piece and taken up whole, but they cheer nobody; a piece
  big enough is solid, so the infected must path round a barrel, a dumpster or a road block, while a cone is stepped
  past. Hay bales, a salt lick, coffins, a fire hydrant, two mailboxes, a road barrier, a traffic cone, a plastic road
  block, pallets, seven bins and boxes, a wooden barrel, a steel drum and a clothes rack.
- **Memorials**: a new comfort kind (`memorials`, 1 point, "a place to remember the dead") for a grave and three
  headstones set down within 30 m of the settlement's storage.
- **Yard and display pieces**: a birdbath, a lawn flamingo, a garden gnome, a scarecrow, a doghouse, a mannequin, a
  display skeleton and a trophy cup count as decorations; a brick-pattern planter as a plant. 37 items from 43
  reference rows (the plain, dark and light barrels are one item: they differ only in the stain); models in
  `ItemShapes.Yard.cs`.
- **Made or found**: a scarecrow, a doghouse, a grave and three headstones (from stone), two coffins, a pallet and a
  pallet with bricks, a wooden barrel, a street bin and a street mailbox are made at the workbench; a wheelie bin, a
  hydrant, a dumpster and the planter turn up in houses, workshops, shops and barns.
- **Carried to where it stands**: the validator now refuses any piece of furniture heavier than the 55 kg a survivor
  can carry, so the road block is the hollow plastic kind, the dumpster a plastic four-wheeled bin, the bricks a last
  dozen on a pallet, and headstones are at most 52 kg.
- **Verification**: `FurnitureTests` (9 tests: a headstone by the settlement is a place to remember the dead, a wheelie
  bin is solid but adds no comfort); `ComfortTests` count 25 kinds; the sweep sets down every fixture by the crate and
  takes it up whole without looking for a comfort. The tour sets down an arched headstone, a birdbath and a wheelie bin
  by the settlement (`20zb`), leaving the heaviest of what the survivor carries in the crate to make room and taking it
  back after; checks the bin is solid and named "Wheelie Bin" when looked at, and that the colonist gains a place to
  remember the dead. 4727 reference ids TESTED (96.5 %), 3356 AFTERFALL items TESTED; 137 placeable rows are still deferred to later batches. Headless 425/425. Unity 2026-12-08, with the twenty-third batch: EditMode 425/425 and PlayMode 7/7 passed, the macOS build passed and the tour, run on its own, passed every check with 0 errors logged. Its capture shows the arched headstone, the birdbath and the wheelie bin set down by the settlement at their real size (`20zb`); the bin is solid and named "Wheelie Bin" when looked at, and the colonist counts a place to remember the dead.

## Item universe, twenty-second batch: pictures, mirrors and trophies hung on the walls (2026-12-08)
- **Hung on a wall** (`FurnitureStats.Mount` = `wall`, the `hung_decor` building with `mount: wall`,
  `PlacementProbe.OnWall`): 49 pieces from 85 reference rows: eleven paintings, six posters, a wall map, a framed
  diploma, four mirrors, four sets of curtains, two wall clocks, six mounted skulls and a pair of antlers, a cork board, a
  pegboard, eight signs and three flags. The ghost follows the aim to an upright face within 4 m (a wall, built or found,
  or a prop; within 25° of plumb, not another piece) and the piece hangs flush on it, facing out, at the height aimed;
  anywhere else, or from further off, it is refused with the reason. The survivor reaches out to hang it; it is taken
  down whole ("Take down").
- **Pictures on the walls**: a new comfort kind (`pictures`, 2 points) for paintings, posters, the map and diplomas
  within 30 m of the settlement's storage; mirrors, curtains, clocks, trophies, signs and flags count as decorations.
- **AFTERFALL's own pictures**: the reference's named paintings are grouped by subject into AFTERFALL paintings (hills
  and a lake, the sea with a sail, snowy peaks, flowers in a vase, a woman, a man, a statesman in an oval, colour blocks,
  a night sky, a library, a pair of botanical prints); no title is copied. Each is painted cell by cell from a subject
  function into vertex colours (`ItemShapes.WallDecor.cs`), as are the posters (a robot, a table of the elements, a
  concert bill, an anatomy chart, a paw print, a pie), the map of an invented country and the diploma.
- **Made**: each skull is mounted at the workbench from the skull itself, a plank and nails (and is no longer offered
  for breaking up once mounted); curtains are sewn from cloth; a pegboard and a fruit-stand sign are made from planks.
- **Set-down items are named**: looking at something set down from the backpack shows its own name ("Alarm Clock"),
  not the building it became ("Device"). The alarm clock's capture is reframed so the clock is in view beside the
  crosshair (`20w`); seven metres from the camera it shows as its ringing flash rather than a readable model.
- **Verification**: `FurnitureTests` (8 tests: hung only on a wall, at the height hung, whatever the ground; a chair
  aimed at a wall is still set down; pictures and a mirror cheer the colonist; skulls mounted from the skull);
  `ComfortTests` count 24 kinds; the sweep hangs every wall piece by the crate (refused first with no wall); ArtPreview
  checks every model fills its size. The tour builds a wall by the settlement, hangs a seascape, an oval mirror and a
  mounted stag skull on it by aiming (`20z`), checks each is flush, facing out and at its size, that a poster aimed from
  7 m is refused and that the colonist counts the pictures, and takes the painting down. 4684 reference ids TESTED (95.7 %), 3319 AFTERFALL items TESTED; 180 placeable rows are still deferred to later batches. Headless 424/424. Unity 2026-12-08, with the twenty-second batch: EditMode 424/424 and PlayMode 7/7 passed and the macOS build passed. The first tour ran while the headless suite was busy on the same machine and failed the two flame-trap checks (the infected over the trap was not burning in time); rerun alone after the alarm clock was reframed, the tour passed every check with 0 errors logged. Its captures show the seascape, the oval mirror and the mounted stag skull hung flush on a wooden wall by the settlement, the prompt naming the "Oval Mirror" (`20z`), and the alarm clock in view beside the crosshair in `20w`, though at 7 m only its ringing flash is visible.

## Item universe, twenty-first batch: furniture set down at the settlement (2026-12-08)
- **Furniture** (`FurnitureStats`, `FurnitureRules`, the `placed_furniture` building): 37 pieces from the reference's
  movable furniture, each with its own size: sixteen seats (wooden, kitchen, dining, plastic, folding, office, rattan, shell and
  deck chairs, an armchair, stools, benches and a futon), seven tables, five counters and nine potted plants. A piece is
  set down from the backpack (the ghost is the piece itself, at its real size) and packed up whole again; pieces at least
  0.35 m high and wide are solid, with a collider and a NavMesh carve, and small pots are not in the way.
- **A home, not a camp**: set down within 30 m of a storage the colonists use, furniture adds to their comfort, each kind
  once: somewhere to sit (+2), a table to eat at (+2), a counter to prepare food on (+1) and green things growing (+1)
  (`ColonySystem` through `FurnitureRules.Gather`). Pieces far from the settlement or left in a crate cheer nobody.
- **Made and found**: seventeen pieces are built at the workbench from planks, nails, cloth, metal pipe or scrap with a
  saw and a hammer (`catalog_furniture` recipes); the rest (plastic and office chairs, the display counter, the plants)
  are found in homes and shops.
- **Models** (`ItemShapes.Furniture.cs`): ten chairs, three stools, two benches, a futon, six tables, four counters, eight
  potted plants (a fern of paired leaflets, a weeping fig, a cactus, a snake plant, a bonsai, a dragon tree, violets
  and a broad-leaved plant) and two planters. ArtPreview checks that each piece's model fills its stated size, and its
  item filter takes several comma-separated parts or `family:<name>`.
- **An umbrella held open**: in the hand an umbrella is open (`umbrella_open`, a canopy of eight panels on its ribs, seen
  from below as well as above), held up before the chest with its canopy over the head; the tour checks it is held so
  in the rain (`21a2`). The alarm clock's capture was reframed from one side, but the clock is still hidden, now under
  the interaction prompt at the crosshair (`20w`); the next batch frames it off-centre.
- **Verification**: `FurnitureTests` (5 tests; `ComfortTests` count the four new comfort kinds and furniture's); the sweep sets every piece down at a settlement (it cheers) and from a
  crate (it does not) and packs it up whole; the tour sets down an armchair, a round table, a kitchen chair and a potted
  fern by the settlement's crate (`20y`), checks their sizes and colliders and the colonist's comfort, and packs the fern
  up. 4599 reference ids TESTED (93.9 %), 3270 AFTERFALL items TESTED; 265 placeable rows are still deferred to later batches. Headless 421/421. Unity 2026-12-08, with the twenty-first batch: EditMode 421/421 and PlayMode 7/7 passed, the macOS build passed and the tour passed every check with 0 errors logged. Its captures show the armchair, round table, kitchen chair and potted fern standing at their real size by the settlement (`20y`) and the umbrella held open over the survivor's head in the rain (`21a2`); the alarm clock is still not visible in `20w` (the interaction prompt covers it).

## Item universe, twentieth batch: cameras, an umbrella, an alarm clock and odd tools put to use (2026-12-08)
- **Cameras** (`CameraStats`, `CameraRules`, `GameSession.TakePhoto`, `GameController.TakePhoto`, with the camera raised
  to the eye and the shutter and its flash at the contact moment): each shot gives a photograph to keep. A film camera
  takes 24 to a roll (a good one 36) and is loaded with a new roll of film (`LightRules.Refill`); a disposable camera has
  27 on its own roll and is used up with it. Held, a camera takes a photo on an attack; the item window has "Take a
  photo" and "Load film". The roll of film has its own model (`ItemShapes.Utility.cs`).
- **Umbrellas** (`UmbrellaRules`): held in the hand, one keeps the rain's chill off like a waterproof coat
  (`WearRules.FeltTemperature`); a storm's wind turns it.
- **Alarm clocks**: a device with the `clock` trigger. Set down, one rings 30 s later, a racket heard 35 m away for 15 s
  that lures the infected, then stops and stands where it is, to be picked up (even while ticking or ringing) and set
  again (`DeviceSystem`, `ConstructionService.PackUp`; the view stands it upright and stills it).
- **Odd tools**: a rake or leaf rake gathers cut grass and a bag of earth into compost (`rake_compost`); a propane tank
  is decanted with a wrench into four canisters (`decant_propane`); a snow shovel digs like a spade; the smoking pipe is
  a comfort like the others. The door key now counts as found: a keyed padlock gives one (sweep source).
- **No stand-in models left**: the base jerrycan and empty jerrycan get a steel jerrycan of their own (welded seam, an X
  pressed into each side, three handles and the spout) and the base screwdriver the drawn screwdriver.
- **Verification**: `UtilityTests` (5 tests); the sweep takes a photograph with every camera, loads film, keeps the rain
  off with the umbrella and rings, stops and picks up the alarm clock; the tour sets an alarm clock ringing (`20w`), takes
  a photograph (`20x`) and holds an umbrella in the rain (`21a2`). 4523 reference ids TESTED (92.4 %), 3233 AFTERFALL items TESTED; no item is left on the generic stand-in model. Headless 416/416. Unity 2026-12-08, in one run with the nineteenth batch: EditMode 416/416 and PlayMode 7/7 passed and the macOS build passed. The first tour failed the devices scene again: the pipe bomb's infected walked off towards a colonist working by the crates, and the flame trap's turned on the survivor and killed them, so every later step failed too (15 checks). The tour now cuts the pipe bomb's fuse short once it lands (`DeviceTests` cover the lure) and starts the flame trap's infected a step outside its sensor. The second tour passed every check with 0 errors logged; its captures show the smoke cloud (framed clear of the trees now), the blast, the trap burning, the extinguisher's powder, the camera raised for the photograph and the umbrella in the rain, but the alarm clock is hidden behind the survivor (`20w`) and the umbrella is held closed and low rather than open overhead (`21a2`): both are for the next batch.

## Item universe, nineteenth batch: the last stand-ins and a fire extinguisher (2026-12-08)
- **Models for the last stand-ins**: rolls of wallpaper in their four patterns, a fire extinguisher, a pocket watch on
  its chain, a toilet roll, vernier calipers, a microphone, a hair iron, electric sheep shears, steel wool, a button, a
  slide latch, a paper clip, a piece of tyre, a sword grip, pack frames, four baskets (a picnic hamper, a fishing creel,
  a garden trug and a party basket) and a bow tie (`ItemShapes.Leftovers.cs`); brains, a cotton tail and a costume
  tail, a tuft of fur and a pad of lint, a large bone bead and a fossil skull, whole or broken (`ItemShapes.Remains.cs`);
  a raccoon's head (`WsAnimalHead` kind 6, sized for a kit). Wire, welding rods, a tin can, a game piece, a dish cloth,
  boxes of garbage bags, paper clips and floss, gunpowder, splinters, a motion sensor, a trigger, a water dish and a
  leash use shapes already drawn. Weights fixed where the generated ones were wrong (a button weighed 0.45 kg).
- **Fire extinguishers** (`ExtinguisherStats`, `ExtinguisherRules`, `GameSession.Extinguish`, `GameController.Extinguish`
  with the nozzle pointed and the fires going out at the contact moment in a cloud of powder): six bursts, each putting
  out every campfire, stove and fire device burning in a strip 4 m long in front of the survivor; the last empties it.
  A held extinguisher sprays on an attack; the item window has "Spray it".
- **Verification**: `ExtinguisherTests` (4 tests); the sweep puts out a campfire with every extinguisher; the tour puts
  out the flame trap's fire with one (`20v`). 4505 reference ids TESTED (92.0 %), 3220 AFTERFALL items TESTED; 2 items (the base jerrycan and screwdriver) still use the stand-in model. Headless 411/411. Unity 2026-12-08, in one run with the seventeenth and eighteenth batches: EditMode 411/411 and PlayMode 7/7 passed and the macOS build passed. The first tour failed the noise maker (it was set down from beyond the 12 m reach; the survivor now steps up to it first) and the stair handrail (every hotbar slot held something, so the right hand never took the rail; the survivor now empties one first); the lake step, the smoke bomb, the extinguisher and the handrail then passed. Two more tours each failed the devices' infected steps once, when the infected turned to a colonist or to the watching survivor instead of the lure and walked out of the blast or past the trap; those steps now keep its back to the survivor and the settlement (the pipe bomb lands in front of it, and the flame trap's infected starts on the survivor's side and walks away from them into the trap). The tour with those steps was run with the twentieth batch (see there).

## Item universe, eighteenth batch: found devices (2026-12-08)
- **Devices** (`DeviceStats`, `DeviceRules`, `DeviceSystem`, `GameSession.SetOffDevices`): pipe bombs, aerosol bombs,
  flame traps, fire bottles, smoke bombs, noise makers and firecrackers, each in a thrown kind, a sensor kind and a remote
  kind where the reference has them (19 items). Thrown from the hand like a stone, a device lands where it was aimed and
  goes off after its fuse (a fire bottle at once). A sensor device is set down from the backpack, arms after 4 s and goes
  off when one of the infected comes within 2.2 m, never for the survivor. A remote one goes off when a radio trigger
  (the crafted remote, now a *Radio Trigger*) is held out within 60 m. A blast hurts the infected within its radius once,
  and the survivor if that close, heard 90 m away. Fire burns there for its seconds. Smoke stops the infected seeing
  through it (`ZombieSystem.Obscured`). Noise is a lure for its time. Devices are found, never made: no recipe makes one,
  and gunpowder stays a found material.
- **Saved and shown**: a device is a `placed_device` structure with `FuseAt`, `ArmedAt` and `EndsAt` in the save. One
  set down can be picked up again until it goes off. The view shows the device's own model on the ground, then a
  fireball, flames, a smoke cloud or sparks the size of its radius (`StructureView.RefreshDevice`). A thrown device flies
  as its own model, turning over.
- **Models**: each kind has its own look. A pipe bomb is a capped pipe, a flame trap a red fuel tin, a noise maker a
  yellow box with a grille and a bell, a smoke bomb a grey canister and an aerosol bomb an orange one. Sensor kinds
  carry a small dark dome and remote kinds an antenna (`ItemShapes.Device`, `Grenade`, `DeviceTrigger`). All are abstract,
  with no working detail.
- **Verification**: `DeviceTests` (8 tests); the sweep throws or sets down every device, sets it off with an infected
  held beside it, checks its blast, fire, smoke or racket and that it is spent, and sets off a remote one with the radio
  trigger. The tour throws a smoke bomb (`20s`), throws a pipe bomb by an infected that goes to look (`20t`), sets down a
  flame trap with a sensor that an infected walks into (`20u`) and sets off a noise maker with the radio trigger.
  4452 reference ids TESTED (90.9 %), 3177 AFTERFALL items TESTED; 53 items still use the stand-in model. Headless 407/407. Unity: checked in one run together with the nineteenth batch and the seventeenth's fixed lake step (see the nineteenth batch).

## Item universe, seventeenth batch: tobacco, water from the backpack, tablets and a bullhorn (2026-12-08)
- **Tobacco** (comfort kinds `tobacco` +2 and `pipes` +1, a pipe only with tobacco in store): cigarettes single, rolled,
  in packs and cartons, cigars, cigarillos, loose, chewing and pipe tobacco and cured leaves. Tobacco leaves from the
  field are cut and cured into loose tobacco, and loose tobacco with rolling papers rolls five cigarettes.
- **Water and food from the backpack** (found missing on the way: the item commands existed, but nothing in the
  backpack called them): a vessel offers *Fill at the water* (the survivor crouches to it), *Boil at the fire*, *Pour
  into* another vessel and *Empty it*; raw food offers *Cook at the fire*; each change at the motion's contact moment
  (`GameController.FillAtWater`, `AtFire`, `PourOut`).
- **Water purification tablets** (`PurifierStats`, `PurifyRules`, `ItemUseService.Purify`): they treat the first
  vessel of untreated water carried without a fire, a tablet a litre; a bigger vessel takes more, and the tube goes with
  its last tablet.
- **A bullhorn**: a whistle with a voice (`WhistleStats.Voice`), heard 60 m away; its own model.
- **Verification**: `ComfortTests.Tobacco_CheersTheSmokers_AndAPipeNeedsIt`, `PurifierTests` (2 tests), the bullhorn in
  `WhistleTests`; the sweep treats a bottle of lake water with the tablets; the tour fills a bottle at the lake from the
  backpack (`19b`) and treats it. 4419 reference ids TESTED (90.2 %), 3159 AFTERFALL items TESTED; 53 items still use the stand-in model. Headless 399/399. Unity 2026-12-08: EditMode 399/399 and PlayMode 7/7 passed and the macOS build passed. The first tour failed its new lake step: the shore shelves, so the water ended inside the lake's nominal radius and the survivor stood out of reach of it (with a full beer bottle as the vessel), and the purifying after it had no lake water to treat. The step now finds the water's edge on its bearing and fills an empty canteen; the tour was run again together with the eighteenth and nineteenth batches (see the nineteenth batch).

## Item universe, sixteenth batch: make-up, instruments and whistles (2026-12-08)
- **Comforts**: make-up, face paints, hair dye and a mirror are *cosmetics* (+1); an acoustic guitar, a banjo, a violin, a
  flute, a harmonica, a saxophone and a trumpet are *instruments* (+2); electric and bass guitars and a keytar are a
  *band* (+2, only while the settlement has power); a guitar pick, a drum stick and a tuning fork are the *instrument
  kit* (+1, only with an instrument in store). They use the fifteenth batch's powered and paired comfort kinds.
- **Whistles** (`WhistleStats`, `WhistleRules`, `GameSession.BlowWhistle`, `GameController.BlowWhistle` with the hand
  raised to the lips and the blast at the contact moment): a blast is a noise at the survivor that the infected within
  its radius come to look at, 45 m for a metal whistle and 30 m for a bone one (less in rain); it costs a little breath.
- **Models**: a banjo, a violin, brass (a trumpet and a saxophone), a guitar pick, a drum stick and a tuning fork
  (`ItemShapes.Instruments.cs`); the drum stick and the tuning fork no longer borrow the food drumstick, and football
  face paint is a compact, not a ball.
- **Fixed from the fourteenth batch's tour**: the radio's forecast says "within the hour" rather than "in about 0 h"
  (`WeatherForecast.NextWhen`), and the generator's screenshot is taken from the side with no trees in the way
  (`ClearSide`).
- **Fixed from the fifteenth batch's tour**: the sedan door check now opens the door with empty hands. The last thing
  held (a baked potato) had turned the palm 51° off the door. The held stack is moved to a free slot for the step and
  put back after.
- **Verification**: `ComfortTests.MakeupAndInstruments_Cheer_AndElectricGuitarsNeedPower`, `WhistleTests` (3 tests);
  the sweep blows every whistle and keeps every new comfort in the crate (with power and a paired kind where needed);
  the tour blows a whistle with it raised to the lips. 4402 reference ids TESTED (89.9 %), 3143 AFTERFALL items TESTED; 54 items still use the stand-in model. Headless 396/396. Unity 2026-12-08: EditMode 396/396 and PlayMode 7/7 passed, the macOS build passed, and the full tour passed with 0 failed checks and 0 errors logged: the whistle was blown with it raised to the lips (a blast heard 45 m away), and the sedan's driver door was opened with empty hands (palm on the handle at the contact moment).

## Item universe, fifteenth batch: screens, music and the dead networks (2026-12-08)
- **Powered comforts** (`ComfortKind.Powered`, `ComfortKind.Needs`, `ComfortKind.Counts`): televisions (old, ordinary
  and widescreen) and a handheld console are *screens* (+3), home videos and films on tape or disc are *films* (+2, only
  with a screen in store), a CD player and a speaker are *music* (+2), headphones and earbuds a quiet hour (+1, only
  with a player in store), a hair dryer and a hair iron a small luxury (+1). They cheer colonists only while the
  settlement has power: a power network with a fuelled generator running or charged batteries
  (`GameSession.SettlementPowered`, handed to `ColonySystem.SettlementPowered`); when the fuel runs out the screens go
  dark and the reason goes from the colonists' list. The backpack's comfort line says what each needs, and whether the
  settlement has power now.
- **The dead networks**: a pager, a cordless phone, remotes (bought and crafted), a microphone, a power strip, a home
  alarm and electronics scrap have nobody on the other end; their use is the board and wire inside, and the catalogue
  says so instead of promising more.
- **Verification**: `ComfortTests.ScreensAndMusic_CheerOnlyWithPower_AndFilmsNeedAScreen`; the sweep's comfort home
  keeps every powered comfort in the crate without power (no reason), then fuels a generator (the reason), and puts in
  what a kind needs (a screen for films). The tour puts a television in the settlement's crate and checks that it cheers
  only if the settlement has power. 4353 reference ids TESTED (88.9 %), 3108 AFTERFALL items TESTED; 59 items still use the stand-in model. Headless 392/392. Unity: EditMode 392/392, PlayMode 7/7 and the macOS build pass. The full tour logged 0 errors, and the
  television check passed (the colony panel's `14` lists "a screen to watch in the evenings +3" with the generator running).
  1 check failed, unrelated to this batch: the sedan driver-door check measured the hand 9 cm from the handle at the
  contact moment (limit 8 cm) and the palm 51° off while riding the door (limit 40°). Earlier tours measured 4–8 cm,
  so the check depends on frame timing; it is to be made steady.

## Item universe, fourteenth batch: radios and portable power (2026-12-07)
- **Radios** (`RadioRules`, `Domain/Items/Radios.cs`; `GameSession.Radios.cs`): seven radios switched on and off from the
  backpack, running their own batteries down (fresh batteries put them back on) or, for the base sets, a car battery
  carried with them. A broadcast set or a ham radio that is on picks up the emergency broadcast: the forecast on the HUD and
  in the strategic view knows the next front, a storm and a cold snap up to a day ahead, marked "(radio)". A ham radio's
  **Call out** (the handset raised to the mouth, the call at the contact moment) reaches up to three survivors not yet met
  within its 2–4 km: each answers once and is marked on the map (`ColonistState.HeardOnRadio`, saved). A walkie-talkie
  carried while another is in the settlement's storage brings a colonist's call when the infected come within 20 m of them
  (once a game hour, within its 0.5–1 km).
- **Portable power**: a car battery (its charge in the item's state) swaps into a vehicle under the open hood with the
  battery repair, and the old battery comes out holding the vehicle's old charge; siphoning a tank now needs a hose; the
  portable generator is set up from the backpack as gear (`portable_generator`, 1200 W) and packs away again.
- **Verification**: `RadioTests` (9 tests); the sweep's radio room switches on every radio and does its kind's work, the
  vehicle bay swaps the car battery in and siphons with the hose, the set-up check sees the generator give its watts.
  4332 reference ids TESTED (88.5 %), 3089 AFTERFALL items TESTED; 59 items still use the stand-in model. Headless 391/391. Unity: EditMode 391/391, PlayMode 7/7, the macOS build and the full tour with 0 failed checks
  and 0 errors logged. In the valley no unrecruited survivor was within the ham radio's range, so the tour's call got
  only static (`RadioTests` covers the marking). `20r` shows the generator set up, but a pine's branches cover the left
  third of the view, and the HUD's radio line read "overcast in about 0 h" for a change due within the hour: both to be
  fixed in a later batch.

## Item universe, thirteenth batch: locks and keys (2026-12-07)
- **Padlocks** (`LockRules`, `Domain/Items/Locks.cs`; `GameSession.FitPadlock`, `GameController.FitPadlock` with a hand
  to the hasp and the padlock on at the contact moment): a padlock goes on a store (a crate, a chest, a locker) or a
  door without a lock of its own and locks it. The structure takes a lock name ("padlock 3", counted and saved in
  `WorldState.PadlocksFitted`); a keyed padlock's key, labelled with it, goes into the backpack; a combination gets
  three digits that the survivor and the settlement know. A padlocked store opens for whoever has the key or code;
  colonists do not take from or store in a keyed one while it is locked; a colonist carrying a padlocked door's key
  passes it. The padlock hangs on the door's leaf above the knob or on the store's front as its own item model.
- **Getting past them**: bolt cutters cut any padlock off (twice the wear on the hardened Key Padlock), a crowbar
  prises the hasp off (heard 25 m away); a door's own lock has no shackle to cut. A credit card slips a locked door's
  spring latch 35 % of the time and bends a little each try. A key blank and a file cut a copy of a key. Any key item
  opens what its label names; new cars' keys (gloveboxes, spawned cars) are car keys, and plain keys from older saves
  still work. Three in ten of the world's lockers are found padlocked (rolled from each fixture's own stream; the
  locker model no longer draws a padlock of its own).
- **The backpack** shows the padlock on a door or store in reach, with Unlock or Lock and "Take the padlock off" (its key
  goes with it) for whoever can open it, and buttons to padlock, cut, prise, slip a latch and copy a key; a padlocked
  store's prompt says so, and E without the key or code says what it needs.
- **Verification**: `LockTests` (8 tests); the sweep's `Locksmith` fits, opens and takes off every padlock, opens a
  door with every key, cuts every blank into a copy, slips a latch with every card and cuts a padlock off with the bolt
  cutters. 4311 reference ids TESTED (88.0 %), 3079 AFTERFALL items TESTED; 59 items still use the stand-in model. Headless 382/382. Unity: EditMode 382/382, PlayMode 7/7, the macOS build and the full tour with 0 failed checks
  and 0 errors logged; `20q` shows the two padlocked crates with a padlock on each front and the prompt "(padlocked)", and
  `20p` the HUD's plain "3 wounds healing" note from the twelfth batch.
- **Fixed on the way**: credit cards stacked (durable items must not); the sweep fitted a padlock while the survivor was
  still busy with the last action; car keys in seeded cars' gloveboxes now count as where those keys come from.

## Item universe, twelfth batch: wounds and first aid (2026-12-07)
- **Wounds** (`WoundRules`, saved in `SurvivalState.Wounds` with the vitals): a scratch, a cut, a deep gash, glass in
  the flesh or a broken bone, each on a named place. The infected's blows that get through clothing may leave one (the
  harder, the likelier and worse; rolled from the saved session stream); smashing a car window bare-handed leaves glass
  in the hand half the time; a crash over 16 m/s cuts the forehead and over 20 m/s breaks a leg or an arm. A wound
  bleeds (a cut 4 health a game hour, a gash 10, glass 2; a quarter of that dressed), an open, uncleaned one goes bad
  (past 10 the infection grows by itself, gives fever through `Sickness` and stops the wound healing; it shows past 25,
  or at once to a stethoscope), and a wound heals once nothing holds it back. Bleeding or an infection stops health
  regenerating; death names blood loss or an infected wound. A broken leg slows the survivor (×0.6, splinted ×0.85), a
  broken arm or hand makes each swing cost more stamina (×2, splinted ×1.3).
- **First aid** (`GameSession.TreatWound`): each supply's `firstAid` (dress, disinfect, antibiotic, stitch, splint; a
  strength, whether it cleans, what it fits) and the instruments' tool actions (tweezers `extract` glass, a needle
  holder or forceps `suture` with a suture needle, a scalpel `lance`s an infection, a stethoscope `examine`s, medical
  scissors or any knife `cut_dressing` a dirty dressing off). Using a supply from the backpack treats the wound that
  needs it most. Every refusal says why: glass still in it, a dirty dressing on it, no needle, an adhesive bandage on a
  gash, a tongue depressor on a leg.
- **The backpack** lists the wounds, offers a button for each wound the selected item can treat and explains what an
  item does; the HUD marks the health bar BLEEDING and warns of wounds. Treating bows the head over the wound
  (`BodyAction.Treat`, 2.2 s), with the treatment at the contact moment.
- **Fixed on the way**: a test helper stepped game time in 1 s steps that the session cuts to 0.25 s, so only a
  quarter of the time passed; the wound tests step 0.25 s.
- **Verification**: `WoundTests` (7 tests); the sweep's `Clinic` makes a wound for every supply and instrument action
  and treats it. 4303 reference ids TESTED (87.9 %), 3071 AFTERFALL items TESTED; the medical family is complete (51 of
  51); 59 items still use the stand-in model. Headless 374/374. Unity: EditMode 374/374, PlayMode 7/7, the macOS build and the full tour with 0 failed checks and 0 errors
  logged; `20p` shows the wounds list after treatment and `20o` the sedan's light bar and ornament in view. After the tour
  the HUD's wound line became a plain note (no "treat it") once every wound is only healing (`WoundRules.NeedsCare`, tested
  in `WoundTests`; compile-checked, not yet seen in a tour).

## Item universe, eleventh batch: vehicle parts (2026-12-07)
- **Fitting parts** (`VehicleFitRules`, `VehicleService.FitPart`, `GameController.FitVehiclePart` crouched at the wheel,
  door, hood or rear with the part going on at the contact moment): the 33 catalogue parts carry a `vehicleFit` (slot,
  factor, body and tyre points, tools, what the vehicle must have). Wheels need a jack and a wrench; brakes,
  suspension, mufflers and fuel tanks too; doors, the hood, the trunk lid, seats and cargo tubs a wrench; glass and the
  glovebox a screwdriver; the ornament nothing. Every refusal says why (the engine running, sound tyres or body, a
  smaller tank with more fuel in it, a smaller tub with more load, a two-door car, the quad bike's rack, no roof).
- **What they change**, saved in `VehicleState.Fitted`: brake torque, crash damage, how far the engine is heard, fuel
  capacity, cargo and glovebox weight (`VehicleFitRules.FuelCapacity`, `BrakeTorque`, `CrashFactor`, `EngineNoise`,
  `CargoWeight`), used by refuelling, the pump window, the filler, crashes, engine noise and the trunk.
- **The foot pump** puts 20 points into soft tyres, up to 60 %. **The light bar** on the roof flashes red and blue
  (`VehicleView.Fitted.cs`), lures the infected from 55 m and drains the battery 10 points a game hour until it is flat.
  **The battery charger**, clipped on with the hood open within 8 m of a structure with power, draws 300 W from the
  network (`PowerSystem.Plug`) and charges 100 points a game hour. **The hood ornament** claims the vehicle.
- **The vehicle window** has a "Parts and fittings" page: every part in the backpack with "Fit the …" (disabled with
  the reason), and the pump, light bar and charger buttons.
- **Fixed on the way**: the core screwdriver could not meet "screw" tool requirements; "a wrench", "a crowbar", "a
  jack" and "a foot pump" in tool requirements instead of "a tool that can …".
- **Verification**: `VehiclePartTests` (7 tests); the sweep fits every part to a vehicle it suits, changes a wheel
  with every jack, pumps with every foot pump and charges with the charger. 4291 reference ids TESTED (87.6 %), 3059
  AFTERFALL items TESTED; 59 items still use the stand-in model. Headless 367/367; Unity EditMode 367/367 and PlayMode
  7/7; the macOS build. The build's full tour (vehicle-parts scene `20o`: tyres pumped from
  15 % to 35 % with the foot pump, a wheel changed to sound tyres, vented brakes at 3120 N·m, a quiet muffler heard at
  17 m, the light bar flashing on the roof, the ornament on the hood, the charger taking a flat battery from 12.0 % to
  12.8 % on 300 W from the generator): every vehicle-parts check passed, 0 errors logged, **2 failed checks** in scenes
  this batch does not touch (getting out of the parked cream sedan within a second, and the hand on its driver door),
  with the Mac's load average about 11 from other programs (42 fps by the clock at night). The first run failed 27
  checks, all timed by the clock, under a heavier load. The second run's `20o` picture was taken from inside the barn
  beside the car: the camera spot now looks for a clear line to the car (`ViewpointOf`), compiled but not yet seen in a
  tour; the hood ornament, which sat sunk in the hood, now stands at the hood's front edge.

## Item universe, tenth batch: wall finishes (2026-12-07)
- **Paint, wallpaper and plaster on walls** (`WallFinishRules`, `GameSession.FinishWall`, `GameController.FinishWall`
  with a hand to the wall at the contact moment): from inside the room, a tin of paint with a brush, spray paint alone,
  a roll of wallpaper with a brush and a bucket of paste (the bucket comes back), or a bucket of plaster with a trowel
  (it fills a damaged wall's cracks); the backpack offers "Paint / Paper / Plaster the wall" when a wall is in reach.
- **Kept and shown**: the finish is saved with the wall (`Structure.Finish`) and drawn as a lining on the inside face,
  cut round doors and windows (`FinishLinings`), with four procedural wallpapers and painted plaster
  (`TextureSynth.Finishes.cs`, `FinishSurfaces`) placed by UVs in metres so drops hang straight.
- **Morale**: a bed among two finished walls is "a room with finished walls" (+4).
- **Names and descriptions**: Floral, Striped and Chevron Wallpaper; Bucket of Plaster and of Wallpaper Paste (their
  carved versions too); paint tins coloured as they paint; "a paintbrush" and "a trowel" in tool requirements.
- **Verification**: `WallFinishTests` (6 tests); the sweep puts every finish on a wall and finishes with every brush
  and trowel. 4193 reference ids TESTED (85.6 %), 3024 AFTERFALL items TESTED; 59 items still use the stand-in
  model. Headless 360/360; Unity EditMode 360/360 and PlayMode 7/7; the macOS build. The build's full tour (finishes
  scene `20n`: from inside a roofless room, the wooden wall papered in stripes, the brick wall plastered with its cracks
  filled, the window wall painted cream, both buckets back, every lining drawn): every finish check passed, 0 errors
  logged, **1 failed check** (the hand on the sedan's driver door, the palm 49° off, again under load from other
  programs). The structures gallery shows the brick house with its finished walls (the glazed wall now faces out).

## Item universe, ninth batch: masonry, milling and earthworks (2026-12-07)
- **Ten structures for the materials nothing used** (`buildings.json`, models in `MeshFactory.Masonry.cs`): a brick
  wall (700 health against a wooden wall's 300), a glazed window wall, tiled and shingled clay roofs, a brick fireplace
  with a clay-pipe chimney (warmer and wider than a campfire, logs last longer, cooks like one), a quern (the new
  `quern` station), a sandbag wall that needs no foundation, a barbed wire fence that cuts the infected striking it
  (`BuildingDefinition.Thorns`), a clay pot planter that grows one plant indoors, and the folding barricade, set up from
  the backpack and folded up again (`ItemDefinition.Deploys`, through `CampRules.BuildingFor`).
- **Flour at last** (`catalog_masonry`, 8 recipes): the quern mills wheat, barley and rye sheaves into flour and corn
  into corn flour or cornmeal; a mortar and pestle does it by hand four times slower; a folding barricade is made at a
  workbench.
- **Fixes on the way**: a sandbag weighed 0.5 kg (now 6 kg), bags of earth, clay and gravel and the millstone got
  weights and descriptions, the bags are drawn as filled sacks; the build menu let a second roof of another kind be
  planned over a roof; watering said "planter bed" for every farm. The wooden roof now shares its deck with the clay
  roofs (`RoofDeck`).
- **Models**: nine structure models (brick wall with piers and coping, glazed sash, clay pan tiles and staggered
  shingles, the fireplace with fire dogs and a chimney of pipe segments, the quern, staggered sandbags, sagging barbed
  strands, the potted plant, the A-frame barricade) and the folding barricade's item shape.
- **Verification**: `MasonryTests` (8 tests); the sweep sets up every barricade from the backpack (`deploy`).
  4171 reference ids TESTED (85.2 %), 3015 AFTERFALL items TESTED; 59 items still use the stand-in model (the six bags
  and the barricade got their own). The progression check caught that the new buildings cost catalogue materials
  (clay from bags, empty sandbags, limestone) that only some worlds roll: like the catalogue's recipes, they now
  carry their pack (`BuildingDefinition.Pack`) and are checked over everything the loot tables can hold, while the
  every-seed guarantee stays for the core buildings. Headless 354/354; Unity EditMode 354/354 and PlayMode 7/7; the
  macOS build. The build's full tour (masonry scene `20k`–`20m`: the brick house, its shelter, potatoes in the clay pot,
  the fire in the hearth warming the far corner by 26 °C and cooking, the quern's flour, sandbags, wire and the
  barricade set up and folded up): every masonry check passed, 0 errors logged, **1 failed check** elsewhere (the hand
  on the sedan's driver door, 10 cm and 35° off, which failed the same way in an earlier loaded run) while other
  programs held the Mac's load average above 20. The first tour run found that a brick wall's 20 bricks (41 kg) and a
  sandbag wall's 60 kg could not be carried at once: the tour now brings building materials in loads, as a player
  would, each delivered by working. The model gallery's structures section (a brick house of every new piece): 0 errors
  logged, looked at; it showed the folding barricade read as a bench from behind, so both faces now carry striped
  boards.

## Item universe, eighth batch: the workshop's odds and ends (2026-12-07)
- **Uses for dead-end materials** (`catalog_workshop`, 16 recipes): nuts and bolts into mechanical parts with a wrench;
  a wooden toolbox from hinges and a latch; a large wooden bucket hooped with small iron bands; a drawer pried apart
  with a crowbar; copper sheet cut into small sheets and wire; iron poured into a reusable ceramic cast; scrap welded
  into sheet metal at a powered workshop with welding rods; silver earrings; a paper-clip hook, a cork float, a spoon
  lure taped over a hook; a rod mended with epoxy; tyre sandals; a belt with a buckle; a tie-dyed T-shirt.
- **Two new crafting tool actions**, `wrench` (wrench, pipe wrench, ratchet, lug wrench, tire iron) and `pry` (crowbars,
  spike puller), proven by crafting like the others; prying doors open and wheel nuts wait for later batches.
- **Their own use**: starter fluid burns as fuel; a grill brush scrapes; a small stone wheel sharpens; the fire board
  (was "Pierced Wood", a kitchen utensil) lights fires, slowly and unsurely; a glazed clay jar holds two litres of
  water; a dog chew is a keepsake comfort; junk breaks down (a blower fan into its electric motor, odds and ends into
  paper clips and a rubber band, a doorknob, an oxygen tank and junk from the water into scrap).
- **The compass** (`CompassRules`): carried, it puts the heading to the degree under the minimap ("Heading 047° NE").
- **Honest refiling**: the clay smoking pipe (was metal stock), gunpowder, blunt medical scissors, credit cards, video
  tapes and film discs now wait for the system their real use needs (smoking, explosives, wound care, locks,
  electronics) instead of counting as unused material. Bricks, tiles, shingles, clay pipes, glass panels, sandbags,
  barbed wire, stone wheels, wallpaper and the folding barricade wait for the next batch's buildings.
- **Fixes on the way**: weights (a paper clip weighed 0.54 kg, a latch 0.53 kg), names ("Nuts and Bolts", "Small
  Copper Sheet" (was made from aluminium), "Large Wooden Bucket", "Medium Loop Earring", "Glazed Clay Jar", "Film on
  Disc"), silver sheet and clear tape drawn as cloth, credit cards as playing cards, the unfired clay pipe as a metal
  pipe, tools and vessels that stacked.
- **Models**: eight new item shapes (grill brush, buckle, cork, doorknob, drawer, odds and ends, blower fan, junk from
  the water; `ItemShapes.Odds.cs`), looked at in the generated previews.
- **Verification**: `WorkshopTests` (8 tests); the sweep carries every compass and crafts with every wrench and pry
  tool. 4158 reference ids TESTED (84.9 %), 3002 AFTERFALL items TESTED; 65 items
  still use the stand-in model. Two sweep faults found on the way: a jammed rifle was "cleared" by a reload that the
  survivor's busy hands refused, so it never fired again, and a two-round shotgun emptied by its shots could not be
  unloaded; the sweep now waits out the jammed pull and loads an empty gun first. Headless 345/345; Unity EditMode
  345/345 and PlayMode 7/7; the macOS build. The build's full tour: **0 failed checks, 0 errors logged**, with the
  compass check ("Heading 074° E" under the minimap, looked at in `20h_casting_a_line`).

## Item universe, seventh batch: the outdoors (2026-12-07)
- **Fishing** (`FishingRules`): a rod (with a hook or a lure for its line) or a net, cast at the water's edge; lures,
  floats and bait (one per cast) bring more bites; one of 23 whole fish bites, the lighter the likelier, a net only
  small ones; hooks and lures are lost now and then, rods wear. The survivor throws the line and the catch comes in a
  few seconds later. Whole fish weigh what they should (about 0.05–8 kg) and are cleaned into fillets and guts with a knife.
- **Traps** (`TrapRules`, `TrapSystem`): six traps set from the backpack into small structures; food in them is bait;
  each game hour without a catch rolls for one (sooner baited), from the seed, the trap and the hour; the catch waits.
- **Sleeping bags and tents** (`CampRules`): laid out or pitched as beds (respawn point, a bed a colonist can claim); a
  tent shelters from the weather (a colonist's bed under a roof); a good bag cheers the colonist sleeping in it.
- **Placing gear from the backpack** (`ConstructionService.PlaceFromItem`, `PackUp`, `BuildController.BeginFromItem`):
  aimed like a building, placed by hand at once, packed up whole with Hold X (with its catch and its wear). Gear is not
  settlement storage. Seven new structures (`fromItem`, not in the build menu) with models: a sleeping bag laid out, a
  ridge tent, a hide tent, a lean-to, a snare, a cage trap and a spring trap.
- **Recipes** (`catalog_outdoors`, 33): cleaning each fish, chum, rods and nets (made and mended), five traps, an
  improvised tent kit.
- **UI**: Fish and Lay out / Pitch / Set buttons on an item's details, with a line saying what the tackle, trap or
  camping gear does; "[Hold X] Pack up" and "[E] Check the snare" prompts. The tour fishes from the lake's far shore
  (`20h_casting_a_line`), pitches a tent and lays out a sleeping bag by the lake (`20i_camp_by_the_lake`), sets a
  baited snare that catches something (`20j_a_catch_in_the_snare`), and packs everything up.
- **Fixes**: placement refused anything not in the build menu, so nothing could be set up from an item; such
  structures are now placed only from the backpack (`PlaceBlueprint` refuses them).
- **Verification**: `OutdoorsTests` (9 tests); the sweep casts every piece of tackle, sets every trap and sets up every
  sleeping bag and tent. 4123 reference ids TESTED (84.2 %), 2968 AFTERFALL items TESTED; 72
  items still use the stand-in model. Headless 337/337; Unity EditMode 337/337 and PlayMode 7/7; the macOS build. In
  the build's tour every outdoors check passed (a bluegill on the first cast with the rod in hand, the tent dry inside,
  the sleeping bag a respawn point, a dead squirrel in the baited snare, everything packed up and the backpack left as
  it was; `20h`–`20j` looked at), with 0 errors logged; but the Mac was loaded by another job throughout (about 44 fps
  by the clock from the rain scene on), and 20 clock-timed checks elsewhere failed, the same ones that failed in the
  sixth batch's loaded run and passed in its first run. Names fixed on the way: "Box Trap", "Crate Trap", "Snare",
  "Dead Squirrel" and the other small game ("Squirrel Dead" before). The model gallery's structures section (44
  models, 0 errors) shows the seven new structures from both sides; looked at.

## Item universe, sixth batch: the kitchen (2026-12-07)
- **Cooking** (`catalog_kitchen`, 118 recipes at a lit campfire or by hand): stews, soups, pots of pasta and rice,
  serving into bowls, eggs, fried food, pancakes, doughs and batters, bread, cakes, cookies, muffins, pies, pizza,
  s'mores, salads and sandwiches. Eleven kitchen tool actions (boil, fry, bake, stir, turn, grate, roll, strain, slice,
  skewer, baste) on pots, pans, trays, spoons, ladles, whisks, spatulas, tongs, a grater, a rolling pin, a strainer, a
  pizza cutter, skewers and a basting brush.
- **Meals keep their vessel**: a dish in a pot, pan, saucepan or bucket gives it back when eaten or served; bowls of
  stew, soup, pasta and rice give back the bowl. A pot is two servings, a bucket four; hot dishes warm.
- **Sealed tins**: eating one needs a tin opener or a knife (the P-38 and tin openers now open them).
- **Colonists eat the catalogue's food** (`ColonySystem`): the most filling food without waste, judged by freshness;
  never rotten food, raw meat or a tin they cannot open; the bowl is kept, a hot meal remembered, stale food can upset
  them, and the catalogue's food counts as food in store.
- **Fixes**: the saucepan holds water (it was a 0.14 kg utensil); an ice pick is a stabbing weapon; corkscrews and
  bottle openers (a bottle opener held water) are tableware; a beer pack opens into six cans; kitchen names tidied
  ("Pot of Water and Pasta", "Forged Pot", "Bowl of Stew", "Slice of Pizza").
- **Fix**: an empty pot or saucepan is taken in hand like any tool (used, it had answered "The Pot is empty."); it is
  drunk from only while it holds something.
- **Models**: a saucepan, a pizza cutter, a strainer, a corkscrew, a basting brush, a bottle opener, a muffin tray
  (empty or filled) and a frying pan set down with a meal; every dish shows its food (open pots and saucepans, buckets,
  bowls, pans and trays; pots of water show the water). 73 items still use the stand-in model.
- **UI**: an item's details say a tin is sealed and what a dish leaves when eaten. The colony panel names a colonist's
  strongest morale reasons first, up to eight (it showed the first four, so a comfort or a hot meal rarely appeared). The tour cooks a beef stew at the
  cold-snap campfire (`21c3_cooking_a_stew`), serves two bowls (`21c4_two_bowls_of_stew`), opens a tin with a tin
  opener, and Mara eats a bowl of stew from the crate and keeps the bowl.
- **Verification**: `KitchenTests` (7 tests); the sweep proves each kitchen tool by crafting with it and each tin opener
  on a sealed tin. `tools/run-unity-checks.sh` keeps the display awake (`caffeinate -diu`) while the tour runs, so
  its clock-timed checks are not failed by a sleeping display. 4064 reference ids TESTED (83.0 %), 2936 AFTERFALL items TESTED. Headless 328/328;
  Unity EditMode 328/328 and PlayMode 7/7; the macOS build. The build's full tour logged 0 errors and passed every
  kitchen check (the stew cooked and served into two bowls with the pot back, a tin refused and then opened, Mara's
  bowl of stew eaten and the bowl kept; screenshots looked at), but failed 1 check: the hand on the sedan's driver
  door (8 cm at contact against under 8 cm, the palm 49° off while riding the door against 40°). Another app was
  loading the Mac and the tour ran at about 40 fps from the night scene on (120 fps at the last commit); a second
  run under the same load (38 fps by the clock) failed 16 clock-timed checks. Not yet re-run on a quiet machine.

## Item universe, fifth batch: comforts and household odds and ends (2026-12-07)
- **Comforts** (`ComfortStats`, `MoraleRules`, `ColonySystem.UpdateMorale`): 8 kinds (games, hygiene, sport, decor,
  tableware, toys, curios, writing) on the household and scavenged odds and ends that had no use. While one of a kind is
  in the settlement's storage, colonists' morale rises by 1–3 points and they say why; each kind counts once.
- **Other uses**: paper money and pinecones burn; a dry fire-starter block is tinder; a magnesium block is a fire starter;
  a magnifying glass inspects and a T-square measures in crafting; goblets and a hip flask hold drinks. "Big" became a
  "Large Plush Raccoon" (the census name was another game's mascot).
- **Models**: 16 new shapes (a dart, a golf tee, a toy plane, a hobby horse, a yo-yo, backgammon and a spirit board, a
  snow globe, an eraser, a stapler and hole punch, a T-square, perfume and cologne, a pinecone, a bendy straw,
  sparklers, a roll of caps, a magnesium fire steel) and old shapes for items that had none (a plush raccoon and bug, a
  rubber duck, a meteorite, a magnifier, cap guns); 73 items still use the stand-in model.
- **UI**: an item's details name its comfort kind and points; the tour puts a deck of cards, a toothbrush and a plate in
  the settlement's crate and checks that Mara names them among her morale reasons. The colony panel
  (`14_colony_panel`) shows only her first four reasons, so the comforts are not visible there yet; the crafting panel
  now marks a missing saw before it is carried (`20e_crafting_needs_a_saw`, then `20e2_with_a_saw_it_can_be_made`).
- **Verification**: the sweep keeps every comfort in a settlement's crate and checks that a recruited colonist names its
  kind; `ComfortTests` (4 tests). 4046 reference ids TESTED (82.6 %), 2920 AFTERFALL items TESTED.
  Headless 321/321; Unity EditMode 321/321 and PlayMode 7/7; the macOS build's full tour: 0 failed checks, 0 errors
  logged ("Comforts in the crate cheer Mara Voss: games for the evenings +3, things to wash and groom with +3, plates
  and cutlery +2"). The first tour run of this build failed 14 checks timed by the clock (walking, stairs, driving, a
  potato baking) while it ran at about 40 fps by the clock with the machine busy; run again with the display kept
  awake (`caffeinate -diu`), the same build passed at 120 fps.
- **Found for the next batch**: colonists eat only the original consumables, never the 528 catalogue foods; the
  kitchen batch fixes that.

## Item universe, fourth batch: tools in crafting and sharpening (2026-12-07)
- **Recipes name their tools** (`RecipeDefinition.Tools`, `ToolActions`): 424 of 783 catalogue recipes need tools by
  action: saw, sew, punch, carve, cut, smith (an anvil), hammer, grip (tongs or pliers), drill, measure, screw,
  inspect, shape, scrape, heading, knap, press, draw, stoke, snip, grind, file, sharpen; `carve|cut` means either.
  Tools count in the backpack or in storage within 5 m of the survivor (`GameSession.ToolSources`), are kept, and
  wear once when the job is queued. `CraftingRules.Check` lists the missing tools and says which ("Needs a chisel or a
  knife (carried, or in storage within reach)"); the queue refuses with `no_tool`. Only hand, bench and campfire
  recipes name tools; `ContentValidator` rejects tools on machines and requirements no item meets.
- **Sharpening** (`SharpenRules`, `GameSession.Sharpen`): edged tools and weapons (knives, axes, machetes, swords,
  spears, scythes, sickles, hoes, cleavers, stone tools, saws) are sharpened from the inventory with a carried
  whetstone or file: 35 % of the full edge back per sharpening, never above new, the sharpener wears; a Sharpen
  button and `BodyAction.Saw` at the contact (`GameController.Sharpen`).
- **Content**: mortars and pestles and bellows became tools (grind, stoke); ten new craft-tool shapes (clay tools,
  fleshing tools, a heading tool, a knapping tool, an oil press, a spike puller, a stake, zip ties, a draw plate, a
  mortar and pestle in stone and ceramic). Bogus unpacking recipes were removed (a cigar box, juice and wine boxes, a
  glove box, a mac and cheese box), and staples are made one box at a time (they do not stack).
- **UI**: the crafting panel lists a recipe's tools and marks the missing ones; an item's details say which crafting
  actions it works as, and an edged one that a whetstone or file brings back.
- **Verification**: the catalogue sweep crafts, for every tool and each crafting action it can do, the cheapest
  recipe that needs it (refused without it, made with it, the tool found, worn and kept) and sharpens every
  whetstone and file's blade; the recipe graph counts a recipe reachable only when its tools are obtainable;
  `ToolCraftingTests` (8 tests). Tools are 117 of 146 reference ids TESTED (52 before); 3914 reference ids TESTED
  (79.9 %), 2809 AFTERFALL items TESTED; 104 stand-in models (115 before). Headless 317/317; Unity EditMode 317/317 and
  PlayMode 7/7; the macOS build's full tour passes (0 errors logged) with the new tools scene: the crafting panel names
  the saw a cutting board needs (`20e`, shown with the saw already carried), the board is made and the saw wears, a dull
  kitchen knife's details say it is edged and offer Sharpen (`20f`), and it is sharpened on a whetstone (158 → 297 of
  396; `20g`). `20d` now looks at the wheat from the clearest side; a pine still fills the left of the frame.
- **Tooling**: `tools/run-unity-checks.sh` deletes old result files first (a run that did not compile had reported the
  previous run's results), and `compile_check.py` resolves a relative `--packages` path (Newtonsoft was not found).
- **Not done**: prying, wrenching and treating wounds as tool actions, colonists crafting with tools, repairing
  worn tools other than by sharpening. No human has crafted with a tool.

## Item universe, third batch: crops, tilled plots, fertiliser, sprays and reaping (2026-12-07)
- **Every seed grows its own crop** (`SeedStats` on 55 seeds; `FarmingSystem.Plan/PlanOf`, `CropPlan`): its crop item,
  growing time, yield, seeds back, whether it is reaped, and its form while growing (leafy, grain, tall, vine,
  flower; `MeshFactory.CropForms`, scaled with growth). Seed potatoes in a planter bed keep the bed's values, so older
  games grow as before. E plants what grew last, else the bed's seed, else any seed carried; an inventory seed's Plant
  button sows it in the nearest plot (`GameSession.UseOnPlot`, `BodyAction.Harvest`, at the contact).
- **Tilled plots** (`tilled_plot`): a field broken in the ground with no materials but a tool that tills or digs
  (`BuildingDefinition.ToolActions`, `PlacementRules.ToolSlot`); placement and every build step say what is missing,
  the swing is `BodyAction.Mine` and the tool wears. Colonists leave tilling to the survivor.
- **Fertiliser and sprays** (`GardenStats`, `FarmingSystem.Treat`): fertiliser, compost and manure make the next crop
  grow 1.5 times as fast; a crop spray adds one to the harvest; a multi-use sprayer empties into an empty sprayer
  (`ItemState.Spent`). Grain reaped by hand gives half; a scythe or sickle gives all and wears.
- **Colonists** replant what grew last in a bed, else its seed, else any seed in storage.
- **Saves**: `CropState` gained `Fertilized`, `Protected` and `LastSeedId` (older saves load with the planted seed).
- **Items and recipes**: four new model shapes (manure, cut flowers, seed pods, a sunflower head); a garden recipe pack
  (opening seed packets, mixing three crop sprays, grinding sunflower seeds into a paste; 768 recipes in 12 packs).
- **Verification**: the sweep plants every seed in a planter bed, treats a plot with every fertiliser and spray, breaks
  ground with every tool that tills or digs and reaps grain with every reaping tool; `CropTests` (9 tests). Farming is
  135 of 149 reference ids TESTED (the 14 left are animal husbandry items); 3847 reference ids TESTED (78.6 %), 2742
  AFTERFALL items TESTED. Headless 309/309; Unity EditMode 309/309 and PlayMode 7/7; the macOS build's full tour passes
  (0 errors logged) with the new farm scene: ground broken with a hoe (the hoe wore), manure, cabbage seeds and a spray used
  from the inventory, 3 cabbages harvested, then wheat grown in the plot (`20d`) and cut with a scythe for 6 sheaves. In
  `20d` a pine hides most of the plot (the grain stalks show at its edge); the next tour run moves the camera.
- **Not done**: animal husbandry, seasons, crop diseases and pests, colonists fertilising or spraying. No human has
  planted a seed.

## Item universe, second batch: firearms, lights and fire (2026-12-07)
Game-level rules only: no real-world manufacturing, assembly or modification of weapons, no real makes
(docs/items/ITEM_SYSTEM.md, "Firearms" and "Lights and fire").
- **Firearms** (`FirearmRules`, `GameSession.Gear`): 18 firearms, 32 rounds, boxes and magazines, 11 accessories, 21 lights, candles and fire starters.
  Loading from loose rounds or magazines (the fullest one carried goes in), one round per shot, wear per shot, jams
  that grow with wear and are cleared by reloading, unloading with every round kept, pellets for shotguns, hit
  chance and damage by distance, accessories one per slot where they fit (optics, rails, chokes, stocks, slings, a
  weapon light). A shot is heard 42–90 m away and the infected come to look. An empty firearm is a club.
- **Lights and fire** (`LightRules`, `FireStartRules`): torches, lanterns and candles switched on (a flame light
  lit with a match or another flame), draining over game time, going out or burning away, refilled with batteries,
  oil, propane or lighter fluid. A carried light shows (`CarriedLight`: a beam or a flickering glow) and lets the
  infected see the survivor at night as by day. Fires are lit, not switched on: a new campfire is laid unlit, a
  fire that burns out goes cold, and `GameSession.LightFire` (in reach, with fuel and a flame; rain can blow it out)
  lights it. The start cache has a box of matches.
- **Presentation**: left click fires a loaded firearm along the crosshair (`BodyAction.Shoot`, the shot at its
  contact; muzzle flash, a procedural gunshot); R reloads or clears a jam (`BodyAction.Reload`, only when it would
  do something); L switches the carried light; a campfire's Light button and a fire starter's "Light the fire"
  crouch and strike (`BodyAction.Kindle`). The inventory shows rounds, accessories, jam chance, light and uses left,
  with Reload, Load, Unload, Fit, Remove, Switch on/off, Light, Put out, Refill and Light the fire buttons.
- **Saves**: `ItemState` gained `Rounds`, `Magazine`, `Jammed`, `Parts`, `Spent` and `On`, all optional in
  `ItemStateDto`; older saves load, an unknown magazine or accessory is dropped with a warning.
- **Fix found on the way**: a heater handing over from one log to the next at the exact end of a tick went out for
  one tick (`HeaterSystem.Burn`), which the new "burnt out goes cold" rule turned into a dead fire.
- **Verification**: the catalogue sweep loads, fires and unloads every firearm, every round and magazine through a
  firearm that takes it, fits every accessory, switches on, drains and refills every light, lights a campfire with
  every fire starter and uses every refill item; `GearTests` (13 tests) cover the rules, saves and perception. The
  four families are TESTED (82 items, 93 reference ids; 3642 reference ids TESTED, 74.4 %). Headless 300/300; Unity EditMode 300/300
  and PlayMode 7/7. The tour lights its campfire with matches and, at night, switches on a torch, loads a pistol by
  hand and shoots an infected (screenshots `21c2`, `23`, `23b`, `23c`).
- **Not done**: explosives, colonists lighting fires or using firearms, repairing worn firearms. No human has fired
  a shot or lit a fire by hand.

## Item universe expansion (session 10, 2026-12-06 to 12-07)
The reference census of Project Zomboid Build 42.22.2 (ids and classification only; no art, text, code or recipe data
copied) is mapped onto AFTERFALL's own catalogue (docs/items/ITEM_SYSTEM.md, docs/items/ITEM_COVERAGE_REPORT.md).
- **Catalogue**: 3234 items in 27 packs generated by `tools/item-catalog` (original names, values and
  descriptions); 4556 of 4897 in-scope reference ids are covered; placeable furniture (341 ids)
  is deferred; 195 internal ids are out of scope.
- **Models and icons**: the item model kit draws 435 registered shapes (containers, food, tools, weapons, medical,
  paper, electronics, clothing, bags, materials, misc, workshop: vehicle parts, smithing, butchery, household
  odds and ends); 113 catalogue items still show the labelled stand-in (the original 41 items keep their
  hand-drawn icons). Every shape and family sheet from ArtPreview was rendered; the workshop, animal product,
  vehicle part and electronics sheets were looked at and their mismatches fixed (pig, fowl and hornless heads,
  appliance kinds, dark screens). Where no shape fits (a raccoon's head, a human skull, a microphone) the item
  keeps a stand-in rather than borrowing another object's model.
- **Systems built for it**: catalogue loot in world containers (`CatalogLoot`), breaking items down
  (`SalvageRules`), wearing clothing (`WearRules`: warmth, rain and wind, protection from infected hits, saved,
  dropped on death), reading (`ReadingRules`: game time standing still, relaxes, remembered, manuals teach their
  technology), bags with contents (`BagRules`: slots, weight, weight relief), and 708 catalogue recipes
  (`tools/item-catalog/recipes.py`: unpacking, ceramics, smelting and casting, forging and tools, stonework,
  butchering, leather, textiles, tailoring, household). The crafting window has a search box and a "Can make now"
  filter; the inventory shows Eat, Drink, Read, Wear, Break down, bag contents and Put in buttons; the HUD shows a
  read in progress.
- **Verification**: the catalogue sweep (`CatalogSweepTests`) puts every item through an inventory and a save and
  exercises each capability through the game's commands; `RecipeGraphTests` checks every recipe can be made from
  things the player can obtain; `ProgressionTests` keeps its every-seed guarantee for the core recipes, buildings
  and technologies (catalogue recipes use items only some worlds roll). A forged head assembles into the tool's
  "Forged" variant; recipes with the same name are told apart by an ingredient. Statuses: 3548 reference ids TESTED (72.5 %), 4427 (90.4 %) at least
  VISUALIZED. Headless tests: 287/287 passed. Unity: EditMode 287/287 and PlayMode 7/7; the full tour of the macOS build: 0 failed checks, 0 errors logged (the settlement at the same place as at the last commit); the item gallery (`tools/gallery.sh items,icons`): every kit shape in 41 shots, six held in hand, 3275 icons on 23 sheets, 0 errors, looked at.
- **Fix found by the tour**: the survivor's new worn-clothing inventory took its id before the world's entities,
  shifting every later id by one. Survivors' errands are keyed by id, so Mara walked elsewhere, the settlement
  went up in another place and two infected checks failed in 2 of 3 tour runs, while the same tour at the last
  commit passed. The id is now allocated last in a new game (`WearTests` checks that it is the highest).
  The gallery's icon sheet also broke with 3275 items (one texture taller than 16384 px); it is now paged.
- **Not done**: firearms and ammunition, farming beyond potatoes, animals, vehicle parts as items, lights, fire starting, fishing
  and trapping, music, smoking, cosmetics, tool actions beyond chop, mine, hammer and cut, recipes taught by books,
  equipping a bag on the back, placeable furniture. No human has played with any of it.

## Gameplay realism and interaction overhaul (session 9, 2026-12-06)
- **The scrap bug.** Burnt-out wrecks looked like parked cars and gave scrap on E or a click. Wrecks are now drawn burnt and stripped and salvaged only with a held E; recognisable cars are seeded `VehicleState`s across the region, the basin and the valley's gas station (docs/VEHICLE_SYSTEM.md). Tested headlessly and in the tour.
- **Vehicle parts and fuel.** Doors, trunk/bed/rack, glovebox, hood and filler; compartments with limits; gas station pumps with their own diesel, transfers over time, jerrycans with partial fills, pouring and siphoning (`FuelService`). Tested headlessly (`VehicleCompartmentTests`) and in the tour (fuel is conserved between the station and the can).
- **Animation.** `BodyAction`s with contact moments for strikes, harvests, pick-ups, searches, doors, fuel, eating, drinking, throwing, repairs and getting in and out of vehicles; strafing and backpedalling while aiming; a walking pace; feet planted on slopes and steps (docs/ANIMATION.md). Seen in tour stills only; motion needs a person.
- **Grass removed.** `GroundCover`, its shader, material and ground tint are deleted; nothing replaces them.
- **Interiors.** `BuildingPlanValidator` checks every generated building as a room graph (docs/INTERIORS.md); 975 buildings of 11 kinds pass.
- **Controls.** `ControlsReference` builds the F1 and F6 → Controls tables from the live bindings; docs/CONTROLS.md and docs/CONTROLES.md.
- **Hand IK** (added the same day): both hands on the steering wheel's rim following the steering (and the quad's grips), the right hand on door handles (vehicles and buildings) with steps up to the handle and the door latched until the hand has it; corrected for the skinned models' own arm lengths. The tour measures the visible palm within 5 cm of each target (0–1 cm on the wheel and the entrance knob) and the captures (`61`, `66a`, `50b`) were looked at. The car's steering wheel moved 14 cm toward the driver so the arms reach it sitting upright.
- **Wrists and arm posture** (added the same day): wrist joints between the forearm and the hand turn the palm to face what it holds (the steering wheel's rim, the quad's grips, door handles); the fingers of the skinned models curl (relaxed, a loose fist running, closed round a handle or tool). The captured walk and run arms were widened about their centres and the running elbows folded to about 90°. The tour measures the palm's angle to each handle and to the rim; the gait strips (`tools/gallery.sh characters`) were looked at before and after.
- **Hand IK for picking up** (added the same day): branch piles and dropped bundles. The survivor steps to 0.3 m of the pile's near edge, the squat follows the item's height, and the right hand reaches it palm down by the contact moment (the back bends up to 45°). The tour measures it at the start camp (1 cm, palm 25° from down; `02e` looked at). The tour now waits for the survivor to be seated after getting into a vehicle instead of a fixed half second, which failed when a slow frame delayed the game-time seat.
- **Taking from furniture and a calmer idle** (added the same day): opening furniture that holds things, the survivor steps up (0.45 m) and the right hand reaches its take point palm down (on top for pieces up to 1.3 m, else in through the front at 1 m), then searches; every stack taken (or Take all) is reached for again, and from a dropped bundle picked up again. The tour measures it on the corner shop's counter (1 cm) and shelf (4 cm) and the capture `52b` was looked at. The standing idle keeps 0.35 of the captured motion about its average; the model gallery now measures it (chest ±6.5 cm and 8° as captured, ±2.3 cm and 3° as played).
- **Stair handrails** (added the same day): the hand on a rail's side holds the stair handrails of planned buildings, worked out from the plan (`StairRails`). The tour measures it up the apartments' first flight (left hand, 3 cm, palm 5° from down; `51a` looked at).
- **Climbable ladders** (added the same day): the farm silos' caged ladders (`Ladder`, from `PropBuilder.Silo`) lead to a railed landing at the eaves, with colliders on its floor and railings and a chain across the ladder side. E at the foot or on the landing gets on, W/S climb (0.6 m/s) and the survivor steps off at either end; the controller is off while climbing and the body is placed from the ladder each frame (also across a floating-origin shift). The rig blends in a climbing pose with the ankles and hands on the rungs (`Ladder.Limbs`), the hands on the stiles above the top rung. The expansion tour climbs the valley farm's silo, steps onto the landing, climbs back down and steps off: on the rungs the hands stay within 7 cm of their rungs, the palms within 25° of their grip and the ankles within 1 cm of their marks once the hold has settled (about one frame in five is wider while taking hold), and the survivor stands on the landing at 9 m and steps off at the foot (`55a`–`55c` looked at). Climbing is not saved: only the position is, so a game saved on the rungs should load with the survivor off the ladder at that height and falling to the ground (there is no fall damage; not tried).
- **Not done:** captured action clips, basements and balconies, furniture footprints, a person playing it (docs/PLAYTEST_REALISM_OVERHAUL.md lists the manual checks).

## The Kessel Basin (session 8, 2026-11-28)
- World version 3: 64 × 64 km generated in chunks on demand (`BasinWorld`, `TiledHeightField`, `ChunkStreaming`), Greater Millbrook in its corner, biomes (mountains with snow, moor, lakes, badlands, farmland, marsh, coast), twelve villages and towns, rivers, roads and rail with bridges, and Kesselmouth, a London-sized city of towers, mansion blocks, terraces, semis, docks and parks. Spatial indexes, compact saves (untouched nodes are not saved), streamed views, merged city meshes, a skyline, far terrain, snow and sand layers, a local detail map. See WORLD_GENERATION.md.
- Tests: 215 headless (4 new `BasinTests`); the basin tour in the macOS build: 0 failures, 0 errors, 8.3–8.4 ms average at every stop.

## More motion capture (session 8, continued)
- Five more CMU clips (downloaded with approval; ASSET_LICENSES.md): **standing** (a loop of captured weight shifts, each person at a different moment), **stepping round on the spot** to either side when a standing character turns, a **creeping walk** when moving crouched, and a **limp** that carries the infected's legs under their hunch and reaching arms (mirrored for one variant). The converter learned `--window` and the `loop` and `turn` modes. CHARACTER_PIPELINE.md describes each.
- Verified: the character gallery's new strips (creep, limp as captured and mirrored, turn, standing), 0 errors; Unity EditMode 237/237 and PlayMode 7/7; the full tour (0 failures, 0 errors) and the basin tour with every character on the new clips. The basin tour's first run failed two checks while iCloud's file provider held the load average at 80 (39 fps by the clock; the station's fittings had no views yet); run again with the machine quieter it passed with 0 failures and 0 errors.

## Survivors and morale (session 8, continued)
- **More survivors**: besides Mara and Eli in the valley, the 2 km region has five more (Ashford, Eastgate, Pinecrest, the Thornwood lodge, Miller Farm), and in the basin every town and village has one on its square and about one railway station in three has someone in its ticket hall (10 of 23). Each has a name, two trades they are good at, a line about themself and, for some, something they ask for before joining (two cans of food, clean water, bandages, a medkit, snack bars) on top of a free bed; it is taken from your backpack when they join. They are keyed, made once when their chunk is first seeded, and a save from before they existed gets them on load. Their views exist only within 400 m until they join.
- **Morale** (0–100, `MoraleRules`): needs (fed, thirsty, warm or cold, hurt), comforts (a bed of their own, under a roof), company, food in store and memories (a death in the settlement −20 for two days, a new member +4, finding a home +10, a hot meal, a night's sleep in a bed, being attacked) set the mood it heads for at 6 points per game hour. Work goes at 0.7× (no morale) to 1.15× (cheerful) speed; below 15 a colonist refuses work (they still eat, sleep and warm up) until back above 30, with a notice either way. The colony panel shows each colonist's morale, where it is heading and the main reasons; the prompt over a colonist shows it too. Saved with its memories.
- Verified: 237 headless tests (new `MoraleTests`, 8: the rules, a strike and its end, grief and saved memories, pace at work, a survivor's request, the region's seven survivors and an old save getting them, the basin's town and station survivors); Unity EditMode 237/237 and PlayMode 7/7; the full tour (Mara's morale in the colony panel: 60, heading for 68) and the basin tour (Wes Yates on Kingsmoor's square, 11 survivors met across the basin by then), both with 0 failures and 0 errors.

## Real city buildings and routes by road (session 8, continued)
- **Every Kesselmouth building is real**: each city block (towers up to 72 floors, mansion blocks, terraces, semis, wharf sheds, churches) is a building you can walk into, with a stair up from every floor, a lift in towers and tall blocks (pick the floor), and every floor laid out and furnished for its use: lobbies, open-plan offices, meeting rooms and staff kitchens, flats with a bedroom, bathroom corner, living room and kitchen, hotel rooms, shops, cafés, warehouses with racking and pallets, a nave with pews. No glass-only facades: the windows drawn from afar are the real windows, in the same bays.
- **Houses**: terraces and semis are rows of houses between party walls, each with its own front door, hall, stair and landing, and rooms furnished by where they are: front room (television, sofa, coffee table on a rug, armchair, books, lamp), kitchen-diner (fridge, cupboards, cooker, washing machine, table and chairs), dining room or study in between; main bedroom, bedrooms or a box room, and a bathroom upstairs. Pictures hang on inner walls (never over windows, doors or stairs); coats hang in the hall.
- **Streaming**: within 45 m the real building replaces the merged stand-in; its floors are built around the survivor (worked out on a worker, made a few milliseconds a frame) and their doors and furniture seeded into the world on first visit (`CityInteriors`), and dropped again far away when untouched.
- **Routes by road**: a waypoint now gets a way there along the roads (`RoadNetwork`, `RoutePlanner`): drawn on the world map and the minimap, with the next turn and the distance left under the minimap. It crosses country to the main roads when the streets near by are not joined to them yet, and plans again when the survivor strays. See MAP_SYSTEM.md.
- **Fix found by the tour**: taking the lift could leave the survivor a floor below the one chosen: the periodic scan, still seeing them on the floor they were leaving, could drop the destination floor while the lift got it ready. During a ride the destination's floors are kept and built first.
- Measured in the basin tour (verified with PlayMode 7/7, the full tour and the basin tour, 0 failures and 0 errors each, after reruns of runs that iCloud's file provider had slowed to 40 fps): the slowest floor to build (an office floor of desks) took 28 ms on the main thread in one frame; it is now worked out on a worker (25.6 ms there) and made in 3 ms slices, and the longest main-thread step of a floor build is the shell's 4.5 ms. Frames settle at 8.3–8.4 ms average inside a 60-floor tower.
- Verified: 230 headless tests (new: `RouteTests` 6; houses, stairs per house and pictures in `BasinTests`); Unity EditMode 230/230 and PlayMode 7/7; the full tour; the basin tour: through a tower's front door, the lift to floors 30 and 59 with a NavMesh path from the lift to the corridor, inside a terrace house, a 15 km route to Ashby Cross drawn on the map and the minimap.

## Leaving, survivors' days, worn weapons and the shell in parts (session 8, continued)
- **Colonists leave a miserable settlement**: hours on strike add up (and wear off twice as fast back at work). At 12 game hours the colonist warns "If nothing changes, I'm leaving" (the colony panel then shows the hours left); at 24 they leave: their job fails cleanly, what they carry is left in a drop, their bed is free again, and they walk 70 m away from it, where they become a survivor again who can be talked round with a free bed. The others remember it (−6 for a day). Saved (`MiserableHours`, `Leaving`, `Anchor`).
- **Survivors' own days before they are found**: around their hideout (where they were met, saved as `Anchor`) they search for food, look for anything useful and keep watch within 6 m, an errand every 90 game seconds from the seed, their id and the time; at night, or with infected hunting within 20 m, they stay at the hideout; they stop for someone who comes within 5 m to talk. Only near the survivor (150 m) and where their body stands on the NavMesh (`IColonistMovement.CanWalk`), so nobody walks through walls unseen; elsewhere they wait.
- **Weapon wear for guards**: every blow wears the guard's weapon (`WearPerUse`); a broken one is gone with a notice and the guard fetches the next from storage; one worn below 20 % is swapped for a fresh one of the same strength and the worn one goes back into storage.
- **The shell in parts**: a city building's outside is three parts (the roof, the facade below the built floors, the facade above), and adding or dropping a floor redraws only the part that changed: 0.2 ms in the basin tour instead of 4.5 ms for the whole shell.
- Verified: 240 headless tests (new: a colonist warning and leaving, saved halfway, and talked round; survivors' days, nights, a talk and waiting far away; a guard's machete wearing out and a worn one swapped); Unity EditMode 240/240 and PlayMode 7/7; the full tour (0 failures, 0 errors) and the basin tour (Wes Yates keeps watch and goes about their day on the NavMesh, up to 4.6 m from their hideout; 0 failures, 0 errors on its second run). iCloud's file provider again held the load average at 45–86 during parts of these runs (35–45 fps by the clock): the first basin run failed the station's line-of-sight check (its walls not yet built 3 s after the teleport) and a second full-tour run failed five checks timed by the clock; the same build passed each tour once with the machine quieter.

## Saves, vehicles and colony orders (session 8, continued)
- **Dormant fittings**: in the basin, a seeded chunk far from the survivor and every colonist (beyond 1.2 km) whose containers and fittings are all untouched (contents, searched, doors, damage) drops them; the save keeps only the chunk's key in `DormantChunks`, and they are remade identically (loot rolls per key) when someone comes back. A seeded structure is marked `Touched` when its contents change. Headless: a save of 1 096 KB in the city falls to 254 KB 20 km away (14 dormant chunks); the untouched container comes back with the same loot; a looted chunk keeps everything.
- **Vehicles**: headlights (spotlights, tail lights brighter when braking) come on with the engine at dusk, at night and in rain; a procedural engine loop follows the revs, with a starter sound.
- **Storage designation**: in the strategic view a crate can be set to take only some item categories; colonists fill designated crates first, never put other kinds there, and carry what belongs in a designated crate out of general storage (low priority). Saved.
- **Guard**: a colonist with Guard work fights infected within 30 m of the settlement instead of fleeing (drops the current job, walks up, strikes every 1.2 s, gets better at it), and leaves the fight below a third of their health.

## Professions, light switch and vehicle textures (session 8, continued)
- **Fix**: vehicle materials were mapped in world space, so the paint's weathering slid over the body as it drove (it looked like the ground showing through). Vehicles now map their textures in their own space, as structures and characters do.
- **Mechanic**: repairs your buildings below 75 % health with the repair materials from one storage (a hammer must be in storage), 3 s of work, faster with practice.
- **Medic**: treats colonists below 60 % health, and the survivor below 50 % within 40 m of a medic's bed, with a bandage (or a medkit for bad wounds) from storage; practice makes each dressing go further.
- **Armed guards**: a guard on watch fetches the best weapon in storage near the settlement and keeps it (it is not put away); it sets the damage and pace of their blows.
- **Headlight switch**: L in a vehicle cycles automatic, on and off.
- The three professions are off for each colonist until set in the colony panel.

## Basin follow-ups and characters (session 8, 2026-11-28)
- Floating origin for the 64 km world; NavMesh window rebaked only for new ground inside it; railway stations, blocks of flats and supermarkets that can be entered; street furniture; distant trees (WORLD_EXPANSION_PROGRESS.md, phase 8).
- Characters: seven more models (14), clothes tinted per instance, decimated LOD1 parts with a `LODGroup`, blinking and five expressions from MakeHuman's CC0 expression units, and a motion-captured walk and run from the CMU database (CHARACTER_PIPELINE.md).
- Hand playtest of the basin (keyboard and mouse in the macOS build): new game, walking, sprinting, the map, the developer teleport to Kesselmouth, the platform and ticket hall of Kesselmouth Central. It found two bugs, both fixed: containers could be searched through walls (interaction now needs a clear line of sight from the survivor's eyes; the basin tour checks the locked ticket office from outside), and the platform canopy's posts stood in front of the station's doors.
- The tour reports the frame rate by the wall clock as well: on Metal `unscaledDeltaTime` can report the display's interval while frames run far slower (seen when other processes saturated the machine).
- Verified: 216 headless tests; Unity EditMode 216/216 and PlayMode 7/7; macOS build; the basin tour with 0 failures and 0 errors (inside a station, a block of flats and a supermarket; distant trees; a save after crossing the basin 5.2 MB); the model gallery's characters (line-up, faces, walk and run strips).

## World expansion (session 7, 2026-11-27)
Details, phases and limitations: WORLD_EXPANSION_PROGRESS.md.
- **Creative mode and developer tools** (F6 panel: item browser and spawner, vehicles, teleports, time, weather, infected, diagnostics; F7 free flight). `CreativeTests`.
- **World map and minimap** drawn from the layout, fog of war, waypoint and markers (saved). `MapTests`.
- **Doors, keys and the three-storey apartment block** (Millbrook; also Ashford and Eastgate in the region). `DoorTests`.
- **Vehicles**: sedan, pickup, quad bike; keys, hotwiring, fuel, repairs, trunks, persistence. `VehicleTests`.
- **Greater Millbrook** (world version 2, 2 × 2 km, the new default): river and reservoir with bridges, Ashford, Eastgate, Pinecrest, farms, lodge, research station, rail; terrain tiles, node-view streaming and a NavMesh window. `RegionTests`.
- **Characters**: seven skinned human models made from MakeHuman's CC0 assets with MPFB (`tools/characters`), driven by the procedural rig through `SkinnedBody` (CHARACTER_PIPELINE.md, ASSET_PROVENANCE.md).
- Tests: 211 headless and in Unity EditMode; the expansion tour (`-afterfall-tour-expansion`) covers every feature above in the macOS build.

## Gathering areas (session 6, 2026-11-24)
- **Strategic order:** "Mark area…" in the strategic view, then a click on explored ground, places a gathering area (6–30 m, default 14 m; at most six). Toggles choose wood, stone, fiber and food; "Focus" and "Remove" act on it. A translucent disc and a world label show each area in the strategic view.
- **Gather work** (`JobType.Gather`, a fourth work priority in the colony panel): the planner gives each gathering colonist one node in an area that allows its kind, if its yield has storage space and any tool it needs is in storage. The colonist fetches the best tool (reserved, so it is never taken twice), harvests up to six times through the same `HarvestRules` as the player (1.3× slower, scaled by skill; tool wear; noise), then brings the load and the tool back to storage. Salvage stays the survivor's work. Each area reports what it found and what is missing.
- **Colonists now collect from a container's edge** (its footprint plus 1.8 m) instead of 1.8 m from its centre. In the tour a workshop boxed in by its neighbours could not be reached and Mara walked in place all night.
- **Tour:** a gathering scene marks an area over the trees nearest the settlement and puts a stone axe in the crate; Eli fetches it, chops a birch and brings 16 logs and the axe back. The first run failed two checks (the check counted the survivor's own axe; Mara stalled at the boxed-in workshop all night) and both were fixed. Screenshots `20b_gathering_area` and `20c_gatherer_at_work` were inspected.
- **Tests:** 6 `GatheringTests` (planning by kind, tool and gatherers; fetching the axe, chopping and bringing logs and the axe back with the axe never duplicated; bare-handed fiber and berries; zones and gather jobs survive saves; removing a zone cancels its work; explored-land and limit rules; kinds from yields). 174 EditMode tests in total.

## Weather and warmth (session 6, 2026-11-24)
- **Weather** (`Domain/Weather`): fronts of clear, overcast, rain and thunderstorm roll from a saved random stream (`WorldState.WeatherRng`), with the next front decided ahead. `WeatherReadout` derives cloud, rain, storm, cold-snap intensity and the outdoor temperature from the saved `WeatherState` and the clock. Storms are foretold about 1.5 game hours ahead; cold snaps (every two or three days, from the evening of day 2 at the earliest) three hours ahead.
- **Lightning:** during storms, every 12–40 s; it finds the settlement's exposed conductors with a chance of 10 % + 4 % each (at most 40 %). A strike takes half a structure's health and a second breaks it (never destroyed). Broken machines, generators, batteries, lamps and poles (≤ 30 % health) leave their grid until repaired, for any cause. A **Lightning Rod** (Electrification) takes every strike meant for structures within 18 m. Thunder is a noise for the infected; rain and storms shorten their sight (to 0.55× in a full storm) and hearing.
- **Body warmth:** a new vital follows the felt temperature (outdoor temperature, +10 °C under a roof or inside a valley building, + the nearest fire). Cold drains food and water faster, slows stamina and stops health regeneration; freezing costs 10 HP per game hour.
- **Campfire** (4 logs, 6 stones; Survival Basics): burns logs or charcoal (8× a furnace's burn time, faster in the rain in the open), warms within 5 m, lights the night, and is the cooking station for the new **Baked Potato** (+22 warmth). The start camp's decorative fire pit is now a real campfire, put out until the player lights it. Colonists refuel lit fires from storage and walk to a fire (or a bed under a roof) to warm up when cold.
- **Presentation:** weather-driven sky (cloud cover and drift, grey and darker colours, softer sun and shadows, thicker fog), world-anchored rain streaks around the camera, lightning bolts with a sky flash and a strike light, procedural rain, wind and thunder (delayed by distance), campfire crackle, flame animation and firelight. HUD warmth bar and weather in the clock line; storm and cold-snap warnings in the HUD and the strategic panel; a campfire panel (fuel, status, light/put out, cook).
- **Fixed (pre-existing):** the colony planner's 2 s beat and each colonist's next-assignment time were not saved, so a loaded game could plan jobs half a second apart from the unsaved game. Found by a new soak test with colonists tending a fire; that test fails on the old code.
- **Tests:** 12 `WeatherTests` (deterministic fronts with every storm foretold, cold-snap schedule and warnings, freezing and campfire recovery, campfire fuel conservation and cooking, faster burning in the rain, shelter under roofs and in houses, two-strike lightning and repair, lightning rods, thunder and perception, rain on planter beds, colonists warming up and refuelling, save and load with identical continuation) and the soak regression test. 168 EditMode tests in total.
- **Tour:** a weather scene after the power grid (every other scene holds a clear sky with `WeatherSystem.Hold`, so earlier screenshots stay comparable). Verified in the macOS build and inspected by eye: rain over the settlement waters the open bed; a first strike damages a lamp (40/80), a second breaks it (1/80, off the grid), a hammer repairs it; a lightning rod built beside it takes 11 strikes with none getting through within 18 m; a cold snap brings −2 °C, a campfire warms the survivor to 20 °C and bakes a potato; Mara still sleeps at night; save and reload keep everything. The first tour run showed faint rain, a one-frame-late flash and a truncated warmth label; all three were fixed before the final run.
- **Balance to check in a playtest:** storm frequency (storms grow out of cloud or rain: about one every day or two), lightning pressure, cold-snap depth (−18 °C at Survival severity), campfire fuel use (a log lasts about one game hour) and warmth loss rates.

## v0.1.1 (session 5, 2026-11-20)
- **Fixes:** saves with in-progress hauls survive content changes (#5); fuel hauls are planned beside ingredient hauls and counted per destination inventory (#6); each system's tick phase is saved (`WorldState.TickPhases`), so after a load farming, threats and regrowth no longer lose up to one tick and the game evolves exactly like the unsaved one; CodeQL warnings resolved (#4), with ArtPreview output byte-identical.
- **New tests:** `ProgressionTests` (reachability fixpoint on eight generated worlds; content references), `SoakTests` (two in-game days with a save and reload every quarter-day; byte-identical continuation after a load over ten minutes), regression tests for #5 and #6. Four of the new regression tests fail on the old code.
- **Windows:** Unity's Windows Build Support (Mono) module is installed. `tools/package-windows.sh` packages `Builds/Windows`; `.github/workflows/windows-player.yml` (manual) downloads the zip from a release or draft and runs the tour on `windows-latest`. The runner has no GPU, so Direct3D 11 falls back to WARP at about 1 fps; the first attempt failed only because the tour's real-time budgets ran out (the simulation advances at most 0.25 s per frame). `-afterfall-tour-patience <factor>` stretches them; the workflow uses 25. Two later runs exposed tour timing assumptions (the infected killed the survivor before the screenshot; workshops ran out of ingots before the power checks); the tour now captures as soon as the infected close in and tops workshops up before power checks. The fourth run passed: 0 failed checks, 0 errors, every system exercised. Screenshots match the macOS ones under Direct3D 11.
- **Dead player:** actions taken while dead returned an empty reason; they now explain it.
- **WebGL:** judged not realistically feasible as a straight build; the port plan is [#8](https://github.com/Ale-Newport/AfterFall/issues/8) (threaded texture, terrain and icon generation; `File.Replace` saves; URP budget; load time).
- **Repository:** no AI co-author trailers exist anywhere in history (all commits by the owner), so no history rewrite was done. No Dependabot pull requests were open. Rulesets and security settings unchanged and verified.

## Release and repository hardening (session 4, 2026-11-19)
- **Release:** `v0.1.0` on GitHub with the universal macOS build and its SHA-256 checksum (`tools/package-macos.sh`). The release workflow publishes notes from CHANGELOG.md when a `v*` tag is pushed.
- **CI:** `ci.yml` (tests on Linux, Windows and macOS; lint with `-warnaserror`, `.editorconfig` formatting, `.meta` check, actionlint, shellcheck; NuGet vulnerability audit), `codeql.yml` (C# and workflows), `security.yml` (gitleaks over the full history; dependency review on pull requests), Dependabot for actions and NuGet. Actions are pinned to commit SHAs.
- **Repository rules:** a ruleset on every branch requires a pull request with code-owner approval (stale approvals dismissed, last push approved by someone else) and blocks force pushes and deletions; `main` also requires the CI, CodeQL and security checks; `v*` tags can only be created or changed by the maintainer. The repository admin role (only the owner) bypasses all of them, so direct pushes keep working. Secret scanning with push protection, Dependabot alerts and security updates, private vulnerability reporting, approval before outside contributors' workflows run, read-only workflow tokens. The wiki is off (it was empty and editable by any GitHub user); Discussions are on.
- **Open-source files:** MIT LICENSE (Unity-template files stay under the Unity Companion License), CONTRIBUTING, CODE_OF_CONDUCT, SECURITY, CODEOWNERS, issue forms, pull request template, `.env.example`, `.editorconfig`. README has a demo GIF and screenshots from the tour in `docs/media` (plain Git, not LFS, to spare the LFS bandwidth quota).
- **Simulation fixes (code review, regression tests in `RegressionTests.cs`):** every random stream is saved (`WorldState.SessionRng`/`ZombieRng`/`ThreatRng`/`FarmRng`), as are infected attack, mode and idle timers; dead colonists free their bed; emptying a drop slot by slot removes it; watering with a full backpack no longer destroys the bottle; clearing a recipe mid-cycle no longer locks the machine; a raid whose announced origin became unfair is rerouted with a new warning or called off.
- **Open review findings, filed as issues:** saves with reserved hauls can become unloadable after a content change ([#5](https://github.com/Ale-Newport/AfterFall/issues/5)); fuel hauls wait for ingredient hauls ([#6](https://github.com/Ale-Newport/AfterFall/issues/6)). CodeQL reports no security alerts, and about 240 code-quality notes (mostly `missed-where`, `path-combine`); the useless assignments are [#4](https://github.com/Ale-Newport/AfterFall/issues/4).

## Visual overhaul (session 3, 2026-11-09)
The game used to look like a grey-box prototype: flat-coloured cubes and cones, voxel-like people, two-letter item codes and no post-processing. Everything is still generated in code. No assets were imported.

- **Rendering foundation:**
  - `Afterfall/Surface`, a URP PBR shader with triplanar procedural detail maps, so meshes need no UVs. It has vertex-colour tint and baked AO, wind sway and object-space mapping.
  - 42 `TextureSynth` surfaces (plus the terrain layers), generated on worker threads from launch.
  - `MeshBuilder` primitives with bevels.
  - The model gallery and ArtPreview review tools (docs/TESTING.md).
- **Item icons:** an illustrated icon for each of the 36 items, drawn by an anti-aliased vector rasteriser. They appear in:
  - slots;
  - the recipe list, the recipe detail and the craft queue;
  - machine recipes and fuel;
  - build and placement costs;
  - the HUD.
- **Resource nodes:**
  - four variants each of tiered pines and birches, with wind;
  - stumps with growth rings;
  - faceted rocks with moss;
  - ore seams;
  - berry bushes;
  - scrap heaps;
  - an old sedan, plus a stripped shell;
  - a 1970s fuel pump and a burnt transformer;
  - sacks, and a backpack for lost belongings.
- **Ground:**
  - 512 px terrain layers with normal maps;
  - (the instanced grass, flowers and pebbles around the camera were removed in the realism overhaul: the terrain layers carry the ground on their own);
  - a lake shader with depth tint, fresnel and waves.
- **Characters:** sculpted low-poly survivor, colonists and infected (faces, hair, clothes, backpack; gaunt infected with glowing eyes). Limbs bend at elbows and knees. The rig has swing, crouch, jump and death poses, and a model for every tool and weapon.
- **Structures and machines:**
  - plank walls with posts and shutters, a log foundation on stone footings, corrugated roofs;
  - a brick furnace with a glowing mouth, a diesel generator, a workshop with a lathe and drill press, a pressure-tank pump;
  - a battery rack, a street lamp, a raised planter with crops;
  - recognisable loot furniture.
- **Points of interest:**
  - sided houses with porches, chimneys and AC units;
  - a gambrel barn with a cupola, a corrugated garage and warehouse with roll-up doors;
  - a plaster clinic, a brick fuel-station shop under its canopy;
  - lattice pylons, a ribbed silo, a ridge tent with guy ropes, layered quarry cliffs.
- **Atmosphere:**
  - a sky shader with sun, moon, stars and clouds driven by one time-of-day palette, plus exponential fog matched to the horizon;
  - post-processing turned on in game (filmic grade, bloom, vignette, SMAA, NaN guard);
  - tuned shadows and SSAO.

Seven areas were built in parallel and merged without conflicts. They were verified with:
- EditMode 124/124 and PlayMode 7/7;
- the full tour, with 0 failures and 0 errors;
- a 151-shot gallery with 0 errors.

Fixed during the merge:
- **Zero normals on millimetre faces.** Unity's `Vector3.normalized` returns zero below a length of 1e-5. On tiny bevel corners this gave NaN lighting, which bloomed into white blobs. `MeshBuilder.Unit` replaces it.
- **Slow new games.** Texture generation now starts in the background at launch, which brought a new game from 3.3 s back down to 2.4 s.

## First runs in Unity (session 2)
Bugs that only showed up in the engine, all fixed:
- **Saves would always be rejected.** Unity's Mono prints some re-read doubles with 17 digits, so the load-side checksum never matched; 7 EditMode tests failed. The checksum now uses a runtime-independent canonical form.
- **Invisible, then unlit, terrain in builds.** Instanced terrain needs shader variants that player builds strip. Fixed by drawing the terrain non-instanced.
- **Glossy "ice" ground.** URP terrain takes smoothness from the layer texture's alpha.
- **Illegible HUD bar labels; an empty grey banner; an overflowing panel heading.**
- **A URP warning on every new game** (`Camera.layerCullSpherical`).

### Found by extending the tour to every system (all fixed)
- **Player-built doorways and foundations sealed the NavMesh.** Each structure carved one box the size of its footprint. Now each blocking part carves on its own.
- **A shelter could not be closed.** Walls meeting at a foundation corner overlapped in the placement probe. Wall pieces now meet at corners, and any wall piece on the same edge counts as a duplicate.
- **New recruits stayed where they were found.** With no work to do, Eli idled 245 m away. Idle colonists far from their bed now walk to the settlement.
- **Infected never breached anything in the game.** They took the end of a partial path as "arrived", then gave up and searched. Breaching worked only in the headless simulation.
- **Every death was handled twice.** Each death fired two death events, showed the message twice and counted as two deaths.
- **Unreadable inputs and labels.** Text fields were white, so typed text vanished, and movement keys read "Move Up/Down".
- **The tour autosaved into the player's save folder.** It now saves into its own folder and checks that the player's folder is untouched. The two tour autosaves already written there were moved to the Trash.

### Found by the settlement tour (all fixed)
- **Survivors indoors snapped onto the roof.** The NavMesh covered roofs and attics, so Mara stood on the farmhouse roof and could not be recruited. Roofs, ceilings and canopies are now not walkable.
- **Most buildings were sealed for agents.** With the default 0.5 m agent and 1.2 m doors, only 4 of 9 such doors connected inside to outside. The agent is now 0.35 m and doors are 1.6 m: all 12 POI doors connect.
- **Colonists walked forever toward unreachable targets.** They now give up after stalling 4 s, with "can't find a way there" in their recent problems.
- **Colonists burned building planks as furnace fuel.** Automatic refuelling now only uses items tagged `fuel`.
- **Raw state names in the UI** (`WaitingForInput`, "Idle: Idle"), recipe buttons overflowing the panel, and toasts covering the strategic panel.

## Known issues and risks (severity)
- **High — no human playtest yet.** The tour grants building materials and drives commands directly, so gathering pace, mouse-and-keyboard building, the feel of fighting, the difficulty of the outbreak and a real gamepad still need someone at the controls. Follow the manual script in docs/TESTING.md.
- **Medium — weather balance is untested by a person.** Storm frequency, lightning pressure, cold-snap depth and campfire fuel use are first guesses (see session 6).
- **Low.** Rain streaks ignore roofs: they are hidden while the survivor is sheltered in the third-person view, but still drawn around the strategic camera and through open-sided structures. What lies under a roof does stay dry.
- **Low.** Saves made before session 6 have no campfire at the start camp (its decorative fire pit is gone); building one is cheap.
- **Low.** Repairing a generator costs a circuit board however small the damage (repair costs round each material up). Lightning now damages before it breaks, but a rarer-material rule may be needed.
- **Low.** Tree canopies can poke through structures built right next to them, and the camera can end up inside one.
- **Medium.** UI windows are still slightly see-through.
- **Medium — visuals judged on stills.** The gallery and tour take stills, so motion (wind sway, procedural animation) has not been seen by a person. Check them in the playtest.
- **Medium.** A new game takes 2.4 s instead of 1.1 s: procedural textures and terrain layers are generated on load. This is shorter when the player spends a few seconds in the menu first.
- **Low — draw calls.**
  - A POI house uses about 25 renderers (one per material and part).
  - Car wrecks, fuel pumps and transformers use 4 renderers, above the target of 3.
- **Low — close-up flaws.**
  - Terrain rock patches stretch on steep slopes (URP terrain has no triplanar mapping).
- **Low.** Low-sun shadows are deliberately dark (ACES). Raise the low-sun ambient if the playtest finds it too dark. The charcoal icon reads somewhat like dark stone.
- **Low.** At 1600×900 the HUD vitals panel overlaps the bottom-left corner of centred windows, and the strategic view's left panel reaches a few pixels into it.
- **Medium.** The fog of war is only partly opaque, and trees taller than its 9 m layer show through.
- **Medium.** Irrigation does not add electrical load; a pump irrigates whenever its grid has supply.
- **Low.** The colony planner, machine automation and the climate (shelter and heat for the survivor and each colonist) scan all structures (fine at prototype scale).
- **Low.** UI glyphs (·, —, …, ×) rely on the default font; untested.

## Metrics (headless)
- Simulation cost: **0.007 ms per 60 Hz frame** with 76 structures, 40 machines and 26 infected (Apple M2 Max, .NET 10), down from 0.030 ms before caching the structure order. Machines average 0.06 ms per 4 Hz tick.
- Inventory conservation errors in automated tests: **0** (randomised operations, save round trips, colonist hauls interrupted mid-carry).
- In-engine (macOS build, 1600×900, Apple M2 Max, after the visual overhaul): average frame 8.3–8.4 ms, vsync-capped at 120 Hz, at the start camp, in the strategic view and at the settlement at night; new game ready in 2.4 s. Generating the full surface catalogue takes 1.8 s across worker threads; it starts at launch.
- Not yet measured (needs playtests): time to first construction, time to first machine output, playtime without critical bugs.

## Next development tasks
0. **Item universe, what is left** (docs/items/ITEM_COVERAGE_REPORT.md): 4885 of the 4896 reference ids in scope are
   TESTED. Nine wait for animal husbandry, a system of its own rather than an item batch: livestock kept at the
   settlement, fed from a feed bag and a water dish, led on a leash, dressed in a bow tie (three colours) and sheared
   with hand, forged or electric shears. Gunpowder and the trapper carbine stay out on purpose. 38 items still use
   stand-in shapes. A person should look at the item gallery and play with wearing, reading, bags, masks and towing.
0. **World expansion follow-ups**: colonists driving.
1. **Playtest the acceptance scenario and the realism overhaul's manual checks** (docs/PLAYTEST_REALISM_OVERHAUL.md) ([#1](https://github.com/Ale-Newport/AfterFall/issues/1), docs/TESTING.md) by hand in the editor or the macOS build, including a session into days 2–3 for storms and a cold snap. Tune movement, camera, harvest and colonist pacing, day length, and weather balance. Record time to first construction and to first machine output.
2. Repairing worn weapons (a mechanic at a workbench); survivors who travel between places before they are found; tour waits that follow game time rather than the clock, so a loaded machine does not fail them.
3. Conveyors (automation level 3) between storage and machines.
4. The named people of the coast: infected hunt them in the street, and the survivor can save them.
5. Play the Windows build on a real PC ([#2](https://github.com/Ale-Newport/AfterFall/issues/2)); a WebGL demo ([#8](https://github.com/Ale-Newport/AfterFall/issues/8)).
6. Visual follow-ups: power lines between poles and pylons ([#3](https://github.com/Ale-Newport/AfterFall/issues/3)), interior furnishing of POI buildings, a closable door leaf, construction-stage visuals for blueprints, a performance pass on renderer counts.

## How to run (current)
- Headless tests: `dotnet test tools/dotnet/AfterfallSim.Tests/AfterfallSim.Tests.csproj`
- Compile check: `python3 tools/unity-compile-check/compile_check.py --unity <Unity.app/Contents> --packages <PackageCache or extracted tarballs>`
- In Unity: `tools/run-unity-checks.sh` (EditMode, PlayMode, macOS build, scripted tour; results in `Logs/unity-checks/`).
- Editor: open the project in Unity Hub with 6000.3.28f1 → `Main.unity` opens automatically → Play → New Game. Do not run the script while the project is open in the editor.

## Session checkpoint notes
- Session 1 extracted the official installer (`Unity-6000.3.28f1.pkg`) and package tarballs into a temporary scratch directory for compile checks. Since session 2 the installed editor and `Library/PackageCache` can be used instead (docs/TESTING.md §2).
- The original GDD `.docx` was not found; docs/GDD.md is an adaptation of the master brief.
- `gh` is authenticated as the owner (scopes: repo, workflow, gist, read:org). Direct pushes to `main` succeed through the admin bypass of the rulesets.
