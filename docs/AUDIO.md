# Audio

Every sound is computed: there is not one recording in the repository. A recipe in the domain describes a sound, a worker thread renders it, and the presentation decides which sounds are heard, how loudly and through what.

```
Domain/Audio   SoundCatalogue (recipes) → SynthVoice (oscillators, noise, filters, resonances) → SoundBuffer
               rules: MixRules, Occlusion, VoicePick, RoomAcoustics, FootstepRules, InfectedVoiceRules, CaptionLine, AmbienceRules, TensionRules,
                      EngineSoundRules, TyreRules, RadioStations, Musician, Speech
Presentation   SoundBank (worker, clips) → AudioDirector (voices, buses, walls, room, pause) → AudioSource
               layers: SoundPlace, FootstepAudio, InfectedVoices, AmbienceDirector, MusicDirector, RadioPlayer, CarVoices
```

The domain part has no reference to Unity, so the tests and `ArtPreview` render and measure the same samples the game plays.

## Playing something
- `Audio.PlayAt(name, position, volume)`: a one-shot in the world. A name with several versions gives a different one each time.
- `Audio.Play2D(name, volume)`: in the player's ears, without distance or walls.
- `Audio.Hold(name, transform, offset, volume)` and `Audio.Drop(ref voice)`: a loop that follows something. Set `Wanted`, `Pitch`, `Muffle` and `Doppler` on the `SoundVoice`; it moves to `Wanted` by itself. Give it back in `OnDestroy`.
- `Audio.SetCaption(text, rank, goesOn)`: a caption (see *Captions*). Everything that tells of danger needs one. `Audio.Direction(position)` gives "behind", "to the left" and so on, `Audio.RankAt(position)` the rank of something that breaks or bursts there.

Never add an `AudioSource` of your own: it would miss the sliders, the walls, the pause and the limit on voices. An unknown name is an error in the log, once.

A noise the infected should hear is not a sound but `GameSession.EmitNoise`. The two belong together, but only the second changes the game. What gives the survivor away must be heard by the player as well: where the simulation decides the moment, it says so with an event (`SurvivorCoughs`), and the sound follows that and no clock of its own.

## Voices and buses
- 24 one-shots at once. When all are busy the least important gives way: first by `Priority` of the recipe, then the one heard least, then the oldest. Loops that are held come on top. `ProjectSettings/AudioManager.asset` allows 48 real voices.
- Seven buses (`SoundBus`), each with a slider in the settings: effects, voices, vehicles, ambience, music (the tension music), radio, interface. The master volume stays above them.
- **Ducking** (`MixRules`): a shot takes 6 dB off the ambience for 0.4 s, a blast 14 dB off nearly everything for 2 s, and speech on the radio 5 dB off the music and 2.5 dB off the ambience and the car. A blast within 12 m leaves the ears ringing.
- **Distance**: full volume up to a few metres, then as a real source loses it, fading to nothing at the recipe's `Reach`. Both the camera and the survivor's head count, whichever is nearer, so one's own steps are as loud as they are at the feet. Air takes the highs away first.
- **Walls** (`Occlusion`): up to four lines a frame look from the ear to the voices. Behind a wall a sound loses 8 dB and everything above 900 Hz.
- **Room** (`RoomAcoustics`): the reverberation follows from the size and finish of the room of the building's plan (Sabine's formula), from the houses around in a street, or from the wood or the mountains.
- **Pause**: everything but the interface fades out in 0.18 s and stops where it is.
- **Strategic view**: the ears stay with the survivor. Looking at a place from above lets nobody hear it.

## Computing the clips
`SoundBank` renders on one thread below normal priority. Short sounds are asked for at the start, the most common first; long beds, songs and speech when they are needed. The main thread copies at most 48,000 samples a frame. Clips computed on demand and engine loops are given back after 40 s without use. A one-shot that is not ready is not played late.

When the audio device is exchanged (headphones, a screen with speakers, `AudioSettings.Reset`), Unity ends every sound and empties every clip made in the game for good: an old clip takes neither `SetData` nor `Play` any more. `SoundBank.Renew` gives every sound a new clip and computes it again in the same order; loops that are held start again at once and are heard when their samples are there. While the system takes no sound at all (a locked screen), nothing is begun.

