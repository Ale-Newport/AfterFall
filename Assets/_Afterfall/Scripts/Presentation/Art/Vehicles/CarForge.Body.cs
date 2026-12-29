using System;
using System.Collections.Generic;
using System.Numerics;
using static Afterfall.Presentation.Art.CarWork;

namespace Afterfall.Presentation.Art
{
    /// <summary>The outer skin: wheel arches, doors, lids and windows cut from the two shells, and everything behind their edges.</summary>
    public sealed partial class CarForge
    {
        /// <summary>Half the width of a shut line. Further off it is wider: drawn thinner than a pixel it would break into dashes.</summary>
        private const float Gap = 0.0037f;

        /// <summary>The same for what is flush and small, or never opens.</summary>
        private const float Slit = 0.0025f;

        /// <summary>How far the lining gives way around an opening: a little further than the skin, so that it ends behind the frame.</summary>
        private const float Hidden = Gap + 0.0015f;

        private static readonly Coat Jamb = new Coat(CarStuff.Paint, 0.7f, 0.7f, 0.7f, 0.5f);
        private static readonly Coat Lining = new Coat(CarStuff.Trim, 0.3f, 0.295f, 0.28f);
        private static readonly Coat Card = new Coat(CarStuff.Trim, 0.085f, 0.083f, 0.08f);

        // ---------------------------------------------------------------- wheel arches

        /// <summary>The opening over a wheel from the side: a round top on straight sides.</summary>
        private Vector2[] ArchAt(float axle, float more = 0f, float low = 0f, int steps = 0) => ArchAt(axle, more, low, low, steps);

        private Vector2[] ArchAt(float axle, float more, float low, float lowBehind, int steps)
        {
            float r = _plan.Arch + more;
            int n = steps > 0 ? steps : Near ? 18 : _level == 1 ? 10 : 6;
            var o = new List<Vector2> { V(axle + r, low) };
            // Where the body ends above the axle the round begins there.
            float from = low > _plan.Radius ? MathF.Asin((low + 0.004f - _plan.Radius) / r) : 0f, to = MathF.PI - (lowBehind > _plan.Radius ? MathF.Asin((lowBehind + 0.004f - _plan.Radius) / r) : 0f);
            o[0] = V(axle + MathF.Cos(from) * r, low);
            for (int i = 0; i <= n; i++) o.Add(V(axle + MathF.Cos(from + (to - from) * i / n) * r, _plan.Radius + MathF.Sin(from + (to - from) * i / n) * r));
            o.Add(V(axle + MathF.Cos(to) * r, lowBehind));
            return o.ToArray();
        }

        private void Arches()
        {
            foreach (float axle in new[] { _plan.FrontAxle, _plan.RearAxle })
            {
                Vector2[] opening = ArchAt(axle);
                Skin skin = axle < 0f && _box != null ? _box : _lower;
                skin.Cut(Beside, opening);
                CarRim rim = skin.Out.Rim(Beside, opening);
                CarSheet lip = _level == 2
                    ? CarSheet.Band(rim, new[] { V(0f, 0f), V(0f, -0.05f) })
                    : CarSheet.Band(rim, new[] { V(-0.045f, 0.0005f), V(-0.026f, 0.009f), V(-0.002f, 0.012f), V(0.007f, 0.005f), V(0.007f, -0.04f) });
                Coat coat = _plan.ArchCoat ?? CarPlans.Paint;
                coat.Rust = 0.95f;
                Twice(_model.Body, lip.Dress(coat));
                // The well behind it, and its other side for whoever looks into the cabin, the boot or under the bonnet.
                float outer = -(_plan.SideAt(0.6f, axle) - 0.025f), inner = -Between, ahead = Foot(axle > 0f ? _plan.Lower.Foot.Front : axle + _plan.Arch) + 0.01f, behind = Foot(axle > 0f ? axle - _plan.Arch : _plan.Tail) + 0.01f;
                Vector2[] path = ArchAt(axle, 0.004f, ahead, behind, 0);
                Twice(_model.Body, Well(path, outer, inner).Dress(CarPlans.Under));
                bool bed = axle < 0f && _plan.Bed != null;
                if (Near || bed) Twice(_model.Body, Well(ArchAt(axle, 0.024f, ahead, behind, 9), outer, inner + 0.02f).Turned().Dress(bed ? Jamb : axle > 0f ? CarPlans.Under : Card));
            }
        }

        /// <summary>Half the width between the wheel wells.</summary>
        private float Between => _plan.HalfTrack - 0.31f;

        /// <summary>Whether a wheel turns beside this place along the car.</summary>
        private bool ByWheel(float z) => MathF.Min(MathF.Abs(z - _plan.FrontAxle), MathF.Abs(z - _plan.RearAxle)) < _plan.Arch + 0.027f;

