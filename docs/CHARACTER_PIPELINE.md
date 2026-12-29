# Character pipeline

The survivor, the colonists and the infected are **skinned human models made from MakeHuman's CC0 assets**, animated by the game's procedural rig. The sculpted procedural bodies remain as a fallback when the models are missing.

## Why MakeHuman
The repository is public on GitHub under the MIT license, so every committed asset must allow redistribution. That rules out the usual sources of realistic people:

| Source | Can it be committed here? |
|---|---|
| MakeHuman system assets (base mesh, proxies, skins, eyes, brows, lashes, hair, clothes, rigs) through the MPFB Blender extension | **Yes.** MPFB's LICENSE.md puts all of its data and assets (base mesh, proxies, targets, rigs and weights, textures, clothes) under CC0 1.0, and the MakeHuman team claims nothing over exported models. MPFB's code is GPL-3.0, but it is only a tool here: none of it ships. |
| CMU motion capture | Yes, with credit (used: see "Motion capture" below and ASSET_LICENSES.md) |
| Mixamo, Unity Asset Store, Fab, CGTrader | No: their licenses forbid redistributing the files, and a public repository is redistribution |
| Bandai Namco motion dataset | No: non-commercial, no derivatives |
| Poly Haven, Kenney, Quaternius | Poly Haven has no people; the others are stylised low-poly |

## The models
| Model | Used for | Body | Outfit | Triangles |
|---|---|---|---|---|
| `survivor_m` | The survivor, and nobody else | male_generic proxy, middle-aged | Work overalls over a T-shirt | 31 k |
| `survivor_f` | A female survivor, and women in the world | female_generic proxy | Vest, striped shirt and jeans | 31 k |
| `colonist_m` | People in the world: walkers, drivers, those you can recruit | male_generic proxy, older | Striped shirt and jeans | 26 k |
| `colonist_f` | People in the world: walkers, drivers, those you can recruit | female_generic proxy | Striped dress | 29 k |
| `infected_m1`, `infected_m2`, `infected_f1` | The infected | low-poly proxies (male1591, female1605) | A suit; jeans and a shirt; a vest and jeans | 15–26 k |
| `colonist_m2`, `colonist_m3` | The same | male_generic, young; older with a fedora | Shirt and jeans; striped shirt and jeans | 29–39 k |
| `colonist_f2`, `colonist_f3` | The same; `colonist_f2` is also the volunteer at the evacuation posts | female_generic | Dress; work overalls | 31–32 k |
| `infected_m3`, `infected_m4`, `infected_f2` | The infected; `infected_m3` is also the soldier at the evacuation posts | low-poly proxies | Work overalls; jeans and a fedora; a dress | 14–19 k |

The survivors' clothes are tinted per instance by the palette's variant (five shared tints), so the same outfit appears in several colours.

