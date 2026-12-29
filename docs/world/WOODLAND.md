# Woodland

Forests, hedges and the ground under them. The rules are in `Domain/World/Woodland*.cs`, the models in `Presentation/Art/Woods`, drawing and colliders in `Presentation/World/Woods*.cs`, the painting in `WorldBuilder.Country.cs`.

## What grows where

The generator's resource nodes stay where they were. Between them `Woodland` plants the rest of the forest, one 512 m tile at a time, from the seed and the place alone:

- `WoodlandField` says on a 4 m lattice how thick the forest is and where its trails run. It follows the rule the generator's own trees follow, with a ragged edge and glades, and puts copses of a few dozen trees into the open country between (not on farmland, in towns or on the beach). Planting and painting both read it, so the forest floor lies under the trees.
- Trees stand on a jittered grid of 4.9 m: spruce, pine, birch, oak and dead trees in groves. Bushes and young trees use a grid of 3.4 m: they crowd at edges and in glades and stand in thickets inside, with room to walk between. Fallen trunks, old stumps and boulders use one of 16 m; trunks lie along a slope.
- Young spruces and birches grow to three metres or a hand more, well below a tree that can be cut, so nothing that looks like timber refuses the axe.
- In farmland the boundaries of the fields (`FieldPattern`) carry hedges of bushes and low trees with gaps in them, and now and then a tall tree. A second row of bushes, planted after everything else with random numbers and slots of its own (300,000 and up), closes a hedge where it stands; from afar those bushes are cards like the rest of it (`Woodland.SeenFromAfar`). Leaves lie on the ground only there; in the gaps grows rough grass.
- Nothing covers the floor between them: no grass, no ferns, no scatter of small things. The floor of a wood and the slopes live from the painted ground (see below).
- Nothing stands on roads, trails, water, steep rock, in houses or on the way to their doors, or on a resource node. Every place draws the same count of random numbers whatever becomes of it, so one thing never moves another. An oak within 8 m of a road has the shape whose lowest branches begin above the traffic (`Woods.ModelAt`).

A tile takes 10 to 20 ms on a worker and the 40 used last are kept.

## Working on it

A tree of the woodland is scenery until somebody works on it. The first blow that counts makes it a resource node with the key `c<x>_<z>:w<slot>` (`WoodlandRules.NodeFor`), which is saved, felled, and grows again like any other. A gathering area for colonists makes nodes of everything inside it that may be taken. Fallen trunks and old stumps give wood to an axe and mossy boulders give stone to a pickaxe, once, so all three can be cleared from a building site. Bushes and young trees cannot be worked and have no prompt. What stood under a building comes back when the building is taken down.

A save from before there was any woodland gets clearings round everything its survivor built or left lying (`WorldState.WoodlandClearings`), worked out once and then saved.

## Drawing

`TreeForge` grows sixteen trees, eleven kinds of bushes, trunks and stones, and the deposits of stone and iron ore in code, `BarkSheet` and `LeafAtlas.Forest` draw their bark, leaves and needles. `Woods` keeps each tile's plants in still arrays and draws those in view as instances of shared meshes in three levels of detail. A tree changes from one level to the next within 0.4 s, in time and not over a stretch of the way, so nobody who stands still sees one half dissolved. Trees, bushes, berry bushes, logs and boulders come in and go out at the end of their sight in the same time, whether somebody walks towards them or away; what enters the picture from the side is there at once. From there to 1,250 m stand cards with pictures of the same trees (`StandInSheet`), merged for every 128 m. The bushes of hedges and forest edges have cards as well, to 750 m, with a crown or a young tree out of the same pictures. How far each level reaches depends on the quality setting. The weather's wind moves boughs and tips more than trunks.

The loading page after a journey or a load stays until the trees, bushes and cards round the survivor stand; the nearest tiles are made first.

A felled tree tips over the front edge of its stump away from whoever cut it, slips off, lies on the ground before the stump for a moment and fades (`TreeFall`). Stump and trunk are the two halves of the same wood, each with its sawn face (`TreeForge.CutStump`, `CutTrunk`; `TreeFallTests`).

Berry bushes are the generator's nodes with one of these models. Crops (`TreeForge.Crops`, `CropVisuals`) are whole plots in one mesh with the same leaves: a leafy plant, grain, maize, a vine with fruit and flowers, of which a plot shows the one its seed says. Each goes through its stages from the first leaves on, stays green until it can be harvested, and is drawn as far away when it is young as when it is ripe. The first leaves are smaller than a pixel from across the farm, so from ten metres away on the bed itself takes on their green, a little different for each form, until the crop covers it.

## Bodies

Within 70 m of the survivor trees, trunks and boulders have colliders from a pool (`Woods.Trunks.cs`); farther off nothing could notice. Trunks, fallen ones and boulders are cut out of the walkable ground up to 200 m to each side of the middle of the NavMesh window. The window itself reaches 256 m to each side and follows the survivor once they are 80 m from its middle; in its outer 56 m, at least some 110 m from the survivor, walkers still pass through trunks. Building is refused where a tree stands, also from the strategic view, and what a survivor builds clears the bushes under it.

## Ground

`WorldBuilder.Country.cs` paints the forest floor under the trees with moss, bare soil and trodden trails, litter under single trees, stones downhill of boulders, and the fields in strips of straw and turned earth with wheel tracks and headlands. Rock comes through only where the ground is steep, in ribs with grass between. Bare earth is crumbs and clods; the cracked mud of the basin is kept for its badlands (`WorldBuilder.StartGround`). The coast's survey has squares of 8 m; `BasinWorld.GroundBiome` fades one kind of land into the next along a bent line. The maps of the ground know squares of a metre; near by the shader tears the edges between soft kinds of ground with noise, but never the edge of asphalt or paving. In the shader a slope takes its grain from the nearest of three lies (level, 45 degrees, upright), so nothing is drawn out downhill.