        /// <summary>A floor from the front to the back, which leaves out the wheel wells and keeps within the sides.</summary>
        private void Lay(CarSheet s, float y, float wide, float front, float back, float tailWidth = float.MaxValue)
        {
            foreach ((float a, float b) in Stretches(front, back))
            {
                float w = ByWheel((a + b) * 0.5f) ? MathF.Min(wide, Between) : wide;
                float end = b == back ? MathF.Min(w, tailWidth) : w;
                Quad(s, V(-w, y, a), V(w, y, a), V(end, y, b), V(-end, y, b), Vector3.UnitY);
            }
        }

        /// <summary>A wall across the car, over the wheel wells where it stands by them.</summary>
        private void Stand(CarSheet s, float z, float low, float high, float wide, Vector3 n)
        {
            float w = MathF.Min(wide, Between), over = MathF.Min(high, _plan.Radius + _plan.Arch + 0.02f);
            if (!ByWheel(z) || w >= wide)
            {
                Quad(s, V(-wide, low, z), V(wide, low, z), V(wide, high, z), V(-wide, high, z), n);
                return;
            }
            Quad(s, V(-w, low, z), V(w, low, z), V(w, over, z), V(-w, over, z), n);
            if (over < high) Quad(s, V(-wide, over, z), V(wide, over, z), V(wide, high, z), V(-wide, high, z), n);
        }

        /// <summary>The way from the front to the back, parted where the wheel wells begin and end.</summary>
        private List<(float, float)> Stretches(float front, float back)
        {
            float r = _plan.Arch + 0.027f;
            var at = new List<float> { front };
            foreach (float z in new[] { _plan.FrontAxle + r, _plan.FrontAxle - r, _plan.RearAxle + r, _plan.RearAxle - r })
                if (z < front - 0.01f && z > back + 0.01f) at.Add(z);
            at.Add(back);
            var all = new List<(float, float)>();
            for (int i = 0; i + 1 < at.Count; i++) all.Add((at[i], at[i + 1]));
            return all;
        }

        /// <summary>How high the foot of the body lies at a place along it.</summary>
        private float Foot(float z) => _plan.Box != null && z < _plan.Box.Foot.Front ? _plan.Box.FootAt(0f, z) : _plan.SillLine.At(z);

        private static CarSheet Well(Vector2[] path, float outer, float inner)
        {
            CarSheet well = CarSheet.Grid(path.Length, 3, (u, v) => V(inner + (outer - inner) * v / 2f, path[u].Y, path[u].X)).Smooth(50f);
            well.Append(Plate(path, 0f).Each(v =>
            {
                v.P = V(inner, v.P.Y, v.P.X);
                v.N = -Vector3.UnitX;
                return v;
            }).Turned().Each(v =>
            {
                v.N = -Vector3.UnitX;
                return v;
            }));
            return well;
        }

        // ---------------------------------------------------------------- panels

        /// <summary>The edge of a panel turned in, dark towards its depth.</summary>
        private static CarSheet Edge(CarRim rim, Func<Vector3, Vector3, Vector3> inwards, Coat coat)
        {
            var s = new CarSheet();
            var at = new Dictionary<int, int>();
            foreach (KeyValuePair<int, RimFrame> pair in rim.Frames)
            {
                RimFrame f = pair.Value;
                at[pair.Key] = s.Vertices.Count;
                Vector3 to = inwards(f.P, f.Up);
                s.Add(f.P, f.Out);
                s.Add(f.P + to, f.Out);
            }
            foreach (RimEdge e in rim.Edges)
            {
                int a = at[e.A], b = at[e.B];
                s.Face(b, a, a + 1);
                s.Face(b, a + 1, b + 1);
            }
            return s.Smooth(50f).Dress(coat);
        }

        /// <summary>
        /// The rubber lip on the inner end of the frame of an opening. It reaches over the gap to the back of what shuts it, or whoever
        /// sits inside would look through that gap at the paint of the frame.
        /// </summary>
        private static CarSheet Seal(CarRim rim, Func<Vector3, Vector3, Vector3> inwards)
        {
            var s = new CarSheet();
            foreach (List<int> along in Runs(rim))
            {
                List<RimFrame> run = along.ConvertAll(k => rim.Frames[k]);
                int behind = -1, before = -1;
                Vector3 last = run[0].P;
                for (int i = 0; i < run.Count; i = i + 1 < run.Count ? Further(run, i) : run.Count)
                {
                    RimFrame f = run[i];
                    Vector3 to = inwards(f.P, f.Up), way = Vector3.Normalize(to);
                    // Behind the lining on one side, before the back of the door on the other. Round a tight corner one of the two stays
                    // where it is, or the strip would cross itself.
                    int Next(int from, Vector3 p) => from < 0 || Vector3.Dot(p - s.Vertices[from].P, f.P - last) > 0f ? s.Add(p, way) : from;
                    float reach = MathF.Min(f.Reach, 1.3f);
                    int a = Next(behind, f.P + to - f.Out * (0.027f * reach) - way * 0.007f), b = Next(before, f.P + to + f.Out * (0.013f * reach) + way * 0.004f);
                    if (i > 0 && a != behind) s.Face(behind, a, b);
                    if (i > 0 && b != before) s.Face(behind, b, before);
                    behind = a;
                    before = b;
                    last = f.P;
                }
            }
            return s.Smooth(50f).Dress(CarPlans.Rubber).Each(Sheltered);
        }