**Who looks like what** is one number, `PersonLook` (Domain/AI): one of seven bodies (three of them men; `survivor_m` is the player's own) in one of the five tints, 35 looks. `ColonistView.PaletteFor` turns it into a palette, `AudioDirector` takes the voice from it, and what somebody leaves behind (`StreetPerson`, `ZombieState` and `CorpseState.Look`) ends with `#` and the number, so a person at a crossing is the same one at the settlement, on the run, turned, dead and after a load.
- Walkers of the crossings (`District.Outfit`) and survivors (`ColonistState.Outfit`, saved) get a body of the sex their first name says (`SurvivorSeeds.IsWoman`) that nobody within 60 m has, as long as there is one, then a tint of their own. It follows from the seed and the crossing, so walkers save nothing.
- `colonist_f2` and `colonist_m3` wear the suits of `colonist_f` and `colonist_m`, and four people of seven in one dark red shirt looked like a uniform. So there is a second, clean dye of each suit, blue with a navy skirt (`female_elegantsuit01_blue`) and cream striped (`male_casualsuit03_cream`), `"other"` of all four bodies in `characters.json` and in the manifests. The first person around with the body of `colonist_f2` or `colonist_m3` has that one and the first with one of the other two the red one, the next with the same body the other shirt, and so on by turns (`PersonLook.Choose`; drivers have the first). Their number is 35 higher (`PersonLook.OtherShirt`) and says nothing else about them, so whoever was saved with a number up to 34 keeps the red one. The five tints cannot do this: they multiply, and the cloth is nearly black.
- Drivers go by the number of their car, those of consecutive cars being different people, and keep it when they get out and run.
- Mara Voss and Eli Brandt have theirs from the layout.
- Games from before this keep no number. Everybody already on the run, turned or dead has the one of three figures they had (`PersonLook.OfOldKey`, `Read`; looks 0 to 2 are those three). So have the living with a name, but only where it fits: `ColonySystem.DressOldPeople` gives whoever had the figure of the other sex, or the face of somebody within 60 m, another one when the game is loaded, and the next save keeps it. The dead with a name whose body is of the other sex get one that fits as well (`CorpseRules.DressOldDead`): the prompt says whose body it is. The nameless walkers at the crossings and the drivers of the traffic change, once (and once more, only their shirts, with the other shirts above).

The gallery's picture `characters/_people` has all 35 in a grid, and whoever has another shirt a little to the right and before their usual self.

`survivor_m` is the player's body and nobody else's: `Art.BodyCast` says which body a person of a number gets, and leaves it out, so that nobody in the world is the player's double. The soldiers of the evacuation posts wear the overalls of `infected_m3` printed with camouflage (`male_worksuit01_army`, made by `dye_clothes.py` with the others).

Each has the 53-bone MPFB **game-engine** rig (pelvis, spine_01–03, neck, head, clavicles, arms, hands with fingers, thighs, calves, feet, toes), eyes, eyebrows, eyelashes, hair and shoes. Skin under the clothes is deleted. Textures are shared between models and capped at 1024 px (82 MB in all, in Git LFS).

**The infected** use the same pipeline: older skins tinted grey-green and clammy, grimy clothes, and the glowing eyes the procedural infected had. They come in twelve bodies (these six and the six colonists', greyed), four outfits each and three gaits: 144 looks, picked by the infected's id (`InfectedLook`, stepped so that a group with consecutive ids is never a handful of the same people). A colonist's body draws its full face only within about five metres and its decimated one beyond (three LODs). The outfits are textures of their own, made by `tools/characters/dye_clothes.py` from the suits' textures: the garments of a suit are told apart, dyed in other cloth colours with their folds kept, and dirtied and stained with old blood (`<suit>_worn`, `_a`, `_b`, `_c`). **The survivor's blue overalls belong to him alone**, so that the player never meets himself: `_worn` is another color for that suit, also under the blood of `_soaked` (`dye_clothes.py` refuses a dye in which the suit's own cloth still shows), `_uniform` keeps its own colors for the infected in uniform, whose kit covers most of it, and the living who have the same suit (`"living"` in `characters.json`, written into the manifest) wear it clean and green (`_green`). No other man ever gets the model `survivor_m`. `CharacterManifestTests` and the tour (the horde, the evacuation) check it. The brass and the buttons of that suit are painted in its blue; every dyed version has them in steel. **Whoever is bitten** keeps their own clothes with the blood of the bite on them (`<suit>_bitten`, one for each suit of the living, and for each clean dye that some of them wear: `<suit>_<dye>_bitten`): `tools/characters/bites.py` runs in Blender, finds which pixels of a suit lie round the left side of the neck, the shoulder and the chest on the built model, and writes a mask to `tools/characters/bites/`; `dye_clothes.py` soaks the cloth there. Tints from `CharacterModels.BiteTint` on are the same people with that texture; `HumanoidRig.Bite` puts it on somebody who is struck, `Palette.Bitten` on whoever turned or lies dead of it, and with the blood setting off nobody has it: `ShowsBites` changes the shared materials, so whoever is bitten already loses the stain (or gets it back) with the setting, like the ground. **Runners** come in six lean bodies in clothes soaked dark red (`_soaked`) that nobody else has; standing they twitch, and at speed they run upright with their arms out (`HumanoidRig.Frantic`) instead of limping. Bodies are pooled by model and dressed again (`HumanoidRig.Restyle`), so anything put on a body must be taken off there.

## Building them (tools/characters)
`characters.json` lists each character: MakeHuman phenotype (gender, age, muscle, weight, proportions, height, ethnic mix), body proxy, skin, hair, brows, lashes and clothes. `build_characters.py` runs in Blender 4.5 with the MPFB extension (installed from extensions.blender.org, with the MakeHuman system asset pack):

```bash
/Applications/Blender.app/Contents/MacOS/Blender -b --python tools/characters/build_characters.py -- tools/characters/characters.json Assets/_Afterfall/Resources/Characters
```

For each character it:
- refuses any asset that is not in MPFB's CC0 system asset index, and the six outfits that print the MakeHuman logo (male_casualsuit02/04/06, female_casualsuit01/02, female_sportsuit01);
- builds the human with MPFB (game-engine rig, no subdivision), deletes the hidden skin and removes the base mesh (the proxy is the body);
- writes `<name>.fbx` (armature and meshes, no animation) and `<name>.json`: each mesh part with its kind (skin, cloth, hair, lashes, eyes), albedo and normal map, and triangle count;
- writes each texture once to `Textures/`, downscaled with macOS's `sips`;
- **faces**: before the hidden skin is cut, mixes MakeHuman's expression-unit targets (for the character's dominant ethnic mix) into five expressions — `blink`, `smile`, `pain`, `snarl`, `mouth_open` — and carries them from the base mesh onto every fitted mesh (body, eyes, brows, lashes, clothes) through its MHCLO/proxy vertex matches, as MPFB does for visemes. The masks are then applied with bmesh, which keeps the shape keys. They export as FBX blend shapes;
- **Skirts**: a suit in `SKIRTS` gets its own weights below the hips. Fitted from the body, a skirt has the weights of trousers and parts into two legs when somebody walks, sits or lies; `drape_skirt` stretches it as one cloth between the thighs and lets it leave the pelvis over 16 cm, and `set_back_legs` draws the hidden skin of the thighs in by 3 cm, so that a raised leg does not come through the cloth. The manifest says `"skirt": true` for such a model, and somebody who lies in one lies with knees and heels closer together (`HumanoidRig.LegsTogether`).
- **Fit** (`fit.py`): MakeHuman fits every part to the bare body, so parts go through each other where they meet. Once the hidden skin is cut away, hair is lifted over the clothes it hangs on and takes their weights there, a fringe before an eye is shortened to over the brow (or, when it is long, laid beside the eye), a scalp that comes out of the hair is sunk under it, a hat is widened to the head and the hair inside its crown is cut away, and shoes and socks are cut off inside the trousers while the hem falls over them. Only what is at fault is touched. The five faults are then measured; a character that still has one is refused, and the manifest keeps the measurements (`"fit"`). `CharacterManifestTests` holds the manifests to the same limits;
- **LOD**: every body, clothes, hair and eye part gets a decimated copy `<part>_lod1` (about a fifth of the triangles, no blend shapes); brows and lashes have none. The manifest marks each part's `lod` and its `expressions`;
- with `AFTERFALL_FACE_PREVIEW=<dir>` it renders each character's face neutral and with each expression (Workbench) to check the shape keys.

