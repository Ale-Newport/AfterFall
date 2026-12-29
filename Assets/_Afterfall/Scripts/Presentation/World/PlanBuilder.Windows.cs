using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.World;
using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    // Windows: the panes a floor's batch draws, and the window of its own that takes the place of one that was changed.
    internal static partial class PlanBuilder
    {
        /// <summary>Where one window's glass and its lit room lie in the floor's two meshes that hold them.</summary>
        internal struct PaneRange
        {
            public int Glass, GlassCount, Room, RoomCount;
        }

        /// <summary>The transom's lower edge below the head of the opening.</summary>
        internal const float TransomDown = 0.45f;

        private static M RoomBehind => new M(Surface.Plain, Color.white, look: CityLook.Room);

        private static Piece WindowOpening(BuildingPlan p, PlanWall w, PlanOpening o)
        {
            float floor = p.FloorY(w.Floor);
            return new Piece { U0 = o.Center - o.Width * 0.5f, U1 = o.Center + o.Width * 0.5f, V0 = floor + o.Bottom, V1 = floor + o.Top };
        }

        /// <summary>The pane in the middle of the wall, the room behind it after dark, the posts and the transom.</summary>
        private static void Glazing(PlanKit kit, BuildingPlan p, PlanWall w, PlanOpening o, Piece pc, PlanWindow window, bool room)
        {
            MeshBuilder glass = kit[Glass];
            var range = new PaneRange { Glass = glass.VertexCount };
            WallBox(w, pc, 0f, 0.03f, out Vector3 c, out Vector3 s);
            glass.Color = Color.white;
            glass.Box(c, s);
            range.GlassCount = glass.VertexCount - range.Glass;
            if (room && w.Exterior && FacadeWalls(p) && !(w.Floor == 0 && (o.Top > 2.6f || p.Use == Programme.MarketHall)))
            {
                // After dark somebody may be in: the room as the facade showed it, seen from outside only.
                // (A shop has a real light instead: Shopfront.Spill.)
                MeshBuilder lit = kit[RoomBehind];
                range.Room = lit.VertexCount;
                int side = Facades.SideOf(w.AlongX, Outward(w)), style = Frontage.Style(p);
                float start = w.AlongX ? Mathf.Min(w.X0, w.X1) : Mathf.Min(w.Z0, w.Z1);
                lit.Color = new Color(1f, 1f, 1f, Facades.Code(style, false));
                Facades.Piece(lit, style, Offices(p), p.Width, p.Depth, side, start + pc.U0, start + pc.U1, pc.V0, pc.V1, -(w.Thickness * 0.5f + 0.025f));
                range.RoomCount = lit.VertexCount - range.Room;
            }
            if (window != null) kit.Panes[window.Key] = range;
            MeshBuilder trim = kit[Trim];
            trim.Color = new Color(0.95f, 0.95f, 0.95f, 1f);
            // A shop's wide window is divided where the posts of its front stand.
            for (int post = o.Width > 2f ? -1 : 0; post <= (o.Width > 2f ? 1 : 0); post += 2)
            {
                float at = o.Center + post * 0.8f;
                WallBox(w, new Piece { U0 = at - 0.025f, U1 = at + 0.025f, V0 = pc.V0, V1 = pc.V1 }, 0f, 0.06f, out c, out s);
                trim.Box(c, s);
            }
            WallBox(w, new Piece { U0 = pc.U0, U1 = pc.U1, V0 = pc.V1 - TransomDown, V1 = pc.V1 - TransomDown + 0.05f }, 0f, 0.06f, out c, out s);
            trim.Box(c, s);
        }

        private static int ClothTone(BuildingPlan p, int floor) => p.Hillside ? (Frontage.Style(p) & 7) + floor : (int)(p.Width + p.Depth) + floor;

        /// <summary>The colour of what hangs at a window, for a vertex colour (linear).</summary>
        internal static Color ClothAt(PlanWindow window) => FabricOf(ClothTone(window.Plan, window.Floor)).Tint.linear;

        // Fitted to the inside face and batched with the existing floor mesh.
        private static void Hangings(PlanKit kit, PlanWindow window, Piece pc, bool drawn)
        {
            if (window.Dress == WindowDress.None) return;
            BuildingPlan p = window.Plan;
            PlanWall w = window.Wall;
            float inside = -Outward(w);
            int tone = ClothTone(p, w.Floor);
            void Panel(M finish, float left, float right, float bottom, float top, float inset, float shade = 1f, float depth = .035f)
            {
                var part = new Piece { U0 = left, U1 = right, V0 = bottom, V1 = top };
                WallBox(w, part, inside * (w.Thickness * .5f + inset), depth, out var c, out var s);
                var mesh = kit[finish];
                mesh.Color = new Color(shade, shade, shade);
                mesh.Box(c, s);
            }
            float a = pc.U0, b = pc.U1, y = pc.V1;
            Panel(Wood, a - .08f, b + .08f, y + .01f, y + .065f, .061f);
            if (window.Dress != WindowDress.Curtains)
            {
                float hem = drawn ? pc.V0 + .03f : y - .38f;
                Panel(FabricOf(tone), a, b, hem, y + .01f, .04f);
                Panel(Trim, a, b, hem, hem + .04f, .063f);
                if (p.Hillside)
                {
                    float height = y - hem;
                    for (float rise = .15f; rise < height - .04f; rise += .142f)
                        Panel(FabricOf(tone + 2), a, b, hem + rise, hem + rise + .024f, .062f);
                    // The cord it is drawn up by, before the battens, with a small pull at its end; of a drawn one it stays above the sill.
                    float end = Mathf.Max(hem - .13f, pc.V0 + .06f);
                    Panel(Trim, b - .064f, b - .058f, end, y, .085f, 1f, .006f);
                    Panel(Wood, b - .068f, b - .054f, end - .035f, end, .085f, 1f, .014f);
                }
                return;
            }
            if (drawn)
            {
                // Drawn across: folds from one side to the other, meeting in the middle.
                float from = a - .07f, width = b - a + .14f;
                int folds = Mathf.CeilToInt(width / .078f);
                for (int i = 0; i < folds; i++)
                {
                    bool deep = (i & 1) == 0;
                    Panel(FabricOf(tone), from + width * i / folds - .004f, from + width * (i + 1) / folds + .004f, pc.V0 - .12f + (i % 5 == 2 ? .012f : 0f), y + .01f, deep ? .05f : .076f, deep ? .86f : 1f);
                }
                return;
            }
            for (int i = 0; i < 3; i++)
            {
                float dx = i * .075f - .06f, inset = i == 1 ? .078f : .05f;
                Panel(FabricOf(tone), a + dx, a + dx + .08f, pc.V0 - .12f, y + .01f, inset);
                Panel(FabricOf(tone), b - dx - .08f, b - dx, pc.V0 - .12f, y + .01f, inset);
            }
        }

        // ------------------------------------------------------------------ a window that was changed

        /// <summary>
        /// A changed window as it is now: shut, open, broken or cleared, with what hangs at it and the planks across it. In the
        /// building's frame.
        /// </summary>
        internal static GameObject BuildWindow(Transform parent, PlanWindow window, WindowState state)
        {
            var kit = new PlanKit();
            BuildingPlan p = window.Plan;
            PlanOpening o = window.Opening;
            Piece pc = WindowOpening(p, window.Wall, o);
            int planks = WindowRules.Planks(state);
            bool drawn = WindowRules.Drawn(window, state);
            Hangings(kit, window, pc, drawn);
            // Its own frame: across, up and out of the wall, from the middle of the opening.
            var frame = Matrix4x4.TRS(new Vector3(window.X, (pc.V0 + pc.V1) * 0.5f, window.Z), Quaternion.LookRotation(new Vector3(window.OutX, 0f, window.OutZ)), Vector3.one);
            DeterministicRandom r = DeterministicRandom.Derive(17, window.Key);
            if (WindowRules.Broken(state)) Remains(kit, frame, window, state.Cleared, r);
            else if (WindowRules.Open(state)) Casements(kit, frame, window, r);
            else Glazing(kit, p, window.Wall, o, pc, null, planks == 0 && !(drawn && !window.DrawnAtFirst));
            if (planks > 0) Boards(kit, frame, window, planks);
            var go = new GameObject("Window");
            go.transform.SetParent(parent, false);
            PropKit.Spawn(go.transform, kit.Bake("Window"));
            StreamedMeshes.TakeOwnership(go);
            Shapes.SetLayerRecursive(go, Layers.Prop);
            return go;
        }

        /// <summary>A frame in the plane of the builder's x and y.</summary>
        internal static void Rim(MeshBuilder trim, float x0, float x1, float y0, float y1, float width, float depth)
        {
            float cy = (y0 + y1) * 0.5f, cx = (x0 + x1) * 0.5f;
            trim.Box(new Vector3(cx, y0 + width * 0.5f, 0f), new Vector3(x1 - x0, width, depth));
            trim.Box(new Vector3(cx, y1 - width * 0.5f, 0f), new Vector3(x1 - x0, width, depth));
            trim.Box(new Vector3(x0 + width * 0.5f, cy, 0f), new Vector3(width, y1 - y0 - 2f * width, depth));
            trim.Box(new Vector3(x1 - width * 0.5f, cy, 0f), new Vector3(width, y1 - y0 - 2f * width, depth));
        }

        // The panes are out: the frame, stumps of the posts, splinters round the edges and glass on the floor.
        private static void Remains(PlanKit kit, Matrix4x4 frame, PlanWindow window, bool cleared, DeterministicRandom r)
        {
            PlanOpening o = window.Opening;
            float hw = o.Width * 0.5f, hh = (o.Top - o.Bottom) * 0.5f, bar = hh - TransomDown + 0.025f;
            MeshBuilder trim = kit[Trim];
            trim.Matrix = frame;
            trim.Color = new Color(0.9f, 0.9f, 0.88f, 1f);
            Rim(trim, -hw, hw, -hh, hh, 0.035f, 0.06f);
            trim.Box(new Vector3(0f, bar, 0f), new Vector3(o.Width, 0.05f, 0.06f));
            if (window.Fixed && o.Width > 2f)
                foreach (float post in new[] { -0.8f, 0.8f }) trim.Box(new Vector3(post, 0f, 0f), new Vector3(0.05f, 2f * hh, 0.06f));
            else if (!cleared)
            {
                float stump = r.Range(0.05f, 0.14f);
                trim.Box(new Vector3(0f, -hh + stump * 0.5f, 0.008f), new Vector3(0.045f, stump, 0.05f), Quaternion.Euler(r.Range(-9f, 9f), 0f, r.Range(-6f, 6f)));
            }
            trim.Matrix = Matrix4x4.identity;

            MeshBuilder glass = kit[Glass];
            glass.Matrix = frame;
            glass.Color = Color.white;
            // A piece of the pane, given by its corners in turn.
            void Shard(params Vector3[] around)
            {
                Vector3 thick = Vector3.forward * 0.006f;
                for (int i = 1; i + 1 < around.Length; i++)
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector3 off = thick * side;
                        glass.Tri(around[0] + off, around[i] + off, around[i + 1] + off);
                        glass.Tri(around[0] + off, around[i + 1] + off, around[i] + off);
                    }
                for (int i = 1; i < around.Length; i++)
                {
                    Vector3 one = around[i], next = around[(i + 1) % around.Length];
                    glass.Quad(one - thick, one + thick, next + thick, next - thick);
                }
            }
            // Along one edge of a pane, pointing in: slivers, leaning ones, and here and there a wide piece that held,
            // longer near the corners.
            void Edge(Vector3 from, Vector3 to, Vector3 into, float most)
            {
                float length = (to - from).magnitude;
                Vector3 along = (to - from) / Mathf.Max(0.01f, length);
                for (float at = 0f; at < length - 0.02f;)
                {
                    float wide = r.Range(0f, 1f), step = Mathf.Min(length - at, Mathf.Lerp(0.035f, 0.36f, wide * wide)), corner = Mathf.Abs((at + step * 0.5f) / length * 2f - 1f);
                    float deep = r.Range(0f, 1f), reach = most * Mathf.Lerp(0.15f, 1.35f, deep * deep) * Mathf.Lerp(0.6f, 1f, corner) * Mathf.Clamp(step / 0.14f, 0.45f, 1.3f);
                    float first = r.Range(0.02f, 0.45f), second = r.Range(0.55f, 0.98f), lean = r.Range(-0.2f, 1.2f), lower = r.Range(0.3f, 0.8f), kind = r.Range(0f, 1f);
                    Vector3 a = from + along * at, b = from + along * (at + step);
                    if (kind > 0.55f && step > 0.09f)
                        Shard(a, b, a + along * (step * second) + into * (reach * (kind > 0.77f ? lower : 1f)), a + along * (step * first) + into * (reach * (kind > 0.77f ? 1f : lower)));
                    else if (kind > 0.16f)
                        Shard(a, b, from + along * Mathf.Clamp(at + step * lean, 0f, length) + into * reach);
                    at += step;
                }
            }
            if (!cleared)
            {
                float x0 = -hw + 0.035f, x1 = hw - 0.035f, y0 = -hh + 0.035f, y1 = bar - 0.025f, top0 = bar + 0.025f, top1 = hh - 0.035f;
                Edge(new Vector3(x0, y0, 0f), new Vector3(x1, y0, 0f), Vector3.up, 0.19f);
                Edge(new Vector3(x0, y0, 0f), new Vector3(x0, y1, 0f), Vector3.right, 0.2f);
                Edge(new Vector3(x1, y0, 0f), new Vector3(x1, y1, 0f), Vector3.left, 0.2f);
                Edge(new Vector3(x0, y1, 0f), new Vector3(x1, y1, 0f), Vector3.down, 0.16f);
                Edge(new Vector3(x0, top0, 0f), new Vector3(x1, top0, 0f), Vector3.up, 0.14f);
                Edge(new Vector3(x0, top0, 0f), new Vector3(x0, top1, 0f), Vector3.right, 0.22f);
                Edge(new Vector3(x1, top0, 0f), new Vector3(x1, top1, 0f), Vector3.left, 0.22f);
                Edge(new Vector3(x0, top1, 0f), new Vector3(x1, top1, 0f), Vector3.down, 0.12f);
            }
            // What fell in: on the sill and on the floor under it.
            float floor = -hh - o.Bottom + 0.008f, face = window.Wall.Thickness * 0.5f;
            for (int i = 0; i < (cleared ? 11 : 18); i++)
            {
                bool sill = i % 6 == 5 && !cleared;
                var at = new Vector3(r.Range(-hw, hw) * 0.95f, sill ? -hh + 0.006f : floor, sill ? r.Range(-face, face) * 0.8f : -face - 0.08f - r.Range(0f, 1f) * r.Range(0.2f, 1.05f));
                float size = r.Range(0.02f, 0.075f), turn = r.Range(0f, 6.28f);
                Vector3 Corner(float a, float k) => at + new Vector3(Mathf.Cos(turn + a), 0f, Mathf.Sin(turn + a)) * (size * k);
                Vector3 p0 = Corner(0f, 1f), p1 = Corner(2f, r.Range(0.5f, 1f)), p2 = Corner(4.1f, r.Range(0.4f, 1f));
                glass.Tri(p0, p2, p1);
                glass.Tri(p0, p1, p2);
            }
            glass.Matrix = Matrix4x4.identity;
        }

        /// <summary>Whether a window opens into the room: there are guards outside an upper one of the front.</summary>
        internal static bool OpensInward(PlanWindow window) =>
            window.Floor > 0 && window.OutZ > 0f && Dressed(window.Plan) && ((Frontage.Style(window.Plan) >> 8) & 3) >= 2;

        // Two casements (or one) swung out on their hinges under the fixed light at the top.
        private static void Casements(PlanKit kit, Matrix4x4 frame, PlanWindow window, DeterministicRandom r)
        {
            PlanOpening o = window.Opening;
            float hw = o.Width * 0.5f, hh = (o.Top - o.Bottom) * 0.5f, bar = hh - TransomDown + 0.025f;
            MeshBuilder trim = kit[Trim], glass = kit[Glass];
            trim.Color = new Color(0.95f, 0.95f, 0.95f, 1f);
            glass.Color = Color.white;
            trim.Matrix = glass.Matrix = frame;
            Rim(trim, -hw, hw, -hh, hh, 0.035f, 0.06f);
            trim.Box(new Vector3(0f, bar, 0f), new Vector3(o.Width, 0.05f, 0.06f));
            glass.Box(new Vector3(0f, (bar + hh) * 0.5f, 0f), new Vector3(o.Width - 0.07f, hh - bar - 0.05f, 0.012f));
            bool inward = OpensInward(window), pair = o.Width >= 0.9f;
            float wide = pair ? hw - 0.037f : o.Width - 0.074f, high = bar - 0.03f + hh - 0.037f, middle = (bar - 0.03f - hh + 0.037f) * 0.5f;
            for (int side = pair ? -1 : 1; side <= 1; side += 2)
            {
                float swing = side * (inward ? -1f : 1f) * r.Range(80f, 87f);
                Matrix4x4 leaf = frame * Matrix4x4.TRS(new Vector3(side * (hw - 0.037f), middle, 0f), Quaternion.Euler(0f, swing, 0f), Vector3.one);
                trim.Matrix = glass.Matrix = leaf;
                float x0 = side > 0 ? -wide : 0f, x1 = side > 0 ? 0f : wide;
                Rim(trim, x0, x1, -high * 0.5f, high * 0.5f, 0.045f, 0.036f);
                glass.Box(new Vector3((x0 + x1) * 0.5f, 0f, 0f), new Vector3(wide - 0.08f, high - 0.08f, 0.01f));
                trim.Box(new Vector3(-side * (wide - 0.022f), -0.08f, -0.03f), new Vector3(0.02f, 0.11f, 0.025f));
            }
            trim.Matrix = glass.Matrix = Matrix4x4.identity;
        }

        private static void Boards(PlanKit kit, Matrix4x4 frame, PlanWindow window, int count)
        {
            PlanOpening o = window.Opening;
            float high = o.Top - o.Bottom, face = window.Wall.Thickness * 0.5f;
            MeshBuilder wood = kit[Mat(Surface.Wood, new Color(0.78f, 0.62f, 0.43f))], steel = kit[Steel];
            wood.Matrix = steel.Matrix = frame;
            steel.Color = new Color(0.4f, 0.4f, 0.42f);
            for (int i = 0; i < count; i++)
            {
                WindowPlank plank = WindowPlank.Of(window.Key, i);
                float shade = plank.Shade, length = o.Width + plank.Over;
                Quaternion turn = Quaternion.Euler(0f, 0f, plank.Tilt);
                var at = new Vector3(plank.Shift, plank.Middle(-high * 0.5f, high * 0.5f), -face - 0.015f - 0.002f * i);
                wood.Color = new Color(shade, shade * 0.96f, shade * 0.9f, 1f);
                wood.Box(at, new Vector3(length, plank.Width(high), 0.026f), turn, 0.004f);
                for (int end = -1; end <= 1; end += 2)
                    for (int n = -1; n <= 1; n += 2)
                        steel.Box(at + turn * new Vector3(end * (length * 0.5f - 0.045f), n * 0.055f, -0.0145f), new Vector3(0.013f, 0.013f, 0.006f));
            }
            wood.Matrix = steel.Matrix = Matrix4x4.identity;
        }
    }
}
