<p align="center">
  <img src="docs/media/afterfall-demo.gif" alt="AFTERFALL gameplay: the start camp, placing a foundation, a settlement with a recruited colonist and crops, the strategic view, a pump outpost by the lake, infected attacking, power shedding at night and the base after dark" width="720">
</p>

<h1 align="center">AFTERFALL</h1>

<p align="center"><b>An open-source 3D survival game about the first days of an outbreak: live through the fall of a real coast, scavenge, fight, hole up, and build a powered settlement with the people you save. Unity 6 on a deterministic C# simulation.</b></p>

<p align="center">
  <a href="https://github.com/Ale-Newport/AfterFall/actions/workflows/ci.yml"><img alt="CI" src="https://github.com/Ale-Newport/AfterFall/actions/workflows/ci.yml/badge.svg?branch=main"></a>
  <a href="https://github.com/Ale-Newport/AfterFall/actions/workflows/codeql.yml"><img alt="CodeQL" src="https://github.com/Ale-Newport/AfterFall/actions/workflows/codeql.yml/badge.svg?branch=main"></a>
  <a href="https://github.com/Ale-Newport/AfterFall/releases/latest"><img alt="Latest release" src="https://img.shields.io/github/v/release/Ale-Newport/AfterFall?include_prereleases&sort=semver"></a>
  <a href="LICENSE"><img alt="License: MIT" src="https://img.shields.io/github/license/Ale-Newport/AfterFall"></a>
  <img alt="Unity 6000.3 LTS" src="https://img.shields.io/badge/Unity-6000.3%20LTS-222c37?logo=unity">
  <img alt="C# 9 / .NET Standard 2.1" src="https://img.shields.io/badge/C%23-9-512bd4?logo=dotnet">
  <img alt="Platform: macOS | Windows" src="https://img.shields.io/badge/platform-macOS%20%7C%20Windows-lightgrey">
  <a href="https://github.com/Ale-Newport/AfterFall/discussions"><img alt="Discussions" src="https://img.shields.io/github/discussions/Ale-Newport/AfterFall"></a>
</p>

<p align="center">
  <a href="https://github.com/Ale-Newport/AfterFall/releases/latest"><b>Download for Windows and macOS</b></a> ·
  <a href="#quick-start">Quick start</a> ·
  <a href="#architecture">Architecture</a> ·
  <a href="docs/PROGRESS.md">Progress</a> ·
  <a href="CONTRIBUTING.md">Contributing</a> ·
  <a href="https://github.com/Ale-Newport/AfterFall/discussions">Discussions</a>
</p>

You wake up in a house of your own on the last calm morning of Kessel Coast. People walk to work, trains keep their timetable and the radio talks about a hospital. Then district after district falls: people run, hide, are caught and get up again, the power goes, and what is left of the city belongs to a finite number of infected that hear every shot. You search houses, board up windows, learn trades, hotwire cars, and leave with the evacuation or stay and build a settlement that makes its own power, food and steel. Everything (inventories, wounds, machines, power grids, colonists, infected, saves) runs on one authoritative simulation that works with or without rendering, and 3,248 tests check it headlessly.

> **Status: playable prototype in active development, for macOS and Windows.** The latest release is `v0.1.1`; `main` is far ahead of it, so build from source to see what is described here. The current build passes all 3,248 headless tests and all 461 PlayMode tests in Unity 6000.3.28f1. See the [verification log](docs/PROGRESS.md) and [macOS frame times](docs/performance/BENCHMARKS.md). The scripted tours exercise game commands. The movement replays also drive the player input bindings. A human playtest with mouse, keyboard and gamepad is still pending. Playtest reports are the most useful contribution right now.

| | |
|---|---|
| ![A small settlement by Dawson Farm: workbench, furnace, generator, crates and planter beds](docs/media/base_built.jpg) | ![Mara, a recruited colonist, tends the crops while the survivor looks on](docs/media/colonist_at_work.jpg) |
| ![Strategic view of the settlement with its machine panel and production orders](docs/media/settlement_strategic.jpg) | ![An electric pump outpost by the lake irrigating a planter bed](docs/media/pump_outpost.jpg) |
| ![A Wanderer and a Runner infected approaching the survivor](docs/media/infected.jpg) | ![The power grid at night: a battery bank runs three workshops while the lamp is shed first](docs/media/power_shedding.jpg) |
| ![Backpack and crafting window](docs/media/inventory_crafting.jpg) | ![The settlement at night](docs/media/night_at_base.jpg) |

