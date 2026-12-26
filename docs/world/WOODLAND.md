# Woodland

Forests, hedges and the ground under them. The rules are in `Domain/World/Woodland*.cs`, the models in `Presentation/Art/Woods`, drawing and colliders in `Presentation/World/Woods*.cs`, the painting in `WorldBuilder.Country.cs`.

## What grows where

The generator's resource nodes stay where they were. Between them `Woodland` plants the rest of the forest, one 512 m tile at a time, from the seed and the place alone:

- `WoodlandField` says on a 4 m lattice how thick the forest is and where its trails run. It follows the rule the generator's own trees follow, with a ragged edge and glades, and puts copses of a few dozen trees into the open country between (not on farmland, in towns or on the beach). Planting and painting both read it, so the forest floor lies under the trees.
- Trees stand on a jittered grid of 4.9 m: spruce, pine, birch, oak and dead trees in groves. Bushes and young trees use a grid of 3.4 m: they crowd at edges and in glades and stand in thickets inside, with room to walk between. Fallen trunks, old stumps and boulders use one of 16 m; trunks lie along a slope.
- In farmland the boundaries of the fields (`FieldPattern`) carry hedges of bushes and low trees with gaps in them, and now and then a tall tree.
- Nothing stands on roads, trails, water, steep rock, in houses or on the way to their doors, or on a resource node. Every place draws the same count of random numbers whatever becomes of it, so one thing never moves another.

A tile takes 10 to 20 ms on a worker and the 40 used last are kept.

## Working on it

A tree of the woodland is scenery until somebody works on it. The first blow that counts makes it a resource node with the key `c<x>_<z>:w<slot>` (`WoodlandRules.NodeFor`), which is saved, felled, and grows again like any other. A gathering area for colonists makes nodes of everything inside it that may be taken. Fallen trunks give wood to an axe and mossy boulders give stone to a pickaxe, once. Bushes, young trees and old stumps cannot be worked and have no prompt.

A save from before there was any woodland gets clearings round everything its survivor built or left lying (`WorldState.WoodlandClearings`), worked out once and then saved.

## Drawing

`TreeForge` grows sixteen trees and eleven kinds of undergrowth in code, `BarkSheet` and `LeafAtlas.Forest` draw their bark, leaves and needles. `Woods` keeps each tile's plants in still arrays and draws those in view as instances of shared meshes in three levels of detail. One level fades into the next. From there to 1,250 m stand cards with pictures of the same trees (`StandInSheet`), merged for every 128 m. The bushes of hedges and forest edges have cards as well, to 750 m, with a crown or a young tree out of the same pictures. How far each level reaches depends on the quality setting. The weather's wind moves boughs and tips more than trunks.

A felled tree tips over away from whoever cut it, lies for a moment and fades. Its stump is the foot of the same trunk.

Berry bushes are the generator's nodes with one of these models. Crops (`TreeForge.Crops`, `CropVisuals`) are whole plots in one mesh with the same leaves: a leafy plant, grain, maize, a vine with fruit and flowers, of which a plot shows the one its seed says.

## Bodies

Within 70 m of the survivor trees, trunks and boulders have colliders from a pool (`Woods.Trunks.cs`); farther off nothing could notice. The NavMesh leaves out what stands within 140 m of the middle of its window. Building is refused where a tree stands, also from the strategic view, and what a survivor builds clears the bushes under it.

## Ground

`WorldBuilder.Country.cs` paints the forest floor under the trees with moss, bare soil and trodden trails, litter under single trees, stones downhill of boulders, and the fields in strips of straw and turned earth with wheel tracks and headlands. Rock comes through only where the ground is steep, in ribs with grass between. Bare earth is crumbs and clods; the cracked mud of the basin is kept for its badlands (`WorldBuilder.StartGround`). The coast's survey has squares of 8 m; `BasinWorld.GroundBiome` fades one kind of land into the next along a bent line. In the shader a slope takes its grain from the nearest of three lies (level, 45 degrees, upright), so nothing is drawn out downhill.
