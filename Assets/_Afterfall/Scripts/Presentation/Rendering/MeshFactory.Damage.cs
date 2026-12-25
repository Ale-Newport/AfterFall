using System.Collections.Generic;
using Afterfall.Domain.Vehicles;
using UnityEngine;

namespace Afterfall.Presentation
{
    // What crashes and break-ins leave on a vehicle: dents, broken glass, cracks; and the lenses that light up on it.
    public static partial class MeshFactory
    {
        private static readonly Dictionary<Mesh, Mesh> Shattered = new Dictionary<Mesh, Mesh>();

        /// <summary>The front of a car's bodywork (both models), where its lenses are.</summary>
        internal const float CarNose = 2.25f;

        /// <summary>
        /// A copy of a vehicle's panel with its marks pushed in, or null when none reaches it. <paramref name="offset"/> is where the
        /// panel's origin is in the vehicle's frame. The paint is off where the metal bent.
        /// </summary>
        public static Mesh Dented(Mesh whole, Vector3 offset, VehicleState v, VehicleDefinition def, bool painted)
        {
            Bounds reach = whole.bounds;
            reach.center += offset;
            reach.Expand(0.8f);
            bool near = false;
            foreach (int dent in v.Dents) near |= reach.Contains(DentAt(dent));
            if (!near) return null;
            Vector3[] was = whole.vertices, now = whole.vertices;
            Color[] colors = whole.colors;
            var moved = new bool[was.Length];
            bool any = false;
            var bare = new Color(0.12f, 0.115f, 0.11f, 0.8f);
            foreach (int dent in v.Dents)
            {
                Vector3 at = DentAt(dent);
                Afterfall.Core.Vec3 way = DentRules.Inward(DentRules.At(dent), def);
                var inward = new Vector3(way.X, way.Y, way.Z);
                float depth = DentRules.Depth(dent), radius = 0.28f + depth * 1.8f, square = radius * radius;
                for (int i = 0; i < was.Length; i++)
                {
                    Vector3 p = was[i] + offset;
                    float far = (p - at).sqrMagnitude;
                    if (far >= square) continue;
                    float k = 1f - far / square;
                    k *= k;
                    // Metal does not give evenly.
                    float give = 0.75f + 0.5f * Hash(dent, new Vector3(Mathf.Round(p.x * 50f), Mathf.Round(p.y * 50f), Mathf.Round(p.z * 50f)));
                    now[i] += inward * (depth * k * give);
                    if (painted && colors.Length > i) colors[i] = Color.Lerp(colors[i], bare, k * Mathf.Clamp01(depth * 4f) * 0.7f);
                    moved[i] = any = true;
                }
            }
            if (!any) return null;
            Mesh mesh = Object.Instantiate(whole);
            mesh.name = whole.name + " dented";
            Vector3[] normals = whole.normals;
            mesh.vertices = now;
            if (painted) mesh.colors = colors;
            mesh.RecalculateNormals();
            // Everything that did not move keeps the shading it was built with.
            Vector3[] bent = mesh.normals;
            for (int i = 0; i < bent.Length; i++)
                if (moved[i]) normals[i] = bent[i];
            mesh.normals = normals;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Vector3 DentAt(int dent)
        {
            Afterfall.Core.Vec3 p = DentRules.At(dent);
            return new Vector3(p.X, p.Y, p.Z);
        }

        /// <summary>What is left of a side window in its frame: teeth along the sill, a few hanging from the top.</summary>
        public static Mesh Shards(Mesh window)
        {
            if (Shattered.TryGetValue(window, out Mesh shards) && shards != null) return shards;
            // The pane is a strip along the car: its lower and upper edge, station by station.
            var low = new SortedDictionary<int, Vector3>();
            var high = new SortedDictionary<int, Vector3>();
            foreach (Vector3 p in window.vertices)
            {
                int z = Mathf.RoundToInt(p.z * 100f);
                if (!low.TryGetValue(z, out Vector3 l) || p.y < l.y) low[z] = p;
                if (!high.TryGetValue(z, out Vector3 h) || p.y > h.y) high[z] = p;
            }
            var m = new MeshBuilder { Color = new Color(1.5f, 1.55f, 1.55f, 1f) };
            var at = new List<int>(low.Keys);
            for (int i = 0; i + 1 < at.Count; i++)
                for (int half = 0; half < 2; half++)
                {
                    float from = half * 0.5f, to = from + 0.5f, tip = from + 0.1f + 0.3f * Hash(7, new Vector3(at[i], half, 1f));
                    Vector3 L(float t) => Vector3.Lerp(low[at[i]], low[at[i + 1]], t);
                    Vector3 H(float t) => Vector3.Lerp(high[at[i]], high[at[i + 1]], t);
                    float up = 0.08f + 0.45f * Hash(8, new Vector3(at[i], half, 2f)), down = 0.22f * Hash(9, new Vector3(at[i], half, 3f));
                    Tooth(m, L(from), L(to), Vector3.Lerp(L(tip), H(tip), up));
                    if (down > 0.06f) Tooth(m, H(from), H(to), Vector3.Lerp(H(tip), L(tip), down));
                }
            return Shattered[window] = m.Build("window shards");
        }

        /// <summary>A splinter, seen from both sides.</summary>
        private static void Tooth(MeshBuilder m, Vector3 a, Vector3 b, Vector3 tip)
        {
            m.Tri(a, b, tip);
            m.Tri(b, a, tip);
        }

        /// <summary>Cracks over a car's windscreen: a star where something hit it, or two and rings all over.</summary>
        public static Mesh WindscreenCracks(bool pickup, bool crazed) => Cached($"windscreen cracks:{pickup}:{crazed}", () =>
        {
            CarWindows(pickup, out float top, out _, out _);
            // The windscreen slopes from the scuttle to the roof and is flat across.
            float back = top + 0.03f, front = 0.92f;
            Vector3 On(float x, float up)
            {
                float z = Mathf.Lerp(front, back, up);
                var sec = new Vector2[18];
                CarSection(z, pickup, 1.4f, -1.4f, sec);
                return new Vector3(x, sec[8].y, z);
            }
            Vector3 slope = (On(0f, 1f) - On(0f, 0f)).normalized, normal = Vector3.Cross(slope, Vector3.right).normalized;
            if (normal.y < 0f) normal = -normal;
            var m = new MeshBuilder { Color = new Color(1.7f, 1.75f, 1.75f, 1f) };
            void Line(Vector2 a, Vector2 b, float width)
            {
                a = new Vector2(Mathf.Clamp(a.x, -0.58f, 0.58f), Mathf.Clamp01(a.y));
                b = new Vector2(Mathf.Clamp(b.x, -0.58f, 0.58f), Mathf.Clamp01(b.y));
                Vector3 p = On(a.x, a.y) + normal * 0.006f, q = On(b.x, b.y) + normal * 0.006f;
                if ((q - p).sqrMagnitude < 1e-5f) return;
                Vector3 side = Vector3.Cross(normal, (q - p).normalized) * width * 0.5f;
                int o = m.VertexCount;
                m.Vertex(p - side, normal);
                m.Vertex(p + side, normal);
                m.Vertex(q + side * 0.6f, normal);
                m.Vertex(q - side * 0.6f, normal);
                m.Triangle(o, o + 1, o + 2);
                m.Triangle(o, o + 2, o + 3);
                m.Triangle(o, o + 2, o + 1);
                m.Triangle(o, o + 3, o + 2);
            }
            void Star(Vector2 centre, float size, int rays, int seed)
            {
                var ends = new Vector2[rays, 4];
                for (int r = 0; r < rays; r++)
                {
                    float a = (r + 0.35f * Hash(seed, new Vector3(r, 1f, 0f))) * 2f * Mathf.PI / rays, length = size * (0.5f + 0.8f * Hash(seed, new Vector3(r, 2f, 0f)));
                    Vector2 p = centre;
                    for (int s = 0; s < 4; s++)
                    {
                        float bend = a + (Hash(seed, new Vector3(r, s, 3f)) - 0.5f) * 0.6f;
                        // Across in metres, up in shares of a windscreen that is 60 cm high.
                        Vector2 q = p + new Vector2(Mathf.Cos(bend), Mathf.Sin(bend) / 0.6f) * (length / 4f);
                        Line(p, q, Mathf.Lerp(0.009f, 0.004f, s / 3f));
                        ends[r, s] = p = q;
                    }
                }
                for (int ring = 0; ring < 2; ring++)
                    for (int r = 0; r < rays; r++)
                        if (Hash(seed, new Vector3(r, ring, 5f)) > 0.25f) Line(ends[r, ring], ends[(r + 1) % rays, ring], 0.005f);
            }
            Star(new Vector2(-0.18f, 0.45f), 0.34f, 11, 31);
            if (crazed)
            {
                Star(new Vector2(0.3f, 0.6f), 0.42f, 13, 47);
                Star(new Vector2(-0.42f, 0.2f), 0.3f, 9, 59);
            }
            return m.Build("windscreen cracks");
        });

        /// <summary>The face of a headlamp, lit or smashed.</summary>
        public static Mesh HeadLens => Cached("head lens", () =>
        {
            var m = new MeshBuilder();
            m.Cylinder(Vector3.zero, Vector3.forward * 0.01f, 0.084f, 0.078f, 14);
            return m.Build("head lens");
        });
    }
}
