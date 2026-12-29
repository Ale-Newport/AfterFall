using System.Collections.Generic;
using UnityEngine;

namespace Afterfall.Presentation
{
    public static partial class MeshFactory
    {
        // Half the thickness of a strap, and how far its middle is off the cloth.
        private const float StrapThick = 0.004f, StrapOff = 0.005f;

        /// <summary>Half the width of a backpack's strap.</summary>
        private const float StrapHalf = 0.021f;

        /// <summary>
        /// The straps of a worn bag, pulled tight over the clothes of a character model, and the satchel that hangs from a sling
        /// when no model of the bag itself is on the back. Cached per model and colour.
        /// </summary>
        internal static CharacterModel WornStraps(TorsoShape torso, HumanoidRig.PackStraps kind, Color accent, bool satchel)
        {
            string key = string.Join(":", "straps", torso.Model, kind, Hex(accent), satchel);
            if (CharacterCache.TryGetValue(key, out CharacterModel m) && m.Alive) return m;
            var leather = new MeshBuilder();
            var canvas = new MeshBuilder();
            Color metal = Sculpt.Lin(0.62f, 0.6f, 0.55f), cloth = Sculpt.Lin(accent);
            float x = torso.StrapX, top = torso.ShoulderY;
            if (kind == HumanoidRig.PackStraps.Shoulders)
            {
                Color strap = Sculpt.Lin(0.14f, 0.12f, 0.1f);
                float low = top - 0.4f, side = Side(torso, low);
                var chest = new Vector3[2];
                for (int s = 0; s < 2; s++)
                {
                    float sx = s == 0 ? -1f : 1f;
                    TorsoShape.Band band = torso.Round(new Vector2(sx * x, top), new Vector2(sx * (side - 0.004f), low), StrapHalf);
                    Strap(leather, band, StrapHalf, strap, true);
                    leather.Color = metal;
                    int at = Front(band, top - 0.28f);
                    if (at >= 0) Buckle(leather, band.Points[at], band.Normals[at], 0.03f);
                    at = Front(band, top - 0.15f);
                    if (at >= 0) chest[s] = band.Points[at];
                }
                Strap(leather, torso.Across(top - 0.15f, chest[0].x, chest[1].x, 0.009f), 0.009f, strap, false);
            }
            else if (kind == HumanoidRig.PackStraps.Across)
            {
                float low = top - 0.5f;
                Strap(leather, torso.Round(new Vector2(x, top), new Vector2(-(Side(torso, low) - 0.004f), low), 0.017f), 0.017f, Sculpt.Shade(cloth, 0.6f), true);
                if (satchel)
                {
                    // Behind the left hip, clear of the hand, flat against the clothes.
                    Quaternion rot = Quaternion.Euler(0f, -128f, 0f);
                    Vector3 outward = rot * Vector3.forward, across = rot * Vector3.right;
                    float y = low - 0.03f, off = torso.Reach(outward, p => Mathf.Abs(p.y - y) < 0.08f && Mathf.Abs(Vector3.Dot(p, across)) < 0.09f, 0.16f);
                    Vector3 bag = outward * (off + 0.03f) + Vector3.up * y;
                    canvas.Color = cloth;
                    Sculpt.Box(canvas, bag, new Vector3(0.21f, 0.17f, 0.065f), rot, 0.022f);
                    canvas.Color = Sculpt.Shade(cloth, 0.8f);
                    Sculpt.Box(canvas, bag + rot * new Vector3(0f, 0.035f, 0.03f), new Vector3(0.215f, 0.11f, 0.012f), rot, 0.005f);
                    leather.Color = metal;
                    Sculpt.Box(leather, bag + rot * new Vector3(0f, -0.01f, 0.038f), new Vector3(0.025f, 0.018f, 0.006f), rot, 0.002f);
                }
            }
            m = new CharacterModel();
            var parts = new List<KeyValuePair<CharacterSurface, Mesh>>();
            if (leather.VertexCount > 0) parts.Add(new KeyValuePair<CharacterSurface, Mesh>(CharacterSurface.Leather, leather.Build(key + ":leather")));
            if (canvas.VertexCount > 0) parts.Add(new KeyValuePair<CharacterSurface, Mesh>(CharacterSurface.Canvas, canvas.Build(key + ":canvas")));
            m.Bones["Chest"] = parts;
            CharacterCache[key] = m;
            return m;
        }

        /// <summary>Half the width of the trunk at a height.</summary>
        private static float Side(TorsoShape torso, float y) => torso.Reach(Vector3.right, p => Mathf.Abs(p.y - y) < 0.02f, 0.16f);

        /// <summary>The point of a band on the front that is nearest to a height, or -1.</summary>
        private static int Front(TorsoShape.Band band, float y)
        {
            int best = -1;
            for (int i = 0; i < band.Points.Count; i++)
                if (band.Points[i].z > 0f && (best < 0 || Mathf.Abs(band.Points[i].y - y) < Mathf.Abs(band.Points[best].y - y))) best = i;
            return best;
        }

        private static void Strap(MeshBuilder b, TorsoShape.Band band, float half, Color color, bool closed)
        {
            int n = band.Points.Count;
            if (n < 3) return;
            var path = new Vector3[n];
            var wide = new float[n];
            var thick = new float[n];
            for (int i = 0; i < n; i++)
            {
                path[i] = band.Points[i] + band.Normals[i] * StrapOff;
                wide[i] = half * 1.414f;
                thick[i] = StrapThick * 1.414f;
            }
            Sculpt.Tube(b, path, wide, thick, Vector3.up, 4, _ => color, true, closed, band.Normals);
        }

        private static void Buckle(MeshBuilder b, Vector3 at, Vector3 normal, float size) =>
            Sculpt.Box(b, at + normal * (StrapOff + StrapThick + 0.002f), new Vector3(size, size * 0.66f, 0.006f), Quaternion.LookRotation(normal, Vector3.up), 0.002f);
    }
}
