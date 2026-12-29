using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>The glow of lamps, for the Afterfall/CityGlow shader. The colour's alpha is the lamp's code (<see cref="CityLights"/>).</summary>
    public sealed partial class MeshBuilder
    {
        /// <summary>
        /// Turns the narrow sides of what was drawn since <paramref name="first"/> towards <paramref name="front"/>, as if its edges were
        /// rounded. A side thinner than a pixel, lit from quite another way than the front, would show as a row of bright dashes.
        /// A side that goes on in a broader face, as a casing's in its doorway, is as bright as that: <paramref name="keep"/> is where it looks.
        /// </summary>
        internal void RoundSides(int first, Vector3 front, Vector3 keep = default)
        {
            for (int i = first; i < _corners; i++)
                if (Mathf.Abs(Vector3.Dot(_v[i].Normal, front)) < 0.5f && Vector3.Dot(_v[i].Normal, keep) < 0.5f) _v[i].Normal = Unit(_v[i].Normal + front * 2.5f, front);
            _packed = -1;
        }

        private void Corner(Vector3 at, Vector3 normal, float u, float v)
        {
            Unwrap();
            int i = Vertex(at, normal);
            _uv[i] = new Vector2(u, v);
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
        public void LightPool(Vector3 centre, Vector3 along, Vector3 across) => Pool(centre, along, across, 1f);

        /// <summary>The light a row of windows throws beside it: a band as long as they are, with soft ends and edges.</summary>
        public void LightBand(Vector3 centre, Vector3 along, Vector3 across) => Pool(centre, along, across, 2f);

        // The shader takes the corner from the signs and what kind of light it is from the size (CityGlow.shader).
        private void Pool(Vector3 centre, Vector3 along, Vector3 across, float kind)
        {
            int first = VertexCount;
            Corner(centre - along - across, Vector3.up, -kind, -kind);
            Corner(centre + along - across, Vector3.up, kind, -kind);
            Corner(centre + along + across, Vector3.up, kind, kind);
            Corner(centre - along + across, Vector3.up, -kind, kind);
            QuadIndices(first, false);
        }
    }

    public static partial class MeshFactory
    {
        /// <summary>Where a vehicle's headlights shine from, in its own frame: between the two of them.</summary>
        internal static Vector3 CarHeadlight(CarFigures f)
        {
            Vector3 left = Lamp(f.FrontLamps, CarLight.HeadLeft), right = Lamp(f.FrontLamps, CarLight.HeadRight);
            return (left + right) * 0.5f;
        }

        private static Vector3 Lamp(System.Numerics.Vector3?[] lamps, CarLight light) => (lamps[(int)light] ?? new System.Numerics.Vector3(0f, 0.7f, 0f)).Local();

        /// <summary>The glare of a passing car's lamps and its light on the road ahead (Afterfall/CityGlow).</summary>
        internal static Mesh CarGlow(VehicleKit.Kit kit) => Cached("car glow:" + kit.Name, () =>
        {
            var m = new MeshBuilder();
            CarFigures f = kit.Figures;
            for (int s = 0; s < 2; s++)
            {
                m.Color = new Color(1f, 0.92f, 0.78f, 0.9f);
                m.Halo(Lamp(f.FrontLamps, s == 0 ? CarLight.HeadLeft : CarLight.HeadRight) + Vector3.forward * 0.05f, Vector3.forward, 0.55f);
                m.Color = new Color(1f, 0.06f, 0.03f, 0.42f);
                m.Halo(Lamp(f.RearLamps, s == 0 ? CarLight.TailLeft : CarLight.TailRight) + Vector3.back * 0.08f, Vector3.back, 0.32f);
            }
            m.Color = new Color(1f, 0.92f, 0.78f, 0.9f);
            // It begins under the bumper; the shader lets it spread and fade ahead.
            m.LightPool(new Vector3(0f, 0.06f, f.Nose + 8.2f), Vector3.forward * 8.5f, Vector3.right * 3.1f);
            return m.Build("car glow");
        });
    }
}
