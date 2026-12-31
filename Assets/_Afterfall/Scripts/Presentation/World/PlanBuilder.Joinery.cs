using UnityEngine;

namespace Afterfall.Presentation
{
    internal static partial class PlanBuilder
    {
        private static void CabinetBase(PlanKit kit, Vector3 at, Quaternion turn, int variant)
        {
            MeshBuilder wood = kit[Wood], steel = kit[Steel];
            Vector3 Point(float x, float y, float z) => at + turn * new Vector3(x, y, z);
            wood.Color = new Color(.36f, .32f, .29f, .7f);
            wood.Box(Point(0, .055f, -.035f), new Vector3(1.745f, .11f, .504f), turn);
            wood.Box(Point(0, .413f, 0), new Vector3(1.8f, .606f, .58f), turn);
            wood.Color = Color.white;
            foreach (int side in new[] { -1, 1 })
            {
                wood.Box(Point(side * .884f, .489f, 0), new Vector3(.032f, .758f, .6f), turn);
                wood.Box(Point(0, .792f, side * .275f), new Vector3(1.74f, .152f, .032f), turn);
            }
            for (int i = -1; i <= 1; i++)
            {
                float x = i * .585f;
                float stain = .88f + ((variant + i + 4) & 3) * .056f;
                wood.Color = new Color(stain, stain, stain);
                wood.Box(Point(x, .49f, .3f), new Vector3(.574f, .739f, .023f), turn);
                wood.Color = new Color(.65f, .61f, .57f);
                wood.Box(Point(x, .49f, .313f), new Vector3(.478f, .624f, .006f), turn);
                wood.Color = new Color(stain, stain, stain, .94f);
                wood.Box(Point(x, .49f, .317f), new Vector3(.449f, .59f, .012f), turn);
                steel.Color = (variant & 1) == 0 ? new Color(1.55f, 1.18f, .63f) : Color.white;
                steel.Box(Point(x, .747f, .345f), new Vector3(.176f, .018f, .013f), turn);
                for (int s = -1; s <= 1; s += 2)
                    steel.Box(Point(x + .072f * s, .747f, .333f), new Vector3(.016f, .016f, .027f), turn);
            }
        }

        // A cutout in the worktop, a pressed steel bowl and a drainboard.
        // All dimensions stay within the run's existing clearance.
        internal static void Scullery(PlanKit kit, Vector3 at, Quaternion turn)
        {
            MeshBuilder stone = kit[Porcelain], metal = kit[Steel];
            Vector3 Point(float x, float y, float z) => at + turn * new Vector3(x, y, z);
            stone.Color = new Color(.89f, .88f, .84f);
            stone.Box(Point(-.392f, .889f, 0), new Vector3(1.056f, .042f, .64f), turn);
            stone.Box(Point(.792f, .889f, 0), new Vector3(.256f, .042f, .64f), turn);
            for (int s = -1; s <= 1; s += 2)
                stone.Box(Point(.4f, .889f, .26f * s), new Vector3(.528f, .042f, .12f), turn);
            metal.Color = new Color(.56f, .59f, .61f, .75f);
            metal.Box(Point(.4f, .736f, 0), new Vector3(.528f, .02f, .4f), turn);
            metal.Color = new Color(1.54f, 1.56f, 1.56f);
            for (int s = -1; s <= 1; s += 2)
            {
                metal.Box(Point(.4f + .255f * s, .825f, 0), new Vector3(.018f, .174f, .4f), turn);
                metal.Box(Point(.4f, .825f, .192f * s), new Vector3(.496f, .174f, .016f), turn);
                metal.Box(Point(.4f + .265f * s, .913f, 0), new Vector3(.044f, .012f, .442f), turn);
                metal.Box(Point(.4f, .913f, .203f * s), new Vector3(.488f, .012f, .036f), turn);
            }
            metal.Cylinder(Point(.4f, .745f, 0), Point(.4f, .75f, 0), .048f, .046f, 12);
            metal.Cylinder(Point(.4f, .91f, -.258f), Point(.4f, .986f, -.258f), .036f, .028f, 10);
            MeshFactory.Tube(metal, new[]
            {
                Point(.4f, .974f, -.258f), Point(.4f, 1.111f, -.258f), Point(.4f, 1.157f, -.243f),
                Point(.4f, 1.188f, -.201f), Point(.4f, 1.193f, -.129f), Point(.4f, 1.17f, -.079f),
                Point(.4f, 1.128f, -.067f)
            }, .014f, 8);
            metal.Box(Point(.447f, .976f, -.258f), new Vector3(.099f, .016f, .023f), turn);
            metal.Color = Color.white;
            for (int i = -3; i <= 3; i++)
                metal.Box(Point(.004f, .912f, i * .05f), new Vector3(.213f, .006f, .018f), turn);
            metal.Color = Ink;
            metal.Cylinder(Point(.4f, .749f, 0), Point(.4f, .752f, 0), .029f, .029f, 10);
        }
    }
}
