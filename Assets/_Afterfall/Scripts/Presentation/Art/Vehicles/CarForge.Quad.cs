using System;
using System.Collections.Generic;
using System.Numerics;
using static Afterfall.Presentation.Art.CarWork;

namespace Afterfall.Presentation.Art
{
    /// <summary>The quad bike: a frame of tubes with an engine in it, moulded guards, a long seat, racks and handlebars.</summary>
    public sealed partial class CarForge
    {
        private void Quad()
        {
            CarPart body = _model.Body;
            CarPlan p = _plan;
            int fine = Near ? 8 : _level == 1 ? 6 : 4;
            void Put(CarSheet s, Coat coat) => body.Mesh.Add(s.Dress(coat));
            void Both(CarSheet s, Coat coat) => Twice(body, s.Dress(coat));
            Coat black = CarPlans.Black, frame = new Coat(CarStuff.Steel, 0.05f, 0.05f, 0.052f, 0.7f);

            // Guards over the wheels: one curved sheet each, thick at its edge.
            foreach (float axle in new[] { p.FrontAxle, p.RearAxle })
            {
                bool front = axle > 0f;
                CarSheet guard = Facing(Guard(axle, front));
                CarRim rim = guard.Rim();
                CarSheet edge = CarSheet.Band(rim, new[] { V(-0.012f, 0.0006f), V(0f, 0.005f), V(0.008f, -0.002f), V(0.004f, -0.016f) });
                Both(guard.Copy(), CarPlans.Paint);
                Both(guard.Raised(-0.008f).Turned(), black);
                Both(edge, _level == 2 ? CarPlans.Paint : black);
            }
            // The cowl between the front guards, the tank behind it, the seat.
            CarSheet cowl = Shell(new[] { (0.99f, 0.215f, 0.6f, 0.775f), (0.93f, 0.25f, 0.6f, 0.82f), (0.66f, 0.265f, 0.6f, 0.915f), (0.42f, 0.23f, 0.62f, 0.955f), (0.24f, 0.18f, 0.62f, 0.925f) }, fine);
            // The lamps sit in holes of its nose; a black panel closes the open mouth behind them.
            foreach (int s in new[] { -1, 1 }) cowl.Cut(Behind, Disc(V(s * 0.125f, 0.705f), 0.058f, 0.058f, _level == 2 ? 8 : 16), v => v.P.Z > 0.9f);
            Put(cowl, CarPlans.Paint);
            Put(Box(V(0f, 0.6735f, 0.968f), V(0.34f, 0.157f, 0.02f), 0.004f), black);
            Put(Shell(new[] { (0.36f, 0.15f, 0.62f, 0.9f), (0.24f, 0.175f, 0.62f, 0.88f), (0.06f, 0.17f, 0.62f, 0.83f), (-0.04f, 0.15f, 0.62f, 0.79f) }, fine), CarPlans.Paint.Tinted(0.9f));
            Put(Shell(new[] { (0.08f, 0.11f, 0.68f, 0.845f), (-0.04f, 0.14f, 0.66f, 0.85f), (-0.3f, 0.17f, 0.66f, 0.84f), (-0.58f, 0.185f, 0.67f, 0.86f), (-0.68f, 0.16f, 0.69f, 0.85f) }, fine), new Coat(CarStuff.Trim, 0.022f, 0.022f, 0.024f));
            Put(Lathe(new[] { V(0f, 0.03f), V(0.03f, 0.03f), V(0.036f, 0.022f), V(0.034f, 0f) }, _level == 2 ? 8 : 14).Moved(Matrix4x4.CreateRotationZ(MathF.PI * 0.5f) * Matrix4x4.CreateTranslation(p.Filler.X, p.Filler.Y + 0.005f, p.Filler.Z)), black);
            // Lamps in the cowl and behind the seat.
            foreach (int s in new[] { -1, 1 })
            {
                CarLight light = s < 0 ? CarLight.HeadLeft : CarLight.HeadRight, tail = s < 0 ? CarLight.TailLeft : CarLight.TailRight, brake = s < 0 ? CarLight.BrakeLeft : CarLight.BrakeRight;
                Matrix4x4 pose = Set(V(s * 0.125f, 0.705f, 1.018f), 0f, -90f + s * 6f);
                Put(Lathe(new[] { V(0f, -0.03f), V(0.03f, -0.022f), V(0.05f, 0f), V(0.056f, 0.004f), V(0.058f, -0.03f) }, _level == 2 ? 8 : 16, 50f).Moved(pose), CarPlans.Bowl.With(light));
                if (_level < 2) body.Mesh.Add(Lathe(new[] { V(0f, 0.012f), V(0.03f, 0.009f), V(0.052f, 0f) }, 14).Moved(pose).Dress(CarPlans.Clear.With(light)), true);
                Put(Lathe(new[] { V(0.056f, 0.005f), V(0.066f, 0.008f), V(0.069f, -0.002f), V(0.064f, -0.06f) }, _level == 2 ? 8 : 16, 40f).Moved(pose), black);
                Put(Box(V(s * 0.33f, 0.79f, -0.965f), V(0.09f, 0.06f, 0.03f), 0.012f), CarPlans.Red.With(tail));
                Put(Box(V(s * 0.235f, 0.79f, -0.965f), V(0.08f, 0.05f, 0.03f), 0.012f), CarPlans.Red.With(brake));
            }
            Put(Box(V(0f, 0.79f, -0.95f), V(0.8f, 0.09f, 0.03f), 0.01f), black);
            // Foot wells, engine, chain case, exhaust.
            Both(Box(V(-0.33f, 0.345f, 0.02f), V(0.26f, 0.02f, 0.5f), 0.006f), black);
            Both(Box(V(-0.22f, 0.36f, 0.02f), V(0.05f, 0.05f, 0.5f), 0.01f), black);
            Put(Box(V(0f, 0.46f, 0.0f), V(0.3f, 0.3f, 0.36f), 0.05f), new Coat(CarStuff.Steel, 0.16f, 0.16f, 0.165f, 0.4f));
            if (_level < 2)
            {
                for (int i = 0; i < 6; i++) Put(Box(V(0f, 0.6f + i * 0.02f, 0.1f), V(0.24f, 0.007f, 0.2f), 0.002f), new Coat(CarStuff.Steel, 0.2f, 0.2f, 0.205f, 0.3f));
                Both(Lathe(new[] { V(0f, 0.045f), V(0.07f, 0.04f), V(0.095f, 0.02f), V(0.1f, 0f) }, 16).Moved(Set(V(-0.15f, 0.44f, -0.04f), 0f, 180f)), new Coat(CarStuff.Steel, 0.24f, 0.24f, 0.25f, 0.3f));
                Put(Tube(Bent(0.08f, 3, V(0.08f, 0.62f, 0.2f), V(0.16f, 0.6f, 0.26f), V(0.2f, 0.44f, 0.16f), V(0.2f, 0.46f, -0.3f), V(0.2f, 0.58f, -0.5f)), 0.02f, fine), new Coat(CarStuff.Steel, 0.16f, 0.12f, 0.1f, 1f));
            }
            Put(Tube(new[] { V(0.2f, 0.57f, -0.48f), V(0.2f, 0.6f, -0.92f) }, 0.055f, _level == 2 ? 6 : 12), new Coat(CarStuff.Steel, 0.13f, 0.12f, 0.115f, 0.8f));
            // Frame, axles, struts.
            foreach (float axle in new[] { p.FrontAxle, p.RearAxle }) Put(Rod(V(-p.HalfTrack + 0.06f, p.Radius, axle), V(p.HalfTrack - 0.06f, p.Radius, axle), 0.026f, fine), frame);
            if (_level < 2)
            {
                Both(Tube(Bent(0.1f, 3, V(-0.12f, 0.34f, 0.9f), V(-0.14f, 0.32f, 0.4f), V(-0.14f, 0.32f, -0.45f), V(-0.12f, 0.62f, -0.75f)), 0.018f, fine), frame);
                Both(Rod(V(-0.3f, 0.33f, p.FrontAxle), V(-0.15f, 0.7f, p.FrontAxle - 0.05f), 0.016f, fine), frame);
                Both(Rod(V(-0.3f, 0.36f, p.FrontAxle), V(-0.2f, 0.6f, p.FrontAxle - 0.035f), 0.032f, fine), new Coat(CarStuff.Steel, 0.3f, 0.06f, 0.02f, 0.3f));
                Both(Rod(V(-0.26f, 0.34f, p.RearAxle), V(-0.18f, 0.66f, p.RearAxle + 0.05f), 0.03f, fine), new Coat(CarStuff.Steel, 0.3f, 0.06f, 0.02f, 0.3f));
            }
            // Bumper and racks.
            Put(Tube(Bent(0.06f, 3, V(-0.12f, 0.4f, 0.92f), V(-0.22f, 0.44f, 1.02f), V(-0.22f, 0.61f, 1.035f), V(0.22f, 0.61f, 1.035f), V(0.22f, 0.44f, 1.02f), V(0.12f, 0.4f, 0.92f)), 0.015f, fine), black);
            Put(Rod(V(-0.22f, 0.52f, 1.027f), V(0.22f, 0.52f, 1.027f), 0.012f, fine), black);
            Rack(0.42f, 0.94f, 0.985f, 0.36f, fine, black);
            Rack(-0.52f, -1.0f, 0.935f, 0.38f, fine, black);
            // Handlebars, grips, levers, dial; the column goes down into the cowl.
            Vector3 middle = p.SteeringWheel;
            Put(Rod(V(0f, 0.8f, 0.42f), V(0f, middle.Y - 0.02f, middle.Z + 0.02f), 0.025f, fine), black);
            float g = p.SteeringRadius;
            // Near by the bar turns with the hands on it; the dial stays on the column.
            CarPart bar = Near ? Turning(CarModel.Steering, middle, Vector3.UnitY, CarGrips.BarTurn) : body;
            bar.Mesh.Add(Tube(Bent(0.05f, 3, V(-g - 0.06f, middle.Y, middle.Z - 0.03f), V(-0.17f, middle.Y + 0.01f, middle.Z), V(-0.08f, middle.Y - 0.03f, middle.Z + 0.02f), V(0.08f, middle.Y - 0.03f, middle.Z + 0.02f), V(0.17f, middle.Y + 0.01f, middle.Z), V(g + 0.06f, middle.Y, middle.Z - 0.03f)), 0.011f, fine).Dress(CarPlans.Steel));
            Twice(bar, Rod(V(-g + 0.06f, middle.Y + 0.004f, middle.Z - 0.016f), V(-g - 0.065f, middle.Y, middle.Z - 0.031f), 0.0175f, fine).Dress(CarPlans.Rubber));
            if (_level < 2)
            {
                Twice(bar, Tube(new[] { V(-0.2f, middle.Y - 0.004f, middle.Z + 0.03f), V(-g, middle.Y - 0.014f, middle.Z + 0.04f), V(-g - 0.06f, middle.Y - 0.014f, middle.Z + 0.02f) }, 0.006f, 5).Dress(CarPlans.Steel));
                Put(Cushion(V(0.15f, 0.1f), V(0.13f, 0.08f), 0.05f, 0.015f, 0.003f).Moved(Set(V(0f, middle.Y - 0.02f, middle.Z + 0.03f), -25f)), black);
                Matrix4x4 board = Matrix4x4.CreateRotationX(65f * MathF.PI / 180f) * Matrix4x4.CreateTranslation(0f, middle.Y + 0.027f, middle.Z + 0.009f);
                if (Near) Dial(board, V(0f, 0f), 0.032f, QuadStrokes, 0f, CarModel.Speed);
            }
            NumberPlate(body, V(0f, 0.66f, -0.985f), false);
            Put(Box(V(0f, 0.66f, -0.977f), V(0.3f, 0.145f, 0.006f), 0f), black);
        }

