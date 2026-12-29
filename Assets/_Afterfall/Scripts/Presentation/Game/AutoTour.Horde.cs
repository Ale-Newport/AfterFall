using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Events;
using Afterfall.Domain.Threats;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;
using UnityEngine.AI;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Scene <c>horde</c> (<c>-afterfall-tour-scene horde</c>): what a crowd of infected costs on a Northbridge avenue, standing and
    /// chasing, by day and night; the looks of the crowd; then the real population around the survivor, a loud noise and a horde
    /// that comes down the street.
    /// </summary>
    public sealed partial class AutoTour
    {
        private const float HordeSeconds = 10f;

        partial void RegisterHordeScenes() => _scenes["horde"] = HordeScene;

        private IEnumerator HordeScene(GameController gc)
        {
            GameSession s = gc.Session;
            if (!s.World.Settings.HasNorthbridge())
            {
                Line("FAIL: the horde scene needs the coast world");
                yield break;
            }
            s.Threats.SpawningEnabled = false;
            RemoveZombies(gc);
            Vec3 here = Avenue(s, 3, 14f, 5f);
            yield return gc.TeleportTo(here.ToUnity(), "the avenue", false, P(60f));
            float until = Time.realtimeSinceStartup + P(60f);
            while (!gc.NavReady && Time.realtimeSinceStartup < until) yield return null;
            // In the world's own measure: a moment after the journey the floating origin moves, and a position on screen with it.
            Vec3 down = Avenue(s, 1, 40f, 0f);
            int cap = s.Population.ActiveCap;
            Line($"Quality '{QualitySettings.names[QualitySettings.GetQualityLevel()]}' allows {cap} infected bodies");
            Check(cap == GameController.BodiesFor(QualitySettings.names[QualitySettings.GetQualityLevel()]), "The number of bodies follows the graphics quality");

            yield return Bystanders(gc, here, down);

            foreach (bool night in new[] { false, true })
            {
                string when = night ? "night" : "day";
                SkipTo(gc, night ? 1.0 : 12.5);
                foreach (int count in night ? new[] { 0, 90 } : new[] { 0, 40, 90 })
                {
                    RemoveZombies(gc);
                    yield return Seconds(1f);
                    StandAndLook(gc, here.ToUnity(), down.ToUnity());
                    List<ZombieState> crowd = Crowd(gc, count);
                    yield return WaitForBodies(gc);
                    Check(crowd.Count == count && gc.Sync.Zombies.Count >= count, $"{count} infected on the avenue by {when}, {gc.Sync.Zombies.Count} with bodies ({gc.Sync.PooledZombies} more in the pool)");
                    yield return Seconds(1f);
                    yield return Capture($"horde_{when}_{count}_standing");
                    int rays = HumanoidRig.GroundRays, since = Time.frameCount;
                    float RaysAFrame() => (HumanoidRig.GroundRays - rays) / (float)Mathf.Max(1, Time.frameCount - since);
                    yield return MeasureFrames($"avenue by {when}, {count} infected standing", HordeSeconds, () => Calm(gc, crowd));
                    Line($"Feet felt for the ground {RaysAFrame():0.0} times a frame");
                    if (count == 0) continue;
                    Chase(gc, crowd);
                    float asked = Time.realtimeSinceStartup;
                    yield return Seconds(1.2f);
                    yield return Capture($"horde_{when}_{count}_chasing");
                    rays = HumanoidRig.GroundRays;
                    since = Time.frameCount;
                    yield return MeasureFrames($"avenue by {when}, {count} infected chasing", HordeSeconds, () => Chase(gc, crowd));
                    Line($"Feet felt for the ground {RaysAFrame():0.0} times a frame");
                    float distance = crowd.Min(z => Vec3.DistanceXZ(z.Position, s.Player.Position));
                    Check(distance < 4f, $"After {Time.realtimeSinceStartup - asked:0} s of chase the nearest is {distance:0.0} m away");
                    int stuck = crowd.Count(z => gc.Sync.ZombieViewOf(z.Id) is ZombieView v && !v.OnNavMesh);
                    Check(stuck <= count / 20, $"{stuck} of {count} bodies off the NavMesh");
                    yield return Capture($"horde_{when}_{count}_arrived");
                }
            }

            yield return HordeLooks(gc, here, down);
            yield return LivingStreet(gc, here, down);
            RemoveZombies(gc);
            s.World.Population.Groups.Clear();
            s.Threats.SpawningEnabled = false;
        }

        /// <summary>A point of the ground on one arm of the avenue's junction.</summary>
        private static Vec3 Avenue(GameSession s, int arm, float along, float across)
        {
            Vec3 p = NorthbridgeJunction.Point(arm, along, across);
            return s.World.Layout.Ground(p.X, p.Z);
        }

        /// <summary>Infected in rows down the avenue, every tenth a runner, all on the NavMesh.</summary>
        private static List<ZombieState> Crowd(GameController gc, int count)
        {
            GameSession s = gc.Session;
            var rng = new DeterministicRandom(4411);
            var crowd = new List<ZombieState>();
            for (int i = 0; crowd.Count < count && i < count * 6; i++)
            {
                Vec3 p = Avenue(s, 1, 6f + i % (count + 7) * 80f / (count + 7), rng.Range(-7f, 7f));
                if (!NavMesh.SamplePosition(p.ToUnity(), out NavMeshHit hit, 2f, NavMesh.AllAreas)) continue;
                ZombieState z = s.Zombies.Spawn(hit.position.ToSim(), crowd.Count % 10 == 9 ? "runner" : "wanderer", rng);
                z.IdleTimer = 1000f;
                crowd.Add(z);
            }
            return crowd;
        }

        /// <summary>
        /// Everyone keeps standing, whatever they see. They still perceive and decide, as a crowd does whose frame time is
        /// measured, so the one next to the survivor may strike before it is called off: that must not kill them.
        /// </summary>
        private static void Calm(GameController gc, List<ZombieState> crowd)
        {
            Unharmed(gc);
            foreach (ZombieState z in crowd)
            {
                z.Mode = ZombieMode.Idle;
                z.IdleTimer = 1000f;
                z.LastKnownTarget = z.Position;
            }
        }

        /// <summary>Whole again, also what would bleed on: a wound is not healed by health, and many of them kill within a picture.</summary>
        private static void Unharmed(GameController gc)
        {
            gc.Session.Player.Vitals.Health = 100f;
            gc.Session.Player.Vitals.Wounds.Clear();
        }

        private static void Chase(GameController gc, List<ZombieState> crowd)
        {
            PlayerState player = gc.Session.Player;
            Unharmed(gc);
            foreach (ZombieState z in crowd)
            {
                if (z.IsDead || z.Mode == ZombieMode.Attack) continue;
                z.Mode = ZombieMode.Chase;
                z.LastKnownTarget = player.Position;
                z.TimeSinceSeen = 0f;
            }
        }

        private IEnumerator WaitForBodies(GameController gc)
        {
            float start = Time.realtimeSinceStartup, worst = 0f;
            yield return Seconds(0.6f);
            while (gc.Sync.ZombiesWaiting > 0 && Time.realtimeSinceStartup - start < P(20f))
            {
                worst = Mathf.Max(worst, Time.unscaledDeltaTime);
                yield return null;
            }
            Line($"Bodies ready after {Time.realtimeSinceStartup - start:0.0} s, longest frame {worst * 1000f:0} ms");
        }

        /// <summary>Twelve infected side by side just as they come, one id after the other, and four runners behind them.</summary>
        private IEnumerator HordeLooks(GameController gc, Vec3 here, Vec3 down)
        {
            GameSession s = gc.Session;
            RemoveZombies(gc);
            SkipTo(gc, 12.5);
            yield return Seconds(0.8f);
            StandAndLook(gc, here.ToUnity(), down.ToUnity());
            var rng = new DeterministicRandom(11);
            var row = new List<ZombieState>();
            float heading = NorthbridgeJunction.Heading(1) + 180f;
            for (int i = 0; i < 16; i++)
            {
                bool runner = i >= 12;
                ZombieState z = s.Zombies.Spawn(s.World.Layout.Ground(here.X, here.Z), runner ? "runner" : "wanderer", rng);
                z.Position = z.Home = Avenue(s, 3, 5f - i / 6 * 2f, -5.5f + i % 6 * 2f + i / 6 % 2 + (runner ? 1f : 0f));
                z.Yaw = heading;
                row.Add(z);
            }
            yield return WaitForBodies(gc);
            Calm(gc, row);
            // They stand for their picture instead of wandering off or coming nearer.
            foreach (ZombieState z in row) s.Zombies.Hold(z.Id, 60f);
            yield return Seconds(1.2f);
            // From in front of them: the view down the avenue shows only the first of the row.
            Vector3 middle = row.Aggregate(Vector3.zero, (sum, z) => sum + z.Position.ToUnity()) / row.Count, before = middle + Quaternion.Euler(0f, heading, 0f) * Vector3.forward * 7.2f + Vector3.up * 2.5f;
            Camera front = new GameObject("Tour front camera").AddComponent<Camera>();
            front.CopyFrom(gc.CameraRig.Camera);
            front.fieldOfView = 52f;
            front.depth = gc.CameraRig.Camera.depth + 1f;
            CameraSetup.EnablePostProcessing(front);
            front.transform.SetPositionAndRotation(before, Quaternion.LookRotation(middle + Vector3.up * 0.9f - before));
            // The cars drive and wait where the row was put; whoever stands in one would look out of its roof.
            List<Renderer> cars = WithoutCars(gc, middle, 45f);
            yield return Capture("horde_looks");
            foreach (Renderer r in cars)
                if (r != null) r.enabled = true;
            UnityEngine.Object.Destroy(front.gameObject);
            List<ZombieView> walkers = row.Take(12).Select(z => gc.Sync.ZombieViewOf(z.Id)).Where(v => v != null).ToList();
            int models = walkers.Select(v => v.Rig.ModelName).Distinct().Count();
            int outfits = row.Take(12).Select(z => ZombieView.PaletteOf(z)).Select(p => $"{p.Model}:{p.Dye}").Distinct().Count();
            Check(walkers.Count == 12 && models >= 6, $"{models} different models and {outfits} outfits among {walkers.Count} infected side by side");
            int runners = row.Skip(12).Select(z => gc.Sync.ZombieViewOf(z.Id)).Count(v => v != null && ZombieView.PaletteOf(s.World.Zombies[v.Id]).Runner);
            Check(runners == 4, $"{runners} runners in soaked clothes behind them");
            List<string> twins = row.Select(z => gc.Sync.ZombieViewOf(z.Id)).Where(v => v != null && InTheSurvivorsClothes(gc, v)).Select(v => v.Rig.ModelName).ToList();
            Check(twins.Count == 0, twins.Count == 0 ? "None of them wears the survivor's suit" : "In the survivor's suit: " + string.Join(", ", twins));
        }

        /// <summary>Whether somebody wears the very suit the survivor wears, which is his alone.</summary>
        private static bool InTheSurvivorsClothes(GameController gc, Component body)
        {
            List<Texture> Suits(Component of) => of.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r => r.name.Contains("suit") && r.sharedMaterial != null)
                .Select(r => r.sharedMaterial.GetTexture("_BaseMap")).ToList();
            return Suits(body).Intersect(Suits(gc.Player)).Any();
        }

        /// <summary>The population itself: nobody appears in the picture, a loud noise empties the streets, a horde is heard before it is seen.</summary>
        private IEnumerator LivingStreet(GameController gc, Vec3 here, Vec3 down)
        {
            GameSession s = gc.Session;
            RemoveZombies(gc);
            // The fifth day, late in the evening.
            s.World.Clock.Advance(System.Math.Max(0.0, 96.0 * s.World.Clock.SecondsPerGameHour - s.World.Clock.ElapsedSeconds));
            SkipTo(gc, 23.0);
            StandAndLook(gc, here.ToUnity(), down.ToUnity());
            yield return Seconds(1f);
            int born = 0, seen = 0;
            var warnings = new List<string>();
            using System.IDisposable spawned = s.Events.Subscribe<ZombieSpawned>(e =>
            {
                if (!s.World.Zombies.TryGetValue(e.ZombieId, out ZombieState z)) return;
                born++;
                if (Vec3.Distance(z.Position, s.Player.Position) < InfectedPopulation.DrawnDistance && s.Threats.IsInView(z.Position)) seen++;
            });
            using System.IDisposable warned = s.Events.Subscribe<ThreatWarningIssued>(e => warnings.Add(e.Message));
            s.Threats.SpawningEnabled = true;
            yield return Alive(gc, 20f, null);
            Check(born > 10 && seen == 0, $"{born} infected stepped out around the survivor, {seen} of them in the picture; {s.Zombies.AliveCount} of at most {s.Population.ActiveCap} about");
            yield return Capture("horde_living_street");
            yield return MeasureFrames($"avenue at night with its own {s.Zombies.AliveCount} infected", HordeSeconds, () => Unharmed(gc));

            s.EmitNoise(s.World.Layout.Ground(here.X, here.Z), 90f, "device");
            int drawn = s.World.Population.Groups.Sum(g => g.Count);
            Check(drawn > 4 && warnings.Any(w => w.Contains("noise carries")), $"A blast draws {drawn} more out of the streets: {warnings.LastOrDefault()}");
            yield return Alive(gc, 30f, null);
            yield return Capture("horde_after_the_blast");

            warnings.Clear();
            InfectedGroup horde = null;
            for (int i = 0; i < 20 && horde == null; i++) horde = s.Population.GatherHorde(s.Now, s.World.Clock.SecondsPerGameHour);
            if (horde == null)
            {
                Check(false, "The streets around hold enough for a horde");
                yield break;
            }
            horde.Position = Avenue(s, 1, 215f, 0f);
            horde.Goal = Avenue(s, 3, 160f, 0f);
            horde.MovesAt = s.Now;
            horde.EndsAt = s.Now + 3600.0;
            int strong = horde.Count;
            yield return Alive(gc, 60f, () => s.World.Zombies.Values.Count(z => z.Group == horde.Id && Vec3.DistanceXZ(z.Position, s.Player.Position) < 60f) > 5);
            Check(warnings.Any(w => w.Contains("horde")), $"A horde of {strong} is announced: {warnings.LastOrDefault()}");
            Check(seen == 0, $"and still nobody appeared in the picture ({seen} of {born})");
            StandAndLook(gc, gc.Player.transform.position, horde.Position.ToUnity());
            yield return Alive(gc, 0.8f, null);
            // Over the survivor's shoulder and higher up, whatever wall the usual camera has behind it.
            Vector3 me = gc.Player.transform.position, comes = Flat(horde.Position.ToUnity() - me).normalized;
            Camera high = SideCamera(gc);
            Look(high, me - comes * 4.2f + Vector3.Cross(Vector3.up, comes) * 1.6f + Vector3.up * 2.9f, me + comes * 9f + Vector3.up * 0.8f);
            high.enabled = true;
            Check(!s.Player.Vitals.IsDead, "The survivor lives to see it");
            yield return Capture("horde_arrives");
            UnityEngine.Object.Destroy(high.gameObject);
            yield return MeasureFrames("a horde on the avenue at night", HordeSeconds, () => Unharmed(gc));
            // Nobody keeps the survivor whole any more: the streets give out no others, or whatever scene comes next begins with a dead one.
            s.Threats.SpawningEnabled = false;
            RemoveZombies(gc);
        }

        /// <summary>Waits with the survivor unharmed until something happens or the time is up.</summary>
        private IEnumerator Alive(GameController gc, float seconds, System.Func<bool> until)
        {
            double end = gc.Session.Now + seconds;
            float limit = Time.realtimeSinceStartup + P(seconds * 3f);
            while (gc.Session.Now < end && Time.realtimeSinceStartup < limit && (until == null || !until()))
            {
                Unharmed(gc);
                yield return null;
            }
        }
    }
}
