using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;

namespace Afterfall.Domain.World
{
    /// <summary>A window of a building that stands in the world.</summary>
    public readonly struct WindowSite
    {
        public WindowSite(PlacedPlan building, PlanWindow window)
        {
            Building = building;
            Window = window;
        }

        public PlacedPlan Building { get; }
        public PlanWindow Window { get; }
        public bool Valid => Window != null;
        public string Key => Window.Key;

        /// <summary>A place at it: <paramref name="along"/> metres along the wall from its middle, <paramref name="up"/> above the floor, <paramref name="outward"/> out of the wall's middle.</summary>
        public Vec3 At(float along, float up, float outward)
        {
            PlanWindow w = Window;
            Vec3 p = Building.ToWorld(w.X + w.OutX * outward + Math.Abs(w.OutZ) * along, w.Z + w.OutZ * outward + Math.Abs(w.OutX) * along, w.Floor);
            p.Y += up;
            return p;
        }

        /// <summary>The middle of the glass.</summary>
        public Vec3 Middle => At(0f, (Window.Opening.Bottom + Window.Opening.Top) * 0.5f, 0f);

        /// <summary>Where the feet of a climber are on top of the sill.</summary>
        public Vec3 OverSill => At(0f, Window.Opening.Bottom - WindowRules.Tuck, 0f);

        public float SillY => At(0f, Window.Opening.Bottom, 0f).Y;

        /// <summary>How far out of the wall's middle a point is; below 0 on the room's side.</summary>
        public float Outward(Vec3 p)
        {
            Building.ToPlan(p, out float x, out float z, out _);
            return (x - Window.X) * Window.OutX + (z - Window.Z) * Window.OutZ;
        }

        /// <summary>Metres on the ground from a point to the wall at this window; more where it stands beside the opening.</summary>
        public float DistanceTo(Vec3 p)
        {
            Building.ToPlan(p, out float x, out float z, out _);
            float dx = x - Window.X, dz = z - Window.Z;
            float off = Math.Max(0f, Math.Abs(dx * Window.OutX + dz * Window.OutZ) - Window.Wall.Thickness * 0.5f);
            float beside = Math.Max(0f, Math.Abs(dx * Window.OutZ) + Math.Abs(dz * Window.OutX) - Window.Width * 0.5f);
            return (float)Math.Sqrt(off * off + beside * beside);
        }
    }

    /// <summary>
    /// Finds windows of the buildings around the survivor (<see cref="WorldLayout.Plans"/>): by key, near a point, and between two
    /// points; and works out where a body stands before and after climbing through one.
    /// </summary>
    public sealed class WindowMap
    {
        private const float Body = 0.28f;

        private readonly WorldState _world;
        private readonly ContentDatabase _content;

        public WindowMap(WorldState world, ContentDatabase content)
        {
            _world = world;
            _content = content;
        }

        /// <summary>A steel shutter is down over this window (the street's shopfronts decide): nothing gets to it or through it.</summary>
        public Func<PlanWindow, bool> Shuttered { get; set; }

        public bool ShutterDown(PlanWindow w) => Shuttered != null && Shuttered(w);

        /// <summary>The window a key names, if its building stands near the survivor.</summary>
        public bool TryFind(string key, out WindowSite site)
        {
            site = default;
            if (_world.Layout == null || !PlanWindows.TryKey(key, out string plan, out _)) return false;
            foreach (PlacedPlan b in _world.Layout.Plans)
            {
                if (b.Plan.Id != plan) continue;
                PlanWindow w = PlanWindows.Find(b.Plan, key);
                if (w == null) return false;
                site = new WindowSite(b, w);
                return true;
            }
            return false;
        }

