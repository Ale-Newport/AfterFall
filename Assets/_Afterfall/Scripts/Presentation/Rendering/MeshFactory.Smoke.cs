using System.Collections.Generic;
using Afterfall.Core;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>The puffs, flames and glow of a fire, for the Afterfall/CitySmoke shader.</summary>
    public static partial class MeshFactory
    {
        /// <summary>A strip along z from 0 to 1 whose sides are only in its UVs (Afterfall/SearchBeam).</summary>
        internal static Mesh Beam() => Cached("beam", () =>
        {
            const int parts = 8;
            var points = new Vector3[(parts + 1) * 2];
            var sides = new Vector2[points.Length];
            var corners = new int[parts * 6];
            for (int i = 0; i <= parts; i++)
            {
                for (int s = 0; s < 2; s++)
                {
                    points[i * 2 + s] = new Vector3(0f, 0f, i / (float)parts);
                    sides[i * 2 + s] = new Vector2(s * 2 - 1, 0f);
                }
                if (i == parts) break;
                int c = i * 6, v = i * 2;
                corners[c] = v;
                corners[c + 1] = v + 1;
                corners[c + 2] = v + 2;
                corners[c + 3] = v + 2;
                corners[c + 4] = v + 1;
                corners[c + 5] = v + 3;
            }
            // Its width comes from the shader: the bounds hold the widest cone at the length it is used at.
            return new Mesh { name = "Beam", vertices = points, uv = sides, triangles = corners, bounds = new Bounds(new Vector3(0f, 0f, .5f), new Vector3(40f, 40f, 1.2f)) };
        });

        /// <summary>Collects puffs for one mesh.</summary>
        internal sealed class SmokeBuilder
        {
            private readonly List<Vector3> _at = new List<Vector3>(), _shape = new List<Vector3>();
            private readonly List<Vector2> _corner = new List<Vector2>();
            private readonly List<Color> _kind = new List<Color>();
            private readonly List<int> _faces = new List<int>();
            private DeterministicRandom _rng;

            public SmokeBuilder(int seed)
            {
                _rng = DeterministicRandom.Derive(seed, "smoke");
            }

            private void Quad(Vector3 at, float phase, float size, float lift, float kind, float strength)
            {
                int first = _at.Count;
                float seed = _rng.NextFloat();
                for (int i = 0; i < 4; i++)
                {
                    _at.Add(at);
                    _shape.Add(new Vector3(phase, size, lift));
                    _corner.Add(new Vector2(i == 0 || i == 3 ? -1f : 1f, i < 2 ? -1f : 1f));
                    _kind.Add(new Color(seed, 0f, kind, strength));
                }
                _faces.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }

            /// <summary>Smoke out of one place: <paramref name="lift"/> 1 rises 46 m.</summary>
            public void Smoke(Vector3 at, int puffs, float size, float lift, float strength)
            {
                for (int i = 0; i < puffs; i++)
                {
                    var aside = new Vector3(_rng.Range(-.5f, .5f), 0f, _rng.Range(-.5f, .5f)) * size;
                    Quad(at + aside, (i + _rng.NextFloat() * .6f) / puffs, size * _rng.Range(.8f, 1.2f), lift * _rng.Range(.88f, 1.08f), 0f, strength);
                }
            }

            public void Flames(Vector3 at, int tongues, float width, float size)
            {
                for (int i = 0; i < tongues; i++)
                    Quad(at + Vector3.right * _rng.Range(-.5f, .5f) * width, (i + _rng.NextFloat() * .5f) / tongues, size * _rng.Range(.75f, 1.2f), _rng.Range(.8f, 1.25f), .5f, 1f);
            }

            public void Glow(Vector3 at, float size, float strength) => Quad(at, _rng.NextFloat(), size, 1f, 1f, strength);

            public Mesh Build(string name)
            {
                var m = new Mesh { name = name };
                m.SetVertices(_at);
                m.SetNormals(_shape);
                m.SetUVs(0, _corner);
                m.SetColors(_kind);
                m.SetTriangles(_faces, 0, false);
                // The shader moves the puffs up and away.
                var b = new Bounds(_at[0], Vector3.zero);
                foreach (Vector3 p in _at) b.Encapsulate(p);
                b.Encapsulate(b.max + new Vector3(45f, 62f, 35f));
                b.Expand(20f);
                m.bounds = b;
                m.UploadMeshData(true);
                return m;
            }
        }
    }
}
