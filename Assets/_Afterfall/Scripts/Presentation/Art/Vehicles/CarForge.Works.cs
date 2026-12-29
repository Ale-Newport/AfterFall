using System;
using System.Collections.Generic;
using System.Numerics;
using static Afterfall.Presentation.Art.CarWork;

namespace Afterfall.Presentation.Art
{
    /// <summary>What makes a taxi a taxi: liveries, roof signs, light bars, guards, rails, and the letters on the doors.</summary>
    public sealed partial class CarForge
    {
        private static readonly Coat White = new Coat(CarStuff.Enamel, 0.72f, 0.72f, 0.7f, 0.35f);

        /// <summary>Another colour is laid on before anything is cut, so that it runs over doors and gaps as a painter's would.</summary>
        private void Livery()
        {
            CarPlan p = _plan;
            switch (p.Visual)
            {
                case "taxi":
                    // Checks along the sides: the shader paints them, two rows to the band.
                    Recoat(_lower, new[] { V(-2.02f, 0.6f), V(-2.02f, 0.7f), V(1.98f, 0.7f), V(1.98f, 0.6f) }, new Coat(CarStuff.Enamel, 0.02f, 0.02f, 0.02f, 0.3f, CarLight.None, 1f), null, v => v.N.X < -0.6f);
                    break;
                case "police":
                    foreach (DoorPlan door in p.Doors)
                    {
                        Recoat(_lower, door.Region, White);
                        Recoat(_upper, door.Region, White);
                    }
                    Recoat(_lower, new[] { V(-2.1f, 0.56f), V(-2.1f, 0.6f), V(2.05f, 0.6f), V(2.05f, 0.56f) }, new Coat(CarStuff.Enamel, 0.62f, 0.4f, 0.06f, 0.3f), null, v => v.N.X < -0.6f);
                    break;
                case "ambulance":
                    var stripe = new Coat(CarStuff.Enamel, 0.6f, 0.07f, 0.015f, 0.35f);
                    Recoat(_lower, new[] { V(0f, 0.98f), V(0f, 1.07f), V(9f, 1.07f), V(9f, 0.98f) }, stripe, null, v => v.A.Y < 1f);
                    foreach ((float low, float high) in new[] { (0.98f, 1.2f), (1.24f, 1.27f) })
                        Recoat(_box, new[] { V(-9f, low), V(-9f, high), V(9f, high), V(9f, low) }, stripe, null, v => v.A.Y < 1f);
                    break;
            }
        }

        /// <summary>
        /// Letters on the sides, on doors that open or on the body; each side reads from left to right. Far off only the tall ones
        /// are left, a little before the skin, which has fewer corners there.
        /// </summary>
        private void Write(CarPart left, CarPart right, string text, float z, float y, float height, float width, Coat coat, float off = 0.0016f)
        {
            int before = _model.Body.Mesh.Solid.Count;
            if (_level == 2)
            {
                if (height < 0.125f) return;
                off = 0.012f;
            }
            foreach (int side in new[] { -1, 1 })
            {
                // Seen from the left the front is on the left hand.
                CarSheet s = Letters(text, height, width).Each(v =>
                {
                    var q = V(0f, y + v.P.Y, z + v.P.X * side);
                    q.X = side * (_plan.SideAt(q.Y, q.Z) + off);
                    v.P = q;
                    v.N = V(side, 0f, 0f);
                    return v;
                });
                (side < 0 ? left : right).Mesh.Add(Facing(s, V(side, 0f, 0f)).Dress(coat));
            }
            if (_level == 2) _model.Written = (before, _model.Body.Mesh.Solid.Count - before);
        }