        /// <summary>The nearest window within <paramref name="reach"/> metres of a body's feet (sideways), on its floor, that <paramref name="want"/> accepts.</summary>
        public bool TryNearest(Vec3 at, float reach, Func<WindowSite, bool> want, out WindowSite site)
        {
            site = default;
            if (_world.Layout == null) return false;
            float best = reach;
            foreach (PlacedPlan b in _world.Layout.Plans)
            {
                if (!NearBuilding(b, at, reach, out float x, out float z)) continue;
                foreach (PlanWindow w in PlanWindows.On(b.Plan, FloorOf(b, at.Y)))
                {
                    float d = Sideways(w, x, z);
                    if (d >= best) continue;
                    var s = new WindowSite(b, w);
                    if (want != null && !want(s)) continue;
                    best = d;
                    site = s;
                }
            }
            return site.Valid;
        }

        /// <summary>
        /// The first window a straight line from one point to another passes through (both at the height that matters: an eye, a
        /// chest) that <paramref name="want"/> accepts.
        /// </summary>
        public bool TryBetween(Vec3 from, Vec3 to, Func<WindowSite, bool> want, out WindowSite site)
        {
            site = default;
            if (_world.Layout == null) return false;
            float first = 1f;
            foreach (PlacedPlan b in _world.Layout.Plans)
            {
                float reach = (b.Plan.Width + b.Plan.Depth) * 0.5f + 1f;
                if (Math.Min(from.X, to.X) > b.Origin.X + reach || Math.Max(from.X, to.X) < b.Origin.X - reach || Math.Min(from.Z, to.Z) > b.Origin.Z + reach || Math.Max(from.Z, to.Z) < b.Origin.Z - reach) continue;
                b.ToPlan(from, out float x0, out float z0, out _);
                b.ToPlan(to, out float x1, out float z1, out _);
                float hx = b.Plan.Width * 0.5f, hz = b.Plan.Depth * 0.5f;
                if ((x0 > hx && x1 > hx) || (x0 < -hx && x1 < -hx) || (z0 > hz && z1 > hz) || (z0 < -hz && z1 < -hz)) continue;
                float ground = b.Origin.Y + b.Plan.GroundFloorY;
                int low = (int)Math.Floor((Math.Min(from.Y, to.Y) - ground) / b.Plan.FloorHeight), high = (int)Math.Floor((Math.Max(from.Y, to.Y) - ground) / b.Plan.FloorHeight);
                for (int f = Math.Max(0, low); f <= Math.Min(b.Plan.Floors - 1, high); f++)
                    foreach (PlanWindow w in PlanWindows.On(b.Plan, f))
                    {
                        float a = (x0 - w.X) * w.OutX + (z0 - w.Z) * w.OutZ, c = (x1 - w.X) * w.OutX + (z1 - w.Z) * w.OutZ;
                        if (a * c > 0f || Math.Abs(a - c) < 1e-4f) continue;
                        float t = a / (a - c);
                        if (t >= first) continue;
                        float along = w.OutX != 0f ? z0 + (z1 - z0) * t - w.Z : x0 + (x1 - x0) * t - w.X;
                        float up = from.Y + (to.Y - from.Y) * t - ground - f * b.Plan.FloorHeight;
                        if (Math.Abs(along) > w.Width * 0.5f || up < w.Opening.Bottom - 0.05f || up > w.Opening.Top + 0.05f) continue;
                        var s = new WindowSite(b, w);
                        if (want != null && !want(s)) continue;
                        first = t;
                        site = s;
                    }
            }
            return site.Valid;
        }

        /// <summary>Something hangs in a window, or it is boarded up, between an eye and what it looks at.</summary>
        public bool Hidden(Vec3 eye, Vec3 at)
        {
            if (_hides == null) _hides = s => WindowRules.Hides(s.Window, _world.WindowAt(s.Key)) || ShutterDown(s.Window);
            return TryBetween(eye, at, _hides, out _);
        }

        private Func<WindowSite, bool> _hides;

