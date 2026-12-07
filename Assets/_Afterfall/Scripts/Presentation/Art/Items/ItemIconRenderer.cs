using System;
using System.Collections.Generic;
using Afterfall.Domain.Items;

namespace Afterfall.Presentation.Art.Items
{
    /// <summary>
    /// Renders an inventory icon from an item's 3D model, in the house style of the hand-drawn icons
    /// (<see cref="ItemIconArt"/>): a 3/4 view lit from the top left, a dark outline and a soft drop shadow.
    /// A small software rasteriser (orthographic, supersampled, per-pixel lighting with a sheen per surface;
    /// glass is drawn see-through over the rest) so icons need no Unity camera and render the same in the
    /// headless preview tool.
    /// </summary>
    public static class ItemIconRenderer
    {
        private const int Supersample = 3;

        /// <summary>Share of the icon the model's longest side fills (the outline and shadow need the margin).</summary>
        private const float Fill = 0.76f;

        private static readonly P3 Light = new P3(-0.45f, 0.75f, 0.55f).Normalized(P3.Up);
        private static readonly P3 Half = (Light + new P3(0f, 0f, 1f)).Normalized(P3.Up);

        public static IconCanvas Render(ItemModel model, int size = ItemIconArt.DefaultSize)
        {
            var canvas = new IconCanvas(size);
            Draw(canvas, model);
            canvas.Outline(2.2f, ItemIconArt.Ink.WithAlpha(0.92f));
            canvas.Shadow(1.2f, 2.6f, 4.5f, new Rgba(0f, 0f, 0f, 0.5f));
            return canvas;
        }

        /// <summary>
        /// The inventory icon of an item: its hand drawing when it has one, else a render of its kit model,
        /// else its category symbol (<see cref="ItemIconArt"/>). Thread-safe (the HUD warms icons up in the background).
        /// </summary>
        public static IconCanvas IconFor(ItemDefinition def, int size = ItemIconArt.DefaultSize)
        {
            if (!ItemIconArt.HasDrawing(def.Id) && def.Art != null && ItemShapes.Has(def.Art.Shape))
            {
                ItemModel model = ItemShapes.Build(def);
                if (!model.Fallback) return Render(model, size);
            }
            return ItemIconArt.Render(def.Id, def.Category.ToString(), def.Color, size);
        }

        /// <summary>The view of each pose: a rotation into view space (camera on +Z) and a turn of the picture.</summary>
        public static void ViewOf(ItemPose pose, out Xf view, out float spinDeg)
        {
            switch (pose)
            {
                case ItemPose.Handled:
                    view = Xf.RotX(14f) * Xf.RotY(-16f);
                    spinDeg = 42f;
                    break;
                case ItemPose.Flat:
                    view = Xf.RotX(56f) * Xf.RotY(-24f);
                    spinDeg = 0f;
                    break;
                case ItemPose.Garment:
                    view = Xf.RotX(10f) * Xf.RotY(-14f);
                    spinDeg = 0f;
                    break;
                default:
                    view = Xf.RotX(22f) * Xf.RotY(-32f);
                    spinDeg = 0f;
                    break;
            }
        }

        private struct Sv
        {
            public float X, Y, Z;
            public P3 N;
            public Rgba C;
        }

        private static void Draw(IconCanvas canvas, ItemModel model)
        {
            ItemMesh mesh = model.Mesh;
            if (mesh == null || mesh.VertexCount == 0) return;
            ViewOf(model.Pose, out Xf view, out float spinDeg);
            if (!float.IsNaN(model.IconSpin)) spinDeg = model.IconSpin;
            if (model.IconRoll != 0f) view = view * Xf.RotX(model.IconRoll);
            Xf spin = Xf.RotZ(spinDeg);
            Xf full = spin * view;

            int n = mesh.VertexCount;
            var sv = new Sv[n];
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            for (int i = 0; i < n; i++)
            {
                P3 p = full.Point(mesh.Positions[i]);
                sv[i] = new Sv { X = p.X, Y = p.Y, Z = p.Z, N = view.Normal(mesh.Normals[i]), C = mesh.Colors[i] };
                // Lighting is fixed to the view before the picture turns, so a diagonal tool is still lit from the top left.
                minX = Math.Min(minX, p.X);
                maxX = Math.Max(maxX, p.X);
                minY = Math.Min(minY, p.Y);
                maxY = Math.Max(maxY, p.Y);
            }
            int N = canvas.Size * Supersample;
            float extent = Math.Max(1e-4f, Math.Max(maxX - minX, maxY - minY));
            float scale = N * Fill / extent;
            float cx = (minX + maxX) * 0.5f, cy = (minY + maxY) * 0.5f;
            for (int i = 0; i < n; i++)
            {
                sv[i].X = N * 0.5f + (sv[i].X - cx) * scale;
                sv[i].Y = N * 0.47f - (sv[i].Y - cy) * scale;
            }

            var depth = new float[N * N];
            var color = new float[N * N * 4];
            for (int i = 0; i < depth.Length; i++) depth[i] = float.MinValue;

            foreach (KeyValuePair<ItemSurface, List<int>> g in mesh.Triangles)
            {
                if (g.Key == ItemSurface.Glass) continue;
                Raster(sv, g.Value, g.Key, N, depth, color, false);
            }
            if (mesh.Triangles.TryGetValue(ItemSurface.Glass, out List<int> glass)) Raster(sv, glass, ItemSurface.Glass, N, depth, color, true);

            // Downsample into the canvas (premultiplied, like IconCanvas).
            int S = Supersample, size = canvas.Size;
            float inv = 1f / (S * S);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float r = 0f, gg = 0f, b = 0f, a = 0f;
                    for (int sy = 0; sy < S; sy++)
                        for (int sx = 0; sx < S; sx++)
                        {
                            int o = ((y * S + sy) * N + x * S + sx) * 4;
                            r += color[o];
                            gg += color[o + 1];
                            b += color[o + 2];
                            a += color[o + 3];
                        }
                    int d = (y * size + x) * 4;
                    canvas.Px[d] = r * inv;
                    canvas.Px[d + 1] = gg * inv;
                    canvas.Px[d + 2] = b * inv;
                    canvas.Px[d + 3] = a * inv;
                }
        }

