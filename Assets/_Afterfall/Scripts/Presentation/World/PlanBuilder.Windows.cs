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

        /// <summary>The panes the facade paints, before those of the real windows (HousePane.shader).</summary>
        private static M PaintedPane => new M(Surface.Plain, Color.white, look: CityLook.Pane);

        private static M Cloth => new M(Surface.Fabric, Color.white, look: CityLook.Cloth);

        // The frames of the windows, over the paint of the trim: as the facades paint them (frameColour in AfterfallFacade.hlsl).
        private static readonly Color FramePaint = new Color(0.72f, 0.72f, 0.72f, 1f);

        /// <summary>A storey that was not there before: for a moment its windows are still those of the facade (HousePane.shader, which reads the same clock as _Time).</summary>
        internal static void Arrive(GameObject storey)
        {
            Material glass = MaterialLibrary.WindowGlass(), painted = MaterialLibrary.PaintedPane();
            uint now = unchecked((uint)System.BitConverter.SingleToInt32Bits(Time.time));
            foreach (MeshRenderer r in storey.GetComponentsInChildren<MeshRenderer>())
                if (r.sharedMaterial == glass || r.sharedMaterial == painted) r.SetShaderUserValue(now);
        }

        private static Piece WindowOpening(BuildingPlan p, PlanWall w, PlanOpening o)
        {
            float floor = p.FloorY(w.Floor);
            return new Piece { U0 = o.Center - o.Width * 0.5f, U1 = o.Center + o.Width * 0.5f, V0 = floor + o.Bottom, V1 = floor + o.Top };
        }

        /// <summary>
        /// The pane in the middle of the wall in its frame, with the post and the transom. <paramref name="painted"/>: before it stands
        /// the one the facade paints, with <paramref name="cloth"/> at the window, for whoever sees it from the end of the street.
        /// </summary>
        private static void Glazing(PlanKit kit, BuildingPlan p, PlanWall w, PlanOpening o, Piece pc, PlanWindow window, bool painted, WindowCloth cloth)
        {
            MeshBuilder glass = kit[Glass];
            var range = new PaneRange { Glass = glass.VertexCount };
            float way = w.Exterior ? Outward(w) : 1f;
            glass.Color = Color.white;
            painted &= w.Exterior && InCity(p);
            bool laid = painted && !Roomed(p, o);
            Vector3 c, s;
            if (painted)
            {
                MeshBuilder pane = kit[PaintedPane];
                range.Room = pane.VertexCount;
                if (laid)
                {
                    pane.Color = new Color(1f, 1f, 1f, Facades.LaidPane);
                    Sheet(pane, w, pc, way * (GlassThick * 0.5f + PaneBefore), way, 1f);
                    Sheet(glass, w, pc, way * GlassThick * 0.5f, way, 1f);
                }
                else
                {
                    Before(kit, p, w, o, pc, cloth, false);
                    float start = w.AlongX ? Mathf.Min(w.X0, w.X1) : Mathf.Min(w.Z0, w.Z1), lift = (GlassThick - w.Thickness) * 0.5f;
                    StreetFront front = ShopOf(kit, p, w, start + o.Center);
                    if (front != null) Shopfront.Glass(glass, front, Frontage.Style(p), p.Width, p.Depth, start + pc.U0, start + pc.U1, pc.V0, pc.V1, lift);
                    else Facades.Pane(glass, Frontage.Style(p), Offices(p), p.Width, p.Depth, Facades.SideOf(w.AlongX, way), start + pc.U0, start + pc.U1, pc.V0, pc.V1, lift, o.Bottom < 0.75f, cloth, Moved(kit, p, w, start + o.Center));
                    glass.Color = Color.white;
                }
                range.RoomCount = pane.VertexCount - range.Room;
            }
            else Sheet(glass, w, pc, way * GlassThick * 0.5f, way, 0f);
            glass.Color = Behind(Color.white, painted ? 0f : 1f);
            Sheet(glass, w, pc, -way * GlassThick * 0.5f, -way, 0f);
            glass.Color = Color.white;
            range.GlassCount = glass.VertexCount - range.Glass;
            if (window != null) kit.Panes[window.Key] = range;

            MeshBuilder trim = kit[Trim];
            // Those that are laid onto a wall have paler frames (CityMesher.LaidWindows).
            trim.Color = laid ? Color.white : FramePaint;
            void Bar(float u0, float u1, float v0, float v1)
            {
                WallBox(w, new Piece { U0 = u0, U1 = u1, V0 = v0, V1 = v1 }, w.Exterior ? way * FrameMiddle : 0f, w.Exterior ? FrameDeep : 0.06f, out c, out s);
                trim.Box(c, s);
            }
            const float rim = 0.05f;
            Bar(pc.U0, pc.U1, pc.V0, pc.V0 + rim);
            Bar(pc.U0, pc.U1, pc.V1 - rim, pc.V1);
            Bar(pc.U0, pc.U0 + rim, pc.V0 + rim, pc.V1 - rim);
            Bar(pc.U1 - rim, pc.U1, pc.V0 + rim, pc.V1 - rim);
            // A shop's wide window is divided where the posts of its front stand.
            for (int post = o.Width > 2f ? -1 : 0; post <= (o.Width > 2f ? 1 : 0); post += 2)
            {
                float at = o.Center + post * 0.8f;
                Bar(at - 0.025f, at + 0.025f, pc.V0, pc.V1);
            }
            Bar(pc.U0, pc.U1, pc.V1 - TransomDown, pc.V1 - TransomDown + 0.05f);
        }

        // Whether the facade's shader draws the window, with a room behind it.
        private static bool Roomed(BuildingPlan p, PlanOpening o) => FacadeWalls(p) && WallWindows.Paints(o);

        // The shop's front that a window at a place along the building is in; null for any other window.
        private static StreetFront ShopOf(PlanKit kit, BuildingPlan p, PlanWall w, float along)
        {
            StreetFront front = w.Floor == 0 && w.AlongX && Outward(w) > 0f ? kit.FrontOf(p) : null;
            return Shopfront.Behind(front, along) ? front : null;
        }

        // By how many bays the facade paints a window beside its own place, for the lamp of its room.
        private static int Moved(PlanKit kit, BuildingPlan p, PlanWall w, float along) =>
            Facades.Moved(p, Frontage.Style(p), Facades.SideOf(w.AlongX, Outward(w)), w.Floor, along, w.Floor == 0 ? kit.FrontOf(p) : null);

        // The window as the facade paints it, before the real one: with its pane, or the room alone where that is gone or stands open.
        private static void Before(PlanKit kit, BuildingPlan p, PlanWall w, PlanOpening o, Piece pc, WindowCloth cloth, bool gone)
        {
            MeshBuilder pane = kit[PaintedPane];
            float way = Outward(w), start = w.AlongX ? Mathf.Min(w.X0, w.X1) : Mathf.Min(w.Z0, w.Z1), lift = (GlassThick - w.Thickness) * 0.5f + PaneBefore;
            int style = Frontage.Style(p);
            StreetFront front = ShopOf(kit, p, w, start + o.Center);
            if (front == null)
                Facades.Pane(pane, style, Offices(p), p.Width, p.Depth, Facades.SideOf(w.AlongX, way), start + pc.U0, start + pc.U1, pc.V0, pc.V1, lift, o.Bottom < 0.75f, cloth, Moved(kit, p, w, start + o.Center), gone);
            else if (gone) Shopfront.BeforeHole(pane, front, style, p.Width, p.Depth, start + o.Center, o.Width, pc.V0, pc.V1, lift);
            else Shopfront.Before(pane, front, style, p.Width, p.Depth, start + o.Center);
        }

        // How thick a pane is, and how far before it the one stands that the facade paints: as deep in the wall as the shader has it (AF_GLASS_DEPTH).
        private const float GlassThick = 0.03f, PaneBefore = 0.005f;

        // A frame begins 3 cm on the room's side of the middle of the wall and ends 1 mm before the painted pane: a side that stands farther
        // out is less than a pixel wide from the street and takes the light of the lamps along it, a row of dots along every bar.
        private const float FrameDeep = 0.03f + GlassThick * 0.5f + PaneBefore + 0.001f, FrameMiddle = FrameDeep * 0.5f - 0.03f;

        // One face of a pane, off the middle of the wall. u: where its metres along the wall begin; 0 for the plain glass that no facade paints (HousePane.shader).
        private static void Sheet(MeshBuilder m, PlanWall w, Piece pc, float off, float way, float u)
        {
            float start = w.AlongX ? Mathf.Min(w.X0, w.X1) : Mathf.Min(w.Z0, w.Z1);
            Vector3 At(float along) => w.AlongX ? new Vector3(start + along, 0f, w.Z0 + off) : new Vector3(w.X0 + off, 0f, start + along);
            Vector3 a = At(pc.U0), b = At(pc.U1);
            if (u > 0f) m.FacadeQuad(a, b, pc.V0, pc.V1, w.AlongX ? new Vector3(0f, 0f, way) : new Vector3(way, 0f, 0f), u);
            else if (w.AlongX == way > 0f) m.Quad(a + Vector3.up * pc.V0, b + Vector3.up * pc.V0, b + Vector3.up * pc.V1, a + Vector3.up * pc.V1);
            else m.Quad(a + Vector3.up * pc.V0, a + Vector3.up * pc.V1, b + Vector3.up * pc.V1, b + Vector3.up * pc.V0);
        }

        // The bay of the facade's grid it is painted in, whose dice say how its cloth hangs.
        private static int BayOf(PlanWindow window) =>
            WindowLamps.Of(window.Plan, Frontage.Style(window.Plan), Facades.SideOf(window.Wall.AlongX, Outward(window.Wall)), window.Floor, window.Wall.AlongX ? window.X : window.Z);

        /// <summary>The colour of what hangs at a window, for a vertex colour (linear).</summary>
        internal static Color ClothAt(PlanWindow window)
        {
            WindowCloths.Dye(BayOf(window), window.Floor, out float r, out float g, out float b);
            return new Color(r, g, b, 1f);
        }

        // What hangs at a window, where and in the colour the facade paints it (WindowCloths). Fitted to the inside face and
        // batched with the floor's mesh.
        private static void Hangings(PlanKit kit, PlanWindow window, Piece pc, bool drawn)
        {
            BuildingPlan p = window.Plan;
            PlanWall w = window.Wall;
            WindowCloth cloth = WindowCloths.Of(window, drawn);
            if (cloth == WindowCloth.ByTheBay && !(FacadeWalls(p) && WallWindows.Paints(window.Opening) && !(w.Floor == 0 && window.OutZ > 0f && Shopfront.Behind(kit.FrontOf(p), window.X)))) return;
            Hanging h = WindowCloths.At(cloth, BayOf(window), w.Floor, Offices(p));
            if (h.Kind == WindowCloth.None) return;
            float inside = -Outward(w);
            Vector3 room = w.AlongX ? new Vector3(0f, 0f, inside) : new Vector3(inside, 0f, 0f);
            Color dye = ClothAt(window) / ClothShade;
            void Panel(M finish, float left, float right, float bottom, float top, float inset, Color colour, float depth = .035f)
            {
                var part = new Piece { U0 = left, U1 = right, V0 = bottom, V1 = top };
                WallBox(w, part, inside * (w.Thickness * .5f + inset), depth, out var c, out var s);
                var mesh = kit[finish];
                int first = mesh.VertexCount;
                colour.a = 1f;
                mesh.Color = colour;
                mesh.Box(c, s);
                // The side of a fold is thinner than a pixel from the middle of the room.
                mesh.RoundSides(first, room);
            }
            float a = pc.U0, b = pc.U1, y = pc.V1, wide = b - a;
            Panel(Wood, a - .08f, b + .08f, y + .01f, y + .065f, .061f, Color.white);
            if (h.Down > 0f)
            {
                float hem = Mathf.Lerp(y, pc.V0, h.Down);
                Panel(Cloth, a, b, hem, y + .01f, .04f, dye);
                Panel(Trim, a, b, hem, hem + .04f, .063f, FramePaint);
                for (float rise = .15f; rise < y - hem - .04f; rise += .142f) Panel(Cloth, a, b, hem + rise, hem + rise + .024f, .062f, dye * .75f);
                // The cord it is drawn up by, before the battens, with a small pull at its end; of a drawn one it stays above the sill.
                float end = Mathf.Max(hem - .13f, pc.V0 + .06f);
                Panel(Trim, b - .064f, b - .058f, end, y, .085f, Color.white, .006f);
                Panel(Wood, b - .068f, b - .054f, end - .035f, end, .085f, Color.white, .014f);
                return;
            }
            // Curtains in folds: drawn back to either end, or across, meeting in the middle.
            // The facade's meters run up along the front and the left wall and down along the others.
            bool forward = w.AlongX == Outward(w) > 0f;
            void Folds(float from, float to, float edge)
            {
                // Sew a continuous pleated surface to the header. The gathering
                // tightens at the tie and relaxes again at the weighted hem.
                Vector3 axis = w.AlongX ? Vector3.right : Vector3.forward;
                Vector3 origin = w.AlongX ? new Vector3(Mathf.Min(w.X0, w.X1), 0, w.Z0) :
                    new Vector3(w.X0, 0, Mathf.Min(w.Z0, w.Z1));
                origin += room * (w.Thickness * .5f + .065f);
                int waves = Mathf.Max(2, Mathf.RoundToInt((to - from) / .166f));
                int steps = waves * 4;
                bool open = h.Start + h.End < .95f;
                float drop = y - pc.V0 + .132f;
                MeshBuilder clothMesh = kit[Cloth];
                for (int row = 0; row < 7; row++)
                {
                    float t = row == 0 ? 0 : row == 1 ? .035f : row == 2 ? .34f : row == 3 ? .68f : row == 4 ? .971f : 1f;
                    float gather = !open ? 0 : row == 3 ? .34f : row == 2 ? .105f : row > 3 ? .035f : 0;
                    int start = clothMesh.VertexCount;
                    for (int i = 0; i <= steps; i++)
                    {
                        float u = i / (float)steps;
                        float phase = i * (Mathf.PI * .5f) + .46f * t * Mathf.Sin(u * 7f + from);
                        float fullness = Mathf.Cos(phase);
                        float x = Mathf.Lerp(Mathf.Lerp(from, to, u), edge, gather);
                        float fall = drop * t - .014f * t * (1 + Mathf.Sin(phase * .5f));
                        // The weight in the hem straightens the front. Return it
                        // all the way to the flat lining, without exposed steps.
                        float depth = row == 6 ? -.0325f : row == 5 ? .013f + .008f * fullness : .027f * fullness;
                        if (row >= 5) fall = drop;
                        Vector3 point = origin + axis * x + Vector3.up * (y + .012f - fall) + room * depth;
                        Vector3 normal = room + axis * (Mathf.Sin(phase) * 1.17f);
                        if (row == 6) normal = Vector3.down;
                        Color c = dye * ((.84f + .16f * fullness) * (row == 0 || row >= 5 ? .68f : 1f));
                        c.a = 1;
                        clothMesh.Vertex(point, normal, c);
                    }
                    if (row > 0) Upholstery.Join(clothMesh, start - steps - 1, steps + 1, forward);
                }
                // A flat lining keeps daylight from leaking between pleats and
                // gives the glass the same silhouette from outside.
                int first = clothMesh.VertexCount;
                dye.a = 1f;
                for (int j = 0; j < 4; j++)
                {
                    float t = j == 0 ? 0 : j == 1 ? .34f : j == 2 ? .68f : 1f;
                    float gather = !open || j == 0 ? 0 : j == 1 ? .105f : j == 2 ? .34f : .035f;
                    Vector3 pos = origin - room * .0325f + Vector3.up * (y + .012f - drop * t);
                    clothMesh.Vertex(pos + axis * Mathf.Lerp(from, edge, gather), -room, dye);
                    clothMesh.Vertex(pos + axis * Mathf.Lerp(to, edge, gather), -room, dye);
                    if (j > 0) Upholstery.Join(clothMesh, first + (j - 1) * 2, 2, !forward);
                }
            }
            Folds(a - .07f, a + wide * (forward ? h.Start : h.End), a - .07f);
            Folds(b - wide * (forward ? h.End : h.Start), b + .07f, b + .07f);
        }

        // How bright the weave of the cloth is by itself.
        private const float ClothShade = 0.8f;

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
            else Glazing(kit, p, window.Wall, o, pc, null, planks == 0, WindowCloths.Of(window, drawn));
            // Planks are nailed up behind it: they are seen from afar as well (CityMesher.PaintWindow).
            if (planks == 0 && (WindowRules.Broken(state) || WindowRules.Open(state)) && InCity(p) && Roomed(p, o)) Before(kit, p, window.Wall, o, pc, WindowCloths.Of(window, drawn), true);
            if (planks > 0) Boards(kit, frame, window, planks);
            var go = new GameObject("Window");
            go.transform.SetParent(parent, false);
            PropKit.Spawn(go.transform, kit.Bake("Window"));
            StreamedMeshes.TakeOwnership(go);
            Shapes.SetLayerRecursive(go, Layers.Prop);
            return go;
        }

        /// <summary>A frame in the plane of the builder's x and y, its middle <paramref name="z"/> before it.</summary>
        internal static void Rim(MeshBuilder trim, float x0, float x1, float y0, float y1, float width, float depth, float z = 0f)
        {
            float cy = (y0 + y1) * 0.5f, cx = (x0 + x1) * 0.5f;
            trim.Box(new Vector3(cx, y0 + width * 0.5f, z), new Vector3(x1 - x0, width, depth));
            trim.Box(new Vector3(cx, y1 - width * 0.5f, z), new Vector3(x1 - x0, width, depth));
            trim.Box(new Vector3(x0 + width * 0.5f, cy, z), new Vector3(width, y1 - y0 - 2f * width, depth));
            trim.Box(new Vector3(x1 - width * 0.5f, cy, z), new Vector3(width, y1 - y0 - 2f * width, depth));
        }

        // Dull with cracks: HousePane.shader has the film on a pane from the vertex red. No green: glass that stands across the opening
        // does not look for what it mirrors.
        private static readonly Color Splintered = new Color(0.6f, 0f, 1f, 1f), Swung = new Color(1f, 0f, 1f, 1f);

        // Glass that is not seen while the pane the facade paints before it is whole, by its vertex blue: 0 for the inner face of a window,
        // half for what stands in the opening, 1 where there is no such pane.
        private static Color Behind(Color glass, float blue) => new Color(glass.r, glass.g, blue, glass.a);

        private static float InOpening(PlanWindow window) => window.Wall.Exterior && InCity(window.Plan) ? 0.5f : 1f;

        // The panes are out: the frame, stumps of the posts, splinters round the edges and glass on the floor.
        private static void Remains(PlanKit kit, Matrix4x4 frame, PlanWindow window, bool cleared, DeterministicRandom r)
        {
            PlanOpening o = window.Opening;
            float hw = o.Width * 0.5f, hh = (o.Top - o.Bottom) * 0.5f, bar = hh - TransomDown + 0.025f;
            MeshBuilder trim = kit[Trim];
            trim.Matrix = frame;
            trim.Color = FramePaint;
            Rim(trim, -hw, hw, -hh, hh, 0.035f, FrameDeep, FrameMiddle);
            trim.Box(new Vector3(0f, bar, FrameMiddle), new Vector3(o.Width, 0.05f, FrameDeep));
            if (window.Fixed && o.Width > 2f)
                foreach (float post in new[] { -0.8f, 0.8f }) trim.Box(new Vector3(post, 0f, FrameMiddle), new Vector3(0.05f, 2f * hh, FrameDeep));
            else if (!cleared)
            {
                float stump = r.Range(0.05f, 0.14f);
                trim.Box(new Vector3(0f, -hh + stump * 0.5f, FrameMiddle), new Vector3(0.045f, stump, 0.05f), Quaternion.Euler(r.Range(-9f, 9f), 0f, r.Range(-6f, 6f)));
            }
            trim.Matrix = Matrix4x4.identity;

            MeshBuilder glass = kit[Glass];
            glass.Matrix = frame;
            glass.Color = Behind(Splintered, InOpening(window));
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
            trim.Color = FramePaint;
            glass.Color = Behind(Swung, InOpening(window));
            trim.Matrix = glass.Matrix = frame;
            Rim(trim, -hw, hw, -hh, hh, 0.035f, FrameDeep, FrameMiddle);
            trim.Box(new Vector3(0f, bar, FrameMiddle), new Vector3(o.Width, 0.05f, FrameDeep));
            // The post goes on over the crossbar, as in the shut window.
            trim.Box(new Vector3(0f, (bar + hh) * 0.5f, FrameMiddle), new Vector3(0.05f, hh - bar - 0.06f, FrameDeep));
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
