using System;
using System.Collections.Generic;
using System.Numerics;
using static Afterfall.Presentation.Art.CarWork;

namespace Afterfall.Presentation.Art
{
    /// <summary>Tyres and wheels, turned on the lathe and cut.</summary>
    public sealed partial class CarForge
    {
        private void Wheels()
        {
            CarSheet right = Wheel(_plan, _level, _wreck);
            _model.WheelRight = new CarPart { Name = "Wheel right" };
            _model.WheelRight.Mesh.Add(right);
            _model.WheelLeft = new CarPart { Name = "Wheel left" };
            _model.WheelLeft.Mesh.Add(right.Mirrored());
        }

        /// <summary>A wheel of the right side: its face looks along +x, the axle runs through the origin.</summary>
        private static CarSheet Wheel(CarPlan plan, int level, bool bare = false)
        {
            float r = plan.Radius, w = plan.Tyre * 0.5f, rim = r * (plan.Rim == RimStyle.Quad ? 0.52f : plan.Rim == RimStyle.Heavy ? 0.63f : 0.66f);
            int sides = level == 0 ? 26 : level == 1 ? 14 : 8;
            var s = new CarSheet();
            if (bare)
            {
                // Off a wheel whose tyre has burnt only the steel is left.
                s.Append(Lathe(new[] { V(rim - 0.03f, -w * 0.72f), V(rim + 0.004f, -w * 0.86f), V(rim + 0.004f, -w * 0.78f), V(rim - 0.022f, -w * 0.6f), V(rim - 0.022f, w * 0.5f), V(rim - 0.006f, w * 0.83f), V(rim + 0.004f, w * 0.87f) }, sides, 40f).Dress(CarPlans.Steel));
                s.Append(Rim(plan, rim, w, Math.Max(1, level), sides));
                return s;
            }
            float wall = r - rim;
            Vector2[] section = level < 2
                ? new[]
                {
                    V(rim - 0.004f, w * 0.72f), V(rim + 0.006f, w * 0.86f), V(rim + wall * 0.3f, w * 0.985f), V(rim + wall * 0.55f, w), V(r - wall * 0.2f, w * 0.95f), V(r - wall * 0.07f, w * 0.86f), V(r - 0.004f, w * 0.72f), V(r, w * 0.5f),
                    V(r, -w * 0.5f), V(r - 0.004f, -w * 0.72f), V(r - wall * 0.1f, -w * 0.9f), V(rim + wall * 0.55f, -w), V(rim, -w * 0.8f), V(rim - 0.032f, -w * 0.69f)
                }
                : new[] { V(rim, w * 0.86f), V(r - wall * 0.2f, w * 0.95f), V(r, w * 0.55f), V(r, -w * 0.55f), V(r - wall * 0.2f, -w), V(rim * 0.4f, -w * 0.8f) };
            s.Append(Lathe(section, sides, 45f).Dress(CarPlans.Rubber));
            if (level == 0) s.Append(Tread(r, w));
            s.Append(Rim(plan, rim, w, level, sides));
            return s;
        }

        /// <summary>Blocks of tread standing on the running face and round its shoulders.</summary>
        private static CarSheet Tread(float r, float w)
        {
            var s = new CarSheet();
            const int blocks = 28;
            for (int i = 0; i < blocks; i++)
            {
                float a = i * 2f * MathF.PI / blocks, span = 2f * MathF.PI / blocks;
                // Blocks on the shoulders, and slanting ones between them.
                for (int side = -1; side <= 1; side += 2) Block(s, r, a, span * 0.7f, side * w * 0.42f, side * w * 0.86f, 0.006f, 0f, true);
                Block(s, r, a + span * 0.4f, span * 0.62f, -w * 0.34f, w * 0.34f, 0.006f, span * 0.45f, false);
            }
            return s.Dress(CarPlans.Rubber.Tinted(1.15f));
        }

