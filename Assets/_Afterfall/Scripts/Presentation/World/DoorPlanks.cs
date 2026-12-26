using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>Planks nailed across a door: rough boards a little out of true, two nails at each end. Decoration: no colliders.</summary>
    internal static class DoorPlanks
    {
        // Lowest where it matters most, then evenly up the door.
        internal static readonly float[] Heights = { 0.5f, 1.45f, 0.98f, 1.9f };
        internal static readonly float[] Tilts = { 5f, -7f, 3f, -4f };

        public static GameObject Build(Transform door, int count, float width, float height, float depth, int seed)
        {
            string key = $"planks:{count}:{width:0.00}:{depth:0.00}:{seed % 4}";
            Mesh mesh = MeshFactory.Cached(key, () => Boards(count, width, height, depth, seed % 4));
            GameObject go = Shapes.Mesh(door, "Planks", mesh, MaterialLibrary.Surface(Surface.Wood, new Color(0.78f, 0.62f, 0.43f), objectSpace: true), Vector3.zero);
            go.layer = Layers.Structure;
            return go;
        }

        private static Mesh Boards(int count, float width, float height, float depth, int variant)
        {
            var b = new MeshBuilder();
            for (int face = -1; face <= 1; face += 2)
                for (int i = 0; i < count; i++)
                {
                    float y = Mathf.Min(Heights[i], height - 0.25f), tilt = Tilts[(i + variant) % Tilts.Length] * face;
                    float shade = 0.62f + 0.09f * ((i * 3 + variant) % 4), length = width - 0.03f - 0.03f * ((i + variant) % 3);
                    Quaternion turn = Quaternion.Euler(0f, 0f, tilt);
                    // From jamb to jamb inside the opening, just proud of the leaf, so it sits right in thick and thin walls.
                    Vector3 at = new Vector3(0f, y, face * (depth * 0.5f + 0.014f));
                    b.Color = new Color(shade, shade * 0.96f, shade * 0.9f, 1f);
                    b.Box(at, new Vector3(length, 0.15f, 0.026f), turn, 0.004f);
                    b.Color = new Color(0.12f, 0.12f, 0.13f, 1f);
                    for (int end = -1; end <= 1; end += 2)
                        for (int n = -1; n <= 1; n += 2)
                            b.Box(at + turn * new Vector3(end * (length * 0.5f - 0.03f), n * 0.035f, 0f) + Vector3.forward * (face * 0.015f), new Vector3(0.011f, 0.011f, 0.006f));
                }
            return b.Build("Planks");
        }
    }
}
