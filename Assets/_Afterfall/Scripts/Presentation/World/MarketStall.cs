using Afterfall.Domain.World;
using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>A canvas shelter behind a separately seeded, persistent shop counter.</summary>
    internal static class MarketStall
    {
        // The two ends follow the ground height of each stall independently.
        public static void Garland(MeshBuilder mesh, Vector3 from, Vector3 to)
        {
            const int count = Spans;
            Vector3 Rope(int n) => Sag(from, to, n);
            for (int i = 0; i < count; i++)
            {
                Vector3 a = Rope(i), b = Rope(i + 1);
                mesh.Color = new Color(.13f, .1f, .072f);
                if (i == 0 || i == count - 1)
                {
                    Vector3 pole = i == 0 ? a : b;
                    mesh.Cylinder(pole - 2.34f * Vector3.up, pole + .08f * Vector3.up, .049f, .036f, 7);
                }
                mesh.Cylinder(a, b, .016f, .016f, 4);
                mesh.Color = i % 4 == 0 ? new Color(.81f, .52f, .1f) : i % 4 == 1 ? new Color(.62f, .135f, .066f) :
                    i % 4 == 2 ? new Color(.85f, .78f, .51f) : new Color(.07f, .31f, .35f);
                Vector3 left = Vector3.Lerp(a, b, .17f), right = Vector3.Lerp(a, b, .83f);
                Vector3 end = (a + b) * .5f + new Vector3(.043f, -.55f, .085f);
                mesh.Tri(left, end, right);
                mesh.Tri(left, right, end);
            }
        }

        private const int Spans = 15;

        private static Vector3 Sag(Vector3 from, Vector3 to, int n)
        {
            float t = n / (float)Spans;
            return Vector3.Lerp(from, to, t) + Vector3.up * (4.85f - 3.8f * t * (1 - t));
        }

        /// <summary>The lamps on the same rope, lit while the market is open.</summary>
        public static void Bulbs(MeshBuilder lit, Vector3 from, Vector3 to)
        {
            for (int i = 1; i < Spans; i++)
            {
                lit.Color = new Color(1f, .72f, .38f, CityLights.Evening);
                lit.Box(Sag(from, to, i) + Vector3.down * .07f, Vector3.one * .085f);
            }
        }

        public static void Build(MeshBuilder mesh, ChunkContent.Kerb trade, bool distant = false)
        {
            Color cream = new Color(.82f, .71f, .48f);
            Color wood = new Color(.23f, .115f, .046f);
            Color iron = new Color(.062f, .064f, .053f);
            bool books = trade == ChunkContent.Kerb.Books;
            bool repairs = trade == ChunkContent.Kerb.Repairs;
            bool food = trade == ChunkContent.Kerb.Grocer;
            Color dye = books ? new Color(.075f, .17f, .29f) : repairs ? new Color(.53f, .24f, .038f) :
                food ? new Color(.06f, .24f, .132f) : new Color(.43f, .076f, .048f);
            void Piece(Color colour, float x, float y, float z, float w, float h, float d, float pitch = 0)
            {
                mesh.Color = colour;
                mesh.Box(new Vector3(x, y, z), new Vector3(w, h, d), Quaternion.Euler(pitch, 0, 0));
            }

            // Timber trestles, tie bars and sloping canvas stripes.
            for (int side = -1; side <= 1; side += 2)
            {
                Piece(wood, side * 1.58f, 1.27f, -1.9f, .11f, 2.85f, .11f);
                Piece(wood, side * 1.58f, 1.27f, .33f, .11f, 2.85f, .11f);
                Piece(wood, side * 1.58f, 2.64f, -.8f, .14f, .13f, 2.57f);
                Piece(wood, 0, 2.56f, -.8f + side * 1.14f, 3.29f, .12f, .13f);
                for (int i = -4; i <= 4; i++)
                {
                    Color stripe = (i & 1) == 0 ? dye : cream;
                    Piece(stripe, i * .423f, 2.97f, -.8f + side * .79f, .424f, .048f, 1.71f, side * 21);
                    Piece(stripe, i * .423f, 2.535f, -.8f + side * 1.58f, .424f, .26f, .05f);
                }
                Piece(iron, side * 1.29f, 2.28f, .31f, .034f, .61f, .034f);
                Piece(cream, side * 1.29f, 1.96f, .31f, .145f, .19f, .145f);
            }
            Piece(wood, 0, .03f, -.8f, 3.28f, .069f, 2.52f);
            if (distant)
            {
                Piece(dye * .54f, 0, 1.33f, -1.94f, 3.15f, 2.46f, .05f);
                Piece(wood, 0, .47f, -1.64f, 2.8f, .94f, .41f);
                return;
            }
            // Small produce boxes share the footprint of the stall, beside the cash desk.
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 1.22f;
                Piece(wood, x, .38f, -.046f, .53f, .72f, .61f);
                for (int k = 0; k < 3; k++)
                    Piece(cream, x, .14f + .24f * k, .27f, .53f, .045f, .028f);
                Piece(dye, x, .76f, -.046f, .56f, .14f, .64f);
                for (int k = 0; k < 6; k++)
                {
                    float u = x + (k % 3 - 1) * .166f;
                    float v = -.15f + .242f * (k / 3);
                    if (food)
                    {
                        mesh.Color = side > 0 ? new Color(.67f, .09f, .03f) : new Color(.54f, .62f, .08f);
                        mesh.Sphere(new Vector3(u, .896f, v), .094f * Vector3.one, 0, false);
                    }
                    else Piece(k % 2 == 0 ? dye : cream, u, .894f, v, .139f, .19f + .027f * (k % 3), .215f);
                }
            }
            Piece(iron, 0, 2.34f, .8f, 2.25f, .47f, .07f);
            Piece(dye, 0, 2.34f, .842f, 2.16f, .39f, .02f);
            PlanBuilder.Lettering(mesh, books ? "BOOKS" : repairs ? "REPAIRS" : food ? "GROCERY" : "TEXTILES",
                new Vector3(0, 2.34f, .86f), Vector3.forward, .26f);
            Piece(dye * .54f, 0, 1.33f, -1.94f, 3.15f, 2.46f, .05f);
            Piece(wood, 0, .47f, -1.64f, 2.8f, .94f, .41f);
            for (int row = 0; row < 3; row++)
            {
                float shelf = .97f + row * .432f;
                Piece(wood, 0, shelf - .03f, -1.66f, 2.86f, .06f, .48f);
                for (int i = 0; i < 12; i++)
                {
                    float x = (i - 5.5f) * .227f;
                    Color c = Color.Lerp(dye, cream, (i * 17 + row * 5) % 13 / 13f);
                    if (books)
                    {
                        float h = .23f + .03f * ((i + row) % 5);
                        Piece(c, x, shelf + h * .5f, -1.63f, .195f, h, .31f);
                        Piece(cream, x, shelf + .08f, -1.47f, .17f, .027f, .02f);
                    }
                    else if (repairs)
                    {
                        Piece(iron, x, shelf + .11f, -1.62f, .19f, .22f, .25f);
                        Piece(c, x, shelf + .25f, -1.62f, .205f, .062f, .28f);
                    }
                    else if (food)
                    {
                        mesh.Color = row == 0 ? new Color(.49f, .083f, .031f) : row == 1 ? dye : cream;
                        mesh.Cylinder(new Vector3(x, shelf, -1.6f), new Vector3(x, shelf + .26f, -1.6f), .094f, .094f, 7);
                        Piece(cream, x, shelf + .14f, -1.508f, .13f, .085f, .018f);
                    }
                    else if (i % 3 == 1)
                    {
                        Piece(c, x, shelf + .075f, -1.63f, .59f, .15f, .39f);
                        Piece(cream, x, shelf + .218f, -1.66f, .56f, .135f, .36f);
                    }
                }
            }
        }
    }
}