## What is there
| Bus | Clips |
|---|---|
| Effects | the mains going and coming back, a transformer that blows, a church bell, tapping and knocking on glass, a window and a curtain, blows by surface, swings by weight, shots by calibre with their tail, casings, blasts, doors, breaking glass and wood, building, bells and alarms, devices, machines, fire; steps on 13 grounds with 5 versions each, a wet layer and broken glass; gear, landing |
| Voices | five groans, breathing, snarls, growls, screams and blows of the infected, a crowd of them, the breath and the scream of a screamer, a bloated one that hisses and bursts, screams and panic of people, the survivor's pain, breath and cough |
| Vehicles | engines of four, six and one cylinder at 900, 2000, 3500 and 5200 rpm, each pulling and coasting; starter, failing starter, stalling; tyres rolling on asphalt, gravel, soft and wet ground; skids on hard and loose ground; wind, springs, crashes, horn, siren, car alarm, helicopter, train |
| Ambience | beds of the wood by day, meadow, night, marsh, mountains, dry country, surf, the living and the empty city, a room; wind, storm, rain in the open, on a roof and on a car; thunder; crows, dogs, owls, gulls, metal, shots and sirens far away |
| Music | four layers of tension that run together, two calm pieces |
| Radio | twelve songs in four styles, static, tuning, the two tones before news, speech |
| Interface | click, pick up, complete, level up, alert, warning |

`SoundCatalogue.All` is the list; the file names tell where a recipe stands (`.Effects`, `.Voices`, `.Ground`, `.Transit`, `.Ambience`, `.Music`).

## What decides what is heard
- **Steps** (`FootstepAudio`) fall when a foot of the figure touches the ground, on what lies there: the floor of the room's finish, the collider's material, or the strongest layer of the terrain. Crouching is quieter and the pack rattles with its weight. What the infected hear is decided elsewhere and does not change.
- **The infected** (`InfectedVoices`): the eight nearest have voices, each from where it stands and mostly with its own version. What they do is heard: breathing and groans while idle, growls while they search, snarls or, from a runner, screams while they chase. At most two begin within 0.3 s. From twelve within 80 m on, a murmur lies underneath. No sound is made up: a call always comes from one that is there.
- **Places** (`AmbienceRules`): at most three beds. Birds and crickets keep quiet for 20 s after a shot or with five infected within 40 m. A city hums only while people live in it. Shots and sirens far away are heard only while a district is alive or falling.
- **Tension** (`TensionRules`): the four layers come in with the danger the survivor can know of and leave slowly, with rests between. The slider at zero switches it off and changes nothing else.

One that crawls or lies on the ground (`ZombieSystem.LiesLow`) is heard from down there, and it drags itself along: it has no footsteps.

## Captions
There is one line, for three seconds at a time (`CaptionLine`). What is about to hurt the survivor comes first, then what is new, then what goes on.

| Rank | What it means | Once | Goes on |
|---|---|---|---|
| `Danger` | about to hurt the survivor, or has just let in what will | a screamer's breath and its scream; a body that swells or bursts within 8 m; glass or a door that gives way within 18 m; something climbing in; an explosion within 25 m | lunges at the survivor |
| `Threat` | after the survivor, or on its way | a group or a horde announced or heard far off; one of the survivor's people crying out | blows at a door or a window and the voices of those who strike them; a chase; calls to the others |
| `News` | new, but not after the survivor; or still looking for them | shots, screams, sirens, a helicopter, a transformer, the first stroke of a church bell, alarms, lightning close by, the power, a fire, a whistle; what breaks, bursts or explodes further off | infected that search, infected after somebody else, the horns and the crowds of a street in flight, the survivor's own cough |
| `Background` | asks for nothing | a generator that starts | infected that have noticed nobody, a car radio, thunder |

