using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>The glow of lamps, for the Afterfall/CityGlow shader. The colour's alpha is the lamp's code (<see cref="CityLights"/>).</summary>
    public sealed partial class MeshBuilder
    {
        private void Corner(Vector3 at, Vector3 normal, float u, float v)
        {
            if (!_hasUV)
            {
                _hasUV = true;
                while (_uv.Count < VertexCount) _uv.Add(Vector2.zero);
            }
            Vertex(at, normal);
            _uv[_uv.Count - 1] = new Vector2(u, v);
        }

        /// <summary>A halo of <paramref name="size"/> metres that faces the camera, for a lamp shining <paramref name="towards"/> (down: seen from all round).</summary>
        public void Halo(Vector3 at, Vector3 towards, float size)
        {
            int first = VertexCount;
            Corner(at, towards, -size, -size);
            Corner(at, towards, size, -size);
            Corner(at, towards, size, size);
            Corner(at, towards, -size, size);
            QuadIndices(first, false);
        }

        /// <summary>The light a lamp throws on level ground: an ellipse with the given half axes.</summary>
        public void LightPool(Vector3 centre, Vector3 along, Vector3 across)
        {
            int first = VertexCount;
            Corner(centre - along - across, Vector3.up, -1f, -1f);
            Corner(centre + along - across, Vector3.up, 1f, -1f);
            Corner(centre + along + across, Vector3.up, 1f, 1f);
            Corner(centre - along + across, Vector3.up, -1f, 1f);
            QuadIndices(first, false);
        }
    }

    public static partial class MeshFactory
    {
        private const float CarFront = 2.275f;

        /// <summary>Where a passing car's headlights shine from, in its own frame.</summary>
        public static readonly Vector3 CarHeadlight = new Vector3(0f, 0.74f, CarFront);

        /// <summary>The lit lenses of a passing car's four lamps.</summary>
        public static Mesh CarLamps(bool pickup) => Cached("car lamps:" + pickup, () =>
        {
            var m = new MeshBuilder();
            for (int s = -1; s <= 1; s += 2)
            {
                m.Color = new Color(1f, 0.93f, 0.8f, 0.95f);
                m.Box(new Vector3(s * 0.6f, 0.74f, CarFront), new Vector3(0.33f, 0.11f, 0.012f));
                // Behind the brake lights, which shine over them.
                m.Color = new Color(1f, 0.04f, 0.02f, 0.42f);
                m.Box(new Vector3(s * 0.62f, pickup ? 0.86f : 0.79f, (pickup ? -2.3f : -2.25f) - 0.018f), new Vector3(0.3f, 0.1f, 0.008f));
            }
            return m.Build("car lamps");
        });

        /// <summary>The glare of a passing car's lamps and its light on the road ahead (Afterfall/CityGlow).</summary>
        public static Mesh CarGlow(bool pickup) => Cached("car glow:" + pickup, () =>
        {
            var m = new MeshBuilder();
            for (int s = -1; s <= 1; s += 2)
            {
                m.Color = new Color(1f, 0.92f, 0.78f, 0.9f);
                m.Halo(new Vector3(s * 0.6f, 0.74f, CarFront + 0.04f), Vector3.forward, 0.55f);
                m.Color = new Color(1f, 0.06f, 0.03f, 0.42f);
                m.Halo(new Vector3(s * 0.62f, pickup ? 0.86f : 0.79f, -2.36f), Vector3.back, 0.32f);
            }
            m.Color = new Color(1f, 0.92f, 0.78f, 0.9f);
            m.LightPool(new Vector3(0f, 0.06f, CarFront + 8f), Vector3.forward * 8.5f, Vector3.right * 3.1f);
            return m.Build("car glow");
        });
    }
}