        /// <summary>A guard from its outer edge in: how far from the middle, and how high over its own line. The edge is turned down, the inner half pressed up a step.</summary>
        private static readonly Vector2[] GuardLine = { V(-0.6f, -0.062f), V(-0.594f, -0.012f), V(-0.572f, 0.004f), V(-0.475f, 0.012f), V(-0.452f, 0.03f), V(-0.32f, 0.034f), V(-0.18f, 0.028f) };

        /// <summary>The guard over a wheel of the left side.</summary>
        private CarSheet Guard(float axle, bool front)
        {
            CarPlan p = _plan;
            int[] line = Near ? new[] { 0, 1, 2, 3, 4, 5, 6 } : _level == 1 ? new[] { 0, 1, 4, 6 } : new[] { 0, 2, 6 };
            int n = Near ? 15 : _level == 1 ? 9 : 5;
            float r = p.Radius + 0.1f, from = front ? 24f : -26f, to = front ? 153f : 128f;
            return CarSheet.Grid(line.Length, n, (u, v) =>
            {
                float t = v / (float)(n - 1), a = (from + (to - from) * t) * MathF.PI / 180f, sin = MathF.Sin(a), cos = MathF.Cos(a);
                Vector2 at = GuardLine[line[u]];
                // Flatter over the wheel and steeper before and behind it than a circle.
                float square = MathF.Pow(MathF.Pow(MathF.Abs(sin), 2.7f) + MathF.Pow(MathF.Abs(cos), 2.7f), -1f / 2.7f), q = r * square + at.Y;
                return V(at.X, p.Radius + sin * q, axle + cos * q);
            }).Smooth(38f).Tidy();
        }

