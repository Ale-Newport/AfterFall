using System;
using System.Collections.Generic;
using System.Numerics;
using static Afterfall.Presentation.Art.CarWork;

namespace Afterfall.Presentation.Art
{
    /// <summary>
    /// What the fall left of the same bodies: burnt out, standing on bare rims, buckled by the heat and by what they ran into, doors
    /// and lids hanging open or gone. Nobody takes one of these for a car that still drives.
    /// </summary>
    public sealed partial class CarForge
    {
        private static readonly string[] Burnt = { "sedan", "hatchback", "wagon", "pickup", "suv", "van", "sedan", "taxi" };

        /// <summary>How many different wrecks there are.</summary>
        public static int Wrecks => Burnt.Length;

        /// <summary>The paint each of them had, as cars are painted: grey blue, red, sand, green, brown, white, olive and the yellow of the cabs.</summary>
        private static readonly int[] Coats = { 0x4C6B82, 0x8C2A22, 0xB9B2A0, 0x3F5A48, 0x5B4A36, 0xDAD9D2, 0x7D8478, 0xC79A35 };

        /// <summary>What is left of a wreck's paint under the soot, as sRGB between 0 and 1.</summary>
        public static Vector3 WreckPaint(int number)
        {
            int coat = Coats[number % Coats.Length];
            return new Vector3(coat >> 16, coat >> 8 & 255, coat & 255) / 255f;
        }

        /// <summary>One of the wrecks, all of it in the mesh of its body; once it has been picked clean its doors and lids are gone.</summary>
        public static CarModel Wreck(int number, int level, bool picked = false)
        {
            CarPlan plan = CarPlans.Of(Burnt[number]);
            plan.Rim = plan.Rim == RimStyle.Alloy ? RimStyle.Alloy : plan.Rim == RimStyle.Heavy ? RimStyle.Heavy : RimStyle.Steel;
            var forge = new CarForge(plan, level) { _wreck = true };
            CarModel whole = forge.Forge(), wreck = new CarModel { Visual = whole.Visual, Level = level, Figures = whole.Figures };
            wreck.Body.Name = "Wreck " + number;
            float Chance(int k) => CarDents.Hash(number, k, 77);
            CarMesh all = wreck.Body.Mesh;
            all.Add(whole.Body.Mesh);
            if (!picked && whole.Glovebox != null && Chance(1) > 0.5f) all.Add(whole.Glovebox.Mesh);
            int key = 10;
            if (picked)
            {
                whole.Doors.Clear();
                whole.Lids.Clear();
                whole.Bonnet = null;
            }
            foreach (CarPart door in whole.Doors)
            {
                float c = Chance(key++);
                if (c > 0.34f) all.Add(door.Mesh.Moved(door.Pose(c > 0.68f ? 0f : 0.15f + Chance(key + 20) * 0.95f)));
            }
            if (whole.Bonnet != null)
            {
                // It sprang open in the crash, bent in the middle.
                float c = Chance(5);
                if (c > 0.18f) all.Add(whole.Bonnet.Mesh.Moved(whole.Bonnet.Pose(c > 0.7f ? 0.03f : 0.12f + c * 0.7f)));
            }
            foreach (CarPart lid in whole.Lids)
            {
                float c = Chance(key++);
                if (c > 0.25f) all.Add(lid.Mesh.Moved(lid.Pose(c > 0.6f ? 0f : c)));
            }
            // It stands on its rims, or on three of them and the hub of the fourth; its springs went soft in the fire.
            int gone = (int)(Chance(3) * 6f);
            float bare = plan.Radius * (plan.Rim == RimStyle.Heavy ? 0.63f : 0.66f) + 0.004f, lowest = 1f;
            foreach (CarVertex v in all.Vertices) lowest = MathF.Min(lowest, v.P.Y);
            float sunk = Math.Clamp(lowest - (plan.Radius - bare), 0f, 0.07f), drop = plan.Radius - bare + sunk;
            for (int i = 0; i < 4; i++)
                if (i != gone) all.Add((whole.Figures.Wheels[i].X < 0f ? whole.WheelLeft : whole.WheelRight).Mesh.Moved(Matrix4x4.CreateRotationY(i < 2 ? (Chance(4) - 0.5f) * 0.7f : 0f) * Matrix4x4.CreateTranslation(whole.Figures.Wheels[i] + V(0f, sunk, 0f))));
            Matrix4x4 pose = Matrix4x4.CreateTranslation(0f, -drop, 0f);
            if (gone < 4)
            {
                Vector3 at = whole.Figures.Wheels[gone], one = whole.Figures.Wheels[gone ^ 1], other = whole.Figures.Wheels[gone ^ 2];
                one.Y = other.Y = drop;
                // It tips over the two wheels beside the missing one until the bare hub, or the sill there, touches the ground.
                Vector3 axis = Vector3.Normalize(other - one);
                float free = 0.14f, away = Vector3.Cross(new Vector3(at.X, drop, at.Z) - one, axis).Length();
                foreach (CarVertex v in all.Vertices)
                    if (MathF.Abs(v.P.X - at.X) < 0.35f && MathF.Abs(v.P.Z - at.Z) < 0.5f) free = MathF.Min(free, v.P.Y - drop);
                Matrix4x4 Tipped(float angle) => Matrix4x4.CreateTranslation(-one) * Matrix4x4.CreateFromAxisAngle(axis, angle) * Matrix4x4.CreateTranslation(one);
                float tip = MathF.Max(0f, free + 0.01f) / away;
                Matrix4x4 lean = Tipped(Vector3.Transform(at, Tipped(tip)).Y < at.Y ? tip : -tip);
                pose = lean * pose;
            }
            CarMark[] marks = forge.Blows(number);
            for (int i = 0; i < all.Vertices.Count; i++)
            {
                CarVertex v = all.Vertices[i];
                Vector3 p = v.P;
                // Sheet metal warps in the heat; the frame below stays straight.
                float loose = Math.Clamp((p.Y - 0.35f) / 0.4f, 0f, 1f);
                Vector3 warp = new Vector3(CarDents.Noise(p.Y * 5f, p.Z * 3.6f, p.X + 9f) - 0.5f, CarDents.Noise(p.X * 4f, p.Z * 3.6f, 31f) - 0.5f, CarDents.Noise(p.X * 4f, p.Y * 5f, p.Z + 57f) - 0.5f) * (0.034f * loose);
                float sag = p.Y > plan.TopLine.At(p.Z) + 0.12f ? 0.085f * (p.Y - plan.TopLine.At(p.Z)) / 0.4f * MathF.Max(0f, 1f - p.X * p.X / 0.45f) : 0f;
                v.P = p + CarDents.Push(marks, p, out _) + warp - V(0f, sag, 0f);
                // Of hoses and mats there is char.
                if (v.K.X == (float)CarStuff.Rubber || v.K.X == (float)CarStuff.Cloth || v.K.X == (float)CarStuff.Lens) v.K = new Vector4((float)CarStuff.Under, 0f, 0.4f, 0f);
                all.Vertices[i] = v;
            }
            CarMesh moved = all.Moved(pose);
            Relit(moved);
            wreck.Body.Mesh = moved;
            CarShade.Bake(new[] { moved }, level == 0 ? 0.045f : 0.07f, true);
            return wreck;
        }

