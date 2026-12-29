using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;
using UnityEngine.AI;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Scene <c>bodies</c> (<c>-afterfall-tour-scene bodies</c>): a street cleared of the infected and what it looks like the day
    /// after, a body searched, dragged, buried and burnt, and the uncommon infected, each beside a usual one and at what it does.
    /// <c>kinds</c> is its second half alone.
    /// </summary>
    public sealed partial class AutoTour
    {
        private const float BodiesSeconds = 8f;

        partial void RegisterCorpsesScenes()
        {
            _scenes["bodies"] = BodiesScene;
            _scenes["kinds"] = KindsScene;
        }

        private IEnumerator BodiesScene(GameController gc)
        {
            yield return OnTheAvenue(gc);
            Camera side = SideCamera(gc);
            try
            {
                yield return ClearedStreet(gc, side);
                yield return SearchABody(gc, side);
                yield return PeopleAndABody(gc, side);
                yield return KindsOnTheAvenue(gc, side);
                yield return DragBuryBurn(gc, side);
            }
            finally
            {
                EndOfBodies(gc, side);
            }
        }

        private IEnumerator KindsScene(GameController gc)
        {
            yield return OnTheAvenue(gc);
            Camera side = SideCamera(gc);
            try
            {
                yield return KindsOnTheAvenue(gc, side);
            }
            finally
            {
                EndOfBodies(gc, side);
            }
        }

        /// <summary>To the avenue, at noon, with nobody about and a survivor nothing else troubles.</summary>
        private IEnumerator OnTheAvenue(GameController gc)
        {
            GameSession s = gc.Session;
            SteadyBody(gc);
            s.Threats.SpawningEnabled = false;
            RemoveZombies(gc);
            yield return Visit(gc, Avenue(s, 1, 6f, 0f).ToUnity(), "the avenue");
            SkipTo(gc, 11.0);
            s.Player.Inventory.ClearAll();
            yield return Seconds(1f);
        }

        private static Camera SideCamera(GameController gc)
        {
            var side = new GameObject("Tour side camera").AddComponent<Camera>();
            side.CopyFrom(gc.CameraRig.Camera);
            side.fieldOfView = 45f;
            side.depth = gc.CameraRig.Camera.depth + 1f;
            CameraSetup.EnablePostProcessing(side);
            side.enabled = false;
            return side;
        }

        private void EndOfBodies(GameController gc, Camera side)
        {
            Time.timeScale = 1f;
            gc.ScriptedHold = Held.None;
            gc.Player.SetScriptedMove(Vector2.zero, false);
            gc.Session.LetGo();
            gc.Ui.CloseWindow();
            Instruments(gc, true);
            UnityEngine.Object.Destroy(side.gameObject);
            RemoveZombies(gc);
            RemoveBodies(gc);
            gc.Session.World.GasClouds.Clear();
            gc.Session.Player.Inventory.ClearAll();
            gc.Session.Player.Vitals.Health = gc.Session.Player.Vitals.MaxHealth;
            gc.Session.Player.Vitals.Sickness = 0f;
        }

        private static void Instruments(GameController gc, bool on) => gc.Ui.Hud.Root.visible = gc.Ui.OverlayLayer.parent.visible = on;

        private static void RemoveBodies(GameController gc)
        {
            foreach (EntityId id in gc.Session.World.Corpses.Keys.ToList()) gc.Session.World.RemoveCorpse(id);
        }

        /// <summary>From a place in the open <paramref name="distance"/> away towards <paramref name="bearing"/>, at a thing.</summary>
        private static void SideView(GameController gc, Camera side, Vector3 at, float distance, float height, float bearing)
        {
            Vector3 eye = EyeFor(gc, at, distance, height, bearing, side.fieldOfView);
            side.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(at - eye));
            side.enabled = true;
        }

        // ------------------------------------------------------------------ the street

        private IEnumerator ClearedStreet(GameController gc, Camera side)
        {
            GameSession s = gc.Session;
            WorldState w = s.World;
            RemoveBodies(gc);
            Vector3 stand = Avenue(s, 1, 6f, 2f).ToUnity(), down = Avenue(s, 1, 30f, 0f).ToUnity();
            StandAndLook(gc, stand, down);
            yield return Seconds(1f);
            yield return MeasureFrames("avenue with nobody on it", BodiesSeconds);

            // Killed one after the other in the ways there are.
            var rng = new DeterministicRandom(7117);
            var crowd = new List<ZombieState>();
            for (int i = 0; crowd.Count < 24 && i < 140; i++)
            {
                Vec3 p = Avenue(s, 1, 10f + i % 25 * 1.15f, rng.Range(-6.5f, 6.5f));
                if (crowd.Exists(o => Vec3.DistanceXZ(o.Position, p) < 1.7f) || !NavMesh.SamplePosition(p.ToUnity(), out NavMeshHit hit, 1f, NavMesh.AllAreas)) continue;
                ZombieState z = s.Zombies.Spawn(hit.position.ToSim(), "wanderer", rng);
                z.Yaw = rng.Range(0f, 360f);
                s.Zombies.Hold(z.Id, 60f);
                crowd.Add(z);
            }
            yield return WaitForBodies(gc);
            yield return Seconds(0.5f);
            for (int i = 0; i < crowd.Count; i++)
            {
                ZombieState z = crowd[i];
                float turn = rng.Range(0f, 2f * Mathf.PI);
                Vec3 from = z.Position + new Vec3(Mathf.Sin(turn), 0f, Mathf.Cos(turn)) * 3f;
                HitImpact blow = i % 4 == 0 ? new HitImpact { Kind = HitKind.Shot, Zone = HitZone.Head, Force = 0.3f, ByPlayer = true }
                    : i % 4 == 1 ? new HitImpact { Kind = HitKind.Blade, Force = 0.4f, ByPlayer = true }
                    : i % 4 == 2 ? new HitImpact { Kind = HitKind.Blunt, Force = 1.4f, Heavy = true, ByPlayer = true }
                    : new HitImpact { Kind = HitKind.Blunt, Force = 1.2f, RunOver = i % 8 == 3 };
                s.Zombies.Damage(z.Id, 500f, from, blow);
                if (i % 3 == 0) yield return null;
            }
            yield return Seconds(1f);
            Vector3 middle = Avenue(s, 1, 20f, 0f).ToUnity() + Vector3.up * 0.3f;
            yield return Capture("bodies_01_just_killed");
            yield return Until(() => w.Corpses.Count >= crowd.Count && gc.Sync.CorpsesWaiting == 0 && w.Zombies.Count == 0 && w.Corpses.Keys.All(id => gc.Sync.CorpseViewOf(id) != null), 25f);
            int views = w.Corpses.Keys.Count(id => gc.Sync.CorpseViewOf(id) != null);
            Check(w.Corpses.Count == crowd.Count && views == crowd.Count, $"{crowd.Count} were killed; {w.Corpses.Count} bodies stay, {views} of them drawn");
            Line("How they died: " + string.Join(", ", w.Corpses.Values.GroupBy(c => c.Fall).Select(g => $"{g.Count()} {g.Key}")) + $"; {w.Corpses.Values.Count(c => c.OnFace)} on their faces");

            // Two of the people of the crossing were caught as well, and never rose.
            foreach (string look in new[] { "survivor:street:3", "survivor:street:8" })
            {
                float yaw = look.EndsWith("3") ? 70f : 200f;
                Vec3 fell = CorpseRules.Beside(Avenue(s, 1, look.EndsWith("3") ? 8.2f : 12.6f, look.EndsWith("3") ? 0.4f : 2.8f), CorpseRules.Along(yaw, false),
                    w.Corpses.Values.Select(c => (c.Position, CorpseRules.Along(c))).ToList(), p => p);
                w.AddCorpse(CorpseRules.Of(w.Ids.Allocate(), look, fell, yaw, w));
            }

            w.Clock.Advance(20.0 * w.Clock.SecondsPerGameHour);
            SkipTo(gc, 10.0);
            yield return Seconds(2.5f);
            StandAndLook(gc, stand, down);
            yield return Seconds(1f);
            Check(w.Corpses.Count == crowd.Count + 2, $"The day after, {w.Corpses.Count} bodies lie there");
            yield return Capture("bodies_02_the_day_after");
            Instruments(gc, false);
            SideView(gc, side, middle, 13f, 2.2f, 0f);
            yield return Capture("bodies_03_the_day_after_from_the_side");
            // From where most of them can be seen, with no lamp and no traffic light before the lens.
            List<Vector3> lying = w.Corpses.Values.Select(c => CorpseRules.Middle(c).ToUnity() + Vector3.up * 0.2f).Where(p => Flat(p - middle).magnitude < 6f).ToList();
            Vector3 above = EyeFor(gc, middle, lying, 9f, 5.5f, 180f, side.fieldOfView, out int inView);
            Look(side, above, middle);
            Check(lying.Count > 0 && inView * 3 >= lying.Count * 2 && Sees(above, middle), $"{inView} of the {lying.Count} bodies in the middle of the street are in the picture from above");
            yield return Capture("bodies_04_from_above");
            foreach (BodyFall fall in new[] { BodyFall.Toppled, BodyFall.Dropped, BodyFall.Thrown, BodyFall.Crushed })
            {
                CorpseState c = w.Corpses.Values.FirstOrDefault(o => o.Fall == fall && o.WasInfected);
                CorpseView view = c != null ? gc.Sync.CorpseViewOf(c.Id) : null;
                if (view == null) continue;
                SideView(gc, side, view.Middle, 2.7f, 1.7f, c.Yaw + 70f);
                yield return Capture("bodies_05_" + fall.ToString().ToLowerInvariant());
            }
            CorpseState person = w.Corpses.Values.FirstOrDefault(c => !c.WasInfected);
            CorpseView lies = person != null ? gc.Sync.CorpseViewOf(person.Id) : null;
            Check(lies != null, "Somebody caught in the street lies there too");
            if (lies != null)
            {
                SideView(gc, side, lies.Middle, 2.7f, 1.7f, person.Yaw + 70f);
                yield return Capture("bodies_06_one_who_was_caught");
            }
            side.enabled = false;
            Instruments(gc, true);
            StandAndLook(gc, stand, down);
            yield return Seconds(1f);
            yield return MeasureFrames($"avenue with {w.Corpses.Count} bodies in the picture", BodiesSeconds);
        }

        // ------------------------------------------------------------------ a search

        private IEnumerator SearchABody(GameController gc, Camera side)
        {
            GameSession s = gc.Session;
            WorldState w = s.World;
            CorpseState c = w.Corpses.Values.FirstOrDefault(o => !o.WasInfected) ?? w.Corpses.Values.FirstOrDefault();
            CorpseView view = c != null ? gc.Sync.CorpseViewOf(c.Id) : null;
            Check(view != null, "There is a body to search");
            if (view == null) yield break;
            // As in a usual game: going through pockets takes its time.
            bool timed = w.Settings.TimedLooting;
            w.Settings.TimedLooting = true;
            yield return StepUpTo(gc, view);
            Check(gc.CurrentPrompt != null && gc.CurrentPrompt.Contains("[Hold E] Search"), "At a body: " + gc.CurrentPrompt);
            yield return Capture("bodies_10_at_a_body");

            // E held down.
            Vector3 at = view.Middle;
            Instruments(gc, false);
            float until = Time.realtimeSinceStartup + P(12f), began = Time.time;
            bool half = false;
            float tick = 0f;
            while (!c.Searched && Time.realtimeSinceStartup < until)
            {
                // In the steps of a held key (GameController.UpdateInteraction).
                tick += Time.deltaTime;
                if (tick >= 0.25f)
                {
                    gc.TouchBody(view, tick);
                    tick = 0f;
                }
                if (!half && s.SearchedBody01(c.Id) > 0.55f)
                {
                    half = true;
                    float off = Flat(gc.Player.transform.position - view.KneelBeside(gc.Player.transform.position, out _)).magnitude;
                    Check(off < 0.15f, $"Whoever searches it kneels where none of its arms and legs lies ({off:0.00} m from that place)");
                    SideView(gc, side, at + Vector3.up * 0.3f, 2.9f, 1.4f, Bearing(gc.Player.transform.position - at) + 65f);
                    yield return Still("bodies_11_searching");
                    side.enabled = false;
                    Instruments(gc, true);
                }
                yield return null;
            }
            w.Settings.TimedLooting = timed;
            Check(c.Searched, $"Searched in {Time.time - began:0.0} s; it had {(c.Contents == null || c.Contents.IsEmpty ? "nothing" : string.Join(", ", c.Contents.Totals().Select(kv => $"{kv.Value} {kv.Key}")))}");
            if (!c.Searched) yield break;
            yield return Seconds(1.2f);
            Check(c.Contents.IsEmpty || gc.Ui.CurrentWindow != null, "What was found is shown");
            yield return Capture("bodies_12_what_was_in_the_pockets");
            gc.Ui.CloseWindow();
            yield return Until(() => !gc.Player.Occupied, 5f);
        }

        // ------------------------------------------------------------------ those who go about their day

        /// <summary>A body on a crossing people use: they stop short of it and look, instead of strolling past.</summary>
        private IEnumerator PeopleAndABody(GameController gc, Camera side)
        {
            GameSession s = gc.Session;
            WorldState w = s.World;
            RemoveBodies(gc);
            SkipTo(gc, 12.0);
            Vec3 heart = Avenue(s, 1, 10f, 0f);
            StreetTraffic.District area = s.Traffic.Nearby.Where(d => d.OnStreet && gc.Fleet.HasCrossing(d)).OrderBy(d => Vec3.DistanceXZ(d.Position, heart)).FirstOrDefault();
            if (area == null)
            {
                Line("Nobody uses a crossing near the avenue now: no picture of the people and a body.");
                yield break;
            }
            Vec3 over = (area.B - area.A).Normalized, middle = Vec3.Lerp(area.A, area.B, 0.5f);
            StandAndLook(gc, Ground(gc, middle.ToUnity() + new Vector3(over.Z, 0f, -over.X) * 9f), middle.ToUnity());
            yield return Until(() => area.Walking, 60f);
            Vec3 ahead = area.Returning ? area.A : area.B;
            Vec3 at = Vec3.Lerp(area.Position, ahead, Mathf.Clamp01(6f / Mathf.Max(6f, Vec3.DistanceXZ(area.Position, ahead))));
            double fell = s.Now;
            w.AddCorpse(CorpseRules.Of(w.Ids.Allocate(), "survivor:street:3", Ground(gc, at.ToUnity()).ToSim(), Bearing(new Vector3(over.Z, 0f, -over.X)), w));
            yield return Until(() => area.LookedAt >= fell, 12f);
            Check(area.LookedAt >= fell && Vec3.DistanceXZ(area.Position, at) > 1.5f, $"Somebody on foot stops {Vec3.DistanceXZ(area.Position, at):0.0} m before a body that lies on the crossing, and looks");
            yield return Seconds(1f);
            Vector3 between = Ground(gc, Vector3.Lerp(area.Position.ToUnity(), at.ToUnity(), 0.5f)) + Vector3.up * 0.8f;
            Instruments(gc, false);
            SideView(gc, side, between, 6f, 1.7f, Bearing(new Vector3(over.Z, 0f, -over.X)));
            yield return Still("bodies_07_somebody_stops_at_a_body");
            side.enabled = false;
            Instruments(gc, true);
            yield return Until(() => !area.Looking(s.Now), 8f);
            Line(area.TurnedBack ? "Then they turned back." : "Then they walked round it.");
            yield return Seconds(1.6f);
            Instruments(gc, false);
            SideView(gc, side, between, 6f, 1.7f, Bearing(new Vector3(over.Z, 0f, -over.X)));
            yield return Still("bodies_08_and_goes_on");
            side.enabled = false;
            Instruments(gc, true);
            RemoveBodies(gc);
        }

        private static float Bearing(Vector3 way) => Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;

        /// <summary>Beside a body, looking down at it.</summary>
        private IEnumerator StepUpTo(GameController gc, CorpseView view)
        {
            Vector3 at = view.Middle;
            StandAndLook(gc, ClearStand(gc, Ground(gc, at + view.transform.right * 1.15f), at, 0f), at);
            yield return Seconds(0.6f);
            AimAt(gc, view.Middle);
            yield return Until(() => gc.CurrentPrompt != null && gc.CurrentPrompt.Contains("Search"), 4f);
        }

        // ------------------------------------------------------------------ dragging, burying, burning

        private IEnumerator DragBuryBurn(GameController gc, Camera side)
        {
            GameSession s = gc.Session;
            WorldState w = s.World;
            Inventory bag = s.Player.Inventory;
            RemoveBodies(gc);
            bool found = SoftNear(gc, gc.Player.transform.position, 1200f, 15f, false, out Vector3 at);
            if (found)
            {
                yield return Visit(gc, at, "open ground");
                found = SoftNear(gc, gc.Player.transform.position, 60f, 2f, true, out at);
            }
            Check(found, "There is open ground to dig in");
            if (!found) yield break;
            SkipTo(gc, 16.0);
            bag.ClearAll();
            bag.TryAdd("shovel", 1);
            bag.TryAdd("matches", 5);
            bag.TryAdd("wood", 8);
            bag.TryAdd("planks", 2);
            bag.TryAdd("nails", 10);
            var bodies = new List<CorpseState>();
            for (int i = 0; i < 4; i++)
            {
                // Three side by side for the pyre, one apart for the grave.
                Vector3 p = Ground(gc, at + new Vector3(i == 3 ? 2.4f : i * 0.75f - 1f, 0f, i % 2 * 0.2f));
                var c = new CorpseState
                {
                    Id = w.Ids.Allocate(), Kind = "wanderer", Position = p.ToSim(), Yaw = i * 8f - 8f, Fall = i == 1 ? BodyFall.Thrown : BodyFall.Toppled, OnFace = false,
                    DiedAt = w.Clock.ElapsedSeconds, Place = CorpseRules.PlaceOf(w, p.ToSim())
                };
                w.AddCorpse(c);
                bodies.Add(c);
            }
            yield return Until(() => bodies.All(c => gc.Sync.CorpseViewOf(c.Id) != null), 10f);
            CorpseState first = bodies[3];
            CorpseView view = gc.Sync.CorpseViewOf(first.Id);
            Check(view != null, "A body for each of the jobs");
            if (view == null) yield break;

            // ---- by the ankles
            Vector3 feet = first.Position.ToUnity();
            StandAndLook(gc, Ground(gc, feet + (feet - view.Middle).normalized * 0.6f), view.Middle);
            yield return Seconds(0.8f);
            AimAt(gc, view.Middle);
            yield return Seconds(0.4f);
            Line("At its feet: " + gc.CurrentPrompt);
            yield return gc.StartCoroutine(gc.TakeHoldOf(view));
            Check(s.DraggedBody == first.Id, "Took it by the ankles: " + gc.CurrentPrompt);
            Vec3 lay = first.Position;
            Vector3 away = Flat(at - feet).sqrMagnitude > 0.01f ? Flat(feet - at).normalized : Vector3.right;
            gc.CameraRig.Look(Bearing(away), 14f);
            gc.Player.SetScriptedMove(Vector2.up, false);
            yield return Until(() => Vec3.DistanceXZ(lay, first.Position) > 2.2f, 8f);
            yield return Capture("bodies_20_dragging");
            Instruments(gc, false);
            SideView(gc, side, gc.Player.transform.position + Vector3.up * 0.6f - away * 0.7f, 4.2f, 1.5f, Bearing(away) + 80f);
            yield return Still("bodies_21_dragging_from_the_side");
            side.enabled = false;
            Instruments(gc, true);
            yield return Until(() => Vec3.DistanceXZ(lay, first.Position) > 3.5f, 8f);
            gc.Player.SetScriptedMove(Vector2.zero, false);
            float moved = Vec3.DistanceXZ(lay, first.Position);
            s.LetGo();
            Check(moved > 2f && !first.Held, $"Dragged it {moved:0.0} m and let go");
            yield return Until(() => gc.Sync.CorpsesWaiting == 0 && gc.Sync.CorpseViewOf(first.Id) != null && !gc.Sync.CorpseViewOf(first.Id).InTow, 8f);
            yield return Seconds(0.5f);

            // ---- a grave
            int graves = w.Graves.Count;
            yield return StepUpTo(gc, gc.Sync.CorpseViewOf(first.Id));
            Check(gc.CurrentPrompt != null && gc.CurrentPrompt.Contains("[Hold X] Bury"), "With a shovel in the backpack: " + gc.CurrentPrompt);
            Vector3 lies = gc.Sync.CorpseViewOf(first.Id).Middle;
            gc.ScriptedHold = Held.TakeApart;
            yield return Until(() => s.HeldWork01 > 0.4f || w.Graves.Count > graves, 25f);
            // The earth is in the air for a moment after the blade is in the ground. From the start of a stroke: the one under way may
            // have thrown its earth already.
            yield return Until(() => gc.Player.Rig.Action != BodyAction.Thrust || gc.Player.Rig.ActionProgress < 0.2f, 3f);
            int puffs = gc.Fires.Puffs.Released;
            yield return UntilContact(gc, BodyAction.Thrust);
            yield return new WaitForSeconds(0.12f);
            Check(gc.Fires.Clods.Flying > 0 && gc.Fires.Puffs.Released > puffs, $"The shovel throws up earth: {gc.Fires.Clods.Flying} crumbs in the air, {gc.Fires.Puffs.Released - puffs} puffs of its dust");
            yield return Still("bodies_22_digging");
            Instruments(gc, false);
            SideView(gc, side, lies + Vector3.up * 0.5f, 3.6f, 1.5f, Bearing(gc.Player.transform.position - lies) + 75f);
            yield return Until(() => gc.Player.Rig.Action != BodyAction.Thrust || gc.Player.Rig.ActionProgress < 0.2f, 3f);
            yield return UntilContact(gc, BodyAction.Thrust);
            yield return new WaitForSeconds(0.12f);
            yield return Still("bodies_23_digging_from_the_side");
            side.enabled = false;
            Instruments(gc, true);
            yield return Until(() => w.Graves.Count > graves, 40f);
            gc.ScriptedHold = Held.None;
            Check(w.Graves.Count > graves && !w.Corpses.ContainsKey(first.Id), "Buried it");
            yield return Until(() => !gc.Player.Occupied, 4f);
            if (w.Graves.Count > graves)
            {
                GraveState grave = w.Graves[w.Graves.Count - 1];
                yield return Seconds(0.6f);
                AimAt(gc, grave.Position.ToUnity() + Vector3.up * 0.2f);
                yield return Seconds(0.5f);
                Line("At the grave: " + gc.CurrentPrompt);
                Instruments(gc, false);
                SideView(gc, side, grave.Position.ToUnity() + Vector3.up * 0.2f, 3.2f, 1.6f, grave.Yaw + 40f);
                yield return Capture("bodies_24_grave");
                OpResult marked = s.MarkGrave(grave.Position);
                yield return Seconds(1f);
                Check(marked.Ok && grave.Kind == GraveKind.Marked, "Marked it: " + marked.Message);
                yield return Capture("bodies_25_marked_grave");
                side.enabled = false;
                Instruments(gc, true);
            }

            // ---- a pyre: one is lit, the others lie against it
            SkipTo(gc, 20.5);
            CorpseState lit = bodies[1];
            yield return StepUpTo(gc, gc.Sync.CorpseViewOf(lit.Id));
            Check(gc.CurrentPrompt != null && gc.CurrentPrompt.Contains("[Hold F] Burn"), "With wood and matches: " + gc.CurrentPrompt);
            gc.ScriptedHold = Held.BoardUp;
            float tries = Time.realtimeSinceStartup + P(25f);
            while (!bodies.Any(c => c.Burning) && Time.realtimeSinceStartup < tries)
            {
                // A match can go out: the key is let go and pressed again.
                for (float t = 0f; t < 3.6f && !bodies.Any(c => c.Burning); t += Time.deltaTime) yield return null;
                if (bodies.Any(c => c.Burning)) break;
                gc.ScriptedHold = Held.None;
                yield return Seconds(0.2f);
                gc.ScriptedHold = Held.BoardUp;
            }
            gc.ScriptedHold = Held.None;
            // They lie close: the one aimed at may be its neighbour.
            lit = bodies.FirstOrDefault(c => c.Burning) ?? lit;
            Check(lit.Burning, "Set it alight");
            if (!lit.Burning) yield break;
            Vector3 fire = CorpseRules.Middle(lit).ToUnity();
            StandAndLook(gc, Ground(gc, fire + Vector3.forward * -4.2f), fire);
            yield return Until(() => lit.FireLeft < CorpseRules.BurnSeconds - 4f, 10f);
            yield return Capture("bodies_30_pyre");
            yield return Until(() => bodies.Count(c => c.Burning) >= 3, 15f);
            yield return Seconds(2f);
            Check(bodies.Count(c => c.Burning) >= 3, $"It goes over to those against it: {bodies.Count(c => c.Burning)} burn");
            Instruments(gc, false);
            SideView(gc, side, fire + Vector3.up * 0.7f, 5.2f, 1.6f, 205f);
            yield return Capture("bodies_31_pyre_from_the_side");
            side.enabled = false;
            yield return MeasureFrames("a pyre of three bodies at dusk", BodiesSeconds);
            Time.timeScale = 6f;
            yield return Until(() => lit.FireLeft < 11f, 20f);
            Time.timeScale = 1f;
            SideView(gc, side, fire + Vector3.up * 0.4f, 4f, 1.6f, 205f);
            yield return Capture("bodies_32_burning_down");
            Time.timeScale = 6f;
            yield return Until(() => !bodies.Any(c => w.Corpses.ContainsKey(c.Id)), 25f);
            Time.timeScale = 1f;
            SkipTo(gc, 11.0);
            yield return Seconds(1.5f);
            Check(w.Corpses.Count == 0 && w.Graves.Count(g => g.Kind == GraveKind.Ashes) >= 3, $"{w.Graves.Count(g => g.Kind == GraveKind.Ashes)} patches of ash are left");
            List<Vector3> heaps = FindObjectsByType<GraveView>(FindObjectsSortMode.None).Where(v => v.Shown == GraveKind.Ashes && Vector3.Distance(v.transform.position, fire) < 5f).Select(v => v.transform.Find("Ash").localScale).ToList();
            Check(heaps.Count >= 3 && heaps.Select(h => (h.x < 0f, h.z < 0f)).Distinct().Count() == Mathf.Min(4, heaps.Count), $"The {heaps.Count} heaps of the pyre lie each another way");
            SideView(gc, side, fire, 4f, 2f, 205f);
            yield return Capture("bodies_33_ashes");
            SideView(gc, side, fire, 1.7f, 1.1f, 205f);
            yield return Capture("bodies_33_ashes_close");
            side.enabled = false;
            Instruments(gc, true);
        }

        /// <summary>The nearest level place where a grave can be dug; with <paramref name="free"/>, nothing stands on it.</summary>
        private static bool SoftNear(GameController gc, Vector3 center, float reach, float step, bool free, out Vector3 at)
        {
            WorldLayout land = gc.Session.World.Layout;
            int solid = Layers.Mask(Layers.Resource, Layers.Prop, Layers.Structure, Layers.Vehicle);
            at = center;
            for (float r = 0f; r <= reach; r += step)
            {
                int places = Mathf.Clamp(Mathf.CeilToInt(r * 6f / step), 1, 120);
                for (int i = 0; i < places; i++)
                {
                    at = Ground(gc, center + Quaternion.Euler(0f, 360f * i / places, 0f) * Vector3.forward * r);
                    Vec3 p = at.ToSim();
                    if (!land.IsInsideMap(p.X, p.Z, 20f) || at.y < land.WaterLevel + 0.6f) continue;
                    if (Mathf.Max(Mathf.Abs(gc.GroundHeight(at + Vector3.right * 4f) - gc.GroundHeight(at - Vector3.right * 4f)), Mathf.Abs(gc.GroundHeight(at + Vector3.forward * 4f) - gc.GroundHeight(at - Vector3.forward * 4f))) > 0.7f) continue;
                    if (!CorpseRules.SoftGround(land, p) || !CorpseRules.SoftGround(land, p + new Vec3(6f, 0f, 0f)) || !CorpseRules.SoftGround(land, p + new Vec3(-4f, 0f, 4f))) continue;
                    if (!free) return true;
                    if (!gc.Session.SoftGround(p) || !gc.Session.SoftGround(p + new Vec3(5f, 0f, 0f)) || !NavMesh.SamplePosition(at, out _, 0.5f, NavMesh.AllAreas)) continue;
                    if (Physics.CheckSphere(at + Vector3.up * 2f, 5.5f, solid, QueryTriggerInteraction.Ignore)) continue;
                    return true;
                }
            }
            return false;
        }

        // ------------------------------------------------------------------ the uncommon infected

        private static readonly (string Kind, string Shot)[] LineUp =
        {
            (InfectedKinds.Crawler, "crawler"), (InfectedKinds.Bloated, "bloated"), (InfectedKinds.Screamer, "screamer"),
            (InfectedKinds.Police, "police"), (InfectedKinds.Soldier, "soldier"), (InfectedKinds.Fire, "firefighter")
        };

        private IEnumerator KindsOnTheAvenue(GameController gc, Camera side)
        {
            GameSession s = gc.Session;
            WorldState w = s.World;
            RemoveZombies(gc);
            RemoveBodies(gc);
            SkipTo(gc, 12.0);
            Vector3 heart = Avenue(s, 1, 22f, 0f).ToUnity(), towards = Flat(Avenue(s, 1, 6f, 0f).ToUnity() - heart).normalized, across = Vector3.Cross(Vector3.up, towards);
            Vector3 stand = heart + towards * 9f;
            StandAndLook(gc, stand, heart);
            yield return Seconds(1f);

            // Seven in a row, the usual one first.
            var row = new List<ZombieState>();
            for (int i = 0; i <= LineUp.Length; i++)
            {
                ZombieState z = null;
                yield return FoeOf(gc, heart + across * (i * 1.55f - 4.6f), stand, i == 0 ? "wanderer" : LineUp[i - 1].Kind, v => z = v);
                row.Add(z);
            }
            yield return Seconds(1f);
            List<Renderer> cars = WithoutCars(gc, heart, 45f);
            yield return Capture("bodies_40_all_kinds");
            Instruments(gc, false);
            side.transform.SetPositionAndRotation(heart + towards * 7.4f + Vector3.up * 1.7f, Quaternion.LookRotation(-towards * 7.4f - Vector3.up * 0.8f));
            side.fieldOfView = 58f;
            side.enabled = true;
            yield return Capture("bodies_41_all_kinds_close");
            foreach (Renderer r in cars)
                if (r != null) r.enabled = true;
            side.fieldOfView = 45f;

            // Each beside a usual one.
            foreach ((string kind, string shot) in LineUp)
            {
                RemoveZombies(gc);
                yield return FoeOf(gc, heart + across * 0.65f, stand, "wanderer", z => { });
                ZombieState other = null;
                yield return FoeOf(gc, heart - across * 0.65f, stand, kind, z => other = z);
                Vector3 at = heart + Vector3.up * 0.85f;
                Vector3 eye = heart + towards * 3.4f + across * 0.9f + Vector3.up * 1.45f;
                side.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(at - eye));
                yield return Seconds(0.3f);
                Check(other != null && gc.Sync.ZombieViewOf(other.Id) != null, $"A {s.Content.Archetype(kind).Name} beside a wanderer");
                yield return Still("bodies_42_" + shot);
                eye = heart - towards * 2.6f - across * 2.4f + Vector3.up * 1.6f;
                side.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(at - eye));
                yield return Still("bodies_43_" + shot + "_from_behind");
            }
            side.enabled = false;
            Instruments(gc, true);
            RemoveZombies(gc);

            yield return CrawlerAtWork(gc, side, stand, -towards, across);
            yield return ScreamerAtWork(gc, side, stand, -towards, across);
            yield return BurstOfABloated(gc, side, stand, -towards, across);
            yield return BlowOnAVest(gc, side, stand, -towards, across);
            yield return ArmouredDead(gc, side, heart, across);
        }

        /// <summary>Takes the cars and buses that wait before the infected out of their picture; returns what to show again.</summary>
        private static List<Renderer> WithoutCars(GameController gc, Vector3 at, float reach)
        {
            StreetTraffic traffic = gc.Session.Traffic;
            var hidden = new List<Renderer>();
            foreach (Transform body in Enumerable.Range(0, traffic.Cars.Count).Select(i => gc.Fleet.LocalBody(i)).Concat(traffic.NearbyCars.Select(c => gc.Fleet.LocalBody(c)))
                .Concat(Enumerable.Range(0, gc.Fleet.Vehicles.Length).Select(i => gc.Fleet.Body(i))))
            {
                if (body == null || Flat(body.position - at).magnitude > reach) continue;
                foreach (Renderer r in body.GetComponentsInChildren<Renderer>())
                {
                    if (!r.enabled) continue;
                    r.enabled = false;
                    hidden.Add(r);
                }
            }
            return hidden;
        }

        /// <summary>As <see cref="Foe"/>, of any kind.</summary>
        private static IEnumerator FoeOf(GameController gc, Vector3 at, Vector3 lookingAt, string kind, Action<ZombieState> made)
        {
            GameSession s = gc.Session;
            ZombieState z = s.Zombies.Spawn(Ground(gc, at).ToSim(), kind, s.Rng);
            z.Yaw = Bearing(lookingAt - at);
            made(z);
            s.Zombies.Hold(z.Id, 60f);
            yield return Until(() => gc.Sync.ZombieViewOf(z.Id) != null, 5f);
            yield return Seconds(0.3f);
        }

        /// <summary>It sees the survivor and comes.</summary>
        private static void SetOn(GameController gc, ZombieState z)
        {
            z.Stagger = z.StaggerClock = 0f;
            z.Mode = ZombieMode.Chase;
            z.LastKnownTarget = gc.Session.Player.Position;
            z.TimeSinceSeen = 0f;
        }

        private IEnumerator CrawlerAtWork(GameController gc, Camera side, Vector3 stand, Vector3 forward, Vector3 across)
        {
            GameSession s = gc.Session;
            StandAndLook(gc, stand, stand + forward * 5f);
            ZombieState z = null;
            yield return FoeOf(gc, stand + forward * 5f, stand, InfectedKinds.Crawler, v => z = v);
            s.Player.Vitals.Health = s.Player.Vitals.MaxHealth;
            Vec3 from = z.Position;
            SetOn(gc, z);
            Instruments(gc, false);
            yield return Until(() => Vec3.DistanceXZ(from, z.Position) > 1.2f, 8f);
            for (int i = 0; i < 2; i++)
            {
                SideView(gc, side, z.Position.ToUnity() + Vector3.up * 0.3f, 2.6f, 0.9f, Bearing(across));
                Check(gc.Sync.ZombieViewOf(z.Id)?.Rig.Boxed() == true, "Hair, hands and shadow of the crawler are drawn wherever the camera looks");
                yield return Still("bodies_50_crawling_" + (i + 1));
                yield return new WaitForSeconds(0.7f);
            }
            side.enabled = false;
            Instruments(gc, true);
            yield return Until(() => z.WindUp > 0f, 12f);
            yield return Capture("bodies_51_crawler_at_the_feet");
            float health = s.Player.Vitals.Health;
            yield return Until(() => s.Player.Vitals.Health < health - 3f, 5f);
            Check(s.Player.Vitals.Health < health - 3f, $"A crawler crawled {Vec3.DistanceXZ(from, z.Position):0.0} m and clawed: {s.Player.Vitals.Health:0} of {health:0} health left");

            // Stamped on.
            s.Player.Vitals.Stamina = s.Player.Vitals.MaxStamina;
            yield return Until(() => gc.Player.Rig.Action == BodyAction.None && s.Now >= s.Player.NextActionTime, 4f);
            float before = z.Health;
            AimAt(gc, z.Position.ToUnity() + Vector3.up * 0.2f);
            yield return null;
            bool stamped = gc.ShoveAhead();
            yield return UntilContact(gc, BodyAction.Stomp);
            SideView(gc, side, z.Position.ToUnity() + Vector3.up * 0.5f, 3f, 1.2f, Bearing(across));
            yield return Still("bodies_52_stamped_on");
            side.enabled = false;
            yield return Until(() => z.Health < before, 2f);
            Check(stamped && z.Health < before, $"A boot takes {before - z.Health:0} of its {before:0} health");
            yield return Settle(gc);
        }

        private IEnumerator ScreamerAtWork(GameController gc, Camera side, Vector3 stand, Vector3 forward, Vector3 across)
        {
            GameSession s = gc.Session;
            StandAndLook(gc, stand, stand + forward * 10f);
            ZombieState z = null, idler = null;
            yield return FoeOf(gc, stand + forward * 10f, stand, InfectedKinds.Screamer, v => z = v);
            yield return FoeOf(gc, stand + forward * 26f + across * 2f, stand + forward * 60f, "wanderer", v => idler = v);
            z.IdleTimer = 100f;
            idler.Stagger = 0f;
            idler.IdleTimer = 1000f;
            z.ScreamRest = 0f;
            SetOn(gc, z);
            yield return Until(() => z.ScreamIn > 0f && z.ScreamIn < 0.45f, 8f);
            bool drew = z.ScreamIn > 0f;
            Instruments(gc, false);
            Vector3 at = z.Position.ToUnity();
            SideView(gc, side, at + Vector3.up, 2.8f, 1.5f, Bearing(-forward) + 45f);
            yield return Still("bodies_53_drawing_breath");
            yield return Until(() => z.ScreamRest > 1f, 4f);
            yield return new WaitForSeconds(0.25f);
            yield return Still("bodies_54_scream");
            side.enabled = false;
            Instruments(gc, true);
            yield return new WaitForSeconds(1f);
            Check(drew && z.ScreamRest > ZombieSystem.BrokenOffPause, "The screamer drew breath and screamed");
            Check(idler.Mode != ZombieMode.Idle, $"One 16 m further on, looking away, heard it ({idler.Mode})");
            yield return Capture("bodies_55_after_the_scream");
            yield return Settle(gc);

            // A shove breaks it off.
            StandAndLook(gc, stand, stand + forward * 5f);
            yield return FoeOf(gc, stand + forward * 1.2f, stand, InfectedKinds.Screamer, v => z = v);
            z.ScreamRest = 0f;
            SetOn(gc, z);
            yield return Until(() => z.ScreamIn > 0f, 6f);
            bool breathing = z.ScreamIn > 0f;
            bool shoved = gc.ShoveAhead();
            yield return Until(() => z.ScreamIn <= 0f, 4f);
            Check(breathing && shoved && z.ScreamRest <= ZombieSystem.BrokenOffPause && z.ScreamRest > 0f, "A shove in time stops the scream");
            yield return Settle(gc);
        }

        private IEnumerator BurstOfABloated(GameController gc, Camera side, Vector3 stand, Vector3 forward, Vector3 across)
        {
            GameSession s = gc.Session;
            WorldState w = s.World;
            StandAndLook(gc, stand, stand + forward * 7f);
            ZombieState z = null;
            yield return FoeOf(gc, stand + forward * 9f, stand, InfectedKinds.Bloated, v => z = v);
            Instruments(gc, false);
            Vec3 from = z.Position;
            SetOn(gc, z);
            yield return Until(() => Vec3.DistanceXZ(from, z.Position) > 1f, 6f);
            SideView(gc, side, z.Position.ToUnity() + Vector3.up * 0.9f, 3.2f, 1.4f, Bearing(-forward) + 50f);
            yield return Still("bodies_56_bloated_walking");
            s.Zombies.Damage(z.Id, 500f, s.Player.Position, new HitImpact { Kind = HitKind.Shot, Force = 0.6f, ByPlayer = true });
            Check(w.GasClouds.Count == 1, "Killed, it begins to swell");
            GasCloud gas = w.GasClouds[0];
            Vector3 at = gas.Position.ToUnity();
            SideView(gc, side, at + Vector3.up * 0.4f, 3.8f, 1.5f, Bearing(across));
            yield return Until(() => gas.BurstsIn < 0.35f, 5f);
            yield return Still("bodies_57_swelling");
            yield return Until(() => gas.Hangs, 4f);
            yield return new WaitForSeconds(0.7f);
            side.enabled = false;
            Instruments(gc, true);
            yield return Still("bodies_58_burst");
            float health = s.Player.Vitals.Health;
            Check(gas.Hangs && !s.InGas, $"The gas hangs {Vec3.DistanceXZ(gas.Position, s.Player.Position):0.0} m away and does no harm there");
            yield return MeasureFrames("gas in the picture", 2.5f);
            Check(Mathf.Abs(s.Player.Vitals.Health - health) < 0.5f, "Two steps away nothing is felt of it");
            if (gas.Left > 1.5f)
            {
                StandAndLook(gc, Ground(gc, at - forward * 1f), at + forward * 3f);
                yield return new WaitForSeconds(0.8f);
                Check(s.InGas && s.Player.Vitals.Health < health, $"In it, breath is short: {s.Player.Vitals.Health:0.0} health, sickness {s.Player.Vitals.Sickness:0.0}");
                yield return Still("bodies_59_in_the_gas");
                // At Low nothing says how far off the survivor is: the gas has to know it.
                int quality = QualitySettings.GetQualityLevel();
                QualitySettings.SetQualityLevel(Array.IndexOf(QualitySettings.names, "Low"), true);
                yield return new WaitForSeconds(0.3f);
                yield return Still("bodies_59_in_the_gas_low");
                QualitySettings.SetQualityLevel(quality, true);
                yield return null;
            }
            else Line("The gas had thinned before the survivor could step into it");
            yield return Until(() => w.GasClouds.Count == 0, 12f);
            Check(w.GasClouds.Count == 0, "The gas is gone");
            s.Player.Vitals.Sickness = 0f;
            yield return Settle(gc);
        }

        private IEnumerator BlowOnAVest(GameController gc, Camera side, Vector3 stand, Vector3 forward, Vector3 across)
        {
            GameSession s = gc.Session;
            foreach (string kind in new[] { "wanderer", InfectedKinds.Soldier })
            {
                TakeInHand(s, "metal_axe", default);
                StandAndLook(gc, stand, stand + forward * 5f);
                ZombieState z = null;
                yield return FoeOf(gc, stand + forward * 1.25f, stand, kind, v => z = v);
                LookFromTheSide(side, stand + forward * 0.6f, forward, 3.1f, 1.2f);
                BodyAction swing = gc.AttackFor(s.EquippedItem);
                bool swung = gc.SwingHeld(false);
                yield return UntilContact(gc, swing);
                yield return new WaitForSeconds(0.05f);
                if (kind != "wanderer")
                {
                    List<Renderer> cars = WithoutCars(gc, stand, 45f);
                    yield return Still("bodies_60_blow_on_a_vest");
                    foreach (Renderer r in cars)
                        if (r != null) r.enabled = true;
                }
                yield return Until(() => z.Health < MaxHealth(s, z) || z.IsDead, 2f);
                Check(swung, $"An axe takes {MaxHealth(s, z) - z.Health:0} of {MaxHealth(s, z):0} from a {s.Content.Archetype(kind).Name}");
                side.enabled = false;
                yield return Settle(gc);
            }
            s.Player.Inventory.ClearAll();
        }

        /// <summary>What they wear stays on their bodies.</summary>
        private IEnumerator ArmouredDead(GameController gc, Camera side, Vector3 heart, Vector3 across)
        {
            GameSession s = gc.Session;
            WorldState w = s.World;
            RemoveBodies(gc);
            var dead = new List<ZombieState>();
            for (int i = 0; i < LineUp.Length; i++)
            {
                ZombieState z = null;
                yield return FoeOf(gc, heart + across * (i * 1.9f - 4.75f), heart + across * 50f, LineUp[i].Kind, v => z = v);
                dead.Add(z);
            }
            foreach (ZombieState z in dead) s.Zombies.Damage(z.Id, 900f, z.Position + new Vec3(0f, 0f, 2f), new HitImpact { Kind = HitKind.Blunt, Force = 0.5f, ByPlayer = true });
            yield return Until(() => w.Corpses.Count >= dead.Count && gc.Sync.CorpsesWaiting == 0 && w.Zombies.Count == 0, 20f);
            Check(w.Corpses.Count == dead.Count, $"{w.Corpses.Count} of {dead.Count} uncommon ones left a body");
            Instruments(gc, false);
            SideView(gc, side, heart, 7.5f, 3.2f, Bearing(Vector3.Cross(Vector3.up, across)));
            yield return Capture("bodies_61_their_bodies");
            foreach (string kind in new[] { InfectedKinds.Bloated, InfectedKinds.Police })
            {
                CorpseState c = w.Corpses.Values.FirstOrDefault(o => o.Kind == kind);
                CorpseView view = c != null ? gc.Sync.CorpseViewOf(c.Id) : null;
                if (view == null) continue;
                SideView(gc, side, view.Middle, 2.7f, 1.7f, c.Yaw + 70f);
                yield return Capture("bodies_62_body_" + kind);
            }
            yield return BloodOnACurb(gc, side, heart);
            side.enabled = false;
            Instruments(gc, true);
            RemoveBodies(gc);
            w.GasClouds.Clear();
        }

        /// <summary>A pool whose middle is under the stones of a curb, which no ray meets: it lies on them, on the paving behind and in the gutter.</summary>
        private IEnumerator BloodOnACurb(GameController gc, Camera side, Vector3 heart)
        {
            WorldLayout layout = gc.Session.World.Layout;
            for (int i = 0; i < 16 * 130; i++)
            {
                Vector3 away = Quaternion.Euler(0f, i % 16 * 22.5f, 0f) * Vector3.forward, stone = heart + away * (1f + i / 16 * 0.1f);
                Vec3 at = stone.ToSim();
                if (Mathf.Abs(layout.KerbAt(at.X, at.Z) - 0.2f) > 0.08f) continue;
                stone = Ground(gc, stone);
                gc.Blood.Pool(stone + Vector3.up * 0.2f);
                SideView(gc, side, stone, 2.2f, 1.5f, Bearing(-away));
                yield return new WaitForSeconds(9f);
                yield return Capture("bodies_63_blood_on_a_curb");
                yield return HandsOnACurb(gc, side, stone);
                yield break;
            }
            Line("No curb is near enough for blood on its stones");
        }

        /// <summary>Whoever falls from the road onto a curb: the hands and the head lie on its stones and not in them.</summary>
        private IEnumerator HandsOnACurb(GameController gc, Camera side, Vector3 stone)
        {
            WorldLayout layout = gc.Session.World.Layout;
            Vec3 at = stone.ToSim();
            Vector3 paving = new Vector3(layout.KerbAt(at.X + 0.3f, at.Z) - layout.KerbAt(at.X - 0.3f, at.Z), 0f, layout.KerbAt(at.X, at.Z + 0.3f) - layout.KerbAt(at.X, at.Z - 0.3f)).normalized;
            int hands = 0, heads = 0, most = 0;
            float deepest = 0f, lowest = 1f;
            GameObject shown = null;
            for (int i = 0; i < 16; i++)
            {
                var body = new GameObject("Fallen onto a curb");
                Vector3 feet = stone - paving * (1.4f + i % 4 * 0.12f);
                feet.y = gc.GroundHeight(feet);
                body.transform.SetPositionAndRotation(feet, Quaternion.LookRotation(paving));
                HumanoidRig rig = HumanoidRig.Create(body.transform, ZombieView.PaletteFor(i), true);
                Shapes.SetLayerRecursive(body, Layers.Character);
                rig.Animate(0f, false, true, 0.03f);
                rig.LieAs((uint)i, BodyFall.Toppled, true);
                rig.SetDead(true);
                for (int k = 0; k < 90; k++) rig.Animate(0f, false, true, 0.03f);
                int on = 0;
                foreach (bool right in new[] { false, true })
                {
                    Vector3 palm = rig.GripPoint(right);
                    float high = HumanoidRig.Stones?.Invoke(palm) ?? 0f;
                    if (high < 0.05f) continue;
                    on++;
                    deepest = Mathf.Max(deepest, gc.GroundHeight(palm) + high - palm.y);
                }
                hands += on;
                float under = HumanoidRig.Stones?.Invoke(rig.HeadPosition) ?? 0f;
                if (under >= 0.05f)
                {
                    heads++;
                    lowest = Mathf.Min(lowest, rig.HeadPosition.y - gc.GroundHeight(rig.HeadPosition) - under);
                }
                bool better = on > most;
                Destroy(better ? shown : body);
                if (!better) continue;
                most = on;
                shown = body;
            }
            Check(hands > 0 && deepest < 0.02f, $"{hands} hands of 32 came down on the stones, the deepest {deepest * 100f:0.0} cm in them");
            // Lying on its side or its back, the middle of a head is 9 cm or more over what it lies on.
            Check(heads == 0 || lowest > 0.05f, $"{heads} heads of 16 came down on the stones, the middle of the lowest {lowest * 100f:0.0} cm over them");
            SideView(gc, side, stone + Vector3.up * 0.1f, 1.9f, 1.1f, Bearing(Vector3.Cross(Vector3.up, paving)));
            yield return Capture("bodies_64_hands_on_a_curb");
            if (shown != null) Destroy(shown);
        }
    }
}
