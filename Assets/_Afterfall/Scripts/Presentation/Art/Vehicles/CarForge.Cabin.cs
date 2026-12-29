using System;
using System.Collections.Generic;
using System.Numerics;
using static Afterfall.Presentation.Art.CarWork;

namespace Afterfall.Presentation.Art
{
    /// <summary>The cabin: floor, dashboard with its dials, steering wheel, seats, belts and the lining of the roof.</summary>
    public sealed partial class CarForge
    {
        private void Cabin()
        {
            CarPlan p = _plan;
            CarPart body = _model.Body;
            float w = p.SideAt(0.6f, p.Seat.Z) - 0.07f, front = p.ScreenAt(0f) - 0.05f, back = p.CabinBack;
            if (!Near)
            {
                // Across the street one sees that there is something in there.
                var tub = new CarSheet();
                float belt = p.TopLine.At(0f) - 0.03f;
                Lay(tub, p.FloorY, w, front, back);
                foreach ((float a, float b) in Stretches(front, back))
                {
                    float low = ByWheel((a + b) * 0.5f) ? p.Radius + p.Arch + 0.02f : p.FloorY;
                    // Beside the dashboard the wing falls away, and the wall stays below its edge.
                    float Top(float z) => z < p.DashZ - 0.15f ? belt : MathF.Min(belt, p.TopLine.At(z)) - 0.11f;
                    foreach (float s in new[] { -w, w }) Quad(tub, V(s, low, a), V(s, low, b), V(s, Top(b), b), V(s, Top(a), a), V(-MathF.Sign(s), 0f, 0f));
                }
                LineDoors(tub, w, belt);
                Stand(tub, back, p.FloorY, belt, w, Vector3.UnitZ);
                // The shelf under the screen, whose foot sweeps back to the sides.
                float side = MathF.Min(w, p.Upper.Foot.HalfAt(p.Upper.Foot.FrontSide) - 0.06f), swept = MathF.Max(p.DashZ, p.ScreenAt(side) - 0.02f);
                Quad(tub, V(-side, belt, swept), V(side, belt, swept), V(side, belt, p.DashZ), V(-side, belt, p.DashZ), Vector3.UnitY);
                Quad(tub, V(-side * 0.5f, belt, front), V(side * 0.5f, belt, front), V(side, belt, swept), V(-side, belt, swept), Vector3.UnitY);
                Quad(tub, V(-w, belt, p.DashZ), V(w, belt, p.DashZ), V(w, p.FloorY, p.DashZ + 0.1f), V(-w, p.FloorY, p.DashZ + 0.1f), -Vector3.UnitZ);
                body.Mesh.Add(tub.Dress(Card.Tinted(0.7f)));
                LineRoom();
                foreach (float x in new[] { p.Seat.X, -p.Seat.X }) body.Mesh.Add(PlainSeat(V(x, p.Seat.Y, p.Seat.Z), 0.48f).Dress(p.Cloth));
                if (p.RearSeats) body.Mesh.Add(PlainSeat(V(0f, p.Seat.Y, p.RearSeatZ), w * 1.75f).Dress(p.Cloth));
                body.Mesh.Add(Ring(p.SteeringWheel, p.SteeringRadius, 0.014f, 12, 4).Dress(CarPlans.Black));
                return;
            }
            Floor(w, front, back);
            Bulkhead();
            Dash(front);
            Steering();
            foreach (float x in new[] { p.Seat.X, -p.Seat.X }) Seat(V(x, p.Seat.Y, p.Seat.Z), 0.5f, true);
            if (p.RearSeats)
            {
                Seat(V(0f, p.Seat.Y, p.RearSeatZ), w * 1.8f, false);
                if (p.Back == BackDoor.Lid) Shelf(w);
            }
            Overhead();
        }

        /// <summary>
        /// Across the street: a lining from the wall of the tub up to the windows of the doors. Without it one looked at the back of
        /// their paint through the other window.
        /// </summary>
        private void LineDoors(CarSheet tub, float w, float belt)
        {
            CarPlan p = _plan;
            // Along the sills alone, for the posts beside the windows lean over them.
            var sills = new List<Vector2>();
            foreach (DoorPlan door in p.Doors)
            {
                float from = float.MaxValue, to = float.MinValue, sill = float.MaxValue;
                foreach (Vector2 q in door.Window) sill = MathF.Min(sill, q.Y);
                foreach (Vector2 q in door.Window)
                {
                    if (q.Y > sill + 0.04f) continue;
                    from = MathF.Min(from, q.X);
                    to = MathF.Max(to, q.X);
                }
                for (int i = 0; i < 4; i++) sills.Add(new Vector2(from + (to - from) * i / 3f, sill + 0.012f));
            }
            sills.Sort((a, b) => a.X.CompareTo(b.X));
            Vector3 Rail(int i, int row)
            {
                float z = sills[i].X, edge = p.TopLine.At(z);
                if (row == 0) return V(w - 0.002f, MathF.Min(belt, edge) - 0.13f, z);
                // The seam between body and cabin stands out into the room.
                if (row == 1) return V(MathF.Min(w, p.Upper.Foot.HalfAt(z) - 0.045f), edge, z);
                return V(p.SideAt(sills[i].Y, z) - 0.012f, sills[i].Y, z);
            }
            for (int i = 0; i + 1 < sills.Count; i++)
                for (int row = 0; row < 2; row++)
                    foreach (float s in new[] { -1f, 1f })
                    {
                        var hand = V(s, 1f, 1f);
                        Quad(tub, Rail(i, row) * hand, Rail(i + 1, row) * hand, Rail(i + 1, row + 1) * hand, Rail(i, row + 1) * hand, V(-s, 0f, 0f));
                    }
        }