        /// <summary>The inside of a panel: the sheet behind it, set in and seen from the other side.</summary>
        private static CarSheet Inside(CarSheet behind, Func<Vector3, Vector3, Vector3> inwards, Coat coat) => behind?.Copy().Each(v =>
        {
            v.P += inwards(v.P, v.N);
            return v;
        }).Turned().Smooth(45f).Dress(coat);

        /// <summary>The way into a door from its skin: straight across the car, the frame of its window thinner than the rest.</summary>
        private Vector3 DoorDepth(Vector3 p, Vector3 n) => p.Y < _plan.TopLine.At(p.Z) + 0.01f ? new Vector3(0.07f, 0f, 0f) : -n * 0.03f;

        private void Openings()
        {
            CarPlan p = _plan;
            // The lid of the lower shell ends under the cabin.
            _lower.Cut(Above, Near ? p.Upper.Plan(0f, 0.022f) : CarPlan.Sparse(p.Upper.Plan(0f, _level == 1 ? 0.022f : 0.06f), 0.012f), v => v.A.Y >= 1f);
            if (p.Bed != null) _lower.Cut(Above, p.Bed, v => v.A.Y >= 1f);
            Panes();
            if (_level == 2 && !_wreck)
            {
                // Far off nobody sees a shut line: only the glass is set in. The doors and lids of a wreck hang open or are gone, though,
                // and that changes its outline from as far as one sees it.
                foreach (DoorPlan door in p.Doors) Window(_upper, Beside, door.Window, null, _model.Body, 0f, true);
                Twice(_model.Body, FarMirror());
                Func<CarVertex, bool> behind = v => v.A.X < -3f && v.A.Y < 1f;
                if (p.Back == BackDoor.Hatch) Window(_upper, RearScreen, p.RearPane, behind, _model.Body, 0f, true);
                if (p.LidPane != null && _box != null) Window(_box, Behind, p.LidPane, v => v.P.Z < p.RearAxle && v.A.Y < 1f, _model.Body, 0f, true);
                else if (p.LidPane != null) Window(_upper, RearScreen, p.LidPane, behind, _model.Body, 0f, true);
                if (p.Bed != null) Bed();
                return;
            }
            foreach (DoorPlan door in p.Doors) Door(door);
            foreach (Vector2[] seam in p.Seams) Seam(seam);
            if (p.Bonnet != null)
            {
                // Hinged at its hindmost corners, so that no part of it dips.
                float hind = float.MaxValue;
                foreach (Vector2 q in p.Bonnet) hind = MathF.Min(hind, q.Y);
                _model.Bonnet = new CarPart { Name = "Bonnet", Hinge = V(0f, p.BonnetHinge.Y, hind - 0.008f), Axis = Vector3.UnitX, Swing = -50f };
                Leaf(_model.Bonnet, _lower, Above, p.Bonnet, v => v.A.Y >= 1f && v.P.Z > 0f, new Vector3(0f, -0.05f, 0f), true);
            }
            BackDoors();
            if (p.Bed != null) Bed();
        }

