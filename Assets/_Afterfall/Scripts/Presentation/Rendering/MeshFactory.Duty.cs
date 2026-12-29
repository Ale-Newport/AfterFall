using System.Collections.Generic;
using UnityEngine;

namespace Afterfall.Presentation
{
    public static partial class MeshFactory
    {
        // How far the vest stands off the clothes, and how many columns go round it.
        private const float VestOff = 0.009f;
        private const int VestColumns = 40;

        /// <summary>
        /// A safety vest over the clothes of a character model: orange from the hips to under the arms with a silver band round it,
        /// broad over the shoulders with a silver stripe on either side, and closed with a zip. Cached per model.
        /// </summary>
        internal static CharacterModel SafetyVest(TorsoShape torso)
        {
            string key = "vest:" + torso.Model;
            if (CharacterCache.TryGetValue(key, out CharacterModel m) && m.Alive) return m;
            Color orange = Sculpt.Lin(0.95f, 0.34f, 0.05f), silver = Sculpt.Lin(0.82f, 0.84f, 0.84f), dark = Sculpt.Lin(0.14f, 0.13f, 0.13f);
            var b = new MeshBuilder();
            float top = torso.ShoulderY, under = top - 0.17f, low = top - 0.5f;
            // Bands of one color each, so that the silver has straight edges.
            (float Low, float High, Color Color)[] bands =
            {
                (low, low + 0.06f, orange), (low + 0.06f, low + 0.115f, orange), (low + 0.115f, low + 0.17f, silver), (low + 0.17f, low + 0.23f, orange),
                (low + 0.23f, low + 0.28f, orange), (low + 0.28f, under, orange)
            };
            foreach ((float from, float to, Color color) in bands) Hoop(b, torso, from, to, color);
            Hem(b, torso.Girth(low), Sculpt.Shade(orange, 0.75f));
            Hem(b, torso.Girth(under), Sculpt.Shade(orange, 0.75f));
            foreach (float side in new[] { -1f, 1f })
            {
                TorsoShape.Band over = torso.Round(new Vector2(side * torso.StrapX, top), new Vector2(side * torso.StrapX, under - 0.015f), StrapHalf);
                Webbing(b, over, 0.047f, VestOff, orange);
                Webbing(b, over, 0.017f, VestOff + 0.003f, silver);
            }
            var zip = new List<Vector3>();
            for (int i = 0; i <= 6; i++)
            {
                TorsoShape.Band round = torso.Girth(Mathf.Lerp(low, under, i / 6f));
                if (round.Points.Count >= 3) zip.Add(Edge(round, Middle(round), Vector3.forward) + Vector3.forward * (VestOff + 0.001f));
            }
            if (zip.Count > 1) Sculpt.Tube(b, zip, Even(zip.Count, 0.006f), Even(zip.Count, 0.003f), Vector3.forward, 4, _ => dark);
            m = new CharacterModel();
            m.Bones["Chest"] = new List<KeyValuePair<CharacterSurface, Mesh>> { new KeyValuePair<CharacterSurface, Mesh>(CharacterSurface.Canvas, b.Build(key)) };
            CharacterCache[key] = m;
            return m;
        }

        /// <summary>One band of cloth round the trunk, from one height to another.</summary>
        private static void Hoop(MeshBuilder b, TorsoShape torso, float low, float high, Color color)
        {
            TorsoShape.Band a = torso.Girth(low), c = torso.Girth(high);
            if (a.Points.Count < 3 || c.Points.Count < 3) return;
            Vector3 ma = Middle(a), mc = Middle(c);
            int first = b.VertexCount;
            for (int i = 0; i <= VestColumns; i++)
            {
                float turn = i * Mathf.PI * 2f / VestColumns;
                var way = new Vector3(Mathf.Sin(turn), 0f, Mathf.Cos(turn));
                Vector3 p = Edge(a, ma, way) + way * VestOff, q = Edge(c, mc, way) + way * VestOff;
                // It leans in or out as the trunk does.
                Vector3 normal = Vector3.ProjectOnPlane(way, (q - p).normalized).normalized;
                b.Vertex(p, normal, color);
                b.Vertex(q, normal, color);
            }
            for (int i = 0; i < VestColumns; i++)
            {
                int k = first + i * 2;
                b.Triangle(k, k + 2, k + 1);
                b.Triangle(k + 1, k + 2, k + 3);
            }
        }

        private static Vector3 Middle(TorsoShape.Band band)
        {
            Vector3 sum = Vector3.zero;
            foreach (Vector3 p in band.Points) sum += p;
            return sum / band.Points.Count;
        }

        /// <summary>Where a level outline is met from its middle in one direction.</summary>
        private static Vector3 Edge(TorsoShape.Band band, Vector3 middle, Vector3 way)
        {
            var across = new Vector3(way.z, 0f, -way.x);
            float far = 0f;
            for (int i = 0; i < band.Points.Count; i++)
            {
                Vector3 p = band.Points[i] - middle, q = band.Points[(i + 1) % band.Points.Count] - middle;
                float dp = Vector3.Dot(p, across), dq = Vector3.Dot(q, across);
                if (dp * dq > 0f || Mathf.Abs(dp - dq) < 1e-7f) continue;
                far = Mathf.Max(far, Vector3.Dot(Vector3.Lerp(p, q, dp / (dp - dq)), way));
            }
            return middle + way * far;
        }

        private static void Hem(MeshBuilder b, TorsoShape.Band band, Color color) => Webbing(b, band, 0.007f, VestOff, color);

        /// <summary>A flat strip along a closed band, its middle <paramref name="off"/> the cloth.</summary>
        private static void Webbing(MeshBuilder b, TorsoShape.Band band, float half, float off, Color color)
        {
            int n = band.Points.Count;
            if (n < 3) return;
            var path = new Vector3[n];
            for (int i = 0; i < n; i++) path[i] = band.Points[i] + band.Normals[i] * off;
            Sculpt.Tube(b, path, Even(n, half * 1.414f), Even(n, 0.003f * 1.414f), Vector3.up, 4, _ => color, true, true, band.Normals);
        }

        private static float[] Even(int count, float value)
        {
            var all = new float[count];
            for (int i = 0; i < count; i++) all[i] = value;
            return all;
        }
    }
}