        /// <summary>Half the section of a cab above its belt, a little within the skin: up the side to the eave, and over the roof to its middle.</summary>
        private Vector3[] Section(float z)
        {
            CarPlan p = _plan;
            float low = p.TopLine.At(z) - 0.03f, eave = p.RoofLine.At(z) - 0.1f, shoulder = p.Upper.Top.HalfAt(z) - 0.1f;
            var section = new Vector3[6];
            for (int i = 0; i < 4; i++)
            {
                float y = low + (eave - low) * i / 3f;
                section[i] = V(p.SideAt(y, z) - 0.025f, y, z);
            }
            section[4] = V(shoulder, p.RoofAt(shoulder, z) - 0.025f, z);
            section[5] = V(0f, p.RoofAt(0f, z) - 0.025f, z);
            return section;
        }

        /// <summary>
        /// Between the seats and a box of its own the wall goes on up to the roof. Without it one looked at the paint and the stripes
        /// on the front of the box, and saw every step in the shadow of the roof on them.
        /// </summary>
        private void Bulkhead()
        {
            if (_plan.Box == null) return;
            var wall = new CarSheet();
            Vector3[] edge = Section(_plan.CabinBack);
            var other = V(-1f, 1f, 1f);
            for (int i = 0; i < 3; i++) Quad(wall, edge[i] * other, edge[i], edge[i + 1], edge[i + 1] * other, Vector3.UnitZ);
            foreach (float s in new[] { -1f, 1f })
            {
                var hand = V(s, 1f, 1f);
                Quad(wall, V(0f, edge[3].Y, edge[3].Z), edge[3] * hand, edge[4] * hand, edge[5], Vector3.UnitZ);
            }
            _model.Body.Mesh.Add(wall.Dress(Card.Tinted(1.2f)));
        }

        /// <summary>Across the street: the lining of a high cab, and of the load behind it where that is open to it, for one looks up into them through the windows.</summary>
        private void LineRoom()
        {
            CarPlan p = _plan;
            if (!p.Open || p.RearSeats) return;
            Bulkhead();
            float back = p.Box != null ? p.CabinBack : p.Tail + 0.15f, post = float.MaxValue, front = p.Upper.Top.FrontSide - 0.08f;
            foreach (Vector2 q in p.Doors[0].Window) post = MathF.Min(post, q.X);
            var room = new CarSheet();
            // The sides reach to the windows of the doors, the roof to the windscreen.
            void Stretch(float from, float to, int row)
            {
                Vector3[] a = Section(from), b = Section(to);
                for (; row < 5; row++)
                    foreach (float s in new[] { -1f, 1f })
                    {
                        var hand = V(s, 1f, 1f);
                        Quad(room, a[row] * hand, b[row] * hand, b[row + 1] * hand, a[row + 1] * hand, row < 3 ? V(-s, 0f, 0f) : -Vector3.UnitY);
                    }
            }
            int steps = p.Box != null ? 1 : 3;
            for (int i = 0; i < steps; i++) Stretch(back + (post - back) * i / steps, back + (post - back) * (i + 1) / steps, 0);
            Stretch(post, front, 3);
            _model.Body.Mesh.Add(room.Dress(Lining.Tinted(0.75f)));
            if (p.Box != null) LineBox();
        }

        /// <summary>The walls and the roof of a box from within, round its windows. They end above the wheels.</summary>
        private void LineBox()
        {
            CarPlan p = _plan;
            CarLoop foot = p.Box.Foot;
            float x = foot.HalfMiddle - 0.05f, back = foot.Back + 0.06f, front = foot.Front - 0.05f, low = p.Radius + p.Arch + 0.06f, top = p.Box.LidAt(x, 0f) - 0.05f;
            var walls = new CarSheet();
            Quad(walls, V(-x, low, front), V(x, low, front), V(x, top, front), V(-x, top, front), -Vector3.UnitZ);
            Quad(walls, V(-x, top, back), V(x, top, back), V(x, top, front), V(-x, top, front), -Vector3.UnitY);
            void Wall(float z0, float z1, float y0, float y1)
            {
                foreach (float s in new[] { -x, x }) Quad(walls, V(s, y0, z0), V(s, y0, z1), V(s, y1, z1), V(s, y1, z0), V(-s, 0f, 0f));
            }
            // From the front to the back: below and above each window, and whole between them.
            var panes = new List<Vector2[]>(p.Panes);
            panes.Sort((a, b) => b[0].X.CompareTo(a[0].X));
            float from = front;
            foreach (Vector2[] pane in panes)
            {
                Vector2 least = pane[0], most = pane[0];
                foreach (Vector2 q in pane)
                {
                    least = Vector2.Min(least, q);
                    most = Vector2.Max(most, q);
                }
                least -= new Vector2(0.02f);
                most += new Vector2(0.02f);
                Wall(most.X, from, low, top);
                Wall(least.X, most.X, low, least.Y);
                Wall(least.X, most.X, most.Y, top);
                from = least.X;
            }
            Wall(back, from, low, top);
            _model.Body.Mesh.Add(walls.Dress(new Coat(CarStuff.Trim, 0.5f, 0.51f, 0.5f)));
        }

