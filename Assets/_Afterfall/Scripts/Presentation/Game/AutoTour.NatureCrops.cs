using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>The countryside's plants of the table: every form of crop, young and ripe, and a berry bush before and after picking.</summary>
    public sealed partial class AutoTour
    {
        private IEnumerator NatureCrops(GameController gc)
        {
            GameSession s = gc.Session;
            WorldLayout layout = s.World.Layout;
            SteadyBody(gc);
            SkipTo(gc, 10.5);
            gc.Player.Rig.SetVisible(false);
            Vec3 farm = layout.Chunks is BasinWorld basin && basin.IsCoast ? new Vec3(5400f, 0f, 4350f) : s.Player.Position;
            yield return Visit(gc, layout.Ground(farm.X, farm.Z).ToUnity(), "the farmland");
            Vector3 middle = Ground(gc, gc.Player.transform.position);
            // The woods grow round the camera.
            Aim(gc, middle + new Vector3(0f, 1.9f, -6.2f), middle, 52f);
            yield return Seconds(1f);
            yield return Until(() => gc.Woods.Settled, 30f);
            // Seed potatoes teach farming, and a hoe breaks the ground.
            Grant(s.Player.Inventory, "seed_potato", 1);
            Grant(s.Player.Inventory, "garden_hoe", 2);
            yield return Seconds(2f);
            string[] seeds = { "seed_potato", "wheat_seed", "corn_seed", "pumpkin_seed", "marigold_seed" };
            var plots = new List<Structure>();
            for (int i = 0; i < seeds.Length; i++)
            {
                Structure plot = null;
                yield return Construct(gc, "tilled_plot", middle + new Vector3((i - 2f) * 2.5f, 0f, 4f), x => plot = x, 0f, 6f);
                if (plot == null) continue;
                Grant(s.Player.Inventory, seeds[i], 3);
                s.PlantCrop(plot.Id, seeds[i]);
                plot.Crop.Water = 100f;
                plots.Add(plot);
            }
            Check(plots.Count == seeds.Length && plots.All(p => p.Crop.Planted), $"{plots.Count(p => p.Crop.Planted)} of {seeds.Length} plots are sown, one for every form of crop");
            if (plots.Count == 0) yield break;
            Vector3 centre = Vector3.zero;
            foreach (Structure p in plots) centre += p.Position.ToUnity() / plots.Count;
            foreach ((float growth, string name) in new[] { (0.1f, "nature_59_crops_just_up"), (0.35f, "nature_60_crops_young"), (0.7f, "nature_60b_crops_green"), (1f, "nature_61_crops_ripe") })
            {
                foreach (Structure p in plots) p.Crop.Growth = growth;
                yield return Seconds(1f);
                Aim(gc, centre + new Vector3(0f, 1.9f, -6.2f), centre + Vector3.up * 0.4f, 52f);
                yield return Capture(name);
            }
            // Across the farm on the weakest computer: sown the day before, and ripe.
            int level = QualitySettings.GetQualityLevel();
            QualitySettings.SetQualityLevel(0, true);
            foreach (float growth in new[] { 0.1f, 1f })
            {
                foreach (Structure p in plots) p.Crop.Growth = growth;
                yield return Seconds(1f);
                Vector3 off = Ground(gc, centre + new Vector3(0f, 0f, -30f)) + Vector3.up * 1.7f;
                Aim(gc, off, centre + Vector3.up * 0.4f, 60f);
                yield return Seconds(0.5f);
                Check(plots.All(p => gc.Sync.StructureViewOf(p.Id).GetComponentsInChildren<MeshRenderer>().Any(r => r.isVisible && r.sharedMaterial == WoodsKit.Crown)), $"All plots show what grows on them from 30 m on Low, {growth * 100f:0}% grown");
                yield return Capture(growth < 1f ? "nature_65_just_up_from_30_m_low" : "nature_66_ripe_from_30_m_low");
            }
            // From the strategic view on Low, where the first leaves once vanished.
            foreach (Structure p in plots) p.Crop.Growth = 0.35f;
            var brain = gc.CameraRig.Camera.GetComponent<Unity.Cinemachine.CinemachineBrain>();
            brain.enabled = true;
            gc.SetTactical(true);
            gc.CameraRig.Tactical.Focus(centre, 20f);
            yield return Seconds(2f);
            yield return Capture("nature_67_young_strategic_low");
            gc.SetTactical(false);
            yield return Seconds(1f);
            brain.enabled = false;
            foreach (Structure p in plots) p.Crop.Growth = 1f;
            QualitySettings.SetQualityLevel(level, true);
            QualitySettings.vSyncCount = 0;
            yield return Seconds(1f);
            for (int i = 0; i < plots.Count; i++)
            {
                Vector3 at = plots[i].Position.ToUnity();
                Aim(gc, at + new Vector3(0.7f, 1.35f, -1.9f), at + Vector3.up * 0.35f, 50f);
                yield return Capture("nature_62_crop_" + (CropKindName(s, plots[i])));
            }

            // The nearest berries.
            ResourceNodeState bush = s.World.ResourceNodes.Values.Where(n => n.DefId == "bush_berry" && !n.Depleted).OrderBy(n => Vec3.DistanceXZ(n.Position, s.Player.Position)).FirstOrDefault();
            if (bush == null) yield break;
            yield return Visit(gc, bush.Position.ToUnity() + new Vector3(3f, 0f, 3f), "a berry bush");
            yield return Until(() => gc.Woods.Settled, 30f);
            Vector3 berries = Ground(gc, bush.Position.ToUnity());
            Aim(gc, berries + new Vector3(1.1f, 1.45f, -2f), berries + Vector3.up * 0.55f, 50f);
            yield return Capture("nature_63_berries");
            int had = s.Player.Inventory.Count("berries");
            for (int tries = 0; tries < 8 && !bush.Depleted; tries++)
            {
                s.Harvest(bush.Id);
                yield return Seconds(1f);
            }
            Check(bush.Depleted, $"The bush is picked: berries {had} -> {s.Player.Inventory.Count("berries")}");
            yield return Seconds(1f);
            yield return Capture("nature_64_picked");
        }

        private static string CropKindName(GameSession s, Structure plot) => s.Farming.PlanOf(plot).Form;
    }
}
