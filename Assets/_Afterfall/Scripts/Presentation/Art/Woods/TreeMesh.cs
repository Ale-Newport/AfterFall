using System;
using System.Collections.Generic;
using System.Numerics;

namespace Afterfall.Presentation.Art
{
    /// <summary>
    /// The triangles of a trunk or a crown, engine-independent so that a worker can build and draw them. Colours are
    /// linear with the openness to the sky in w; <see cref="Sway"/> holds how far a point swings with its bough
    /// (metres in a fresh wind) and the bough's own phase.
    /// </summary>
    public sealed class TreeMesh
    {
        public readonly List<Vector3> Points = new List<Vector3>(), Normals = new List<Vector3>();
        public readonly List<Vector4> Colours = new List<Vector4>();
        /// <summary>Place on the sheet of sprays; on bark turns around the trunk, metres along it and the kind of bark.</summary>
        public readonly List<Vector3> Uvs = new List<Vector3>();
        public readonly List<Vector2> Sway = new List<Vector2>();
        /// <summary>
        /// The place into which a point draws back when it gives way to the camera (AfterfallClearView.hlsl): the foot of its spray, with
        /// half the length of the spray in w, the middle of its bough, with half the way to the next ring in w, or its own place where it stays.
        /// </summary>
        public readonly List<Vector4> Feet = new List<Vector4>();
        /// <summary>The way a spray grows from its foot, of length 1; nothing for all else.</summary>
        public readonly List<Vector3> Ways = new List<Vector3>();
        public readonly List<int> Triangles = new List<int>();

        /// <summary>A point that never gives way to the camera.</summary>
        public int Add(Vector3 point, Vector3 normal, Vector4 colour, Vector3 uv, Vector2 sway) => Add(point, normal, colour, uv, sway, new Vector4(point, 0f), Vector3.Zero);

        public int Add(Vector3 point, Vector3 normal, Vector4 colour, Vector3 uv, Vector2 sway, Vector4 foot, Vector3 way)
        {
            Points.Add(point);
            Normals.Add(normal);
            Colours.Add(colour);
            Uvs.Add(uv);
            Sway.Add(sway);
            Feet.Add(foot);
            Ways.Add(way);
            return Points.Count - 1;
        }

        internal void Clear()
        {
            Points.Clear();
            Normals.Clear();
            Colours.Clear();
            Uvs.Clear();
            Sway.Clear();
            Feet.Clear();
            Ways.Clear();
            Triangles.Clear();
        }

        /// <summary>A triangle whose front looks along <paramref name="outward"/>.</summary>
        public void Face(int a, int b, int c, Vector3 outward)
        {
            bool turned = Vector3.Dot(Vector3.Cross(Points[b] - Points[a], Points[c] - Points[a]), outward) < 0f;
            Triangles.Add(a);
            Triangles.Add(turned ? c : b);
            Triangles.Add(turned ? b : c);
        }
    }

    /// <summary>A tree or shrub at one level of detail, standing at the origin.</summary>
    public sealed class TreeModel
    {
        public readonly TreeMesh Bark = new TreeMesh(), Crown = new TreeMesh();
        /// <summary>Highest point and widest reach from the trunk, in metres.</summary>
        public float Height, Radius;

        internal void Measure()
        {
            foreach (TreeMesh m in new[] { Bark, Crown })
                foreach (Vector3 p in m.Points)
                {
                    Height = MathF.Max(Height, p.Y);
                    Radius = MathF.Max(Radius, MathF.Sqrt(p.X * p.X + p.Z * p.Z));
                }
        }
    }
}