        private void Floor(float w, float front, float back)
        {
            CarPlan p = _plan;
            CarPart body = _model.Body;
            float wide = MathF.Min(w + 0.03f, p.SideAt(0.6f, front) - 0.05f);
            float[] x = { -1f, -0.16f, -0.12f, -0.08f, 0.08f, 0.12f, 0.16f, 1f };
            float[] up = { 0f, 0f, 0.11f, 0.15f, 0.15f, 0.11f, 0f, 0f };
            var floor = new CarSheet();
            foreach ((float a, float b) in Stretches(front - 0.12f, back))
            {
                float half = ByWheel((a + b) * 0.5f) ? MathF.Min(wide, Between) : wide;
                floor.Append(CarSheet.Grid(x.Length, 2, (u, v) => V(MathF.Abs(x[u]) == 1f ? x[u] * half : x[u], p.FloorY + up[u], v == 0 ? b : a)).Smooth(35f));
            }
            float toes = ByWheel(front - 0.06f) ? MathF.Min(wide, Between) : wide;
            floor.Append(CarSheet.Grid(x.Length, 2, (u, v) => V(MathF.Abs(x[u]) == 1f ? x[u] * toes : x[u], p.FloorY + (v == 1 ? 0.3f : up[u]), v == 0 ? front - 0.12f : front)).Smooth(35f));
            body.Mesh.Add(floor.Dress(p.Carpet));
            // The wall in front of the feet.
            var wall = new CarSheet();
            Stand(wall, front, p.FloorY + 0.28f, p.TopLine.At(front) - 0.02f, wide, -Vector3.UnitZ);
            body.Mesh.Add(wall.Dress(p.Carpet.Tinted(0.7f)));
            if (p.RearSeats && p.Back == BackDoor.Lid || !p.RearSeats)
            {
                wall = new CarSheet();
                // It narrows to the foot of the window as the side of the car does.
                float belt = p.TopLine.At(back), low = MathF.Min(w + 0.03f, p.SideAt(0.6f, back) - 0.05f), high = MathF.Min(low, p.Upper.Foot.HalfAt(back) - 0.06f);
                void Across(float z, Vector3 n)
                {
                    Stand(wall, z, p.FloorY, belt - 0.12f, low, n);
                    Quad(wall, V(-low, belt - 0.12f, z), V(low, belt - 0.12f, z), V(high, belt, z), V(-high, belt, z), n);
                }
                Across(back, Vector3.UnitZ);
                // A van's load is behind a wall.
                if (!p.RearSeats && p.Open) Across(back - 0.02f, -Vector3.UnitZ);
                body.Mesh.Add(wall.Dress(p.Carpet));
            }
            // Mats, pedals, the lever between the seats and the brake behind it.
            float rest = ByWheel(p.DashZ + 0.18f) ? MathF.Min(0.66f, Between - 0.03f) : 0.66f;
            foreach (float s in new[] { -1f, 1f }) body.Mesh.Add(Box(V((0.24f + rest) * 0.5f * s, p.FloorY + 0.006f, p.DashZ - 0.07f), V(rest - 0.24f, 0.01f, 0.5f), 0.003f).Dress(CarPlans.Rubber));
            for (int i = 0; i < 3; i++)
            {
                float px = p.Seat.X - 0.1f + i * 0.1f;
                body.Mesh.Add(Box(V(px, p.FloorY + 0.13f, front - 0.17f), V(i == 2 ? 0.045f : 0.065f, i == 2 ? 0.1f : 0.055f, 0.012f), 0.004f, null).Moved(Matrix4x4.CreateTranslation(0f, 0f, 0f)).Dress(CarPlans.Rubber));
                body.Mesh.Add(Rod(V(px, p.FloorY + 0.13f, front - 0.165f), V(px, p.FloorY + 0.36f, front - 0.06f), 0.007f, 5).Dress(CarPlans.Under.Tinted(2f)));
            }
            float c = p.DashZ - 0.14f;
            body.Mesh.Add(Taper(V(0f, p.FloorY + 0.13f, c - 0.12f), V(0.2f, 0.62f), V(0.17f, 0.56f), 0.1f, 0.02f).Dress(p.Fascia));
            body.Mesh.Add(Lathe(new[] { V(0f, 0.05f), V(0.018f, 0.045f), V(0.035f, 0.02f), V(0.05f, 0f) }, 12).Moved(Matrix4x4.CreateRotationZ(MathF.PI * 0.5f) * Matrix4x4.CreateTranslation(0f, p.FloorY + 0.225f, c)).Dress(CarPlans.Rubber));
            body.Mesh.Add(Rod(V(0f, p.FloorY + 0.23f, c), V(-0.01f, p.FloorY + 0.4f, c - 0.03f), 0.007f, 6).Dress(CarPlans.Chrome));
            body.Mesh.Add(Cushion(V(0.045f, 0.045f), V(0.04f, 0.04f), 0.055f, 0.018f, 0f, 4).Moved(Matrix4x4.CreateTranslation(-0.01f, p.FloorY + 0.385f, c - 0.032f)).Dress(CarPlans.Black));
            body.Mesh.Add(Tube(new[] { V(0.02f, p.FloorY + 0.23f, c - 0.36f), V(0.02f, p.FloorY + 0.29f, c - 0.2f) }, 0.013f, 7).Dress(CarPlans.Black));
        }

