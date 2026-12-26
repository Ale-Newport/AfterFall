using System;
using Afterfall.Core;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.World;

namespace Afterfall.Domain.AI
{
    /// <summary>
    /// The uncommon infected, and where and when they turn up: none in the first two days, few ever, more in the places they
    /// come from. What each of them does is in archetypes.json and <see cref="ZombieSystem"/> (Kinds).
    /// </summary>
    public static class InfectedKinds
    {
        public const string Crawler = "crawler", Bloated = "bloated", Screamer = "screamer", Police = "armoured_police", Soldier = "armoured_soldier", Fire = "armoured_fire";

        /// <summary>All of them, in the order they are rolled for.</summary>
        public static readonly string[] All = { Crawler, Bloated, Screamer, Police, Soldier, Fire };

        /// <summary>Days the survivor and the outbreak both must be old before the first of them.</summary>
        public const double FirstDay = 2.0;

        /// <summary>The most of a street's infected that are uncommon, and of those around a station or a barracks.</summary>
        public const float MostShare = 0.08f, MostAtStation = 0.3f;

        /// <summary>How near a police station, a fire station or a barracks its people are met (m).</summary>
        public const float StationRange = 45f;

        /// <summary>
        /// Which uncommon kind an infected that steps out at a place is, or "" for an ordinary one. Always the same for one id,
        /// day and place, and drawn from a stream of its own. <paramref name="marching"/>: it goes with a group, which no crawler keeps up with.
        /// </summary>
        public static string Choose(WorldState w, EntityId id, Vec3 at, bool marching)
        {
            if (!w.Settings.UncommonInfected) return "";
            double days = DaysIn(w);
            if (days < FirstDay) return "";
            string place = CorpseRules.PlaceOf(w, at), station = StationNear(w.Layout, at);
            double roll = DeterministicRandom.Derive(w.Seed, "kind:" + id.Value).NextFloat();
            foreach (string kind in All)
            {
                roll -= Share(kind, place, station, days);
                if (roll >= 0.0) continue;
                return (marching && kind == Crawler) || Abroad(w, kind) >= MostAtOnce(kind) ? "" : kind;
            }
            return "";
        }

        /// <summary>
        /// The share of the infected at a place that are of a kind after <paramref name="days"/> days: from nothing on its first day
        /// to its full number some days later. <paramref name="station"/> is the kind that comes from a station close by.
        /// </summary>
        public static float Share(string kind, string place, string station, double days)
        {
            switch (kind)
            {
                case Crawler: return 0.028f * Grown(days, FirstDay, 5.0);
                case Bloated: return 0.018f * Grown(days, 4.0, 10.0) * (place == "medical" ? 1.8f : place == "wild" ? 0.5f : 1f);
                case Screamer: return 0.012f * Grown(days, 3.0, 9.0) * (place == "office" || place == "shop" ? 1.5f : place == "wild" || place == "farm" ? 0.3f : 1f);
                default:
                    if (kind == station) return 0.22f * Grown(days, FirstDay, 4.0);
                    return place == "wild" || place == "farm" ? 0f : 0.002f * Grown(days, 3.0, 8.0);
            }
        }

        private static float Grown(double days, double from, double full) => (float)Math.Max(0.0, Math.Min(1.0, 0.25 + 0.75 * (days - from) / (full - from))) * (days >= from ? 1f : 0f);

        /// <summary>Most of a kind among the bodies in the world: one screamer can be dealt with, five cannot.</summary>
        public static int MostAtOnce(string kind) => kind == Screamer ? 2 : kind == Bloated ? 4 : 6;

        private static int Abroad(WorldState w, string kind)
        {
            int n = 0;
            foreach (ZombieState z in w.Zombies.Values)
                if (z.Archetype == kind && !z.IsDead) n++;
            return n;
        }

