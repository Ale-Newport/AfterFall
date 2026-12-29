using UnityEngine;

namespace Afterfall.Presentation
{
    public static partial class MeshFactory
    {
        /// <summary>The flame of a match, one metre high for whoever shows it to make it as high as it is: [0] its bright body, [1] its redder tip.</summary>
        internal static Mesh[] SmallFlame() => NatureSet("nat:small flame", () =>
        {
            var body = new MeshBuilder();
            var tip = new MeshBuilder();
            Color White(int k, Vector3 p, Vector3 q) => Color.white;
            Tube(body, Upward(0f, 0.08f, 0.22f, 0.38f, 0.55f, 0.64f), new[] { 0.05f, 0.13f, 0.185f, 0.18f, 0.135f, 0.11f }, 9, White, true);
            Tube(tip, Upward(0.64f, 0.76f, 0.89f, 1f), new[] { 0.11f, 0.07f, 0.03f, 0f }, 9, White);
            return new[] { NatureBuild(body, "small flame"), NatureBuild(tip, "small flame tip") };
        });

        private static Vector3[] Upward(params float[] heights)
        {
            var way = new Vector3[heights.Length];
            for (int i = 0; i < way.Length; i++) way[i] = Vector3.up * heights[i];
            return way;
        }
    }
}
