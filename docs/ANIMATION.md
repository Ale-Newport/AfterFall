# Character animation

The survivor, colonists and the infected share one rig, `HumanoidRig` (Presentation/Player), which drives either the skinned MakeHuman models (docs/CHARACTER_PIPELINE.md) or the sculpted fallback bodies. Each frame it builds a `Pose` (pelvis, chest, head, arms, forearms, ankle targets and foot pitch), blends layers into it, and places the legs with two-bone IK so feet go exactly where the pose puts them.

## Layers, in order
1. **Base**: seated (driving), the infected's shamble with the captured limp, or locomotion.
2. **Locomotion** (`HumanoidRig.cs`, `HumanoidRig.Locomotion.cs`): captured walk and run cycles (`GaitClips`) played by distance travelled, so a planted foot never slides; a captured creeping walk when crouched; captured weight shifts standing still (calmed to about a third of the capture about its average, `IdleCalm`: as captured the chest swayed ±6.5 cm side to side and tilted up to 8°, which read as restless; as played ±2.3 cm and 3°, measured over one loop by `tools/gallery.sh characters`) and stepping round on the spot when turning; procedural jumping and landing. When the body faces one way and moves another (aiming with the right mouse button held, working, placing), the strides are rotated into the direction of travel: side steps that never cross the legs, and backpedalling with the toe-off reversed; the hips lead a little and the chest keeps facing forward. Walking pace (Left Alt) slows the cycle to the walk clip. The captured arms are reshaped (`ShapeArms`): the walk's subject barely swung (±5°) and the run's swung only behind the body, so each swing is widened about its own centre (×2.3 walking, ×1.8 running), the walking elbows hang straighter (70 % of the captured bend), and running the elbow folds to about 90°, closing as the arm drives forward and opening as it swings back past the hip.
3. **Actions** (`HumanoidRig.Actions.cs`): a `BodyAction` blended over the base (see below).
4. **Tool swing** of colonists and the infected's claw (the older one-shot swing).
5. **Ground** (`PlantFeet`, the survivor): a short probe under each foot finds the ground (terrain, floors, stairs, props); each foot is raised or lowered to it (±0.32 m) and tilted to its slope (±28°), and the hips drop by the lower foot's depth so both legs reach. Smoothed so steps and kerbs do not pop.
6. Hit flinch, then death (knees buckle, the body topples about the feet).
7. **Hand IK** (`HumanoidRig.HandIK.cs`): after the pose is applied, an arm can be solved so the palm lands exactly on a world point, the wrist turns the palm to face it, and the fingers curl (see below).

## Hand IK
`SolveArm` is a two-bone solver in world space: the shoulder stays where the pose put it, the elbow bends in the plane of the target and a pole (down, out and a little back, as elbows hang), and the grip point of the hand lands on the target. When the target is beyond the arm, `LeanToward` first bends the chest toward it (up to 25°). The skinned MakeHuman models follow the joints' rotations but have their own arm lengths and shoulders, so after solving, the model's palm (`SkinnedBody.Grip` / `GripL`) is measured and the solve repeated twice with the miss added to the target. The result is blended over the pose by a weight.