        /// <summary>Days since the game began or the outbreak did, whichever is later: everybody gets their first two.</summary>
        public static double DaysIn(WorldState w)
        {
            double hours = w.Clock.GameHours;
            if (w.Outbreak.Started) hours = Math.Min(hours, (w.Clock.ElapsedSeconds - w.Outbreak.StartedAt) / w.Clock.SecondsPerGameHour);
            return hours / 24.0;
        }

        /// <summary>The kind that comes from a station or barracks near a point, or "".</summary>
        public static string StationNear(WorldLayout l, Vec3 at)
        {
            if (l == null) return "";
            string kind = "";
            float best = StationRange;
            foreach (PlacedPlan p in l.Plans)
            {
                string of = p.Plan.Use == Programme.PoliceStation ? Police : p.Plan.Use == Programme.FireStation ? Fire : p.Plan.Use == Programme.Barracks ? Soldier : "";
                if (of.Length == 0) continue;
                float d = Vec3.DistanceXZ(p.Origin, at) - 0.5f * Math.Min(p.Plan.Width, p.Plan.Depth);
                if (d >= best) continue;
                best = d;
                kind = of;
            }
            return kind;
        }
    }

    /// <summary>The gas of a bloated infected: first the body swells, then it bursts, and the cloud hangs over it for a while.</summary>
    public sealed class GasCloud
    {
        /// <summary>How wide the cloud is (m), how long the body swells before it, and how long it hangs there (seconds).</summary>
        public const float Radius = 2.6f, SwellSeconds = 1.8f, HangSeconds = 8f;

        /// <summary>What it does to whoever breathes it, a second: harm and sickness, and how ill it can make by itself.</summary>
        public const float Damage = 2.5f, Sickness = 4f, MostSickness = 40f;

        /// <summary>How far the burst is heard (m).</summary>
        public const float BurstNoise = 14f;

        public Vec3 Position { get; set; }

        /// <summary>The body it comes out of. Until it bursts the gas goes with it: a car may have thrown it.</summary>
        public EntityId Body { get; set; }

        /// <summary>Seconds until it bursts (0: it has).</summary>
        public float BurstsIn { get; set; } = SwellSeconds;

        /// <summary>Seconds the cloud still hangs there.</summary>
        public float Left { get; set; } = HangSeconds;

        public bool Hangs => BurstsIn <= 0f && Left > 0f;

        /// <summary>The middle of a body that lies there; its position is where its feet are.</summary>
        public static Vec3 MiddleOf(ZombieState z)
        {
            double yaw = z.Yaw * Math.PI / 180.0, way = z.FellForward ? 0.9 : -0.9;
            return z.Position + new Vec3((float)(Math.Sin(yaw) * way), 0f, (float)(Math.Cos(yaw) * way));
        }
    }

    public sealed partial class ZombieState
    {
        /// <summary>Seconds until the scream it draws breath for; 0 when it does not.</summary>
        public float ScreamIn { get; set; }

        /// <summary>Seconds before it can scream again.</summary>
        public float ScreamRest { get; set; }

        /// <summary>How far ahead of its feet a crawling body is counted (m): it grows as one that fell on its feet crawls on.</summary>
        public float Ahead { get; set; }
    }
}

namespace Afterfall.Domain.World
{
    public sealed partial class WorldState
    {
        /// <summary>Bodies about to burst and the gas over those that did.</summary>
        public System.Collections.Generic.List<AI.GasCloud> GasClouds { get; } = new System.Collections.Generic.List<AI.GasCloud>();

        /// <summary>The uncommon infected the survivor has met and been told about, in order.</summary>
        public System.Collections.Generic.SortedSet<string> KindsMet { get; } = new System.Collections.Generic.SortedSet<string>(StringComparer.Ordinal);
    }

    // Absent from older saves, which keep the two kinds they were made with.
    public sealed partial class GameSettings
    {
        /// <summary>Crawling, bloated, screaming and armoured infected turn up after the second day.</summary>
        public bool UncommonInfected { get; set; }
    }
}