        private void Dash(float front)
        {
            CarPlan p = _plan;
            CarPart body = _model.Body;
            float z = p.DashZ, top = MathF.Min(p.TopLine.At(front) + 0.01f, p.SteeringWheel.Y + 0.005f), half = p.SideAt(top - 0.1f, z) - 0.075f;
            Vector2[] section =
            {
                V(front + 0.03f, top - 0.005f), V(z + 0.2f, top), V(z + 0.07f, top - 0.002f), V(z + 0.02f, top - 0.012f), V(z - 0.004f, top - 0.04f), V(z - 0.004f, top - 0.075f), V(z + 0.012f, top - 0.12f), V(z + 0.03f, top - 0.17f),
                V(z + 0.036f, top - 0.27f), V(z + 0.06f, top - 0.31f), V(z + 0.13f, top - 0.33f), V(front, top - 0.34f)
            };
            const int across = 25;
            CarSheet dash = CarSheet.Grid(across, section.Length, (u, v) =>
            {
                float t = u / (float)(across - 1) * 2f - 1f;
                // It comes forward a little to the doors; its shelf ends behind the foot of the screen, which sweeps back.
                float to = section[v].X + 0.05f * t * t * (v > 1 && v < 11 ? 1f : 0f), dip = v < 3 ? 0.022f * t * t * t * t : 0f;
                return V(t * half, section[v].Y - dip, MathF.Min(to, p.ScreenAt(t * half) + (v == 0 || v > 9 ? 0.02f : 0.01f)));
            }, null, true).Smooth(34f);
            // The box for gloves is a piece of it.
            float gx = p.Seat.X < 0f ? 0.4f : -0.4f;
            Vector2[] lid = Pane(gx - 0.2f, top - 0.275f, gx + 0.2f, top - 0.15f, 0.015f, 3);
            Func<CarVertex, bool> face = v => v.N.Z < -0.35f;
            CarSheet flap = dash.Cut(Behind, lid, face);
            if (!flap.Empty)
            {
                CarRim rim = flap.Rim(Behind, lid), rest = dash.Rim(Behind, lid);
                flap.DrawBack(rim, 0.002f);
                dash.DrawBack(rest, 0.002f);
                _model.Glovebox = new CarPart { Name = "Glovebox", Hinge = V(gx, top - 0.275f, z + 0.036f), Axis = Vector3.UnitX, Swing = -70f };
                _model.Glovebox.Mesh.Add(flap.Dress(p.Fascia));
                _model.Glovebox.Mesh.Add(Edge(rim, (q, n) => V(0f, 0f, 0.016f), p.Fascia));
                _model.Glovebox.Mesh.Add(Inside(flap, (q, n) => V(0f, 0f, 0.016f), p.Fascia.Tinted(0.7f)));
                _model.Glovebox.Mesh.Add(Box(V(gx, top - 0.168f, z + 0.026f), V(0.09f, 0.018f, 0.012f), 0.004f).Dress(CarPlans.Black));
                body.Mesh.Add(Edge(rest, (q, n) => V(0f, 0f, 0.17f), p.Fascia.Tinted(0.6f)));
                var end = new CarSheet();
                Quad(end, V(gx - 0.2f, top - 0.275f, z + 0.2f), V(gx + 0.2f, top - 0.275f, z + 0.2f), V(gx + 0.2f, top - 0.15f, z + 0.2f), V(gx - 0.2f, top - 0.15f, z + 0.2f), -Vector3.UnitZ);
                body.Mesh.Add(end.Dress(p.Fascia.Tinted(0.5f)));
            }
            body.Mesh.Add(dash.Dress(p.Fascia));
            // The hood over the instruments, and the dials under it.
            float dx = p.Seat.X, dy = top - 0.035f;
            CarSheet hood = CarSheet.Grid(13, 4, (u, v) =>
            {
                float t = u / 12f * 2f - 1f, arch = MathF.Sqrt(MathF.Max(0f, 1f - t * t * t * t));
                float[] depth = { z + 0.17f, z + 0.03f, z - 0.03f, z - 0.028f }, rise = { 0.02f, 0.072f, 0.076f, 0.064f };
                return V(dx + t * 0.2f, top - 0.03f + (rise[v] + 0.012f) * arch, depth[v]);
            }, null, true).Smooth(40f);
            body.Mesh.Add(hood.Dress(p.Fascia));
            body.Mesh.Add(Inside(hood, (q, n) => -n * 0.004f, p.Fascia.Tinted(0.4f)));
            Vector2[] glass = CarWork.Round(4, new Vector3(-0.175f, -0.055f, 0.02f), new Vector3(-0.165f, 0.075f, 0.05f), new Vector3(0.165f, 0.075f, 0.05f), new Vector3(0.175f, -0.055f, 0.02f));
            Matrix4x4 board = Set(V(dx, dy, z - 0.006f), 8f);
            body.Mesh.Add(Plate(glass, 0.03f).Moved(board).Dress(new Coat(CarStuff.Trim, 0.008f, 0.008f, 0.009f)));
            Dial(board, V(-0.075f, 0.005f), 0.052f, SpeedStrokes, 0f, CarModel.Speed);
            Dial(board, V(0.055f, 0.005f), 0.052f, RevStrokes, 0f, CarModel.Revs);
            Dial(board, V(0.138f, 0.028f), 0.024f, 4, 0f, CarModel.Fuel);
            Dial(board, V(0.138f, -0.028f), 0.024f, 4, 0.3f);
            // Middle: two vents, the radio, the heater's knobs.
            foreach (float s in new[] { -0.075f, 0.075f }) Vent(V(s, top - 0.055f, z - 0.004f), 0.12f);
            foreach (float s in new[] { -1f, 1f }) Vent(V(s * (half - 0.09f), top - 0.055f, z + 0.038f), 0.1f);
            body.Mesh.Add(Box(V(0f, top - 0.135f, z + 0.018f), V(0.19f, 0.055f, 0.03f), 0.004f).Dress(CarPlans.Black));
            body.Mesh.Add(Box(V(0f, top - 0.128f, z + 0.002f), V(0.09f, 0.018f, 0.002f), 0f).Dress(new Coat(CarStuff.Dial, 0.02f, 0.16f, 0.07f, 0f, CarLight.None, 0.4f)));
            foreach (float s in new[] { -0.075f, 0.075f }) Knob(V(s, top - 0.135f, z + 0.002f), 0.011f);
            foreach (float s in new[] { -0.065f, 0f, 0.065f }) Knob(V(s, top - 0.215f, z + 0.031f), 0.017f);
        }