        /// <summary>Whether a noise made at a place gets out through a broken or an open window of its room.</summary>
        public bool LetsSoundOut(Vec3 at)
        {
            if (_world.Layout == null || _world.Windows.Count == 0) return false;
            PlanRoom room = _world.Layout.RoomAt(at, out PlacedPlan b);
            if (room == null) return false;
            foreach (PlanWindow w in PlanWindows.On(b.Plan, room.Floor))
                if (WindowRules.LetsSoundOut(_world.WindowAt(w.Key)) && !ShutterDown(w) && b.Plan.RoomAt(room.Floor, w.X - w.OutX * 0.6f, w.Z - w.OutZ * 0.6f) == room) return true;
            return false;
        }

        // ------------------------------------------------------------------ getting through

        /// <summary>
        /// Where a body stands before it climbs through and where it lands. <paramref name="outside"/> is the height of whatever
        /// it can stand on out there. False with the reason when nobody gets through, whatever has become of the glass.
        /// </summary>
        public bool TryWay(WindowSite site, bool inward, Func<Vec3, float> outside, out Vec3 from, out Vec3 to, out string problem)
        {
            from = to = default;
            problem = "";
            PlanWindow w = site.Window;
            float wall = w.Wall.Thickness * 0.5f;
            Vec3 street = site.At(0f, 0f, wall + 0.5f);
            street.Y = outside(new Vec3(street.X, site.SillY, street.Z));
            float up = site.SillY - street.Y;
            if (up > (inward ? WindowRules.Reach : WindowRules.Drop))
            {
                problem = inward ? "The window is out of reach. You need something to stand on."
                    : $"It is {up:0.0} m down to the ground. You need something to stand on out there.";
                return false;
            }
            if (!TryLanding(site, out Vec3 room, out string inTheWay))
            {
                problem = $"{inTheWay} stands in the way inside.";
                return false;
            }
            from = inward ? street : room;
            to = inward ? room : street;
            return true;
        }

        /// <summary>The ground outside, for those who only use the ground (the infected).</summary>
        public float Ground(Vec3 at) => _world.Layout.HeightAt(at.X, at.Z);

        /// <summary>How far above the sill what stands behind a window may rise for a body to go over it.</summary>
        private const float OverSill = 0.2f;

        /// <summary>The top of the screen on a television's cabinet.</summary>
        private const float ScreenTop = 1.18f;

        // A free spot on the floor behind the window, over whatever low furniture stands under it.
        private bool TryLanding(WindowSite site, out Vec3 at, out string inTheWay)
        {
            PlanWindow w = site.Window;
            BuildingPlan plan = w.Plan;
            inTheWay = "Something";
            HashSet<int> gone = _world.RemovedIn(plan.Id);
            float face = w.Wall.Thickness * 0.5f, sill = w.Opening.Bottom;
            PlanRoom room = plan.RoomAt(w.Floor, w.X - w.OutX * (face + 0.25f), w.Z - w.OutZ * (face + 0.25f));
            float aside = Math.Max(0f, Math.Min(w.Width * 0.5f - 0.45f, 0.9f));
            foreach (float along in new[] { 0f, aside, -aside })
            {
                bool over = true;
                for (float into = 0.2f; into <= 1.5f; into += 0.15f)
                {
                    float x = w.X - w.OutX * (face + into) + Math.Abs(w.OutZ) * along, z = w.Z - w.OutZ * (face + into) + Math.Abs(w.OutX) * along;
                    float top = Tallest(site, plan, gone, x, z, into < 0.45f ? 0.12f : Body, out string what);
                    if (top > sill + OverSill)
                    {
                        // Too tall to go over: nothing behind it counts.
                        inTheWay = what;
                        over = false;
                        break;
                    }
                    if (top > 0.2f) inTheWay = what;
                    if (into < 0.45f || top > 0.2f || room == null || plan.RoomAt(w.Floor, x, z) != room || !InRoom(room, x, z)) continue;
                    at = site.Building.ToWorld(x, z, w.Floor);
                    return true;
                }
                if (!over) continue;
            }
            at = default;
            return false;
        }

