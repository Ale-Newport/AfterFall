using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Scene <c>fire</c>: every kind of fire by day and by night, lit and dying; a smoke bomb from outside, from inside and on the
    /// way out; blasts moment by moment; a flame trap, an extinguisher, crackers and lightning; and the same in a room. Its parts
    /// run alone as <c>fire_flames</c>, <c>fire_smoke</c>, <c>fire_blast</c>, <c>fire_more</c> and <c>fire_rooms</c>. By themselves run <c>fire_sight</c>
    /// (whom the smoke hides in the picture and in the simulation, with the interface), <c>fire_walls</c> (smoke and blasts by fences and
    /// houses, many clouds, fires before and behind them) and <c>fire_above</c> (fires from the strategic view). <c>fire_devices</c> is the
    /// long tour's scene of devices thrown from the hand and set off.
    /// </summary>
    public sealed partial class AutoTour
    {
        partial void RegisterFireScenes()
        {
            _scenes["fire"] = gc => WithoutInterface(gc, AllOfFire(gc));
            _scenes["fire_flames"] = gc => WithoutInterface(gc, FirePart(gc, FlamesOfAllKinds));
            _scenes["fire_smoke"] = gc => WithoutInterface(gc, FirePart(gc, SmokeInTheOpen));
            _scenes["fire_blast"] = gc => WithoutInterface(gc, FirePart(gc, BlastsInTheOpen));
            _scenes["fire_more"] = gc => WithoutInterface(gc, FirePart(gc, TrapsAndStrikes));
            _scenes["fire_rooms"] = gc => WithoutInterface(gc, FirePart(gc, FireInARoom));
            _scenes["fire_sight"] = gc => FirePart(gc, WhomSmokeHides);
            _scenes["fire_walls"] = gc => WithoutInterface(gc, FirePart(gc, SmokeAndWalls));
            _scenes["fire_above"] = gc => FirePart(gc, FiresFromAbove);
            // The devices of the long tour, thrown and set down by hand, on the same ground.
            _scenes["fire_devices"] = gc => FirePart(gc, (g, at) => DevicesScene(g, new Settlement { Site = at }));
        }

        private delegate IEnumerator FireScenes(GameController gc, Vector3 at);

        private IEnumerator AllOfFire(GameController gc)
        {
            foreach (FireScenes part in new FireScenes[] { FlamesOfAllKinds, SmokeInTheOpen, BlastsInTheOpen, TrapsAndStrikes, FireInARoom }) yield return FirePart(gc, part);
        }

        private Vector3? _fireGround;

        /// <summary>One part on open ground, with a clear end: whatever burnt, smoked and flew is gone afterwards.</summary>
        private IEnumerator FirePart(GameController gc, FireScenes part)
        {
            GameSession s = gc.Session;
            _sceneEnd += P(SceneBudget);
            SteadyBody(gc);
            RemoveZombies(gc);
            s.Player.Inventory.ClearAll();
            s.Weather.Hold(WeatherKind.Clear);
            if (_fireGround == null)
            {
                bool found = SoftNear(gc, gc.Player.transform.position, 1200f, 15f, false, out Vector3 far);
                if (found) yield return Visit(gc, far, "open ground");
                found = found && SoftNear(gc, gc.Player.transform.position, 60f, 2f, true, out far);
                Check(found, "Found open ground for the fires");
                if (!found) yield break;
                _fireGround = far.ToWorld();
                gc.Player.Teleport(far);
                yield return Seconds(2f);
            }
            yield return part(gc, Conversions.FromWorld(_fireGround.Value));
            Time.captureDeltaTime = 0f;
            Time.timeScale = 1f;
            FireEffects fires = gc.Fires;
            foreach (Structure st in s.World.Structures.Values.Where(x => _fireThings.Contains(x.Id.Value)).ToList()) TakeAway(gc, st);
            _fireThings.Clear();
            yield return Until(() => fires.Clouds.There == 0 && !fires.Puffs.Visible && !fires.Sparks.Visible && fires.Patches == 0 && fires.Clods.Flying == 0 && fires.Lights.Shining == 0, 45f);
            Check(fires.Clouds.There == 0 && !fires.Puffs.Visible && !fires.Sparks.Visible && fires.Patches == 0 && fires.Clods.Flying == 0 && fires.Lights.Shining == 0,
                $"Nothing is left in the air: {fires.Clouds.There} clouds, puffs {fires.Puffs.Visible}, sparks {fires.Sparks.Visible}, {fires.Patches} burning patches, {fires.Clods.Flying} pieces in flight, {fires.Lights.Shining} lights; {fires.Scorches.Shown} burnt places");
        }

        // ------------------------------------------------------------------ things to set down

        private readonly HashSet<long> _fireThings = new HashSet<long>();

        /// <summary>Something finished, set down where the scene wants it.</summary>
        private Structure SetDown(GameController gc, string def, Vector3 at, float yaw, string item = "")
        {
            GameSession s = gc.Session;
            Structure st = StructureFactory.Create(s.World, s.Content.Building(def), at.ToSim(), yaw, StructureState.Complete);
            st.SourceItem = item;
            StructureFactory.InitializeComponents(s.World, s.Content, st);
            s.World.AddStructure(st);
            s.Events.Publish(new BuildingPlaced(st.Id, st.DefId));
            _fireThings.Add(st.Id.Value);
            return st;
        }

        private static void TakeAway(GameController gc, Structure st)
        {
            gc.Session.World.RemoveStructure(st.Id);
            gc.Session.Events.Publish(new BuildingRemoved(st.Id, st.DefId, "tour"));
        }

        /// <summary>A device that goes off at the next step of the simulation.</summary>
        private Structure GoesOff(GameController gc, string item, Vector3 at)
        {
            Structure st = SetDown(gc, DeviceRules.PlacedDevice, at, 40f, item);
            st.FuseAt = gc.Session.Now;
            return st;
        }

        private static void Burning(Structure st, bool on)
        {
            if (st.Heater != null)
            {
                st.Enabled = st.Heater.Lit = on;
                if (on && st.Heater.Fuel.IsEmpty) st.Heater.Fuel.TryAdd("wood", 5);
                if (on) st.Heater.BurnRemaining = 400f;
                return;
            }
            if (st.Machine == null) return;
            st.Enabled = on;
            if (!on) return;
            st.Machine.RecipeId = "smelt_iron";
            st.Machine.Input.TryAdd("iron_ore", 20);
            st.Machine.Fuel.TryAdd("wood", 10);
        }

        /// <summary>Stops the game's time for a picture: what is captured is that moment.</summary>
        private IEnumerator Moment(string name)
        {
            float step = Time.captureDeltaTime;
            Time.timeScale = 0f;
            yield return Capture(name);
            Time.timeScale = 1f;
            Time.captureDeltaTime = step;
        }

        /// <summary>Lets so many seconds of the game's time pass, frame by frame, whatever a frame takes.</summary>
        private static IEnumerator Pass(float seconds, float step = 0.02f)
        {
            Time.captureDeltaTime = step;
            float end = Time.time + seconds - step * 0.5f;
            while (Time.time < end) yield return null;
        }

        private static void Heal(GameController gc) => gc.Session.Player.Vitals.Health = Mathf.Max(gc.Session.Player.Vitals.Health, 90f);

        // ------------------------------------------------------------------ flames

        private IEnumerator FlamesOfAllKinds(GameController gc, Vector3 at)
        {
            GameSession s = gc.Session;
            SkipTo(gc, 12.0);
            // Two rows apart from each other, open towards the camera.
            Vector3 away = Vector3.forward, side = Vector3.right;
            Vector3 On(float x, float z) => Ground(gc, at + side * x + away * z);
            Structure campfire = SetDown(gc, "campfire", On(-2.6f, 0f), 0f), brazier = SetDown(gc, FurnitureRules.PlacedBrazier, On(-0.4f, 0f), 180f, "fire_brazier"), grill = SetDown(gc, FurnitureRules.PlacedGrill, On(1.6f, 0f), 180f, "kettle_grill");
            Structure hearth = SetDown(gc, "fireplace", On(-3f, 9f), 180f), stove = SetDown(gc, FurnitureRules.PlacedWoodStove, On(-0.6f, 9f), 180f, "wood_stove"), furnace = SetDown(gc, "furnace", On(1.8f, 9f), 180f);
            var all = new[] { campfire, brazier, grill, hearth, stove, furnace };
            gc.Player.Teleport(On(3.4f, 0.6f));
            yield return Until(() => all.All(x => gc.Sync.StructureViewOf(x.Id) != null), 10f);
            Vector3 eyeA = On(-0.3f, -4.6f) + Vector3.up * 1.6f, atA = On(-0.3f, 0f) + Vector3.up * 0.7f, eyeB = On(-0.6f, 4.2f) + Vector3.up * 1.6f, atB = On(-0.6f, 9f) + Vector3.up * 1f;
            PlaceCamera(gc, eyeA, atA, 50f);
            yield return Seconds(2f);
            foreach (Structure x in all) Burning(x, true);
            yield return Seconds(0.45f);
            yield return Moment("fire_01_flaring_up_day");
            yield return Seconds(4f);
            yield return Moment("fire_02_campfire_brazier_grill_day");
            PlaceCamera(gc, eyeB, atB, 50f);
            yield return Seconds(1f);
            yield return Moment("fire_03_hearth_stove_furnace_day");

            SkipTo(gc, 23.0);
            yield return Seconds(4f);
            yield return Moment("fire_04_hearth_stove_furnace_night");
            // Into both, from where whoever sits before the fire has his eyes: soot lit by the fire, and nothing of it on the bricks round the opening.
            foreach ((string what, float x, float middle) in new[] { ("hearth", -3f, 0.55f), ("furnace", 1.8f, 0.6f) })
            {
                PlaceCamera(gc, On(x - 0.5f, 7f) + Vector3.up * 1.1f, On(x, 9f) + Vector3.up * middle, 45f);
                yield return Seconds(1f);
                yield return Moment($"fire_04_inside_the_{what}_night");
            }
            // And from behind: a wall that is lit there is lit through the masonry.
            PlaceCamera(gc, On(-0.6f, 13.6f) + Vector3.up * 1.8f, On(-0.6f, 9f) + Vector3.up * 0.6f, 50f);
            yield return Seconds(1f);
            yield return Moment("fire_04_behind_hearth_and_furnace_night");
            PlaceCamera(gc, eyeA, atA, 50f);
            yield return Seconds(1f);
            yield return Moment("fire_05_campfire_brazier_grill_night");
            PlaceCamera(gc, On(-2.6f, -2.1f) + Vector3.up * 1.1f, On(-2.6f, 0f) + Vector3.up * 0.45f, 45f);
            yield return Seconds(1f);
            yield return Moment("fire_06_campfire_close_night");
            Check(gc.Fires.Lights.Shining <= gc.Fires.Lights.Most && gc.Fires.Lights.Shining > 0, $"{gc.Fires.Lights.Shining} lights for {all.Length} fires, {gc.Fires.Lights.Most} at most");
            PlaceCamera(gc, eyeA, atA, 50f);
            yield return MeasureFrames("three fires at night", 4f);

            foreach (Structure x in all) Burning(x, false);
            yield return Seconds(1.2f);
            yield return Moment("fire_07_dying_night");
            yield return Seconds(6f);
            yield return Moment("fire_08_embers_night");

            // Fuel on the ground, and a pyre.
            Vector3 pool = On(9f, 1f), eyeC = On(1.4f, 5f) + Vector3.up * 1.7f;
            gc.Player.Teleport(On(12f, 6.4f));
            PlaceCamera(gc, eyeC, pool + Vector3.up * 0.8f, 52f);
            yield return Seconds(1.5f);
            Structure bottle = GoesOff(gc, "molotov", pool);
            yield return UntilOff(bottle);
            yield return Pass(0.12f, 0.0125f);
            yield return Moment("fire_09_fuel_catches_night");
            yield return Pass(0.5f);
            yield return Moment("fire_10_fuel_flares_night");
            yield return Pass(3f);
            yield return Moment("fire_11_fuel_burns_night");
            Time.captureDeltaTime = 0f;
            yield return MeasureFrames("a burning patch at night", 3f);
            bottle.EndsAt = s.Now + 1.0;
            yield return Pass(2.2f);
            yield return Moment("fire_12_fuel_burnt_out_night");
            Time.captureDeltaTime = 0f;
            SkipTo(gc, 13.0);
            yield return Seconds(3f);
            yield return Moment("fire_13_what_it_leaves_day");
            bottle = GoesOff(gc, "flame_trap", pool + side * 0.5f);
            yield return UntilOff(bottle);
            yield return Pass(0.35f);
            yield return Moment("fire_14_flame_trap_starts_day");
            yield return Pass(3f);
            yield return Moment("fire_15_flame_trap_burns_day");
            Time.captureDeltaTime = 0f;

            // On the open lawn beside the fires: before them are a bus shelter and a street, and cars drive over whoever burns there.
            Vector3 pyre = On(-7f, -3f);
            foreach ((float x, float z) in new[] { (-7f, -3f), (-8f, 3f), (7f, -5f), (4f, -7f), (-7f, 8f) })
            {
                Vector3 p = On(x, z);
                if (!s.SoftGround(p.ToSim()) || Physics.CheckSphere(p - side * 0.9f + Vector3.up * 2.2f, 2f, ViewMask & ~(1 << Layers.Terrain), QueryTriggerInteraction.Ignore)) continue;
                pyre = p;
                break;
            }
            var body = new CorpseState
            {
                Id = s.World.Ids.Allocate(), Kind = "wanderer", Position = pyre.ToSim(), Yaw = 80f, Fall = BodyFall.Toppled, OnFace = false, DiedAt = s.World.Clock.ElapsedSeconds, Place = CorpseRules.PlaceOf(s.World, pyre.ToSim())
            };
            s.World.AddCorpse(body);
            yield return Until(() => gc.Sync.CorpseViewOf(body.Id) != null, 8f);
            body.FireLeft = CorpseRules.BurnSeconds - 14f;
            // Whoever lies on the back lies behind their feet.
            Vector3 lies = CorpseRules.Middle(body).ToUnity();
            PlaceCamera(gc, Ground(gc, lies + away * 4.6f) + Vector3.up * 1.5f, lies + Vector3.up * 0.8f, 50f);
            yield return Seconds(4f);
            yield return Moment("fire_16_pyre_day");
            SkipTo(gc, 22.5);
            yield return Seconds(3f);
            yield return Moment("fire_17_pyre_night");
            s.World.RemoveCorpse(body.Id);
        }

        private static IEnumerator UntilOff(Structure device)
        {
            Time.captureDeltaTime = 0.0125f;
            for (int i = 0; i < 600 && device.EndsAt < 0.0; i++) yield return null;
        }

        // ------------------------------------------------------------------ smoke

        private IEnumerator SmokeInTheOpen(GameController gc, Vector3 at)
        {
            GameSession s = gc.Session;
            var brain = gc.CameraRig.Camera.GetComponent<Unity.Cinemachine.CinemachineBrain>();
            SkipTo(gc, 14.5);
            Vector3 bombAt = Ground(gc, at), eye = Ground(gc, at + new Vector3(-7f, 0f, 11f)) + Vector3.up * 1.7f, look = bombAt + Vector3.up * 1.4f;
            gc.Player.Teleport(Ground(gc, at + new Vector3(6.6f, 0f, 5.6f)));
            PlaceCamera(gc, eye, look, 58f);
            yield return Seconds(2f);
            yield return MeasureFrames("where the smoke will be", 4f);
            int rays = gc.Fires.Space.Rays;
            Structure bomb = GoesOff(gc, "smoke_bomb", bombAt);
            yield return UntilOff(bomb);
            DeviceStats stats = s.Content.Items.Get("smoke_bomb").Device;
            long began = System.Diagnostics.Stopwatch.GetTimestamp();
            var again = new SmokeField(bomb.Position, stats.Radius, DeviceRules.SmokeHeight(stats.Radius), gc.Fires.Space);
            again.Spread(100f);
            Line($"Where the smoke gets to: worked out in {(System.Diagnostics.Stopwatch.GetTimestamp() - began) * 1000.0 / System.Diagnostics.Stopwatch.Frequency:0.00} ms, {gc.Fires.Space.Rays - rays} rays for two, {again.Reached} squares, held in {again.Bounded}");
            float age = 0f;
            foreach (float t in new[] { 0.25f, 1f, 3f, 10f })
            {
                yield return Pass(t - age, t < 4f ? 0.02f : 0.04f);
                age = t;
                yield return Moment($"fire_20_smoke_day_{t:00.0}s");
            }
            Time.captureDeltaTime = 0f;
            PlaceCamera(gc, Ground(gc, at + new Vector3(5f, 0f, -9f)) + Vector3.up * 1.7f, look, 58f);
            yield return Moment("fire_21_smoke_other_side");
            PlaceCamera(gc, bombAt + new Vector3(2f, 7.5f, -9f), bombAt, 55f);
            yield return Moment("fire_22_smoke_from_above");

            // Two of the infected, one in the smoke and one just out of it: the simulation says of each what the picture shows.
            Vector3 stand = Ground(gc, at + new Vector3(0f, 0f, -11f)), within = Ground(gc, at + new Vector3(-1.2f, 0f, -0.5f)), without = Ground(gc, at + new Vector3(-7.4f, 0f, 0f));
            var two = new List<ZombieState>();
            foreach (Vector3 p in new[] { within, without })
            {
                ZombieState z = s.Zombies.Spawn(p.ToSim(), "wanderer", s.Rng);
                z.Yaw = 0f;
                s.Zombies.Hold(z.Id, 60f);
                two.Add(z);
            }
            PlaceCamera(gc, stand + Vector3.up * 1.7f, bombAt + new Vector3(-2.5f, 1.2f, 0f), 58f);
            yield return Seconds(1f);
            bool hidden = s.Devices.Obscures(stand.ToSim(), within.ToSim()), clear = !s.Devices.Obscures(stand.ToSim(), without.ToSim());
            Check(hidden && clear, "The simulation has the one in the smoke hidden and the one beside it in sight");
            yield return Moment("fire_23_one_hidden_one_in_sight");
            yield return CompareSight(gc, stand, two, "seen from outside");
            RemoveZombies(gc);

            // In it, behind the survivor's shoulder, and out again.
            bomb.EndsAt = s.Now + 18.0;
            brain.enabled = true;
            s.Player.Vitals.Stamina = s.Player.Vitals.MaxStamina;
            StandAndLook(gc, Ground(gc, at + new Vector3(0f, 0f, 1.5f)), at + new Vector3(0f, 1.4f, 20f));
            yield return Seconds(1.5f);
            Check(s.InSmoke, "In the middle of it the survivor breathes smoke");
            yield return Moment("fire_24_in_the_smoke");
            yield return MeasureFrames("in the smoke", 4f);
            foreach (float r in new[] { 4.2f, 5.6f, 7.5f })
            {
                bomb.EndsAt = s.Now + 14.0;
                StandAndLook(gc, Ground(gc, at + new Vector3(0f, 0f, r)), at + new Vector3(0f, 1.4f, 30f));
                yield return Seconds(1.2f);
                Line($"{r:0.0} m out: in the smoke {s.InSmoke}");
                yield return Moment($"fire_25_walking_out_{r:0.0}m");
            }
            brain.enabled = false;
            // The camera itself in the thick of it, the view full of smoke.
            bomb.EndsAt = s.Now + 20.0;
            PlaceCamera(gc, bombAt + new Vector3(0f, 1.6f, -5.2f), look, 58f);
            yield return Seconds(1f);
            yield return MeasureFrames("the view full of smoke", 4f);
            yield return Moment("fire_26_at_the_rim");

            // How it ends.
            PlaceCamera(gc, eye, look, 58f);
            bomb.EndsAt = s.Now + 1.0;
            yield return Pass(0.9f);
            yield return Moment("fire_27_smoke_thinning");
            yield return Pass(2.4f);
            yield return Moment("fire_28_smoke_almost_gone");
            Time.captureDeltaTime = 0f;

            // By night, with a fire beside it.
            SkipTo(gc, 23.0);
            Structure fire = SetDown(gc, "campfire", Ground(gc, at + new Vector3(1.4f, 0f, 3.6f)), 0f);
            yield return Until(() => gc.Sync.StructureViewOf(fire.Id) != null, 6f);
            Burning(fire, true);
            bomb = GoesOff(gc, "smoke_bomb", bombAt);
            yield return UntilOff(bomb);
            // By the light of the fire, and then of the moon: a car that waits behind the camera would outshine both. Asked again
            // before each picture, for the traffic gets its headlights only when the first car with lit lamps comes near.
            var beams = new List<Light>();
            void NoHeadlights()
            {
                List<Light> on = gc.Fleet.GetComponentsInChildren<Light>().Where(l => l.name == "Headlights").ToList();
                List<string> lit = on.Where(l => l.enabled && l.intensity > 0.05f).Select(l => $"{Vector3.Distance(l.transform.position, bombAt):0} m").ToList();
                Line($"Headlights of the traffic near the smoke, switched off: {(lit.Count > 0 ? string.Join(", ", lit) : "none")}");
                foreach (Light l in on) l.gameObject.SetActive(false);
                beams.AddRange(on);
            }
            NoHeadlights();
            yield return Pass(6f, 0.04f);
            NoHeadlights();
            yield return Moment("fire_29_smoke_by_a_fire_night");
            Burning(fire, false);
            yield return Pass(3f, 0.04f);
            NoHeadlights();
            yield return Moment("fire_30_smoke_moonlight");
            Time.captureDeltaTime = 0f;
            foreach (Light l in beams) l.gameObject.SetActive(true);
            bomb.EndsAt = s.Now + 0.5;
        }

        // ------------------------------------------------------------------ blasts

        /// <summary>A device blown up, one picture for each moment after it.</summary>
        private IEnumerator BlastShots(GameController gc, string item, Vector3 at, string label, float[] moments)
        {
            Structure bomb = GoesOff(gc, item, at);
            yield return Until(() => gc.Sync.StructureViewOf(bomb.Id) != null || bomb.EndsAt >= 0.0, 4f);
            yield return UntilOff(bomb);
            float begun = Time.time;
            foreach (float t in moments)
            {
                while (Time.time - begun < t - 0.004f)
                {
                    Time.captureDeltaTime = t - (Time.time - begun) > 1f ? 0.04f : t < 0.3f ? 0.0125f : 0.02f;
                    yield return null;
                }
                yield return Moment($"{label}_{t:00.00}s");
            }
            Time.captureDeltaTime = 0f;
            Heal(gc);
        }

        private static readonly float[] BlastMoments = { 0.05f, 0.2f, 0.6f, 1.1f, 2f, 4f, 8f };

        private IEnumerator BlastsInTheOpen(GameController gc, Vector3 at)
        {
            GameSession s = gc.Session;
            SkipTo(gc, 15.0);
            Vector3 bombAt = Ground(gc, at), eye = Ground(gc, at + new Vector3(-6.4f, 0f, 10.4f)) + Vector3.up * 1.7f, look = bombAt + Vector3.up * 2.6f;
            gc.Player.Teleport(Ground(gc, at + new Vector3(6.4f, 0f, 5f)));
            PlaceCamera(gc, eye, look, 60f);
            yield return Seconds(2f);
            yield return BlastShots(gc, "pipe_bomb", bombAt, "fire_40_blast_day", BlastMoments);
            Line($"A blast is worked out in {gc.Fires.LastBlastMs:0.00} ms; {gc.Fires.Clods.Shown} pieces lie about");
            PlaceCamera(gc, bombAt + new Vector3(1f, 1.7f, -3.4f), bombAt, 55f);
            yield return Seconds(4f);
            yield return Moment("fire_41_what_a_blast_leaves");
            PlaceCamera(gc, eye, look, 60f);
            SkipTo(gc, 23.0);
            yield return Seconds(5f);
            yield return BlastShots(gc, "pipe_bomb", bombAt + new Vector3(-1f, 0f, 1f), "fire_42_blast_night", BlastMoments);
            SkipTo(gc, 11.0);
            yield return Seconds(6f);
            PlaceCamera(gc, Ground(gc, at + new Vector3(1.5f, 0f, -8f)) + Vector3.up * 1.7f, bombAt + Vector3.up * 1.6f, 58f);
            yield return BlastShots(gc, "aerosolbomb", bombAt + new Vector3(1.5f, 0f, 2f), "fire_43_small_blast_day", new[] { 0.05f, 0.25f, 1f });

            // Cost: three in a row, the last still in the air.
            for (int i = 0; i < 3; i++) gc.Fires.Blast(Ground(gc, at + new Vector3(i * 2.5f - 2.5f, 0f, i)), 6f);
            yield return MeasureFrames("three blasts at once", 2.5f);

            // On asphalt.
            yield return Visit(gc, Avenue(s, 1, 6f, 0f).ToUnity(), "the avenue");
            RemoveZombies(gc);
            yield return Seconds(2f);
            Vector3 street = Ground(gc, Avenue(s, 1, 22f, 0f).ToUnity());
            StandAndLook(gc, Avenue(s, 1, 12f, 3f).ToUnity(), street);
            PlaceCamera(gc, EyeFor(gc, street + Vector3.up, 11f, 1.7f, float.NaN, 60f), street + Vector3.up * 2.2f, 60f);
            yield return Seconds(2f);
            yield return BlastShots(gc, "pipe_bomb", street, "fire_44_blast_street", new[] { 0.1f, 0.4f, 1.5f, 5f });
            Vector3 back = Conversions.FromWorld(_fireGround.Value);
            yield return Visit(gc, back, "open ground");
        }

        // ------------------------------------------------------------------ the smaller things

        private IEnumerator TrapsAndStrikes(GameController gc, Vector3 at)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            SkipTo(gc, 14.0);
            // An extinguisher over a campfire.
            Vector3 fireAt = Ground(gc, at);
            Structure fire = SetDown(gc, "campfire", fireAt, 0f);
            yield return Until(() => gc.Sync.StructureViewOf(fire.Id) != null, 6f);
            Burning(fire, true);
            // The survivor turns to where the player looks, so that comes first and the photographer after it.
            var brain = gc.CameraRig.Camera.GetComponent<Unity.Cinemachine.CinemachineBrain>();
            brain.enabled = true;
            StandAndLook(gc, Ground(gc, at + new Vector3(0f, 0f, -2.7f)), fireAt + Vector3.up * 0.3f);
            yield return Seconds(0.3f);
            gc.Player.FaceAim(1f);
            yield return Seconds(1f);
            brain.enabled = false;
            Grant(bag, "extinguisher", 1);
            PlaceCamera(gc, Ground(gc, at + new Vector3(3.9f, 0f, -2.6f)) + Vector3.up * 1.5f, at + new Vector3(0f, 0.9f, -0.7f), 55f);
            yield return Seconds(2.5f);
            int held = SlotOf(bag, "extinguisher");
            s.Player.NextActionTime = 0;
            OpResult spray = gc.Extinguish(held);
            Check(spray.Ok, "Pointed the extinguisher at the fire " + spray.Message);
            Time.captureDeltaTime = 0.02f;
            for (int i = 0; i < 300 && fire.Heater.Lit; i++) yield return null;
            yield return Pass(0.2f);
            yield return Moment("fire_50_extinguisher_0.2s");
            yield return Pass(0.5f);
            yield return Moment("fire_51_extinguisher_0.7s");
            yield return Pass(1.3f);
            yield return Moment("fire_52_extinguisher_2s");
            Time.captureDeltaTime = 0f;
            bag.ClearAll();

            // Crackers, by day and by night.
            Vector3 crack = Ground(gc, at + new Vector3(-1f, 0f, 5f));
            PlaceCamera(gc, crack + new Vector3(0.6f, 1.2f, -3.2f), crack + Vector3.up * 0.3f, 50f);
            foreach (string hour in new[] { "day", "night" })
            {
                if (hour == "night") SkipTo(gc, 23.0);
                yield return Seconds(3f);
                Structure cracker = GoesOff(gc, "firecracker", crack);
                yield return UntilOff(cracker);
                yield return Pass(0.9f, 0.0125f);
                int thrown = gc.Fires.Sparks.Thrown;
                for (int i = 0; i < 100 && gc.Fires.Sparks.Thrown == thrown; i++) yield return null;
                yield return Pass(0.04f, 0.0125f);
                yield return Moment($"fire_53_cracker_{hour}");
                Time.captureDeltaTime = 0f;
                yield return Seconds(4f);
            }

            // Lightning in a storm, on open ground and on something built.
            SkipTo(gc, 15.0);
            s.Weather.Hold(WeatherKind.Storm);
            yield return Until(() => s.WeatherNow.Rain > 0.9f, 60f);
            gc.Player.Teleport(Ground(gc, at));
            Vector3 view = Ground(gc, at) + Vector3.up * 1.8f;
            foreach (string hour in new[] { "day", "night" })
            {
                if (hour == "night") SkipTo(gc, 23.0);
                yield return Seconds(3f);
                Vector3 strike = Ground(gc, at + new Vector3(18f, 0f, 95f));
                PlaceCamera(gc, view, strike + Vector3.up * 55f, 62f);
                Time.captureDeltaTime = 0.0125f;
                yield return null;
                s.Events.Publish(new LightningStruck(strike.ToSim(), Core.EntityId.None, false, 0f));
                yield return null;
                yield return null;
                yield return Moment($"fire_54_lightning_{hour}_a");
                yield return Pass(0.13f, 0.0125f);
                yield return Moment($"fire_55_lightning_{hour}_b");
                yield return Pass(0.2f, 0.0125f);
                yield return Moment($"fire_56_lightning_{hour}_c");
                Time.captureDeltaTime = 0f;
            }
            Vector3 near = Ground(gc, at + new Vector3(1f, 0f, 9f));
            PlaceCamera(gc, view, near + Vector3.up * 1.6f, 55f);
            yield return Seconds(2f);
            Time.captureDeltaTime = 0.0125f;
            s.Events.Publish(new LightningStruck(near.ToSim(), Core.EntityId.None, false, 0f));
            yield return Pass(0.04f, 0.0125f);
            yield return Moment("fire_57_lightning_close_night");
            yield return Pass(1f);
            yield return Moment("fire_58_after_the_strike_night");
            Time.captureDeltaTime = 0f;
            s.Weather.Hold(WeatherKind.Clear);
            yield return Until(() => s.WeatherNow.Rain < 0.02f, 60f);
        }

        // ------------------------------------------------------------------ in a room

        private IEnumerator FireInARoom(GameController gc, Vector3 at)
        {
            GameSession s = gc.Session;
            StartingHome home = s.World.Home;
            PlacedPlan house = home != null ? NearbyBuildings(s.World, home).FirstOrDefault(b => b.Plan.Id == home.Plan) : null;
            PlanRoom room = house?.Plan.Rooms.Where(r => r.Floor == 0 && !r.Name.Contains("hall")).OrderByDescending(r => Mathf.Abs((r.X1 - r.X0) * (r.Z1 - r.Z0))).FirstOrDefault();
            Check(room != null, "Found a room in the survivor's own house");
            if (room == null) yield break;
            SkipTo(gc, 12.0);
            yield return Visit(gc, home.Door.ToUnity(), home.Name);
            Vector3 middle = house.ToWorld((room.X0 + room.X1) * 0.5f, (room.Z0 + room.Z1) * 0.5f, 0).ToUnity();
            yield return Until(() => Physics.Raycast(middle + Vector3.up, Vector3.down, 1.2f, Layers.SolidMask, QueryTriggerInteraction.Ignore), 30f);
            gc.Player.Teleport(middle + Vector3.up * 0.05f);
            yield return Until(() => RoomLighting.Shows(middle + Vector3.up), 20f);
            List<Vector3> free = StandsIn(house, room);
            Check(free.Count > 0, "There is a place to stand in it");
            if (free.Count == 0) yield break;
            Vector3 spot = free.OrderBy(p => Flat(p - middle).sqrMagnitude).First();
            Vector3 eye = RoomEye(house, room, spot, new[] { spot + Vector3.up * 0.3f, spot + Vector3.up * 1.4f }, 3.4f, 1.6f, 0f), look = spot + Vector3.up * 1f;
            gc.Player.Teleport(free.OrderByDescending(p => Flat(p - spot).sqrMagnitude + Flat(p - eye).sqrMagnitude).First());
            PlaceCamera(gc, eye, look, 65f);
            yield return Seconds(4f);
            yield return Moment("fire_60_room_before");

            Structure brazier = SetDown(gc, FurnitureRules.PlacedBrazier, spot, 0f, "fire_brazier");
            yield return Until(() => gc.Sync.StructureViewOf(brazier.Id) != null, 6f);
            Burning(brazier, true);
            yield return Seconds(4f);
            yield return Moment("fire_61_room_brazier");
            TakeAway(gc, brazier);

            Structure trap = GoesOff(gc, "molotov", spot);
            yield return UntilOff(trap);
            yield return Pass(2.5f);
            Heal(gc);
            yield return Moment("fire_62_room_burning_fuel");
            trap.EndsAt = s.Now + 0.2;
            Time.captureDeltaTime = 0f;
            yield return Until(() => gc.Fires.Patches == 0 && !gc.Fires.Puffs.Visible, 30f);

            // Smoke: in the room, and what is seen of it from the street and from above.
            Structure bomb = GoesOff(gc, "smoke_bomb", spot);
            yield return UntilOff(bomb);
            yield return Pass(0.5f);
            yield return Moment("fire_63_room_smoke_0.5s");
            yield return Pass(4.5f, 0.04f);
            yield return Moment("fire_64_room_smoke_5s");
            Time.captureDeltaTime = 0f;
            SmokeField field = s.Devices.SmokeOf(bomb);
            Line($"In the {room.Name} the smoke gets into {field?.Reached} squares of half a metre, held in {field?.Bounded}");
            // Before a window of this room: past any other wall nothing of it is seen.
            WindowSite[] glass = PlanWindows.On(house.Plan, 0).Where(w => house.Plan.RoomAt(0, w.X - w.OutX * 0.4f, w.Z - w.OutZ * 0.4f) == room).Select(w => new WindowSite(house, w)).ToArray();
            Check(glass.Length > 0, $"The {room.Name} has a window to look in at: {glass.Length}");
            Vector3 centre = house.ToWorld(0f, 0f, 0).ToUnity(), pane = centre + Vector3.up * 1.5f, outward = home.Door.ToUnity() - centre;
            if (glass.Length > 0)
            {
                // One whose curtains are open, if there is one.
                WindowSite one = glass.OrderBy(w => w.Window.DrawnAtFirst ? 1 : 0).ThenBy(w => Flat(w.Middle.ToUnity() - spot).sqrMagnitude).First();
                pane = one.Middle.ToUnity();
                outward = one.At(0f, 0f, 1f).ToUnity() - one.At(0f, 0f, 0f).ToUnity();
            }
            Vector3 street = EyeFor(gc, pane + Flat(outward).normalized * 0.4f, 7f, 1.7f, Quaternion.LookRotation(Flat(outward)).eulerAngles.y, 60f);
            PlaceCamera(gc, street, pane, 60f);
            yield return Seconds(1f);
            yield return Moment("fire_65_smoke_from_the_street");
            foreach (PlanRoom next in house.Plan.Rooms.Where(r => r.Floor == 0 && r != room).OrderBy(r => Flat(house.ToWorld((r.X0 + r.X1) * 0.5f, (r.Z0 + r.Z1) * 0.5f, 0).ToUnity() - spot).magnitude).Take(2))
            {
                List<Vector3> there = StandsIn(house, next);
                if (there.Count == 0) continue;
                Vector3 stand = there.OrderByDescending(p => Flat(p - spot).magnitude).First();
                PlaceCamera(gc, stand + Vector3.up * 1.6f, spot + Vector3.up * 1.2f, 65f);
                yield return Seconds(0.6f);
                Line($"In the {next.Name}, {Flat(stand - spot).magnitude:0.0} m from the bomb: smoke {s.Devices.SmokeAt(stand.ToSim())}");
                yield return Moment($"fire_66_smoke_from_the_{next.Name.Replace(' ', '_')}");
            }
            bomb.EndsAt = s.Now + 0.3;
            PlaceCamera(gc, eye, look, 65f);
            yield return Until(() => gc.Fires.Clouds.There == 0, 20f);

            // A blast: the presentation alone, so the furniture and the survivor stay whole.
            Check(!gc.CityBuildings.Hides(spot.ToSim()), "The storey a blast in the room is seen on stands");
            PlacedPlan far = NearbyBuildings(s.World, home).OrderByDescending(b => Vec3.DistanceXZ(b.Origin, spot.ToSim())).First();
            Check(gc.CityBuildings.Hides(far.ToWorld(0f, 0f, 0)), $"A blast in a house {Vec3.DistanceXZ(far.Origin, spot.ToSim()):0} m away gives no light, for only its shell stands");
            gc.Fires.Blast(spot, 6f);
            float done = 0f;
            foreach (float t in new[] { 0.05f, 0.25f, 0.8f, 2.5f, 7f })
            {
                yield return Pass(t - done, t < 1f ? 0.0125f : 0.04f);
                done = t;
                yield return Moment($"fire_67_room_blast_{t:0.00}s");
            }
            Time.captureDeltaTime = 0f;
            yield return Until(() => gc.Fires.Clouds.There == 0, 25f);
            PlaceCamera(gc, street, pane, 60f);
            yield return Seconds(1f);
            gc.Fires.Blast(spot, 6f);
            yield return Pass(0.3f, 0.0125f);
            int casting = gc.Fires.Lights.Casting;
            Check(casting == (QualitySettings.GetQualityLevel() >= 2 ? 1 : 0), $"The light of a blast in the room is held in by {casting} light that throws shadows");
            yield return Moment("fire_68_room_blast_from_the_street");
            yield return Pass(1.5f);
            yield return Moment("fire_69_room_blast_from_the_street_later");
            Time.captureDeltaTime = 0f;

            // At night, when every leak shows; and where no light throws shadows it may not get past the walls either.
            SkipTo(gc, 23.0);
            int quality = QualitySettings.GetQualityLevel();
            foreach (string level in new[] { QualitySettings.names[quality], "Medium" })
            {
                QualitySettings.SetQualityLevel(System.Array.IndexOf(QualitySettings.names, level), true);
                yield return Until(() => gc.Fires.Clouds.There == 0, 25f);
                yield return Seconds(3f);
                gc.Fires.Blast(spot, 6f);
                yield return Pass(0.3f, 0.0125f);
                int throwing = gc.Fires.Lights.Casting;
                Check(throwing == (QualitySettings.GetQualityLevel() >= 2 ? 1 : 0), $"At {level} {throwing} light of a fire or a blast throws shadows");
                yield return Moment($"fire_69_room_blast_from_the_street_night_{level}");
                Time.captureDeltaTime = 0f;
            }
            QualitySettings.SetQualityLevel(quality, true);
            yield return Until(() => gc.Fires.Clouds.There == 0, 25f);
            // From the next room, behind a shut door: city doors throw no shadow by night, unless a light like this one is near.
            Structure leaf = null;
            PlanRoom beyond = null;
            var sight = new RoomSight(house.Plan, 0);
            foreach (Structure door in s.World.Structures.Values.Where(d => sight.Doors.Contains(d.SeedKey)).OrderBy(d => Vec3.DistanceXZ(d.Position, spot.ToSim())))
            {
                house.ToPlan(door.Position, out float dx, out float dz, out _);
                PlanRoom[] sides = new[] { house.Plan.RoomAt(0, dx + 0.5f, dz), house.Plan.RoomAt(0, dx - 0.5f, dz), house.Plan.RoomAt(0, dx, dz + 0.5f), house.Plan.RoomAt(0, dx, dz - 0.5f) };
                beyond = sides.Contains(room) ? sides.FirstOrDefault(r => r != null && r != room && StandsIn(house, r).Count > 0) : null;
                if (beyond == null) continue;
                leaf = door;
                break;
            }
            Check(leaf != null, $"A door leads from the {room.Name} to the next room");
            if (leaf != null)
            {
                bool open = leaf.DoorOpen;
                if (open) s.ToggleDoor(leaf.Id);
                Vector3 shut = leaf.Position.ToUnity() + Vector3.up;
                PlaceCamera(gc, StandsIn(house, beyond).OrderBy(p => Mathf.Abs(Flat(p - shut).magnitude - 2.5f)).First() + Vector3.up * 1.5f, shut, 70f);
                yield return Seconds(2f);
                gc.Fires.Blast(spot, 6f);
                yield return Pass(0.3f, 0.0125f);
                bool stops = gc.Sync.StructureViewOf(leaf.Id).GetComponentsInChildren<Renderer>().Any(r => r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off);
                Check(stops || gc.Fires.Lights.Thrower == null, $"The shut door to the {beyond.Name} stops the light of the blast");
                yield return Moment("fire_69_room_blast_behind_a_shut_door_night");
                Time.captureDeltaTime = 0f;
                if (open) s.ToggleDoor(leaf.Id);
                yield return Until(() => gc.Fires.Clouds.There == 0, 25f);
                PlaceCamera(gc, street, pane, 60f);
            }
            // With a fire before the house and a blast in it there is still but one light with shadows.
            Structure outside = SetDown(gc, "campfire", Ground(gc, street + Flat(pane - street).normalized * 2f), 0f);
            yield return Until(() => gc.Sync.StructureViewOf(outside.Id) != null, 6f);
            Burning(outside, true);
            yield return Seconds(2f);
            int before = gc.Fires.Lights.Casting;
            gc.Fires.Blast(spot, 6f);
            yield return Pass(0.2f, 0.0125f);
            Check(before <= 1 && gc.Fires.Lights.Casting <= 1, $"A fire and a blast in a room: {before} light with shadows before it, {gc.Fires.Lights.Casting} with it");
            Time.captureDeltaTime = 0f;
            yield return MeasureFrames("a blast in a room and a fire before the house at night", 1.5f);
            TakeAway(gc, outside);
            yield return Until(() => gc.Fires.Clouds.There == 0, 25f);
            SkipTo(gc, 12.0);
            yield return Seconds(2f);

            // A window or a piece of furniture changes and the storey is made again: what is burnt stays burnt.
            bool floored = Physics.Raycast(spot + Vector3.up * 0.5f, Vector3.down, out RaycastHit floor, 1.6f, Layers.SolidMask, QueryTriggerInteraction.Ignore);
            int burnt = gc.Fires.Scorches.Shown;
            gc.CityBuildings?.RefitFloor(house.Plan.Id, 0);
            yield return Until(() => floor.collider == null, 20f);
            bool again = floored && floor.collider == null;
            yield return Seconds(2f);
            Check(again && burnt > 0 && gc.Fires.Scorches.Shown == burnt, $"The storey was made again ({again}): {gc.Fires.Scorches.Shown} burnt places on it and around, {burnt} before");
            PlaceCamera(gc, eye, look, 65f);
            yield return Seconds(1f);
            yield return Moment("fire_70_room_burnt_after_a_refit");
        }
    }
}
