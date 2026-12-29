using System.Collections.Generic;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The trunk of a character model with its clothes on, measured once per model in the space of its gear (metres, the chest at
    /// the origin, facing +Z): what straps and bags are laid against.
    /// </summary>
    internal sealed class TorsoShape
    {
        /// <summary>A strap pulled tight: points along the cloth, each with the way the cloth faces there.</summary>
        public sealed class Band
        {
            public readonly List<Vector3> Points = new List<Vector3>();
            public readonly List<Vector3> Normals = new List<Vector3>();
        }

        private struct Cut
        {
            public Vector2 At;
            public Vector3 Normal;
        }

        private const float Step = 0.02f;
        private static readonly Dictionary<string, TorsoShape> Known = new Dictionary<string, TorsoShape>();
        private static readonly string[] Trunk = { "pelvis", "spine_", "clavicle_", "thigh_" };

        /// <summary>
        /// The shoulder beside the neck, where a collar and the straps of overalls lie, follows the neck more than any other bone:
        /// it belongs to the trunk as long as the trunk has this much of it.
        /// </summary>
        private const float NeckShare = 0.3f;

        /// <summary>How far a strap leans to its side with the cloth under it, at most: the edge of a lapel does not turn it over.</summary>
        private const float MostAside = 0.35f;

        // The corners of the triangles, three and three.
        private readonly List<Vector3> _corners = new List<Vector3>();

        /// <summary>The character model it was measured on.</summary>
        public string Model { get; private set; }

        /// <summary>How far from the middle a strap runs over the shoulder, and how high the shoulder is there.</summary>
        public float StrapX { get; private set; }

        public float ShoulderY { get; private set; }

        /// <summary>The trunk of a model on which <paramref name="gear"/> hangs from <paramref name="chest"/>.</summary>
        public static TorsoShape Of(string model, Transform gear, Transform chest, List<Renderer> parts)
        {
            if (Known.TryGetValue(model, out TorsoShape known)) return known;
            var t = new TorsoShape { Model = model };
            float shoulder = 0f;
            foreach (Renderer part in parts)
            {
                if (!(part is SkinnedMeshRenderer s) || s.sharedMesh == null || !s.sharedMesh.isReadable) continue;
                if (s.name.EndsWith("_lod1", System.StringComparison.Ordinal) || s.name.EndsWith("_hair", System.StringComparison.Ordinal)) continue;
                Transform[] bones = s.bones;
                int at = System.Array.IndexOf(bones, chest);
                if (at < 0) continue;
                var trunk = new bool[bones.Length];
                int neck = System.Array.FindIndex(bones, b => b.name.StartsWith("neck_", System.StringComparison.Ordinal));
                for (int i = 0; i < bones.Length; i++)
                {
                    trunk[i] = System.Array.Exists(Trunk, n => bones[i].name.StartsWith(n, System.StringComparison.Ordinal));
                    if (bones[i].name == "upperarm_r") shoulder = Mathf.Abs(gear.InverseTransformPoint(chest.TransformPoint(Bound(s, at, i))).x);
                }
                // As the model was bound, whatever pose it is in now.
                Matrix4x4 to = gear.worldToLocalMatrix * chest.localToWorldMatrix * s.sharedMesh.bindposes[at];
                Vector3[] vertices = s.sharedMesh.vertices;
                BoneWeight[] weights = s.sharedMesh.boneWeights;
                int[] triangles = s.sharedMesh.triangles;
                var on = new bool[vertices.Length];
                for (int i = 0; i < on.Length; i++)
                {
                    BoneWeight w = weights[i];
                    on[i] = trunk[w.boneIndex0] || (w.boneIndex0 == neck
                        && (trunk[w.boneIndex1] ? w.weight1 : 0f) + (trunk[w.boneIndex2] ? w.weight2 : 0f) + (trunk[w.boneIndex3] ? w.weight3 : 0f) >= NeckShare);
                }
                for (int i = 0; i + 2 < triangles.Length; i += 3)
                {
                    if (!on[triangles[i]] || !on[triangles[i + 1]] || !on[triangles[i + 2]]) continue;
                    for (int k = 0; k < 3; k++) t._corners.Add(to.MultiplyPoint3x4(vertices[triangles[i + k]]));
                }
            }
            t.StrapX = shoulder * 0.56f;
            t.ShoulderY = t.Reach(Vector3.up, p => Mathf.Abs(Mathf.Abs(p.x) - t.StrapX) < 0.012f, 0.44f);
            Known[model] = t;
            return t;
        }

        /// <summary>Where a bone was bound, seen from the chest's own bone.</summary>
        private static Vector3 Bound(SkinnedMeshRenderer s, int chest, int bone) => (s.sharedMesh.bindposes[chest] * s.sharedMesh.bindposes[bone].inverse).MultiplyPoint3x4(Vector3.zero);

        /// <summary>How far the trunk reaches in a direction, among the corners that <paramref name="where"/> takes.</summary>
        public float Reach(Vector3 way, System.Predicate<Vector3> where, float otherwise)
        {
            float far = float.MinValue;
            foreach (Vector3 p in _corners)
                if (where(p)) far = Mathf.Max(far, Vector3.Dot(p, way));
            return far > float.MinValue ? far : otherwise;
        }

        /// <summary>The back at a place seen from behind: its Z there, or null beside the trunk.</summary>
        public float? BackAt(float x, float y)
        {
            float? back = null;
            for (int i = 0; i < _corners.Count; i += 3)
            {
                Vector3 a = _corners[i], b = _corners[i + 1], c = _corners[i + 2];
                float d = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y);
                if (Mathf.Abs(d) < 1e-9f) continue;
                float u = ((b.y - c.y) * (x - c.x) + (c.x - b.x) * (y - c.y)) / d, v = ((c.y - a.y) * (x - c.x) + (a.x - c.x) * (y - c.y)) / d;
                if (u < 0f || v < 0f || u + v > 1f) continue;
                float z = a.z * u + b.z * v + c.z * (1f - u - v);
                if (back == null || z < back) back = z;
            }
            return back;
        }

        /// <summary>
        /// A strap round the trunk through two places (X and Y), pulled tight: the outline of the cut through them that runs front
        /// to back, with its hollows bridged. It starts behind the first place and comes over it to the front. It lies on the
        /// highest there is under its whole width (<paramref name="half"/> of it to either side), such as the strap of the overalls.
        /// </summary>
        public Band Round(Vector2 top, Vector2 low, float half)
        {
            Vector2 along = (low - top).normalized;
            float length = (low - top).magnitude;
            return Taut(p => Vector2.Dot(new Vector2(p.x, p.y) - top, new Vector2(-along.y, along.x)), p => new Vector2(-Vector2.Dot(new Vector2(p.x, p.y) - top, along), p.z),
                q => new Vector3(top.x - along.x * q.x, top.y - along.y * q.x, q.y), q => q.x > -length - 0.02f, half);
        }

        /// <summary>A strap level across the front from one X to another, pulled tight.</summary>
        public Band Across(float y, float from, float to, float half)
        {
            Band whole = Taut(p => p.y - y, p => new Vector2(p.x, p.z), q => new Vector3(q.x, y, q.y), null, half), part = new Band();
            for (int i = 0; i < whole.Points.Count; i++)
                if (whole.Points[i].z > 0f && whole.Points[i].x >= from && whole.Points[i].x <= to)
                {
                    part.Points.Add(whole.Points[i]);
                    part.Normals.Add(whole.Normals[i]);
                }
            return part;
        }

        /// <summary>Level round the whole trunk at a height, pulled tight; empty where there is no trunk.</summary>
        public Band Girth(float y) => Taut(p => p.y - y, p => new Vector2(p.x, p.z), q => new Vector3(q.x, y, q.y), null, 0f);

        private Band Taut(System.Func<Vector3, float> off, System.Func<Vector3, Vector2> flat, System.Func<Vector2, Vector3> back, System.Predicate<Vector2> where, float half)
        {
            var cuts = new List<Cut>();
            for (int i = 0; i < _corners.Count; i += 3)
                for (int e = 0; e < 3; e++)
                {
                    Vector3 a = _corners[i + e], b = _corners[i + (e + 1) % 3];
                    for (int side = -1; side <= 1; side++)
                    {
                        float da = off(a) - side * half, db = off(b) - side * half;
                        if (da * db > 0f || Mathf.Abs(da - db) < 1e-7f) continue;
                        Vector2 at = flat(Vector3.Lerp(a, b, da / (da - db)));
                        if (where != null && !where(at)) continue;
                        cuts.Add(new Cut { At = at, Normal = Vector3.Cross(_corners[i + 1] - _corners[i], _corners[i + 2] - _corners[i]).normalized });
                    }
                }
            var band = new Band();
            if (cuts.Count < 3) return band;
            List<Cut> hull = Hull(cuts);
            Vector3 zero = back(Vector2.zero), across = Vector3.Cross(back(Vector2.right) - zero, back(Vector2.up) - zero);
            // Away from the trunk as the outline goes, and a little to the side with the cloth.
            Vector3 Outward(int i)
            {
                Vector2 before = (hull[i].At - hull[(i + hull.Count - 1) % hull.Count].At).normalized, after = (hull[(i + 1) % hull.Count].At - hull[i].At).normalized, way = before + after;
                Vector3 off = (back(new Vector2(way.y, -way.x)) - zero).normalized, cloth = hull[i].Normal;
                return (off + across * Mathf.Clamp(Vector3.Dot(cloth, across) * (Vector3.Dot(cloth, off) < 0f ? -1f : 1f), -MostAside, MostAside)).normalized;
            }
            // Even steps along the outline, from its lowest corner on.
            for (int i = 0; i < hull.Count; i++)
            {
                Cut a = hull[i], b = hull[(i + 1) % hull.Count];
                Vector3 na = Outward(i), nb = Outward((i + 1) % hull.Count);
                int steps = Mathf.Max(1, Mathf.RoundToInt((b.At - a.At).magnitude / Step));
                if ((b.At - a.At).magnitude < Step * 0.3f) continue;
                for (int k = 0; k < steps; k++)
                {
                    band.Points.Add(back(Vector2.Lerp(a.At, b.At, (float)k / steps)));
                    band.Normals.Add(Vector3.Lerp(na, nb, (float)k / steps).normalized);
                }
            }
            int n = band.Points.Count;
            for (int pass = 0; pass < 3; pass++)
            {
                var even = new Vector3[n];
                for (int i = 0; i < n; i++) even[i] = (band.Normals[(i + n - 1) % n] + band.Normals[i] * 2f + band.Normals[(i + 1) % n]).normalized;
                for (int i = 0; i < n; i++) band.Normals[i] = even[i];
            }
            return band;
        }

        /// <summary>The convex outline of the cuts, counter-clockwise from the leftmost one.</summary>
        private static List<Cut> Hull(List<Cut> cuts)
        {
            cuts.Sort((a, b) => a.At.x != b.At.x ? a.At.x.CompareTo(b.At.x) : a.At.y.CompareTo(b.At.y));
            var hull = new List<Cut>();
            for (int half = 0; half < 2; half++)
            {
                int start = hull.Count;
                for (int j = 0; j < cuts.Count; j++)
                {
                    Cut c = cuts[half == 0 ? j : cuts.Count - 1 - j];
                    while (hull.Count >= start + 2 && Turn(hull[hull.Count - 2].At, hull[hull.Count - 1].At, c.At) <= 0f) hull.RemoveAt(hull.Count - 1);
                    hull.Add(c);
                }
                hull.RemoveAt(hull.Count - 1);
            }
            return hull;
        }

        private static float Turn(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
    }
}