        private void Vent(Vector3 at, float width)
        {
            CarPart body = _model.Body;
            body.Mesh.Add(Box(at, V(width, 0.052f, 0.012f), 0.005f).Dress(CarPlans.Black));
            for (int i = 0; i < 4; i++) body.Mesh.Add(Box(at + V(0f, -0.016f + i * 0.0107f, -0.0075f), V(width - 0.014f, 0.003f, 0.006f), 0f).Dress(CarPlans.Black.Tinted(2.4f)));
        }

        private void Knob(Vector3 at, float r) =>
            _model.Body.Mesh.Add(Lathe(new[] { V(0f, 0.016f), V(r * 0.85f, 0.016f), V(r, 0.011f), V(r, -0.004f) }, 14, 40f).Moved(Set(at, 0f, 90f)).Dress(CarPlans.Black.Tinted(1.3f)));

        /// <summary>The long strokes of the speedometer, one every 20 km/h, and of the rev counter, one every 1,000 turns a minute.</summary>
        private const int SpeedStrokes = 9, RevStrokes = 8, QuadStrokes = 6;

        /// <summary>What the last stroke stands for: kilometers an hour, on a quad bike and on the others, and turns a minute.</summary>
        public const float SpeedEnd = (SpeedStrokes - 1) * 20f, QuadSpeedEnd = (QuadStrokes - 1) * 20f, RevsEnd = (RevStrokes - 1) * 1000f;

        /// <summary>How far round a needle goes from its first stroke to its last (degrees).</summary>
        private const float NeedleSwing = 270f;

        /// <summary>A dial with its strokes and a needle, on the board of the instruments. A needle with a name is a part of its own that turns.</summary>
        private void Dial(Matrix4x4 board, Vector2 at, float r, int strokes, float reading, string turns = null)
        {
            var white = new Coat(CarStuff.Dial, 0.62f, 0.62f, 0.58f);
            CarPart body = _model.Body;
            var ring = new CarSheet();
            for (int i = 0; i < 24; i++)
            {
                float a = i * MathF.PI / 12f, b = (i + 1) * MathF.PI / 12f;
                Vector3 On(float angle, float q) => V(at.X + MathF.Cos(angle) * q, at.Y + MathF.Sin(angle) * q, -0.0008f);
                Quad(ring, On(a, r), On(b, r), On(b, r * 0.965f), On(a, r * 0.965f), -Vector3.UnitZ);
            }
            body.Mesh.Add(ring.Moved(board).Dress(CarPlans.Chrome.Tinted(0.6f)));
            var marks = new CarSheet();
            void Stroke(float turn, float from, float to, float wide)
            {
                float a = (225f - turn * NeedleSwing) * MathF.PI / 180f;
                Vector3 d = V(MathF.Cos(a), MathF.Sin(a), 0f), side = V(-d.Y, d.X, 0f) * wide, m = V(at.X, at.Y, -0.0012f);
                Quad(marks, m + d * from - side, m + d * from + side, m + d * to + side, m + d * to - side, -Vector3.UnitZ);
            }
            for (int i = 0; i < strokes * 2 - 1; i++) Stroke(i / (strokes * 2f - 2f), r * (i % 2 == 0 ? 0.72f : 0.8f), r * 0.9f, r * (i % 2 == 0 ? 0.022f : 0.012f));
            body.Mesh.Add(marks.Moved(board).Dress(white));
            marks = new CarSheet();
            Stroke(reading, -r * 0.12f, r * 0.8f, r * 0.02f);
            CarPart on = turns == null ? body : Turning(turns, Vector3.Transform(V(at.X, at.Y, 0f), board), Vector3.TransformNormal(Vector3.UnitZ, board), -NeedleSwing);
            on.Mesh.Add(marks.Moved(Matrix4x4.CreateTranslation(0f, 0f, -0.0015f) * board).Dress(new Coat(CarStuff.Dial, 0.75f, 0.12f, 0.03f)));
        }