        /// <summary>A smooth body through cross-sections along z: place, half its width, its foot and its top.</summary>
        private static CarSheet Shell((float Z, float Half, float Low, float High)[] sections, int fine)
        {
            int around = fine >= 8 ? 14 : fine >= 6 ? 10 : 6, n = sections.Length;
            CarSheet s = CarSheet.Grid(around + 1, n + 2, (u, v) =>
            {
                (float z, float half, float low, float high) = sections[Math.Clamp(v - 1, 0, n - 1)];
                bool cap = v == 0 || v == n + 1;
                // From the left foot over the top to the right foot.
                float a = MathF.PI * u / around, c = -MathF.Cos(a), k = MathF.Max(0f, MathF.Sin(a));
                float x = MathF.Sign(c) * MathF.Pow(MathF.Abs(c), 0.5f) * half, y = low + (high - low) * MathF.Pow(k, 0.36f);
                return cap ? V(x * 0.55f, low + (y - low) * 0.8f, z + (v == 0 ? 0.03f : -0.03f)) : V(x, y, z);
            }).Smooth(70f);
            return Facing(s);
        }

        /// <summary>Turns a closed sheet the right way out, by its middle.</summary>
        private static CarSheet Facing(CarSheet s)
        {
            float sum = 0f;
            for (int t = 0; t < s.Triangles.Count; t += 3)
            {
                CarVertex a = s.Vertices[s.Triangles[t]], b = s.Vertices[s.Triangles[t + 1]], c = s.Vertices[s.Triangles[t + 2]];
                Vector3 n = Vector3.Cross(b.P - a.P, c.P - a.P);
                sum += n.Y;
            }
            return sum < 0f ? s.Turned() : s;
        }

        private void Rack(float z0, float z1, float y, float half, int fine, Coat coat)
        {
            CarPart body = _model.Body;
            float inset = 0.05f * MathF.Sign(z1 - z0);
            body.Mesh.Add(Tube(Bent(0.06f, 3, V(-half, y, z0), V(-half, y, z1), V(half, y, z1), V(half, y, z0), V(-half, y, z0)), 0.0115f, fine).Dress(coat));
            int bars = _level == 2 ? 2 : 5;
            for (int i = 0; i < bars; i++)
            {
                float x = -half + (i + 1) * 2f * half / (bars + 1);
                body.Mesh.Add(Rod(V(x, y, z0 + inset * 0.2f), V(x, y, z1 - inset * 0.2f), 0.008f, Math.Max(4, fine - 2), false).Dress(coat));
            }
            if (_level == 2) return;
            foreach (float s in new[] { -1f, 1f }) body.Mesh.Add(Rod(V(s * half * 0.7f, y, (z0 + z1) * 0.5f), V(s * half * 0.55f, y - 0.235f, (z0 + z1) * 0.5f), 0.011f, fine).Dress(coat));
        }
    }
}
