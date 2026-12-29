using System;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>Street finishes derived from the address. Shared by the skyline, the merged
    /// street and the open building. No simulation randomness or per-house materials.</summary>
    internal static class Frontage
    {
        private static readonly Color[] Brick =
        {
            new Color(.69f,.31f,.22f), new Color(.89f,.69f,.43f), new Color(.49f,.31f,.27f), new Color(.75f,.45f,.31f),
            new Color(.87f,.80f,.65f), new Color(.53f,.24f,.19f), new Color(.71f,.58f,.42f), new Color(.55f,.45f,.39f)
        };
        // Values, not only hues: anything paler than this is white in the sun and hides the relief.
        private static readonly Color[] Render =
        {
            new Color(.72f,.69f,.62f), new Color(.68f,.52f,.32f), new Color(.43f,.55f,.58f), new Color(.66f,.46f,.39f),
            new Color(.44f,.54f,.45f), new Color(.70f,.68f,.66f), new Color(.58f,.50f,.41f), new Color(.48f,.48f,.52f)
        };
        private static readonly Color[] Masonry =
        {
            new Color(.65f,.62f,.56f), new Color(.42f,.45f,.46f), new Color(.58f,.50f,.40f), new Color(.52f,.52f,.49f)
        };
        private static readonly Color[] Joinery =
        {
            new Color(.15f,.40f,.37f), new Color(.68f,.28f,.14f), new Color(.19f,.31f,.48f), new Color(.75f,.57f,.28f),
            new Color(.41f,.22f,.19f), new Color(.41f,.46f,.29f), new Color(.75f,.69f,.57f), new Color(.23f,.26f,.29f)
        };

        internal static Color Finish(string facade, int style)
        {
            switch (facade)
            {
                case "brick": return Brick[style & 7];
                case "render": return Render[style & 7];
                case "concrete": return Masonry[style & 3];
                case "stone": return Color.Lerp(Masonry[style & 3], new Color(.68f,.63f,.51f), .27f);
                default: return new Color(.70f, .72f, .70f);
            }
        }

        /// <summary>The colour of a gable over a wall of that finish: brick from the kiln is redder than the bricks of the facade's texture.</summary>
        internal static Color Gable(string facade, int style)
        {
            Color wall = Finish(facade, style);
            return facade == "brick" ? new Color(wall.r * .81f, wall.g * 1.2f, wall.b * 1.41f) : wall;
        }

        /// <summary>The colour a wall of that finish has as a whole, for what stands before it a block away (<see cref="Faint"/>): the facades' own textures (CitySurfaces) are four fifths of white on average.</summary>
        internal static Color Wall(string facade, int style)
        {
            Color wall = Finish(facade, style);
            return new Color(wall.r * .8f, wall.g * .8f, wall.b * .8f);
        }

        // A strip narrower than this keeps only a part of its colour in the far mesh.
        private const float Plain = 0.6f;

        /// <summary>
        /// The colour of a strip <paramref name="width"/> metres wide seen a block away against a wall. There it is a pixel wide or less and
        /// breaks up into dashes, the brighter the worse: it leans towards the wall the more the narrower it is.
        /// </summary>
        internal static Color Faint(Color strip, Color wall, float width)
        {
            Color c = Color.Lerp(wall, strip, Mathf.Clamp(0.25f + 0.75f * width / Plain, 0.4f, 1f));
            c.a = strip.a;
            return c;
        }

        internal static Color Trim(int style) => Joinery[(style >> 3) & 7];

        private static int Mix(int x, int z, int variant)
        {
            unchecked
            {
                uint h = (uint)(x * 73856093 ^ z * 19349663 ^ variant * 83492791);
                h = (h ^ (h >> 16)) * 0x7feb352dU;
                return (int)(h ^ (h >> 15));
            }
        }

        internal static int Style(PropPlacement b)
        {
            bool grid = b.InteriorRevision >= 3 && (b.MetreKey || b.PoiId == "kesselmouth");
            int Cell(float v) => (int)Math.Round(grid ? v : Math.Round((double)v, 3), MidpointRounding.AwayFromZero);
            return Mix(Cell(b.Position.X), Cell(b.Position.Z), b.Variant & 7);
        }

        internal static int Style(BuildingPlan p)
        {
            if (!p.Id.StartsWith("cb|", StringComparison.Ordinal)) return p.FacadeTint;
            // The same location field as CityBlockPlanId, including the fractional coordinates
            // of authored blocks. Avoid splitting a string for each individual opening.
            int start = p.Id.IndexOf('|', 3) + 1;
            int Cell(int at)
            {
                int n = 0;
                while (at < p.Id.Length && p.Id[at] >= '0' && p.Id[at] <= '9')
                    n = n * 10 + p.Id[at++] - '0';
                if (at + 1 < p.Id.Length && p.Id[at] == '.' && p.Id[at + 1] >= '5') n++;
                return n;
            }
            return Mix(Cell(start), Cell(p.Id.IndexOf('_', start) + 1), p.FacadeTint);
        }

        /// <summary>Whether the windows of a dressed front have louvred shutters (PlanBuilder.OpeningTrim, and the facade's shader on floors that are not built).</summary>
        internal static bool Louvred(int style) => ((style >> 8) & 3) % 3 == 0;

        /// <summary>Whether the corners of a front have a painted post up to the eaves.</summary>
        internal static bool HasPosts(int style, int floors) => ((style >> 6) & 3) != 0 || floors > 4;

        /// <summary>
        /// The trim of a front and a tower's penthouse and bands. <paramref name="skyline"/>: without what is small. <paramref name="wall"/>: the wall's colour, for the far mesh.
        /// <paramref name="hillside"/>: the newest coast's, whose corners go on as boards on the side walls (<see cref="HillsideArchitecture"/>).
        /// </summary>
        internal static void Accents(MeshBuilder m, int style, float width, float depth, float top, int floors, bool pitched, bool skyline = false, bool metro = false, Color? wall = null, bool hillside = false)
        {
            float x = width * .5f, z = depth * .5f;
            int profile = (style >> 6) & 3;
            Color Strip(Color c, float across) => wall.HasValue ? Faint(c, wall.Value, across) : c;
            Color trim = Trim(style);
            m.Color = trim;
            if (!pitched && floors >= 10)
            {
                // Stepped mechanical penthouses, set back from the perimeter and above the lift.
                float h = 3.2f + profile * 1.1f;
                float side = Mathf.Min(width, depth) * .34f;
                m.Box(Vector3.up * (top + h * .5f - .95f), new Vector3(side, h, side));
                if (profile > 0)
                {
                    m.Color = Color.Lerp(trim, Color.white, .32f);
                    m.Box(Vector3.up * (top + h - .4f), new Vector3(side * .74f, 1.1f, side * .74f));
                }
            }
            if (metro && !pitched && floors >= 9)
            {
                // Articulate the floor plates between glazing bands, with narrow
                // vertical piers on the bay grid for two of the four tower profiles.
                m.Color = Strip(Color.Lerp(trim, new Color(.06f, .10f, .12f), .46f), .38f);
                int stride = skyline ? 5 : 2 + profile;
                for (int f = 1; f < floors; f += stride)
                {
                    float y = f * BuildingPlans.CityFloorHeight + .2f;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        m.Box(new Vector3(0, y, side * (z + .09f)), new Vector3(width + .46f, .38f, .26f));
                        m.Box(new Vector3(side * (x + .09f), y, 0), new Vector3(.26f, .38f, depth));
                    }
                }
                if (!skyline && profile % 2 == 0)
                {
                    for (int side = -1; side <= 1; side += 2)
                        for (float u = -x + BuildingPlans.BayOffset(width) + BuildingPlans.CityBay; u < x - .5f; u += BuildingPlans.CityBay)
                            m.Box(new Vector3(u, (top + 3.6f) * .5f, side * (z + .13f)),
                                new Vector3(.42f, top - 3.6f, .31f));
                }
            }
            if (skyline || floors < 2) return;
            // Small profiles below the eaves and around the front corners do not span glazing.
            float lip = pitched ? top - .91f : top - .18f;
            m.Color = Strip(trim, .19f);
            if (profile != 2) m.Box(new Vector3(0, lip, z + .064f), new Vector3(width + .19f, .19f, .18f));
            bool boards = hillside && !pitched && HillsideArchitecture.HasCornerBoards(style);
            for (int side = -1; side <= 1; side += 2)
            {
                // Over the edge of the house: 5 mm of the wall beside it were a row of dots from across the street.
                float u = side * (x - .12f);
                m.Color = Strip(trim, .25f);
                if (HasPosts(style, floors))
                {
                    int first = m.VertexCount;
                    m.Box(new Vector3(u, lip * .5f, z + .055f), new Vector3(.25f, lip, .14f));
                    // It stands 1.5 cm before the board round the corner: a step as thin as that has the light of the front.
                    if (boards) m.RoundSides(first, m.Matrix.MultiplyVector(Vector3.forward).normalized, m.Matrix.MultiplyVector(Vector3.left * side).normalized);
                }
                m.Color = Strip(trim, .35f);
                if (floors >= 5)
                    m.Box(new Vector3(side * (x + .055f), lip * .5f, -z + .17f), new Vector3(.14f, lip, .35f));
            }
            if (floors >= 8 && profile >= 2)
            {
                m.Color = Strip(trim, .19f);
                for (int f = 4; f < floors; f += 5)
                    m.Box(new Vector3(0f, .27f + f * BuildingPlans.CityFloorHeight, z + .09f), new Vector3(width, .19f, .23f));
            }
        }
    }
}