        /// <summary>A part that turns while somebody drives.</summary>
        private CarPart Turning(string name, Vector3 hinge, Vector3 axis, float swing)
        {
            var part = new CarPart { Name = name, Hinge = hinge, Axis = axis, Swing = swing };
            _model.Turning.Add(part);
            return part;
        }

        private void Steering()
        {
            CarPlan p = _plan;
            CarPart body = _model.Body;
            float r = p.SteeringRadius;
            // Its own frame: the face looks along -z before it leans.
            Matrix4x4 pose = Set(p.SteeringWheel, p.SteeringLean);
            // Seen from the seat it turns with the hands; clockwise is backwards about the way ahead.
            CarPart wheel = Turning(CarModel.Steering, p.SteeringWheel, Vector3.TransformNormal(Vector3.UnitZ, pose), -CarGrips.Turn);
            CarSheet rim = Ring(Vector3.Zero, r, 0.0145f, 36, 9, false);
            wheel.Mesh.Add(rim.Moved(pose).Dress(CarPlans.Black.Tinted(0.9f)));
            // The boss hangs low and the spokes drop to the rim: above them the driver reads the dials, whose needles rest at the bottom.
            Vector2[] boss = CarWork.Round(4, new Vector3(-0.055f, -0.08f, 0.02f), new Vector3(-0.072f, 0.012f, 0.02f), new Vector3(0.072f, 0.012f, 0.02f), new Vector3(0.055f, -0.08f, 0.02f));
            wheel.Mesh.Add(Plate(boss, 0.035f).Moved(Matrix4x4.CreateTranslation(0f, 0f, 0.002f) * pose).Dress(CarPlans.Black));
            foreach ((float a, float b) in new[] { (192f, 190f), (-12f, -10f), (270f, 270f) })
            {
                Vector3 On(float angle, float q) => V(MathF.Cos(angle * MathF.PI / 180f) * q, MathF.Sin(angle * MathF.PI / 180f) * q, 0f);
                wheel.Mesh.Add(Tube(new[] { On(a, 0.05f) + V(0f, 0f, 0.016f), On(b, r) }, 0.013f, 6, false).Moved(Matrix4x4.CreateScale(1f, 1f, 0.7f) * pose).Dress(CarPlans.Black));
            }
            var column = Vector3.Transform(V(0f, 0f, 0.03f), pose);
            Vector3 way = Vector3.TransformNormal(Vector3.UnitZ, pose);
            body.Mesh.Add(Tube(new[] { column, column + way * 0.3f }, 0.02f, 10).Dress(p.Fascia));
            foreach (float s in new[] { -1f, 1f }) body.Mesh.Add(Tube(new[] { column + way * 0.05f, column + way * 0.05f + V(s * 0.14f, 0.02f, -0.02f) }, 0.007f, 6).Dress(CarPlans.Black));
        }

        /// <summary>A ring in the plane of x and y, or laid as the steering wheel leans.</summary>
        private CarSheet Ring(Vector3 at, float r, float thick, int sides, int around, bool lean = true)
        {
            var path = new List<Vector3>();
            for (int i = 0; i <= sides; i++) path.Add(V(MathF.Cos(i * 2f * MathF.PI / sides) * r, MathF.Sin(i * 2f * MathF.PI / sides) * r, 0f));
            CarSheet ring = Tube(path, thick, around, false).Smooth(80f);
            return ring.Moved(lean ? Set(at, _plan.SteeringLean) : Matrix4x4.CreateTranslation(at));
        }

        private static CarSheet PlainSeat(Vector3 at, float width)
        {
            CarSheet s = Box(at + V(0f, 0.2f, 0.02f), V(width, 0.18f, 0.5f), 0.03f);
            s.Append(Box(V(0f, 0.3f, 0f), V(width * 0.94f, 0.6f, 0.12f), 0.04f).Moved(Set(at + V(0f, 0.27f, -0.24f), -14f)));
            for (int i = 0; i < (width > 0.8f ? 2 : 1); i++) s.Append(Box(at + V(width > 0.8f ? -0.35f + i * 0.7f : 0f, 0.94f, -0.4f), V(0.25f, 0.14f, 0.07f), 0.025f));
            return s;
        }

