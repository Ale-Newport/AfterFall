# The infected: numbers, crowds and noise

How many infected the world holds, where they are, how they become bodies and how they move in groups. How one of them perceives, fights and breaks doors is in [ARCHITECTURE.md](ARCHITECTURE.md) and `ZombieBrain`.

## Numbers in the land
- The world is divided into 64 m squares. `InfectedLand.Full(square)` is how many infected a square holds at full strength: a pure function of the seed and what stands there, worked out without generating any ground, the same whatever order squares are asked about.

  | Land | Infected per square |
  |---|---|
  | Coast: towers and mid-rise | 6 to 10 |
  | Coast: terraces and semis, industry and docks | about 3 to 4 |
  | Villages | 1.5 to 3 |
  | Farms, wild | 0.4, 0.25 |
  | Valley and 2 km region | 2.5 per marked spawn point, plus 0.25 |

  A place marked as high risk holds half as much again. A square that touches the 100 m around the start holds none, and the numbers rise to normal at 280 m.
- **Share.** What is about at any moment is that number × enemy density × the smaller of the district's `GameSession.InfectedIntensity` and the first days' factor (a fifth at first, everything after two and a half days; the days are those of the game or of the outbreak, whichever is longer, so *Weeks Later* starts with full streets). Both only rise, and the rounding keeps the number from ever falling as they do.
- **Changes** (`PopulationState.Cells`, saved, only squares that differ). Someone who steps out as a body is taken from the square (−1), someone who goes back in is added (+1), and whoever is killed is simply never added again. So a cleared street stays cleared.
- **Drift.** Every game hour 0.25 % of the difference between neighbouring squares walks over, never within about 90 m of the survivor's base.
- **Infected return** (New Game and pause menu, `GameSettings.InfectedRespawn`): *Off*; *Slow* (the default: six days after the last visit, 5 % of the missing a day); *Fast* (`InfectedReturn.Normal`: two days, 25 % a day).

## Bodies
`InfectedPopulation` (2 Hz) brings out up to four at a time from squares within 190 m, nearest first: all of a square's infected at night, 55 % by day (more when the base is loud). A body appears
- at least 50 m from the survivor and 30 m from any structure of theirs,
- outside every building, on dry ground that is not steep,
- and out of sight: beyond 160 m, where nobody is drawn, or where `ThreatDirector.InView` says no. The game answers for the camera (its picture 10° wider, and a ray to the feet and the head); headless it is a 120° cone in front of the survivor.

Idle bodies beyond 220 m, and everyone beyond 280 m, go back into the land. The number of bodies follows the graphics quality (`GameController.BodiesByQuality`: 40 on Low, 60 on Medium, 90 on High and Ultra).

`Threats.SpawningEnabled = false` freezes all of this.

## What they hear
- The noise that stands out most wins (how far inside its reach the listener is), not the nearest one.
- A wall between the noise and the listener leaves 60 % of its reach. Spaces are the buildings of the world (`BuildingFootprints`) and the survivor's own roofs.
- A running generator is heard 18 m away, a working machine 10 m.
- One that sees prey moans (16 m, once in 20 s). Those who hear it come to look; hearing a moan never makes anyone moan.
- One that is after somebody else (a walker, a colonist) does not know of the survivor (`StealthRules.HuntsAnother`): no sign is shown over it until it sees them or they strike it.
- A shot adds 1.5 heat (scaled by its loudness), an explosion 10.

## Windows
- They see through clear glass, not through curtains, a lowered blind, a shutter or three planks and more (`WindowMap.Hidden`). An open or broken window lets 85 % of a noise's reach out, where a wall leaves 60 %.
- One that is after somebody in a house and cannot get to them goes for a window on the way if that is nearer than the door: first the planks, then the glass, and then it climbs in, which takes 2.5 s (`ZombieSystem.Windows.cs`). A window that stands open or is broken already it climbs at once. One at a time: the others wait or look for another way.
- While it climbs it can be struck; one that is staggered or knocked down drops back on the nearer side. `ZombieState` keeps the window and how far through it is, so a save in the middle goes on from there.
- `GameController.Windows.cs` keeps a NavMesh link for each open or broken ground floor window that stands inside the NavMesh window, in an area only the infected use. They are laid again after each bake and when the world's origin moves.

## Groups
Everyone in a group was taken out of the land. Far away a group is a number that walks; near the survivor its members step out of cover, under the same rules, and go on to the same goal. Six or more are announced, with a direction, before the first of them appears.

- **Drawn by noise.** Anything heard 40 m away or more empties part of the streets around it (half of those next to it, a fifth at the edge, up to 220 m) and turns every group within 300 m. A noise that goes on (an alarm, a light bar, a gunfight) does so once: whatever is heard again within 8 s, less than 40 m away and no louder counts as the same one (`PopulationState.Noises`, saved).
- **Hordes.** From the second day one forms every 6 to 12 game hours out of the fullest streets within 1.5 km (12 to 40 strong, at most three at once) and wanders between built-up places for 9 to 16 hours. Now and then it passes near the survivor.
- **Raids.** At heat 35, at night, 4 + heat/10 infected (at most 16) set out for the loudest part of the base after a 30 s warning. They come out of the hordes and streets within 600 m. If those have been cleared, nobody comes and the survivor is told so.