        private void BackDoors()
        {
            CarPlan p = _plan;
            if (p.Back == BackDoor.None) return;
            var lid = new CarPart { Name = p.Back == BackDoor.Lid ? "Boot lid" : p.Back == BackDoor.Pair ? "Back door left" : "Tailgate", Hinge = p.LidHinge, Axis = Vector3.UnitX };
            _model.Lids.Add(lid);
            Vector3 inwards = new Vector3(0f, 0f, 0.05f);
            switch (p.Back)
            {
                case BackDoor.Lid:
                    lid.Swing = 64f;
                    Leaf(lid, _lower, Above, p.LidTop, v => v.A.Y >= 1f && v.P.Z < 0f, new Vector3(0f, -0.05f, 0f), true);
                    Leaf(lid, _lower, Behind, p.LidBack, v => v.A.Y < 1f && v.P.Z < 0f, inwards, true);
                    break;
                case BackDoor.Hatch:
                    lid.Swing = p.HatchSwing;
                    Leaf(lid, _lower, Behind, p.LidBack, v => v.P.Z < p.RearAxle, inwards, true);
                    Leaf(lid, _upper, RearScreen, p.LidHigh, v => v.A.X < -3f && v.A.Y < 1f, null, true, p.RearPane);
                    break;
                case BackDoor.Drop:
                    lid.Swing = -88f;
                    Leaf(lid, _lower, Behind, p.LidBack, v => v.P.Z < p.RearAxle, new Vector3(0f, 0f, 0.04f), true);
                    break;
                case BackDoor.Pair:
                    lid.Swing = 105f;
                    lid.Axis = Vector3.UnitY;
                    if (_box != null) Leaf(lid, _box, Behind, p.LidBack, v => v.P.Z < p.RearAxle && v.A.Y < 1f, inwards, false, p.LidPane);
                    else
                    {
                        Leaf(lid, _lower, Behind, p.LidBack, v => v.P.Z < p.RearAxle, inwards, false);
                        Leaf(lid, _upper, RearScreen, p.LidHigh, v => v.A.X < -3f && v.A.Y < 1f, null, false, p.LidPane);
                    }
                    BackDoorHandles(lid);
                    CarPart right = Reflected(lid);
                    right.Name = "Back door right";
                    _model.Lids.Add(right);
                    break;
            }
        }

        private void Panes()
        {
            CarPlan p = _plan;
            foreach (Vector2[] post in p.Posts) Recoat(_upper, post);
            if (p.Windscreen != null) Window(_upper, Screen, p.Windscreen, v => v.A.X > -2f && v.A.Y < 1f, _model.Body, 0.02f, true);
            if (p.RearPane != null && p.Back != BackDoor.Hatch) Window(_upper, RearScreen, p.RearPane, v => v.A.X < -3f && v.A.Y < 1f, _model.Body, 0.02f, true);
            foreach (Vector2[] pane in p.Panes) Window(_box ?? _upper, Beside, pane, null, _model.Body, 0.014f, true);
        }

        /// <summary>Lays another coat on a stretch of the skin.</summary>
        private static void Recoat(Skin skin, Vector2[] region, Coat? coat = null, Func<CarVertex, Vector2> view = null, Func<CarVertex, bool> only = null) =>
            skin.Out.Append(skin.Out.Cut(view ?? Beside, region, only).Dress(coat ?? CarPlans.Black));

        /// <summary>Cuts a window out of a sheet and sets the pane into it, in a rubber seal.</summary>
        private void Window(Skin from, Func<CarVertex, Vector2> view, Vector2[] region, Func<CarVertex, bool> only, CarPart to, float seal, bool both)
        {
            Coat clear = CarPlans.Glass;
            CarSheet pane = from.Cut(view, region, only).Out;
            if (pane.Empty) return;
            CarRim rim = pane.Rim(view, region);
            if (_box != null && from == _box) clear = Darkened;
            else if (region == _plan.Windscreen) clear = clear.With(CarLight.Screen);
            void Give(CarSheet s, bool through = false)
            {
                if (both) Twice(to, s, through);
                else to.Mesh.Add(s, through);
            }
            if (_wreck)
            {
                // The seal has burnt out of the frame.
                if (_level < 2) Give(CarSheet.Band(rim, new[] { V(0.001f, 0f), V(-0.004f, -0.03f) }).Dress(Jamb));
                return;
            }
            if (_level == 2)
            {
                Give(pane.Dress(new Coat(CarStuff.DarkGlass, 0.02f, 0.024f, 0.024f)));
                return;
            }
            Give((Near ? CarSheet.Band(rim, new[] { V(-seal * 0.9f, -0.006f), V(-seal * 0.9f, 0.002f), V(-seal * 0.25f, 0.0035f), V(0.002f, 0.0003f) }) : CarSheet.Band(rim, new[] { V(-seal, 0.001f), V(0f, 0.001f) })).Dress(CarPlans.Rubber));
            // Within, a narrower lip on the lining. No rain gets there, however close under the pane it lies.
            if (Near) Give(CarSheet.Band(rim, new[] { V(0.009f, -0.031f), V(-0.009f, -0.034f), V(-0.011f, -0.005f) }).Dress(CarPlans.Rubber).Each(Sheltered));
            CarSheet glass = pane.Raised(-0.004f).Dress(clear);
            if (region == _plan.Windscreen)
            {
                _wipers = new CarWipers(_plan.WiperFeet, glass.Vertices);
                glass = glass.Each(_wipers.Tell);
            }
            Give(glass, clear.Stuff == CarStuff.Glass);
        }

        private static CarVertex Sheltered(CarVertex v)
        {
            v.K.Z = -0.02f;
            return v;
        }