        /// <summary>A seat with a swelling squab, bolstered sides and a head rest; or the bench behind.</summary>
        private void Seat(Vector3 at, float width, bool single)
        {
            CarPlan p = _plan;
            CarPart body = _model.Body;
            Coat cloth = p.Cloth, side = p.Cloth.Tinted(0.6f);
            void Put(CarSheet s, Coat coat) => body.Mesh.Add(s.Dress(coat));
            const float lean = -15f;
            if (single)
            {
                foreach (float s in new[] { -1f, 1f }) Put(Box(at + V(s * 0.17f, 0.035f, 0f), V(0.035f, 0.05f, 0.5f), 0.006f), CarPlans.Under.Tinted(1.5f));
                Put(Cushion(V(width - 0.02f, 0.5f), V(width - 0.04f, 0.5f), 0.12f, 0.04f, 0f).Moved(Set(at + V(0f, 0.06f, 0.02f))), side);
                Put(Cushion(V(width - 0.15f, 0.47f), V(width - 0.19f, 0.44f), 0.07f, 0.03f, 0.018f).Moved(Set(at + V(0f, 0.165f, 0.025f), -4f)), cloth);
                foreach (float s in new[] { -1f, 1f }) Put(Cushion(V(0.075f, 0.46f), V(0.055f, 0.42f), 0.1f, 0.03f, 0.01f).Moved(Set(at + V(s * (width * 0.5f - 0.05f), 0.155f, 0.02f), -4f, 0f, s * 6f)), side);
                Matrix4x4 back = Matrix4x4.CreateRotationX(lean * MathF.PI / 180f) * Matrix4x4.CreateTranslation(at + V(0f, 0.2f, -0.2f));
                Put(Taper(V(0f, 0f, -0.03f), V(width - 0.03f, 0.12f), V(width - 0.12f, 0.08f), 0.61f, 0.035f, default, back), side);
                Put(Taper(V(0f, 0.03f, 0.03f), V(width - 0.17f, 0.075f), V(width - 0.2f, 0.06f), 0.54f, 0.028f, default, back), cloth);
                foreach (float s in new[] { -1f, 1f }) Put(Taper(V(s * (width * 0.5f - 0.06f), 0.03f, 0.03f), V(0.07f, 0.13f), V(0.05f, 0.07f), 0.5f, 0.026f, V(-s * 0.03f, 0f, 0f), back), side);
                HeadRest(back, 0f, cloth, side);
                return;
            }
            // The bench sits between the wheel wells and grows broader in front of them and above them.
            float ahead = at.Z + 0.28f, wells = Math.Clamp(p.RearAxle + p.Arch + 0.027f, at.Z - 0.21f, ahead - 0.12f), narrow = MathF.Min(width, Between * 2f - 0.01f);
            Put(Cushion(V(narrow, 0.5f), V(narrow - 0.03f, 0.48f), 0.24f, 0.05f, 0.012f).Moved(Set(at + V(0f, 0.02f, 0.03f), -3f)), cloth);
            Put(Cushion(V(width, ahead - wells), V(width - 0.03f, ahead - wells - 0.02f), 0.236f, 0.05f, 0.01f).Moved(Set(V(0f, at.Y + 0.02f, (ahead + wells) * 0.5f), -3f)), cloth);
            Matrix4x4 bench = Matrix4x4.CreateRotationX(-20f * MathF.PI / 180f) * Matrix4x4.CreateTranslation(at + V(0f, 0.22f, -0.2f));
            float over = Math.Clamp((p.Radius + p.Arch + 0.03f - at.Y - 0.22f) / 0.94f, 0f, 0.4f);
            Put(Taper(V(0f, 0f, 0f), V(narrow, 0.15f), V(narrow, 0.12f), over + 0.06f, 0.045f, default, bench), side);
            Put(Taper(V(0f, over, 0f), V(width - 0.02f - over * 0.2f, 0.13f), V(width - 0.14f, 0.1f), 0.58f - over, 0.045f, default, bench), side);
            foreach (float s in new[] { -1f, 1f }) Put(Taper(V(s * width * 0.21f, 0.05f, 0.05f), V(width * 0.34f, 0.09f), V(width * 0.34f, 0.07f), 0.48f, 0.035f, default, bench), cloth);
            foreach (float s in new[] { -1f, 1f }) HeadRest(bench, s * width * 0.23f, cloth, side);
        }

        private void HeadRest(Matrix4x4 back, float x, Coat cloth, Coat side)
        {
            CarPart body = _model.Body;
            foreach (float s in new[] { -0.05f, 0.05f }) body.Mesh.Add(Rod(V(x + s, 0.58f, -0.01f), V(x + s, 0.68f, 0f), 0.006f, 6, false).Moved(back).Dress(CarPlans.Chrome));
            body.Mesh.Add(Taper(V(x, 0.645f, 0.005f), V(0.26f, 0.085f), V(0.22f, 0.07f), 0.15f, 0.032f, V(0f, 0f, 0.012f), back).Dress(cloth.Tinted(0.85f)));
        }

