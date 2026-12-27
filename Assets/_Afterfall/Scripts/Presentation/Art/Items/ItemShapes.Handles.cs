using System;
using System.Collections.Generic;

namespace Afterfall.Presentation.Art.Items
{
    /// <summary>
    /// Things carried by a handle, a strap or their neck: the fist closes there and the rest hangs from it, instead of being
    /// held round the middle.
    /// </summary>
    public static partial class ItemShapes
    {
        /// <summary>The shapes that hang from the hand, and how far off their middle the handle is (share of half their width).</summary>
        private static readonly Dictionary<string, float> Hung = new Dictionary<string, float>(StringComparer.Ordinal)
        {
            ["backpack"] = 0f, ["duffel"] = 0f, ["satchel"] = 0f, ["handbag"] = 0f, ["tote"] = 0f, ["briefcase"] = 0f, ["suitcase"] = 0f,
            ["toolbox"] = 0f, ["lunchbox"] = 0f, ["hard_case"] = 0f, ["shopping_bag"] = 0f, ["garbage_bag"] = 0f,
            ["first_aid_kit"] = 0f, ["extinguisher"] = 0.64f, ["fuel_can"] = 0f, ["jerrycan"] = 0f, ["jug"] = 0.42f, ["bucket"] = 0.985f, ["basket"] = 0f,
            ["lantern"] = 0f, ["gas_bottle"] = 0f, ["tent_bag"] = 0f, ["sack"] = 0f, ["battery_block"] = 0f, ["radio"] = 0f
        };

        /// <summary>How far below the top of a handle the middle of the fist is (metres).</summary>
        private const float UnderHandle = 0.012f;

        /// <summary>
        /// Where the fist closes on a shape that hangs from it: under the highest part of the model across its handle's place, in
        /// the middle when there are two loops. Null for what is held round its middle.
        /// </summary>
        private static P3? HandleOf(string shape, ItemMesh m)
        {
            if (!Hung.TryGetValue(shape, out float off)) return null;
            float x0 = float.MaxValue, x1 = float.MinValue;
            foreach (P3 p in m.Positions)
            {
                x0 = MathF.Min(x0, p.X);
                x1 = MathF.Max(x1, p.X);
            }
            float at = (x0 + x1) * 0.5f + off * (x1 - x0) * 0.5f, top = float.MinValue, near = 0f, far = 0f;
            // The outline cut through the handle's place: where the edges of the triangles cross it.
            for (int pass = 0; pass < 2; pass++)
                foreach (List<int> tris in m.Triangles.Values)
                    for (int i = 0; i + 2 < tris.Count; i += 3)
                        for (int e = 0; e < 3; e++)
                        {
                            P3 a = m.Positions[tris[i + e]], b = m.Positions[tris[i + (e + 1) % 3]];
                            if ((a.X - at) * (b.X - at) > 0f) continue;
                            P3 p = P3.Lerp(a, b, MathF.Abs(b.X - a.X) < 1e-6f ? 0f : (at - a.X) / (b.X - a.X));
                            if (pass == 0)
                            {
                                if (p.Y > top)
                                {
                                    top = p.Y;
                                    near = far = p.Z;
                                }
                            }
                            else if (p.Y > top - UnderHandle)
                            {
                                near = MathF.Min(near, p.Z);
                                far = MathF.Max(far, p.Z);
                            }
                        }
            return top > float.MinValue ? new P3(at, top - UnderHandle, (near + far) * 0.5f) : (P3?)null;
        }
    }
}
