using System.Collections.Generic;
using System.Linq;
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
        [Test]
        public void LiftArrivalClearsTheOldCapBeforeTheFirstStep()
        {
            var block = new PropPlacement { Kind = "city_tower", Position = new Vec3(1403f, 0f, 6966f), Size = new Vec3(21.6f, 65.7f, 18f) };
            BuildingPlan plan = BuildingPlans.Get(BuildingPlans.CityBlockPlanId(block));
            var shell = new GameObject("Above floor 1");
            try
            {
                shell.transform.position = new Vector3(164f, 300f, -82f);
                PlanBuilder.BuildShellPart(shell.transform, plan, PlanBuilder.ShellPart.Above, 0, 1);
                StreamedMeshes.TakeOwnership(shell);
                Physics.SyncTransforms();
                Vector3 foot = shell.transform.position + Vector3.up * (plan.FloorY(2) + .05f);
                bool Blocked() => Physics.CheckCapsule(foot + Vector3.up * .45f, foot + Vector3.up * 1.6f, .3f,
                    ~0, QueryTriggerInteraction.Ignore);
                Assert.IsTrue(Blocked(), "The upper shell must close the unbuilt floor.");
                CityBuildingViews.RetirePart(shell);
                Assert.IsFalse(Blocked(), "A retired cap still blocks the room on the arrival frame.");
            }
            finally
            {
                if (shell != null && shell.activeSelf) Object.Destroy(shell);
            }
        }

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

        // No facade paints them, so they have to be in the mesh: from the street, on the shell and with the rooms behind them.
        [TestCase("city_shed", 28f, 7f, 18f, 5)]
        [TestCase("city_church", 14f, 13f, 30f, 3)]
        public void AnUnbuiltHallHasItsWindows_AndNothingOnItsRoofThatTheStreetDoesNotShow(string kind, float width, float height, float depth, int revision)
        {
            var block = new PropPlacement { Kind = kind, Position = new Vec3(1000f, 0f, 2000f), Size = new Vec3(width, height, depth), InteriorRevision = revision, MetreKey = revision == 5 };
            BuildingPlan plan = BuildingPlans.Get(BuildingPlans.CityBlockPlanId(block));
            Assert.IsNotNull(plan, kind);
            var root = new GameObject("Shell");
            try
            {
                PlanBuilder.BuildShellPart(root.transform, plan, PlanBuilder.ShellPart.Above, -1, -1);
                List<Vector3> corners = Corners(root);
                List<PlanWindow> windows = PlanWindows.On(plan, 0).ToList();
                Assert.Greater(windows.Count, 3);
                foreach (PlanWindow w in windows)
                {
                    var way = new Vector3(w.OutX, 0f, w.OutZ);
                    Vector3 sill = new Vector3(w.X, plan.FloorY(0) + w.Opening.Bottom, w.Z) + way * (w.Wall.Thickness * 0.5f + 0.01f), aside = Vector3.Cross(Vector3.up, way) * (w.Width * 0.5f);
                    foreach (Vector3 corner in new[] { sill - aside, sill + aside, sill - aside + Vector3.up * (w.Opening.Top - w.Opening.Bottom) })
                        Assert.IsTrue(corners.Any(c => (c - corner).sqrMagnitude < 0.0005f), $"{kind}: no glass in the window {w.Key} at {corner}");
                }
                for (int i = root.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(root.transform.GetChild(i).gameObject);
                PlanBuilder.BuildShellPart(root.transform, plan, PlanBuilder.ShellPart.Roof, -1, -1);
                Assert.Less(Corners(root).Max(c => c.y), plan.TotalHeight + 0.3f, kind + ": something stands on the roof");
            }
            finally
            {
                Object.Destroy(root);
            }
        }

        private static List<Vector3> Corners(GameObject root)
        {
            var all = new List<Vector3>();
            var some = new List<Vector3>();
            foreach (MeshFilter part in root.GetComponentsInChildren<MeshFilter>())
            {
                part.sharedMesh.GetVertices(some);
                all.AddRange(some.Select(part.transform.TransformPoint));
            }
            return all;
        }
    }
}