        /// <summary>Room for the number of each vehicle of the fleet on both sides, as flat as the skin is there (<see cref="Numbers"/>).</summary>
        private void Badge(CarPart left, CarPart right, float z, float y, float height, float width, bool pale)
        {
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 On(float across, float up) => V(side * _plan.SideAt(y + up, z + across * side), y + up, z + across * side);
                Vector3 middle = On(0f, 0f), x = Vector3.Normalize(On(width * 0.5f, 0f) - On(-width * 0.5f, 0f)), upwards = On(0f, height * 0.5f) - On(0f, -height * 0.5f), into = Vector3.Normalize(Vector3.Cross(x, upwards)), foot = Vector3.Cross(into, x);
                // Before the highest spot of the skin behind it.
                float off = 0f;
                foreach (float a in new[] { -0.5f, -0.25f, 0f, 0.25f, 0.5f })
                    foreach (float b in new[] { -0.5f, -0.25f, 0f, 0.25f, 0.5f }) off = MathF.Max(off, -Vector3.Dot(On(a * width, b * height) - middle, into));
                middle -= into * (off + 0.0026f);
                _badges.Add(new CarBadge
                {
                    Pose = new Matrix4x4(x.X, x.Y, x.Z, 0f, foot.X, foot.Y, foot.Z, 0f, into.X, into.Y, into.Z, 0f, middle.X, middle.Y, middle.Z, 1f),
                    On = (side < 0 ? left : right).Name, Height = height, Width = width, Pale = pale
                });
            }
        }

        /// <summary>The number of a vehicle within its fleet: the last three figures of its plate.</summary>
        public static string FleetNumber(string plate)
        {
            string figures = "";
            for (int i = plate.Length - 1; i >= 0 && figures.Length < 3; i--)
                if (plate[i] >= '0' && plate[i] <= '9') figures = plate[i] + figures;
            return figures;
        }

        /// <summary>All that is written of a vehicle's own number, on its plates and on its sides: one mesh for each part that carries some of it, by the name of the part.</summary>
        public static Dictionary<string, CarMesh> Numbers(CarFigures figures, string number)
        {
            var on = new Dictionary<string, CarMesh>();
            void Give(string part, CarMesh mesh)
            {
                if (on.TryGetValue(part, out CarMesh all)) all.Add(mesh);
                else on[part] = mesh;
            }
            foreach (CarPlate plate in figures.Plates) Give(plate.On, Number(plate, number));
            foreach (CarBadge badge in figures.Badges)
            {
                var mesh = new CarMesh();
                mesh.Add(Letters(FleetNumber(number), badge.Height, badge.Width).Moved(badge.Pose).Dress(badge.Pale ? White : new Coat(CarStuff.Enamel, 0.015f, 0.015f, 0.015f, 0.35f)));
                Give(badge.On, mesh);
            }
            return on;
        }