_Every image is an unedited frame from the scripted tour of the macOS build (`tools/run-unity-checks.sh tour`). The GIF above is assembled from those frames._

## Quick start

**Play on Windows** (10 or 11, 64-bit): download `AFTERFALL-<version>-windows-x64.zip` from the [latest release](https://github.com/Ale-Newport/AfterFall/releases/latest), extract the whole folder and run `AFTERFALL.exe`. The build is not code-signed, so SmartScreen may warn the first time: choose **More info → Run anyway**.

**Play on macOS** (Apple silicon or Intel): download `AFTERFALL-<version>-macOS-universal.zip` from the same release and unzip it. The build is not notarized, so clear the download quarantine once before opening it:

```bash
xattr -dr com.apple.quarantine ~/Downloads/AFTERFALL.app
```

Then open `AFTERFALL.app`. On either system, choose **New Game** and press **F1** in game for help. Each download has a `.sha256` file to check it against.

**Develop** (needs Git LFS and the .NET 10 SDK; Unity is only needed to run the game): one command clones the project, sets up LFS and the commit hook, and runs the full simulation test suite.

```bash
git clone https://github.com/Ale-Newport/AfterFall.git && cd AfterFall && ./tools/setup-dev.sh && dotnet test tools/dotnet/AfterfallSim.Tests/AfterfallSim.Tests.csproj
```

To play from source, open the folder in Unity Hub with Unity 6000.3.28f1 and press **Play** (details in [Getting started](#getting-started)).

## Architecture

```mermaid
flowchart LR
    Input[Input System] --> Presentation
    subgraph Unity["Unity layer"]
        Presentation["Presentation<br/>views, player, cameras, UI Toolkit"]
    end
    subgraph Sim["Pure C# simulation (no UnityEngine, netstandard2.1)"]
        Services["GameSession commands<br/>Afterfall.Services"]
        Domain["Domain systems<br/>inventory, crafting, construction,<br/>industry, power, colony, threats"]
        World[("WorldState")]
        Persistence["Persistence<br/>versioned JSON saves"]
    end
    Presentation --> Services --> Domain --> World
    World -- typed events --> Presentation
    Persistence <--> World
```

The simulation is deterministic and engine-independent: a furnace keeps smelting whether or not its GameObject exists, and a save contains the world, not the scene. The same sources compile in Unity and in `tools/dotnet`, which is how CI tests them without a Unity license. See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) and the [architecture decision records](docs/decisions/).

## Design pillars

1. **Consequential survival.** Scarcity, preparation and danger. Death drops your gear where you fell.
2. **Transformative progression.** Knowledge unlocks new capabilities (furnaces, electricity, pumps), and you unlock it by doing things in the world, not by grinding XP.
3. **Interconnected simulation.** Inventories, machines, power networks, construction, threats and saves all run on one authoritative world state, whether or not anything is rendered.
4. **Accessible strategy.** A strategic camera lets you inspect and direct your settlement. It does not grant omniscience, and it does not teleport materials.

## What is in the prototype

| Area | Implemented |
|---|---|
| World | **Kessel Coast** is the new game default. Its 10.24 km square has 15 towns and villages, 3,407 buildings with generated interiors and scheduled passenger and freight services. Geography © [OpenStreetMap contributors](https://www.openstreetmap.org/copyright) via Geofabrik, [ODbL 1.0](tools/geography/README.md). **The Kessel Basin** (original 64 × 64 km, generated in chunks as you travel): mountains with snow, moorland, a lake district, red badlands, farmland, marshes, a coast, twelve towns and villages, rivers with bridges, and the London-sized metropolis of Kesselmouth (towers, terraces, docks, parks). **Greater Millbrook** (2 × 2 km): the start valley, the Kessel river and reservoir with two bridges, the towns of Ashford and Eastgate (about 220 enterable buildings), the mountain village of Pinecrest, two farms, a lodge, a research station, a freight line and ~13,000 harvestable trees, rocks and plants, streamed around the survivor (terrain tiles, node views and a moving NavMesh window). **Millbrook Valley** (512 m): the original compact start with 6 points of interest plus a starting camp |
| Buildings and doors | Houses, flats, shops, offices, hotels, clinics, garages and barns with furnished rooms behind every front. Doors open, lock, can be forced, boarded up and broken; windows open, break, get boards and curtains, and people and infected climb through them. Rooms are lit by their windows and lamps |
| Vehicles | Ten kinds, from a hatchback to a police cruiser and an ambulance, parked and driving where they belong: doors, trunks, gloveboxes and hoods, keys that match the number plate, locks, hotwiring, a gearbox, tires that grip by ground and rain, a view from the driver's seat, wipers, dents, broken lamps, sirens, car alarms, radio, towing by weight, fuel pumps and repairs |
| Map | World map (M) drawn from the world data, with fog of war, labels, a waypoint and custom markers; minimap and waypoint marker on the HUD |
| Creative and debug | Creative mode, and developer tools for any game (F6): item browser and spawner over the whole catalogue, vehicle spawner, teleports, time and weather, diagnostics; free flight (F7) |
| Characters | Skinned human models made from MakeHuman's CC0 assets, animated from CC0 motion capture and by code; ninety looks for the infected, bodies that fall the way they were hit |
| Survivor | Walk, run, sprint, crouch, jump, climb. Hunger, thirst, warmth, sleep, fatigue, panic, pain, stress, boredom, wounds by body part, bite infection, wet clothes. Eleven occupations, 26 traits and fifteen skills that improve by use |
| Cameras | Cinemachine 3 shoulder camera with collision and zoom. Tab switches to a strategic view with pan, rotate and zoom |
| Items | About 3,500 items in 28 categories, with stacking, weight limits, durability, spoiling, liquids, clothing, bags and a reservation-based transactional inventory |
| Crafting | Over 1,000 data-driven recipes: by hand, at a workbench, a fire or a furnace, and in machines |
| Construction | 78 buildable structures. Ghost preview, snapping (foundations, walls, roofs), rotation, explained placement validation, blueprint → delivery → construction work, repair and demolition |
| Industry | Stone furnace (burns fuel), powered machine workshop, electric water pump. Explicit machine states with reasons. Semi-automatic pull/push from adjacent crates |
| Electricity | Generators (fuel cans or charcoal), power poles, lamps, battery banks and lightning rods. Graph networks, priority load shedding, fuel burned in proportion to load, broken components drop off the grid until repaired |
| Weather | Clear, overcast, rain and thunderstorm fronts with foretold storms and cold snaps. Lightning damages and then breaks exposed poles, lamps and generators; rain waters crops and hides you from the infected; cold snaps are fought with campfires, roofs and hot food. Procedural rain, lightning, thunder and wind |
| Technology | Survival → Agriculture → Metalworking → Electrification → Water Works, unlocked by world activity |
| Outbreak | Every town falls at its own seeded hour, told by the streets themselves and by a radio that is sometimes wrong. The mains fail district by district, services stop, sirens, fires, church bells and helicopters come and go, and the evacuation leaves without those who are late |
| Threats | A finite infected population that lives in the streets it was in, hears, sees and smells, gathers into hordes, breaks doors and windows and hunts colonists and passers-by. Announced attacks, stagger and knockdown, charged blows, silent takedowns, firearms with recoil, screamers and bloated ones. The dead stay: search, drag, bury or burn them |
| Colony | Two recruitable survivors (each needs a free bed). A job board that hauls blueprint materials, builds, stocks machine inputs and fuel, stores products, refuels generators and fires, and gathers wood, stone, fiber and food in gathering areas marked in the strategic view (fetching tools from storage). Assignment by priority, preference, skill and distance. Reservation-backed hauling that never loses items. Colonists eat, sleep, warm up at fires, flee and can die. Strategic colony panel |
| Agriculture | Seed potatoes, planter beds, hand watering or pump irrigation, growth and harvest with seeds returned |
| Audio | Every sound is computed when the game runs, with no recordings: voices, engines by revs and load, rooms with their own echo, walls that muffle, tension music and four radio stations. Captions for everything that tells of danger |
| Persistence | Versioned JSON saves with SHA-256 checksums, migrations, validation, atomic writes and automatic backup recovery. Quick save, autosave and save slots |
| UI | UI Toolkit HUD, backpack and crafting, loot windows, character, journal, map, construction and strategic views, New Game in three pages with a sandbox page, settings with key rebinding, and a gamepad from the menu to the grave |

## Industrial progression (the prototype chain)

```
fiber → rope ┐
branches/stone ─┴→ stone axe → logs → workbench → planks → shelter
iron ore (quarry, pickaxe) + workbench ⇒ Metalworking → furnace → iron ingots
generator schematic (Ridge Substation) + 2 ingots ⇒ Electrification
generator (+ fuel cans / charcoal) ⇢ cables ⇢ machine workshop → gears → mechanical parts, pipes, motors
4 gears machined ⇒ Water Works → electric water pump → clean water
```

## Technology stack

- Unity **6000.3.28f1** (6.3 LTS), Universal Render Pipeline 17.3.0
- C# 9: pure .NET Standard 2.1 simulation assemblies plus a Unity presentation assembly
- Input System 1.19.0 (actions defined in code, rebindable), Cinemachine 3.1.7, AI Navigation 2.0.14, UI Toolkit, Newtonsoft JSON 3.2.2
- Unity Test Framework 1.6.0 (EditMode + PlayMode), NUnit
- Git + Git LFS (binary art and audio); GitHub Actions for tests on three operating systems, lint, CodeQL, secret scanning, dependency audits and releases

## Requirements

- Unity Hub with **Unity 6000.3.28f1** (another 6000.3.x patch should also work) and the build support module for your platform. For macOS, install **Mac Build Support (IL2CPP)** and the Xcode command line tools. The [Mac build guide](docs/TESTING.md#kessel-coast-and-native-player) covers the universal player and packaging.
- On Apple silicon, install the Xcode command line tools before opening the project. The pinned Editor builds a local [Mono shutdown plug-in](docs/TESTING.md#mac-editor-shutdown) on first import. The plug-in stays out of player builds.
- macOS (Apple silicon or Intel) or Windows 10/11, keyboard and mouse or a gamepad
- Optional, for headless verification: .NET SDK 10, Python 3

## Getting started

```bash
git clone https://github.com/Ale-Newport/AfterFall.git && cd AfterFall && ./tools/setup-dev.sh
```

`setup-dev.sh` enables Git LFS for this repository only and installs the commit-msg hook.

1. Open the folder in Unity Hub (**Add project from disk**) using Unity 6000.3.28f1. For a Mac session without a C# debugger listener, set [the project's Hub launch argument](docs/TESTING.md#mac-editor-shutdown) or double-click [open-mac-editor.command](tools/open-mac-editor.command). The latter checks the full Editor log on exit.
2. On first import, the editor opens `Assets/_Afterfall/Scenes/Main.unity` and validates the content files.
3. Press **Play**, or use **AFTERFALL → Play Main Scene** (⌘⇧P / Ctrl+Shift+P).
4. Choose **New Game**, pick a difficulty and start.

To build a standalone player, use **AFTERFALL → Build → macOS / Windows (64-bit)**, or run:

```bash
"/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/MacOS/Unity" -batchmode -quit -projectPath . -executeMethod Afterfall.EditorTools.BuildCommands.BuildMacOS -logFile -
```

## Controls

| Action | Default |
|---|---|
| Move / sprint / walk / crouch / jump | WASD / Shift / Alt / C or Ctrl / Space |
| Aim (face the view: strafe and backpedal) | Hold right mouse button |
| Look / zoom | Mouse / wheel |
| Interact (hold to build) / demolish your structure | E / hold X |
| Attack (hold for a harder blow), harvest, throw or shoot | Left mouse button |
| Shove / stomp | V |
| Hotbar / drop held item | 1–8 / Q |
| Backpack and crafting / character / journal / everything in reach | I / K / J / G |
| Construction menu / rotate blueprint / cancel | B / R or wheel / right mouse button |
| Strategic view | Tab (WASD pan, Q/E rotate, wheel zoom, left-click select) |
| World map / minimap zoom | M / = and - |
| Vehicle part under the crosshair (door, trunk, glovebox, hood, filler) / its second action | E / F |
| Vehicle: get out / engine (hold to hotwire) / handbrake / horn / radio / trunk | E / F / Space / H / T / R |
| Gas station pump | E at the pump |
| Door: open / lock with its key / board up / force | E / R / hold F / hold X |
| Window: open or climb / curtains / board up / break | E / R / hold F / hold X |
| Body: search / drag / bury / burn | hold E / R / hold X / hold F |
| Creative and developer panel / free flight | F6 / F7 |
| Quick save / quick load | F5 / F9 |
| Performance overlay / help / menu | F3 / F1 / Esc |

Every binding can be changed in **Settings → Key bindings**. F1 and the creative panel's Controls tab list your current keys; the full tables are in [docs/CONTROLS.md](docs/CONTROLS.md) (Spanish: [docs/CONTROLES.md](docs/CONTROLES.md)).

## Testing

```bash
dotnet test tools/dotnet/AfterfallSim.Tests/AfterfallSim.Tests.csproj
```

This runs the EditMode test suite (3,248 tests) headlessly, as CI does on Linux, Windows and macOS: inventory conservation, reservations, crafting, construction, machines, power, AI, threats, weather and warmth, world generation, saves and colonist jobs, farming, full gameplay-loop scenarios, progression reachability on generated worlds and long soak runs with save and reload.

With Unity installed and licensed, `tools/run-unity-checks.sh` runs the same suite inside Unity, the PlayMode smoke tests, a macOS build and the scripted tour (screenshots, frame times and an error count in `Logs/unity-checks/`). See [docs/TESTING.md](docs/TESTING.md).

## Documentation

- [docs/GDD.md](docs/GDD.md): implementation-oriented game design
- [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md): modules, dependency rules, simulation flow
- [docs/DEVELOPMENT_ROADMAP.md](docs/DEVELOPMENT_ROADMAP.md): phases and acceptance criteria
- [docs/PROGRESS.md](docs/PROGRESS.md): what is done, verified, partial or missing
- The outbreak: [the fall and the city](docs/OUTBREAK.md), [the infected](docs/INFECTED.md), [the body](docs/CONDITION.md), [sound](docs/AUDIO.md)
- [docs/TESTING.md](docs/TESTING.md) and [docs/CONTENT_PIPELINE.md](docs/CONTENT_PIPELINE.md)
- [docs/decisions/](docs/decisions/): architecture decision records
- Kessel Basin reconstruction — [playable changes and map tooling](docs/world/WORLD_MASTER_PLAN.md), [coverage survey](docs/world/COVERAGE.md), [performance comparison](docs/performance/BENCHMARKS.md)
- World expansion: [audit](docs/WORLD_EXPANSION_AUDIT.md), [roadmap](docs/WORLD_EXPANSION_ROADMAP.md), [progress](docs/WORLD_EXPANSION_PROGRESS.md), [world generation](docs/WORLD_GENERATION.md), [vehicles](docs/VEHICLE_SYSTEM.md), [map](docs/MAP_SYSTEM.md), [creative and debug mode](docs/CREATIVE_DEBUG_MODE.md), [character pipeline](docs/CHARACTER_PIPELINE.md), [interiors](docs/INTERIORS.md), [animation](docs/ANIMATION.md), [controls](docs/CONTROLS.md), [realism overhaul playtest](docs/PLAYTEST_REALISM_OVERHAUL.md)
- [docs/ASSET_LICENSES.md](docs/ASSET_LICENSES.md), [docs/ASSET_PROVENANCE.md](docs/ASSET_PROVENANCE.md) and [CHANGELOG.md](CHANGELOG.md)

## Contributing

Contributions are welcome through forks and pull requests; every pull request is reviewed and approved by the maintainer before it merges. Start with [CONTRIBUTING.md](CONTRIBUTING.md), pick a [`good first issue`](https://github.com/Ale-Newport/AfterFall/labels/good%20first%20issue) or [`help wanted`](https://github.com/Ale-Newport/AfterFall/labels/help%20wanted) issue, or share a playtest in [Discussions](https://github.com/Ale-Newport/AfterFall/discussions). Please follow the [Code of Conduct](CODE_OF_CONDUCT.md), and report vulnerabilities privately as described in [SECURITY.md](SECURITY.md).

## License

AFTERFALL is released under the [MIT License](LICENSE). Files derived from Unity's 3D (URP) template (project settings, URP pipeline assets and the URP-derived base materials) remain under the [Unity Companion License](https://unity.com/legal/licenses/unity-companion-license); see [NOTICE](NOTICE) and [docs/ASSET_LICENSES.md](docs/ASSET_LICENSES.md).
