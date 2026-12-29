using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace Afterfall.Domain.World
{
    /// <summary>What hangs at a window from the start.</summary>
    public enum WindowDress
    {
        None,

        /// <summary>A pair of curtains, open.</summary>
        Curtains,

        /// <summary>A roller blind, a third of the way down.</summary>
        Blind,

        /// <summary>A blind that is down (a bathroom's).</summary>
        BlindDown
    }

    /// <summary>One window of a building plan, in the plan's frame.</summary>
    public sealed class PlanWindow
    {
        /// <summary>
        /// Names it in saves: the plan, the floor, the side of the house and where along it the window is, in decimetres. It
        /// depends on nothing but where the window is, so it stays the same however the plan lists its walls.
        /// </summary>
        public string Key;

        public BuildingPlan Plan;
        public PlanWall Wall;
        public PlanOpening Opening;
        public WindowDress Dress;

        /// <summary>Its middle, in the middle of the wall, and which way is out.</summary>
        public float X, Z, OutX, OutZ;

        public int Floor => Wall.Floor;
        public float Width => Opening.Width;

        /// <summary>A pane set in its frame for good: a shop's display, a hall's tall windows. It does not open.</summary>
        public bool Fixed => Opening.Width > 2f || Opening.Top - Opening.Bottom > 1.7f;

        /// <summary>Whether its curtains or blind start drawn.</summary>
        public bool DrawnAtFirst => Dress == WindowDress.BlindDown;
    }

    /// <summary>The windows of a building plan, worked out once per plan (safe on worker threads).</summary>
    public static class PlanWindows
    {
        public const string Tag = ":window:";

        private static readonly ConditionalWeakTable<BuildingPlan, PlanWindow[][]> Known = new ConditionalWeakTable<BuildingPlan, PlanWindow[][]>();
        private static readonly PlanWindow[] None = new PlanWindow[0];

        /// <summary>The windows of one floor.</summary>
        public static PlanWindow[] On(BuildingPlan plan, int floor)
        {
            PlanWindow[][] floors = Known.GetValue(plan, Find);
            return floor >= 0 && floor < floors.Length ? floors[floor] : None;
        }

        /// <summary>The window in one opening of a wall, or null.</summary>
        public static PlanWindow Of(BuildingPlan plan, PlanWall wall, PlanOpening opening)
        {
            foreach (PlanWindow w in On(plan, wall.Floor))
                if (w.Opening == opening) return w;
            return null;
        }

        /// <summary>The window a key names, or null when the plan has none there.</summary>
        public static PlanWindow Find(BuildingPlan plan, string key)
        {
            if (!TryKey(key, out string id, out int floor) || id != plan.Id) return null;
            foreach (PlanWindow w in On(plan, floor))
                if (w.Key == key) return w;
            return null;
        }

        /// <summary>The plan and the floor a window's key names; false for any other key.</summary>
        public static bool TryKey(string key, out string plan, out int floor)
        {
            plan = "";
            floor = -1;
            int at = key == null ? -1 : key.IndexOf(Tag, StringComparison.Ordinal), end = at < 0 ? -1 : key.IndexOf(':', at + Tag.Length);
            if (end < 0 || !int.TryParse(key.Substring(at + Tag.Length, end - at - Tag.Length), NumberStyles.None, CultureInfo.InvariantCulture, out floor)) return false;
            plan = key.Substring(0, at);
            return true;
        }

        /// <summary>Where along the front (metres from its middle, to the decimetre) the ground floor window is that a key names; false for any other window.</summary>
        public static bool TryFront(string key, out float along)
        {
            along = 0f;
            const string front = Tag + "0:n";
            int at = key == null ? -1 : key.IndexOf(front, StringComparison.Ordinal);
            if (at < 0) return false;
            int from = at + front.Length, end = key.IndexOf('.', from);
            if (!int.TryParse(key.Substring(from, (end < 0 ? key.Length : end) - from), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int decimetres)) return false;
            along = decimetres * 0.1f;
            return true;
        }

        private static PlanWindow[][] Find(BuildingPlan plan)
        {
            var floors = new PlanWindow[Math.Max(1, plan.Floors)][];
            var used = new HashSet<string>(StringComparer.Ordinal);
            for (int f = 0; f < floors.Length; f++)
            {
                var list = new List<PlanWindow>();
                foreach (PlanWall wall in plan.Walls)
                {
                    if (wall.Floor != f || !wall.Exterior) continue;
                    float out_ = wall.AlongX ? Math.Sign(wall.Z0) : Math.Sign(wall.X0);
                    char side = wall.AlongX ? out_ > 0f ? 'n' : 's' : out_ > 0f ? 'e' : 'w';
                    foreach (PlanOpening o in wall.Openings)
                    {
                        if (o.Kind != PlanOpeningKind.Window) continue;
                        BuildingPlanValidator.OpeningCentre(wall, o, out float x, out float z);
                        int along = (int)Math.Round((wall.AlongX ? x : z) * 10f);
                        string key = plan.Id + Tag + f.ToString(CultureInfo.InvariantCulture) + ":" + side + along.ToString(CultureInfo.InvariantCulture);
                        // Two walls on one side that lie in line (a porch in front of a nave): the deeper one is told apart.
                        string own = key;
                        for (int n = 2; !used.Add(own); n++) own = key + "." + n.ToString(CultureInfo.InvariantCulture);
                        list.Add(new PlanWindow
                        {
                            Key = own, Plan = plan, Wall = wall, Opening = o, X = x, Z = z, OutX = wall.AlongX ? 0f : out_, OutZ = wall.AlongX ? out_ : 0f,
                            Dress = DressOf(plan, wall, x, z)
                        });
                    }
                }
                floors[f] = list.ToArray();
            }
            return floors;
        }

        // Homes furnished to the coast's standard have something at their windows; what depends on the room.
        internal static WindowDress DressOf(BuildingPlan plan, PlanWall wall, float x, float z)
        {
            if (!plan.DomesticRevision) return WindowDress.None;
            float inside = -Math.Sign(wall.AlongX ? wall.Z0 : wall.X0) * 0.46f;
            switch (plan.RoomAt(wall.Floor, wall.AlongX ? x : x + inside, wall.AlongX ? z + inside : z)?.Function)
            {
                case "bathroom":
                case "cloakroom": return WindowDress.BlindDown;
                case "utility":
                case "kitchen":
                case "kitchen-diner": return WindowDress.Blind;
                case "front room":
                case "living kitchen":
                case "bedroom":
                case "main bedroom":
                case "studio":
                case "hotel room": return WindowDress.Curtains;
                default: return WindowDress.None;
            }
        }
    }
}