        private void Door(DoorPlan plan)
        {
            var left = new CarPart { Hinge = V(-_plan.SideAt(0.62f, plan.HingeZ) + 0.005f, 0f, plan.HingeZ - 0.002f), Swing = 62f };
            Skin skin = _lower.Cut(Beside, plan.Region), frame = _upper.Cut(Beside, plan.Region);
            Window(frame, Beside, plan.Window, null, left, 0.014f, false);
            foreach (Skin piece in new[] { skin, frame })
            {
                CarRim rim = piece.Out.Rim(Beside, plan.Region);
                if (_level < 2) piece.Out.DrawBack(rim, Gap);
                left.Mesh.Add(piece.Out);
                if (!Near) continue;
                piece.Follow(Beside, plan.Region, null, Gap);
                left.Mesh.Add(Edge(rim, DoorDepth, Jamb));
                left.Mesh.Add(Inside(piece.In, DoorDepth, Card));
            }
            Moulding(skin.Out, left, false);
            DoorFittings(plan, left);
            CarPart right = Reflected(left);
            int number = _model.Doors.Count;
            left.Name = number == 0 ? "Door front left" : "Door rear left";
            right.Name = number == 0 ? "Door front right" : "Door rear right";
            _model.Doors.Add(left);
            _model.Doors.Add(right);
            if (number == 0 && !_wreck) Smashable(left, plan);
            if (_level == 2) return;
            foreach (Skin rest in new[] { _lower, _upper })
            {
                CarRim rim = rest.Out.Rim(Beside, plan.Region);
                rest.Out.DrawBack(rim, Gap);
                rest.Follow(Beside, plan.Region, null, Hidden);
                if (Near)
                {
                    Twice(_model.Body, Edge(rim, DoorDepth, Jamb));
                    if (!_wreck) Twice(_model.Body, Seal(rim, DoorDepth));
                }
                else Twice(_model.Body, CarSheet.Band(rim, new[] { V(0f, 0f), V(Gap * 2f, -0.004f) }).Dress(Shut));
                Thread(rest.Out, rim, Gap * 2f);
            }
        }

        /// <summary>Names the pane of the driver's door and puts beside it what is left in the frame when it is smashed.</summary>
        private void Smashable(CarPart door, DoorPlan plan)
        {
            List<CarVertex> all = door.Mesh.Vertices;
            foreach (int i in door.Mesh.Glass)
            {
                CarVertex v = all[i];
                v.K.Y = (float)CarLight.Window;
                all[i] = v;
            }
            var teeth = new CarSheet();
            var broken = new List<Vector4>();
            Vector3 On(Vector2 q) => V(-_plan.SideAt(q.Y, q.X) + 0.004f, q.Y, q.X);
            Vector2[] o = plan.Window;
            Vector2 middle = Vector2.Zero;
            foreach (Vector2 q in o) middle += q / o.Length;
            for (int i = 0, tooth = 0; i < o.Length; i++)
            {
                Vector2 a = o[i], b = o[(i + 1) % o.Length];
                int n = Math.Max(1, (int)(Vector2.Distance(a, b) / 0.07f));
                for (int k = 0; k < n; k++, tooth++)
                {
                    float wide = CarDents.Hash(tooth, 3, 1), high = CarDents.Hash(tooth, 7, 2);
                    if (wide < 0.12f) continue;
                    // Such glass falls out in crumbs: stumps in the seal, now and then a splinter as long as a finger, more of them below than above.
                    Vector2 p = Vector2.Lerp(a, b, k / (float)n), q = Vector2.Lerp(a, b, Math.Min(1f, (k + 0.55f + 0.6f * wide) / n)), m = Vector2.Lerp(p, q, 0.2f + 0.6f * CarDents.Hash(tooth, 5, 4));
                    float reach = (0.006f + 0.05f * high * high + (high > 0.9f ? 0.035f : 0f)) * (m.Y < middle.Y ? 1f : 0.6f);
                    Vector2 tip = m + Vector2.Normalize(middle - m) * reach;
                    int at = teeth.Add(On(p), -Vector3.UnitX);
                    teeth.Add(On(q), -Vector3.UnitX);
                    teeth.Add(On(tip), -Vector3.UnitX);
                    teeth.Face(at, at + 1, at + 2);
                    // Each corner in the frame knows how far it lies from the broken edge opposite, so every spot does.
                    Vector3 one = teeth.Vertices[at].P, other = teeth.Vertices[at + 1].P, top = teeth.Vertices[at + 2].P;
                    float area = Vector3.Cross(one - top, other - top).Length();
                    broken.Add(OffEdge(area / Vector3.Distance(other, top), 0f));
                    broken.Add(OffEdge(0f, area / Vector3.Distance(one, top)));
                    broken.Add(OffEdge(0f, 0f));
                }
            }
            if (teeth.Empty) return;
            Facing(teeth, -Vector3.UnitX).Dress(CarPlans.Glass.With(CarLight.Shards));
            for (int i = 0; i < broken.Count; i++)
            {
                CarVertex v = teeth.Vertices[i];
                v.C = new Vector4(broken[i].X, broken[i].Y, broken[i].Z, v.C.W);
                teeth.Vertices[i] = v;
            }
            door.Mesh.Add(teeth, true);
        }