        /// <summary>Where it ran into something, and what ran into it.</summary>
        private CarMark[] Blows(int number)
        {
            float Chance(int k) => CarDents.Hash(number, k, 131);
            CarPlan p = _plan;
            var marks = new List<CarMark>();
            float x = (Chance(1) - 0.5f) * 1.2f;
            Vector3 front = Vector3.Normalize(V(-x * 0.35f, -0.08f, -1f));
            marks.Add(new CarMark { At = V(x, 0.62f, p.Lower.Foot.Front - 0.04f), Way = front, Depth = 0.16f + 0.16f * Chance(2), Radius = 0.75f });
            float side = Chance(3) < 0.5f ? -1f : 1f, z = (Chance(4) - 0.5f) * 1.6f;
            marks.Add(new CarMark { At = V(side * p.SideAt(0.7f, z), 0.72f, z), Way = V(-side, 0f, 0f), Depth = 0.08f + 0.12f * Chance(5), Radius = 0.62f });
            if (Chance(6) > 0.45f) marks.Add(new CarMark { At = V((Chance(7) - 0.5f) * 1.1f, 0.7f, p.Tail + 0.03f), Way = V(0f, 0f, 1f), Depth = 0.1f + 0.12f * Chance(8), Radius = 0.65f });
            return marks.ToArray();
        }

        /// <summary>The light on it after it was bent: by its faces, as smooth as the sheet was before.</summary>
        private static void Relit(CarMesh mesh)
        {
            var sums = new Dictionary<((int, int, int), (int, int, int)), Vector3>();
            ((int, int, int), (int, int, int)) Key(CarVertex v) => (((int)MathF.Round(v.P.X * 4000f), (int)MathF.Round(v.P.Y * 4000f), (int)MathF.Round(v.P.Z * 4000f)), ((int)MathF.Round(v.N.X * 3f), (int)MathF.Round(v.N.Y * 3f), (int)MathF.Round(v.N.Z * 3f)));
            for (int t = 0; t < mesh.Solid.Count; t += 3)
            {
                CarVertex a = mesh.Vertices[mesh.Solid[t]], b = mesh.Vertices[mesh.Solid[t + 1]], c = mesh.Vertices[mesh.Solid[t + 2]];
                Vector3 n = Vector3.Cross(b.P - a.P, c.P - a.P);
                foreach (CarVertex v in new[] { a, b, c }) sums[Key(v)] = sums.TryGetValue(Key(v), out Vector3 s) ? s + n : n;
            }
            for (int i = 0; i < mesh.Vertices.Count; i++)
            {
                CarVertex v = mesh.Vertices[i];
                if (!sums.TryGetValue(Key(v), out Vector3 n) || n.LengthSquared() < 1e-14f) continue;
                n = Vector3.Normalize(n);
                if (Vector3.Dot(n, v.N) < 0.2f) continue;
                v.N = n;
                mesh.Vertices[i] = v;
            }
        }