        private static bool InRoom(PlanRoom r, float x, float z) =>
            x > Math.Min(r.X0, r.X1) + Body && x < Math.Max(r.X0, r.X1) - Body && z > Math.Min(r.Z0, r.Z1) + Body && z < Math.Max(r.Z0, r.Z1) - Body;

        // How high what stands at a place on the floor reaches: built-in furniture and things of the world.
        private float Tallest(WindowSite site, BuildingPlan plan, HashSet<int> gone, float x, float z, float margin, out string what)
        {
            what = "Something";
            float top = 0f;
            for (int i = 0; i < plan.Decor.Count; i++)
            {
                PlanDecor d = plan.Decor[i];
                if (d.Floor != site.Window.Floor || Math.Abs(d.X - x) > 2.4f || Math.Abs(d.Z - z) > 2.4f || (gone != null && gone.Contains(i)) || !d.TryBody(out Vec3 size)) continue;
                bool screen = d.Kind == "tv";
                if (screen) size.Y = ScreenTop;
                if (size.Y <= top) continue;
                if (!Covers(x - d.X, z - d.Z, d.Yaw, size.X, size.Z, margin)) continue;
                top = size.Y;
                what = Named(d.Kind);
            }
            Vec3 at = site.Building.ToWorld(x, z, site.Window.Floor);
            foreach (Structure s in _world.StructuresNear(at, 3f))
            {
                BuildingDefinition def = _content.Building(s.DefId);
                if (def == null || !def.BlocksMovement || def.IsDoor || def.SizeY <= top || Math.Abs(s.Position.Y - at.Y) > 1.2f) continue;
                if (!Covers(at.X - s.Position.X, at.Z - s.Position.Z, s.Yaw, def.SizeX, def.SizeZ, margin)) continue;
                top = def.SizeY;
                what = "The " + def.Name.ToLowerInvariant();
            }
            return top;
        }

        private static string Named(string kind)
        {
            switch (kind)
            {
                case "tv": return "A television";
                case "armchair": return "An armchair";
                case "altar": return "An altar";
                case "dining": return "A dining table";
                case "reading": return "A reading table";
                case "prep":
                case "kitchen": return "A worktop";
                case "display": return "A display case";
                case "mailboxes": return "A row of letterboxes";
                case "washer": return "A washing machine";
                case "reception": return "A reception desk";
                case "luggage": return "A luggage trolley";
                default: return "A " + kind.Replace('_', ' ');
            }
        }

        private static bool Covers(float dx, float dz, float yaw, float sizeX, float sizeZ, float margin)
        {
            Vec3 local = WorldGenerator.Rotate(new Vec3(dx, 0f, dz), -yaw);
            return Math.Abs(local.X) < sizeX * 0.5f + margin && Math.Abs(local.Z) < sizeZ * 0.5f + margin;
        }

        // Whoever stands beside a house on a slope is at its ground floor, however low the street lies.
        private static int FloorOf(PlacedPlan b, float y) => Math.Max(0, (int)Math.Floor((y - b.Origin.Y - b.Plan.GroundFloorY + 0.9f) / b.Plan.FloorHeight));

        private static bool NearBuilding(PlacedPlan b, Vec3 at, float reach, out float x, out float z)
        {
            b.ToPlan(at, out x, out z, out _);
            return Math.Abs(x) <= b.Plan.Width * 0.5f + reach && Math.Abs(z) <= b.Plan.Depth * 0.5f + reach;
        }

        // From a point to the nearest of the window's width, as seen from above.
        private static float Sideways(PlanWindow w, float x, float z)
        {
            float outward = (x - w.X) * w.OutX + (z - w.Z) * w.OutZ, along = Math.Abs(w.OutX != 0f ? z - w.Z : x - w.X) - w.Width * 0.5f;
            along = Math.Max(0f, along);
            return (float)Math.Sqrt(outward * outward + along * along);
        }
    }
}
