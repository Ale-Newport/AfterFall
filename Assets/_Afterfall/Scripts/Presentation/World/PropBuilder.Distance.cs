using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    public static partial class PropBuilder
    {
        // Keep the physical building alive. The low-detail view uses a single cached mesh
        // with the same roof profile, door and window positions as the close model.
        private static void DistantShell(Transform root, Building b)
        {
            var close = root.GetComponentsInChildren<Renderer>();
            var distant = PropKit.Cached(b.Key + ":far", kit =>
            {
                var mesh = kit.In(Mat(Surface.Plain, Color.white), shadows: false);
                Color Tint(Material m) => m.GetColor(m.HasProperty("_BaseColor") ? "_BaseColor" : "_Color");
                Color wall = Tint(b.Wall), roof = Tint(b.Roof);
                float h = b.ExtTop;
                mesh.Color = wall;
                mesh.Box(Vector3.up * ((h - .8f) / 2), new Vector3(b.Size.x, h + .8f, b.Size.z));
                foreach (Opening o in b.Openings)
                {
                    var frame = WallFrame(b, o.Wall);
                    mesh.Color = o.IsDoor ? new Color(.16f, .12f, .1f) : new Color(.09f, .135f, .16f);
                    Vector3 centre = frame.P(o.Center, (o.Bottom + o.Top) / 2f, .028f);
                    Vector3 x = frame.Rot * Vector3.right * (o.Width * .5f);
                    Vector3 y = Vector3.up * ((o.Top - o.Bottom) * .5f);
                    mesh.Quad(centre - x - y, centre + x - y, centre + x + y, centre - x + y);
                }
                mesh.Color = roof;
                if (b.RoofType == RoofKind.Flat)
                {
                    mesh.Box(Vector3.up * h, new Vector3(b.Size.x + .12f, .18f, b.Size.z + .12f));
                    return;
                }
                if (b.RoofType == RoofKind.Mono)
                {
                    float rise = b.MonoUnderY(b.HalfZ) - h;
                    mesh.Box(Vector3.up * (h + rise * .5f), new Vector3(b.Size.x + .2f, .16f, b.Size.z / Mathf.Cos(b.Pitch * Mathf.Deg2Rad) + .3f), Quaternion.Euler(-b.Pitch, 0f, 0f));
                    mesh.Color = wall;
                    mesh.Box(new Vector3(0, h + rise * .5f, b.HalfZ), new Vector3(b.Size.x, rise, .08f));
                    for (int i = -1; i <= 1; i += 2)
                    {
                        var tip = new Vector3(i * b.HalfX, h, b.HalfZ);
                        mesh.Tri(tip, tip - Vector3.forward * b.Size.z, tip + Vector3.up * rise);
                        mesh.Tri(tip, tip + Vector3.up * rise, tip - Vector3.forward * b.Size.z);
                    }
                    return;
                }
                var profile = b.Profile();
                Vector3 At(float u, float y, float d) => b.RidgeAlongZ ? new Vector3(d, y, -u) : new Vector3(u, y, d);
                for (int side = -1; side <= 1; side += 2)
                    for (int i = 1; i < profile.Length; i++)
                    {
                        var low = profile[i - 1];
                        var high = profile[i];
                        float span = side * (b.LenHalf + b.Rake);
                        Vector3 P(float u, Vector2 point) => At(u, point.y + b.RoofThick, side * point.x);
                        mesh.Color = roof;
                        mesh.Quad(P(-span, low), P(span, low), P(span, high), P(-span, high));
                        mesh.Color = wall;
                        // End triangles fan from the centre of each gable.
                        for (int end = -1; end <= 1; end += 2)
                        {
                            float u = b.LenHalf * end;
                            mesh.Tri(At(u, h, 0), P(u, side == end ? high : low), P(u, side == end ? low : high));
                        }
                    }
            });
            int index = root.childCount;
            PropKit.Spawn(root, distant);
            var far = root.GetChild(index).GetComponent<Renderer>();
            var group = root.gameObject.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(.065f, close), new LOD(.001f, new[] { far }) });
            group.RecalculateBounds();
        }
    }
}