        /// <summary>What a fire leaves of the fittings: the pan, the pipe, the engine.</summary>
        private void Ashes()
        {
            Underside();
            if (_level == 2) return;
            Exhaust();
            if (!Near) return;
            Engine();
            Boot();
        }

        /// <summary>The cabin after the fire: the floor, a bare beam where the dashboard was, the springs and tubes of the seats.</summary>
        private void Frames()
        {
            CarPlan p = _plan;
            CarPart body = _model.Body;
            float w = p.SideAt(0.6f, p.Seat.Z) - 0.05f, front = p.ScreenAt(0f) - 0.05f, back = p.CabinBack;
            void Put(CarSheet s, Coat coat) => body.Mesh.Add(s.Dress(coat));
            var tub = new CarSheet();
            Quad(tub, V(-w, p.FloorY, front), V(w, p.FloorY, front), V(w, p.FloorY, back), V(-w, p.FloorY, back), Vector3.UnitY);
            Quad(tub, V(-w, p.FloorY, front), V(w, p.FloorY, front), V(w, p.TopLine.At(front) - 0.03f, front), V(-w, p.TopLine.At(front) - 0.03f, front), -Vector3.UnitZ);
            if (!p.Open)
            {
                float high = p.TopLine.At(back) - 0.05f, narrow = MathF.Min(w, p.Upper.Foot.HalfAt(back) - 0.07f);
                Quad(tub, V(-narrow, p.FloorY, back), V(narrow, p.FloorY, back), V(narrow, high, back), V(-narrow, high, back), Vector3.UnitZ);
            }
            Put(tub, CarPlans.Under);
            var pipe = new Coat(CarStuff.Steel, 0.12f, 0.1f, 0.09f, 1f);
            // Far off as well: through the empty doors they stand before the sky.
            int fine = Near ? 6 : _level == 1 ? 4 : 3;
            bool caps = _level < 2;
            Put(Rod(V(-w, p.SteeringWheel.Y - 0.06f, p.DashZ + 0.12f), V(w, p.SteeringWheel.Y - 0.06f, p.DashZ + 0.12f), 0.028f, fine, caps), pipe);
            Put(Ring(p.SteeringWheel, p.SteeringRadius - 0.01f, 0.006f, Near ? 24 : 12, Near ? 4 : fine), pipe);
            Vector3 way = Vector3.TransformNormal(Vector3.UnitZ, Set(default, p.SteeringLean));
            Put(Rod(p.SteeringWheel, p.SteeringWheel + way * 0.45f, 0.02f, fine, caps), pipe);
            foreach (float a in new[] { 0f, 120f, 240f })
                Put(Rod(p.SteeringWheel, Vector3.Transform(V(MathF.Cos(a * MathF.PI / 180f), MathF.Sin(a * MathF.PI / 180f), 0f) * (p.SteeringRadius - 0.01f), Set(p.SteeringWheel, p.SteeringLean)), 0.006f, Near ? 4 : fine, caps), pipe);
            foreach (float x in new[] { p.Seat.X, -p.Seat.X }) Springs(V(x, p.Seat.Y, p.Seat.Z), 0.46f, fine, pipe);
            if (p.RearSeats) Springs(V(0f, p.Seat.Y, p.RearSeatZ), w * 1.75f, fine, pipe);
        }

        private void Springs(Vector3 at, float width, int fine, Coat pipe)
        {
            CarPart body = _model.Body;
            void Put(CarSheet s) => body.Mesh.Add(s.Dress(pipe));
            float h = width * 0.5f;
            Matrix4x4 back = Matrix4x4.CreateRotationX(-17f * MathF.PI / 180f) * Matrix4x4.CreateTranslation(at + V(0f, 0.2f, -0.2f));
            Put(Tube(new[] { V(-h, 0.17f, 0.24f) + at, V(-h, 0.17f, -0.22f) + at, V(h, 0.17f, -0.22f) + at, V(h, 0.17f, 0.24f) + at, V(-h, 0.17f, 0.24f) + at }, 0.012f, fine, false));
            Put(Tube(new[] { V(-h, 0f, 0f), V(-h * 0.92f, 0.6f, 0f), V(h * 0.92f, 0.6f, 0f), V(h, 0f, 0f) }, 0.012f, fine, false).Moved(back));
            foreach (float s in new[] { -1f, 1f }) Put(Rod(at + V(s * h, 0f, 0.1f), at + V(s * h, 0.17f, 0.1f), 0.012f, fine, _level < 2));
            if (!Near) return;
            int n = (int)(width / 0.09f);
            for (int i = 1; i < n; i++)
            {
                float x = -h + width * i / n;
                Put(Rod(at + V(x, 0.165f, 0.24f), at + V(x, 0.165f, -0.22f), 0.004f, 4, false));
                Put(Rod(V(x, 0.02f, 0f), V(x * 0.92f, 0.6f, 0f), 0.004f, 4, false).Moved(back));
            }
            for (int i = 1; i < 5; i++) Put(Rod(V(-h, 0.12f * i, 0.004f), V(h, 0.12f * i, 0.004f), 0.004f, 4, false).Moved(back));
        }
    }
}
