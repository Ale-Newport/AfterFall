# Condition: sleep, nerves, wounds and the infection

What happens to the survivor's body and mind, and where the code for it is. Hits themselves are dealt by `ZombieSystem`; what they
leave is decided here.

## Rules in the domain (`Domain/Survival`)

| File | What it holds |
|---|---|
| `Condition.cs` | `ConditionState` (saved on `PlayerState.Condition`; null = no effect) and `ConditionRules`: how fatigue, panic, pain, stress and boredom rise and pass, their four steps, and what each step does |
| `Sleep.cs` | Places to sleep, how well one sleeps there, hours until rested, and the thresholds that keep awake or wake |
| `Wounds.cs` | Bleeding, dressings, wounds going bad and healing, and first aid (below) |
| `Infection.cs` | Where a blow lands and what is worn over it, which wounds carry the infection, its stages, antibiotics |
| `Falls.cs` | Damage and broken legs by metres fallen |
| `Remedies.cs` | Medicines that work for hours, and small comforts |
| `ConditionIcons.cs` | The level, name, hint and drawing of every condition icon |

Everything the condition does goes through `GameSession.Modifier(Mod.X)` and `Bonus(Mod.X)`. `ConditionRules.Factor` multiplies the
sources of one name and clamps the product, so a survivor who is tired, hurt, scared and ill at once is badly off but can still walk
(`GameSession.SlowestWalk`) and fight. Panic, pain and stress never feed themselves.

## Settings (`GameSettings.Condition.cs`)

- `SleepNeeded`: the survivor tires and has to sleep. Without it sleeping only passes the time.
- `Nerves`: panic, pain, stress and boredom.
- `Infection`: `Off`, `Bites` or `BitesAndScratches`.

New games have the first two on, and bites on every difficulty but Exploration. All three are off in saves from before they existed;
they can be turned on (and off again, which ends an infection) in a running game. Falls, the stamina of a jump, wounded limbs, wet
clothes and the risk of untreated water are part of every game.

## Sleeping

`GameSession.CanSleep(spot)` gives the reason why not; `GoToSleep(spot, hours)` starts a sleep and `WakeUp` ends it. The simulation runs
in the same steps as ever while the survivor sleeps. `GameController.Condition.cs` only runs more of them in a frame (about 130 game
seconds in a real one, never more than 12 ms of a frame), so a night takes about eight seconds.

The survivor lies down first (docs/ANIMATION.md → In bed) while the screen darkens over at most three seconds of ordinary time; only
then does the clock run fast. They can be woken before that like at any other time.

Bodies cannot follow a clock that fast. In the dark `WorldSync.PutBodiesAway` hides the infected, colonists and animals, and the
`Sleep*` adapters (`Presentation/AI/SleepAdapters.cs`) walk everyone along real NavMesh paths by arithmetic: walls and closed doors
count, barricades are battered, colonists work the night. On waking every body is placed where the simulation has it.

What wakes the survivor: an infected on the hunt within 30 m, one with nothing in between within 11 m, one battering a wall or door
within 25 m, a shot or a horn, being hurt, a raid warning, rain without a roof, the cold, hunger, thirst and the bladder. The game is
saved on waking unless danger is near.

A sleep is not saved: a game saved in the middle of one loads with the survivor awake at that hour.

## Wounds going bad (`WoundRules`)

This is the infection of a dirty wound, which medicine cures; the infection that a bite carries is another matter (`Infection.cs`).

- An open wound gains 5 infection a game hour (a scratch half, a bite half as much again, a filthy survivor up to half more). A clean
  dressing lets a tenth of that through, for the 12 hours it stays clean; none gets in for 12 hours under a dressing after cleaning.
- Up to 10 the body copes: the wound goes on healing and there is no fever. From 10 on it stops healing, brings a fever and gets worse
  by itself until it is cleaned or treated with antibiotics. It shows from 15 on, when any disinfectant still brings it back below 10.
- So a clean cut dressed within the hour heals in 9 to 10 hours, and a scratch needs nothing. A cut left open goes bad after 2 hours. A
  gash or a bite that is only dressed goes bad after about 12, when the dressing is dirty: cut it off, clean the wound, dress it again.
- The wound icon appears a step early, for a dirty dressing or a wound that does not close, and a message is given once when an infection shows.

The starting house has a dressing, disinfectant and blunt scissors in the kitchen; bathrooms often hold the first two.

## Dying with the infection

Whoever dies carrying it leaves no pile of belongings. An infected rises where they fell and holds everything
(`WorldState.Turned`); it never despawns, and the belongings drop where it dies. If it rose next to the respawn point it has wandered
at least 35 m off by the time the survivor wakes, and the game says in which direction.

## Drawing the icons without Unity

`dotnet run -c Release --project tools/dotnet/ArtPreview -- conditions <outdir>` writes `condition_sheet.png`.
