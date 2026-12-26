# Architecture

AFTERFALL is **simulation-first**: the game is a deterministic C# simulation that runs without Unity, and the Unity layer renders it, feeds it input and physical facts. A furnace keeps smelting whether or not its GameObject exists; a save file contains the world, not the scene.

## Layers and dependency direction

```
            ┌────────────────────────────────────────────────────────┐
 Unity      │ Afterfall.Presentation  (MonoBehaviours, UI Toolkit)   │
            │   GameBootstrap → GameController → views, player,      │
            │   cameras, BuildController, TacticalController, UI     │
            └───────────────┬────────────────────────────────────────┘
                            │ commands (OpResult)        ▲ typed events, state reads
            ┌───────────────▼────────────────────────────┴───────────┐
 pure C#    │ Afterfall.Services  GameSession (application layer),   │
 (no Unity) │   PlayerSystem, NewGameFactory, SaveService            │
            ├────────────────────────────────────────────────────────┤
            │ Afterfall.Domain  items · crafting · technology ·      │
            │   construction · industry · power · survival · AI ·    │
            │   threats · weather · world (state + generator) ·      │
            │   content                                              │
            ├───────────────────────────┬────────────────────────────┤
            │ Afterfall.Persistence     │ Afterfall.Core             │
            │  DTOs, mapper, serializer,│  EntityId, Vec3, RNG,      │
            │  file store, JSON content │  clock, scheduler, events  │
            └───────────────────────────┴────────────────────────────┘
 Editor:  Afterfall.Editor → Presentation (tooling only)
 Tests:   Afterfall.Tests.EditMode → Core/Domain/Persistence/Services
          Afterfall.Tests.PlayMode → Presentation (+ Input System test fixture)
```

