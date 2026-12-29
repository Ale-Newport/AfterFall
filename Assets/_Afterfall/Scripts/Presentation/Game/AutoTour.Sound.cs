using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Audio;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;
using UnityEngine.UIElements;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Scene <c>sound</c> (<c>-afterfall-tour-scene sound</c>): nobody listens to a tour, so it asks the director what sounds.
    /// The street and its beds, steps, a room and what its walls hold back, the infected and the music of danger, a shot that
    /// makes the rest give way, the pause and the strategic view; then a car on a country road: engine, tyres, marks, dust, the
    /// siren and every station of the radio.
    /// </summary>
    public sealed partial class AutoTour
    {
        /// <summary>The right side of a straight and level road between the fields east of Northbridge.</summary>
        private static readonly Vec3 SoundRoad = new Vec3(3607.3f, 0f, 8239.5f);

        private static readonly Vector3 SoundWay = new Vector3(293.3f, 0f, 285.6f).normalized;

        partial void RegisterSoundScenes()
        {
            _scenes["sound"] = SoundScene;
            _scenes["sound_car"] = SoundCarScene;
        }

        /// <summary>The part at the wheel alone: tyre marks, smoke and dust can be judged where the machine takes no sound.</summary>
        private IEnumerator SoundCarScene(GameController gc)
        {
            if (!gc.Session.World.Settings.HasNorthbridge()) yield break;
            SteadyBody(gc);
            RemoveZombies(gc);
            SkipTo(gc, 11.0);
            gc.Session.Weather.Hold(WeatherKind.Clear);
            try
            {
                yield return SoundCar(gc);
            }
            finally
            {
                gc.ScriptedDriving = null;
                Film(gc, false);
                if (gc.Player.Vehicle != null) gc.ExitVehicle(true);
            }
        }

        /// <summary>Everything that sounded since it was last emptied: the loudest each clip was, on which bus.</summary>
        private readonly Dictionary<string, (SoundBus Bus, float Loud)> _heard = new Dictionary<string, (SoundBus, float)>(StringComparer.Ordinal);

        private readonly List<string> _captions = new List<string>();
        private int _mostVoices;

        private void Hearken(GameController gc)
        {
            int n = 0;
            foreach (SoundVoice v in gc.Audio.Voices)
            {
                n++;
                if (!_heard.TryGetValue(v.Clip, out (SoundBus Bus, float Loud) was) || v.Audible > was.Loud) _heard[v.Clip] = (v.Bus, v.Audible);
            }
            _mostVoices = Mathf.Max(_mostVoices, n);
            if (Time.unscaledTime < gc.Audio.CaptionUntil && gc.Audio.Caption.Length > 0 && (_captions.Count == 0 || _captions[_captions.Count - 1] != gc.Audio.Caption)) _captions.Add(gc.Audio.Caption);
        }

        private IEnumerator HearkenFor(GameController gc, float seconds, Func<bool> done = null)
        {
            float end = Time.realtimeSinceStartup + P(seconds);
            while (Time.realtimeSinceStartup < end && !(done?.Invoke() ?? false))
            {
                Hearken(gc);
                yield return null;
            }
        }

        /// <summary>The largest sample of what goes to the machine now: what is really heard, not what should be.</summary>
        private static float Loudest()
        {
            float most = 0f;
            AudioListener.GetOutputData(Output, 0);
            foreach (float x in Output) most = Mathf.Max(most, Mathf.Abs(x));
            return most;
        }

        private static readonly float[] Output = new float[1024];

        private void Forget()
        {
            _heard.Clear();
            _captions.Clear();
            _mostVoices = 0;
        }

        /// <summary>Whether something beginning so was heard, on that bus and audibly.</summary>
        private bool Was(string clip, SoundBus bus) => _heard.Any(h => h.Key.StartsWith(clip, StringComparison.Ordinal) && h.Value.Bus == bus && h.Value.Loud > 0.002f);

        private string Heard() => string.Join(", ", _heard.OrderByDescending(h => h.Value.Loud).Take(14).Select(h => $"{h.Key} {h.Value.Loud:0.00}"));

        private IEnumerator SoundScene(GameController gc)
        {
            GameSession s = gc.Session;
            if (!s.World.Settings.HasNorthbridge())
            {
                Line("FAIL: the sound scene needs the coast world");
                yield break;
            }
            yield return Until(() => gc.Audio.StandsStill, 3.5f);
            if (gc.Audio.StandsStill)
            {
                Line("FAIL: nothing about sound was judged: this machine takes none now (is its screen locked?)");
                yield break;
            }
            SteadyBody(gc);
            RemoveZombies(gc);
            SkipTo(gc, 11.0);
            s.Weather.Hold(WeatherKind.Clear);
            bool captions = gc.Settings.Captions;
            gc.Settings.Captions = true;
            try
            {
                yield return SoundStock(gc);
                yield return SoundStreet(gc);
                yield return SoundRoom(gc);
                yield return SoundInfected(gc);
                yield return SoundShot(gc);
                yield return SoundStops(gc);
                yield return SoundSettingsPage(gc);
                yield return SoundCar(gc);
            }
            finally
            {
                gc.Settings.Captions = captions;
                gc.ScriptedDriving = null;
                gc.Player.SetScriptedMove(Vector2.zero, false);
                Film(gc, false);
                if (gc.Player.Vehicle != null) gc.ExitVehicle(true);
                RemoveZombies(gc);
                s.Weather.Hold(WeatherKind.Clear);
            }
        }

        private IEnumerator SoundStock(GameController gc)
        {
            float began = Time.realtimeSinceStartup;
            yield return Until(() => SoundBank.Waiting == 0, 60f);
            Check(SoundBank.Waiting == 0 && SoundBank.Megabytes > 5f && SoundBank.Megabytes < 140f, $"Every short sound is computed ({Time.realtimeSinceStartup - began:0.0} s into the scene): {SoundBank.Megabytes:0} MB held, {SoundBank.Waiting} waiting, {SoundBank.WorstCopyMs:0.00} ms the longest copy in one frame");
        }

        // ------------------------------------------------------------------ the street and a room

        private IEnumerator SoundStreet(GameController gc)
        {
            GameSession s = gc.Session;
            yield return gc.TeleportTo(Avenue(s, 3, 14f, 10f).ToUnity(), "the avenue", false, P(60f));
            yield return Until(() => gc.NavReady && !gc.NavBaking, 40f);
            RemoveZombies(gc);
            Forget();
            yield return HearkenFor(gc, 6f, () => gc.Fleet.EnginesHeard > 0 && _heard.Keys.Any(k => k.StartsWith("bed_", StringComparison.Ordinal)));
            yield return HearkenFor(gc, 3f);
            Check(Was("bed_", SoundBus.Ambience), $"The street has its beds: {string.Join(", ", gc.Audio.Ambience.Beds.Where(b => b != null).Select(b => $"{b.Clip} {b.Volume:0.00}"))} (city {gc.Audio.Place.Scene.City:0.00}, life {gc.Audio.Place.Scene.Life:0.00})");
            Check(gc.Fleet.EnginesHeard > 0 && Was("loop_engine", SoundBus.Vehicles), $"Passing cars are heard: {gc.Fleet.EnginesHeard} engines");
            int ears = FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Count(l => l.enabled);
            Check(ears == 1, $"One pair of ears ({ears})");

            Forget();
            int before = gc.Audio.StepSounds.Steps;
            gc.Player.SetScriptedMove(Vector2.up, false);
            yield return HearkenFor(gc, 3f);
            gc.Player.SetScriptedMove(Vector2.zero, false);
            int steps = gc.Audio.StepSounds.Steps - before;
            Check(steps >= 4 && Was("step_", SoundBus.Effects), $"Walking: {steps} steps on {gc.Audio.StepSounds.Last} ({string.Join(", ", _heard.Keys.Where(k => k.StartsWith("step", StringComparison.Ordinal)))})");
            Line($"In the street the reverberation is {gc.Audio.Room.Level:0} dB for {gc.Audio.Room.Decay:0.0} s; sounds cost {gc.Audio.FrameMs:0.000} ms a frame, {_mostVoices} voices at most");
        }

        private IEnumerator SoundRoom(GameController gc)
        {
            GameSession s = gc.Session;
            Acoustics street = gc.Audio.Room;
            Vec3 me = gc.Player.transform.position.ToSim();
            PlacedPlan house = null;
            PlanRoom room = null;
            foreach (PlacedPlan p in s.World.Layout.Plans.OrderBy(p => Vec3.DistanceXZ(p.Origin, me)))
            {
                room = p.Plan.Rooms.Where(r => r.Floor == 0 && r.X1 - r.X0 > 3f && r.Z1 - r.Z0 > 3f).OrderByDescending(r => (r.X1 - r.X0) * (r.Z1 - r.Z0)).FirstOrDefault();
                house = p;
                if (room != null) break;
            }
            if (room == null)
            {
                Line("FAIL: no room near the avenue");
                yield break;
            }
            yield return gc.TeleportTo(house.ToWorld((room.X0 + room.X1) * 0.5f, (room.Z0 + room.Z1) * 0.5f, 0).ToUnity() + Vector3.up * 0.1f, "a room", false, P(60f));
            yield return Seconds(3f);
            Check(gc.Audio.Place.Room != null, $"Inside: {gc.Audio.Place.Room?.Name} of {house.Plan.Name}, {gc.Audio.Place.Room?.Finish}");
            Acoustics here = gc.Audio.Room;
            Check(Mathf.Abs(here.Decay - street.Decay) > 0.05f || Mathf.Abs(here.Level - street.Level) > 2f, $"The room answers in its own way: {here.Level:0} dB for {here.Decay:0.00} s (the street {street.Level:0} dB, {street.Decay:0.00} s)");

            // The same alarm in the room and in the street behind the wall.
            var bell = new GameObject("Tour's bell").transform;
            bell.position = gc.Player.transform.position + Vector3.up * 1.4f + gc.Player.transform.forward * 1.5f;
            SoundVoice ring = gc.Audio.Hold("loop_alarm", bell, Vector3.zero, 1f);
            yield return Seconds(1f);
            float open = ring.Audible, blocked = ring.Blocked;
            Vector3 mid = house.Origin.ToUnity();
            bell.position = mid + (gc.Player.transform.position - mid).normalized * (Mathf.Max(house.Plan.Width, house.Plan.Depth) * 0.5f + 7f) + Vector3.up * 1.4f;
            yield return Seconds(1.5f);
            Check(ring.Blocked > 0.4f && ring.Blocked > blocked, $"A wall holds an alarm back: in the room {open:0.00} (blocked {blocked:0.0}), {Vector3.Distance(bell.position, gc.Audio.Ear):0} m away outside {ring.Audible:0.00} (blocked {ring.Blocked:0.0}, cut at {(ring.Filter.enabled ? ring.Filter.cutoffFrequency : 22000f):0} Hz)");
            gc.Audio.Drop(ref ring);
            Destroy(bell.gameObject);

            Forget();
            gc.Player.SetScriptedMove(Vector2.up, false);
            yield return HearkenFor(gc, 1.2f);
            gc.Player.SetScriptedMove(Vector2.zero, false);
            Check(Was("step_", SoundBus.Effects), $"Steps on the floor of the room: {gc.Audio.StepSounds.Last}");
        }

        // ------------------------------------------------------------------ danger

        /// <summary>The nearest one who stands in the street, from the side and from the height of a knee: the soles on the ground, and the shadow from the shoes on.</summary>
        private IEnumerator SoundFeet(GameController gc)
        {
            Vector3 here = gc.Player.transform.position;
            List<SkinnedMeshRenderer> bodies = FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)
                .Where(r => r.enabled && r.sharedMesh != null && !r.transform.IsChildOf(gc.Player.transform) && Flat(r.bounds.center - here).magnitude > 2f && Flat(r.bounds.center - here).magnitude < 20f)
                .OrderBy(r => Flat(r.bounds.center - here).magnitude).ToList();
            if (bodies.Count == 0)
            {
                Line("Nobody stands within 20 m to look at the feet of");
                yield break;
            }
            Vector3 at = bodies[0].bounds.center, sole = Vector3.up * float.MaxValue;
            var shape = new Mesh();
            var points = new List<Vector3>();
            foreach (SkinnedMeshRenderer r in bodies.Where(r => Flat(r.bounds.center - at).magnitude < 0.5f))
            {
                r.BakeMesh(shape, true);
                shape.GetVertices(points);
                foreach (Vector3 v in points)
                {
                    Vector3 p = r.transform.TransformPoint(v);
                    if (p.y < sole.y) sole = p;
                }
            }
            Destroy(shape);
            float floor = Physics.Raycast(sole + Vector3.up * 0.6f, Vector3.down, out RaycastHit hit, 2f, Layers.Mask(Layers.Terrain, Layers.Structure, Layers.Prop), QueryTriggerInteraction.Ignore) ? hit.point.y : gc.GroundHeight(sole);
            Check(Mathf.Abs(sole.y - floor) < 0.04f, $"The soles of the nearest stander are {(sole.y - floor) * 100f:0.0} cm over what they stand on");
            // Across the way the shadow falls, from the side with nothing in between.
            Vector3 feet = new Vector3(at.x, floor + 0.3f, at.z), side = Vector3.Cross(Vector3.up, RenderSettings.sun != null ? Flat(RenderSettings.sun.transform.forward).normalized : Vector3.forward);
            if (Physics.Raycast(feet, side, 2.8f, ~0, QueryTriggerInteraction.Ignore)) side = -side;
            Film(gc, true);
            PlaceCamera(gc, feet + side * 2.4f + Vector3.up * 0.25f, feet, 50f);
            yield return Still("sound_01b_feet_and_shadow");
            Film(gc, false);
        }

        private IEnumerator SoundInfected(GameController gc)
        {
            GameSession s = gc.Session;
            yield return gc.TeleportTo(Avenue(s, 3, 14f, 10f).ToUnity(), "the avenue", false, P(60f));
            yield return Seconds(1f);
            RemoveZombies(gc);
            Vector3 ahead = Flat(Avenue(s, 1, 40f, 0f).ToUnity() - gc.Player.transform.position).normalized, right = Vector3.Cross(Vector3.up, ahead);
            gc.CameraRig.Look(Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg, 10f);
            yield return Seconds(0.5f);
            Forget();
            // Behind the back, looking the other way and too far to have noticed anybody.
            var near = new List<ZombieState>();
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = gc.Player.transform.position - ahead * (13f + i) + right * (i * 2f - 3f);
                ZombieState z = s.Zombies.Spawn(Ground(gc, p).ToSim(), "wanderer", s.Rng);
                z.Yaw = Mathf.Atan2(-ahead.x, -ahead.z) * Mathf.Rad2Deg;
                z.IdleTimer = 1000f;
                near.Add(z);
            }
            yield return HearkenFor(gc, 20f, () => _captions.Any(c => c.Contains("behind")));
            string voices = string.Join(", ", _heard.Where(h => h.Value.Bus == SoundBus.Voices).Select(h => h.Key));
            Check(Was("groan", SoundBus.Voices) || Was("infected_", SoundBus.Voices), $"Infected behind the back are heard: {voices}");
            Check(_captions.Any(c => c.Contains("behind")), $"The captions say where: {string.Join(" ", _captions)}");
            yield return Capture("sound_01_caption_behind");
            yield return SoundFeet(gc);

            // They come.
            Forget();
            s.EmitNoise(gc.Player.transform.position.ToSim(), 30f, "shout");
            float health = s.Player.Vitals.Health;
            yield return HearkenFor(gc, 25f, () =>
            {
                s.Player.Vitals.Health = Mathf.Max(s.Player.Vitals.Health, 70f);
                return gc.Audio.MusicLayers.Tension > 0.5f && Was("zombie_attack", SoundBus.Voices);
            });
            Check(gc.Audio.MusicLayers.Tension > 0.3f && gc.Audio.MusicLayers.Layer(0) > 0.05f,
                $"The music rises with the danger: tension {gc.Audio.MusicLayers.Tension:0.00}, layers {string.Join(" ", Enumerable.Range(0, 4).Select(i => gc.Audio.MusicLayers.Layer(i).ToString("0.00")))}, {gc.Audio.Infected.Close} close: " +
                string.Join(", ", near.Select(z => $"{z.Mode} at {Vec3.DistanceXZ(z.Position, s.Player.Position):0} m{(StealthRules.HuntsAnother(z) ? " after somebody else" : "")}")));
            Check(Was("infected_", SoundBus.Voices) || Was("zombie_attack", SoundBus.Voices), $"They growl and strike: {Heard()}");
            yield return Capture("sound_02_attack");
            Check(gc.Audio.Dropped < 40, $"{gc.Audio.Dropped} sounds found no voice, {_mostVoices} at once at most");
            RemoveZombies(gc);
            s.Player.Vitals.Wounds.Clear();
            s.Player.Vitals.Health = Mathf.Max(health, 60f);

            // A crowd, for the cost.
            yield return gc.TeleportTo(Avenue(s, 1, 0f, 0f).ToUnity(), "the head of the avenue", false, P(60f));
            RemoveZombies(gc);
            List<ZombieState> crowd = Crowd(gc, 40);
            yield return WaitForBodies(gc);
            Forget();
            int calls = gc.Audio.Infected.Calls;
            float worst = 0f;
            yield return HearkenFor(gc, 8f, () =>
            {
                Chase(gc, crowd);
                worst = Mathf.Max(worst, gc.Audio.FrameMs);
                return false;
            });
            Check(_mostVoices <= 48 && worst < 0.6f && Was("loop_horde", SoundBus.Voices) && gc.Audio.Infected.Calls > calls,
                $"{crowd.Count} infected come down the avenue: {gc.Audio.Infected.Calls - calls} calls in 8 s, {_mostVoices} voices at most, sounds cost {worst:0.000} ms a frame at worst; {Heard()}");
            RemoveZombies(gc);
            s.Player.Vitals.Wounds.Clear();
            s.Player.Vitals.Health = 100f;
        }

        private IEnumerator SoundShot(GameController gc)
        {
            yield return Seconds(4f);
            Forget();
            float quiet = gc.Audio.BusGain(SoundBus.Ambience), least = quiet;
            gc.Audio.Shot(gc.Session.Content.Items.Get("pistol"), gc.Player.transform.position + Vector3.up * 1.4f + gc.Player.transform.forward);
            yield return HearkenFor(gc, 1f, () =>
            {
                least = Mathf.Min(least, gc.Audio.BusGain(SoundBus.Ambience));
                return false;
            });
            Check(Was("gunshot_pistol", SoundBus.Effects) && least < quiet * 0.8f, $"A pistol: {Heard()}; the beds give way from {quiet:0.00} to {least:0.00}");
        }

        // ------------------------------------------------------------------ pause, strategic view, settings

        private IEnumerator SoundStops(GameController gc)
        {
            gc.Ui.OpenPause();
            yield return Seconds(1f);
            bool stopped = AudioListener.pause;
            gc.Ui.CloseWindow();
            yield return Seconds(0.6f);
            Check(stopped && !AudioListener.pause, $"The pause holds every sound ({stopped}) and lets it go on ({!AudioListener.pause})");

            // Headphones are plugged in: what lasts goes on, and what comes next is heard.
            // A car that has driven off or music that has calmed down is given back meanwhile: only what is still kept counts.
            SoundVoice[] lasting = gc.Audio.Voices.Where(v => v.Held && v.Source.loop).ToArray();
            int renewals = gc.Audio.Renewals;
            AudioSettings.Reset(AudioSettings.GetConfiguration());
            float began = Time.realtimeSinceStartup;
            yield return Seconds(1f);
            int kept = lasting.Count(v => v.Held), still = lasting.Count(v => v.Held && v.Playing);
            Check(gc.Audio.Renewals > renewals && still == kept && kept > 0, $"Another audio device: {still} of {kept} loops go on, {lasting.Length - kept} were no longer needed");
            float step = -1f, loud = 0f;
            yield return Until(() =>
            {
                if (step < 0f && SoundBank.IsReady("step_concrete0")) step = Time.realtimeSinceStartup - began;
                loud = Mathf.Max(loud, Loudest());
                return SoundBank.Waiting == 0 && loud > 0.001f;
            }, 60f);
            Check(SoundBank.Waiting == 0 && step >= 0f && loud > 0.001f,
                $"Every sound is computed again {Time.realtimeSinceStartup - began:0.0} s after the exchange, steps after {step:0.0} s, and the new device gives {loud:0.000} at most ({SoundBank.Waiting} waiting)");

            gc.SetTactical(true);
            gc.CameraRig.Tactical.Focus(gc.Player.transform.position + new Vector3(120f, 0f, 40f), 0f);
            yield return Seconds(1.5f);
            int ears = FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Count(l => l.enabled);
            float away = Vector3.Distance(gc.Audio.Ear, gc.Player.transform.position);
            gc.SetTactical(false);
            yield return Seconds(1f);
            int back = FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Count(l => l.enabled);
            Check(ears == 1 && back == 1 && away < 3f, $"From above one still hears with the survivor's ears ({away:0.0} m from them, {ears} listener, {back} afterwards)");
        }

        private IEnumerator SoundSettingsPage(GameController gc)
        {
            float was = gc.Settings.AmbienceVolume;
            gc.Settings.AmbienceVolume = 0f;
            yield return Seconds(0.3f);
            float off = gc.Audio.BusGain(SoundBus.Ambience), other = gc.Audio.BusGain(SoundBus.Effects);
            gc.Settings.AmbienceVolume = was;
            Check(off <= 0f && other > 0f, $"A slider at zero silences its own bus only (surroundings {off:0.00}, effects {other:0.00})");
            gc.Ui.OpenSettings();
            yield return Seconds(0.4f);
            VisualElement root = gc.Ui.CurrentWindow.Root;
            Slider first = root.Query<Slider>().Where(x => x.label.StartsWith("Tension music", StringComparison.Ordinal)).First();
            Check(first != null, "The settings have a slider for the music");
            if (first != null) root.Q<ScrollView>().ScrollTo(first);
            yield return Seconds(0.3f);
            yield return Capture("sound_03_settings");
            gc.Ui.CloseWindow();
            yield return Seconds(0.3f);
        }

        // ------------------------------------------------------------------ at the wheel

        private static Vector3 SoundLane(GameController gc, float along, float aside = 0f)
        {
            Vector3 right = new Vector3(SoundWay.z, 0f, -SoundWay.x), p = SoundRoad.ToUnity() + SoundWay * along + right * aside;
            return Ground(gc, p);
        }

        /// <summary>Whether a car can drive along a line beside the road: no wreck, tree or boulder stands on it.</summary>
        private static bool SoundLaneFree(GameController gc, float from, float aside, float metres)
        {
            Quaternion along = Quaternion.LookRotation(SoundWay);
            for (float on = 0f; on <= metres; on += 2.5f)
            {
                Vector3 p = SoundLane(gc, from + on, aside) + Vector3.up * 1.1f;
                foreach (Collider c in Physics.OverlapBox(p, new Vector3(1.3f, 0.6f, 1.3f), along, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (c is TerrainCollider || c.GetComponentInParent<PlayerCharacter>() != null) continue;
                    if (gc.Player.Vehicle != null && c.transform.IsChildOf(gc.Player.Vehicle.transform)) continue;
                    return false;
                }
            }
            return true;
        }

        private static void SoundSteer(GameController gc, VehicleView car, float kmh, float aside = 0f)
        {
            float along = Vector3.Dot(car.transform.position - SoundRoad.ToUnity(), SoundWay);
            Vector3 to = Flat(SoundLane(gc, along + 9f + car.Speed * 0.7f, aside) - car.transform.position);
            float angle = Vector3.SignedAngle(Flat(car.transform.forward), to, Vector3.up), over = car.ForwardSpeed * 3.6f - kmh;
            gc.ScriptedDriving = new Vector3(Mathf.Clamp(angle / 22f, -1f, 1f), over > 6f ? -0.5f : Mathf.Clamp(-over / 10f, 0f, 1f), 0f);
        }

        private IEnumerator SoundCar(GameController gc)
        {
            GameSession s = gc.Session;
            float loading = Time.realtimeSinceStartup;
            Vec3 there = SoundLane(gc, 2f, 1.6f).ToSim();
            yield return gc.TeleportTo(s.World.Layout.Ground(there.X, there.Z).ToUnity(), "a country road", false, P(90f));
            yield return Until(() => gc.IsWorldReadyAt(gc.Player.transform.position) && gc.NavReady && !gc.NavBaking, 40f);
            _sceneEnd += Time.realtimeSinceStartup - loading;
            RemoveZombies(gc);
            Forget();
            yield return HearkenFor(gc, 4f);
            Check(Was("bed_", SoundBus.Ambience), $"Between the fields: {string.Join(", ", gc.Audio.Ambience.Beds.Where(b => b != null).Select(b => $"{b.Clip} {b.Volume:0.00}"))}");

            VehicleDefinition def = s.Content.Vehicle("sedan");
            VehicleState v = VehicleService.Create(s.World, s.Content, def, SoundLane(gc, 6f).ToSim(), Mathf.Atan2(SoundWay.x, SoundWay.z) * Mathf.Rad2Deg);
            v.Fuel = def.FuelCapacity;
            v.Body = v.Engine = v.Tyres = v.Battery = 100f;
            v.KeyInIgnition = true;
            v.Locked = false;
            s.World.AddVehicle(v);
            VehicleView car = null;
            yield return Until(() => (car = gc.Sync.VehicleViewOf(v.Id)) != null, 10f);
            if (car == null)
            {
                Line("FAIL: no car stands on the road");
                yield break;
            }
            yield return Seconds(1f);
            StandAndLook(gc, Ground(gc, car.transform.position - car.transform.right * 2.2f), car.transform.position);
            yield return Seconds(0.6f);
            Forget();
            gc.EnterVehicle(car);
            yield return UntilSeated(gc);
            if (gc.Player.Vehicle != car)
            {
                Line("FAIL: nobody at the wheel");
                yield break;
            }
            s.Vehicles.ToggleEngine();
            yield return HearkenFor(gc, 6f, () => car.Voices != null && car.Voices.Detailed && Was("engine_start", SoundBus.Vehicles));
            yield return HearkenFor(gc, 1f);
            Check(Was("engine_start", SoundBus.Vehicles) && car.EngineAudible && car.Voices.Detailed, $"The engine starts and idles at {car.Heard.Rpm:0} rpm: {Heard()}");

            // Up through the gears.
            Forget();
            float top = 0f, slid = 0f, loudest = 0f;
            string how = "";
            yield return HearkenFor(gc, 25f, () =>
            {
                SoundSteer(gc, car, 75f);
                top = Mathf.Max(top, car.Heard.Rpm);
                if (car.Voices.Skid > 0.2f) slid += Time.deltaTime;
                if (car.Voices.Skid > loudest)
                {
                    loudest = car.Voices.Skid;
                    how = $" (loudest {loudest:0.00} at {car.Speed * 3.6f:0} km/h, slip {car.Heard.Slip:0.00}, {car.SlipParts}, wheel {gc.ScriptedDriving?.x:0.00}, pedal {gc.ScriptedDriving?.y:0.00})";
                }
                return car.ForwardSpeed * 3.6f >= 68f;
            });
            Check(top > 2500f && Was("loop_engine_four_3500", SoundBus.Vehicles) && Was("loop_roll_", SoundBus.Vehicles) && Was("loop_air", SoundBus.Vehicles),
                $"At {car.Speed * 3.6f:0} km/h, {top:0} rpm at most: {Heard()}; under the tyres {car.Voices.Under}");
            Check(slid < 0.5f, $"Driving off in a straight line the tyres squeal for {slid:0.0} s{how}");
            Line($"At the wheel sounds cost {gc.Audio.FrameMs:0.000} ms a frame, {_mostVoices} voices at most");

            // The handbrake: squeal, rubber, smoke.
            Forget();
            int laid = gc.Tyres.Laid;
            float turn = Time.time + 1.3f;
            yield return HearkenFor(gc, 6f, () =>
            {
                gc.ScriptedDriving = new Vector3(-1f, 0f, 1f);
                return Time.time > turn || car.Speed < 1f;
            });
            yield return SoundPicture(gc, "sound_04_skid_smoke", car, new Vector3(5f, 2.2f, -8f), new Vector3(0f, 0.3f, -1f));
            turn = Time.time + 0.9f;
            yield return HearkenFor(gc, 6f, () => Time.time > turn || car.Speed < 1f);
            Check(Was("loop_skid", SoundBus.Vehicles) && gc.Tyres.Laid - laid > 12, $"The handbrake: {gc.Tyres.Laid - laid} pieces of rubber on {car.Voices.Under}, {gc.Tyres.Puffs} puffs, {Heard()}");
            gc.ScriptedDriving = new Vector3(0f, 0f, 1f);
            yield return Until(() => car.Speed < 0.4f, 8f);
            yield return SoundPicture(gc, "sound_04_tyre_marks", car, new Vector3(4.6f, 3.4f, 7.5f), new Vector3(0f, 0f, -1f));

            yield return SoundStations(gc, car);

            // Along the verge: dust. The gravel comes and goes beside this road: the line with the most of it over the next stretch.
            float verges = 0f, here = Vector3.Dot(car.transform.position - SoundRoad.ToUnity(), SoundWay);
            int most = 0;
            for (float a = -9f; a <= 9f; a += 0.5f)
            {
                // Wrecks stand on the verge here and there: only a line one can drive along counts.
                if (Mathf.Abs(a) < 2f || !SoundLaneFree(gc, here + 6f, a, 190f)) continue;
                int loose = 0;
                for (float on = 30f; on <= 190f; on += 5f)
                {
                    Ground g = gc.Audio.Place.GroundOf(SoundLane(gc, here + on, a), null);
                    if (g == Afterfall.Domain.Audio.Ground.Gravel || g == Afterfall.Domain.Audio.Ground.Dirt) loose++;
                }
                if (loose <= most) continue;
                most = loose;
                verges = a;
            }
            Forget();
            int thrown = gc.Tyres.Puffs;
            float verge = 0f;
            yield return HearkenFor(gc, 20f, () =>
            {
                SoundSteer(gc, car, 48f, verges);
                if ((car.Voices.Under == Afterfall.Domain.Audio.Ground.Gravel || car.Voices.Under == Afterfall.Domain.Audio.Ground.Dirt) && car.Speed > 9f) verge += Time.deltaTime;
                return verge > 1.4f;
            });
            yield return SoundPicture(gc, "sound_09_verge_dust", car, new Vector3(5.5f, 2.4f, -10f), new Vector3(0f, 0.6f, -3f));
            yield return DustCost(gc, car);
            Check(gc.Tyres.Puffs - thrown > 10, $"The verge ({verges:0.0} m from the middle of the road, loose at {most} of 33 places) at {car.Speed * 3.6f:0} km/h on {car.Voices.Under}: {gc.Tyres.Puffs - thrown} puffs of dust");

            // Over the field: ruts, dust, the springs.
            float off = 8f, from = Vector3.Dot(car.transform.position - SoundRoad.ToUnity(), SoundWay) + 6f;
            foreach (float a in new[] { 8f, -8f, 10f, -10f, 12f, -12f })
            {
                if (!SoundLaneFree(gc, from, a, 90f)) continue;
                off = a;
                break;
            }
            Forget();
            laid = gc.Tyres.Laid;
            int puffs = gc.Tyres.Puffs;
            float field = 0f;
            yield return HearkenFor(gc, 14f, () =>
            {
                SoundSteer(gc, car, 42f, off);
                if (FootstepRules.Loose(car.Voices.Under) && car.Speed > 6f) field += Time.deltaTime;
                return field > 2.5f;
            });
            yield return SoundPicture(gc, "sound_08_off_the_road", car, new Vector3(4.2f, 2.8f, -7.5f), new Vector3(0f, 0.2f, 0f));
            Check(gc.Tyres.Laid - laid > 12 && FootstepRules.Loose(car.Voices.Under), $"Off the road: {car.Voices.Under} at {car.Speed * 3.6f:0} km/h, {gc.Tyres.Laid - laid} pieces of track, {gc.Tyres.Puffs - puffs} puffs of dust, {Heard()}");
            gc.ScriptedDriving = new Vector3(0f, 0f, 1f);
            yield return Until(() => car.Speed < 0.4f, 8f);

            // The siren, then silence.
            Forget();
            v.Fitted[VehicleFitRules.Lightbar] = "lightbar";
            v.LightbarOn = true;
            yield return HearkenFor(gc, 1.5f);
            bool wails = car.SirenAudible && Was("loop_siren", SoundBus.Vehicles);
            v.LightbarOn = false;
            s.Vehicles.ToggleEngine();
            yield return HearkenFor(gc, 1.5f);
            Check(wails && !car.SirenAudible && !car.EngineAudible && Was("engine_stop", SoundBus.Vehicles), $"The light bar's siren wails ({wails}); with the bar and the engine off the car is silent");
            gc.ScriptedDriving = null;
            gc.ExitVehicle(true);
            yield return Seconds(0.8f);
            s.World.RemoveVehicle(v.Id);
            yield return Seconds(0.6f);
            Check(!gc.Audio.Voices.Any(x => x.Clip.StartsWith("loop_engine_", StringComparison.Ordinal)), "The car is gone, and so are its loops");
            Line($"The audio engine was begun anew {gc.Audio.Renewals} times, {gc.Audio.Overdue} sounds did not end by themselves");
        }

        private IEnumerator SoundStations(GameController gc, VehicleView car)
        {
            RadioPlayer radio = gc.Audio.Radio;
            var words = new List<string>();
            int pictures = 0;
            for (int i = 0; i < RadioStations.All.Length; i++)
            {
                Forget();
                gc.TuneCarRadio();
                float tuned = Time.unscaledTime;
                yield return HearkenFor(gc, 40f, () => radio.Item.Content == RadioContent.Static
                    ? Time.unscaledTime > tuned + 2f
                    : radio.Clip.Length > 0 && (radio.Item.Content == RadioContent.Speech || radio.Item.Content == RadioContent.Song) && radio.Item.Length - radio.Item.Into > 2.5f);
                yield return HearkenFor(gc, 1f);
                string shown = gc.Ui.Hud.RadioShown;
                if (radio.Item.Content == RadioContent.Static) Check(shown.Contains("Nothing but noise"), $"A station that sends nothing says so: \"{shown}\"");
                words.Add($"{radio.Dial}: {radio.Item.Content} {radio.Clip}");
                Check(radio.Playing == RadioPlayer.Set.Car && radio.Station == i && Was("radio_tune", SoundBus.Radio) && _heard.Any(h => h.Value.Bus == SoundBus.Radio && h.Value.Loud > 0.002f),
                    $"{radio.Dial} in the car: {radio.Item.Content}, \"{radio.Item.Text}\" ({radio.Clip}), on the panel \"{shown}\"");
                if (shown.Length > 0 && pictures < 3 && (radio.Item.Content == RadioContent.Speech || radio.Item.Content == RadioContent.Song)) yield return Capture($"sound_0{5 + pictures++}_radio_{radio.Item.Content.ToString().ToLowerInvariant()}");
            }
            Check(pictures > 0, $"The panel showed what plays on {pictures} stations");

            // Speech makes the car give way, and news cut into whatever is on.
            const string text = "This is the county emergency service. Stay off the roads tonight.";
            bool taken = gc.Audio.News(new Bulletin { Text = text });
            yield return HearkenFor(gc, 14f, () => radio.Item.Content == RadioContent.Speech && radio.Clip.StartsWith("speech", StringComparison.Ordinal) && radio.Item.Text == text);
            yield return Seconds(1f);
            float ducked = gc.Audio.BusGain(SoundBus.Vehicles) / Mathf.Max(0.01f, gc.Settings.BusVolume(SoundBus.Vehicles));
            Check(taken && radio.Item.Text == text && ducked < 0.95f, $"News cut in: \"{radio.Item.Text}\" ({radio.Clip}); the car gives way to {ducked:0.00}");
            gc.TuneCarRadio();
            yield return Seconds(0.8f);
            Check(radio.Playing != RadioPlayer.Set.Car, $"One more turn of the knob and it is off ({radio.Playing})");
        }

        /// <summary>The same standing picture with the dust and without it, by turns.</summary>
        private IEnumerator DustCost(GameController gc, VehicleView car)
        {
            Film(gc, true);
            Vector3 eye = car.transform.TransformPoint(new Vector3(0f, 2.6f, -9f));
            PlaceCamera(gc, eye, car.transform.TransformPoint(new Vector3(0f, 0.6f, -2f)), 60f);
            Time.timeScale = 0.01f;
            var timing = new FrameTiming[1];
            var with = new List<double>();
            var without = new List<double>();
            for (int turn = 0; turn < 8; turn++)
            {
                gc.Tyres.Cloud.Hidden = turn % 2 == 1;
                for (int frame = 0; frame < 45; frame++)
                {
                    FrameTimingManager.CaptureFrameTimings();
                    // The timings come some frames late.
                    if (frame > 12 && FrameTimingManager.GetLatestTimings(1, timing) == 1 && timing[0].gpuFrameTime > 0) (turn % 2 == 0 ? with : without).Add(timing[0].gpuFrameTime);
                    yield return null;
                }
            }
            gc.Tyres.Cloud.Hidden = false;
            Time.timeScale = 1f;
            Film(gc, false);
            if (with.Count == 0 || without.Count == 0)
            {
                Line("The GPU gives no timings, so the cost of the dust is not known");
                yield break;
            }
            with.Sort();
            without.Sort();
            Line($"Behind the car in its own dust the GPU takes {with[with.Count / 2]:0.00} ms a frame, {without[without.Count / 2]:0.00} ms without the dust (medians of {with.Count} and {without.Count} frames)");
        }

        private IEnumerator SoundPicture(GameController gc, string name, VehicleView car, Vector3 eye, Vector3 at)
        {
            Film(gc, true);
            Vector3 from = car.transform.TransformPoint(eye);
            from.y = Mathf.Max(from.y, gc.GroundHeight(from) + 0.7f);
            PlaceCamera(gc, from, car.transform.TransformPoint(at), 55f);
            yield return Still(name);
            Film(gc, false);
        }
    }
}
