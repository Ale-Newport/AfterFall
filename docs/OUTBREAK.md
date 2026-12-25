# The fall of Kessel Coast

Why a living city and the infected share a map. A game on the coast either tells the story of the fall (`GameSettings.Outbreak` = `FirstDays` or `WeeksLater`) or does not (`Off`, and every save from before the outbreak existed). Off, nothing on this page runs: `GameSession.Outbreak` is null and the traffic, the walkers and the timetable behave as they always did.

## The timeline
`OutbreakTimeline` (Domain/Outbreak) gives every named place an hour at which it falls, from the seed: St Anne with its hospital first (about 14 hours in), Northbridge at about 20, the port and the wards on the second day, the towns on the third, the last villages on the fifth. At least one hill village holds out. A place is *calm*, then *uneasy* (14 hours before its fall), *evacuated* (6 hours before), *falling* (8 hours) and *fallen*. `OutbreakPace` stretches or shortens all of it.

Stages are functions of the seed, the pace and the clock. They are not saved, sleeping past a stage gives the same world as waiting for it, and any system can ask about any place without loading it: `StageAt`, `Intensity` (0 to 1, how much of a place's infected are out, behind `GameSession.InfectedIntensity`), `LineEndsAt`, `CarFactor`, `WalkerFactor`.

`Intensity` is a share of what a place holds when it is full ([INFECTED.md](INFECTED.md)), some hundreds within 300 m of a ward's middle: 0.1 % while it is calm (a stray, if anybody), rising to 2 % by the evacuation (about ten), 8 % at the fall (a few dozen) and everyone eight hours later. A village that holds out has 3 %, then 8 %. `OutbreakCrowdTests` counts them.

`OutbreakSystem` (Services, once a second) publishes `DistrictStageChanged` and keeps what the survivor knows. They learn a stage by being there, by walking in, or from a radio; the map shades only that (`OutbreakMapLayer`).

## The mains
`OutbreakTimeline.MainsAt(place, now)` is the electricity of a district, 0 to 1, from the seed and the clock like everything else: on while it stands, seven cuts while it falls (seconds at first, half an hour at the end, each with a flicker), and off for good 8 to 30 hours after it has fallen, at an hour of its own (`Place.DarkAt`). A place that holds out keeps its light. `GameSession.MainsAt(point)` answers for now and is 1 in a game without an outbreak. `GameController.FollowMains` gives it to `CityLights.PowerAt`, which the windows, shops, street lamps and traffic signals follow. Sockets, taps and fridges do not follow it yet.

## People and drivers
`StreetTraffic.Panic` runs four times a second for the crossings around the survivor. A walker who sees an infected within 16 m (28 m when it is hunting), hears a shot or a scream, or sees others run, freezes for a moment and then takes the nearest door (`StreetMap`: the real doors of the houses, beside each stair) that is not on the threat's side, or runs along the street, or cowers. A walker the infected catch goes down, and gets up 12 to 25 seconds later as an infected in the same clothes (`ZombieState.Look`), at most six at a time around the survivor. `StreetTraffic` is the `IPreySource` behind `ZombieSystem.Crowd`.

Drivers steer around what stands in their lane, sound the horn, freeze, put their foot down, or pull up on the kerb, clear of doors and lamp posts, and run. A car left behind becomes an ordinary `VehicleState` with the commuter's `SeedKey`, often with the key in it; at most 12 around one spot and 60 in the city. Named people (`ColonySystem.Outbreak.cs`) run for a door too, and keep to a doorway once their district is falling.

`StreetTraffic.Duty` thins cars and walkers by the hour and by the stage. Beyond 230 m they come and go; nearer, a walker goes to a door and a driver parks, so nobody vanishes in view.

Buses, trains, ferries and flights stop two hours before the first of their two ends falls. The timetable names the last departure, and afterwards when it left.

## News and stories
`Bulletins` composes what the radio reads from the timeline: every two hours, hourly while a district is about to go, a recorded loop once Northbridge is lost, then static. One time in five the authorities give a wrong hour, never one that has passed. A ham radio also picks up other survivors, who are right. A radio that is on, or a television the survivor put up with power, is enough to hear them; the last ten are in the map's side panel.

`StreetStories` decides what a named person says and asks for by the stage of their district. On a calm day someone who needs nothing stays at home; from the evacuation on a bed is all anyone asks for. Two in five of those not taken in leave with the evacuation, and one in four of the rest is still alive after the fall; some of the others turn. This happens out of sight.

## What is left in the streets
`StreetDecor` works out, for a chunk and a moment, what lies in front of the houses: papers and police tape first, then luggage, boarded windows and warnings, then broken glass and covered bodies, and burnt-out cars last. A district only ever gets more, and what lies there stays where it was. Nothing lies in a road, on a crossing, in a lamp post or in front of a door. The doors and windows are those of the building's `StreetFront` (`BuildingPlans.FrontOf`), beside each section's stair: boards and broken glass go only on a bay with a window, a warning only on wall clear of the door frames. The stage never enters chunk generation.

The pieces go into the chunk's existing trim meshes (`CityMesher.Aftermath`, worker thread): no materials, draw calls or colliders of their own. When a stage changes, a chunk is drawn again once it is more than 225 m away, or at once when the outbreak was moved from the creative panel (`ChunkViews.Rebuild` with `traces`). A chunk drawn again for any other reason, such as a building becoming real, keeps the traces it had. Burnt-out cars are `wreck_car` salvage nodes keyed `c{x}_{z}:fall{spot}` (`OutbreakSystem.Wrecks.cs`).

## Saves
`WorldDto.Outbreak` holds the start, what is known, who is afraid and where they run, the drivers' nerves, the walkers taken or at home, the cars off the road, the people gone, and the radio log. It is null in games without an outbreak. The burnt-out cars standing around the survivor are saved with the other salvage nodes even when untouched, so nothing built or parked beside one makes it vanish. A sound in the air is not saved, so a scream in the second before a save is not heard after loading it.

## Trying it
Creative panel (F6) → World → Outbreak: start it in a game that has none, jump to the next stage where you stand, or set the day of the outbreak, forwards or backwards. Tests: `OutbreakTests`, `MainsTests`, `StreetPanicTests`, `StreetThinningTests`, `OutbreakNewsTests`, `StreetDecorTests`. In the build: `-afterfall-tour <outdir> -afterfall-tour-scene outbreak`.