- Core → nothing. Domain → Core. Persistence → Domain, Core. Services → Domain, Persistence, Core. Presentation → everything above, plus Unity packages.
- Core, Domain, Persistence and Services set `noEngineReferences: true`. The same sources also compile in `tools/dotnet/AfterfallSim` (netstandard2.1, C# 9), which enforces the boundary.

## Simulation flow

`GameController.Update` (Unity frame):
1. Global input (pause, inventory, build, strategic toggle, saves).
2. `GameSession.Update(dt)`: the clock advances, then `TickScheduler.Advance(dt)` runs each system at its own fixed rate with time accumulation (at most 8 catch-up steps per frame; dropped time is recorded):

| System | Rate | Responsibility |
|---|---|---|
| PlayerSystem | 10 Hz | needs, stamina, body warmth (felt temperature from weather, shelter and fires), crafting queue, fog of war, POI discovery, item-acquisition knowledge, death |
| PowerSystem | 4 Hz | rebuilds networks only when `PowerTopologyVersion` changes; balances supply and demand with priority shedding, batteries and fuel |
| MachineSystem | 4 Hz | machine state machines: inputs, fuel, power, outputs, automation pull/push |
| ColonySystem | 4 Hz | job planning (every 2 s), assignment, physical execution, needs, fleeing |
| FarmingSystem | 1 Hz | crop growth, soil water, pump irrigation |
| ZombieSystem | 10 Hz | perception (player and colonists) → `ZombieBrain` → adapter (NavMesh in game, straight-line headless); breaching of blocking barriers; distant infected think less often (docs/INFECTED.md) |
| ThreatDirector | 0.5 Hz | heat from noise and industry, what counts as a fair spawn, announced raids, dusk warning |
| InfectedPopulation | 2 Hz | infected as numbers per 64 m square; bodies step out near the survivor out of sight and fold back; hordes, raids and crowds drawn by noise (docs/INFECTED.md) |
| ResourceRespawnSystem | 0.2 Hz | regrows renewable nodes out of view |
| WeatherSystem | 1 Hz | fronts (clear, overcast, rain, thunderstorm) rolled ahead from `WeatherRng`, storm and cold-snap warnings, lightning strikes on exposed conductors (lightning rods take them), rain watering planter beds in the open |
| HeaterSystem | 2 Hz | campfires burn fuel while switched on (faster in the rain when exposed) |

3. Presentation: `PlayerCharacter` reports its physical transform, `WorldSync` reconciles views when `WorldState.Version` changes, and views animate machine and light state. Zombie views write NavMesh positions back.
4. The UI reads state and turns events (`Notification`, `PlayerDamaged`, `SaveCompleted`, …) into toasts and feedback.

Power runs before machines in each tick, so machines see this tick's allocation.

**Weather and climate.** `WeatherState` (saved) holds the current and previous front, the next one (rolled in advance so it can be foretold), the scheduled cold snap and the warnings already given. `WeatherReadout.Of(world)` derives cloud, rain, storm, cold-snap intensity and the outdoor temperature from it and the clock; nothing derived is stored. `Climate.At` adds shelter (a finished roof overhead or the inside of a valley building: +10 °C, no rain or wind) and the strongest heat source (a lit campfire, or a furnace while it burns). Rain and storms shorten the infected's sight and hearing.

**Broken components.** A machine, generator, battery, lamp or pole at or below 30 % health is broken (`BuildingDefinition.IsBroken`): it leaves its grid (the topology is rebuilt when a component breaks or is repaired) and reports "Broken — repair it with a hammer". A lightning strike takes half a structure's health, so the second one breaks it; lightning never destroys a structure. A machine requests power for the next tick, which can cause a single-tick "Starting…" state.

## Entity model

`WorldState` is the aggregate root:
- `Player` (`PlayerState`): position, vitals, backpack `Inventory` (hotbar = first 8 slots), crafting queue, spawn point.
- `Structures` (`Structure`): a definition id, transform, `Blueprint` or `Complete` state, delivered materials, work, health. Optional components: `Storage`, `MachineState`, `GeneratorState`, `BatteryState`, `PowerState`. World loot containers are structures with `PlayerBuilt = false`.
- `PowerLinks`: cables between structure ids.
- `ResourceNodes`, `Drops` (ground containers, including the player's belongings after death), `Zombies`.
- `Population` (`PopulationState`): squares of land whose infected differ from what the seed gives them, and the groups on the move (docs/INFECTED.md).
- `Corpses` and `Graves` (`CorpseState`, `GraveState`), `GasClouds` and `KindsMet`: the dead, their graves, the gas of burst bodies and which uncommon infected have been met (docs/INFECTED.md). Corpse contents are ordinary inventories, rolled at the first search.
- `Colonists` (`ColonistState`: needs, carry inventory, skills, work priorities, current job, home bed, recent failures) and `Jobs` (`Job`: type, priority, owner, state, haul data including live reservation tokens, and for gathering the target node and work progress).
- `WorkZones` (`WorkZone`: centre, radius, allowed gather kinds): gathering areas marked in the strategic view.
- Structures may also carry a `CropState` (planter beds) or a `HeaterState` (campfires: fuel inventory, burn time left).
- `Tech` (unlocked techs and trigger counters), `Exploration` (revealed cells, discovered POIs), `Threat`, `Weather`, `Metrics`.
- Every random stream (`SessionRng`, `ZombieRng`, `ThreatRng`, `FarmRng`, `WeatherRng`, `Population.Rng`), each system's tick phase, the colony planner's next pass and each colonist's next assignment time are saved, so a loaded game continues exactly like the unsaved one.
- `Layout` (`WorldLayout`): terrain heights, roads, POIs, props, spawn points. It is **regenerated from the seed** and not saved.

Every inventory has its own `EntityId` and is registered in `WorldState` with its owner, so commands address inventories by id and range checks use the owner's position.

### Economic invariants
- Every mutating inventory operation is atomic. `TryAddAll` reserves capacity for every item before committing any of them.
- Reservations: items reserved for removal (outgoing) and capacity reserved for arrival (incoming). Tokens are single-use. `ReservedTransfers` provides begin/commit/abort tickets for long-running actors (future NPC haulers).
- Refunds that do not fit go into a ground drop, never into the void. Destroyed or demolished structures spill their contents.
- A randomised 3,000-operation conservation test and save round-trip tests guard these rules.

## Static content

`Assets/_Afterfall/Resources/Content/*.json` holds items, recipes, buildings, technologies, resource nodes, loot tables and archetypes. It is loaded by `ContentJson` with strict member checking and validated by `ContentValidator` (in tests, in the editor on load, and before builds). See ADR-0002 and docs/CONTENT_PIPELINE.md.

## Persistence

`SaveSerializer` writes an envelope `{format, schema, checksum, payload}`. The payload holds `SaveHeader` plus `WorldDto` from `WorldStateMapper`. Loading verifies the checksum, applies `SaveMigrations` for older schemas, maps the DTOs back while preserving all ids, and runs `SaveValidator`. `SaveFileStore` writes to a temp file, then `File.Replace`s the old save, keeping a `.bak`. `SaveService.Load` falls back to the backup if the main file is damaged. Saves go in `Application.persistentDataPath/Saves`.

- **Runs.** `WorldState.RunId` names the game a save belongs to; `GameBootstrap` gives one to every new game and to a loaded save that has none (`SaveService.BeginRun`), never `NewGameFactory`, because the id is random. The files of a run are `run_<id>`, `-auto1` to `-auto3` (written in turn), `-quick` and `-copy<n>` (`RunSlots`); ask for `SaveService.AutoSlot` or `QuickSlot` and the service picks the run's own. A file without an id is an older save: it loads as it always did, and saving then writes to the new run, not over it.
- **One life.** When a permadeath survivor dies, `SaveService.EndRun` writes an `Epitaph` (`run_<id>.epitaph`) and then deletes the saves. A run with an epitaph is refused on load, so an interrupted deletion or a restored file does not bring it back.
- **Saving while the game goes on.** `SaveInBackground` copies the world into DTOs in one frame (`DetachedSave.Capture`; about 2 ms for a coast save of 1.7 MB) and turns them into text, hash and file on a worker thread (about 180 ms). `Poll` announces the result on the main thread; `Finish` waits for it, and every other use of the store calls it first. A DTO that would share a live object with the simulation has to be copied there: `BackgroundSaveTests` walks the object graph and names what is shared.
- **Nothing forgotten.** `SaveCoverageTests` fills every property of the saved state types by reflection, saves, loads and compares. A new property that is not mapped fails the test until it is mapped or listed there as not saved, with the reason.
- A save of a newer schema is reported as such; its backup is not loaded in its place.

## Presentation layer notes

- **Scene:** `Main.unity` contains only `GameBootstrap` and a post-processing Volume. The world, player, cameras and UI are built in code from the deterministic layout (ADR-0003).
- **Art:** everything is generated in code except the human characters (MakeHuman CC0 models, docs/CHARACTER_PIPELINE.md).
  - **Meshes:** `MeshBuilder` and `MeshFactory` build low-poly meshes (bevelled boxes, tapered cylinders, displaced spheres, lathes). Every mesh carries vertex colours: rgb tints the material and alpha is baked ambient occlusion. Feature areas add shapes in partial files (`MeshFactory.<Area>.cs`) and cache them by a key holding every parameter.
  - **Surfaces:** the `Afterfall/Surface` shader (`Assets/_Afterfall/Shaders`) is URP physically based lighting with **triplanar** detail maps, so code-built meshes need no UVs and keep a constant texel density. It also does optional wind sway and object-space mapping for moving parts. `Art/TextureSynth` recipes (wood, planks, bark, foliage, stone, metal, brick, shingles, fabric…) produce tileable albedo, normal and cavity maps in plain C#. `ProceduralTextures` starts generating every declared surface on worker threads at launch (about 1.8 s of work on an M2 Max, mostly hidden behind the main menu) and uploads each texture once. `MaterialLibrary.Surface(surface, tint, …)` returns cached materials.
  - **Contact shadows:** `ContactShade` (Presentation/Rendering, `AfterfallContact.shader`) is the ambient occlusion of the PC renderer: half resolution, normals from depth, blurred along surfaces, multiplied onto the picture after the opaque pass, 0.8 m wide and gone at 70 m. It replaces URP's own, which left wide dark smears in corners and halos around figures.
  - **Air:** `AirLight` (Presentation/Rendering, `AfterfallAirLight.shader`) is the last step of the picture on every quality above Low: it lays haze, ground mist and the sun's beams over the solid world before anything transparent is drawn. `AirModel` (Domain) says how thick the air is at an hour and in a weather, `GroundMist` publishes it every frame. The haze has the colour the sky has behind it (`AfterfallAirColor` in `AfterfallAir.hlsl`), so the streaming edge fades into the horizon. In a large world the air itself hides that edge: it is clear for a kilometre and a half on a dry day and closes with the fourth power of the distance before the skyline ends (`AirModel.Edge`), while the pipeline's own fog is thinned to `AirLook.Fog` of its strength; rain, storms and the smoke of a fallen town bring all of it back. Beams are followed through the shadow map in ten steps at half size. A transparent shader calls `AfterfallThroughAir` in place of `MixFog`. On Low, and for cameras other than the survivor's, only the pipeline's fog is left.
  - **Ground:** the terrain is drawn by one pass (`AfterfallTerrain.shader`) for all thirteen grounds. `GroundSurfaces` holds their colour and relief in two texture arrays, `GroundTile` the weights of a tile in three textures. At each point the three strongest grounds meet by their height, so stones stand out of the grass that ends between them; the broad patches are taken out of each ground (`TerrainMaps.LevelOut`), and noise and a second, larger copy give it new ones that do not repeat; a slope takes its grain from the plane nearest to its lie, and cliffs are mapped from the side as rock with beds. Unity's own terrain layers are not used: `terrainLayers` holds one empty layer. Far land takes its colours from the same tones (`GroundSurfaces.Tone`).
  - **Sea edge:** `AfterfallSurf.hlsl` keeps the time of the waves for the water, which breaks where it is shallow, and for the ground, which the wash wets and darkens.
  - **Mirrors:** `AirLight` keeps the picture of the frame before with its depth at half size. Puddles, polished panes seen from the side and water follow the reflected ray through it (`AfterfallSeen.hlsl`). What was not in the picture shows the wall the roof map knows, or the sky.
  - **3D resolution:** `SceneResolution` takes the share chosen in the settings of the render scale each quality is made for (Low 80 %, the others 100 %), and FSR 1 below full size. It works on one frame, so nothing that moves is smeared; a temporal method is left out because the infected and the leaves write no motion vectors.
  - **Fire and smoke** belong to one owner, `FireEffects` (Presentation/Fire, `GameController.Fires`), which holds the lights, sparks, puffs, pieces, burnt places and clouds; all of it is pooled and nothing outlives what made it.
    - **Flames:** `FlameView` stands a few upright cards on a fire, turned to the eye about the vertical (`AfterfallFlames.hlsl`). Each card draws its own tongues from the same rising noise, yellow within and red at the rims, which tear off and lean with `Wind`. A campfire, a grate, a pool of fuel, a pyre and a stove window differ only in their `FireShape` and size. `FireLights` gives two (Low) to eight (Ultra) fires a light that wanders and flickers with them: those that light the ground round the survivor the most, up to 120 m away, and from the strategic view those round the place it looks at, up to 220 m away. On High and above the nearest one also throws shadows, though not of what the fire itself lies in. The cold, pale grading of the night gives way beside a fire (`SkyRig.Firelight`), and `FireMaterials` gives flames and firelight beforehand what the exposure and the grading of the hour take from their colour (`SkyRig.Saturation`).
    - **Smoke bombs and blasts:** `SmokeField` (domain) works out how far the smoke has to go to every half metre of its surroundings, round corners and through openings, between which floor and ceiling, and over whatever is lower than the smoke stands. It does so as the smoke spreads, in steps that come out the same whoever asks first, and is saved with its device, so a loaded game hides the same people. The infected are hidden by it (`DeviceSystem.Obscures`: 1.5 m of full smoke between two people, thinner smoke by as much more, added up over all clouds), and `SmokeClouds` hands the same squares to the shader. `SmokePicture` marches through the clouds at half size and lays them over the picture before the other transparent things; a second target says how far away the smoke is, so that flames, puffs, sparks and beams drawn later fade behind it (`AfterfallPastClouds` in `AfterfallClouds.hlsl`). Sun, sky, lamps, fires and the light of the room fall on them. A door opened later does not let the smoke out.
      - **Sight in smoke:** the camera hangs behind and above the survivor, who must not vanish. What is between the two is only a veil; from the survivor outwards the smoke closes at its full thickness, along the ground and not along the camera's ray, so the player sees as far as the survivor would and loses an infected at the distance at which the infected loses them. How far it closes goes by how deep the survivor stands in the smoke. The strategic view and a camera in flight see the cloud from outside. What the smoke hides must not show in it as a shape either: beyond the solid world the march goes on for its colour, and of the sun's beams, which are measured up to the solid world at a pixel, it takes only the share that lies before it (`AfterfallThroughHaze`).
      - **Blasts** use the same squares, with the height from which their column shows above a wall. Their smoke hides nobody from the infected.
    - **Puffs and sparks** are the small things in the air (what a chimney blows out, dust along the ground, powder; burning drops and splinters). Each is one mesh of loose quads. Whoever lets one go writes where, when and how fast into it once, and the vertex shader moves it from there, so what flies costs the processor nothing.
  - **Rooms** are lit by their windows and lamps through maps worked out from the plan ([docs/INTERIORS.md](INTERIORS.md), "Light in rooms").
  - **Shader variants:** all runtime materials derive from material assets in `Resources/Materials`, so their shaders and variants ship in builds.
  - **Icons:** `Art/IconCanvas` is a small anti-aliased vector rasteriser (signed-distance shapes, gradients, outline, drop shadow). `Art/ItemIconArt` draws each item, and `UI/ItemIcons` caches the textures for the UI.
  - **Review:** the art code under `Presentation/Art` has no UnityEngine dependency, so `tools/dotnet/ArtPreview` can render it headlessly. The model gallery photographs every model in the built player (docs/TESTING.md).
- **Input:** `GameInput` builds `InputActionAsset` maps in code (Global, Player, Tactical, Window). Maps are enabled per mode; Player and Tactical never together, since a chord or a direction key takes the press from every other action of the asset.
  - **Two devices:** every action has a key and a gamepad button (LB held turns a button into a second one). `UsingPad` says which was used last. Code reads `Sprinting`, `LookStep`, `Drive` and `HotbarStep` instead of the raw actions, so it need not know the device.
  - **Prompts** are written with the default keys (`[E] Open`, `[Hold X] Demolish`, `press E`). `GameInput.Hint` turns them into the player's own keys or the pad's buttons; toasts and the interaction prompt pass through it already.
  - **Windows on a pad:** `UiManager.Pad` moves the focus by position (`FocusFinder`) over buttons, slots, fields and lists of whatever window is open, so a new window needs nothing of its own, except that a list with nothing but text in it says so (`UiKit.Reading`): it can then take the focus itself, which is how the right stick finds it. One whose view moves with the stick implements `IPadWindow`.
  - **Rebinding:** `ControlBindings` decides which actions listen at the same time, reports a key that is taken and exchanges the two. Choices are kept in PlayerPrefs by action name, not by binding id, so they survive a restart and new actions.
  - While a text field has the focus (`Ui.Typing`), or a key is being chosen, no hotkey acts.
- **Cameras:** `CinemachineBrain` blends between a `CinemachineThirdPersonFollow` camera and a transform-driven strategic camera.
- **Navigation:** a `NavMeshSurface` on the world root is baked asynchronously at runtime from physics colliders. Completed blocking structures carve with `NavMeshObstacle`. Zombies use direct movement until the bake finishes. Constraints learned in the engine:
  - The baked agent is 0.35 m in radius and 1.8 m tall (`ProjectSettings/NavMeshAreas.asset`), matching the characters.
  - Doorways are at least 1.6 m wide; at 1.2 m, only 4 of 9 POI doors connected.
  - Roofs, ceilings and canopies carry `Shapes.NotWalkable`, so nobody is placed or routed on top of them.
  - `IColonistMovement.CannotReach` lets the colony system fail a job ("can't find a way there") when an agent stalls at the end of a partial path. It answers for the current goal only: a new one is always tried before it is given up.
  - Completed structures carve one `NavMeshObstacle` per solid part that blocks a walking person. Parts below step height (0.6 m) and above head height (1.9 m) are skipped, so doorway openings stay passable and foundations stay walkable.
  - For infected, the end of a partial path more than 1 m from the goal is not "reached". They keep pursuing, stall against the barrier and start breaching it.
  - Idle colonists more than 18 m from their bed walk home, so new recruits come to the settlement.
- **Floating origin (the 64 km basin):** float precision would make positions shake tens of kilometres from Unity's origin, so everything placed in world coordinates (terrain tiles, water, props, the city, views of structures, nodes, vehicles and people) hangs under one anchor, `GameController.WorldRoot`, positioned at `-Conversions.Origin`, with world coordinates as local positions. When the survivor is more than 2 048 m from Unity's origin, `GameController.ShiftOrigin` moves the origin in 512 m steps: the anchor moves, the survivor and camera are moved back by the same amount (Cinemachine is told of the warp), NavMesh agents are re-placed, the shader global `_AfterfallOrigin` keeps world-space texture mapping still, and the NavMesh data is re-registered at the anchor. Conversions between simulation and Unity positions (`ToUnity`, `ToSim`, `ToWorld`, `FromWorld`) include the origin; code that streams by distance works in world coordinates. The NavMesh data is built relative to the anchor (`NavMeshData.position`), so its tiles stay valid across shifts. Smaller worlds keep the origin at zero.
- **City buildings (the basin):** every Kesselmouth block (`ChunkContent.Blocks`: towers, mansion blocks, terraces, semis, wharf sheds, churches) is a real building. `BuildingPlans.CityBlockPlan` makes its plan from the plan id alone (`cb|kind|x_z|size|variant`, cached for the 48 most recent): 3.6 m floors and bays; a stair core with a flight up from every floor but the top (and a lift panel in towers and blocks of five floors or more); each floor laid out for its use (lobby, offices, flats, hotel rooms, shop, café, warehouse, nave); windows in every bay of the outer walls except where an inner wall, a door or the lift meets them; furniture and fittings, with the keys to locked doors left in open rooms on the same floor. Terraces and semis are rows of houses between party walls on bay lines, each with its own front door, hall, stair and rooms furnished by where they are (front room, kitchen-diner, dining room or study; bedrooms, box room and bathroom upstairs), with pictures on inner walls only. Far away the chunk draws its blocks merged, with facade textures whose windows match the real ones (`CityMesher`). Within 45 m `CityBuildingViews` builds the real building: its shell (facades, caps and roof) and the floors near the survivor, each worked out on a worker and made into objects a few milliseconds a frame, (inside, the floor below to the floor above; outside within 22 m, the ground and first floors), and the merged stand-in leaves the chunk mesh in the same frame: `CityMesher.Drawn` knows which triangles are whose and blanks them on the graphics card. It comes back the same way when the building goes. The chunk is made again only when the windows it shows are no longer right (`StreetWindows.StillRight`) or the fall got further; its meshes are then raised one after another within the streaming budget and swapped in together. The arrays meshes are put together in are kept for the next (`MeshBuffers`, 96 MB unused at most). `CityInteriors` (Services) adds the plan to the layout and seeds a floor's doors and furniture into the world the first time it is built (`WorldState.SeededFloors`); floors more than 260 m away that nobody touched are dropped again. A floor's doors and furniture are drawn only while that floor is built and somebody can see them: from the street only the rooms behind the windows on that side, with whatever stands open behind them (`RoomSight`, `WorldSync.WatchFittings`); in rooms that no sun reaches they cast no shadow. Colliders and contents stay.
- **Large-world NavMesh:** a 512 m window around the survivor is rebaked asynchronously when it has moved 80 m, or when new ground or buildings arrive inside it (terrain tiles and city chunks report their rectangle with `MarkNavDirty`), at most every 1.5 s.
- **Characters:** skinned MakeHuman models driven by the procedural rig, with blend-shape faces, a `LODGroup` and motion-captured walk and run cycles (docs/CHARACTER_PIPELINE.md).
- **UI:** a single `UIDocument` with layers (HUD, overlay, windows, menus, toasts), built in C# and styled by `Resources/UI/Afterfall.uss`.
  - **Messages** go through `MessageFeed` (domain, no Unity): it joins repeats and the wounds of one fight, keeps at most four lines on the screen with the dangerous ones first, and keeps the full text for the journal's message log. `UiManager.Messages` only draws it, and lays messages and vitals out around an open window (`Arrange`).
  - **Windows** follow one short set of rules, written as a comment at the top of `Afterfall.uss`: a head, a middle that scrolls, a foot; `.window-center` for long lists, `.window--fit` with a width class for everything that is as large as what it holds; slots in panes of eight (`WindowBase.Pane`); smaller slots below a panel width of 1500 (`.tight`, set in `UiManager.Arrange`). A window with an `ItemNote` (`AddNote`) describes the item under the pointer or the focus there; everywhere else `UiManager.ShowItem` writes it beside the pointer. A long list is a `ListView`, which draws only the rows in sight and asks for icons as they come (`InventoryWindow.Crafting`, `MachineWindow.Recipes`).
  - **The check of the windows**: `PanelProbe` reads the resolved layout of a window and `PanelCheck` (services, no Unity) names what is squeezed below its line, outside its window or the screen, or lying over something else, and which readouts are half behind it; `FocusFinder.Unreached` names the controls no key comes to. The scene `windows_ui` runs both over every window and page at three screens and four interface scales. A new window belongs into that scene.
  - **Interaction prompts** are one string per object; `PromptText.Split` turns it into a title and one short line for each key.
  - **Loading page**: while it is up the game is paused, messages wait (`MessageFeed.Hold`), and a tip is shown. A game that is not run by a script opens only when the buildings and streets within 180 m stand (`GameController.WaitForStreets`, at most 8 s). A chunk's streets need its neighbours, which reach further than a load makes, and the pause stops the streaming, so the wait asks for them itself (`WorldLayout.RequestSurrounded`). `Respawning` is set meanwhile, as it is while the survivor wakes up elsewhere.
  - **Living main menu** (`GameBootstrap.Menu`, `GameController.Backdrop`): the menu shows at once on a dark page; meanwhile a throwaway session of the coast is made on a worker thread and built by the ordinary world code with `Backdrop` set, which leaves out controls, HUD, sounds, navigation, saves and every system but the clock, the streaming and the street traffic. It is never `GameBootstrap.Game`, no run begins with it, and it is torn down with the same steps as a game before the next world is made. What is no longer wanted while it is still being made (a game was chosen, the setting was switched off) is never waited for in sight: `StartBackdrop` runs to its end and then takes the view away again, and a game begins once the menu's world is dropped, behind its loading page. Tours, the gallery and PlayMode tests do without it unless they ask (`ScriptedMenu`).

## Performance

Headless measurement (`PerformanceTests`, Apple M2 Max, .NET 10): a busy settlement with 76 structures (40 machines plus generators) and 26 infected simulates at about **0.007 ms per 60 Hz frame** after caching the sorted structure list (it was 0.03 ms before); machine ticks average 0.06 ms at 4 Hz. In-engine rendering and physics costs have **not** been measured yet. Known optimisation target: the machine automation and colony planner neighbour searches are O(n²) over structures (use a spatial grid at larger scales).

## Reconstruction integrations

Presentation owns streamed splat weights, screen-relative foliage LOD and the Effekseer pool. PhysX remains authoritative for vehicles. Jolt and ozz run in separate benchmark processes. Source graphs, mesh bakes and native comparison drivers live under tools. [Streaming](world/STREAMING.md) · [Physics comparison](integrations/JOLT_PHYSICS.md) · [Animation comparison](integrations/OZZ_ANIMATION.md)

New basin worlds persist `GameSettings.BasinParcelRevision` independently of their geographic version. New-game creation selects the current revision. Restore and layout reconstruction use the saved value, which defaults to zero for older save files.