        /// <summary>How far a spot of a shard lies from its two broken edges, in tenths of a metre, as a colour whose square root is what the shader gets.</summary>
        private static Vector4 OffEdge(float one, float other) => new Vector4(MathF.Min(1f, one * one * 100f), MathF.Min(1f, other * other * 100f), 0f, 0f);

        /// <summary>The panes of a treatment room let in light and nothing else.</summary>
        private static readonly Coat Darkened = new Coat(CarStuff.DarkGlass, 0.03f, 0.036f, 0.036f);

        /// <summary>Metres that a figure of 1 stands for on a <see cref="CarStuff.Line"/> or a <see cref="CarStuff.Thread"/>.</summary>
        public const float Widest = 0.02f;

        /// <summary>A way between -1 and 1 as a colour whose square root is what the shader gets.</summary>
        private static float Packed(float x) => (x * 0.5f + 0.5f) * (x * 0.5f + 0.5f);

        public static float Unpacked(float c) => MathF.Sqrt(c) * 2f - 1f;

        private void Thread(CarSheet sheet, CarRim rim, float wide)
        {
            if (!_wreck) Twice(_model.Body, Line(sheet, rim, wide));
        }

        /// <summary>The thread along a gap that begins at the border of a sheet and is so many metres wide.</summary>
        private static CarSheet Line(CarSheet sheet, CarRim rim, float wide)
        {
            var line = new CarSheet();
            foreach (List<int> along in Runs(rim))
            {
                List<RimFrame> run = along.ConvertAll(k => rim.Frames[k]);
                int last = -1;
                for (int i = 0; i < run.Count; i = i + 1 < run.Count ? Further(run, i) : run.Count)
                {
                    RimFrame f = run[i];
                    var across = new Vector4(Packed(f.Out.X), Packed(f.Out.Y), Packed(f.Out.Z), 1f);
                    Vector3 p = f.P + f.Out * (wide * 0.5f * f.Reach) + f.Up * 0.001f;
                    int at = line.Vertices.Count;
                    var coat = new Vector4((float)CarStuff.Line, 0f, Pale(sheet.Vertices[along[i]]) ? 1f : 0f, wide * 0.5f / Widest);
                    line.Vertices.Add(new CarVertex { P = p, N = f.Up, C = across, K = coat });
                    // The other bank: the same way turned round.
                    line.Vertices.Add(new CarVertex { P = p, N = f.Up, C = new Vector4(Packed(-f.Out.X), Packed(-f.Out.Y), Packed(-f.Out.Z), 1f), K = coat });
                    if (last >= 0)
                    {
                        line.Face(last, last + 1, at + 1);
                        line.Face(last, at + 1, at);
                    }
                    last = at;
                }
            }
            return line;
        }

        /// <summary>The corners of a border in the order one walks along it, a list for each stretch that hangs together.</summary>
        private static List<List<int>> Runs(CarRim rim)
        {
            var next = new Dictionary<int, int>();
            var led = new HashSet<int>();
            foreach (RimEdge e in rim.Edges)
            {
                if (!rim.Frames.ContainsKey(e.A) || !rim.Frames.ContainsKey(e.B)) continue;
                next[e.A] = e.B;
                led.Add(e.B);
            }
            var runs = new List<List<int>>();
            void Run(int from)
            {
                var run = new List<int> { from };
                while (next.TryGetValue(from, out int to))
                {
                    next.Remove(from);
                    run.Add(to);
                    from = to;
                }
                runs.Add(run);
            }
            foreach (RimEdge e in rim.Edges)
                if (!led.Contains(e.A) && next.ContainsKey(e.A)) Run(e.A);
            foreach (RimEdge e in rim.Edges)
                if (next.ContainsKey(e.A)) Run(e.A);
            return runs;
        }

        /// <summary>Whether a spot is painted white whatever the vehicle's colour is.</summary>
        private static bool Pale(CarVertex v) => v.K.X == (float)CarStuff.Enamel && v.C.X + v.C.Y + v.C.Z > 1.2f;

        /// <summary>The next corner a straight run from this one must take: none on the way lies more than a millimetre off.</summary>
        private static int Further(List<RimFrame> run, int from)
        {
            int to = from + 1;
            for (int next = to + 1; next < run.Count; next++)
            {
                Vector3 a = run[from].P, d = run[next].P - a;
                float length = d.LengthSquared();
                if (length < 1e-8f || length > 1f || Vector3.Dot(run[from].Out, run[next].Out) < 0.96f) return to;
                for (int i = from + 1; i < next; i++)
                    if (Vector3.DistanceSquared(run[i].P, a + d * (Vector3.Dot(run[i].P - a, d) / length)) > 1e-6f) return to;
                to = next;
            }
            return to;
        }

