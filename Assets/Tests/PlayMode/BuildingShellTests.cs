using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.World;
using Afterfall.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace Afterfall.Tests.PlayMode
{
    /// <summary>The outsides of city buildings whose floors are not built yet.</summary>
    public class BuildingShellTests
    {
        // On a facade the vertex alpha says which joinery a house has. On any other material it is how much of the sky
        // reaches the surface, so a facade's code there paints the wall black.
        [TestCase("city_shed", 28f, 7f, 18f)]
        [TestCase("city_terrace", 14.4f, 7f, 10.8f)]
        [TestCase("city_midrise", 21.6f, 14f, 14.4f)]
        public void WallsOfAnUnbuiltBuildingAreNotBlack(string kind, float width, float height, float depth)
        {
            var block = new PropPlacement { Kind = kind, Position = new Vec3(1000f, 0f, 2000f), Size = new Vec3(width, height, depth), InteriorRevision = 5, MetreKey = true };
            BuildingPlan plan = BuildingPlans.Get(BuildingPlans.CityBlockPlanId(block));
            Assert.IsNotNull(plan, kind);
            var root = new GameObject("Shell");
            try
            {
                PlanBuilder.BuildShellPart(root.transform, plan, PlanBuilder.ShellPart.Above, -1, -1);
                int outside = 0;
                foreach (MeshFilter part in root.GetComponentsInChildren<MeshFilter>())
                {
                    Material material = part.GetComponent<Renderer>().sharedMaterial;
                    // 3 and more: the looks of the facade shader (CityLook), which read the alpha their own way.
                    if (!material.HasFloat("_ObjectSpace") || material.GetFloat("_ObjectSpace") > 2.5f) continue;
                    var colours = new List<Color>();
                    part.sharedMesh.GetColors(colours);
                    foreach (Color c in colours) Assert.Greater(c.a, 0.5f, $"{kind}: {material.name} lies in deep shade");
                    if (colours.Count > 0) outside++;
                }
                Assert.Greater(outside, 0, "nothing was looked at");
            }
            finally
            {
                Object.Destroy(root);
            }
        }
    }
}
