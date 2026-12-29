using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Afterfall.Presentation.Art;

/// <summary>How a vehicle is painted and worn in a picture: what the game hands its shader for each vehicle.</summary>
internal struct CarLook
{
    public Vector3 Paint;
    public float Wear, Dirt;
    public bool Burnt, Smashed;
}

/// <summary>A small software renderer for vehicles: car paint and glass that mirror a sky, sun with shadows, a street to stand on.</summary>
internal sealed class CarPicture
{
    private struct Item
    {
        public CarMesh Mesh;
        public CarVertex[] World;
        public CarLook Look;
    }

    private const int Over = 2;
    private readonly int _w, _h;
    private readonly float[] _depth;
    private readonly int[] _what;
    private readonly Vector2[] _where;
    private readonly Vector3[] _colour;

    /// <summary>How much of a pixel on an aerial is not aerial.</summary>
    private readonly float[] _thin;
    private readonly List<Item> _items = new();
    private Vector3 _eye, _f, _r, _u;
    private float _scale;
    public static readonly Vector3 Sun = Vector3.Normalize(new Vector3(-0.62f, 0.6f, 0.5f));
    public Vector3 SunLight = new Vector3(1f, 0.92f, 0.8f) * 2.3f;
    public bool Clay;

    /// <summary>Shows faces that look the wrong way in a loud colour, instead of as the two-sided shader of the game draws them.</summary>
    public bool Faces;

    public CarPicture(int w, int h)
    {
        _w = w * Over;
        _h = h * Over;
        _depth = new float[_w * _h];
        _what = new int[_w * _h];
        _where = new Vector2[_w * _h];
        _colour = new Vector3[_w * _h];
        _thin = new float[_w * _h];
    }

    public void Add(CarMesh mesh, Matrix4x4 pose, CarLook look)
    {
        var world = new CarVertex[mesh.Vertices.Count];
        for (int i = 0; i < world.Length; i++)
        {
            CarVertex v = mesh.Vertices[i];
            // Its place on the vehicle stays with it for dirt and rust.
            v.A = new Vector2(v.P.Y, v.P.Z);
            v.P = Vector3.Transform(v.P, pose);
            v.N = Vector3.TransformNormal(v.N, pose);
            world[i] = v;
        }
        _items.Add(new Item { Mesh = mesh, World = world, Look = look });
    }

    /// <summary>A whole vehicle, its parts open by a share, its wheels on their axles.</summary>
    public void Add(CarModel car, Matrix4x4 pose, CarLook look, float doors = 0f, float lids = 0f, float steer = 0f)
    {
        foreach (CarPart part in car.Parts())
        {
            float open = part.Name.StartsWith("Door", StringComparison.Ordinal) ? doors : lids;
            Matrix4x4 m = part.Swing == 0f || open == 0f ? pose
                : Matrix4x4.CreateTranslation(-part.Hinge) * Matrix4x4.CreateFromAxisAngle(part.Axis, part.Swing * open * MathF.PI / 180f) * Matrix4x4.CreateTranslation(part.Hinge) * pose;
            Add(part.Mesh, m, look);
            if (car.Level < 2 && CarForge.Numbers(car.Figures, "MB-2187").TryGetValue(part.Name, out CarMesh number)) Add(number, m, look);
        }
        // As if it drove at half its dials' reach.
        foreach (CarPart part in car.Turning) Add(part.Mesh, part.Pose(part.Name == CarModel.Steering ? steer / 30f : 0.5f) * pose, look);
        // The mesh of few faces has its wheels on it.
        if (car.WheelLeft == null) return;
        foreach (Vector3 at in car.Figures.Wheels)
        {
            Matrix4x4 m = Matrix4x4.CreateRotationX(0.3f + at.Z) * Matrix4x4.CreateRotationY(at.Z > 0f ? steer * MathF.PI / 180f : 0f) * Matrix4x4.CreateTranslation(at) * pose;
            Add((at.X < 0f ? car.WheelLeft : car.WheelRight).Mesh, m, look);
        }
    }

