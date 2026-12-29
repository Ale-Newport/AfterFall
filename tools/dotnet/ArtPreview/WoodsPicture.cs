using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Afterfall.Presentation.Art;

/// <summary>A small software renderer for trees: alpha-tested cards, bark, sun with shadows, sky and a floor.</summary>
internal sealed class WoodsPicture
{
    private readonly int _w, _h;
    private readonly float[] _depth;
    private readonly Vector3[] _colour;
    private readonly byte[][] _leaves;
    private readonly BarkSheet _bark;
    private readonly List<(TreeMesh Mesh, Matrix4x4 Pose, bool Leaves)> _items = new();
    private Matrix4x4 _view;
    private float _near = 0.1f, _scale;
    public static readonly Vector3 Sun = Vector3.Normalize(new Vector3(-0.55f, 0.62f, -0.5f));

    public WoodsPicture(int w, int h, byte[][] leaves, BarkSheet bark)
    {
        _w = w;
        _h = h;
        _leaves = leaves;
        _bark = bark;
        _depth = new float[w * h];
        _colour = new Vector3[w * h];
    }

    /// <summary>What the ground is made of; plain earth without it.</summary>
    public GroundPicture Ground;

    public void Add(TreeModel t, Vector3 at, float yaw, float size)
    {
        Matrix4x4 pose = Matrix4x4.CreateScale(size) * Matrix4x4.CreateRotationY(yaw) * Matrix4x4.CreateTranslation(at);
        _items.Add((t.Bark, pose, false));
        _items.Add((t.Crown, pose, true));
    }

