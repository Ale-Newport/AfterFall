# Playtest: gameplay realism and interaction overhaul (2026-12-06)

What was run, on the macOS build (Unity 6000.3.28f1, Apple M2 Max, 1600×900), and what still needs a person at the keyboard.

## Automated results
| Check | Result |
|---|---|
| Headless suite (`dotnet test`) | 254/254 passed |
| Unity EditMode (`tools/run-unity-checks.sh editmode`) | 254/254 passed |
| Unity PlayMode | 7/7 passed (the harvest smoke test now waits for the pick-up's contact moment) |
| macOS build | no compile errors |
| Full scripted tour | 0 failed checks, 0 errors logged; frame times 8.3–8.4 ms average at every measured scene |
| Expansion tour (after the controls layout fix) | 0 failed checks, 0 errors logged |
| Basin tour (`-afterfall-tour-basin`) | 0 errors logged; the city, a tower, a house, flats, a station and a supermarket load and are entered. The basin's parked cars are covered by the headless tests but not looked at in a capture |

## What the tour exercised (screenshots in `Logs/unity-checks/tour/`)
1. New game, start camp with no grass or ground cover left (`02_start_camp`): the terrain layers carry the ground; frame time unchanged at 8.3 ms.
2. Harvesting a branch pile: wood arrives at the pick-up's contact moment (0 → 2).
3. Settlement, machines, power, colonists, farming, shelter, breach, weather, death and respawn, save and reload: unchanged and passing.
4. Apartments: doors, keys, stairs, a door broken by the infected.
5. The blue sedan: locked without its key, the key found, driven 110 m, lights, parked, locked (`60`–`63`).
6. The cream sedan at the gas station (`66`–`71`):
   - opening the driver's door plays OpenDoor;
   - the glovebox opens through the open door, its key goes into the backpack, closing the window ends the search;
   - the trunk lid lifts and the empty jerrycan comes out; the hood opens;
   - the pump fills the jerrycan over time (8.4 L in 7 s at 1.2 L/s), and the station's tank loses exactly what the can gained (531.4 → 523.0 L);
   - closing the pump window stops the pump;
   - 3.6 L poured at the filler (0.4 → 4.0 L);
   - everything shut again.
7. The burnt-out wreck (`72`): its prompt says it is not a working vehicle; a tap of E takes nothing, holding E for 1.5 s salvages scrap.
8. A reload: the sedan is where it was parked, with its fuel, locked, the key in the backpack.
9. The pickup hotwired and driven into an infected; the quad bike ridden.
10. Creative: F6 → Controls lists 37 functions from the live bindings, 6 marked as needing Creative or developer tools (`30b`); F1 shows the same reference (`30c`); then the item browser, spawning, free flight, landing, teleport, creative building, vehicle spawning and save labels.
11. Greater Millbrook: the streaming, the bridge, driving across it, three distant places.

Found and fixed by looking at the screenshots: the Controls tab did not wrap its descriptions, so it scrolled sideways; F1's reference collapsed to a sliver beside the getting-started text. Both now wrap inside the window (re-checked in the expansion tour).

## Not covered by automation
The tour drives commands, not the mouse and keyboard, and takes stills, so these need a person:

| What | How to check by hand |
|---|---|
| Motion quality | Walk, run, crouch and Alt-walk on flat ground, up the hill north of the camp and up the apartment stairs. Feet should not slide, sink or float. Hold the right mouse button and move sideways and back: side steps without crossed legs, a backpedal. |
| Action timing feel | Punch, swing the stone axe at a tree, mine at the quarry, throw a stone (equip it, left click at the ground 10 m away). Each effect should land as the arm comes down, not on the click. Click quickly during a swing: no second swing should start. |
| Door and vehicle feel | At the gas station: aim at each door, the trunk, the hood and the filler and read the prompt; open the driver's door, get in, drive off with the door open, get out. The door should look right while driving. |
| Pump | Park with the filler within 5.5 m of a pump, E at the pump, Fill; walk away while it runs: the window should close and the pump stop. |
| Rebinding | Settings → Key bindings: rebind Interact to G, then open F1 and F6 → Controls; both should show G. Reset. |
| Free flight controls | F6 → Enable developer tools, F7, WASD, Space, Ctrl, Shift, the wheel; F7 lands. |
| Quick save/load and map | F5, walk 20 m, F9; M, click a waypoint, right click a marker. |
| Ladder | At the farm silo: E at the ladder's foot, hold W to the top and onto the landing, walk round it, E by the chain, hold S to the bottom. Hands and feet should stay on the rungs and nothing should snap at either end. |
| Interiors camera | Walk through a basin city house and up its stairs: the camera should stay in the room and never show the survivor through a wall. |
| Grass removal | Look across meadows at noon and dusk: no popping grass and nothing left drawing near the camera (F3 → performance: the frame time should not jump when turning on the spot). |

## Known gaps
- Hand IK onto door handles and the steering wheel was added after this report (2026-12-06, docs/ANIMATION.md → Hand IK); the tour measures it.
- Wrist rotation, finger curl and the reshaped walk and run arm swing were added after that (docs/ANIMATION.md → Wrists and fingers); they were looked at in the gait strips, not by a person moving the survivor.
- Hand IK for picking up branch piles and dropped bundles was added after that (docs/ANIMATION.md → Hand IK); the tour measures it at the start camp.
- Taking from shelves and tables and the calmer standing idle came after that; the tour measures the shop's counter and shelf, the gallery the idle's sway.
- Stair handrails and climbable silo ladders came after that; the tour measures the hands on the rail and on the rungs.
- Actions are keyed poses, not captured clips.
- Interiors have no basements, balconies or irregular rooms; furniture size is not checked, only its position (docs/INTERIORS.md).
- The fuel pump window is wider than its content needs.
