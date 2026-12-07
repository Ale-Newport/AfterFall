using System.Collections.Generic;
using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The lining a wall finish (paint, wallpaper, plaster; <c>WallFinishRules</c>) puts on a wall's inside face (local
    /// −z, toward its foundation): flat quads a few millimetres proud of the studs or bricks, from the skirting to the
    /// cornice and between the corner posts, cut round the doorway or window so its casing laps over the edge. UVs run
    /// in metres along and up the wall (<see cref="MaterialLibrary.Facade"/>), so wallpaper drops hang straight and
    /// start at the wall's corner.
    /// </summary>
    public static class FinishLinings
    {
        private static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();

        /// <summary>The lining mesh for a wall visual, or null if that visual takes no finish.</summary>
        public static Mesh For(string visual, float sx, float sy, float sz)
        {
            string key = $"{visual}:{sx:0.##}:{sy:0.##}:{sz:0.##}";
            if (Meshes.TryGetValue(key, out Mesh mesh)) return mesh;
            mesh = Build(visual, sx, sy, sz);
            Meshes[key] = mesh;
            return mesh;
        }

        private static Mesh Build(string visual, float sx, float sy, float sz)
        {
            float hx = sx * 0.5f, hz = sz * 0.5f;
            float x0, y0, y1, z;
            float openW = 0f, openBottom = 0f, openTop = 0f;
            switch (visual)
            {
                case "brick_wall":
                    // Between the piers, above the plinth and under the drip.
                    x0 = hx - (sz + 0.04f) * 0.5f;
                    y0 = 0.22f;
                    y1 = sy - 0.135f;
                    z = -hz + 0.004f;
                    break;
                case "wall":
                case "doorway":
                case "window_wall":
                case "glazed_window_wall":
                    // Over the studs and the brace, between the corner posts, leaving the sole and top plates as skirting
                    // and cornice; the casing round an opening stands proud of it.
                    x0 = hx - hz;
                    y0 = 0.1f;
                    y1 = sy - 0.16f;
                    z = -0.13f;
                    if (visual == "doorway")
                    {
                        openW = 1.6f;
                        openTop = 2.3f;
                    }
                    else if (visual != "wall")
                    {
                        openW = 1.2f;
                        openBottom = 1.0f;
                        openTop = 2.1f;
                    }
                    break;
                default:
                    return null;
            }

            var b = new MeshBuilder();
            Vector3 n = Vector3.back;
            void Quad(float xa, float xb, float ya, float yb)
            {
                if (xb - xa < 0.01f || yb - ya < 0.01f) return;
                // Seen from inside (looking toward +z), left is -x: the UVs run from that corner.
                b.FacadeQuad(new Vector3(xa, 0f, z), new Vector3(xb, 0f, z), ya, yb, n, xa + x0);
            }
            if (openW <= 0f) Quad(-x0, x0, y0, y1);
            else
            {
                const float liner = 0.025f;
                float jx = openW * 0.5f + liner;
                float top = openTop + liner, bottom = openBottom > 0f ? openBottom - liner : y0;
                Quad(-x0, -jx, y0, y1);
                Quad(jx, x0, y0, y1);
                Quad(-jx, jx, top, y1);
                if (openBottom > 0f) Quad(-jx, jx, y0, bottom);
            }
            return b.Build("Finish_" + visual);
        }

        /// <summary>The material for a finish: its surface, tinted its colour, with UVs placing the pattern.</summary>
        public static Material Material(string finish)
        {
            ColorUtility.TryParseHtmlString(FinishSurfaces.Colour(finish), out Color tint);
            return MaterialLibrary.Facade(FinishSurfaces.For(finish), tint);
        }
    }
}