        private static void Raster(Sv[] v, List<int> tris, ItemSurface surface, int N, float[] depth, float[] color, bool blend)
        {
            Sheen(surface, out float spec, out float power, out float alpha);
            for (int t = 0; t < tris.Count; t += 3)
            {
                Sv a = v[tris[t]], b = v[tris[t + 1]], c = v[tris[t + 2]];
                float area = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
                if (Math.Abs(area) < 1e-8f) continue;
                int x0 = Math.Max(0, (int)Math.Floor(Math.Min(a.X, Math.Min(b.X, c.X))));
                int x1 = Math.Min(N - 1, (int)Math.Ceiling(Math.Max(a.X, Math.Max(b.X, c.X))));
                int y0 = Math.Max(0, (int)Math.Floor(Math.Min(a.Y, Math.Min(b.Y, c.Y))));
                int y1 = Math.Min(N - 1, (int)Math.Ceiling(Math.Max(a.Y, Math.Max(b.Y, c.Y))));
                float invArea = 1f / area;
                for (int y = y0; y <= y1; y++)
                {
                    float py = y + 0.5f;
                    for (int x = x0; x <= x1; x++)
                    {
                        float px = x + 0.5f;
                        float w0 = ((b.X - px) * (c.Y - py) - (b.Y - py) * (c.X - px)) * invArea;
                        float w1 = ((c.X - px) * (a.Y - py) - (c.Y - py) * (a.X - px)) * invArea;
                        float w2 = 1f - w0 - w1;
                        if (w0 < -1e-5f || w1 < -1e-5f || w2 < -1e-5f) continue;
                        float z = a.Z * w0 + b.Z * w1 + c.Z * w2;
                        int idx = y * N + x;
                        if (z <= depth[idx]) continue;
                        P3 nrm = (a.N * w0 + b.N * w1 + c.N * w2).Normalized(new P3(0f, 0f, 1f));
                        if (nrm.Z < 0f) nrm = -nrm; // seen from behind (open shapes): light the side we see
                        Rgba col = new Rgba(a.C.R * w0 + b.C.R * w1 + c.C.R * w2, a.C.G * w0 + b.C.G * w1 + c.C.G * w2, a.C.B * w0 + b.C.B * w1 + c.C.B * w2);
                        float diffuse = Math.Max(0f, P3.Dot(nrm, Light));
                        float k = 0.4f + 0.62f * diffuse + 0.12f * (1f - nrm.Z) * nrm.Y; // fill from above on the sides
                        float s = spec > 0f ? spec * MathF.Pow(Math.Max(0f, P3.Dot(nrm, Half)), power) : 0f;
                        float r = Clamp01(col.R * k + s), g = Clamp01(col.G * k + s), bl = Clamp01(col.B * k + s);
                        int o = idx * 4;
                        if (blend)
                        {
                            float ga = alpha + s * 0.6f;
                            ga = Clamp01(ga);
                            color[o] = color[o] * (1f - ga) + r * ga;
                            color[o + 1] = color[o + 1] * (1f - ga) + g * ga;
                            color[o + 2] = color[o + 2] * (1f - ga) + bl * ga;
                            color[o + 3] = color[o + 3] + (1f - color[o + 3]) * ga;
                        }
                        else
                        {
                            depth[idx] = z;
                            color[o] = r;
                            color[o + 1] = g;
                            color[o + 2] = bl;
                            color[o + 3] = 1f;
                        }
                    }
                }
            }
        }

        private static void Sheen(ItemSurface s, out float spec, out float power, out float alpha)
        {
            alpha = 1f;
            switch (s)
            {
                case ItemSurface.Metal: spec = 0.5f; power = 36f; break;
                case ItemSurface.Plain: spec = 0.28f; power = 28f; break;
                case ItemSurface.Painted: spec = 0.22f; power = 22f; break;
                case ItemSurface.Glass: spec = 0.7f; power = 60f; alpha = 0.5f; break;
                case ItemSurface.Liquid: spec = 0.35f; power = 48f; break;
                case ItemSurface.Rubber: spec = 0.08f; power = 10f; break;
                case ItemSurface.Leather: spec = 0.12f; power = 14f; break;
                default: spec = 0f; power = 1f; break;
            }
        }

        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
