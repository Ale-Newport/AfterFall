# The fall of Kessel Coast

Why a living city and the infected share a map. A game on the coast either tells the story of the fall (`GameSettings.Outbreak` = `FirstDays` or `WeeksLater`) or does not (`Off`, and every save from before the outbreak existed). Off, there is no timeline: `GameSession.Outbreak` is null, no place falls, and walkers and timetable keep their hours; by night only the cars thin out, as they do on a calm night of the story (`StreetTraffic.KeepHours`; who is off the road is saved only then). The people still have eyes: whoever sees one of the infected, or hears a shot, runs for a door in every game on the coast ([below](#people-and-drivers)).

## The timeline
`OutbreakTimeline` (Domain/Outbreak) gives every named place an hour at which it falls, from the seed: St Anne with its hospital first (about 14 hours in), Northbridge at about 20, the port and the wards on the second day, the towns on the third, the last villages on the fifth. At least one hill village holds out. A place is *calm*, then *uneasy* (14 hours before its fall), *evacuated* (6 hours before), *falling* (8 hours) and *fallen*. `OutbreakPace` stretches or shortens all of it.

Stages are functions of the seed, the pace and the clock. They are not saved, sleeping past a stage gives the same world as waiting for it, and any system can ask about any place without loading it: `StageAt`, `Intensity` (0 to 1, how much of a place's infected are out, behind `GameSession.InfectedIntensity`), `LineEndsAt`, `CarFactor`, `WalkerFactor`.

`Intensity` is a share of what a place holds when it is full ([INFECTED.md](INFECTED.md)), some hundreds within 300 m of a ward's middle: 0.1 % while it is calm (a stray, if anybody), rising to 2 % by the evacuation (about ten), 8 % at the fall (a few dozen) and everyone eight hours later. A village that holds out has 3 %, then 8 %. `OutbreakCrowdTests` counts them.

`OutbreakSystem` (Services, once a second) publishes `DistrictStageChanged` and keeps what the survivor knows. They learn a stage by being there, by walking in, or from a radio; the map shades only that (`OutbreakMapLayer`).

## The mains
`OutbreakTimeline.MainsAt(place, now)` is the electricity of a district, 0 to 1, from the seed and the clock like everything else: on while it stands, seven cuts while it falls (seconds at first, half an hour at the end, each with a flicker), and off for good 8 to 30 hours after it has fallen, at an hour of its own (`Place.DarkAt`). A place that holds out keeps its light. `GameSession.MainsAt(point)` answers for now and is 1 in a game without an outbreak. `GameController.FollowMains` gives it to `CityLights.PowerAt`, which the windows, shops, street lamps and traffic signals follow. The light the lamps throw into the streets and the glow of the city in the sky follow it too, so the sky over Northbridge goes dark district by district (docs/world/CITY_GENERATION.md, "The city after dark").

`GameSettings.Mains` ("Power and water" under New Game) says when it ends: as above, from the start, two weeks later (`MainsEnd.WeeksLater`), or never. The cuts while a district falls stay in the last two.

Water goes last: `OutbreakTimeline.Water.cs` gives every place an hour at which its taps run dry, 24 to 72 hours after its power is gone for good (`Place.DryAt`). It has a random stream of its own, so no other hour moved. A place that holds out keeps both.

What follows them, only with an outbreak and only in the city's own buildings (`GameSession.Mains.cs`):

- **Sockets.** Arcade cabinets, washers, dryers and dishwashers run where they stand while the district has power. A refusal names the district.
- **Taps.** R at a sink drinks, then fills up to five empty bottles or a vessel, then washes, whichever the survivor needs. Once the taps are dry a wash takes a bottle, as in a game without an outbreak.
- **Fridges.** A fridge (`loot_fridge`) keeps food at a quarter of its usual rate while it has power, whether or not anybody was near. What is in it when it is first opened has aged from the hours it was without. The cold does not count as somebody's touch, so a street nobody has searched is put away as before.
- **Signals.** At a dark signal every driver stops at the line and the arms take turns of four seconds (`StreetTraffic.Mains.cs`). The part of the cycle in which people cross stays theirs.

A settlement stays on its own grid: the city's power feeds nothing the survivor has built. `MainsSystem` publishes `MainsChanged` for the place the survivor is in. Everything follows from the seed and the clock, so nothing of this is saved.

## People and drivers
`StreetTraffic.Panic` runs four times a second for the crossings around the survivor, in every game on the coast, with or without an outbreak. The rule:

- A walker takes fright at an infected within 16 m (28 m when it is hunting, 45 m when six or more come together) that no building hides, at a shot, a blast or a scream within one and a half times its radius, at an alarm within 30 m, and at others who run within 20 m. Engines, horns and footsteps frighten nobody.
- They freeze for about a second, then take the nearest door within 45 m that does not lie towards the danger (`StreetMap`: the real doors of the houses, beside each stair), or run along the street, or over open ground, or cower where they are.
- They stay inside until it has been quiet for one to two minutes, and then walk back to their crossing. Quiet means no such noise, no infected within 12 m of the door, and none within 30 m (a crowd: 52 m) that has a clear way to it.
- Whoever the infected reach goes down, and gets up 12 to 25 seconds later as an infected in the same clothes (`ZombieState.Look`), however far off the survivor is; at most six such are about at a time. They stay down where the infection is off in the game's settings, in water and close to the survivor's base.

Nobody strolls past the dead either (`BodySight`, `StreetTraffic.Bodies.cs`). Who comes on foot to a body that lies on their crossing stops 4.5 m short of it and looks for 3.6 s. Six in ten then turn back and keep off that crossing for four minutes; the others cross over and walk round it. A body they have looked at is no news to them, so an old one empties no street: only one that has fallen since stops them again. Those who cross the middle junction of Northbridge do the same, stopping and walking round (`ColonySystem.Fallen.cs`). When each of them last looked is saved (`OutbreakState.Looked`).

`StreetTraffic` is the `IPreySource` behind `ZombieSystem.Crowd`.

Drivers steer around what stands in their lane, sound the horn (one of them every four seconds, not all at once), freeze, put their foot down, or pull up on the kerb, clear of doors, lamps, signals, trees and anything else that stands on the pavement, and run. An infected that is not hunting worries a driver only within 14 m. A car left behind becomes an ordinary `VehicleState` with the commuter's `SeedKey`, often with the key in it; at most 12 around one spot and 60 in the city.

The people with names, who can be talked to and invited (`ColonySystem.Fear.cs`), follow the same rule. While they are afraid, talking to them gives a line that fits and no invitation. Behind a door they cannot be seen or caught; they answer through it once, and come out 45 to 75 seconds after the last alarm, or three seconds after the survivor has come to them and nothing is about. The infected can catch them out of doors like anybody else: the survivor is told who it was, and they get up again in their own clothes. Members of the settlement keep to their own rules: they flee, fall, and can be saved. Once their district is falling the people with names keep behind a door (`ColonySystem.Outbreak.cs`): nobody sees them, they call once from which side when the survivor comes within 12 m, again when the survivor comes back after leaving by more than 24 m, and open at 4 m if nothing is about.

`StreetTraffic.Duty` thins cars and walkers by the hour and by the stage. Beyond 230 m they come and go; nearer, a walker goes to a door and a driver parks, so nobody vanishes in view. A driver goes by whichever district of the round falls first, so nobody drives into a fallen street. The people with names who stay behind in one keep to a doorway each.

Buses, trains, ferries and flights stop two hours before the first of their two ends falls. The timetable names the last departure, and afterwards when it left.

## News and stories
`Bulletins` composes what the radio reads from the timeline: every two hours, hourly while a district is about to go, a recorded loop once Northbridge is lost, then static: from then on neither the stages of other places nor anything the army does is announced (`GameSession.HearsNews`). One time in five the authorities give a wrong hour, never one that has passed. A ham radio also picks up other survivors, who are right. A radio that is on, or a television the survivor put up with power, is enough to hear them; the last ten are in the map's side panel.

`StreetStories` decides what a named person says and asks for by the stage of their district. On a calm day someone who needs nothing stays at home; from the evacuation on a bed is all anyone asks for. Two in five of those not taken in leave with the evacuation, and one in four of the rest is still alive after the fall; some of the others turn. This happens out of sight.

## What is left in the streets
`StreetDecor` works out, for a chunk and a moment, what lies in front of the houses: papers and police tape first, then luggage, boarded windows and warnings, then broken glass and covered bodies, and burnt-out cars last. A district only ever gets more, and what lies there stays where it was. It is not strewn evenly. Every fifty metres of street has a scene of its own, from the seed and the place (`StreetDecor.Scenes.cs`), with one house at the middle of it: a car on the pavement with tape on either side and cases round it; a row of neighbours who nailed up every window; luggage left along the way people went; looted fronts with what nobody wanted before them; the dead laid side by side behind tape; or next to nothing, and papers swept against the walls. The stage only decides how much of the scene has happened. Nothing lies in a road, on a crossing, in a lamp post or in front of a door. The doors and windows are those of the building's `StreetFront` (`BuildingPlans.FrontOf`), beside each section's stair: boards and broken glass go only on a bay with a window, a warning only on wall clear of the door frames. Boards and broken glass are drawn only until the building stands for real; from then on they are the state of its windows ([docs/INTERIORS.md](INTERIORS.md), "Windows that change"). The stage never enters chunk generation.

The pieces go into the chunk's existing trim meshes (`CityMesher.Aftermath`, worker thread): no materials, draw calls or colliders of their own. When a stage changes, a chunk is drawn again once it is more than 225 m away, or at once when the outbreak was moved from the creative panel (`ChunkViews.Rebuild` with `traces`). A chunk drawn again for any other reason, such as a window that was changed, keeps the traces it had. Burnt-out cars are `wreck_car` salvage nodes keyed `c{x}_{z}:fall{spot}` (`OutbreakSystem.Wrecks.cs`).

## What happens by itself
`CityEventSystem` lets one thing at a time happen in the city around the survivor (`CityEventRules`): shots a long way off, a scream, a church bell, an emergency convoy, a house on fire, a transformer going up as the power fails, and once, 30 to 78 hours in, an army helicopter that the radio announces two hours before. The clock is cut into stretches of three hours; whether something happens in one, when and what, follows from the seed. "City events" under New Game (`GameSettings.CityEvents`) sets normal, rare or off. An hour that was slept through or jumped over brings nothing afterwards.

Each is a noise at a real place (`EmitNoise`), so the infected near it go there: the rotor pulls them along under the helicopter, the bell empties the streets around the church. Rules: the infected hear nothing of it within its own reach of the survivor's base (`Sound`, at every noise: a convoy passes such a base without drawing anybody to it), none begins in the first twenty minutes, while they sleep or are dead, and the loud ones begin out of sight. The middle of the helicopter's circles drifts less than 40 m, so it counts as one noise and empties the streets once; with a base near it begins up to 280 m off, far enough for all of its drifting. A line and a caption say what it is and from where.

- **Sirens** (`StreetTraffic.Sirens.cs`) are two vehicles that drive along the fixed main roads through the traffic; other cars pull over and wait.
- **Fires** burn for six hours, three at the most, and never within 60 m of a base, the starting house or the marked home. Inside the house `InBurningHouse` counts as smoke, like a smoky room.
- **Views** (`CityEventViews`) read the state each frame, so a loaded game shows the same thing. Smoke, flames and glow are one mesh per fire and one shader (`Resources/CitySmoke.shader`), without simulation. Without the shader there is no smoke. The helicopter's searchlight is a real spot light with a drawn shaft (`Resources/SearchBeam.shader`) that ends before it meets a wall.

## The way out
Three evacuation posts, beside the bus stops of Northbridge, Gullhaven and Greater Millbrook (`EvacuationRules`, `EvacuationSystem`). Each is open for twelve hours and its last bus leaves an hour before its district falls, so they close one after the other. The radio tells of a post twelve hours before it opens and calls for the last bus two hours before it leaves; whoever stands at the tents needs no radio. A post that is known is marked on the map.

- **The ground** comes from the survey (`BasinWorld.PostSite`): the nearest open spot to the stop, clear of roads, houses and their paths. The table, tents and sandbags are keyed fixtures (`evac:<town>:<thing>`), made once when the survivor is within 420 m and not looking.
- **The table** takes a name once and gives a ration pack. The list serves every post. Nobody who carries the infection is taken, and nobody boards with the infected on their heels.
- **Boarding** ends the run after a question (`GameSession.LeaveRegion`, `SurvivorEvacuated`). In a run with one life its saves go and it is remembered as a survivor who got out; otherwise the saves stay.
- **The people** at the post are drawn, not simulated (`EvacuationViews`). A car that comes at them does not hit them and is not stopped by them: they step aside while there is time (`ImpactRules.InItsWay`, sooner with the horn) and go back to their places once it has passed or stands clear.
- **The last bus** does not vanish before anybody's eyes. After closing, the table takes nobody, but the bus and its people stay until the survivor looks away or sleeps (`GameSession.PostInView`), and only then is it said that the bus has left.
- **Staying** has its own reward: once the district has fallen the crates the army left stand behind the tents, with a few infected about unless a base is near.

## Smoke in the sky
`OutbreakTimeline.SmokeOver` is the smoke over a place, 0 to 1: rising while it falls, full for a day after, a third of it for good. `FallenSky` draws a column over the six nearest such places, red from below at night, and `FallenSky.Tint` puts a brown haze into the look of the sky (`SkyLook`) in the streets of one.

## Saves
`WorldDto.Outbreak` holds the start, what is known, who is afraid and where they run, the drivers' nerves, the walkers taken or at home, the cars off the road, the people gone, and the radio log. Without an outbreak it is null while nobody is afraid; otherwise it holds only the frightened, the hidden and the fallen, with no start. The burnt-out cars standing around the survivor are saved with the other salvage nodes even when untouched, so nothing built or parked beside one makes it vanish. A sound in the air is not saved, so a scream in the second before a save is not heard after loading it.

`WorldDto.CityEvents` holds the event going on (with the convoy's road and where its vehicles are), the fires and what has been decided; `WorldDto.Evacuation` the name on the list, what was told and what was put up. Both are null in games without an outbreak.

## Trying it
Creative panel (F6) → World → Outbreak: start it in a game that has none, jump to the next stage where you stand, or set the day of the outbreak, forwards or backwards. "Something happens nearby" starts each event, and "The city fails here" brings a power cut, the end of the power or the water, or the hour an evacuation post opens or closes. Tests: `OutbreakTests`, `MainsTests`, `CityMainsTests`, `StreetPanicTests`, `NamedPeopleTests`, `StreetThinningTests`, `OutbreakNewsTests`, `StreetDecorTests`, `StreetScenesTests`, `CityEventTests`, `EvacuationTests`. In the build: `-afterfall-tour <outdir> -afterfall-tour-scene outbreak`; `blackout` shows one street and one tap before and after the mains fail, `events` each event, `fallensky` the smoke, `evacuation` a post from its opening to the last bus (it ends the run, so ask for it last); the scene `horde` shows the same people in a game without an outbreak.
