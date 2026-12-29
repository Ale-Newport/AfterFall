using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Events;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;
using UnityEngine.AI;

namespace Afterfall.Presentation
{
    // The people of a living street when infected come down it, in a game without an outbreak: part of the scene "horde".
    public sealed partial class AutoTour
    {
        private IEnumerator Bystanders(GameController gc, Vec3 here, Vec3 down)
        {
            GameSession s = gc.Session;
            StreetTraffic traffic = s.Traffic;
            OutbreakState streets = s.World.Outbreak;
            if (s.Outbreak != null)
            {
                Line("An outbreak runs in this game already: run the scene horde by itself, or first, to see the people of a living street.");
                yield break;
            }
            Vec3 heart = Avenue(s, 1, 24f, 0f);
            List<ColonistState> Named() => s.World.Colonists.Values.Where(c => !c.Recruited && Vec3.DistanceXZ(c.Position, heart) < 60).ToList();
            bool Afraid(ColonistState c) => streets.Scared.ContainsKey(c.Id.Value) || streets.Hidden.Contains(c.Id.Value) || streets.Lying.ContainsKey(c.Id.Value);
            int Out() => traffic.Nearby.Count(d => d.OnStreet && Vec3.DistanceXZ(d.Position, heart) < 60) + Named().Count(c => !Afraid(c));

            SkipTo(gc, 12.5);
            RemoveZombies(gc);
            Unhurt(gc);
            StandAndLook(gc, here.ToUnity(), down.ToUnity());
            // They come with the streets around, a moment after the survivor.
            yield return Until(() => gc.Chunks == null || gc.Chunks.CompleteAround(heart.ToUnity().ToWorld(), 130f), P(40f));
            Check(gc.Chunks == null || gc.Chunks.CompleteAround(heart.ToUnity().ToWorld(), 130f), "The avenue stands with everything on it before its people are looked at");
            yield return Until(() => Named().Count > 6, 40);
            int everyone = Named().Count + traffic.Nearby.Count(d => d.HasPedestrian && Vec3.DistanceXZ(d.A, heart) < 60);
            yield return Until(() => Out() >= everyone - 1, 60);
            int before = Out(), cars = traffic.NearbyCars.Count(c => c.OnDuty);
            Check(before > 4, $"{before} of {everyone} people are out on the avenue, {cars} cars about, no outbreak ({s.World.Settings.Outbreak})");

            Film(gc, true);
            Vector3 mid = heart.ToUnity() + Vector3.up;
            List<Vector3> heads = traffic.Nearby.Where(d => d.OnStreet && Vec3.DistanceXZ(d.Position, heart) < 45).Select(d => d.Position).Concat(Named().Select(c => c.Position))
                .Select(p => p.ToUnity() + Vector3.up * 1.3f).ToList();
            GroupIn(heads, 14, out Vector3 among);
            Vec3 at = Vector3.Lerp(mid, among, 0.6f).ToSim(), eye = EyeFor(gc, at.ToUnity(), heads, 15, 2.2f, NorthbridgeJunction.Heading(3), 55, out _).ToSim();
            PlaceCamera(gc, eye, at, 55);
            yield return Seconds(1f);
            yield return Capture("horde_people_before");

            // Thirty of them come round the bend, on the way to the survivor.
            var rng = new DeterministicRandom(907);
            var crowd = new List<ZombieState>();
            for (int i = 0; crowd.Count < 30 && i < 200; i++)
            {
                Vec3 p = Avenue(s, 1, rng.Range(56f, 92f), rng.Range(-6f, 6f));
                if (!NavMesh.SamplePosition(p.ToUnity(), out NavMeshHit hit, 2f, NavMesh.AllAreas)) continue;
                crowd.Add(s.Zombies.Spawn(hit.position.ToSim(), crowd.Count % 10 == 9 ? "runner" : "wanderer", rng));
            }
            double came = s.Now;
            var told = new List<string>();
            using System.IDisposable heard = s.Events.Subscribe<Notification>(e => told.Add(e.Message));
            int Running() => traffic.People.Count(p => p.Mood == StreetMood.Flee) + Named().Count(c => c.HasMoveTarget && Afraid(c));
            float end = Time.realtimeSinceStartup + P(20f);
            while (Running() < 3 && Time.realtimeSinceStartup < end)
            {
                Chase(gc, crowd);
                yield return null;
            }
            Check(Running() >= 3, $"{Running()} people run {s.Now - came:0.0} s after {crowd.Count} infected came round the bend");
            // The slower ones have seen them too by now.
            end = Time.realtimeSinceStartup + P(1.2f);
            while (Time.realtimeSinceStartup < end)
            {
                Chase(gc, crowd);
                yield return null;
            }
            Line($"{FilmRunners(gc, heart)} of {Running()} people running are in the picture");
            yield return Capture("horde_people_running");
            PlaceCamera(gc, eye, at, 55);
            yield return MeasureFrames("the avenue, people running from thirty infected", 6, () => Chase(gc, crowd));
            // The crowd has the street to itself.
            GroupIn(crowd.Select(z => z.Position.ToUnity() + Vector3.up * 1.2f).ToList(), 14, out Vector3 horde);
            PlaceCamera(gc, EyeFor(gc, horde, crowd.Select(z => z.Position.ToUnity() + Vector3.up * 1.2f).ToList(), 15, 2.4f, NorthbridgeJunction.Heading(3), 55, out _), horde, 55);
            yield return Capture("horde_people_gone");
            end = Time.realtimeSinceStartup + P(20f);
            while (s.Now - came < 20 && Time.realtimeSinceStartup < end)
            {
                Chase(gc, crowd);
                yield return null;
            }
            bool Beside(Vec3 p) => crowd.Any(z => !z.IsDead && Vec3.DistanceXZ(z.Position, p) < StreetTraffic.NoticeRadius);
            int standing = traffic.Nearby.Count(d => d.OnStreet && Beside(d.Position)) + Named().Count(c => !Afraid(c) && Beside(c.Position));
            Check(standing == 0, $"Nobody stands calmly beside the infected ({standing}); {Named().Count(c => streets.Hidden.Contains(c.Id.Value))} of {Named().Count} with names are behind a door, " +
                $"{streets.Lying.Count} caught, {traffic.People.Count(p => p.Mood == StreetMood.Shelter)} walkers inside, {traffic.People.Count(p => p.Mood == StreetMood.Down)} down");
            Line("Drivers: " + string.Join(", ", streets.Drivers.Values.GroupBy(d => d.Mood).Select(g => $"{g.Count()} {g.Key}")) + $"; {traffic.NearbyCars.Count(c => c.OnDuty)} of {cars} cars still driving");
            foreach (string line in told.Where(t => t.Contains("infected have caught"))) Line("The survivor is told: " + line);

            // Somebody behind a door, with the infected in the street.
            Film(gc, false);
            ColonistState hidden = Named().Where(c => streets.Hidden.Contains(c.Id.Value)).OrderBy(c => Vec3.DistanceXZ(c.Position, heart)).FirstOrDefault();
            if (hidden != null)
            {
                RemoveZombies(gc);
                Vec3 way = (heart - hidden.Position).Normalized;
                for (int i = 0; i < 3; i++) s.Zombies.Spawn(s.World.Layout.Ground(hidden.Position.X + way.X * (16 + 2 * i), hidden.Position.Z + way.Z * (16 + 2 * i)), "wanderer", rng);
                StandAndLook(gc, FreeSpotNear(gc, hidden.Position.ToUnity(), 1.4f), hidden.Position.ToUnity());
                yield return Alive(gc, 6f, () => told.Any(t => t.Contains("behind the door")));
                yield return Seconds(0.4f);
                Check(told.Any(t => t.Contains("behind the door")), $"{hidden.Name} speaks through the door: {told.LastOrDefault(t => t.Contains("behind the door"))}");
                yield return Capture("horde_behind_the_door");
            }

            // And when it is over they come back.
            RemoveZombies(gc);
            StandAndLook(gc, here.ToUnity(), down.ToUnity());
            float quiet = Time.realtimeSinceStartup;
            yield return Until(() => Out() >= Mathf.Max(3, before * 2 / 3), 100);
            Check(Out() >= Mathf.Max(3, before * 2 / 3), $"{Out()} of {before} are back {Time.realtimeSinceStartup - quiet:0} s after the last infected went");
            Film(gc, true);
            PlaceCamera(gc, eye, at, 55);
            yield return Seconds(0.5f);
            yield return Capture("horde_people_back");
            Film(gc, false);
        }
    }
}
