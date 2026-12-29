using System;
using System.Collections.Generic;
using System.Numerics;

namespace Afterfall.Presentation.Art
{
    /// <summary>What a part of a vehicle is made of. AfterfallCar.shader draws each its own way (the numbers are shared with it).</summary>
    public enum CarStuff
    {
        /// <summary>The vehicle's own paint; the vertex colour shades it.</summary>
        Paint = 0,
        /// <summary>Paint of a fixed colour: liveries, letters.</summary>
        Enamel = 1,
        /// <summary>Unpainted plastic: bumpers, mouldings, mirrors.</summary>
        Plastic = 2,
        Chrome = 3,
        Rubber = 4,
        /// <summary>Bare or lacquered metal of the running gear and the wheels.</summary>
        Steel = 5,
        Cloth = 6,
        /// <summary>The hard and soft plastics of the cabin.</summary>
        Trim = 7,
        /// <summary>Floor, wheel wells, chassis: tar, dirt and shade.</summary>
        Under = 8,
        /// <summary>A lamp's coloured cover, lit with its lamp (<see cref="CarLight"/>).</summary>
        Lens = 9,
        /// <summary>The bulb and bowl behind a clear cover, lit with its lamp.</summary>
        Bowl = 10,
        /// <summary>A pane that hides what is behind it: the glass of vehicles further away.</summary>
        DarkGlass = 11,
        /// <summary>Figures and needles that shine at night.</summary>
        Dial = 12,
        Mirror = 13,
        /// <summary>Alloy wheels: bright cast metal under lacquer.</summary>
        Alloy = 14,
        /// <summary>A pane one looks through. Only in the second half of a mesh.</summary>
        Glass = 15,
        /// <summary>
        /// A shut line for where its gap is finer than a pixel: a ribbon without width along the gap, which the shader draws one pixel
        /// wide and so much the fainter. Its colour is the way across it, its figure half the width of the gap (<see cref="CarForge.Widest"/>).
        /// </summary>
        Line = 16,
        /// <summary>A windscreen wiper, which the shader swings about its foot in the rain (<see cref="CarWipers"/>).</summary>
        Wiper = 17,
        /// <summary>
        /// A round rod that would soon be finer than a pixel, as an aerial is: the shader keeps it a pixel wide. Its figure is its
        /// radius (<see cref="CarForge.Widest"/>).
        /// </summary>
        Thread = 18
    }

    /// <summary>The lamp that lights a cover or a bowl. AfterfallCar.shader knows the same numbers.</summary>
    public enum CarLight
    {
        None = 0,
        HeadLeft = 1,
        HeadRight = 2,
        TailLeft = 3,
        TailRight = 4,
        BrakeLeft = 5,
        BrakeRight = 6,
        TurnLeft = 7,
        TurnRight = 8,
        Reverse = 9,
        /// <summary>The halves of a light bar, and the sign on a taxi's roof.</summary>
        BarLeft = 10,
        BarRight = 11,
        Sign = 12,
        /// <summary>Not lamps, but glass that shows what happened to it: the driver's window, what is left of it in its frame when it is smashed, and the windscreen, which cracks.</summary>
        Window = 13,
        Shards = 14,
        Screen = 15
    }

    /// <summary>One corner of a triangle.</summary>
    public struct CarVertex
    {
        public Vector3 P, N;

        /// <summary>Linear colour; w: how open the spot lies to the sky (1 open).</summary>
        public Vector4 C;

        /// <summary><see cref="CarStuff"/>, <see cref="CarLight"/>, how soon it rusts (0 to 1), and a figure of the stuff's own.</summary>
        public Vector4 K;

        /// <summary>Where the spot is on the sheet it was cut from (along, up). Not drawn.</summary>
        public Vector2 A;

        public static CarVertex Mix(in CarVertex a, in CarVertex b, float t)
        {
            Vector3 n = Vector3.Lerp(a.N, b.N, t);
            float l = n.Length();
            return new CarVertex
            {
                P = Vector3.Lerp(a.P, b.P, t), N = l > 1e-6f ? n / l : a.N, C = Vector4.Lerp(a.C, b.C, t),
                K = new Vector4(a.K.X, a.K.Y, a.K.Z + (b.K.Z - a.K.Z) * t, a.K.W + (b.K.W - a.K.W) * t), A = Vector2.Lerp(a.A, b.A, t)
            };
        }
    }

    /// <summary>
    /// The triangles of a part of a vehicle in the vehicle's own frame (x right, y up, z forward, the ground at 0), free of the
    /// engine so that a worker can build them and the tests can measure them. What one looks through is kept apart.
    /// </summary>
    public sealed class CarMesh
    {
        public readonly List<CarVertex> Vertices = new List<CarVertex>();
        public readonly List<int> Solid = new List<int>(), Glass = new List<int>();