        private static void Block(CarSheet s, float r, float a, float span, float x0, float x1, float high, float slant, bool shoulder)
        {
            if (x0 > x1) (x0, x1) = (x1, x0);
            Vector3 At(float x, float angle, float up)
            {
                float k = MathF.Abs(x) / MathF.Max(1e-4f, MathF.Max(MathF.Abs(x0), MathF.Abs(x1)));
                float q = r + up - (k > 0.9f && MathF.Abs(x) > 0.05f ? 0.008f : 0f);
                return new Vector3(x, MathF.Cos(angle) * q, MathF.Sin(angle) * q);
            }
            float b0 = a - span * 0.5f, b1 = a + span * 0.5f;
            Vector3 n = new Vector3(0f, MathF.Cos(a), MathF.Sin(a)), t = new Vector3(0f, -MathF.Sin(a), MathF.Cos(a));
            Vector3[] top = { At(x0, b0, high), At(x1, b0 + slant, high), At(x1, b1 + slant, high), At(x0, b1, high) };
            Vector3[] low = { At(x0, b0, -0.002f), At(x1, b0 + slant, -0.002f), At(x1, b1 + slant, -0.002f), At(x0, b1, -0.002f) };
            Quad(s, top[0], top[3], top[2], top[1], n);
            Vector3[] side = { -t, Vector3.UnitX, t, -Vector3.UnitX };
            // Only the sides one sees into the grooves by.
            for (int k = 0; k < 4; k++)
                if (k % 2 == 0 || shoulder && side[k].X * (x0 + x1) > 0f) Quad(s, top[k], top[(k + 1) % 4], low[(k + 1) % 4], low[k], side[k]);
        }