        /// <summary>A shut line as a dark thread, for where nothing opens.</summary>
        private static readonly Coat Shut = new Coat(CarStuff.Under, 0.006f, 0.006f, 0.006f);

        private static CarPart Reflected(CarPart left)
        {
            var right = new CarPart { Hinge = new Vector3(-left.Hinge.X, left.Hinge.Y, left.Hinge.Z), Axis = left.Axis, Swing = -left.Swing };
            right.Mesh.AddMirrored(left.Mesh);
            return right;
        }

        /// <summary>
        /// Cuts a lid or a part of one out of a skin and gives it its edge and its back; the hole gets its frame, as deep as told or
        /// else down to the lining behind the skin. With <paramref name="both"/> it reaches over the middle, else it ends there.
        /// </summary>
        private void Leaf(CarPart part, Skin from, Func<CarVertex, Vector2> view, Vector2[] region, Func<CarVertex, bool> only, Vector3? frame, bool both, Vector2[] pane = null)
        {
            Skin leaf = from.Cut(view, region, only);
            if (leaf.Out.Empty) return;
            void Give(CarSheet s)
            {
                if (both) Twice(part, s);
                else part.Mesh.Add(s);
            }
            if (pane != null) Window(leaf, view, pane, null, part, 0.016f, both);
            CarRim rim = leaf.Out.Rim(view, region, null, !both), rest = from.Out.Rim(view, region, only);
            if (_level < 2)
            {
                leaf.Out.DrawBack(rim, Gap);
                from.Out.DrawBack(rest, Gap);
                leaf.Follow(view, region, null, Gap, !both, both ? null : rim);
                from.Follow(view, region, only, Hidden, false, both ? null : rest);
            }
            Give(leaf.Out);
            if (_level == 2) return;
            bool drop = _plan.Back == BackDoor.Drop && view == (Func<CarVertex, Vector2>)Behind;
            Vector3 Depth(Vector3 p, Vector3 n) => drop ? new Vector3(0f, 0f, 0.035f) : -n * 0.022f;
            if (Near)
            {
                Give(Edge(rim, Depth, Jamb));
                if (!drop) Give(Inside(leaf.In, Depth, Jamb));
                Twice(_model.Body, Edge(rest, (p, n) => frame ?? -n * 0.032f, Jamb));
            }
            else Twice(_model.Body, CarSheet.Band(rest, new[] { V(0f, 0f), V(Gap * 2f, -0.004f) }).Dress(Shut));
            Thread(from.Out, rest, Gap * 2f);
            // The side of a tailgate that looks into the bed.
            if (drop) Give(Edge(leaf.Out.Rim(Above, _plan.Bed), (p, n) => new Vector3(0f, _plan.LidBack[0].Y - p.Y, 0f), CarPlans.Paint));
        }

        /// <summary>The shut line of something that stays shut; a narrow stretch is only a gap.</summary>
        private void Seam(Vector2[] region)
        {
            if (_level == 2) return;
            bool gap = MathF.Abs(region[0].X - region[region.Length - 1].X) < 0.02f && region.Length == 4;
            foreach (Skin skin in new[] { _lower, _upper, _box })
            {
                if (skin == null) continue;
                CarSheet piece = skin.Out.Cut(Beside, region);
                if (piece.Empty) continue;
                CarRim rest = skin.Out.Rim(Beside, region);
                if (!gap)
                {
                    piece.DrawBack(piece.Rim(Beside, region), Slit);
                    skin.Out.DrawBack(rest, Slit);
                    skin.Out.Append(piece);
                }
                Twice(_model.Body, CarSheet.Band(rest, new[] { V(0f, 0f), V(0f, -0.006f), V(gap ? 0.009f : Slit * 2f + 0.002f, -0.006f) }).Dress(Shut));
                Thread(skin.Out, rest, gap ? 0.007f : Slit * 2f);
            }
        }