        private void Shelf(float w)
        {
            CarPlan p = _plan;
            float z0 = p.CabinBack - 0.1f, z1 = p.CabinBack + 0.04f, y = p.TopLine.At(z0) - 0.015f;
            _model.Body.Mesh.Add(Box(V(0f, y, (z0 + z1) * 0.5f), V(p.Upper.Foot.HalfAt(z0) * 2f - 0.24f, 0.02f, z1 - z0), 0.004f).Dress(p.Carpet.Tinted(1.3f)));
        }

        private void Overhead()
        {
            CarPlan p = _plan;
            CarPart body = _model.Body;
            float z = p.Upper.Top.Front - 0.05f, y = p.RoofLine.At(z) - 0.03f;
            foreach (float s in new[] { -1f, 1f }) body.Mesh.Add(Box(V(s * 0.3f, y - 0.016f, z - 0.09f), V(0.36f, 0.014f, 0.15f), 0.005f).Moved(Matrix4x4.Identity).Dress(Lining.Tinted(1.1f)));
            // The mirror hangs behind the screen, the lamp under the roof.
            body.Mesh.Add(Rod(V(0f, y + 0.02f, z + 0.01f), V(0f, y - 0.055f, z - 0.02f), 0.007f, 6).Dress(CarPlans.Black));
            body.Mesh.Add(Cushion(V(0.24f, 0.062f), V(0.22f, 0.05f), 0.026f, 0.011f, 0f).Moved(Set(V(0f, y - 0.075f, z - 0.045f), 90f, 8f)).Dress(CarPlans.Black));
            body.Mesh.Add(Silver(Box(V(0f, 0f, 0f), V(0.225f, 0.05f, 0.002f), 0.0005f, Set(V(0f, y - 0.075f, z - 0.0465f), 0f, 8f)), V(0f, y - 0.075f, z - 0.0465f)));
            float mid = p.Seat.Z - 0.25f;
            body.Mesh.Add(Box(V(0f, p.RoofAt(0f, mid) - 0.04f, mid), V(0.13f, 0.02f, 0.07f), 0.006f).Dress(new Coat(CarStuff.Lens, 0.6f, 0.58f, 0.5f)));
            // Belts: from the post over the shoulder down to the sill, their buckles by the lever.
            if (p.Doors.Length == 0) return;
            float post = p.Doors[0].HandleZ < p.Doors[0].HingeZ ? p.Seat.Z - 0.2f : p.Seat.Z;
            foreach (float s in new[] { -1f, 1f })
            {
                float high = 1.14f, x0 = s * (p.SideAt(high, post) - 0.045f), x1 = s * (p.SideAt(0.35f, post) - 0.1f);
                Strap(V(x0, high, post), V(x1, p.FloorY + 0.12f, post - 0.02f), 0.045f);
                body.Mesh.Add(Box(V(x0, high, post), V(0.016f, 0.06f, 0.045f), 0.006f).Dress(CarPlans.Black));
                body.Mesh.Add(Box(V(s * 0.115f, p.FloorY + 0.33f, p.Seat.Z - 0.14f), V(0.022f, 0.09f, 0.045f), 0.006f).Dress(CarPlans.Black));
                body.Mesh.Add(Box(V(s * 0.115f, p.FloorY + 0.375f, p.Seat.Z - 0.14f), V(0.018f, 0.006f, 0.03f), 0.001f).Dress(new Coat(CarStuff.Plastic, 0.4f, 0.02f, 0.01f)));
            }
        }

        /// <summary>Where the driver's eyes are.</summary>
        private Vector3 Driver => _plan.Seat + V(0f, 0.96f, _plan.Lower == null ? 0.03f : -0.1f);

        /// <summary>
        /// The glass of a mirror, set for the driver: in its middle the eyes see the road behind where it meets the sky. It is rounded
        /// a little, as such glasses are, so that road, horizon and sky all find room on it. Only what it shows is turned; the glass
        /// itself lies flat in its shell.
        /// </summary>
        private CarSheet Silver(CarSheet glass, Vector3 middle)
        {
            const float round = 1.1f;
            Vector3 back = Vector3.Normalize(V(0f, 0.02f, -1f)), aim = Vector3.Normalize(Vector3.Normalize(Driver - middle) + back);
            return glass.Dress(new Coat(CarStuff.Mirror, 0.7f, 0.72f, 0.75f)).Each(v =>
            {
                Vector3 off = v.P - middle;
                if (v.N.Z < -0.7f) v.N = Vector3.Normalize(aim + (off - aim * Vector3.Dot(off, aim)) / round);
                return v;
            });
        }

        private void Strap(Vector3 a, Vector3 b, float wide)
        {
            var s = new CarSheet();
            Vector3 side = V(0f, 0f, wide * 0.5f), n = Vector3.Normalize(Vector3.Cross(b - a, side));
            Quad(s, a - side, a + side, b + side, b - side, n);
            Quad(s, a - side - n * 0.002f, a + side - n * 0.002f, b + side - n * 0.002f, b - side - n * 0.002f, -n);
            _model.Body.Mesh.Add(s.Dress(new Coat(CarStuff.Cloth, 0.03f, 0.03f, 0.032f)));
        }
    }
}