        public int Triangles => (Solid.Count + Glass.Count) / 3;
        public bool Empty => Solid.Count == 0 && Glass.Count == 0;

        internal void Add(CarSheet sheet, bool glass = false)
        {
            if (sheet == null) return;
            int first = Vertices.Count;
            // Only the corners that are used: cutting leaves others behind.
            var at = new int[sheet.Vertices.Count];
            List<int> to = glass ? Glass : Solid;
            for (int i = 0; i < sheet.Triangles.Count; i++)
            {
                int v = sheet.Triangles[i];
                if (at[v] == 0)
                {
                    Vertices.Add(sheet.Vertices[v]);
                    at[v] = Vertices.Count - first;
                }
                to.Add(first + at[v] - 1);
            }
        }

        public void Add(CarMesh other)
        {
            if (other == null) return;
            int first = Vertices.Count;
            Vertices.AddRange(other.Vertices);
            foreach (int i in other.Solid) Solid.Add(first + i);
            foreach (int i in other.Glass) Glass.Add(first + i);
        }

        /// <summary>Adds the mirror image of another mesh, with the lamps of the other side.</summary>
        internal void AddMirrored(CarMesh other)
        {
            var solid = new CarSheet();
            solid.Vertices.AddRange(other.Vertices);
            solid.Triangles.AddRange(other.Solid);
            solid.Triangles.AddRange(other.Glass);
            CarSheet mirrored = CarForge.OtherSide(solid);
            int first = Vertices.Count;
            Vertices.AddRange(mirrored.Vertices);
            for (int i = 0; i < mirrored.Triangles.Count; i++) (i < other.Solid.Count ? Solid : Glass).Add(first + mirrored.Triangles[i]);
        }

        /// <summary>The same with every point carried somewhere else (normals turned along).</summary>
        public CarMesh Moved(Matrix4x4 by)
        {
            var m = new CarMesh();
            foreach (CarVertex v in Vertices)
            {
                CarVertex w = v;
                w.P = Vector3.Transform(v.P, by);
                w.N = Vector3.Normalize(Vector3.TransformNormal(v.N, by));
                m.Vertices.Add(w);
            }
            m.Solid.AddRange(Solid);
            m.Glass.AddRange(Glass);
            return m;
        }

        public void Bounds(out Vector3 low, out Vector3 high)
        {
            low = new Vector3(float.MaxValue);
            high = new Vector3(float.MinValue);
            foreach (CarVertex v in Vertices)
            {
                low = Vector3.Min(low, v.P);
                high = Vector3.Max(high, v.P);
            }
        }
    }

    /// <summary>A smooth line through a few points of a graph; level beyond its ends.</summary>
    public sealed class CarCurve
    {
        private readonly float[] _x, _y, _m;

        public CarCurve(params float[] xy)
        {
            int n = xy.Length / 2;
            _x = new float[n];
            _y = new float[n];
            _m = new float[n];
            for (int i = 0; i < n; i++)
            {
                _x[i] = xy[i * 2];
                _y[i] = xy[i * 2 + 1];
            }
            if (n < 2) return;
            var d = new float[n - 1];
            for (int i = 0; i + 1 < n; i++) d[i] = (_y[i + 1] - _y[i]) / (_x[i + 1] - _x[i]);
            _m[0] = d[0];
            _m[n - 1] = d[n - 2];
            // It never swings beyond its points.
            for (int i = 1; i + 1 < n; i++)
            {
                if (d[i - 1] * d[i] <= 0f) continue;
                float w1 = 2f * (_x[i + 1] - _x[i]) + (_x[i] - _x[i - 1]), w2 = _x[i + 1] - _x[i] + 2f * (_x[i] - _x[i - 1]);
                _m[i] = (w1 + w2) / (w1 / d[i - 1] + w2 / d[i]);
            }
        }

        public static implicit operator CarCurve(float level) => new CarCurve(0f, level);

        public float At(float x)
        {
            int n = _x.Length;
            if (n == 1 || x <= _x[0]) return _y[0];
            if (x >= _x[n - 1]) return _y[n - 1];
            int i = 0;
            while (x > _x[i + 1]) i++;
            float h = _x[i + 1] - _x[i], t = (x - _x[i]) / h, t2 = t * t, t3 = t2 * t;
            return (2f * t3 - 3f * t2 + 1f) * _y[i] + (t3 - 2f * t2 + t) * h * _m[i] + (-2f * t3 + 3f * t2) * _y[i + 1] + (t3 - t2) * h * _m[i + 1];
        }
    }
}
