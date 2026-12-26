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

        /// <summary>One mark on a vehicle, in its own frame.</summary>
        public struct DentMark
        {
            public Vector3 At, Way;
            public float Depth, Radius;
        }

        /// <summary>Metres behind a mark that are still pushed: the skin with what is fixed to it, not the far side of the car.</summary>
        private const float DentSkin = 0.12f, DentThrough = 0.45f;

        /// <summary>The longest edge a bent panel keeps near a mark, and how often its edges are halved at most.</summary>
        private const float DentEdge = 0.1f;
        private const int DentCuts = 4;

        /// <summary>
        /// The marks of a vehicle, ready to bend its panels. What lies over another panel (a door over its opening) takes only a
        /// <paramref name="share"/> of their depth, or the one below shows through where the two are cut differently.
        /// </summary>
        public static DentMark[] MarksOf(VehicleState v, VehicleDefinition def, float share = 1f)
        {
            var marks = new DentMark[v.Dents.Count];
            for (int i = 0; i < marks.Length; i++)
            {
                Afterfall.Core.Vec3 at = DentRules.At(v.Dents[i]), way = DentRules.Inward(at, def);
                float depth = DentRules.Depth(v.Dents[i]);
                marks[i] = new DentMark { At = new Vector3(at.X, at.Y, at.Z), Way = new Vector3(way.X, way.Y, way.Z), Depth = depth * share, Radius = 0.3f + depth * 1.8f };
            }
            return marks;
        }

        /// <summary>
        /// How far the marks push a point of the vehicle, and how much of the paint is off there. The same all through the skin: what
        /// lies on a panel or just behind it goes in with it.
        /// </summary>
        public static Vector3 DentPush(DentMark[] marks, Vector3 p, out float bare)
        {
            Vector3 push = Vector3.zero;
            bare = 0f;
            foreach (DentMark m in marks)
            {
                float k = Reach(m, p);
                if (k <= 0f) continue;
                k *= k;
                // Metal does not give evenly.
                float across = p.x * m.Way.z - p.z * m.Way.x;
                float give = 0.65f + 0.7f * Mathf.PerlinNoise(across * 6f + m.At.x * 17f + 40f, p.y * 6f + m.At.z * 13f + 40f);
                push += m.Way * (m.Depth * k * give);
                bare = Mathf.Max(bare, k * Mathf.Clamp01(m.Depth * 4f) * 0.7f);
            }
            return push;
        }

        /// <summary>1 in the middle of a mark, 0 where it ends.</summary>
        private static float Reach(DentMark m, Vector3 p)
        {
            Vector3 d = p - m.At;
            float deep = Vector3.Dot(d, m.Way);
            if (deep >= DentThrough) return 0f;
            float k = 1f - (d.sqrMagnitude - deep * deep) / (m.Radius * m.Radius);
            return deep > DentSkin ? k * (1f - (deep - DentSkin) / (DentThrough - DentSkin)) : k;
        }

        /// <summary>
        /// A copy of a vehicle's panel with its marks pushed in, or null when none reaches it. <paramref name="offset"/> is where the
        /// panel's origin is in the vehicle's frame. The paint is off where the metal bent.
        /// </summary>
        public static Mesh Dented(Mesh whole, Vector3 offset, DentMark[] marks, bool painted)
        {
            Bounds reach = whole.bounds;
            reach.center += offset;
            bool near = false;
            foreach (DentMark m in marks) near |= reach.SqrDistance(m.At) < m.Radius * m.Radius;
            if (!near) return null;
            var at = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color>();
            var faces = new List<int>();
            whole.GetVertices(at);
            whole.GetNormals(normals);
            whole.GetColors(colors);
            whole.GetTriangles(faces, 0);
            // A flat panel is a few large faces: it needs more of them where it bends.
            for (int i = 0; i < DentCuts; i++)
                if (!Refine(at, normals, colors, ref faces, offset, marks)) break;
            var moved = new bool[at.Count];
            bool any = false;
            var metal = new Color(0.12f, 0.115f, 0.11f, 0.8f);
            for (int i = 0; i < moved.Length; i++)
            {
                Vector3 push = DentPush(marks, at[i] + offset, out float bare);
                if (push.sqrMagnitude < 1e-7f) continue;
                at[i] += push;
                if (painted) colors[i] = Color.Lerp(colors[i], metal, bare);
                moved[i] = any = true;
            }
            if (!any) return null;
            var mesh = new Mesh { name = whole.name + " dented", indexFormat = at.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.SetVertices(at);
            mesh.SetColors(colors);
            mesh.SetTriangles(faces, 0, true);
            mesh.RecalculateNormals();
            // Everything that did not move keeps the shading it was built with.
            Vector3[] bent = mesh.normals;
            for (int i = 0; i < bent.Length; i++)
                if (moved[i]) normals[i] = bent[i];
            mesh.SetNormals(normals);
            return mesh;
        }

        /// <summary>
        /// Halves the long edges near the marks. Whether an edge is halved depends on its two ends alone, so the faces on both sides
        /// of it agree and no gap opens. False when there was nothing to halve.
        /// </summary>
        private static bool Refine(List<Vector3> at, List<Vector3> normals, List<Color> colors, ref List<int> faces, Vector3 offset, DentMark[] marks)
        {
            var halves = new Dictionary<long, int>();
            int Half(int a, int b)
            {
                long key = a < b ? (long)a << 32 | (uint)b : (long)b << 32 | (uint)a;
                if (halves.TryGetValue(key, out int half)) return half;
                half = -1;
                Vector3 p = at[a], q = at[b];
                if ((p - q).sqrMagnitude > DentEdge * DentEdge)
                    foreach (DentMark m in marks)
                    {
                        // The nearest point of the edge to the line the mark was pushed along.
                        Vector3 along = q - p, to = m.At - offset - p;
                        along -= m.Way * Vector3.Dot(along, m.Way);
                        to -= m.Way * Vector3.Dot(to, m.Way);
                        float t = along.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector3.Dot(to, along) / along.sqrMagnitude) : 0.5f;
                        if (Reach(m, Vector3.Lerp(p, q, t) + offset) <= 0f) continue;
                        half = at.Count;
                        at.Add((p + q) * 0.5f);
                        normals.Add((normals[a] + normals[b]).normalized);
                        colors.Add((colors[a] + colors[b]) * 0.5f);
                        break;
                    }
                return halves[key] = half;
            }
            var next = new List<int>(faces.Count * 2);
            void Face(int a, int b, int c)
            {
                next.Add(a);
                next.Add(b);
                next.Add(c);
            }
            bool cut = false;
            for (int i = 0; i < faces.Count; i += 3)
            {
                int a = faces[i], b = faces[i + 1], c = faces[i + 2], ab = Half(a, b), bc = Half(b, c), ca = Half(c, a);
                int count = (ab >= 0 ? 1 : 0) + (bc >= 0 ? 1 : 0) + (ca >= 0 ? 1 : 0);
                cut |= count > 0;
                if (count == 0) Face(a, b, c);
                else if (count == 3)
                {
                    Face(a, ab, ca);
                    Face(ab, b, bc);
                    Face(ca, bc, c);
                    Face(ab, bc, ca);
                }
                else
                {
                    // Turned so that the first edge is halved, and with two of them the third is not.
                    while (ab < 0 || (count == 2 && ca >= 0))
                    {
                        (a, b, c) = (b, c, a);
                        (ab, bc, ca) = (bc, ca, ab);
                    }
                    if (count == 1)
                    {
                        Face(a, ab, c);
                        Face(ab, b, c);
                    }
                    else
                    {
                        Face(ab, b, bc);
                        Face(a, ab, bc);
                        Face(a, bc, c);
                    }
                }
            }
            faces = next;
            return cut;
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
                    float wide = Hash(6, new Vector3(at[i], half, 4f));
                    if (wide < 0.2f) continue; // a clean gap
                    float from = half * 0.5f, to = from + 0.25f + 0.45f * wide, tip = Mathf.Lerp(from, to, 0.1f + 0.8f * Hash(7, new Vector3(at[i], half, 1f)));
                    if (to > 1f) to = 1f;
                    Vector3 L(float t) => Vector3.Lerp(low[at[i]], low[at[i + 1]], t);
                    Vector3 H(float t) => Vector3.Lerp(high[at[i]], high[at[i + 1]], t);
                    float up = Hash(8, new Vector3(at[i], half, 2f)), down = Hash(9, new Vector3(at[i], half, 3f));
                    // Mostly stumps, now and then a long splinter.
                    up = 0.04f + 0.55f * up * up;
                    down = 0.34f * down * down;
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
            var m = new MeshBuilder { Color = new Color(0.5f, 0.54f, 0.56f, 1f) };
            void Line(Vector2 a, Vector2 b, float width)
            {
                a = new Vector2(Mathf.Clamp(a.x, -0.58f, 0.58f), Mathf.Clamp01(a.y));
                b = new Vector2(Mathf.Clamp(b.x, -0.58f, 0.58f), Mathf.Clamp01(b.y));
                Vector3 p = On(a.x, a.y) + normal * 0.012f, q = On(b.x, b.y) + normal * 0.012f;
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
                        Line(p, q, Mathf.Lerp(0.01f, 0.005f, s / 3f));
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