- **The steering wheel.** Seated at the wheel, both hands hold the rim at twenty to three (`VehicleView.SteeringGrips`): the grips orbit the wheel's centre with the steering (clockwise raises the left hand), and on the quad bike they swing about the column with the handlebar. They ease on as the survivor sits and off when getting out; the right hand leaves the wheel for the glovebox and comes back.
- **Door handles.** Opening or closing a vehicle door or a building door, the survivor first steps up to the handle when it is out of reach (`PlayerCharacter.PlanApproach`: 0.5 m from it, the right hand leading), then the right hand reaches the handle by the contact moment, holds it, and rides it as the door swings (the target follows the handle: `VehicleView.DoorHandle`, `StructureView.DoorHandle`). The door itself stays latched until the hand is on it (`LatchDoor`), then swings; while it does, the survivor steps back if the handle comes within 0.42 m. Reaching for a lid, the hood or the glovebox (`Reach`) puts the hand on that point the same way, without the steps.
- **Picking up.** Taking a branch pile or opening a dropped bundle, the hand goes to the thing itself (`EntityView.PickPoint`: its edge nearest the survivor, 12 cm in, at about half its height and no more than 35 cm up). The survivor steps up to it when it is out of reach (to 0.3 m, closer than to a handle), squats as low as it lies (deeper for something flat on the ground, less for the top of a pile), and the right hand reaches it palm down, fingers away from the body, by the contact moment, when the items are taken (the back may bend up to 45° for it, against 25° for a handle); then the hand lets go and the survivor straightens up with it.
- **Shelves and tables.** Opening furniture that holds things (counters, desks, tables, crates, sinks, shelves, bookcases, lockers, wardrobes, fridges), the survivor steps up to it (0.45 m) and the right hand reaches its take point palm down (`StructureView.TakePoint`, worked out on the piece's footprint: on the top, 14 cm in from the edge nearest the survivor, for pieces up to 1.3 m tall; else in through the open front at 1 m up, 14 cm inside); then the hands search there while the window is open. Each thing taken out of the window (a stack clicked, or Take all) is reached for again (`PlayerCharacter.TakeFrom`); taking from a dropped bundle picks it up off the ground again.

## Wrists and fingers
Each arm has a wrist joint between the forearm and the hand (`WristL`, `WristR`), which the skinned models' hand bones follow. A hold (`HandHold`) is a point, the direction the palm should face and the direction the fingers should point: on the wheel the palm faces forward and in toward the wheel's centre and the fingers wrap round the rim; on a car door's pull handle the palm faces the door and the fingers hook down behind the bar; on a building door's knob the palm faces the leaf. `OrientHand` turns the hand toward the hold's orientation by the IK weight, at most 110° from where the arm leaves it, and `TurnHand` splits the turn: 65 % of the twist about the forearm's axis goes to the forearm (as the radius rolls over the ulna), the rest and the bend to the wrist. Without a hold the hands hang with the palms toward the thighs and the fingers along the forearm; a hand holding a tool keeps its grip.

The skinned models' fingers curl toward the palm (`SkinnedBody.Curl`: the knuckles bend 60°, 80° and 55° at full curl, the thumb less): about 0.4 relaxed, a loose fist (0.66) at a run, 0.82 round a handle or the wheel and 0.85 round a tool. Where the palm faces and the fingers point is read from each model's own middle finger and thumb, so it holds whatever the rest pose.

The scripted tour measures the visible palm against its target: both hands within 1 cm of the rim when seated, the hand within 5 cm of the car's door handle at the contact moment (0–5 cm across runs before the wrists; 2–6 cm since, the palm turned to the door) and on it as the door swings, and on the apartment entrance's handle (`61`, `66a`, `50b`); and the palm's direction against the hold's: within 35° on the rim (0° measured), 40° on the entrance's handle (37°), and on the car door's within 50° at the contact moment and 40° as it swings (a hand still in a held item's grip may need more turn than the wrist and forearm give at once: 41–44° at contact and 0–14° as it swings, across runs). Picking up the branch pile at the start camp, the hand is within 8 cm of the pile's pick point and the palm within 40° of straight down at the contact moment (1 cm and 25° measured; `02e`). Opening the corner shop's counter and shelf, the same bounds: 1 cm on the counter's top and 4 cm on the shelf, the palm 0° from down (`52a`, `52b`).

## Actions and their contact moment
`BodyAction` has a pose over time, a length and a **contact** fraction (`BodyActions.Duration`, `BodyActions.Contact`): the moment its effect happens. `PlayerCharacter.Act(action, target)` plays it aimed at a world point (the hand reaches for it, the body turns to face it) and returns the seconds until contact; gameplay waits for that moment, so what is seen and what happens agree.

| Action | Used for | Length · contact | What happens at contact |
|---|---|---|---|
| Punch | Bare hands, knife | 0.45 s · 38 % | Melee hit resolved (whoever is in reach then) |
| Bat | Weapons | 0.62 s · 45 % | Melee hit |
| Chop | Axe: trees, the infected | 0.75 s · 48 % | Hit or harvest |
| Mine | Pickaxe: rock, ore | 0.8 s · 50 % | Harvest |
| Hammer | Hammer; building (hold E), repairing structures and broken doors | 0.5 s · 42 % | Build step / repair |
| Saw | Salvaging a burnt-out wreck | 0.9 s (held) | Salvage |
| PickUp | Branch piles, stones, opening a dropped bundle | 0.95 s · 50 % (after any steps up to it) | Items taken |
| Harvest | Plants, crops, drinking from the lake | 1.1 s | Harvest |
| Throw | A held stone (left click) | 0.8 s · 46 % | Release: the stone flies to the aim point, lands as a pickup and is heard there |
| Eat / Drink | Using food or drink from the backpack | 1.5 / 1.6 s | (the item is used on the click; the gesture follows) |
| Reach | Pump handle, switches, a vehicle's lid or hood; a shelf or table top when opening furniture or taking from it (after any steps up to it) | 0.7 s · 45 % | The hand on it (IK) |
| OpenDoor | Building doors, vehicle doors | 0.85 s · 40 % (after any steps to the handle) | The hand on the handle (IK); the latch gives and the door swings with the hand on it |
| Search | Containers, trunks, gloveboxes (held while the window is open) | 1.3 s cycle | — |
| Pump / Pour | Gas station pump, pouring a jerrycan (held while fuel flows) | cycles | — |
| Repair | Repairing a vehicle (held while its window is open) | 1.2 s cycle | — |
| EnterVehicle / ExitVehicle | Ducking in through the door, straightening up out of it | 0.7 s · 60 % / 0.6 s | Seated at contact |

Held actions end when their reason does (the window closes, the fuel stops) or when the survivor walks off; whole-body actions are cancelled by moving faster than 0.9 m/s; seated, only hand actions play (the glovebox), and the hands on the wheel follow the steering.

A click during a wind-up does not start another strike (`GameController._strikePending`); the cooldown and stamina are the domain's (`GameSession.MeleeAttack`, `Harvest`, `ThrowItem`).

## Not done yet
Captured action clips (the actions are keyed poses), turning the upper body to aim while running, colonists' feet on slopes (only the survivor probes the ground), and per-action sounds beyond the swing, hit, door and pump.