        /// <summary>A flat piece with a given light; its corners may come either way round.</summary>
        private static void Quad(CarSheet s, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n)
        {
            int k = s.Add(a, n);
            s.Add(b, n);
            s.Add(c, n);
            s.Add(d, n);
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), n) > 0f)
            {
                s.Face(k, k + 1, k + 2);
                s.Face(k, k + 2, k + 3);
            }
            else
            {
                s.Face(k, k + 2, k + 1);
                s.Face(k, k + 3, k + 2);
            }
        }

        private static CarSheet Rim(CarPlan plan, float rim, float w, int level, int sides)
        {
            var s = new CarSheet();
            RimStyle style = plan.Rim;
            Coat metal = style == RimStyle.Alloy ? new Coat(CarStuff.Alloy, 0.36f, 0.365f, 0.38f) : style == RimStyle.Heavy || style == RimStyle.Steel ? new Coat(CarStuff.Steel, 0.22f, 0.22f, 0.23f, 0.8f) : CarPlans.Steel;
            Coat dark = CarPlans.Under.Tinted(0.6f);
            // The flange and the barrel it stands on; far off one disc, as bright as spokes or cap and the dark between them are together.
            if (level == 2)
            {
                s.Append(Lathe(new[] { V(0f, w * 0.6f), V(rim * 0.8f, w * 0.66f), V(rim * 0.94f, w * 0.84f), V(rim + 0.004f, w * 0.87f) }, sides, 60f).Dress(style == RimStyle.Capped ? CarPlans.Grey.Tinted(2.3f) : metal.Tinted(style == RimStyle.Alloy ? 0.55f : 0.7f)));
                return s;
            }
            s.Append(Lathe(new[] { V(rim - 0.03f, -w * 0.7f), V(rim - 0.024f, w * 0.45f), V(rim - 0.013f, w * 0.72f), V(rim - 0.006f, w * 0.83f), V(rim + 0.004f, w * 0.87f), V(rim + 0.008f, w * 0.82f), V(rim + 0.002f, w * 0.72f) }, sides, 50f).Dress(metal));
            // Brake drum or disc behind it.
            s.Append(Lathe(new[] { V(0f, w * 0.1f), V(rim * 0.72f, w * 0.1f), V(rim * 0.72f, -w * 0.3f) }, sides, 40f).Dress(new Coat(CarStuff.Steel, 0.12f, 0.1f, 0.09f, 1f)));
            // The shield on its inner side.
            s.Append(Lathe(new[] { V(rim - 0.026f, -w * 0.3f), V(rim * 0.5f, -w * 0.42f), V(0f, -w * 0.42f) }, sides, 40f).Dress(CarPlans.Under));
            if (level == 0) s.Append(Lathe(new[] { V(rim * 0.7f, -w * 0.29f), V(rim - 0.024f, -w * 0.29f) }, sides).Dress(CarPlans.Under));
            switch (style)
            {
                case RimStyle.Capped:
                    Cap(s, rim, w, sides, level);
                    break;
                case RimStyle.Alloy:
                    Spokes(s, rim, w, metal, 5, sides, level);
                    break;
                default:
                    Pressed(s, rim, w, metal, sides, level, style);
                    break;
            }
            return s;
        }

        /// <summary>Openings in the face of a wheel as one sees them from across the street: dark patches on it.</summary>
        private static void Holes(CarSheet s, int count, float r0, float r1, float half, float x0, float x1)
        {
            var dark = new CarSheet();
            for (int i = 0; i < count; i++)
            {
                float a = i * 2f * MathF.PI / count;
                Vector3 At(float x, float r, float off) => new Vector3(x + 0.004f, MathF.Cos(a + off) * r, MathF.Sin(a + off) * r);
                Quad(dark, At(x0, r0, -half), At(x1, r1, -half), At(x1, r1, half), At(x0, r0, half), Vector3.UnitX);
            }
            s.Append(dark.Dress(CarPlans.Under.Tinted(0.6f)));
        }

        /// <summary>A plastic cap with shallow scoops round its edge.</summary>
        private static void Cap(CarSheet s, float rim, float w, int sides, int level)
        {
            var coat = new Coat(CarStuff.Alloy, 0.27f, 0.275f, 0.29f, 0f, CarLight.None, 1f);
            if (level > 0)
            {
                s.Append(Lathe(new[] { V(0f, w * 0.93f), V(rim * 0.6f, w * 0.87f), V(rim * 0.995f, w * 0.76f) }, sides, 50f).Dress(coat));
                Holes(s, 10, rim * 0.58f, rim * 0.85f, 0.15f, w * 0.9f, w * 0.86f);
                return;
            }
            const int fine = 40;
            CarSheet face = Lathe(new[] { V(0f, w * 0.93f), V(rim * 0.2f, w * 0.93f), V(rim * 0.26f, w * 0.9f), V(rim * 0.5f, w * 0.88f), V(rim * 0.62f, w * 0.87f), V(rim * 0.86f, w * 0.83f), V(rim * 0.94f, w * 0.82f), V(rim * 0.995f, w * 0.74f) }, fine, 50f);
            Vector2 Face(CarVertex v) => new Vector2(v.P.Z, v.P.Y);
            for (int i = 0; i < 10; i++)
            {
                float a = i * 36f * MathF.PI / 180f;
                Vector2 At(float r, float off) => new Vector2(MathF.Cos(a + off) * r * rim, MathF.Sin(a + off) * r * rim);
                Vector2 p = At(0.58f, -0.1f), q = At(0.85f, -0.17f), u = At(0.85f, 0.17f), v = At(0.58f, 0.1f);
                Vector2[] slot = CarWork.Round(3, new Vector3(p, 0.012f), new Vector3(q, 0.015f), new Vector3(u, 0.015f), new Vector3(v, 0.012f));
                face.Cut(Face, slot);
                CarRim edge = face.Rim(Face, slot);
                s.Append(CarSheet.Band(edge, new[] { V(-0.004f, 0f), V(0f, -0.002f), V(0.001f, -0.02f) }).Dress(coat.Tinted(0.8f)));
            }
            s.Append(face.Dress(coat));
            s.Append(Lathe(new[] { V(0f, w * 0.5f), V(rim * 0.95f, w * 0.5f) }, sides).Dress(CarPlans.Under.Tinted(0.5f)));
        }

        private static void Spokes(CarSheet s, float rim, float w, Coat metal, int count, int sides, int level)
        {
            if (level > 0)
            {
                s.Append(Lathe(new[] { V(0f, w * 0.78f), V(rim * 0.38f, w * 0.69f), V(rim * 0.92f, w * 0.82f), V(rim * 0.985f, w * 0.8f) }, sides, 50f).Dress(metal));
                Holes(s, count, rim * 0.4f, rim * 0.88f, 0.36f, w * 0.7f, w * 0.81f);
                return;
            }
            // One dished face with openings between broad spokes.
            CarSheet face = Lathe(new[] { V(0f, w * 0.72f), V(rim * 0.24f, w * 0.7f), V(rim * 0.42f, w * 0.68f), V(rim * 0.6f, w * 0.74f), V(rim * 0.8f, w * 0.8f), V(rim * 0.92f, w * 0.82f), V(rim * 0.985f, w * 0.8f) }, 40, 50f);
            Vector2 Face(CarVertex v) => new Vector2(v.P.Z, v.P.Y);
            for (int i = 0; i < count; i++)
            {
                float a = (i + 0.5f) * 2f * MathF.PI / count, half = MathF.PI / count;
                Vector2 At(float r, float off) => new Vector2(MathF.Cos(a + off) * r * rim, MathF.Sin(a + off) * r * rim);
                Vector2 p = At(0.36f, -half * 0.42f), q = At(0.88f, -half * 0.74f), m = At(0.9f, 0f), u = At(0.88f, half * 0.74f), v = At(0.36f, half * 0.42f);
                Vector2[] hole = CarWork.Round(4, new Vector3(p, 0.016f), new Vector3(q, 0.02f), new Vector3(m, 0.1f), new Vector3(u, 0.02f), new Vector3(v, 0.016f));
                face.Cut(Face, hole);
                s.Append(CarSheet.Band(face.Rim(Face, hole), new[] { V(-0.005f, 0f), V(0f, -0.003f), V(0.004f, -0.035f) }).Dress(metal.Tinted(0.85f)));
            }
            s.Append(face.Dress(metal));
            s.Append(Lathe(new[] { V(0f, w * 0.8f), V(rim * 0.12f, w * 0.79f), V(rim * 0.15f, w * 0.7f) }, 20, 40f).Dress(CarPlans.Grey));
            for (int i = 0; i < count; i++)
            {
                float a = i * 2f * MathF.PI / count;
                s.Append(Lathe(new[] { V(0f, w * 0.69f + 0.012f), V(0.009f, w * 0.69f + 0.011f), V(0.01f, w * 0.69f - 0.01f) }, 6, 20f).Moved(Matrix4x4.CreateTranslation(0f, MathF.Cos(a) * rim * 0.27f, MathF.Sin(a) * rim * 0.27f)).Dress(CarPlans.Steel));
            }
        }

        private static void Pressed(CarSheet s, float rim, float w, Coat metal, int sides, int level, RimStyle style)
        {
            float deep = style == RimStyle.Heavy ? 0.25f : 0.45f;
            if (level > 0)
            {
                s.Append(Lathe(new[] { V(0f, w * (deep + 0.4f)), V(rim * 0.22f, w * (deep + 0.3f)), V(rim * 0.24f, w * (deep + 0.2f)), V(rim * 0.6f, w * (deep + 0.2f)), V(rim * 0.955f, w * (deep - 0.1f)) }, sides, 50f).Dress(metal));
                Holes(s, style == RimStyle.Heavy ? 8 : 12, rim * 0.65f, rim * 0.79f, style == RimStyle.Heavy ? 0.13f : 0.09f, w * (deep + 0.18f), w * (deep + 0.1f));
                return;
            }
            CarSheet face = Lathe(new[] { V(0f, w * (deep + 0.2f)), V(rim * 0.36f, w * (deep + 0.2f)), V(rim * 0.44f, w * (deep + 0.14f)), V(rim * 0.6f, w * (deep + 0.2f)), V(rim * 0.78f, w * (deep + 0.12f)), V(rim * 0.88f, w * (deep - 0.05f)), V(rim * 0.955f, w * (deep - 0.1f)) }, 32, 50f);
            Vector2 Face(CarVertex v) => new Vector2(v.P.Z, v.P.Y);
            int holes = style == RimStyle.Heavy ? 8 : 12;
            for (int i = 0; i < holes; i++)
            {
                float a = i * 2f * MathF.PI / holes;
                Vector2[] hole = Disc(new Vector2(MathF.Cos(a), MathF.Sin(a)) * rim * 0.72f, rim * (style == RimStyle.Heavy ? 0.1f : 0.07f), rim * (style == RimStyle.Heavy ? 0.1f : 0.07f), 10);
                face.Cut(Face, hole);
                s.Append(CarSheet.Band(face.Rim(Face, hole), new[] { V(0f, 0f), V(0.001f, -0.012f) }).Dress(metal.Tinted(0.6f)));
            }
            s.Append(face.Dress(metal));
            int nuts = style == RimStyle.Heavy ? 6 : 5;
            for (int i = 0; i < nuts; i++)
            {
                float a = (i + 0.5f) * 2f * MathF.PI / nuts, x = w * (deep + 0.18f);
                s.Append(Lathe(new[] { V(0f, x + 0.016f), V(0.01f, x + 0.014f), V(0.012f, x - 0.004f) }, 6, 20f).Moved(Matrix4x4.CreateTranslation(0f, MathF.Cos(a) * rim * 0.45f, MathF.Sin(a) * rim * 0.45f)).Dress(CarPlans.Steel.Tinted(1.3f)));
            }
            s.Append(Lathe(new[] { V(0f, w * (deep + 0.42f)), V(rim * 0.16f, w * (deep + 0.4f)), V(rim * 0.22f, w * (deep + 0.3f)), V(rim * 0.23f, w * (deep + 0.18f)) }, 20, 40f).Dress(style == RimStyle.Heavy ? CarPlans.Grey : CarPlans.Chrome));
        }
    }
}