## Uncommon ones
Most infected are walkers and runners. From the third day (`InfectedKinds.FirstDay`) a few of those who step out of the land are something else, one kind at a time, with "Uncommon infected" on (on in every preset; a save made before has it off). Each can be told apart from afar, announces what it does, and has something that works against it. The first time one is within 25 m in the open, a line says what it is and what helps (`ZombieArchetype.Hint`, `WorldState.KindsMet`).

| Kind | What it does | What helps | How often, once they are all about |
|---|---|---|---|
| Crawler | Drags itself along at 0.8 m/s, low and quiet | A boot (V), or walking away | 2.8 % |
| Bloated | Slow, heavy, takes a lot; dead, it swells for 1.8 s and bursts into gas | Kill it from a distance or step back; a mask with a working filter | 1.8 %, more around hospitals |
| Screamer | Keeps its distance, draws breath for 1.5 s and screams: heard 38 m away | Hit or shove it, or get out of its sight, before the breath is drawn | 1.2 %, more among offices and shops |
| Armoured (police, soldier, firefighter) | A vest and a helmet take 40 to 70 % of a blow | The legs, a knockdown first (nothing guards one on the ground), fire, a car | 0.2 % each, up to 22 % within 45 m of their station |

- `InfectedKinds.Share` gives the odds by place, station and day; never more than 8 % together (30 % at a station), and at most two screamers, four bloated and six of any other alive at once. Groups on the march have no crawlers.
- A walker shot in the legs that is left with half its health or less crawls from then on.
- `GasCloud` (saved): 2.6 m wide, hangs 8 s, 2.5 health and 4 sickness a second (sickness up to 40). It harms the survivor and makes settlers ill; the burst is heard 14 m away. Until it bursts it goes with its body (`GasCloud.Body`), which a car may have thrown. `GasView` draws it with a small shader of its own (`Resources/Gas.shader`): lit by the sky, the sun or the room, and faded where a puff meets the ground, a wall or whoever stands in it (at Low, which keeps no depth texture, only at the foot of the cloud and round the survivor, whose place it is told).
- What the armoured wore is on their bodies (below): vests, helmets, a firefighter's jacket.
- `HumanoidRig.Kinds.cs` gives them their looks (girth, skin, uniforms, `MeshFactory.InfectedKit`: gear per bone; the skirt of the firefighter's coat goes with the hips, so that the thighs stay under it) and their ways of moving; `AudioDirector.Kinds.cs` their voices, each with a caption.

## The dead
A body lies where it fell (`CorpseState`, saved) as it died: toppled, dropped by a blow or shot to the head, thrown, or run over. Whoever was caught in the street and did not get up lies there too, and so does a settler who died. Everybody comes down beside those who lie there already, whoever they are (`LyingAround`, `CorpseRules.Beside`).

- **Kept** for 72 game hours, at most 300 in the world and 45 in one 64 m square. The oldest goes first, and none within 30 m of the survivor or in view (`CorpseRules.NextToGo`).
- **Drawn** as motionless copies of the meshes it had (`HumanoidRig.CopyStill`): no bones, no agent, nothing per frame.
- **Searched** by holding E for three seconds. What was on them (`CorpseLoot`) depends on who they were, how they died and where: rolled once, from the body's own id, and little: one stack on average, three on somebody caught in the street. Nothing can be put on a body: it would be gone with it.
- **Dragged** with R, by the ankles, at half the pace, always on its back.
- **Buried** by holding X with a shovel or a spade (16 s, open ground only); E puts a marker on the grave for a plank and two nails. Settlers near by take comfort from it, the more if the dead had a name.
- **Burnt** by holding F with a flame and half a litre of petrol or four pieces of wood, never indoors. The fire goes over to bodies within 1.6 m, hurts whoever stands in it, and leaves ash after 75 s. Fire tells the infected nothing about where anybody is: one that follows a noise or batters a door burns and goes on with it.
- **Left lying** for more than 12 hours they rot. Two or more within 12 m make the survivor ill (a mask with a working filter keeps it off) and settlers too, and every one within 30 m weighs on the settlers' morale.

## What a crowd costs
- Thinking: every tick within 30 m or while hunting, 5 times a second up to 70 m, twice beyond, with the time in between added up. A new noise makes whoever hears it think at once. The view cone is checked before the ray.
- Bodies: made nearest first, one new or three pooled in a frame; posed every frame within 20 m, then every 2nd, 4th and 8th; the dead become motionless copies once they lie still. At most eight paths in a frame, and no avoidance beyond 40 m.
- At most four batter the same structure.
- At most four have their arms up against the survivor at once (three on Exploration); the others wait beside them with their arms down until one of those blows has landed or been broken off, and whoever has waited longest is next (`ZombieSystem.StrikersAtOnce`). Blows at walkers and colonists do not count.

Measure with `-afterfall-tour-scene horde` (0, 40 and 90 infected on the Northbridge avenue, standing and chasing, by day and night).
The scene `bodies` (`kinds` for the uncommon ones alone) shows the dead of a street, what can be done with them, and each uncommon kind.
