# Working on AFTERFALL

Use the architecture, coding conventions, navigation rules and direct-to-main workflow in [CLAUDE.md](CLAUDE.md). Read [the progress log](docs/PROGRESS.md) for the latest verified milestone.

When asked to continue, open [the handover plan](docs/HANDOVER.md) and take its first open point. It names the unfinished branches, the order of the work, the checks and the tools. Keep it up to date as you go.

Kessel Basin is world version 3. Use the production world generator, stable entity keys and the existing save mapper. Terrain paint, render LOD and graphics preferences belong outside mutable simulation state. Keep Unity API calls that create engine objects on the main thread.

For reconstruction work, compare the same seed, player, resolution and tour stage. The [world coverage survey](docs/world/COVERAGE.md) distinguishes generated placements, validated plans and physical traversal. Record new measurements and observed limits in [benchmarks](docs/performance/BENCHMARKS.md).