        /// <summary>Turns the triangles of a flat sheet so that they show towards a side.</summary>
        private static CarSheet Facing(CarSheet s, Vector3 way)
        {
            for (int t = 0; t < s.Triangles.Count; t += 3)
            {
                Vector3 a = s.Vertices[s.Triangles[t]].P, b = s.Vertices[s.Triangles[t + 1]].P, c = s.Vertices[s.Triangles[t + 2]].P;
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), way) < 0f) (s.Triangles[t + 1], s.Triangles[t + 2]) = (s.Triangles[t + 2], s.Triangles[t + 1]);
            }
            return s;
        }

        private void Equipment()
        {
            if (_wreck) return;
            CarPlan p = _plan;
            CarPart body = _model.Body;
            void Put(CarSheet s, Coat coat) => body.Mesh.Add(s.Dress(coat));
            if (p.Rails && _level < 2)
                foreach (float side in new[] { -1f, 1f })
                {
                    float x0 = p.Upper.Top.Front - 0.35f, x1 = p.Upper.Top.Back + 0.3f, x = p.Upper.Top.HalfMiddle - 0.05f;
                    var path = new List<Vector3>();
                    for (int i = 0; i <= 8; i++)
                    {
                        float z = x0 + (x1 - x0) * i / 8f, up = i == 0 || i == 8 ? 0f : 0.045f;
                        path.Add(V(side * x, p.RoofAt(x, z) + up, z));
                    }
                    Put(Tube(path, 0.011f, Near ? 6 : 4), CarPlans.Black);
                    if (Near)
                        for (int i = 2; i < 8; i += 2) Put(Rod(path[i] - V(0f, 0.05f, 0f), path[i], 0.013f, 6, false), CarPlans.Black);
                }
            if (p.Steps)
                Twice(body, Box(V(-p.SideAt(0.6f, 0f) + 0.02f, p.SillLine.At(0f) - 0.035f, (p.FrontAxle + p.RearAxle) * 0.5f), V(0.13f, 0.035f, p.FrontAxle - p.RearAxle - p.Arch * 2f - 0.1f), 0.012f).Dress(CarPlans.Black));
            if (p.Spare)
            {
                // The spare hangs on the tailgate, under a cover.
                float r = p.Radius * 0.92f, z = p.Tail + 0.01f;
                Vector2[] cover = { V(0f, 0.2f), V(r * 0.7f, 0.2f), V(r * 0.9f, 0.185f), V(r, 0.14f), V(r, 0.02f), V(r * 0.8f, 0f) };
                (_model.Lids.Count > 0 ? _model.Lids[0] : body).Mesh.Add(Lathe(cover, Near ? 24 : _level == 1 ? 16 : 10, 40f).Moved(Set(V(0.22f, 0.98f, z), 0f, 90f)).Dress(CarPlans.Black));
            }
            switch (p.Visual)
            {
                case "taxi":
                    Taxi();
                    break;
                case "police":
                    Police();
                    break;
                case "ambulance":
                    Ambulance();
                    break;
            }
        }

        private void Taxi()
        {
            CarPlan p = _plan;
            CarPart body = _model.Body;
            float z = p.Seat.Z - 0.12f, y = p.RoofAt(0f, z);
            body.Mesh.Add(Taper(V(0f, y - 0.012f, z), V(0.52f, 0.17f), V(0.5f, 0.15f), 0.03f, 0.008f).Dress(CarPlans.Black));
            body.Mesh.Add(Taper(V(0f, y + 0.014f, z), V(0.48f, 0.14f), V(0.42f, 0.09f), 0.125f, 0.022f).Dress(new Coat(CarStuff.Lens, 0.62f, 0.55f, 0.3f, 0f, CarLight.Sign)));
            var ink = new Coat(CarStuff.Enamel, 0.015f, 0.015f, 0.015f);
            if (_level == 2) return;
            foreach (float s in new[] { 0f, 180f }) body.Mesh.Add(Letters("TAXI", 0.075f).Moved(Set(V(0f, y + 0.076f, z + (s > 0f ? 0.0595f : -0.0595f)), 13f, s)).Dress(ink));
            // On the doors the paint ages like all of it.
            Write(_model.Doors[0], _model.Doors[1], "BASIN CAB", 0.3f, 0.47f, 0.085f, 0.72f, new Coat(CarStuff.Enamel, 0.015f, 0.015f, 0.015f, 0.35f));
            Badge(_model.Doors[2], _model.Doors[3], -0.52f, 0.47f, 0.11f, 0.4f, false);
            if (!Near) return;
            // The meter on the dashboard.
            float top = p.SteeringWheel.Y;
            body.Mesh.Add(Box(V(0.03f, top + 0.045f, p.DashZ + 0.09f), V(0.16f, 0.06f, 0.1f), 0.008f).Dress(CarPlans.Black));
            body.Mesh.Add(Letters("4.60", 0.026f).Moved(Set(V(0.03f, top + 0.046f, p.DashZ + 0.0385f))).Dress(new Coat(CarStuff.Dial, 0.7f, 0.06f, 0.02f)));
        }

        /// <summary>A light bar across a roof: two coloured halves on a tray, a white middle.</summary>
        private void LightBar(Vector3 at, float width, float deep, float high, Coat left, Coat right)
        {
            var body = new CarPart { Name = "Light bar" };
            _model.Bar = body;
            body.Mesh.Add(Box(at + V(0f, 0.018f, 0f), V(width, 0.03f, deep), 0.01f).Dress(CarPlans.Black));
            float half = width * 0.5f - 0.14f;
            body.Mesh.Add(Taper(at + V(-0.12f - half * 0.5f, 0.03f, 0f), V(half, deep * 0.94f), V(half - 0.03f, deep * 0.6f), high, 0.025f).Dress(left.With(CarLight.BarLeft)));
            body.Mesh.Add(Taper(at + V(0.12f + half * 0.5f, 0.03f, 0f), V(half, deep * 0.94f), V(half - 0.03f, deep * 0.6f), high, 0.025f).Dress(right.With(CarLight.BarRight)));
            body.Mesh.Add(Taper(at + V(0f, 0.03f, 0f), V(0.22f, deep * 0.9f), V(0.2f, deep * 0.62f), high * 0.8f, 0.02f).Dress(CarPlans.Grey));
            foreach (float s in new[] { -1f, 1f }) body.Mesh.Add(Box(at + V(s * width * 0.42f, 0f, 0f), V(0.05f, 0.05f, deep * 0.5f), 0.008f).Dress(CarPlans.Black));
        }

        private static readonly Coat Blue = new Coat(CarStuff.Lens, 0.012f, 0.05f, 0.5f);

        private void Police()
        {
            CarPlan p = _plan;
            CarPart body = _model.Body;
            float z = p.Seat.Z - 0.15f;
            LightBar(V(0f, p.RoofAt(0.45f, z) - 0.004f, z), 1.12f, 0.27f, 0.085f, CarPlans.Red, Blue);
            // The push bar before the grille.
            float nose = p.Lower.Foot.Front + 0.075f;
            foreach (float s in new[] { -1f, 1f })
            {
                List<Vector3> post = Bent(0.05f, 3, V(s * 0.27f, 0.36f, nose - 0.14f), V(s * 0.27f, 0.38f, nose + 0.01f), V(s * 0.27f, 0.75f, nose + 0.01f), V(s * 0.27f, 0.79f, nose - 0.07f));
                body.Mesh.Add(Tube(post, 0.02f, Near ? 8 : 5).Dress(CarPlans.Black));
                body.Mesh.Add(Box(V(s * 0.27f, 0.56f, nose + 0.034f), V(0.05f, 0.3f, 0.018f), 0.007f).Dress(CarPlans.Rubber));
            }
            foreach (float y in new[] { 0.46f, 0.7f }) body.Mesh.Add(Rod(V(-0.42f, y, nose + 0.01f), V(0.42f, y, nose + 0.01f), 0.017f, Near ? 8 : 5).Dress(CarPlans.Black));
            var ink = new Coat(CarStuff.Enamel, 0.012f, 0.025f, 0.06f, 0.2f);
            Write(_level == 2 ? body : _model.Doors[0], _level == 2 ? body : _model.Doors[1], "POLICE", 0.33f, 0.71f, 0.13f, 0.78f, ink);
            if (_level == 2) return;
            Write(_model.Doors[2], _model.Doors[3], "KESSEL BASIN", -0.5f, 0.71f, 0.07f, 0.56f, ink);
            Badge(body, body, -1.4f, 0.846f, 0.08f, 0.3f, true);
            // The spotlight by the driver's post.
            var lamp = V(-p.SideAt(1.03f, 0.86f) - 0.035f, 1.06f, 0.86f);
            body.Mesh.Add(Lathe(new[] { V(0f, 0.05f), V(0.05f, 0.05f), V(0.062f, 0.042f), V(0.058f, 0f), V(0.03f, -0.05f), V(0f, -0.06f) }, Near ? 16 : 8, 35f).Moved(Set(lamp, 0f, -90f)).Dress(CarPlans.Black));
            body.Mesh.Add(Lathe(new[] { V(0f, 0.053f), V(0.05f, 0.051f) }, Near ? 16 : 8).Moved(Set(lamp, 0f, -90f)).Dress(CarPlans.Bowl));
            body.Mesh.Add(Rod(lamp, V(lamp.X + 0.08f, 1.0f, 0.82f), 0.01f, 6).Dress(CarPlans.Black));
            if (!Near) return;
            // Behind the front seats a grid, as much narrower at its top as the cabin is there; between them the radio.
            float at = p.Seat.Z - 0.5f, low = p.FloorY + 0.35f, high = p.RoofAt(0.5f, at) - 0.07f, foot = p.SideAt(1.1f, at) - 0.1f, head = p.SideAt(high, at) - 0.1f;
            float Half(float share) => foot + (head - foot) * share;
            foreach (float up in new[] { 0f, 1f }) body.Mesh.Add(Rod(V(-Half(up), low + (high - low) * up, at), V(Half(up), low + (high - low) * up, at), 0.014f, 6).Dress(CarPlans.Black));
            for (int i = -7; i <= 7; i++) body.Mesh.Add(Rod(V(foot * i / 7f, low, at), V(head * i / 7f, high, at), i % 7 == 0 ? 0.013f : 0.0035f, 5, false).Dress(CarPlans.Black));
            for (int i = 1; i < 8; i++) body.Mesh.Add(Rod(V(-Half(i / 8f), low + (high - low) * i / 8f, at), V(Half(i / 8f), low + (high - low) * i / 8f, at), 0.0035f, 5, false).Dress(CarPlans.Black));
            body.Mesh.Add(Box(V(0f, p.FloorY + 0.36f, p.DashZ - 0.02f), V(0.19f, 0.07f, 0.16f), 0.008f).Dress(CarPlans.Black));
            body.Mesh.Add(Box(V(0f, p.FloorY + 0.365f, p.DashZ - 0.1015f), V(0.12f, 0.03f, 0.003f), 0f).Dress(new Coat(CarStuff.Dial, 0.35f, 0.12f, 0.02f)));
        }

        private void Ambulance()
        {
            CarPlan p = _plan;
            CarPart body = _model.Body;
            float top = p.Box.LidAt(0f, 0f), front = p.Box.Foot.Front, back = p.Box.Foot.Back;
            LightBar(V(0f, p.RoofAt(0.5f, 1.3f) - 0.006f, 1.28f), 1.4f, 0.27f, 0.09f, CarPlans.Red, CarPlans.Red);
            // Lamps round the head of the box; far off with sharp edges, which few faces can keep.
            float round = _level == 2 ? 0f : 0.01f;
            foreach (float x in new[] { -0.82f, 0.82f })
                body.Mesh.Add(Box(V(x, top - 0.12f, front + 0.012f), V(0.22f, 0.1f, 0.035f), round * 1.2f).Dress(CarPlans.Red.With(x < 0f ? CarLight.BarLeft : CarLight.BarRight)));
            foreach (float z in new[] { front - 0.25f, back + 0.25f }) Twice(body, Box(V(-1.05f, top - 0.12f, z), V(0.03f, 0.09f, 0.2f), round).Dress(CarPlans.Red.With(CarLight.BarLeft)));
            // Rubbing rails and the step.
            Twice(body, Box(V(-1.05f, 0.5f, (p.RearAxle + p.Arch + front) * 0.5f), V(0.035f, 0.06f, front - p.RearAxle - p.Arch - 0.06f), 0.01f).Dress(CarPlans.Black));
            Twice(body, Box(V(-1.05f, 0.5f, (p.RearAxle - p.Arch + back) * 0.5f), V(0.035f, 0.06f, p.RearAxle - p.Arch - back - 0.04f), 0.01f).Dress(CarPlans.Black));
            body.Mesh.Add(Box(V(0f, 0.42f, back - 0.02f), V(1.9f, 0.05f, 0.2f), 0.012f).Dress(CarPlans.Black));
            var ink = new Coat(CarStuff.Enamel, 0.55f, 0.05f, 0.012f, 0.2f);
            Write(body, body, "AMBULANCE", -1.6f, 2.18f, 0.2f, 1.9f, ink);
            Write(body, body, "GREATER MILLBROOK HOSPITAL", -1.6f, 1.42f, 0.12f, 2.1f, ink);
            if (_level == 2) return;
            // Drivers ahead read it in their mirrors: from the front the word stands upright and runs from right to left.
            CarSheet mirrored = Letters("AMBULANCE", 0.13f, 1.0f).Each(v =>
            {
                float z = 2.585f - v.P.Y;
                v.P = V(v.P.X, p.Deck(v.P.X, z) + 0.005f, z);
                v.N = Vector3.UnitY;
                return v;
            });
            _model.Bonnet.Mesh.Add(Facing(mirrored, Vector3.UnitY).Dress(ink));
            if (!Near) return;
            // Inside: a stretcher, a bench, cupboards.
            var steel = new Coat(CarStuff.Steel, 0.42f, 0.43f, 0.44f, 0.1f);
            var white = new Coat(CarStuff.Trim, 0.55f, 0.56f, 0.55f);
            body.Mesh.Add(Box(V(0.12f, 0.98f, -1.65f), V(0.56f, 0.1f, 1.9f), 0.03f).Dress(new Coat(CarStuff.Trim, 0.03f, 0.05f, 0.1f)));
            body.Mesh.Add(Cushion(V(0.42f, 0.3f), V(0.38f, 0.26f), 0.09f, 0.035f, 0.01f).Moved(Matrix4x4.CreateTranslation(0.12f, 1.02f, -0.9f)).Dress(white));
            foreach (float x in new[] { -0.14f, 0.38f })
            {
                body.Mesh.Add(Rod(V(x, 0.9f, -2.62f), V(x, 0.9f, -0.72f), 0.014f, 6).Dress(steel));
                foreach (float z in new[] { -2.4f, -0.95f }) body.Mesh.Add(Rod(V(x, 0.9f, z), V(x, 0.58f, z), 0.013f, 6).Dress(steel));
            }
            body.Mesh.Add(Box(V(0.72f, 0.95f, -1.2f), V(0.42f, 0.17f, 2.4f), 0.02f).Dress(white));
            body.Mesh.Add(Box(V(0.72f, 0.71f, -0.6f), V(0.42f, 0.36f, 1.2f), 0.02f).Dress(white));
            body.Mesh.Add(Box(V(0.7f, 1.06f, -1.2f), V(0.42f, 0.07f, 2.36f), 0.025f).Dress(new Coat(CarStuff.Trim, 0.03f, 0.05f, 0.1f)));
            body.Mesh.Add(Box(V(-0.78f, 1.65f, -1.05f), V(0.36f, 1.56f, 1.6f), 0.015f).Dress(white));
            body.Mesh.Add(Box(V(-0.78f, 0.71f, -0.72f), V(0.36f, 0.36f, 0.94f), 0.015f).Dress(white));
            for (int i = 0; i < 4; i++)
                for (int k = 0; k < 3; k++) body.Mesh.Add(Box(V(-0.597f, 1.13f + k * 0.51f, -0.45f - i * 0.4f), V(0.006f, 0.48f, 0.37f), 0.002f).Dress(white.Tinted(0.8f)));
        }

        private void BackDoorHandles(CarPart left)
        {
            if (_level == 2 || _wreck) return;
            CarPlan p = _plan;
            float z = p.Tail - 0.012f, y = p.Box != null ? 1.12f : 1.02f;
            left.Mesh.Add(Box(V(-0.09f, y, z), V(0.05f, 0.16f, 0.02f), 0.006f).Dress(CarPlans.Black));
            left.Mesh.Add(Box(V(-0.09f, y, z - 0.022f), V(0.022f, 0.12f, 0.016f), 0.005f).Dress(p.Box != null ? CarPlans.Chrome : CarPlans.Black));
            foreach (float at in new[] { 0.72f, 1.5f }) left.Mesh.Add(Box(V(p.Box != null ? -0.81f : -0.79f, at, z + 0.004f), V(0.05f, 0.06f, 0.022f), 0.006f).Dress(CarPlans.Black));
        }
    }
}
