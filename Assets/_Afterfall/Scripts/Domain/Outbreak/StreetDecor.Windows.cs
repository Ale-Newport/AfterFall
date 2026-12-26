using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Outbreak
{
    // Windows that were nailed up or broken. From afar they are only drawn, like everything else the fall left. Once a building
    // stands for real they are the state of its windows (GameSession.FrontStands), so they behave as they look.
    public sealed partial class StreetDecor
    {
        /// <summary>Whether a piece is something that happened to a window.</summary>
        public static bool OnWindow(DecorPiece piece) => piece.Kind == DecorKind.BoardedWindow || piece.Kind == DecorKind.BrokenGlass;

        /// <summary>The windows of one building of a chunk that are boarded up or broken by a time.</summary>
        public List<DecorPiece> WindowsOf(ChunkContent c, PropPlacement building, double now)
        {
            int block = c.Blocks.IndexOf(building);
            List<DecorPiece> pieces = block < 0 ? new List<DecorPiece>() : Find(c, now, false, block);
            pieces.RemoveAll(p => !OnWindow(p));
            return pieces;
        }

        /// <summary>The window of the finished building that a piece is about; null where a wall inside took it away.</summary>
        public static PlanWindow WindowOf(BuildingPlan plan, DecorPiece piece)
        {
            foreach (PlanWindow w in PlanWindows.On(plan, 0))
                if (w.OutZ > 0f && Math.Abs(w.X - piece.Along) < StreetWindows.Near) return w;
            return null;
        }

        /// <summary>
        /// What a piece has made of its window. Whether it is latched is settled here as well: taking the planks off again is
        /// something that was done to it, and leaves a state behind.
        /// </summary>
        public static WindowState StateOf(DecorPiece piece, PlanWindow window, int seed)
        {
            var s = new WindowState { Drawn = window.DrawnAtFirst, Latch = WindowRules.Latched(seed, window, null), Found = true };
            if (piece.Kind == DecorKind.BoardedWindow) s.PlankHealth = PlankRules.MaxPlanks * PlankRules.PlankHealth;
            else WindowRules.Break(s);
            return s;
        }
    }

    /// <summary>
    /// What is known about the windows along a chunk's streets when its far view is made: the changed ones, and the buildings whose
    /// fronts are as they were left. Copies, safe on a worker thread.
    /// </summary>
    public sealed class StreetWindows
    {
        /// <summary>How far apart (m) the street and the finished plan may put the same window: they are worked out separately.</summary>
        internal const float Near = 0.15f;

        private readonly Dictionary<string, Dictionary<string, WindowState>> _changed = new Dictionary<string, Dictionary<string, WindowState>>(StringComparer.Ordinal);
        private readonly HashSet<string> _standing = new HashSet<string>(StringComparer.Ordinal);

        public static StreetWindows In(WorldState world, ChunkContent c)
        {
            var found = new StreetWindows();
            foreach (KeyValuePair<string, WindowState> kv in world.Windows)
            {
                if (!Within(kv.Key, c) || !PlanWindows.TryKey(kv.Key, out string plan, out _)) continue;
                if (!found._changed.TryGetValue(plan, out Dictionary<string, WindowState> windows)) found._changed[plan] = windows = new Dictionary<string, WindowState>(StringComparer.Ordinal);
                windows[kv.Key] = kv.Value.Copy();
            }
            foreach (string plan in world.StandingFronts)
                if (Within(plan, c)) found._standing.Add(plan);
            if (world.Home?.Plan != null) found._standing.Add(world.Home.Plan);
            if (world.Safehouse?.Plan != null) found._standing.Add(world.Safehouse.Plan);
            foreach (PropPlacement b in world.HousesLivedIn(c)) found._standing.Add(BuildingPlans.CityBlockPlanId(b));
            return found;
        }

        public bool Any => _changed.Count > 0;

        /// <summary>The changed windows of a building by key; null when there are none.</summary>
        public Dictionary<string, WindowState> Of(string plan) => _changed.TryGetValue(plan, out Dictionary<string, WindowState> windows) ? windows : null;

        /// <summary>
        /// Whether what the fall did to a window is there to be seen: nobody has done anything to that window, and its building does
        /// not stand as it was left (nor is it the survivor's own).
        /// </summary>
        public bool Due(string plan, DecorPiece piece) => !_standing.Contains(plan) && At(plan, piece.Along) == null;

        /// <summary>Whether the glass of a broken window lies on the pavement before it.</summary>
        public bool Shattered(string plan, DecorPiece piece) => piece.Kind == DecorKind.BrokenGlass && (Due(plan, piece) || WindowRules.Broken(At(plan, piece.Along)));

        /// <summary>The state of the ground floor window at a place along the front, or null.</summary>
        private WindowState At(string plan, float along)
        {
            if (!_changed.TryGetValue(plan, out Dictionary<string, WindowState> windows)) return null;
            foreach (KeyValuePair<string, WindowState> kv in windows)
                if (PlanWindows.TryFront(kv.Key, out float x) && Math.Abs(x - along) < Near) return kv.Value;
            return null;
        }

        /// <summary>
        /// Whether a far view made with this will show a building's windows right once the building has given way to it, so that it
        /// need not be made again. <paramref name="traces"/>: the fall has got to windows of that front.
        /// </summary>
        public bool StillRight(WorldState world, string plan, bool traces)
        {
            bool own = world.IsOwnHouse(plan), forgotten = !own && world.StandingFronts.Contains(plan) && world.KnowsHouse(plan);
            if (traces && _standing.Contains(plan) != own) return false;
            Dictionary<string, WindowState> then = Of(plan), now = world.WindowsIn(plan);
            int left = then?.Count ?? 0;
            if (now != null)
                foreach (KeyValuePair<string, WindowState> kv in now)
                {
                    // What the fall did goes with the building (GameSession.FrontGone), and is painted from the street again.
                    if (forgotten && kv.Value.Found) continue;
                    if (then == null || !then.TryGetValue(kv.Key, out WindowState was) || !WindowRules.LooksLike(was, kv.Value)) return false;
                    left--;
                }
            return left == 0;
        }

        private static bool Within(string id, ChunkContent c)
        {
            if (!BuildingPlans.TryPlaceOf(id, out Vec3 at)) return false;
            const float size = WorldLayout.ChunkSize;
            return at.X > c.X * size - 1f && at.X < (c.X + 1) * size + 1f && at.Z > c.Z * size - 1f && at.Z < (c.Z + 1) * size + 1f;
        }
    }
}
