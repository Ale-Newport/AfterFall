using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    internal static partial class PlanBuilder
    {
        // Draw these details with the owner, inside its footprint. Taking the piece apart
        // removes the entire group and leaves the adjoining wall and floor intact.
        private static void Tabletop(PlanKit kit, BuildingPlan p, PlanDecor d, Vector3 o, Quaternion turn)
        {
            switch (d.Kind)
            {
                case "dining": case "desk": case "bench": case "sideboard": case "armchair":
                case "sofa": case "kitchen": case "prep": case "shop_rack":
                case "nightstand": case "whiteboard": case "bathtub": break;
                default: return;
            }
            PlanRoom room = p.RoomAt(d.Floor, d.X, d.Z);
            if (room == null) return;
            int id = (Scheme(p, room) ^ (d.Variant * 67 + Mathf.RoundToInt(d.X * 7 - d.Z * 13))) & 0x7fffffff;
            Color dye = Enamels[id % Enamels.Length];
            bool rushed = (Scheme(p, room) & 3) == 1;
            void Part(M material, Color tint, float x, float y, float z, float w, float h, float depth, float angle = 0, float bevel = 0)
            {
                MeshBuilder mesh = kit[material];
                mesh.Color = tint;
                mesh.Box(o + turn * new Vector3(x, y, z), new Vector3(w, h, depth),
                    angle == 0 ? turn : turn * Quaternion.Euler(0, angle, 0), bevel);
            }
            void Rim(Color tint, float x, float y, float z, float r0, float r1, float height)
            {
                MeshBuilder m = kit[Porcelain];
                m.Color = tint;
                Vector3 foot = o + turn * new Vector3(x, y, z);
                m.Cylinder(foot, foot + Vector3.up * height, r0, r1, 10);
            }
            void Papers(float x, float y, float z)
            {
                Part(Porcelain, dye, x, y + .014f, z, .255f, .028f, .27f, -6);
                Part(Porcelain, Paper, x, y + .031f, z, .206f, .006f, .248f, 4);
                Part(Porcelain, Ink, x, y + .035f, z - .078f, .168f, .003f, .028f, 4);
                if (rushed)
                {
                    Part(Porcelain, Paper, x + .036f, .019f, .049f, .226f, .006f, .20f, 36);
                    Part(Porcelain, Sail, x - .01f, .024f, .082f, .185f, .005f, .167f, -24);
                }
            }
            void Fold(float x, float y, float z, float width, float height)
            {
                Part(Fabric, dye, x, y + .025f, z - .102f, width, .052f, .22f, 0, .014f);
                Part(Fabric, dye, x, y - height * .5f, z, width, height + .031f, .034f, 0, .009f);
                Part(Fabric, Paper, x, y - height + .036f, z + .018f, width, .019f, .006f);
                Part(Fabric, dye * .67f, x - width * .23f, y - height * .5f, z + .018f, .021f, height, .008f);
            }

            void Sprigs(float x, float y, float z, bool dry)
            {
                var leaf = new Color(.26f, .43f, .16f);
                Rim(dye, x, y, z, .061f, .078f, .144f);
                Rim(Paper, x, y + .144f, z, .078f, .041f, .044f);
                Rim(dye, x, y + .188f, z, .041f, .039f, .046f);
                Rim(Ink, x, y + .234f, z, .032f, .032f, .002f);
                Vector3 root = o + turn * new Vector3(x, y + .232f, z);
                MeshBuilder bouquet = kit[Porcelain];
                for (int i = 0; i < (dry ? 5 : 8); i++)
                {
                    float angle = (i * 137.5f + id % 120) * Mathf.Deg2Rad;
                    Vector3 outwards = turn * new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                    Vector3 side = Vector3.Cross(Vector3.up, outwards);
                    Color foliage = dry ? Sail * .64f : leaf;
                    Vector3 tip = root + Vector3.up * (.153f + (i * 3 + id % 5) % 5 * .028f) + outwards * (.054f + .029f * (i % 3));
                    bouquet.Color = foliage * .69f;
                    bouquet.Cylinder(root, tip, .004f, .002f, 4);
                    Vector3 stem = Vector3.Lerp(root, tip, .47f);
                    Vector3 end = stem + outwards * .081f + Vector3.up * .016f;
                    Vector3 middle = (end + stem) * .5f + Vector3.up * .026f;
                    bouquet.Color = foliage;
                    bouquet.Quad(stem, middle + side * .019f, end, middle - side * .019f);
                    bouquet.Quad(stem, middle - side * .019f, end, middle + side * .019f);
                    bouquet.Color = dry ? Sun : i % 3 == 0 ? Paper : Rust;
                    Vector3 normal = (outwards + Vector3.up).normalized;
                    bouquet.Cylinder(tip, tip + normal * .028f, .012f, dry ? .016f : .039f, 6);
                    bouquet.Color = dry ? Rust : Sun;
                    bouquet.Cylinder(tip + normal * .028f, tip + normal * .037f, .013f, .009f, 6);
                }
                bouquet.Color = Color.white;
            }

            switch (d.Kind)
            {
                case "dining":
                    // The gap between the four existing placemats is 22 cm.
                    Part(Linen, dye, 0, .758f, 0, .194f, .006f, .8f);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Part(Linen, dye, 0, .677f, s * .402f, .194f, .166f, .007f);
                        Part(Linen, Paper, 0, .63f, s * .407f, .194f, .018f, .004f);
                        Part(Linen, Paper, s * .077f, .762f, 0, .011f, .003f, .8f);
                    }
                    Sprigs(0, .761f, 0, rushed || room.Household.Contains("Mechanic"));
                    break;
                case "desk":
                    WorkLight(kit, o, turn, dye);
                    Part(Wood, Sail, -.43f, .375f, .012f, .322f, .659f, .562f);
                    Part(Wood, Ink, -.43f, .026f, .012f, .27f, .052f, .507f);
                    for (int drawer = 0; drawer < 3; drawer++)
                    {
                        float y = .166f + drawer * .209f;
                        Part(Wood, Paper, -.43f, y, .297f, .309f, .20f, .019f, 0, .005f);
                        Part(Steel, Color.gray, -.43f, y + .048f, .309f, .102f, .04f, .007f);
                        Part(Porcelain, drawer == 0 ? dye : Paper, -.43f, y + .048f, .314f, .09f, .029f, .005f);
                        Part(Steel, Ink, -.43f, y - .018f, .333f, .135f, .013f, .013f);
                        for (int i = -1; i <= 1; i += 2)
                            Part(Steel, Ink, -.43f + i * .061f, y - .018f, .319f, .013f, .013f, .031f);
                    }
                    // A recessed screen, foot and keyboard. Leave the leading edge clear.
                    Part(Steel, Ink, 0, .985f, -.19f, .56f, .326f, .047f);
                    Part(Porcelain, Ink * .26f, 0, .986f, -.164f, .519f, .283f, .007f);
                    Part(Steel, Color.gray, 0, .795f, -.19f, .068f, .09f, .041f);
                    Part(Steel, Color.gray, 0, .759f, -.19f, .245f, .018f, .136f);
                    Part(Steel, Ink, .04f, .763f, .046f, .41f, .025f, .135f, rushed ? 12 : 0);
                    if (!rushed)
                        for (int i = 0; i < 4; i++) Part(Trim, Color.gray, .04f, .777f, .002f + i * .029f, .36f, .008f, .018f);
                    Papers(-.437f, .75f, -.083f);
                    Rim(dye, .51f, .75f, -.189f, .052f, .055f, .117f);
                    for (int i = -1; i < 2; i++) Part(Wood, i == 0 ? Rust : Paper, .51f + i * .02f, .904f, -.19f, .011f, .134f + .035f * i, .011f);
                    // Workstation, mouse and the slack of the cable behind the
                    // monitor. The tower sits in a cradle inside the desk legs.
                    Part(Steel, Ink, .462f, .289f, -.04f, .201f, .434f, .454f, 0, .009f);
                    Part(Trim, Color.gray, .46f, .063f, -.04f, .275f, .021f, .492f);
                    Part(Trim, Color.gray, .58f, .351f, -.04f, .017f, .57f, .32f);
                    Part(Steel, Ink, .462f, .394f, .191f, .159f, .047f, .016f);
                    for (int line = 0; line < 6; line++)
                        Part(Trim, Color.gray, .462f, .139f + line * .022f, .19f, .145f, .008f, .007f);
                    Part(Linen, Ink, .415f, .753f, .083f, .216f, .005f, .224f);
                    MeshBuilder mouse = kit[Steel];
                    mouse.Color = new Color(.58f, .62f, .66f);
                    mouse.Sphere(o + turn * new Vector3(.419f, .764f, .074f), new Vector3(.036f, .022f, .036f), 1);
                    Part(Steel, Color.gray, .419f, .768f, .096f, .066f, .029f, .074f, 0, .014f);
                    mouse.Color = Ink;
                    Vector3 Wire(float x, float y, float z) => o + turn * new Vector3(x, y, z);
                    MeshFactory.Tube(mouse, new[]
                    {
                        Wire(.419f, .768f, .056f), Wire(.419f, .759f, -.058f), Wire(.367f, .761f, -.18f),
                        Wire(.233f, .762f, -.221f), Wire(.145f, .766f, -.264f), Wire(.064f, .85f, -.217f)
                    }, .004f, 5);
                    break;
                case "sideboard":
                    Part(Porcelain, Paper, .35f, .97f, -.096f, .231f, .288f, .012f);
                    Part(Porcelain, dye, .35f, .97f, -.086f, .195f, .23f, .012f);
                    Part(Porcelain, Ink, .35f, .902f, -.078f, .195f, .094f, .007f);
                    Part(Porcelain, Sun, .30f, 1.029f, -.078f, .037f, .037f, .007f);
                    Papers(-.052f, .80f, -.048f);
                    for (int s = -1; s <= 1; s += 2)
                        Part(Steel, Paper, s * .108f, .62f, .244f, .091f, .019f, .031f);
                    if (room.Household.Contains("reader") || room.Household.Contains("Student") || Workroom(room))
                        for (int i = 0; i < 4; i++)
                        {
                            float h = .217f + .033f * ((i + id % 3) % 3);
                            Part(Fabric, i % 2 == 1 ? Rust : Paper, .56f + i * .052f, .80f + h * .5f, -.089f, .049f, h, .184f);
                        }
                    break;
                case "kitchen":
                case "prep":
                    if (d.Kind == "kitchen")
                    {
                        Part(Wood, Color.white, -.43f, .925f, -.061f, .49f, .031f, .271f, 6);
                        for (int j = 0; j < 3; j++) Rim(Paper, -.45f, .941f + .021f * j, -.044f, .09f, .108f, .021f);
                    }
                    if (d.Kind == "prep")
                    {
                        // An open recipe book, a bookmark and a crock of wooden spoons.
                        Part(Linen, Rust, .34f, .959f, 0, .39f, .02f, .285f);
                        for (int s = -1; s <= 1; s += 2)
                        {
                            float u = .34f + s * .092f;
                            Part(Porcelain, Paper, u, .981f, 0, .178f, .024f, .271f);
                            for (int row = 0; row < 5; row++)
                                Part(Porcelain, row == 0 ? dye : Ink, u, .995f, row * .042f - .094f,
                                    row == 4 ? .079f : .123f, .004f, row == 0 ? .032f : .008f);
                        }
                        Part(Linen, Rust, .34f, .993f, .098f, .013f, .006f, .151f);
                        Rim(dye, .751f, .915f, -.071f, .074f, .085f, .208f);
                        for (int j = -1; j <= 1; j++)
                        {
                            float u = .751f + j * .043f, z = -.071f + j * .037f;
                            Part(Wood, Color.white, u, 1.191f, z, .014f, .211f + j * .048f, .016f);
                            Part(Wood, Color.white, u, 1.315f + j * .023f, z, .064f, .084f, .024f, j * 40, .011f);
                        }
                    }
                    if (rushed || (id & 2) != 0) Fold(-.55f, .917f, .355f, .29f, .365f);
                    break;
                case "sofa":
                case "armchair":
                    if ((id & 1) == 0 || rushed) Fold(d.Kind == "sofa" ? .92f : -.352f, .70f, d.Kind == "sofa" ? .434f : .411f, .146f, .306f);
                    break;
                case "bench":
                    if (room.Name == "Waiting" || (id & 3) == 1) Papers(.536f, .47f, -.018f);
                    if (room.Name == "Waiting")
                    {
                        for (int s = -1; s <= 1; s += 2)
                        {
                            Part(Trim, Ink, s * .736f, .548f, 0, .026f, .157f, .357f);
                            Part(Wood, Color.white, s * .736f, .642f, 0, .07f, .048f, .396f, 0, .013f);
                        }
                        // A queue ticket caught under the side of the stack.
                        Part(Porcelain, Sun, .371f, .479f, .062f, .126f, .006f, .078f, 17);
                    }
                    break;
                case "whiteboard":
                    for (int i = 0; i < 5; i++)
                    {
                        Part(Trim, i == 1 ? Rust : Ink, -.68f, 1.9f - .166f * i, .023f, .46f, .018f, .005f);
                        Part(Trim, dye, .043f + i * .163f, 1.36f, .024f, .128f, .16f + .12f * ((i + id % 5) % 5), .006f);
                    }
                    break;
                case "shop_rack":
                    for (int i = 0; i < 3; i++)
                    {
                        float y = .27f + i * .5f;
                        Part(Trim, dye, 0, y - .018f, .35f, 2.26f, .046f, .014f);
                        for (int j = 0; j < 6; j++)
                        {
                            if ((i + j + id % 5) % 5 < (rushed ? 3 : 1)) continue;
                            float x = -.914f + .356f * j;
                            Part(Porcelain, j % 3 == 1 ? Sail : dye, x, y + .083f, -.076f, .32f, .166f, .39f);
                            Part(Porcelain, Paper, x, y + .077f, .12f, .16f, .068f, .01f);
                            Part(Porcelain, Paper, x, y - .017f, .364f, .13f, .033f, .01f);
                        }
                    }
                    break;
                case "bathtub":
                    if (p.Hillside)
                    {
                        Part(Fabric, Paper, .434f, .366f, .417f, .38f, .018f, .008f);
                        Part(Fabric, Paper, .434f, .405f, .417f, .38f, .011f, .008f);
                    }
                    break;
                case "nightstand":
                    if ((p.InteriorRevision == 3 || p.Hillside) && (d.Variant & 1) != 0)
                        Part(Porcelain, dye, 0, .63f, -.037f, .116f, .005f, .158f, rushed ? 16 : 0);
                    break;
            }
        }
    }
}
