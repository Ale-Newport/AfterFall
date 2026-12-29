using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.World;
using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    // Windows that were changed, painted on an outside behind which no rooms are built: the far view of a building and the shell of
    // one that stands. Planks are on the room's side of the glass, as PlanBuilder.BuildWindow nails them up.
    // A few flat pieces in the mesh of the facade's trim: no renderers, materials or colliders of their own (worker thread).
    public static partial class CityMesher
    {
        /// <summary>One window of an outside, as far as painting it takes.</summary>
        internal struct FarWindow
        {
            public string Key;

            /// <summary>Its middle on the outer face of the wall (at height 0) and which way is out, in the building's frame.</summary>
            public Vector3 Middle, Out;

            /// <summary>The wall it is in (<see cref="Facades.SideOf"/>) and its place along it.</summary>
            public int Side;
            public float Along;

            /// <summary>How wide it is, where it begins and ends above the building's origin, and how far its glass stands out of the wall.</summary>
            public float Width, Bottom, Top, Proud;

            public WindowDress Dress;
            public Color Cloth;

            /// <summary>What hangs at it, and what does while it is drawn.</summary>
            public WindowCloth Hung, Swept;

            /// <summary>Its casements open into the room.</summary>
            public bool Inward;

            /// <summary>A steel shutter is down over it: nothing of it is seen.</summary>
            public bool Shut;

            /// <summary>A shop's, and one the wall's shader paints, with a room behind it (<see cref="WallWindows.Laid"/> has none).</summary>
            public bool Shop, Roomed;

            /// <summary>Whether what is behind it is seen without a pane.</summary>
            public bool Emptied(WindowState s) => !Shut && (Shop ? WindowRules.Broken(s) : Roomed && (WindowRules.Broken(s) || WindowRules.Open(s)));

            /// <summary>Whether <see cref="Repaint"/> shows it: without its pane, or with its curtains or its blind otherwise than its people left them.</summary>
            public bool Repainted(WindowState s) =>
                Emptied(s) || Roomed && !Shop && !Shut && WindowRules.Planks(s) == 0 && Dress != WindowDress.None && s.Drawn != (Dress == WindowDress.BlindDown);

            /// <summary>What hangs at it in a state.</summary>
            public WindowCloth Hangs(WindowState s) => Dress != WindowDress.None && s.Drawn ? Swept : Hung;

            /// <summary>The frame it is painted in: x across, y up from the building's origin, z out of the wall.</summary>
            public Matrix4x4 In(Matrix4x4 building) => building * Matrix4x4.TRS(Middle, Quaternion.LookRotation(Out), Vector3.one);

            /// <summary>A window of a finished plan. <paramref name="front"/>: the street front of that plan.</summary>
            public static FarWindow Of(PlanWindow w, StreetFront front)
            {
                float floor = w.Plan.FloorY(w.Floor);
                bool painted = PlanBuilder.StreetFacade(w.Plan) && WallWindows.Paints(w.Opening), shop = painted && w.Floor == 0 && w.OutZ > 0f && Shopfront.Behind(front, w.X);
                var way = new Vector3(w.OutX, 0f, w.OutZ);
                return new FarWindow
                {
                    Key = w.Key, Middle = new Vector3(w.X, 0f, w.Z) + way * (w.Wall.Thickness * 0.5f), Out = way,
                    Side = Facades.SideOf(w.Wall.AlongX, w.Wall.AlongX ? w.OutZ : w.OutX), Along = w.Wall.AlongX ? w.X : w.Z, Roomed = painted,
                    Width = w.Width, Bottom = floor + w.Opening.Bottom, Top = floor + w.Opening.Top,
                    // What is laid onto a wall stands out of it.
                    Proud = shop ? Shopfront.Lift : painted ? 0f : 0.035f,
                    Dress = w.Dress, Cloth = PlanBuilder.ClothAt(w), Hung = WindowCloths.Of(w, false), Swept = WindowCloths.Of(w, true), Inward = PlanBuilder.OpensInward(w), Shut = Shopfront.ShutterDown(w), Shop = shop
                };
            }

            /// <summary>The window in a bay of a front whose plan is not made, painted in a frame of its own. <paramref name="cloth"/>: what its people left there.</summary>
            public static FarWindow At(StreetFront front, int style, string plan, float bay, int interiorRevision, bool roomed, WindowCloth cloth)
            {
                const float floor = 0.15f;
                PlanOpening o = BuildingPlans.OpeningAt(front, bay, interiorRevision);
                bool shop = Shopfront.Behind(front, bay);
                return new FarWindow
                {
                    Key = plan + PlanWindows.Tag + "0:n" + Mathf.RoundToInt(bay * 10f), Out = Vector3.forward, Width = o.Width, Bottom = floor + o.Bottom, Top = floor + o.Top,
                    Along = bay, Roomed = roomed, Hung = cloth, Proud = shop ? Shopfront.Lift : 0f, Shut = Shopfront.ShutterDown(front, style, bay), Shop = shop
                };
            }
        }

        // Where changed windows are, by key: only their building's plan knows, and it takes a while to make. It depends on nothing
        // but the key, so any world may use it.
        private static readonly Dictionary<string, FarWindow> Known = new Dictionary<string, FarWindow>(System.StringComparer.Ordinal);

        private static bool TryWindow(string plan, string key, out FarWindow window)
        {
            lock (Known)
                if (Known.TryGetValue(key, out window)) return true;
            BuildingPlan p = BuildingPlans.Get(plan);
            PlanWindow w = p == null ? null : PlanWindows.Find(p, key);
            if (w == null) return false;
            window = FarWindow.Of(w, BuildingPlans.FrontOf(p));
            lock (Known)
            {
                if (Known.Count >= 2048) Known.Clear();
                Known[key] = window;
            }
            return true;
        }

        /// <summary>
        /// Paints the changed windows of a chunk's buildings for the view from afar. They belong to their building, which shows them
        /// itself while it stands for real.
        /// </summary>
        internal static void ChangedWindows(Kit kit, ChunkContent c, StreetWindows windows, Vector3 origin)
        {
            if (!windows.Any) return;
            for (int block = 0; block < c.Blocks.Count; block++)
            {
                PropPlacement b = c.Blocks[block];
                if (!BuildingPlans.IsCityBlock(b.Kind)) continue;
                string plan = BuildingPlans.CityBlockPlanId(b);
                Dictionary<string, WindowState> changed = windows.Of(plan);
                if (changed == null) continue;
                Vec3 o = BuildingPlans.CityOrigin(b, BuildingPlans.ShapeOf(b));
                Vector3 at = new Vector3(o.X, o.Y, o.Z) - origin;
                kit.Matrix = Matrix4x4.TRS(at, Quaternion.Euler(0f, b.Yaw, 0f), Vector3.one);
                Kit.Cell cell = kit.At(at);
                kit.BeginBlock();
                foreach (KeyValuePair<string, WindowState> kv in changed)
                {
                    if (!TryWindow(plan, kv.Key, out FarWindow w)) continue;
                    PaintWindow(cell, w.In(kit.Matrix), w, kv.Value);
                    if (w.Repainted(kv.Value)) Repaint(kit, b, w, kv.Value);
                }
                kit.EndBlock(block);
            }
            kit.Matrix = Matrix4x4.identity;
        }

        private static readonly WindowState NailedUp = new WindowState { PlankHealth = PlankRules.MaxPlanks * PlankRules.PlankHealth };
        private static readonly WindowState Smashed = new WindowState { Broken = true };

        /// <summary>Whether the glass of a window the fall broke is seen lying on the pavement: none does before a shutter or a house of the survivor's.</summary>
        internal static bool GlassLies(ChunkContent c, DecorPiece piece, StreetWindows windows)
        {
            if (piece.Kind != DecorKind.BrokenGlass) return false;
            PropPlacement b = c.Blocks[piece.Block];
            return !Bare(b, piece.Along) && windows.Shattered(BuildingPlans.CityBlockPlanId(b), piece) && !Shopfront.ShutterDown(BuildingPlans.FrontOf(b), Frontage.Style(b), piece.Along);
        }

        // Whether a wall inside took away the window that a bay of the front should have.
        private static bool Bare(PropPlacement b, float along)
        {
            WallWindows windows = BuildingPlans.WindowsOf(b);
            return windows != null && !windows.Has(0, 0, WallWindows.BayAt(BuildingPlans.ShapeOf(b).Width, along));
        }

        // A window the fall got to: painted until somebody comes near enough for the building to stand, and the glass of a broken one
        // on the pavement whether it stands or not. kit.Matrix is at the foot of the wall, in the middle of the bay.
        private static void FallenWindow(Kit kit, Kit.Cell cell, ChunkContent c, DecorPiece piece, StreetWindows windows, Vector3 origin)
        {
            PropPlacement b = c.Blocks[piece.Block];
            if (Bare(b, piece.Along)) return;
            string plan = BuildingPlans.CityBlockPlanId(b);
            WallWindows inside = BuildingPlans.WindowsOf(b);
            WindowCloth cloth = inside == null ? WindowCloth.ByTheBay : inside.ClothAt(0, 0, WallWindows.BayAt(BuildingPlans.ShapeOf(b).Width, piece.Along));
            FarWindow w = FarWindow.At(BuildingPlans.FrontOf(b), Frontage.Style(b), plan, piece.Along, b.InteriorRevision, FacadeFor(BuildingPlans.ShapeOf(b).Facade) != null, cloth);
            if (w.Shut) return;
            if (windows.Shattered(plan, piece)) Shards(cell.Close, piece.Seed, 44, 1.9f, 0.25f, 1.2f);
            if (!windows.Due(plan, piece)) return;
            kit.BeginBlock();
            WindowState state = piece.Kind == DecorKind.BoardedWindow ? NailedUp : Smashed;
            PaintWindow(cell, kit.Matrix, w, state);
            if (w.Repainted(state))
            {
                Vec3 o = BuildingPlans.CityOrigin(b, BuildingPlans.ShapeOf(b));
                kit.Matrix = Matrix4x4.TRS(new Vector3(o.X, o.Y, o.Z) - origin, Quaternion.Euler(0f, b.Yaw, 0f), Vector3.one);
                Repaint(kit, b, w, state);
            }
            kit.EndBlock(piece.Block);
        }

        // kit.Matrix places the building.
        private static void Repaint(Kit kit, PropPlacement b, FarWindow w, WindowState s)
        {
            BuildingPlans.CityShape shape = BuildingPlans.ShapeOf(b);
            var use = (Programme)(b.Variant >> 4);
            Repaint(kit[w.Shop ? Display : FacadeFor(shape.Facade)], w, s, BuildingPlans.FrontOf(b), BuildingPlans.WindowsOf(b), shape.Facade, Frontage.Style(b), WindowLamps.Office(shape.Kind, use), Dressed(shape, use, b.InteriorRevision >= 3), shape.Width, shape.Depth);
        }

        /// <summary>
        /// A window that has changed as the facade's shader draws it (<see cref="FarWindow.Repainted"/>): the shop or the room behind it
        /// without its pane, or what hangs at it now. <paramref name="m"/>: the mesh of the shop windows, or of the building's walls.
        /// </summary>
        internal static void Repaint(MeshBuilder m, FarWindow w, WindowState s, StreetFront front, WallWindows windows, string facade, int style, bool office, bool dressed, float width, float depth)
        {
            if (w.Shop)
            {
                Shopfront.KnockedOut(m, front, style, width, depth, w.Along, w.Width, w.Bottom, w.Top);
                return;
            }
            int floor = Mathf.FloorToInt(w.Bottom / BuildingPlans.CityFloorHeight), bay = WallWindows.BayAt((w.Side & 1) == 0 ? width : depth, w.Along);
            int moved = WindowLamps.Of(windows, front, style, office, width, depth, w.Side, floor, bay) - WindowLamps.Natural(style, office, width, depth, w.Side, bay);
            Facades.Repaint(m, Frontage.Finish(facade, style), style, office, dressed, width, depth, w.Side, w.Along, w.Width, w.Bottom, w.Top, w.Top - w.Bottom > 1.7f, w.Hangs(s), w.Emptied(s), moved);
        }

        private static void PaintWindow(Kit.Cell cell, Matrix4x4 at, FarWindow w, WindowState s)
        {
            Matrix4x4 close = cell.Close.Matrix, far = cell.Far.Matrix;
            PaintWindow(cell.Close, at, w, s);
            cell.Close.Matrix = close;
            if (!Look.Of(w, s, out Look look)) return;
            if (w.Emptied(s) && look.Planks == 0) return;
            // From the end of the street: one patch, so that no lamp burns behind planks there.
            cell.Far.Matrix = at;
            cell.Far.Color = Color.Lerp(look.Drawn ? Tone(w.Cloth, 0.8f) : Dark, Tone(Timber, 0.77f), look.Planks * 0.22f);
            Patch(cell.Far, -w.Width * 0.5f, w.Width * 0.5f, w.Bottom, w.Top, w.Proud + 0.05f);
            cell.Far.Matrix = far;
        }

        // What there is to see of a state.
        private struct Look
        {
            public int Planks;
            public bool Broken, Open, Drawn;

            /// <summary>False for a window that looks as the facade has it anyway, or is painted by its shader (<see cref="FarWindow.Repainted"/>).</summary>
            public static bool Of(FarWindow w, WindowState s, out Look look)
            {
                look = new Look { Planks = WindowRules.Planks(s), Broken = WindowRules.Broken(s), Open = WindowRules.Open(s), Drawn = w.Dress != WindowDress.None && s.Drawn };
                return !w.Shut && (look.Planks > 0 || look.Broken || look.Open || (look.Drawn && !w.Roomed && w.Dress != WindowDress.BlindDown));
            }
        }

        // Linear colours, like all of the trim's.
        private static readonly Color Dark = new Color(0.026f, 0.027f, 0.029f), Pane = new Color(0.02f, 0.025f, 0.028f), Bar = new Color(0.46f, 0.44f, 0.37f),
            // As the facades paint theirs (frameColour in AfterfallFacade.hlsl).
            Frame = new Color(0.275f, 0.26f, 0.21f),
            Timber = new Color(0.26f, 0.16f, 0.075f), Splinter = new Color(0.3f, 0.34f, 0.34f);

        /// <summary>
        /// Paints a changed window over the one the facade shows, into a mesh with the plain vertex-coloured material. Nothing for a
        /// window that looks no different from the street. Leaves the builder's matrix changed.
        /// </summary>
        internal static void PaintWindow(MeshBuilder m, Matrix4x4 at, FarWindow w, WindowState s)
        {
            if (!Look.Of(w, s, out Look look)) return;
            m.Matrix = at;
            float hw = w.Width * 0.5f, z = w.Proud + 0.008f, bar = w.Top - PlanBuilder.TransomDown;
            m.Color = look.Broken || look.Open ? Dark : Pane;
            if (!w.Emptied(s)) Patch(m, -hw, hw, w.Bottom, w.Top, z);
            if (look.Drawn && !w.Emptied(s))
            {
                z += 0.006f;
                int folds = w.Dress == WindowDress.Curtains ? Mathf.CeilToInt(w.Width / 0.156f) : 1;
                for (int i = 0; i < folds; i++)
                {
                    m.Color = Tone(w.Cloth, (i & 1) == 0 ? 0.8f : 0.66f);
                    Patch(m, -hw + w.Width * i / folds, -hw + w.Width * (i + 1) / folds, w.Bottom, w.Top, z);
                }
            }
            z += 0.006f;
            for (int i = 0; i < look.Planks; i++) Plank(m, w, WindowPlank.Of(w.Key, i), hw, z + 0.002f * i);
            z += 0.012f;

            m.Color = w.Roomed ? Frame : Bar;
            Patch(m, -hw, hw, bar, bar + 0.05f, z);
            if (w.Width > 2f)
                for (int side = -1; side <= 1; side += 2) Patch(m, side * 0.8f - 0.025f, side * 0.8f + 0.025f, w.Bottom, w.Top, z);
            else if (!look.Broken) Patch(m, -0.025f, 0.025f, look.Open ? bar : w.Bottom, w.Top, z);
            if (!look.Broken && !look.Open) return;
            Patch(m, -hw, -hw + 0.035f, w.Bottom, w.Top, z);
            Patch(m, hw - 0.035f, hw, w.Bottom, w.Top, z);
            Patch(m, -hw, hw, w.Bottom, w.Bottom + 0.035f, z);
            Patch(m, -hw, hw, w.Top - 0.035f, w.Top, z);
            if (look.Broken)
            {
                if (s.Cleared) return;
                m.Color = Splinter;
                int seed = Seed(w.Key);
                Splinters(m, seed, new Vector3(-hw, w.Bottom, z), new Vector3(hw, w.Bottom, z), Vector3.up, 0.3f);
                Splinters(m, seed + 1, new Vector3(-hw, w.Bottom, z), new Vector3(-hw, bar, z), Vector3.right, 0.3f);
                Splinters(m, seed + 2, new Vector3(hw, w.Bottom, z), new Vector3(hw, bar, z), Vector3.left, 0.3f);
                Splinters(m, seed + 3, new Vector3(-hw, bar, z), new Vector3(hw, bar, z), Vector3.down, 0.2f);
                Splinters(m, seed + 4, new Vector3(-hw, w.Top, z), new Vector3(hw, w.Top, z), Vector3.down, 0.2f);
            }
            else if (!w.Inward) Leaves(m, at, w, hw, bar, z);
        }

        /// <summary>
        /// The windows no facade paints (<see cref="WallWindows.Laid"/>), laid onto the walls between two heights: glass, frame,
        /// bars and sill where the plan has them, for the street and for the shell of a building that stands alike. A changed one is
        /// painted over that (<see cref="PaintWindow(MeshBuilder,Matrix4x4,FarWindow,WindowState)"/>). <paramref name="glass"/>: a mesh of the
        /// facades' shader, which has this glass as well (<see cref="Facades.LaidGlass"/>). Leaves the builders' matrices at the building's.
        /// </summary>
        internal static void LaidWindows(MeshBuilder glass, MeshBuilder trim, Matrix4x4 building, float width, float depth, WallWindows windows, float from, float to)
        {
            glass.Color = Facades.LaidGlass;
            trim.Color = Bar;
            const float edge = 0.04f, half = 0.025f, pane = 0.01f, frame = 0.018f;
            foreach (LaidWindow w in windows.Laid)
            {
                if (w.Bottom < from || w.Top > to) continue;
                float hw = w.Width * 0.5f, y0 = w.Bottom, y1 = w.Top, bar = y1 - PlanBuilder.TransomDown, face = ((w.Side & 1) == 0 ? depth : width) * 0.5f;
                // Turned to that side, the length of a wall runs the other way on the right and at the back.
                float at = w.Along * (w.Side == 0 || w.Side == 3 ? 1f : -1f);
                glass.Matrix = trim.Matrix = building * Matrix4x4.Rotate(Quaternion.Euler(0f, 90f * w.Side, 0f)) * Matrix4x4.Translate(new Vector3(at, 0f, face));
                glass.FacadeQuad(new Vector3(-hw, 0f, pane), new Vector3(hw, 0f, pane), y0, y1, Vector3.forward, 0f);
                Patch(trim, -hw, -hw + edge, y0, y1, frame);
                Patch(trim, hw - edge, hw, y0, y1, frame);
                Patch(trim, -hw + edge, hw - edge, y1 - edge, y1, frame);
                Patch(trim, -hw + edge, hw - edge, bar, bar + 2f * half, frame);
                Patch(trim, -half, half, y0, bar, frame);
                Patch(trim, -half, half, bar + 2f * half, y1 - edge, frame);
                trim.Box(new Vector3(0f, y0 - 0.03f, 0.1f), new Vector3(w.Width + 0.12f, 0.06f, 0.2f));
            }
            glass.Matrix = trim.Matrix = building;
        }

        private static int Seed(string key)
        {
            int seed = 17;
            foreach (char c in key) seed = unchecked(seed * 31 + c);
            return seed & 0xfffff;
        }

        private static void Patch(MeshBuilder m, float x0, float x1, float y0, float y1, float z) =>
            m.Quad(new Vector3(x1, y0, z), new Vector3(x1, y1, z), new Vector3(x0, y1, z), new Vector3(x0, y0, z));

        // As much of a plank as the opening shows.
        private static void Plank(MeshBuilder m, FarWindow w, WindowPlank plank, float hw, float z)
        {
            float middle = plank.Middle(w.Bottom, w.Top), half = plank.Width(w.Top - w.Bottom) * 0.5f, rise = Mathf.Tan(plank.Tilt * Mathf.Deg2Rad);
            float left = middle + rise * (-hw - plank.Shift), right = middle + rise * (hw - plank.Shift);
            float In(float y) => Mathf.Clamp(y, w.Bottom, w.Top);
            m.Color = Tone(Timber, plank.Shade);
            m.Quad(new Vector3(hw, In(right - half), z), new Vector3(hw, In(right + half), z), new Vector3(-hw, In(left + half), z), new Vector3(-hw, In(left - half), z));
        }

        // What the frame still holds along one edge, pointing in.
        private static void Splinters(MeshBuilder m, int seed, Vector3 from, Vector3 to, Vector3 into, float most)
        {
            int n = Mathf.Max(2, Mathf.CeilToInt((to - from).magnitude / 0.21f));
            for (int i = 0; i < n; i++)
            {
                float deep = Hash(seed, i), lean = Hash(seed, i + 20);
                if (deep < 0.12f) continue;
                Vector3 a = Vector3.Lerp(from, to, i / (float)n), b = Vector3.Lerp(from, to, (i + 1) / (float)n), tip = Vector3.Lerp(a, b, lean) + into * (most * deep * deep + 0.03f);
                Vector3 one = b - a, two = tip - a;
                // Seen from outside.
                if (one.x * two.y - one.y * two.x > 0f) m.Tri(a, b, tip);
                else m.Tri(a, tip, b);
            }
        }

        /// <summary>
        /// Paints what became of a street door over the shut one that is drawn there (<see cref="Doorstep.Leaf"/>): the dark
        /// behind it when it is open or broken down, and the planks across it. <paramref name="face"/>: the front wall's place.
        /// </summary>
        internal static void PaintDoor(MeshBuilder m, float x, float face, bool open, int planks)
        {
            m.Color = Dark;
            if (open) m.Box(new Vector3(x, 1.3f, face + 0.036f), new Vector3(1.6f, 2.3f, 0.08f));
            for (int i = 0; i < planks; i++)
            {
                m.Color = Tone(Timber, 0.62f + 0.09f * (i * 3 % 4));
                m.Box(new Vector3(x, 0.15f + DoorPlanks.Heights[i], face + 0.092f), new Vector3(1.54f, 0.15f, 0.026f), Quaternion.Euler(0f, 0f, DoorPlanks.Tilts[i]));
            }
        }

        // Its casements swung out on their hinges.
        private static void Leaves(MeshBuilder m, Matrix4x4 at, FarWindow w, float hw, float bar, float z)
        {
            bool pair = w.Width >= 0.9f;
            float wide = (pair ? hw : w.Width) - 0.037f, high = bar - w.Bottom - 0.06f;
            for (int side = pair ? -1 : 1; side <= 1; side += 2)
            {
                m.Matrix = at * Matrix4x4.TRS(new Vector3(side * (hw - 0.037f), w.Bottom + 0.035f + high * 0.5f, z), Quaternion.Euler(0f, side * 83f, 0f), Vector3.one);
                PlanBuilder.Rim(m, side > 0 ? -wide : 0f, side > 0 ? 0f : wide, -high * 0.5f, high * 0.5f, 0.045f, 0.036f);
            }
        }
    }

    /// <summary>One of the planks across a window, the same in the room and from the street.</summary>
    internal struct WindowPlank
    {
        // The middle first, then below it and above: three of them leave no more than slits.
        private static readonly int[] Order = { 1, 2, 0, 3 };

        private int _row;

        /// <summary>Degrees out of true, its shade, how far it reaches past the opening at both ends together, and how far it was put to one side.</summary>
        public float Tilt, Shade, Over, Shift;

        /// <summary>The plank nailed up as number <paramref name="i"/> (the others stay as they are when one goes).</summary>
        public static WindowPlank Of(string window, int i)
        {
            DeterministicRandom r = DeterministicRandom.Derive(17, window + ":plank" + i);
            return new WindowPlank { _row = Order[i], Tilt = r.Range(-3.2f, 3.2f), Shade = r.Range(0.62f, 0.92f), Over = r.Range(0.18f, 0.3f), Shift = r.Range(-0.03f, 0.03f) };
        }

        /// <summary>The height of its middle in an opening between two heights.</summary>
        public float Middle(float bottom, float top) => bottom + (top - bottom) / Order.Length * (_row + 0.5f);

        /// <summary>How wide a board it is, for an opening this high.</summary>
        public float Width(float high) => Mathf.Min(high / Order.Length * 0.9f, 0.36f);
    }
}
