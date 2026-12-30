using Afterfall.Domain.World;
using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    internal static partial class PlanBuilder
    {
        private static readonly Color Paper = new Color(.93f, .88f, .75f);

        // These are flat wall finishes. Usable objects have their own reservations and actions.
        private static void Display(PlanKit kit, PlanRoom room, Vector3 at, Vector3 face, float width, int seed, int index)
        {
            Vector3 right = Vector3.Cross(Vector3.up, face);
            Quaternion turn = Quaternion.LookRotation(face);
            MeshBuilder print = kit[Porcelain];
            Color accent = Enamels[seed % Enamels.Length];
            Vector3 Point(float x, float y, float z) => at + right * x + Vector3.up * y + face * z;
            void Panel(M surface, Color c, float x, float y, float w, float h, float z = .02f)
            {
                MeshBuilder board = kit[surface];
                board.Color = c;
                board.Box(Point(x, y, z * .5f), new Vector3(w, h, z), turn);
            }
            void Card(Color c, float x, float y, float w, float h, float z)
            {
                print.Color = c;
                print.Quad(Point(x - w * .5f, y - h * .5f, z), Point(x + w * .5f, y - h * .5f, z),
                    Point(x + w * .5f, y + h * .5f, z), Point(x - w * .5f, y + h * .5f, z));
            }
            int pick = (seed / 32 + index) % 5;
            if (StairHall(room) && index == 2)
            {
                Panel(Trim, Color.gray, 0, 1.92f, width, .86f, .036f);
                Card(Ink, 0, 1.92f, width - .04f, .82f, .04f);
                Card(accent, -.57f, 1.92f, .7f, .76f, .043f);
                Lettering(print, AddressWords.Floor(room.Floor), Point(-.57f, 1.92f, .046f), face, .36f);
                Lettering(print, "FLOOR", Point(.35f, 2.065f, .046f), face, .174f);
                Card(Paper, .35f, 1.92f, .97f, .012f, .043f);
                Lettering(print, "STAIRS", Point(.35f, 1.779f, .046f), face, .118f);
                return;
            }
            if (Workroom(room) && index != 2)
            {
                bool shop = room.Function == "shop" || room.Name == "Shop";
                string title = shop ? (index == 1 ? "PRODUCE" : "SPECIALS") :
                    room.Function == "office" ? (index == 1 ? "DUTY ROSTER" : "TEAM BOARD") :
                    room.Name == "Waiting" ? (index == 1 ? "WAITING AREA" : "VISITORS") :
                    index == 1 ? room.Name.ToUpperInvariant() : "INFORMATION";
                Panel(Wood, Color.white, 0, 1.91f, width, .96f, .042f);
                Card(shop ? Ink : accent * .64f, 0, 1.91f, width - .06f, .9f, .044f);
                Lettering(print, title, Point(0, 2.19f, .048f), face, Mathf.Min(.155f, 1.69f / Mathf.Max(1f, SignLetters.Width(title, false))));
                Card(shop ? Sun : Paper, 0, 2.025f, 1.7f, .014f, .048f);
                for (int i = 0; i < 5; i++)
                {
                    float x = (i - 2) * .329f;
                    if ((i + pick) % 5 == 0 && !shop) continue;
                    float y = 1.75f + .024f * ((i * 3 + pick) % 4);
                    Card(i == pick ? Sun : Paper, x, y, .264f, .39f, .05f);
                    Card(i == pick ? Rust : Ink, x, y + .107f, .211f, .059f, .052f);
                    for (int line = 0; line < 4; line++)
                        Card(Ink, x, y + .015f - line * .044f, line == 3 ? .11f : .204f, .012f, .053f);
                    Card(Rust, x, y + .17f, .026f, .026f, .054f);
                }
            }
            else if (index == 1 && room.Function != "hotel room" && !Workroom(room))
            {
                // A household's pinned photos, school notices or recipes. One pale rectangle
                // with just the corners of tape is left when a photograph has been taken away.
                Panel(Wood, Color.white, 0, 1.82f, width - .06f, .7f, .03f);
                Card(new Color(.54f, .33f, .18f), 0, 1.82f, width - .13f, .62f, .032f);
                for (int i = 0; i < 4; i++)
                {
                    float x = (i - 1.5f) * (width - .17f) / 4f;
                    float y = 1.82f + .038f * ((pick + i * 3) % 5 - 2);
                    bool missing = i == pick && (seed & 1) != 0;
                    Card(missing ? new Color(.67f, .47f, .3f) : Paper, x, y, .221f, .34f, .034f);
                    if (!missing)
                    {
                        if (i % 2 == 0)
                        {
                            Card(accent, x, y + .025f, .181f, .216f, .036f);
                            Card(Ink, x, y - .037f, .18f, .09f, .038f);
                            Card(Sun, x + .036f, y + .079f, .044f, .044f, .04f);
                        }
                        else for (int j = 0; j < 5; j++)
                            Card(j == 0 ? Rust : Ink, x, y + .096f - .046f * j, .157f, j == 0 ? .032f : .011f, .036f);
                    }
                    Card(missing ? Sail : Rust, x, y + .149f, missing ? .093f : .025f, .021f, .044f);
                }
            }
            else
            {
                // One panoramic print or a pair in a common mount, surrounded by a linen mat.
                float h = (pick & 1) == 1 ? .83f : 1f;
                Panel(Wood, Color.gray, 0, 1.92f, width, h, .046f);
                Card(Paper, 0, 1.92f, width - .052f, h - .052f, .048f);
                int prints = width > 1.4f && (pick & 1) == 0 ? 2 : 1;
                float size = (width - .2f) / prints;
                for (int i = 0; i < prints; i++)
                {
                    float x = (i - (prints - 1) * .5f) * size;
                    Card(accent, x, 1.92f, size - .06f, h - .21f, .05f);
                    Print(print, (pick + i) % Motifs, (seed & 1) == 0, (a, b, v) =>
                        Point(x + a * ((size - .06f) / .388f), 1.92f + b * ((h - .21f) / .536f), v));
                }
            }
            print.Color = Color.white;
        }
    }
}