    public byte[] Render(Vector3 eye, Vector3 target, float fov)
    {
        _eye = eye;
        _f = Vector3.Normalize(target - eye);
        _r = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, _f));
        _u = Vector3.Cross(_f, _r);
        _scale = _h * 0.5f / MathF.Tan(fov * 0.5f * MathF.PI / 180f);
        Shadows(target);
        foreach (Item it in _items) Widen(it.World);
        Array.Fill(_depth, 1e9f);
        Array.Fill(_what, -1);
        const int bands = 24;
        Parallel.For(0, bands, b =>
        {
            int y0 = _h * b / bands, y1 = _h * (b + 1) / bands;
            for (int k = 0; k < _items.Count; k++) Depth(k, y0, y1);
            for (int y = y0; y < y1; y++)
                for (int x = 0; x < _w; x++) _colour[y * _w + x] = Shade(x, y);
        });
        // Through the rest of the pixels of an aerial one sees what is behind it.
        for (int i = 0; i < _thin.Length; i++)
            if (_thin[i] > 0f)
            {
                int x = i % _w, row = i - x;
                _colour[i] = Vector3.Lerp(_colour[i], (_colour[row + Math.Max(0, x - 4 * Over)] + _colour[row + Math.Min(_w - 1, x + 4 * Over)]) * 0.5f, _thin[i]);
            }
        // Glass from the far side to the near one.
        var panes = new List<(float Z, int Item, int Triangle)>();
        for (int k = 0; k < _items.Count; k++)
        {
            Item it = _items[k];
            for (int t = 0; t < it.Mesh.Glass.Count; t += 3)
                if ((CarLight)(int)it.World[it.Mesh.Glass[t]].K.Y != (it.Look.Smashed ? CarLight.Window : CarLight.Shards)) panes.Add((-(it.World[it.Mesh.Glass[t]].P + it.World[it.Mesh.Glass[t + 1]].P + it.World[it.Mesh.Glass[t + 2]].P - eye * 3f).Length(), k, t));
        }
        panes.Sort((a, b) => a.Z.CompareTo(b.Z));
        Parallel.For(0, bands, b =>
        {
            int y0 = _h * b / bands, y1 = _h * (b + 1) / bands;
            foreach ((float _, int k, int t) in panes)
            {
                Item it = _items[k];
                CarVertex p = it.World[it.Mesh.Glass[t]], q = it.World[it.Mesh.Glass[t + 1]], r = it.World[it.Mesh.Glass[t + 2]];
                Raster(See(p.P), See(q.P), See(r.P), y0, y1, (x, y, z, w1, w2) =>
                {
                    int i = y * _w + x;
                    if (z > _depth[i]) return;
                    CarVertex v = Mixed(p, q, r, w1, w2);
                    Vector3 toEye = Vector3.Normalize(_eye - v.P), n = v.N;
                    if (Vector3.Dot(n, toEye) < 0f) n = -n;
                    float facing = MathF.Max(0f, Vector3.Dot(n, toEye)), fresnel = 0.04f + 0.96f * MathF.Pow(1f - facing, 5f);
                    Vector3 mirrored = Sky(Vector3.Reflect(-toEye, n)) + Glint(n, toEye, 900f) * Lit(v.P + n * 0.01f);
                    var tint = new Vector3(v.C.X, v.C.Y, v.C.Z);
                    if ((CarLight)(int)p.K.Y == CarLight.Shards)
                    {
                        // White where it broke (Widen).
                        float wide = 0.0035f + z / _scale * Over * 0.55f, white = 0.05f + 0.75f * TextureSynth.SmoothStep(wide, wide * 0.25f, MathF.Min(v.C.X, v.C.Y) * 0.1f) * MathF.Min(1f, 1.5f * 0.0035f / wide);
                        tint = new Vector3(0.66f, 0.76f, 0.72f);
                        _colour[i] = Vector3.Lerp(_colour[i], new Vector3(0.5f, 0.54f, 0.54f) * (Ambient(n) + SunLight * 0.4f * Lit(v.P + n * 0.01f)), white);
                    }
                    _colour[i] = _colour[i] * Vector3.Lerp(tint, Vector3.One, 0.45f) * (1f - fresnel) + mirrored * fresnel;
                });
            }
        });
        var image = new byte[_w / Over * (_h / Over) * 4];
        for (int y = 0; y < _h / Over; y++)
            for (int x = 0; x < _w / Over; x++)
            {
                Vector3 c = Vector3.Zero;
                for (int j = 0; j < Over; j++)
                    for (int i = 0; i < Over; i++) c += Tone(_colour[(y * Over + j) * _w + x * Over + i]);
                c /= Over * Over;
                int o = (y * (_w / Over) + x) * 4;
                image[o] = (byte)(255f * c.X);
                image[o + 1] = (byte)(255f * c.Y);
                image[o + 2] = (byte)(255f * c.Z);
                image[o + 3] = 255;
            }
        return image;
    }

    /// <summary>Gives the shut lines and the aerials the width of a pixel, as the shader of the game does.</summary>
    private void Widen(CarVertex[] world)
    {
        for (int i = 0; i < world.Length; i++)
        {
            CarVertex v = world[i];
            if ((CarLight)(int)v.K.Y == CarLight.Shards)
            {
                v.C = new Vector4(MathF.Sqrt(v.C.X), MathF.Sqrt(v.C.Y), 0f, v.C.W);
                world[i] = v;
                continue;
            }
            if (v.K.X == (float)CarStuff.Thread)
            {
                float radius = v.K.W * CarForge.Widest, thick = 0.72f * Vector3.Dot(v.P - _eye, _f) / _scale * Over;
                Vector3 lit = Vector3.Normalize(Vector3.Normalize(_eye - v.P) + new Vector3(0f, 0.5f, 0f));
                Vector3 outwards = v.N;
                v.N = Vector3.Normalize(Vector3.Lerp(v.N, lit, Math.Clamp(2f * thick / radius - 1f, 0f, 1f)));
                v.K.W = 0f;
                if (thick > radius)
                {
                    v.P += outwards * ((thick > radius * 10f ? 0f : thick) - radius);
                    v.K.W = 1f - radius / thick;
                }
                world[i] = v;
                continue;
            }
            if (v.K.X != (float)CarStuff.Line) continue;
            Vector3 across = new(CarForge.Unpacked(v.C.X), CarForge.Unpacked(v.C.Y), CarForge.Unpacked(v.C.Z)), see = Vector3.Normalize(_eye - v.P);
            float gap = v.K.W * CarForge.Widest, slant = MathF.Max(0.3f, (across - see * Vector3.Dot(across, see)).Length()), pixel = Vector3.Dot(v.P - _eye, _f) / _scale * Over, wide = 0.6f * pixel / slant;
            v.K.W = 0f;
            v.C = new Vector4(v.K.Z != 0f && MathF.Abs(v.K.Z) > 0.5f ? 0.8f : 1f);
            if (wide > gap)
            {
                v.P += across * wide + see * (0.003f + 0.3f * pixel);
                v.K.W = gap / wide;
            }
            world[i] = v;
        }
    }

    private static Vector3 Tone(Vector3 c)
    {
        static float T(float x)
        {
            x = MathF.Max(0f, x) * 0.62f;
            x = x * (2.51f * x + 0.03f) / (x * (2.43f * x + 0.59f) + 0.14f);
            return MathF.Pow(Math.Clamp(x, 0f, 1f), 1f / 2.2f);
        }
        return new Vector3(T(c.X), T(c.Y), T(c.Z));
    }

    // ---------------------------------------------------------------- the world around

    private Vector3 Sky(Vector3 d)
    {
        float up = d.Y;
        Vector3 c;
        if (up > 0f)
        {
            c = Vector3.Lerp(new Vector3(0.78f, 0.85f, 0.95f), new Vector3(0.16f, 0.32f, 0.66f), MathF.Pow(up, 0.55f)) * 1.15f;
            float a = MathF.Atan2(d.X, d.Z), cloud = TextureSynth.Fbm(a / (2f * MathF.PI) + 0.5f, up * 0.9f, 4, 3, 7);
            c = Vector3.Lerp(c, new Vector3(1.25f, 1.25f, 1.28f), TextureSynth.SmoothStep(0.52f, 0.68f, cloud) * TextureSynth.SmoothStep(0.02f, 0.2f, up) * 0.75f);
            // Houses and trees along the street.
            int column = (int)MathF.Floor(a * 14f + 90f);
            float height = 0.02f + 0.09f * TextureSynth.Hash01(column, 5) * TextureSynth.Hash01(column / 5, 6) * 2f;
            float edge = TextureSynth.SmoothStep(height + 0.012f, height - 0.012f, up);
            c = Vector3.Lerp(c, new Vector3(0.2f, 0.185f, 0.165f) * (0.6f + 0.8f * TextureSynth.Hash01(column, 9)), edge);
        }
        else c = Vector3.Lerp(new Vector3(0.24f, 0.235f, 0.225f), new Vector3(0.13f, 0.13f, 0.13f), MathF.Min(1f, -up * 2f));
        return c;
    }

    private Vector3 Glint(Vector3 n, Vector3 toEye, float sharp)
    {
        float h = MathF.Max(0f, Vector3.Dot(n, Vector3.Normalize(toEye + Sun)));
        return SunLight * (MathF.Pow(h, sharp) * sharp * 0.04f);
    }

    private Vector3 Ambient(Vector3 n) => Vector3.Lerp(new Vector3(0.17f, 0.16f, 0.15f), new Vector3(0.55f, 0.66f, 0.85f), n.Y * 0.5f + 0.5f) * 0.85f;

    private Vector3 Shade(int x, int y)
    {
        int i = y * _w + x, what = _what[i];
        Vector3 ray = Vector3.Normalize(_f + _r * ((x + 0.5f - _w * 0.5f) / _scale) - _u * ((y + 0.5f - _h * 0.5f) / _scale));
        if (what < 0)
        {
            if (ray.Y > -1e-3f) return Sky(ray);
            float t = -_eye.Y / ray.Y;
            Vector3 p = _eye + ray * t;
            if (t > 60f) return Sky(ray);
            float grain = 0.85f + 0.3f * TextureSynth.Hash01((int)MathF.Floor(p.X * 60f), (int)MathF.Floor(p.Z * 60f), 3);
            _depth[i] = t * Vector3.Dot(ray, _f);
            Vector3 g = new Vector3(0.105f, 0.105f, 0.108f) * grain * (SunLight * Sun.Y * Lit(p) + Ambient(Vector3.UnitY) * Near(p));
            return Vector3.Lerp(g, Sky(new Vector3(ray.X, 0.03f, ray.Z)), Math.Clamp(t / 60f, 0f, 1f) * 0.8f);
        }
        Item it = _items[what >> 20];
        int f = (what & 0xfffff) * 3;
        CarVertex v = Mixed(it.World[it.Mesh.Solid[f]], it.World[it.Mesh.Solid[f + 1]], it.World[it.Mesh.Solid[f + 2]], _where[i].X, _where[i].Y);
        if (v.K.X == (float)CarStuff.Thread) _thin[i] = v.K.W;
        return Surface(v, it.Look, -ray);
    }

    private float Near(Vector3 p)
    {
        // Under a car the sky is hidden: a rough look upwards through the shadow map from other sides is enough.
        float open = 0f;
        for (int k = 0; k < 6; k++)
        {
            float a = k * MathF.PI / 3f;
            open += Lit(p + new Vector3(MathF.Cos(a) * 0.35f, 0f, MathF.Sin(a) * 0.35f));
        }
        return 0.35f + 0.65f * open / 6f;
    }

    private Vector3 Surface(CarVertex v, CarLook look, Vector3 toEye)
    {
        Vector3 n = Vector3.Normalize(v.N), c = new Vector3(v.C.X, v.C.Y, v.C.Z);
        bool back = Faces && Vector3.Dot(n, toEye) < -0.25f;
        if (Vector3.Dot(n, toEye) < -0.25f) n = -n;
        var stuff = (CarStuff)(int)MathF.Round(v.K.X);
        float open = v.C.W, lit = Lit(v.P + n * 0.02f), facing = MathF.Max(0f, Vector3.Dot(n, toEye));
        if (Clay) return new Vector3(0.45f) * (SunLight * MathF.Max(0f, Vector3.Dot(n, Sun)) * lit + Ambient(n) * open) * 0.9f + Sky(Vector3.Reflect(-toEye, n)) * (0.05f + 0.6f * MathF.Pow(1f - facing, 4f)) * open;
        if (look.Burnt) return Ruin(v, look, n, toEye, stuff, lit);
        float gloss = 0f, mirror = 0f, metal = 0f;
        switch (stuff)
        {
            case CarStuff.Paint:
                c *= look.Paint;
                gloss = 1f;
                mirror = 0.045f;
                break;
            case CarStuff.Line:
                c *= (v.C.X < 0.9f ? Vector3.One : look.Paint) * (1f - v.K.W);
                gloss = 1f - v.K.W;
                mirror = 0.045f * gloss;
                break;
            case CarStuff.Wiper:
                c = new Vector3(0.022f);
                mirror = 0.02f;
                gloss = 0.25f;
                break;
            case CarStuff.Enamel:
                // Print pales into its plate where its strokes are finer than a pixel.
                if (v.K.W > 0.01f && v.K.W < 0.5f) c = Vector3.Lerp(c, new Vector3(0.62f, 0.63f, 0.6f), 0.85f * TextureSynth.SmoothStep(0.7f, 1.8f, (v.P - _eye).Length() / _scale * Over / (v.K.W * CarForge.Broadest)));
                gloss = 1f;
                mirror = 0.045f;
                break;
            case CarStuff.Plastic:
                mirror = 0.02f;
                gloss = 0.25f;
                break;
            case CarStuff.Chrome:
            case CarStuff.Mirror:
                metal = 1f;
                gloss = 1f;
                break;
            case CarStuff.Alloy:
                metal = 0.45f;
                gloss = 0.6f;
                mirror = 0.04f;
                break;
            case CarStuff.Steel:
            case CarStuff.Thread:
                metal = 0.25f;
                gloss = 0.3f;
                break;
            case CarStuff.Lens:
                gloss = 1f;
                mirror = 0.05f;
                break;
            case CarStuff.Bowl:
                metal = 0.7f;
                gloss = 0.8f;
                break;
            case CarStuff.DarkGlass:
                gloss = 1f;
                mirror = 0.05f;
                break;
        }
        float dirt = look.Dirt * TextureSynth.SmoothStep(0.75f, 0.2f, v.A.X) * (stuff == CarStuff.Paint || stuff == CarStuff.Plastic ? 1f : 0f);
        c = Vector3.Lerp(c, new Vector3(0.16f, 0.13f, 0.095f), dirt);
        gloss *= 1f - dirt;
        mirror *= 1f - dirt;
        Vector3 light = SunLight * (MathF.Max(0f, Vector3.Dot(n, Sun)) * lit) + Ambient(n) * open;
        Vector3 shown = c * light * (1f - metal);
        float fresnel = mirror + (1f - mirror) * MathF.Pow(1f - facing, 5f) * gloss;
        Vector3 seen = Sky(Vector3.Reflect(-toEye, n));
        if (gloss < 0.9f) seen = Vector3.Lerp(Ambient(n), seen, gloss);
        shown += seen * open * (metal > 0f ? Vector3.Lerp(new Vector3(fresnel), c, metal) : new Vector3(fresnel));
        shown += Glint(n, toEye, 30f + 700f * gloss * gloss) * lit * (metal > 0f ? 0.6f : gloss * 0.8f);
        // A face seen from behind is a mistake in the mesh; it is shown as one.
        return back ? new Vector3(1.5f, 0f, 1.5f) : shown;
    }

    /// <summary>Burnt metal: rust where it was hottest, soot round the windows, pale ash on top, blistered paint low down.</summary>
    private Vector3 Ruin(CarVertex v, CarLook look, Vector3 n, Vector3 toEye, CarStuff stuff, float lit)
    {
        Vector3 p = v.P;
        float a = Grain(p * 2.6f), b = Grain(p * 9f + new Vector3(31f)), c = Grain(p * 27f + new Vector3(7f)), fine = a * 0.5f + b * 0.32f + c * 0.18f;
        Vector3 rust = Vector3.Lerp(new Vector3(0.05f, 0.026f, 0.018f), new Vector3(0.27f, 0.105f, 0.04f), TextureSynth.SmoothStep(0.3f, 0.7f, fine));
        rust = Vector3.Lerp(rust, new Vector3(0.36f, 0.19f, 0.1f), TextureSynth.SmoothStep(0.62f, 0.8f, b) * 0.6f);
        float up = MathF.Max(0f, n.Y), ash = up * TextureSynth.SmoothStep(0.42f, 0.66f, a * 0.6f + b * 0.4f);
        rust = Vector3.Lerp(rust, new Vector3(0.33f, 0.315f, 0.3f), ash * 0.75f);
        float soot = TextureSynth.SmoothStep(0.52f, 0.3f, a * 0.55f + c * 0.45f) * TextureSynth.SmoothStep(0.5f, 1.1f, p.Y);
        rust = Vector3.Lerp(rust, new Vector3(0.018f, 0.017f, 0.016f), Math.Clamp(soot + (stuff == CarStuff.Under ? 0.7f : 0f), 0f, 0.92f));
        if (stuff == CarStuff.Paint)
        {
            float left = TextureSynth.SmoothStep(0.62f, 0.7f, a * 0.55f + b * 0.45f) * TextureSynth.SmoothStep(0.85f, 0.4f, p.Y);
            rust = Vector3.Lerp(rust, look.Paint * 0.35f + new Vector3(0.05f), left * 0.8f);
        }
        return rust * (SunLight * (MathF.Max(0f, Vector3.Dot(n, Sun)) * lit) + Ambient(n) * v.C.W) + Sky(Vector3.Reflect(-toEye, n)) * (0.012f * v.C.W);
    }

    private static float Grain(Vector3 p)
    {
        int ix = (int)MathF.Floor(p.X), iy = (int)MathF.Floor(p.Y), iz = (int)MathF.Floor(p.Z);
        float fx = p.X - ix, fy = p.Y - iy, fz = p.Z - iz;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        fz = fz * fz * (3f - 2f * fz);
        float At(int x, int y, int z) => TextureSynth.Hash01(ix + x, iy + y, iz + z);
        float Mix(float x, float y, float t) => x + (y - x) * t;
        return Mix(Mix(Mix(At(0, 0, 0), At(1, 0, 0), fx), Mix(At(0, 1, 0), At(1, 1, 0), fx), fy), Mix(Mix(At(0, 0, 1), At(1, 0, 1), fx), Mix(At(0, 1, 1), At(1, 1, 1), fx), fy), fz);
    }

    // ---------------------------------------------------------------- triangles

    private static CarVertex Mixed(in CarVertex a, in CarVertex b, in CarVertex c, float w1, float w2)
    {
        float w0 = 1f - w1 - w2;
        return new CarVertex { P = a.P * w0 + b.P * w1 + c.P * w2, N = a.N * w0 + b.N * w1 + c.N * w2, C = a.C * w0 + b.C * w1 + c.C * w2, K = a.K * w0 + b.K * w1 + c.K * w2, A = a.A * w0 + b.A * w1 + c.A * w2 };
    }

    private Vector3 See(Vector3 p)
    {
        p -= _eye;
        float z = Vector3.Dot(p, _f);
        return z < 0.03f ? new Vector3(0f, 0f, -1f) : new Vector3(_w * 0.5f + Vector3.Dot(p, _r) * _scale / z, _h * 0.5f - Vector3.Dot(p, _u) * _scale / z, z);
    }

    private void Depth(int k, int y0, int y1)
    {
        Item it = _items[k];
        List<int> t = it.Mesh.Solid;
        for (int i = 0; i < t.Count; i += 3)
        {
            Vector3 a = See(it.World[t[i]].P), b = See(it.World[t[i + 1]].P), c = See(it.World[t[i + 2]].P);
            int id = (k << 20) | i / 3;
            float area = (b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y);
            // Clockwise faces show; on the picture y runs down.
            if (area <= 0f && Faces) continue;
            Raster(a, b, c, y0, y1, (x, y, z, w1, w2) =>
            {
                int o = y * _w + x;
                if (z >= _depth[o]) return;
                _depth[o] = z;
                _what[o] = id;
                _where[o] = new Vector2(w1, w2);
            });
        }
    }

    private void Raster(Vector3 a, Vector3 b, Vector3 c, int y0, int y1, Action<int, int, float, float, float> put)
    {
        if (a.Z < 0f || b.Z < 0f || c.Z < 0f) return;
        float area = (b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y);
        if (MathF.Abs(area) < 1e-9f) return;
        int top = Math.Max(y0, (int)MathF.Ceiling(MathF.Min(a.Y, MathF.Min(b.Y, c.Y)) - 0.5f)), low = Math.Min(y1 - 1, (int)MathF.Floor(MathF.Max(a.Y, MathF.Max(b.Y, c.Y)) - 0.5f));
        int left = Math.Max(0, (int)MathF.Ceiling(MathF.Min(a.X, MathF.Min(b.X, c.X)) - 0.5f)), right = Math.Min(_w - 1, (int)MathF.Floor(MathF.Max(a.X, MathF.Max(b.X, c.X)) - 0.5f));
        for (int y = top; y <= low; y++)
            for (int x = left; x <= right; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                float w1 = ((px - a.X) * (c.Y - a.Y) - (c.X - a.X) * (py - a.Y)) / area, w2 = ((b.X - a.X) * (py - a.Y) - (px - a.X) * (b.Y - a.Y)) / area, w0 = 1f - w1 - w2;
                if (w0 < 0f || w1 < 0f || w2 < 0f) continue;
                float z = 1f / (w0 / a.Z + w1 / b.Z + w2 / c.Z);
                put(x, y, z, w1 * z / b.Z, w2 * z / c.Z);
            }
    }

    // ---------------------------------------------------------------- shadows

    private const int Map = 2400;
    private const float Reach = 11f;
    private float[] _shadow;
    private Vector3 _middle, _sx, _sy;

    private void Shadows(Vector3 target)
    {
        _middle = new Vector3(target.X, 0f, target.Z);
        _sx = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, Sun));
        _sy = Vector3.Cross(Sun, _sx);
        _shadow = new float[Map * Map];
        Array.Fill(_shadow, -1e9f);
        foreach (Item it in _items)
        {
            List<int> t = it.Mesh.Solid;
            for (int i = 0; i < t.Count; i += 3)
            {
                Vector3 a = Lamp(it.World[t[i]].P), b = Lamp(it.World[t[i + 1]].P), c = Lamp(it.World[t[i + 2]].P);
                float area = (b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y);
                if (MathF.Abs(area) < 1e-6f) continue;
                int y0 = Math.Max(0, (int)MathF.Ceiling(MathF.Min(a.Y, MathF.Min(b.Y, c.Y)) - 0.5f)), y1 = Math.Min(Map - 1, (int)MathF.Floor(MathF.Max(a.Y, MathF.Max(b.Y, c.Y)) - 0.5f));
                int x0 = Math.Max(0, (int)MathF.Ceiling(MathF.Min(a.X, MathF.Min(b.X, c.X)) - 0.5f)), x1 = Math.Min(Map - 1, (int)MathF.Floor(MathF.Max(a.X, MathF.Max(b.X, c.X)) - 0.5f));
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float px = x + 0.5f, py = y + 0.5f;
                        float w1 = ((px - a.X) * (c.Y - a.Y) - (c.X - a.X) * (py - a.Y)) / area, w2 = ((b.X - a.X) * (py - a.Y) - (px - a.X) * (b.Y - a.Y)) / area;
                        if (w1 < 0f || w2 < 0f || w1 + w2 > 1f) continue;
                        float z = a.Z + (b.Z - a.Z) * w1 + (c.Z - a.Z) * w2;
                        if (z > _shadow[y * Map + x]) _shadow[y * Map + x] = z;
                    }
            }
        }
    }

    private Vector3 Lamp(Vector3 p)
    {
        p -= _middle;
        return new Vector3((Vector3.Dot(p, _sx) / Reach * 0.5f + 0.5f) * Map, (Vector3.Dot(p, _sy) / Reach * 0.5f + 0.5f) * Map, Vector3.Dot(p, Sun));
    }

    private float Lit(Vector3 p)
    {
        Vector3 q = Lamp(p);
        float lit = 0f;
        for (int j = -1; j <= 1; j++)
            for (int i = -1; i <= 1; i++)
            {
                int x = (int)(q.X + i * 1.5f), y = (int)(q.Y + j * 1.5f);
                lit += x < 0 || y < 0 || x >= Map || y >= Map || _shadow[y * Map + x] < q.Z + 0.015f ? 1f : 0f;
            }
        return lit / 9f;
    }
}