        /// <summary>The bed of a pickup: walls down from the rails, a ribbed floor.</summary>
        private void Bed()
        {
            CarPlan p = _plan;
            CarRim rim = _lower.Out.Rim(Above, p.Bed);
            CarSheet walls = Edge(rim, (q, n) => new Vector3(0f, p.BedFloor - 0.01f - q.Y, 0f), CarPlans.Paint);
            // The wheel wells stand out into the bed.
            float r = p.Arch + 0.022f, reach = MathF.Sqrt(r * r - (p.BedFloor - p.Radius) * (p.BedFloor - p.Radius));
            walls.Cut(Beside, ArchAt(p.RearAxle, 0.022f));
            Twice(_model.Body, walls);
            var floor = new CarSheet();
            float x = 0.83f, front = -0.49f, back = p.Tail + 0.03f;
            int ribs = _level == 2 ? 1 : 10;
            for (int i = 0; i < ribs; i++)
            {
                float a = -x + i * 2f * x / ribs, b = a + 2f * x / ribs, m = (a + b) * 0.5f, w = (b - a) * 0.22f;
                if (ribs == 1)
                {
                    Quad(floor, V(a, p.BedFloor, front), V(b, p.BedFloor, front), V(b, p.BedFloor, back), V(a, p.BedFloor, back), Vector3.UnitY);
                    continue;
                }
                float[] at = { a, m - w - 0.012f, m - w, m + w, m + w + 0.012f, b }, up = { 0f, 0f, 0.012f, 0.012f, 0f, 0f };
                floor.Append(CarSheet.Grid(6, 2, (u, v) => V(at[u], p.BedFloor + up[u], v == 0 ? back : front)).Smooth(20f));
            }
            foreach (float side in new[] { -1f, 1f })
            {
                float a = side * (Between - 0.018f), b = side * 0.95f;
                floor.Cut(Above, new[] { V(a, p.RearAxle - reach), V(a, p.RearAxle + reach), V(b, p.RearAxle + reach), V(b, p.RearAxle - reach) });
            }
            _model.Body.Mesh.Add(floor.Dress(new Coat(CarStuff.Paint, 0.75f, 0.75f, 0.75f, 1f)));
        }

        /// <summary>What is left of the shells is the body.</summary>
        private void Remains()
        {
            Moulding(_lower.Out, _model.Body, true);
            if (_box != null) Twice(_model.Body, _box.Out);
            _model.Body.Mesh.Add(_lower.Out);
            CarSheet right = OtherSide(_lower.Out);
            if (_level < 2 && _plan.Flap != null)
            {
                CarSheet lid = right.Cut(Beside, _plan.Flap);
                CarRim rim = lid.Rim(Beside, _plan.Flap), rest = right.Rim(Beside, _plan.Flap);
                lid.DrawBack(rim, Slit);
                right.DrawBack(rest, Slit);
                _model.Body.Mesh.Add(lid);
                _model.Body.Mesh.Add(CarSheet.Band(rest, new[] { V(0f, 0f), V(0.002f, -0.006f), V(0.02f, -0.006f) }).Dress(Shut));
                if (!_wreck) _model.Body.Mesh.Add(Line(right, rest, Slit * 2f));
            }
            _model.Body.Mesh.Add(right);
            Twice(_model.Body, _upper.Out);
            if (!Near) return;
            Twice(_model.Body, Inside(_upper.In, (p, n) => -n * 0.03f, Lining));
            if (_box != null)
            {
                // The lining of a box is a smaller box.
                CarLoop f = _plan.Box.Foot;
                Vector3 Smaller(Vector3 p, Vector3 n) => V(MathF.Max(p.X, 0.05f - f.HalfMiddle), MathF.Min(p.Y, _plan.Box.LidAt(p.X, p.Z) - 0.05f), Math.Clamp(p.Z, f.Back + 0.05f, f.Front - 0.05f)) - p;
                Twice(_model.Body, Inside(_box.In, Smaller, new Coat(CarStuff.Trim, 0.5f, 0.51f, 0.5f)));
            }
            // Behind the sills, the rear quarters and the wings.
            float cabin = _plan.ScreenAt(0.7f) - 0.02f;
            CarSheet inner = _lower.In.Copy(), wings = inner.Cut(Beside, new[] { V(cabin, -1f), V(cabin, 3f), V(9f, 3f), V(9f, -1f) });
            // Behind the wall of a cab the skin has another back.
            if (_plan.Bed != null) inner.Cut(Beside, new[] { V(_plan.CabinBack, -1f), V(_plan.CabinBack, 3f), V(-9f, 3f), V(-9f, -1f) });
            Twice(_model.Body, Inside(inner, (p, n) => p.Y < _plan.TopLine.At(p.Z) - 0.05f && n.Y < 0.5f ? new Vector3(n.Z < -0.7f ? 0f : 0.07f, 0f, n.Z < -0.7f ? 0.03f : 0f) : -n * 0.02f, _plan.Open && !_plan.RearSeats ? Lining.Tinted(0.75f) : Card));
            int bay = _model.Body.Mesh.Vertices.Count;
            Twice(_model.Body, Inside(wings, (p, n) => -n * 0.02f, Jamb));
            if (!_wreck) _bay.Add((bay, _model.Body.Mesh.Vertices.Count));
        }
    }
}