- A higher rank takes the line at once. Of two with the same rank the later one has it.
- Something new holds the line against lower ranks for its three seconds, so shots far off do not wipe out the breath of a screamer. A blow comes again and lets even an equal be read first.
- What sounds again and again is given a name (`goesOn`: "breach", "lunge", "chase", …), whatever its words are at the moment. It keeps standing while nothing else is to be told, but it holds nothing: after its first three seconds any news takes the line from it. It comes back when that could be read (1.5 s). So a minute of blows at a door does not hide the glass that breaks in the next room, nor a stream of news the fight one is in. Not told for ten seconds, it is new again.
- `SetCaption` returns false when something that matters more stands there. What is said only once in a while (a voice, a horde, a radio, a bell) is then said the next time it sounds.
- A caption tells the truth about whom it concerns. An infected that strikes at a window is not lunging at anybody, and one that hunts a passer-by has not "seen you". What is too far away to be heard has no caption (`SoundCatalogue.Carries`).

`CaptionLineTests` holds these rules.

## Vehicles
`CarVoices` holds the loops of one vehicle. At the wheel the engine is four of them, two speeds on either side of the true one, each pulling and coasting. Other running engines are one idling loop, and the six nearest cars of the traffic have one each.

Rpm, load and slip come through one small interface:
```csharp
public interface IVehicleSound { float Rpm; float IdleRpm; float RedlineRpm; float Load; float Slip; }   // all read-only
```
`VehicleView.Heard` gives the gearbox the vehicle drives with (`Drivetrain`): its rpm, idle and red line, the foot on the pedal (none while it changes gear) and the slip of the tyres. The horn and the alarm are held loops like the engine.

`TyreMarks` draws rubber on dry asphalt and ruts in loose ground: one mesh of 640 pieces, the oldest used again, gone after 90 s. They darken the picture under them, so they need no light. Dust rises from loose dry ground and pale smoke from a full skid (`TyreDust`): 192 puffs in one mesh, each written once when it is thrown up; `TyreDust.shader` lets it drift, grow and thin out. Along a hard road only a braked wheel squeals and marks (`TyreRules.Slip`): under a full pedal the wheel colliders let go there long before a real tyre would.

## The radio
**T** in a car turns the knob: off, then each station. *Next station* in the backpack does the same for a carried radio, which only its owner hears. A television plays the emergency station.

| Station | What it sends |
|---|---|
| 87.9 County Emergency | the bulletins of the outbreak, the forecast, instructions; it has its own power |
| 94.2 Kessel FM | songs and a presenter; from Crown Hill, silent once its mains fail |
| 101.5 Harbour Talk | talk about what is happening; from Kesselmouth, likewise |
| 106.8 The Quiet Hour | a survivor who begins to speak in the evenings, 30 hours after the city has fallen |

A programme is a function of the time, the seed and the state of the coast (`RadioStations.Playing`). Switched off and on again, or after loading, it is where it would have been. Presenters leave two hours before their district falls and the machine plays on. The voice is a synthesised murmur with the rhythm of the words, not speech one can understand, so with captions on the words stand on the panel, those of a television too. For a parked car a caption says that its radio talks or plays music.

With the engine off the radio uses the battery (1.1 points a game hour) and stops at 3 %. The infected hear it at 14 m. Which station a car or the survivor's radio is on is saved.

## Checking sounds without hearing them
```
dotnet run -c Release --project tools/dotnet/ArtPreview -- audio <outdir> [sheets | names…]
```
writes a WAV of every sound and `audio.txt` with what was measured: peak, DC offset, loudness (ITU-R BS.1770), A-weighted spectral centroid, attack, fall, flatness, and for loops the step at the seam. `sheets` draws spectrograms. Every recipe carries a `SoundShape`: the range its centroid, attack and fall must lie in. `AudioSynthTests` renders all of them and fails outside it.

These ranges are typical values written down by hand for each kind of sound. They are not measurements of recordings, and a sound inside its range can still sound wrong. Only ears decide that.

The tour scene `sound` (`tools/run-unity-checks.sh scene sound`) drives each case in the built game and checks which voices play, on which bus and with which caption. On a machine that takes no sound (macOS stops it while the screen is locked) the scene says so and judges nothing.
