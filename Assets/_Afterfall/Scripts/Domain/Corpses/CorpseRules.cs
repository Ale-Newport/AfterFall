using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Threats;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Corpses
{
    /// <summary>The numbers of the dead: how long and how many lie about, what they do to the living, and the work they make.</summary>
    public static class CorpseRules
    {
        /// <summary>Seconds after a kill during which the body is still an infected that falls; then it is a corpse.</summary>
        public const float SettleSeconds = 3f;

        /// <summary>Game hours until a body is gone, once nobody looks.</summary>
        public const double KeepHours = 72.0;

        /// <summary>Most bodies in the world, and in one 64 m square of it. The oldest nobody can see go first.</summary>
        public const int MostBodies = 300, MostInSquare = 45;

        /// <summary>Nothing vanishes closer to the survivor than this, seen or not (m).</summary>
        public const float KeepNear = 30f;

        /// <summary>Most graves and ashes kept; a marked grave is never one that goes.</summary>
        public const int MostGraves = 120;

        // ------------------------------------------------------------------ the smell

        /// <summary>Game hours after which a body smells.</summary>
        public const double RipeHours = 12.0;

        /// <summary>How near rotting bodies make somebody ill, and how near their homes they weigh on the settlers (m).</summary>
        public const float SickRange = 12f, CampRange = 30f;

        /// <summary>Rotting bodies this near before anybody falls ill: one alone is only unpleasant.</summary>
        public const int SickFrom = 2;

        /// <summary>The settlers' morale for each rotting body near the camp, and the most of it.</summary>
        public const float CampMorale = -3f, CampMoraleMost = -12f;

        /// <summary>The settlers' morale after a burial near the camp.</summary>
        public const float BuriedMorale = 3f;

        /// <summary>
        /// Sickness points an hour that <paramref name="ripe"/> rotting bodies give somebody among them. The body clears eight an
        /// hour by itself, so two of them make ill slowly and a heap of them within half a day.
        /// </summary>
        public static float SicknessPerHour(int ripe) => ripe < SickFrom ? 0f : Math.Min(26f, 8f + 3f * (ripe - 1));

        public static bool IsRipe(CorpseState c, WorldState w) => !c.Burning && HoursDead(c, w) >= RipeHours;

        public static double HoursDead(CorpseState c, WorldState w) => (w.Clock.ElapsedSeconds - c.DiedAt) / w.Clock.SecondsPerGameHour;

        /// <summary>How many rotting bodies lie within <paramref name="range"/> metres of a place.</summary>
        public static int RipeNear(WorldState w, Vec3 at, float range)
        {
            int n = 0;
            foreach (CorpseState c in w.Corpses.Values)
                if (Vec3.Distance(c.Position, at) <= range && IsRipe(c, w)) n++;
            return n;
        }

        // ------------------------------------------------------------------ the work

        /// <summary>Seconds to go through somebody's pockets.</summary>
        public const float SearchSeconds = 3f;

        /// <summary>Seconds to dig a grave with a spade, the breath it costs a second, and how far it is heard (m).</summary>
        public const float BurySeconds = 16f, BuryStamina = 3f, DigNoise = 7f;

        /// <summary>The tool action that digs.</summary>
        public const string DigAction = "dig";

        /// <summary>Seconds to douse a body and set it alight, the decilitres of petrol that takes, and how long it burns.</summary>
        public const float DouseSeconds = 2.5f, BurnSeconds = 75f;

        public const int PetrolDl = 5;

        /// <summary>Fire goes over to bodies whose middles lie this near (m), after this many seconds.</summary>
        public const float CatchRange = 1.6f, CatchAfter = 6f;

        /// <summary>Seconds a fire takes to grow until it burns whoever stands in it, and how near that is (m).</summary>
        public const float FlareSeconds = 3f, FireRange = 1.1f;

        /// <summary>How fast the survivor walks with a body in tow, and how far behind it follows (m).</summary>
        public const float DragPace = 0.5f, DragReach = 0.75f;

        /// <summary>Length of a body from the heels to the crown (m): it lies from its position along its yaw.</summary>
        public const float Length = 1.75f;

        /// <summary>Which way a body lies from its feet, in the ground plane.</summary>
        public static Vec3 Along(CorpseState c)
        {
            double r = c.Yaw * Math.PI / 180.0, s = c.OnFace ? 1.0 : -1.0;
            return new Vec3((float)(Math.Sin(r) * s), 0f, (float)(Math.Cos(r) * s));
        }

        /// <summary>The middle of a body, about where its pockets are.</summary>
        public static Vec3 Middle(CorpseState c) => c.Position + Along(c) * (Length * 0.5f);

        // ------------------------------------------------------------------ making them

        /// <summary>The body an infected leaves once it has fallen.</summary>
        public static CorpseState Of(ZombieState z, WorldState w) => new CorpseState
        {
            Id = z.Id, Kind = z.Archetype, Look = z.Look, Position = z.Position, Yaw = z.Yaw, Fall = z.Fall, OnFace = z.FellForward,
            DiedAt = w.Clock.ElapsedSeconds - z.DeadTime, Place = PlaceOf(w, z.Position)
        };

        /// <summary>The body of somebody who died and does not get up again.</summary>
        public static CorpseState Of(EntityId id, string look, Vec3 at, float yaw, WorldState w) => new CorpseState
        {
            Id = id, Look = look, Position = at, Yaw = yaw, DiedAt = w.Clock.ElapsedSeconds, Place = PlaceOf(w, at)
        };

        /// <summary>The body of somebody with a name.</summary>
        public static CorpseState Of(ColonistState c, WorldState w)
        {
            CorpseState body = Of(c.Id, LookOf(c), c.Position, c.Yaw, w);
            body.Name = c.Name;
            return body;
        }

        /// <summary>
        /// Who a named person was, for the body or the infected they become: their key, and the outfit they wore unless the key
        /// tells it (a walker of the crossings).
        /// </summary>
        public static string LookOf(ColonistState c) =>
            c.SeedKey.StartsWith("survivor:street:", StringComparison.Ordinal) ? c.SeedKey : (c.SeedKey.Length > 0 ? c.SeedKey : "settler") + StreetPerson.OutfitMark + c.Id.Value % 3;

        /// <summary>
        /// Chooses the way a body lies, the same for as long as it lies there: by its id, or by who it was for people, whose body
        /// has another id than they had.
        /// </summary>
        public static uint PoseSeed(EntityId id) => unchecked((uint)id.Value * 2654435761u);

        public static uint PoseSeed(string look)
        {
            uint h = 2166136261u;
            foreach (char ch in look) h = unchecked((h ^ ch) * 16777619u);
            return h;
        }

        public static uint PoseSeed(CorpseState c) => c.WasInfected ? PoseSeed(c.Id) : PoseSeed(c.Look);

        /// <summary>
        /// The kind of place somebody died in, for what they had on them: "medical", "service" (police, fire station, barracks),
        /// "office", "work", "shop", "town", "farm" or "wild".
        /// </summary>
        public static string PlaceOf(WorldState w, Vec3 at)
        {
            WorldLayout l = w.Layout;
            if (l == null) return "town";
            PlacedPlan near = null;
            float best = 24f;
            foreach (PlacedPlan p in l.Plans)
            {
                if (p.Plan.Use == Programme.Standard || p.Plan.Use == Programme.Flats) continue;
                float d = Vec3.DistanceXZ(p.Origin, at) - 0.5f * Math.Min(p.Plan.Width, p.Plan.Depth);
                if (d >= best) continue;
                best = d;
                near = p;
            }
            if (near != null) return PlaceOf(near.Plan.Use);
            if (l.Chunks is BasinWorld basin) return basin.PlaceAt(at.X, at.Z);
            PoiInfo poi = l.PoiAt(at.X, at.Z);
            switch (poi?.Kind)
            {
                case null: return "wild";
                case "farm": return "farm";
                case "workshop":
                case "substation":
                case "quarry": return "work";
                case "fuel": return "shop";
                default: return "town";
            }
        }

        private static string PlaceOf(Programme use)
        {
            switch (use)
            {
                case Programme.Hospital:
                case Programme.Clinic: return "medical";
                case Programme.FireStation:
                case Programme.PoliceStation:
                case Programme.Barracks: return "service";
                case Programme.School:
                case Programme.Library:
                case Programme.TownHall:
                case Programme.Terminal: return "office";
                case Programme.Works: return "work";
                default: return "shop";
            }
        }

        // ------------------------------------------------------------------ keeping them in bounds

        /// <summary>
        /// The next body to go, or null while all may stay: one that has lain too long, else the oldest where there are too many.
        /// Never one within <see cref="KeepNear"/> metres of the survivor, that they have hold of, or that <paramref name="seen"/> says can be seen.
        /// </summary>
        public static CorpseState NextToGo(WorldState w, Func<Vec3, bool> seen)
        {
            CorpseState gone = null;
            bool full = w.Corpses.Count > MostBodies;
            Dictionary<long, int> squares = null;
            if (w.Corpses.Count > MostInSquare)
            {
                squares = new Dictionary<long, int>();
                foreach (CorpseState c in w.Corpses.Values)
                {
                    long key = InfectedLand.KeyOf(c.Position);
                    squares.TryGetValue(key, out int n);
                    squares[key] = n + 1;
                }
            }
            foreach (CorpseState c in w.Corpses.Values)
            {
                bool over = full || HoursDead(c, w) > KeepHours || (squares != null && squares[InfectedLand.KeyOf(c.Position)] > MostInSquare);
                if (!over || c.Held || c.Burning) continue;
                if (gone != null && (c.DiedAt > gone.DiedAt || (c.DiedAt == gone.DiedAt && c.Id.Value > gone.Id.Value))) continue;
                if (w.Player != null && Vec3.DistanceXZ(c.Position, w.Player.Position) < KeepNear) continue;
                if (seen != null && seen(Middle(c) + new Vec3(0f, 0.3f, 0f))) continue;
                gone = c;
            }
            return gone;
        }
    }
}

namespace Afterfall.Domain.World
{
    public sealed partial class BasinWorld
    {
        /// <summary>Town, farmland or open country, read from the plan of the world (no chunk is made for it).</summary>
        internal string PlaceAt(float x, float z)
        {
            if (!IsCoast && x < BlockSize && z < BlockSize) return "town";
            if (CityDensity(x, z) > 0.08f) return "town";
            foreach (Village v in _villages)
                if (Vec3.DistanceXZ(v.Center, new Vec3(x, 0f, z)) < v.Radius) return "town";
            return Biome(x, z).Farm > 0.4f ? "farm" : "wild";
        }
    }
}
