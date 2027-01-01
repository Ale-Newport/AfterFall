using Afterfall.Domain.World;
using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    internal static partial class PlanBuilder
    {
        private static readonly Color Paper = new Color(.93f, .88f, .75f);

        // A dead clock has no link to simulation time. Vary where the hands
        // stopped by address. Keep the whole case on the reserved wall patch.
        internal static void StoppedClock(PlanKit kit, Vector3 at, Vector3 face, int seed, bool civic)
        {
            Vector3 right = Vector3.Cross(Vector3.up, face), center = at + Vector3.up * 2.035f;
            Vector3 Plane(float depth) => center + face * depth;
            MeshBuilder body = kit[civic ? Wood : Trim], rim = kit[Trim], dial = kit[Porcelain];
            Color enamel = Enamels[seed % Enamels.Length];
            Color finish = civic ? Sun : Color.Lerp(enamel, Ink, .55f);
            float scale = civic ? 1f : .76f;
            Band(body, Plane(.003f), Plane(.044f), face, .36f * scale, .369f * scale,
                civic ? Color.white : enamel, 32);
            Band(body, Plane(.044f), Plane(.064f), face, .369f * scale, .327f * scale,
                civic ? Sail : finish, 32);
            Band(rim, Plane(.064f), Plane(.071f), face, .327f * scale, .305f * scale, finish, 32);
            Band(rim, Plane(.071f), Plane(.053f), face, .305f * scale, .299f * scale, Ink, 32);
            Band(dial, Plane(.053f), Plane(.053f), face, .299f * scale, 0, civic ? Paper : Color.white, 32);

            void Stroke(float angle, float inner, float outer, float width, float depth, Color color)
            {
                Vector3 radial = (right * Mathf.Sin(angle) + Vector3.up * Mathf.Cos(angle)) * scale;
                Vector3 half = Vector3.Cross(radial, face) * (.5f * width);
                Vector3 a = Plane(depth) + radial * inner, b = Plane(depth) + radial * outer;
                dial.Color = color;
                dial.Quad(a - half, a + half, b + half, b - half);
            }
            for (int i = 0; i < 60; i++)
            {
                bool hour = i % 5 == 0;
                Stroke(i * Mathf.PI / 30f, hour ? .226f : .265f, .281f,
                    hour ? (i % 15 == 0 ? .032f : .018f) : .005f, .055f, Ink);
            }
            float minute = (seed % 60) * Mathf.PI / 30f;
            Stroke((seed / 60 % 12) * Mathf.PI / 6f + minute / 12f, -.032f, .164f, .032f, .058f, Ink);
            Stroke(minute, -.056f, .238f, .017f, .061f, Ink);
            Stroke((seed / 720 % 60) * Mathf.PI / 30f, -.064f, .247f, .008f, .064f, Rust);
            dial.Color = Rust;
            dial.Cylinder(Plane(.057f), Plane(.067f), .022f * scale, .018f * scale, 10);
            dial.Color = Color.white;
        }

        // These are flat wall finishes. Usable objects have their own reservations and actions.
        private static void Display(PlanKit kit, PlanRoom room, Interior style, Vector3 at, Vector3 face, float width, int seed, int index)
        {
            Vector3 right = Vector3.Cross(Vector3.up, face);
            Quaternion turn = Quaternion.LookRotation(face);
            MeshBuilder print = kit[Porcelain];
            Color accent = Palette(style, Enamels[seed % Enamels.Length]);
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
            if ((style == Interior.Reading || style == Interior.Civic) &&
                (index == 2 || (room.X1 - room.X0) * (room.Z1 - room.Z0) <= 24f))
            {
                bool books = style == Interior.Reading;
                if (books && width > 4f)
                {
                    width = 1.92f;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float center = side * 1.63f;
                        Panel(Wood, Color.white, center, 1.91f, 1.2f, 1f, .042f);
                        for (int row = 0; row < 3; row++)
                        {
                            float shelf = 1.46f + row * .31f;
                            Card(Ink, center, shelf + .132f, 1.12f, .27f, .044f);
                            MeshBuilder ledge = kit[Wood];
                            ledge.Color = Color.white;
                            ledge.Box(Point(center, shelf - .012f, .059f), new Vector3(1.16f, .024f, .06f), turn);
                            int pattern = seed % 97 + side * 7 + row * 17 + 10;
                            float x = center - .54f;
                            for (int j = 0; j < 15; j++)
                            {
                                int key = pattern + j * 13 + j * j;
                                float w = .045f + key % 7 * .008f;
                                if (x + w > center + .55f) break;
                                float h = .17f + key % 9 * .01f;
                                // The ends sit in shadow behind proud cloth spines.
                                // One folded strip per book, with no hidden back faces.
                                float depth = .066f + key % 5 * .004f;
                                Color cloth = Enamels[key % Enamels.Length] * (.6f + .1f * (key % 4));
                                float a = x + .008f, b = x + w - .008f;
                                print.Color = cloth;
                                print.Quad(Point(a, shelf, depth), Point(b, shelf, depth),
                                    Point(b, shelf + h, depth), Point(a, shelf + h, depth));
                                print.Color = cloth * .68f;
                                print.Quad(Point(x + .002f, shelf, .044f), Point(a, shelf, depth),
                                    Point(a, shelf + h, depth), Point(x + .002f, shelf + h, .044f));
                                print.Quad(Point(b, shelf, depth), Point(x + w - .002f, shelf, .044f),
                                    Point(x + w - .002f, shelf + h, .044f), Point(b, shelf + h, depth));
                                print.Color = Sail;
                                print.Quad(Point(a, shelf + h, .044f), Point(a, shelf + h, depth),
                                    Point(b, shelf + h, depth), Point(b, shelf + h, .044f));
                                if (key % 3 != 0) Card(Paper, x + w * .5f, shelf + .04f, w * .6f, .02f, depth + .001f);
                                Card(Sun, x + w * .5f, shelf + h - .027f, b - a, .009f, depth + .001f);
                                x += w;
                            }
                        }
                    }
                }
                Panel(Wood, Color.white, 0, 1.91f, width, .86f, .042f);
                Card(accent * .55f, 0, 1.91f, width - .06f, .8f, .044f);
                Card(Sun, 0, 2.26f, width - .14f, .012f, .046f);
                Card(Sun, 0, 1.56f, width - .14f, .012f, .046f);
                // Open book or the colonnade of the town hall.
                float icon = .58f;
                if (books)
                {
                    for (int j = -1; j <= 1; j += 2)
                    {
                        Card(Paper, icon + j * .115f, 1.91f, .205f, .32f, .048f);
                        Card(Sun, icon + j * .125f, 1.73f, .233f, .02f, .048f);
                        for (int k = 0; k < 4; k++)
                            Card(accent, icon + j * .115f, 2f - k * .055f, .14f, .012f, .05f);
                    }
                }
                else
                {
                    for (int k = 0; k < 4; k++) Card(Paper, icon - .15f + k * .1f, 1.89f, .053f, .26f, .048f);
                    Card(Paper, icon, 1.72f, .48f, .04f, .048f);
                    Card(Paper, icon, 2.05f, .46f, .025f, .048f);
                    print.Color = Paper;
                    print.Tri(Point(icon - .24f, 2.08f, .048f), Point(icon + .24f, 2.08f, .048f), Point(icon, 2.19f, .048f));
                }
                string title = books ? "LIBRARY" : "TOWN HALL";
                string use = room.Name == "Reading" ? "READING ROOM" : room.Name == "Waiting" ? "PUBLIC SERVICES" : room.Name.ToUpperInvariant();
                Lettering(print, title, Point(-.27f, 2.025f, .048f), face, .145f);
                Lettering(print, use, Point(-.27f, 1.814f, .048f), face, Mathf.Min(.09f, 1.07f / Mathf.Max(1f, SignLetters.Width(use, false))), Sun);
            }
            else if (style == Interior.Drafting && index == 1)
            {
                // A pinned floor drawing with bays, a central spine and two work tables.
                Panel(Trim, Color.gray, 0, 1.92f, width, .99f, .038f);
                Card(Paper, 0, 1.92f, width - .052f, .94f, .04f);
                Card(accent * .54f, .25f, 1.92f, 1.25f, .85f, .042f);
                // Double corridor line, breaks for doors and a stair core in the north bay.
                for (int j = -1; j <= 1; j += 2)
                {
                    Card(Paper, .25f + j * .55f, 1.92f, .012f, .67f, .044f);
                    Card(Paper, .25f, 1.92f + j * .33f, 1.1f, .012f, .044f);
                    Card(Paper, .25f + j * .13f, 1.92f + j * .20f, .012f, .26f, .044f);
                    for (int bay = 0; bay < 4; bay++)
                    {
                        float x = -.16f + .27f * bay;
                        Card(Paper, x, 1.92f + j * .067f, .197f, .012f, .044f);
                        Card(Sun, x, 1.92f + j * .33f, .116f, .022f, .046f);
                    }
                }
                for (int j = 0; j < 8; j++)
                    Card(Paper, .66f, 2.013f + j * .029f, .22f, .009f, .044f);
                Card(Paper, .54f, 2.12f, .012f, .26f, .044f);
                Card(Paper, .065f, 2.12f, .012f, .26f, .044f);
                Card(Paper, .54f, 1.72f, .19f, .065f, .044f);
                Card(Paper, -.1f, 2.12f, .069f, .15f, .044f);
                for (int j = 0; j < 3; j++)
                {
                    Card(j == 1 ? Sun : Ink, -.65f, 2.15f - j * .218f, .33f, .14f, .044f);
                    Card(accent, -.65f, 2.06f - j * .218f, .32f, .012f, .045f);
                }
                Lettering(print, "PLAN", Point(-.65f, 1.561f, .048f), face, .086f, Ink);
            }
            else if (style == Interior.Gallery && index == 1)
            {
                // A triptych, in the same reservation as the old noticeboard.
                for (int j = -1; j <= 1; j++)
                {
                    float x = j * .615f;
                    Panel(Wood, Color.gray, x, 1.92f, .57f, .92f, .042f);
                    Card(Paper, x, 1.92f, .53f, .88f, .044f);
                    Card(accent, x, 1.92f, .45f, .78f, .046f);
                    Print(print, (pick + j + Motifs) % Motifs, false,
                        (a, b, v) => Point(x + a * 1.16f, 1.92f + b * 1.45f, v));
                }
            }
            else if (Workroom(room) && index != 2)
            {
                bool shop = room.Function == "shop" || room.Name == "Shop";
                string title = shop ? (index == 1 ? "PRODUCE" : "SPECIALS") :
                    style == Interior.Ledger ? "ACCOUNTS" : style == Interior.Clinical ? "PATIENT CARE" :
                    style == Interior.School ? "SCHOOL NEWS" : room.Function == "office" ? "DUTY ROSTER" :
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