The models that are there can be measured without building them; it names every fault and ends with an error if there is one:

```bash
/Applications/Blender.app/Contents/MacOS/Blender -b --python tools/characters/fit.py -- Assets/_Afterfall/Resources/Characters
```

Unity imports them with `Editor/CharacterImport.cs`: generic rig, no animation, no materials, the expression blend shapes without normals of their own, readable meshes (the dead are baked copies), normal maps flagged, 1024 px maximum.

## In the game
- `CharacterModels` picks a model for a palette (the survivor's look, a colonist's or an infected's variant), loads its manifest and builds shared materials from three URP Lit material assets in `Resources/Materials`: `AfterfallCharacter` (opaque), `AfterfallCharacterNormal` (with a normal map) and `AfterfallCharacterCutout` (alpha-cut, double-sided, for hair and lashes). Shipping these as assets keeps their shader variants in builds. Their shader (`AfterfallCharacter.shader`) throws a shadow with a quarter of the inset that URP gives every caster (`_ShadowBias.y`), and at most 1 cm: the full one, 4 cm on each side within 12 m and 12 cm beyond, is as wide as an ankle, and a shadow without legs makes people hover.
- `HumanoidRig` builds its procedural joints as before, but invisible, and `SkinnedBody` binds the model to them at rest:
  - it turns the model upright and towards +Z, scales it so its legs are as long as the procedural legs (so the procedural foot IK still plants its feet), and sets it on the ground;
  - arm and leg bones are re-aimed along the procedural limbs (the model stands in an A-pose);
  - each frame, every bone takes its driver joint's change of rotation since rest: spine_02 halfway between pelvis and chest, the neck halfway between chest and head, hands with the forearms, the pelvis following the procedural pelvis.
- So **every existing animation works unchanged**: walking, running, crouching, jumping, the infected's shamble and claw attack, tool swings, flinches, the death fall and sitting in a vehicle.
- Held tools hang from a grip in the model's right palm. A worn bag hangs on the model's chest bone. `TorsoShape` measures the trunk of each model once, clothes included; straps are pulled tight over it (the outline of a cut through the trunk, its hollows bridged, along the middle and both edges of the strap, so that it lies on the highest cloth under its whole width: `MeshFactory.WornStraps`), and a pack or duffel, drawn with the item's own model without its loose straps, leans with the back and touches it (`HumanoidRig.Pack.cs`). A satchel hangs behind the left hip, clear of the hand.
- The glowing eyes of the infected keep only their front (`CharacterModels.FrontOf`): the back of the eyeball showed through an open mouth. They have the iris and pupil of a person's eye, yellowed, in one material of their own whose glow follows the daylight (`SetEyeLight`): at night they send out as much light as the evenly yellow eyes they had before, at noon a sixtieth of it, because it burnt them out to white patches. Which parts glow says a small picture made in code (`EyeGlow`: iris and white, not the pupil); lit through the eye's own picture, whose iris is nearly black, they sent out a tenth. By the same reasoning as for the eyes, hair that hangs inside the head behind the lips is left out (`ClearOfMouth`; a bob had a strand there).
- Brows and lashes are blended over the skin and not cut out (`CharacterModels.Brows.cs`): their hairs are thinner than a pixel from a step away, so an edge at half their alpha left black bars near by and dots farther off. They write no depth, throw no shadow and stay out of the depth passes. Being drawn after the air, they take the haze and the mist on themselves (`AfterfallThroughAir`), or they would stay black lines on a face in the fog. Brows take the color of the hair of their model, a shade darker.
- Cut-out hair turns the normals of its far side to the eye; seen from behind they had full reflection, and dark curls glinted white against the sky.
- `CharacterModels.Enabled = false` (or missing assets) falls back to the procedural bodies everywhere.

- `CharacterModels.Instantiate` adds a `LODGroup`: full parts until the model is 11 % of the screen high, the `_lod1` parts (no shadows) down to 0.6 %, then nothing.
- `CharacterFace` blinks every 2–6 s and mixes the expressions: survivors smile now and then, wince when hit and pant with drawn brows while they are afraid (`Fear`), the infected snarl, groan and gape when they lunge (never both in full: the snarl opens the mouth too, and together they pushed its inside out through the cheeks), the dead close their eyes. Only faces on screen are updated, except that a body that has come to rest gets its last look whether it is seen or not.
- **Motion capture**: `GaitClips` holds seven clips from the CMU database, converted by `tools/mocap/convert_cmu.py` into the procedural rig's own pose parameters (pelvis bob, sway and swing, chest and head swing, upper arms and elbows, ankle targets for the leg IK, foot pitch), scaled to the rig's legs:
  - **walk and run** (subject 35): one gait cycle each in a frame moving with the body, played by distance travelled (captured strides of 1.37 m and 2.22 m), mixed between 2 and 3.6 m/s and faded in above 0.2 m/s. At faster running speeds the [flight portion](ANIMATION.md) covers more distance per cycle.
  - **creeping walk** (subject 77, 0.83 m per cycle) for moving while crouched: its steps and arms at the rig's crouch height and forward lean;
  - **limp** (subject 77, 0.72 m per cycle) for the infected: it carries their legs and hips under the procedural hunch, lolling head and reaching arms, mirrored for one of the three variants so they do not all drag the same leg, and fades out above 2.2 m/s;
  - **standing** (subject 77, a 7 s loop played by time, each person starting at a different moment): the captured weight shifts with the hips' sway halved, the hands kept clear of the hips, the captured bend of the elbows cut to between 30 and 66 %, each arm of each person its own share, so that the arms hang, and the eyes wandering;
  - **stepping round on the spot** to the left and right (subject 69, about 100° per cycle, in a frame turning with the body), played by the angle turned when a standing character turns faster than 25°/s (full at 70°/s).
  The converter's `--window` picks the steady part of a take and `--mode loop|turn` makes the idle loop (its end blended into its start) and the turns. Jumping, standing crouched, sitting, swings, flinches and the death fall stay procedural. `-afterfall-procedural-gait` turns all the clips off.

Checked in the model gallery (`tools/gallery.sh characters`): the line-up, every character front and back, walking, the walk and run cycles, the creeping walk, the infected's limp (as captured and mirrored), the turn and the standing loop (six moments each), action poses (death, crouch, jump, claw, tool swing) and held items.

## Not done yet
- Motion capture has one clip per movement (no variety between people beyond the idle's start and the mirrored limp); running infected, jumps, climbing and reaching for things are procedural.
- Torn clothing and wounds for the infected; more bodies per role.
