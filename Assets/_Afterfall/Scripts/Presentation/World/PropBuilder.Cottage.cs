using Afterfall.Domain.World;
using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    public static partial class PropBuilder
    {
        // A shared kit per siding variant. The medicine basin and moving door are seeded structures.
        private static void BathroomAndLounge(PropKit kit, Building b, int variant)
        {
            float floor = b.FloorY;
            var glaze = kit[WhitePaint];
            var metal = kit[Steel];
            var dark = kit[DarkMetal];
            var tile = kit[Mat(PropSurfaces.FloorTiles, new Color(.68f, .8f, .78f))];
            var cloth = kit[Mat(Surface.Fabric, HouseAccent[variant])];
            var wood = kit[b.Trim];
            var accent = variant % 2 == 0 ? new Color(.12f, .33f, .35f) : new Color(.45f, .22f, .12f);
            Vector3 P(float x, float y, float z) => new Vector3(x, floor + y, z);
            float wall = CottageBathroom.WallX, door = CottageBathroom.DoorZ;
            float left = -b.HalfX + b.Th;
            tile.Color = Color.white;
            tile.Box(P(-2.78f, .008f, 1.07f), new Vector3(1.96f, .014f, 3.38f));
            tile.Box(P(left + .012f, .7f, 1.07f), new Vector3(.022f, 1.4f, 3.37f));
            tile.Box(P(-2.78f, 1.07f, -.606f), new Vector3(1.96f, 2.14f, .022f));
            glaze.Color = accent;
            glaze.Box(P(left + .025f, 1.39f, 1.07f), new Vector3(.027f, .08f, 3.37f));
            wood.Color = Tone(.87f);
            for (int edge = -1; edge <= 1; edge += 2)
                wood.Box(P(wall, 1.15f, door + edge * .85f), new Vector3(.175f, 2.3f, .09f));
            wood.Box(P(wall, 2.35f, door), new Vector3(.175f, .1f, 1.8f));

            float x = CottageBathroom.ShowerX, z = CottageBathroom.ShowerZ;
            glaze.Color = Tone(.96f);
            glaze.Box(P(x, .05f, z), new Vector3(CottageBathroom.Tray, .08f, CottageBathroom.Tray), null, .027f);
            dark.Color = Tone(.72f);
            dark.Box(P(x, .092f, z), new Vector3(.12f, .006f, .12f));
            metal.Color = Color.white;
            metal.Box(P(x, 1.53f, -.55f), new Vector3(.035f, 1.24f, .035f));
            metal.Box(P(x, 2.13f, -.33f), new Vector3(.045f, .045f, .46f));
            metal.Cylinder(P(x, 2.05f, -.11f), P(x, 2.11f, -.11f), .107f, .067f, 12);
            metal.Box(P(x, .97f, -.5f), new Vector3(.34f, .08f, .11f), null, .015f);
            // The shower opens towards the shared standing space along the east wall.
            var glass = kit[Glass];
            glass.Color = new Color(.55f, .8f, .76f);
            glass.Box(P(x, 1.05f, z + .46f), new Vector3(.93f, 1.94f, .025f));
            metal.Box(P(x + .46f, 1.04f, z + .46f), new Vector3(.035f, 2f, .04f));
            metal.Box(P(x, 2.03f, z + .46f), new Vector3(.96f, .035f, .04f));

            x = CottageBathroom.ToiletX;
            z = CottageBathroom.ToiletZ;
            glaze.Color = Tone(.97f);
            glaze.Box(P(x - .225f, .55f, z), new Vector3(.18f, .47f, .43f), null, .035f);
            glaze.Box(P(x, .18f, z), new Vector3(.34f, .31f, .28f), null, .044f);
            glaze.Box(P(x + .08f, .345f, z), new Vector3(.48f, .19f, .39f), null, .065f);
            dark.Box(P(x + .08f, .45f, z), new Vector3(.47f, .035f, .39f), null, .016f);
            glaze.Box(P(x + .08f, .478f, z), new Vector3(.47f, .028f, .39f), null, .012f);
            metal.Box(P(x - .225f, .79f, z), new Vector3(.07f, .014f, .1f));
            z = CottageBathroom.SinkZ;
            dark.Box(P(left + .046f, 1.64f, z), new Vector3(.05f, .84f, .69f));
            metal.Box(P(left + .075f, 1.64f, z), new Vector3(.016f, .78f, .63f));
            glaze.Box(P(left + .096f, 2.14f, z), new Vector3(.14f, .1f, .68f), null, .025f);
            metal.Box(P(-1.89f, 1.38f, 2.22f), new Vector3(.05f, .04f, .75f));
            cloth.Color = Tone(.86f);
            cloth.Box(P(-1.92f, 1.08f, 2.22f), new Vector3(.06f, .66f, .53f), null, .022f);

            // Leave the full 95 degree swing and the original kitchen and bedroom approaches clear.
            cloth.Color = Tone(.83f);
            cloth.Box(P(-.74f, .25f, 2.32f), new Vector3(1.72f, .37f, .79f), null, .05f);
            cloth.Box(P(-.74f, .67f, 2.59f), new Vector3(1.7f, .6f, .19f), null, .05f);
            for (int i = 0; i < 2; i++)
            {
                cloth.Color = Tone(.93f - .12f * i);
                cloth.Box(P(-1.11f + .74f * i, .48f, 2.21f), new Vector3(.72f, .13f, .57f), null, .042f);
                cloth.Box(P(-1.52f + 1.56f * i, .53f, 2.3f), new Vector3(.14f, .32f, .72f), null, .04f);
            }
            cloth.Color = accent;
            cloth.Box(P(-.53f, .009f, .83f), new Vector3(1.95f, .014f, 1.5f));
        }
    }
}
