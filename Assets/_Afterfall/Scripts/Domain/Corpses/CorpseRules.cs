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

        /// <summary>How ill the smell alone makes the survivor, and a settler (points of sickness).</summary>
        public const float MostSickness = 60f, MostSettlerSickness = 25f;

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

        /// <summary>Without petrol: a pyre of this much firewood under it.</summary>
        public const string PyreWood = "wood";

        public const int PyreWoods = 4;

        /// <summary>What a fire does to whoever stands in it, a second.</summary>
        public const float FireDamage = 6f;

        /// <summary>Fire goes over to bodies whose middles lie this near (m), after this many seconds.</summary>
        public const float CatchRange = 1.6f, CatchAfter = 6f;

        /// <summary>Seconds a fire takes to grow until it burns whoever stands in it, and how near that is (m).</summary>
        public const float FlareSeconds = 3f, FireRange = 1.1f;

        /// <summary>How fast the survivor walks with a body in tow, and how far behind it follows (m).</summary>
        public const float DragPace = 0.5f, DragReach = 0.35f;

        /// <summary>How near its feet somebody has to be to take hold, and how far off the hold slips (m).</summary>
        public const float HoldRange = 1.6f, SlipRange = 3f;

        /// <summary>Planks and nails for a marker, and how near the grave it is put up (m).</summary>
        public const int MarkerPlanks = 1, MarkerNails = 2;

        public const float GraveRange = 3f;

        /// <summary>Length of a body from the heels to the crown (m): it lies from its position along its yaw.</summary>
        public const float Length = 1.75f;

        /// <summary>Which way a body lies from its feet, in the ground plane.</summary>
        public static Vec3 Along(CorpseState c) => Along(c.Yaw, c.OnFace);

        public static Vec3 Along(float yaw, bool onFace)
        {
            double r = yaw * Math.PI / 180.0, s = onFace ? 1.0 : -1.0;
            return new Vec3((float)(Math.Sin(r) * s), 0f, (float)(Math.Cos(r) * s));
        }

        /// <summary>The middle of a body, about where its pockets are.</summary>
        public static Vec3 Middle(CorpseState c) => c.Position + Along(c) * (Length * 0.5f);

        /// <summary>How far apart bodies lie beside each other (m), and how far one goes for that as it falls.</summary>
        public const float LieApart = 0.5f, MostAside = 0.9f;

        /// <summary>
        /// Where the feet of a body that lies <paramref name="along"/> come to rest, so that it does not lie in one of the
        /// <paramref name="others"/>: where it falls when there is room, else the nearest place beside it, else the one with the
        /// most room. <paramref name="reach"/> says how far towards a place it gets (walls).
        /// </summary>
        public static Vec3 Beside(Vec3 feet, Vec3 along, IReadOnlyList<(Vec3 Feet, Vec3 Along)> others, Func<Vec3, Vec3> reach)
        {
            float most = Room(feet, along, others);
            Vec3 best = feet, side = new Vec3(along.Z, 0f, -along.X);
            for (int step = 1; step <= 3 && most < LieApart; step++)
                for (int way = 0; way < 8 && most < LieApart; way++)
                {
                    // To its sides first, then slantwise, last along its own length.
                    double turn = AsideTurns[way] * Math.PI / 180.0;
                    Vec3 at = reach(feet + (side * (float)Math.Cos(turn) + along * (float)Math.Sin(turn)) * (MostAside * step / 3f));
                    float room = Room(at, along, others);
                    if (room <= most + 0.01f) continue;
                    most = room;
                    best = at;
                }
            return best;
        }

        private static readonly int[] AsideTurns = { 0, 180, 45, 135, -45, -135, 90, -90 };

        /// <summary>The least distance between a body and those that lie around it, from ankles to neck (m).</summary>
        private static float Room(Vec3 feet, Vec3 along, IReadOnlyList<(Vec3 Feet, Vec3 Along)> others)
        {
            float least = float.MaxValue;
            for (int i = 0; i < others.Count; i++)
                for (float a = 0.15f; a < Length; a += 0.45f)
                    for (float b = 0.15f; b < Length; b += 0.45f)
                    {
                        Vec3 p = feet + along * a, q = others[i].Feet + others[i].Along * b;
                        if (Math.Abs(p.Y - q.Y) < 0.8f) least = Math.Min(least, Vec3.DistanceXZ(p, q));
                    }
            return least;
        }

        /// <summary>
        /// Draws a body behind somebody who has it by the ankles: the feet come after them, the rest follows the feet like a
        /// trailer.
        /// </summary>
        public static void Drag(CorpseState c, Vec3 to)
        {
            Vec3 feet = c.Position, back = new Vec3(feet.X - to.X, 0f, feet.Z - to.Z);
            float d = back.Magnitude;
            if (d <= DragReach) return;
            Vec3 head = feet + Along(c) * Length;
            Vec3 at = to + back * (DragReach / d);
            // Stairs and slopes: the feet are at the height of the feet they follow.
            at.Y = to.Y;
            Vec3 along = new Vec3(head.X - at.X, 0f, head.Z - at.Z);
            c.Position = at;
            if (along.Magnitude > 0.05f) c.Yaw = YawOf(along, c.OnFace);
        }

        /// <summary>The yaw of a body whose head lies <paramref name="along"/> from its feet.</summary>
        private static float YawOf(Vec3 along, bool onFace)
        {
            float s = onFace ? 1f : -1f;
            return (float)(Math.Atan2(along.X * s, along.Z * s) * 180.0 / Math.PI);
        }

        /// <summary>Turns a body on its back where it lies.</summary>
        public static void TurnOver(CorpseState c)
        {
            if (!c.OnFace) return;
            Vec3 along = Along(c);
            c.OnFace = false;
            c.Yaw = YawOf(along, false);
        }

        /// <summary>Whether a spade goes into the ground here: not through a floor, a road or a pavement, and not into water.</summary>
        public static bool SoftGround(WorldLayout l, Vec3 at)
        {
            if (l == null) return true;
            if (l.RoomAt(at, out _) != null || l.IsWater(at.X, at.Z)) return false;
            foreach (RoadPath r in l.Roads)
            {
                if (!r.Paved && !r.Rail) continue;
                float half = r.Width * 0.5f + (r.HasPavements ? 3f : 0.4f);
                for (int i = 0; i + 1 < r.Points.Count; i++)
                {
                    Vec3 a = r.Points[i], b = r.Points[i + 1];
                    if (Math.Min(a.X, b.X) > at.X + half || Math.Max(a.X, b.X) < at.X - half || Math.Min(a.Z, b.Z) > at.Z + half || Math.Max(a.Z, b.Z) < at.Z - half) continue;
                    if (WorldLayout.DistanceToSegmentXZ(at.X, at.Z, a, b, out _) < half) return false;
                }
            }
            return true;
        }

        // ------------------------------------------------------------------ making them

        /// <summary>The body an infected leaves once it has fallen. One that <paramref name="crawled"/> lies as it crawled, its feet behind it.</summary>
        public static CorpseState Of(ZombieState z, WorldState w, bool crawled)
        {
            var c = new CorpseState
            {
                Id = z.Id, Kind = z.Archetype, Look = z.Look, Position = z.Position, Yaw = z.Yaw, Fall = z.Fall, OnFace = z.FellForward || crawled,
                DiedAt = w.Clock.ElapsedSeconds - z.DeadTime, Place = PlaceOf(w, z.Position)
            };
            if (crawled) c.Position -= Along(c) * z.Ahead;
            return c;
        }

        /// <summary>The body of somebody who died and does not get up again.</summary>
        public static CorpseState Of(EntityId id, string look, Vec3 at, float yaw, WorldState w) => new CorpseState
        {
            Id = id, Look = look, Position = at, Yaw = yaw, DiedAt = w.Clock.ElapsedSeconds, Place = PlaceOf(w, at)
        };

        /// <summary>Whether somebody who faces <paramref name="yaw"/> and is thrown <paramref name="along"/> comes to lie on their face.</summary>
        public static bool FallsOnFace(float yaw, Vec3 along)
        {
            double a = yaw * Math.PI / 180.0;
            return along.X * Math.Sin(a) + along.Z * Math.Cos(a) > 0.0;
        }

        /// <summary>The body of somebody with a name.</summary>
        public static CorpseState Of(ColonistState c, WorldState w)
        {
            CorpseState body = Of(c.Id, LookOf(c), c.Position, c.Yaw, w);
            body.Fall = c.Fall;
            body.OnFace = c.FellForward;
            body.Name = c.Name;
            body.Bitten = ColonySystem.KilledByInfected(c);
            return body;
        }

        /// <summary>How the key of a survivor of the world begins.</summary>
        private const string Survivor = "survivor:";

        /// <summary>
        /// The dead with a name in a game from before looks went by names: a body that does not fit its name gets one that does, as
        /// the living do (<see cref="ColonySystem.DressOldPeople"/>). Nobody else who lies there changes.
        /// </summary>
        public static void DressOldDead(WorldState w)
        {
            var wrong = new List<CorpseState>();
            foreach (CorpseState c in w.Corpses.Values)
            {
                // Only what LookOf wrote, then or now, says what somebody with a name looked like.
                if (c.Name.Length == 0 || (c.Look.IndexOf(StreetPerson.OutfitMark, StringComparison.Ordinal) < 0 && !c.Look.StartsWith(Survivor, StringComparison.Ordinal))) continue;
                int had = PersonLook.Read(c.Look);
                if (PersonLook.OfOldGames(had) && PersonLook.Female(had) != (SurvivorSeeds.IsWoman(c.Name) ?? PersonLook.Female(had))) wrong.Add(c);
            }
            wrong.Sort((a, b) => a.Id.Value.CompareTo(b.Id.Value));
            foreach (CorpseState c in wrong)
            {
                var around = new List<int>();
                foreach (CorpseState other in w.Corpses.Values)
                    if (other != c && other.Name.Length > 0 && Vec3.DistanceXZ(other.Position, c.Position) < PersonLook.Together) around.Add(PersonLook.Read(other.Look));
                int mark = c.Look.LastIndexOf(StreetPerson.OutfitMark, StringComparison.Ordinal);
                string key = mark > 0 ? c.Look.Substring(0, mark) : c.Look;
                c.Look = key + StreetPerson.OutfitMark + PersonLook.Choose(key.StartsWith(Survivor, StringComparison.Ordinal) ? key : c.Name, SurvivorSeeds.IsWoman(c.Name), around);
            }
        }

        /// <summary>
        /// Who a named person was, for the body or the infected they become: their key and what they look like.
        /// </summary>
        public static string LookOf(ColonistState c) => (c.SeedKey.Length > 0 ? c.SeedKey : "settler") + StreetPerson.OutfitMark + c.Outfit;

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