    public byte[] Render(Vector3 eye, Vector3 target, float fov, bool ground = true)
    {
        Vector3 f = Vector3.Normalize(target - eye), r = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, f)), u = Vector3.Cross(f, r);
        _view = new Matrix4x4(r.X, u.X, f.X, 0, r.Y, u.Y, f.Y, 0, r.Z, u.Z, f.Z, 0, -Vector3.Dot(eye, r), -Vector3.Dot(eye, u), -Vector3.Dot(eye, f), 1);
        _scale = _h * 0.5f / MathF.Tan(fov * 0.5f * MathF.PI / 180f);
        Shadows(target);
        for (int i = 0; i < _depth.Length; i++)
        {
            _depth[i] = 1e9f;
            float up = 1f - i / _w / (float)_h;
            _colour[i] = Vector3.Lerp(new Vector3(0.62f, 0.68f, 0.74f), new Vector3(0.3f, 0.45f, 0.7f), up);
        }
        if (ground)
            Parallel.For(0, _h, y =>
            {
                for (int x = 0; x < _w; x++)
                {
                    Vector3 ray = f + r * ((x + 0.5f - _w * 0.5f) / _scale) - u * ((y + 0.5f - _h * 0.5f) / _scale);
                    if (ray.Y > -1e-4f) continue;
                    float t = -eye.Y / ray.Y;
                    if (t > 400f) continue;
                    Vector3 p = eye + ray * t;
                    float n = 0.8f + 0.4f * TextureSynth.Hash01((int)MathF.Floor(p.X * 9f), (int)MathF.Floor(p.Z * 9f), 3);
                    _depth[y * _w + x] = t;
                    if (Ground == null) _colour[y * _w + x] = new Vector3(0.1f, 0.085f, 0.05f) * n * (0.45f + 2.1f * Shadow(p));
                    else
                    {
                        Ground.Sample(p.X, p.Z, t / _scale * MathF.Max(1f, 0.25f * t / eye.Y), out Vector3 albedo, out Vector3 normal, out float hollow);
                        _colour[y * _w + x] = albedo * (new Vector3(2.5f, 2.3f, 1.9f) * (Shadow(p) * MathF.Max(0f, Vector3.Dot(normal, Sun))) + new Vector3(0.42f, 0.5f, 0.62f) * hollow);
                    }
                }
            });
        var tiles = new Action<int, int>[1];
        // Bands of the picture in parallel, every item in each.
        const int bands = 16;
        Parallel.For(0, bands, b =>
        {
            int y0 = _h * b / bands, y1 = _h * (b + 1) / bands;
            foreach ((TreeMesh mesh, Matrix4x4 pose, bool leaves) in _items) Draw(mesh, pose, leaves, y0, y1, eye);
        });
        var image = new byte[_w * _h * 4];
        for (int i = 0; i < _colour.Length; i++)
        {
            float haze = _depth[i] < 1e8f ? 1f - MathF.Exp(-_depth[i] * 0.0035f) : 0f;
            Vector3 c = Vector3.Lerp(_colour[i], new Vector3(0.55f, 0.62f, 0.7f), haze) * 1.25f;
            image[i * 4] = Tone(c.X);
            image[i * 4 + 1] = Tone(c.Y);
            image[i * 4 + 2] = Tone(c.Z);
            image[i * 4 + 3] = 255;
        }
        return image;
    }

    private static byte Tone(float x)
    {
        x = MathF.Max(0f, x);
        x = x * (2.51f * x + 0.03f) / (x * (2.43f * x + 0.59f) + 0.14f);
        return (byte)(255f * MathF.Pow(Math.Clamp(x, 0f, 1f), 1f / 2.2f));
    }

    // ---------------------------------------------------------------- shadows

    private const int Map = 2048;
    private float _reach = 30f;
    private float[] _shadow;
    private Vector3 _middle, _sx, _sy;

    private void Shadows(Vector3 target)
    {
        _middle = new Vector3(target.X, 0f, target.Z);
        _sx = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, Sun));
        _sy = Vector3.Cross(Sun, _sx);
        _shadow = new float[Map * Map];
        Array.Fill(_shadow, -1e9f);
        Parallel.For(0, 16, b =>
        {
            foreach ((TreeMesh mesh, Matrix4x4 pose, bool leaves) in _items)
            {
                List<int> t = mesh.Triangles;
                for (int i = 0; i < t.Count; i += 3)
                {
                    Vector3 a = Lamp(Vector3.Transform(mesh.Points[t[i]], pose)), c = Lamp(Vector3.Transform(mesh.Points[t[i + 1]], pose)), d = Lamp(Vector3.Transform(mesh.Points[t[i + 2]], pose));
                    Raster(a, c, d, Map, Map * b / 16, Map * (b + 1) / 16, (x, y, w0, w1, w2) =>
                    {
                        if (leaves)
                        {
                            Vector3 uv = mesh.Uvs[t[i]] * w0 + mesh.Uvs[t[i + 1]] * w1 + mesh.Uvs[t[i + 2]] * w2;
                            if (uv.Z >= 0f && Leaf(uv.X, uv.Y, 1).W < LeafAtlas.Cutoff) return;
                        }
                        float z = a.Z * w0 + c.Z * w1 + d.Z * w2;
                        if (z > _shadow[y * Map + x]) _shadow[y * Map + x] = z;
                    });
                }
            }
        });
    }

    private Vector3 Lamp(Vector3 p)
    {
        p -= _middle;
        return new Vector3((Vector3.Dot(p, _sx) / _reach * 0.5f + 0.5f) * Map, (Vector3.Dot(p, _sy) / _reach * 0.5f + 0.5f) * Map, Vector3.Dot(p, Sun));
    }

    private float Shadow(Vector3 p)
    {
        Vector3 q = Lamp(p);
        float lit = 0f;
        for (int j = -1; j <= 1; j++)
            for (int i = -1; i <= 1; i++)
            {
                int x = (int)q.X + i * 2, y = (int)q.Y + j * 2;
                lit += x < 0 || y < 0 || x >= Map || y >= Map || _shadow[y * Map + x] < q.Z + 0.12f ? 1f : 0f;
            }
        return lit / 9f;
    }

    private static void Raster(Vector3 a, Vector3 b, Vector3 c, int w, int y0, int y1, Action<int, int, float, float, float> put)
    {
        float area = (b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y);
        if (MathF.Abs(area) < 1e-6f) return;
        int ya = Math.Max(y0, (int)MathF.Floor(MathF.Min(a.Y, MathF.Min(b.Y, c.Y)))), yb = Math.Min(y1 - 1, (int)MathF.Ceiling(MathF.Max(a.Y, MathF.Max(b.Y, c.Y))));
        if (ya > yb) return;
        int xa = Math.Max(0, (int)MathF.Floor(MathF.Min(a.X, MathF.Min(b.X, c.X)))), xb = Math.Min(w - 1, (int)MathF.Ceiling(MathF.Max(a.X, MathF.Max(b.X, c.X))));
        for (int y = ya; y <= yb; y++)
            for (int x = xa; x <= xb; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                float w1 = ((px - a.X) * (c.Y - a.Y) - (c.X - a.X) * (py - a.Y)) / area, w2 = ((b.X - a.X) * (py - a.Y) - (px - a.X) * (b.Y - a.Y)) / area, w0 = 1f - w1 - w2;
                if (w0 < 0f || w1 < 0f || w2 < 0f) continue;
                put(x, y, w0, w1, w2);
            }
    }

    private Vector4 Leaf(float u, float v, int level)
    {
        int w = LeafAtlas.Size >> level, h = LeafAtlas.High >> level;
        byte[] b = _leaves[level];
        Vector4 At(int x, int y)
        {
            int i = (Math.Clamp(y, 0, h - 1) * w + Math.Clamp(x, 0, w - 1)) * 4;
            return new Vector4(b[i] / 255f, b[i + 1] / 127.5f - 1f, b[i + 2] / 127.5f - 1f, b[i + 3] / 255f);
        }
        float px = u * w - 0.5f, py = v * h - 0.5f;
        int x0 = (int)MathF.Floor(px), y0 = (int)MathF.Floor(py);
        return Vector4.Lerp(Vector4.Lerp(At(x0, y0), At(x0 + 1, y0), px - x0), Vector4.Lerp(At(x0, y0 + 1), At(x0 + 1, y0 + 1), px - x0), py - y0);
    }

    private void Draw(TreeMesh mesh, Matrix4x4 pose, bool leaves, int y0, int y1, Vector3 eye)
    {
        List<int> t = mesh.Triangles;
        for (int i = 0; i < t.Count; i += 3)
        {
            int ia = t[i], ib = t[i + 1], ic = t[i + 2];
            Vector3 pa = Vector3.Transform(mesh.Points[ia], pose), pb = Vector3.Transform(mesh.Points[ib], pose), pc = Vector3.Transform(mesh.Points[ic], pose);
            Vector3 va = Vector3.Transform(pa, _view), vb = Vector3.Transform(pb, _view), vc = Vector3.Transform(pc, _view);
            if (va.Z < _near || vb.Z < _near || vc.Z < _near) continue;
            Vector3 Put(Vector3 q) => new Vector3(_w * 0.5f + q.X / q.Z * _scale, _h * 0.5f - q.Y / q.Z * _scale, 1f / q.Z);
            Vector3 a = Put(va), b = Put(vb), c = Put(vc);
            Vector3 face = Vector3.Cross(pb - pa, pc - pa);
            if (!leaves && Vector3.Dot(face, eye - pa) < 0f) continue;
            // Level of the sheet from the size of a texel on the screen.
            float seen = new Vector2(b.X - a.X, b.Y - a.Y).Length(), grown = (pb - pa).Length();
            float across = new Vector2((mesh.Uvs[ib].X - mesh.Uvs[ia].X) * LeafAtlas.Size, (mesh.Uvs[ib].Y - mesh.Uvs[ia].Y) * LeafAtlas.High).Length() / MathF.Max(1e-4f, grown);
            int level = leaves ? Math.Clamp((int)MathF.Log2(MathF.Max(1f, across / (_scale / va.Z))), 0, 6) : 0;
            Vector3 flat = Vector3.Normalize(face);
            Raster(a, b, c, _w, y0, y1, (x, y, w0, w1, w2) =>
            {
                float inv = a.Z * w0 + b.Z * w1 + c.Z * w2, z = 1f / inv;
                int k = y * _w + x;
                if (z >= _depth[k]) return;
                w0 *= a.Z * z;
                w1 *= b.Z * z;
                w2 *= c.Z * z;
                Vector3 uv = mesh.Uvs[ia] * w0 + mesh.Uvs[ib] * w1 + mesh.Uvs[ic] * w2, p = pa * w0 + pb * w1 + pc * w2;
                Vector3 view = Vector3.Normalize(eye - p);
                Vector4 col = mesh.Colours[ia] * w0 + mesh.Colours[ib] * w1 + mesh.Colours[ic] * w2;
                Vector3 n = Vector3.Normalize(Vector3.TransformNormal(mesh.Normals[ia] * w0 + mesh.Normals[ib] * w1 + mesh.Normals[ic] * w2, pose));
                float shade = Shadow(p + n * 0.05f);
                Vector3 sky = Vector3.Lerp(new Vector3(0.16f, 0.14f, 0.1f), new Vector3(0.42f, 0.5f, 0.62f), n.Y * 0.5f + 0.5f);
                Vector3 sun = new Vector3(2.5f, 2.3f, 1.9f) * shade;
                if (leaves && uv.Z < -1.5f)
                {
                    // Neither leaf nor bark: stone, sawn wood, iron.
                    _colour[k] = new Vector3(col.X, col.Y, col.Z) * (sun * Math.Clamp(Vector3.Dot(n, Sun), 0f, 1f) + sky * col.W);
                }
                else if (leaves)
                {
                    bool solid = uv.Z < 0f;
                    Vector4 leaf = solid ? new Vector4(0.6f, 0f, 0f, 9f) : Leaf(uv.X, uv.Y, level);
                    float edge = Math.Clamp(MathF.Abs(Vector3.Dot(flat, view)) * 3f - 0.15f, 0f, 1f);
                    if (!solid && leaf.W * edge < LeafAtlas.Cutoff) return;
                    Vector3 cross = Vector3.Normalize(Vector3.Cross(n, new Vector3(0.12f, 1f, 0.07f)));
                    n = Vector3.Normalize(n + (cross * leaf.Y + Vector3.Cross(cross, n) * leaf.Z) * 0.75f);
                    float facing = Vector3.Dot(n, Sun), front = Math.Clamp(facing * 0.8f + 0.2f, 0f, 1f);
                    float behind = MathF.Pow(Math.Clamp(-Vector3.Dot(view, Vector3.Normalize(Sun + n * 0.35f)), 0f, 1f), 3f) * 0.9f + Math.Clamp(-facing, 0f, 1f) * 0.22f;
                    Vector3 lit = sun * (new Vector3(front * (0.55f + 0.45f * col.W)) + new Vector3(0.95f, 1.15f, 0.45f) * behind * col.W) + sky * col.W;
                    _colour[k] = new Vector3(col.X, col.Y, col.Z) * leaf.X * 1.6f * lit;
                }
                else
                {
                    Vector3 along = Vector3.Normalize(Vector3.UnitY - n * n.Y), aside = Vector3.Cross(n, along);
                    _bark.Sample((int)MathF.Round(uv.Z), uv.X, uv.Y, seen / MathF.Max(0.001f, (pb - pa).Length()), out Vector3 albedo, out Vector2 slope);
                    n = Vector3.Normalize(n + aside * slope.X + along * slope.Y);
                    _colour[k] = albedo * new Vector3(col.X, col.Y, col.Z) * (sun * Math.Clamp(Vector3.Dot(n, Sun), 0f, 1f) + sky * col.W);
                }
                _depth[k] = z;
            });
        }
    }
}
