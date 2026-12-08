using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The scripted tour's lamp scene, in the evening after the weather: a lantern post set down by the settlement's
    /// generator is wired to its grid and carries the cable on to a floor lamp set down beyond the generator's reach; both
    /// light while the generator runs, are named for themselves when looked at ("[E] Switch off Lantern Post"), go dark
    /// when switched off, and are packed up.
    /// </summary>
    public sealed partial class AutoTour
    {
        private IEnumerator LampScene(GameController gc, Settlement town)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            RemoveZombies(gc);
            if (!s.World.Clock.IsNight) SkipTo(gc, 21.0);
            // The generator runs: fuel it, and switch it on if the tour left it off.
            town.Gen.Generator.Fuel.TryAdd("fuel_can", 1);
            if (!town.Gen.Enabled) s.ToggleEnabled(town.Gen.Id);

            // Clear ground in a line out from the generator: the post 5.5 m off (in its cable's reach), the floor lamp 4 m
            // beyond the post, out of the generator's reach, so it must take its cable from the post.
            Vector3 g = town.Gen.Position.ToUnity();
            int solid = Layers.Mask(Layers.Structure, Layers.Prop, Layers.Resource, Layers.Vehicle);
            Vector3 postAt = Vector3.zero, floorAt = Vector3.zero;
            bool clear = false;
            for (int i = 0; i < 16 && !clear; i++)
            {
                float angle = i * Mathf.PI / 8f;
                Vector3 dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                postAt = Ground(gc, g + dir * 5.5f);
                floorAt = Ground(gc, g + dir * 9.5f);
                clear = !Physics.CheckSphere(postAt + Vector3.up, 1.2f, solid, QueryTriggerInteraction.Ignore)
                        && !Physics.CheckSphere(floorAt + Vector3.up, 1.2f, solid, QueryTriggerInteraction.Ignore)
                        && Mathf.Abs(postAt.y - g.y) < 1.5f && Mathf.Abs(floorAt.y - postAt.y) < 1.5f
                        && !s.World.StructuresNear(floorAt.ToSim(), 5f).Any(o => o.Power != null);
            }
            if (!clear)
            {
                postAt = FreeSpotNear(gc, g, 5.5f);
                floorAt = FreeSpotNear(gc, postAt, 4f);
            }
            Vector3 line = Flat(floorAt - postAt).normalized;
            StandAndLook(gc, (postAt + floorAt) * 0.5f + Vector3.Cross(Vector3.up, line) * 3f, (postAt + floorAt) * 0.5f);
            yield return Seconds(0.3f);
            var placed = new List<Structure>();
            var problems = new List<string>();
            foreach (string id in new[] { "lantern_post", "floor_lamp" })
            {
                Vector3 at = id == "lantern_post" ? postAt : floorAt;
                Grant(bag, id, 1);
                ItemDefinition item = s.Content.Items.Get(id);
                OpResult r = gc.Build.FromItemAt(s.Content.Building(FurnitureRules.BuildingOf(item.Furniture)), SlotOf(bag, id), Ground(gc, at), 0f, out Structure st);
                if (r.Ok && st != null) placed.Add(st);
                else problems.Add($"{id}: {r.Message}");
                yield return Seconds(0.3f);
            }
            Structure post = placed.FirstOrDefault(p => p.SourceItem == "lantern_post");
            Structure floor = placed.FirstOrDefault(p => p.SourceItem == "floor_lamp");
            Check(post != null && floor != null && post.DefId == FurnitureRules.PlacedPostLamp && floor.DefId == FurnitureRules.PlacedLamp,
                "Set down a lantern post and a floor lamp by the settlement's generator" + (problems.Count > 0 ? " (" + string.Join("; ", problems) + ")" : ""));
            if (post == null || floor == null)
            {
                foreach (Structure st in placed) s.Construction.PackUp(st, bag);
                yield break;
            }

            // Wired in, the post to the grid and the floor lamp to the post; with the generator running they light.
            yield return Seconds(1.5f);
            bool wired = s.World.PowerLinks.Any(l => l.Involves(post.Id)) && s.World.HasPowerLink(floor.Id, post.Id);
            Check(wired && post.Power.Powered && floor.Power.Powered,
                $"The post is wired to the grid and the floor lamp to the post ({wired}), and both are lit at {s.World.Clock.Hours24:0.0} h (post: {post.Power.Reason}; floor lamp: {floor.Power.Reason}; generator {town.Gen.Generator.Status})");
            StructureView view = gc.Sync.StructureViewOf(post.Id);
            string prompt = view != null ? view.Prompt(gc) : "";
            Check(prompt.StartsWith("[E] Switch off Lantern Post"), $"The post is named for itself: \"{prompt}\"");

            Vector3 mid = (post.Position.ToUnity() + floor.Position.ToUnity()) * 0.5f;
            Vector3 away = Flat(mid - town.Site);
            away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
            StandAndLook(gc, mid + away * 5f + Vector3.up * 0.2f, mid + Vector3.up * 1.1f);
            yield return Seconds(1.5f);
            yield return Capture("21e_lamps_at_night");

            // Switched off, the floor lamp goes dark; packed up, both come back whole and their cables with them.
            s.ToggleEnabled(floor.Id);
            yield return Seconds(1f);
            bool off = !floor.Power.Powered && floor.Power.Reason.Contains("Switched off");
            OpResult a = s.Construction.PackUp(post, bag), b = s.Construction.PackUp(floor, bag);
            Check(off && a.Ok && b.Ok && bag.Count("lantern_post") == 1 && bag.Count("floor_lamp") == 1
                  && !s.World.PowerLinks.Any(l => l.Involves(post.Id) || l.Involves(floor.Id)),
                $"Switched off, the floor lamp goes dark ({floor.Power.Reason}); both are packed up with their cables ({a.Message} {b.Message})");
            bag.TryRemove("lantern_post", bag.Count("lantern_post"));
            bag.TryRemove("floor_lamp", bag.Count("floor_lamp"));
        }
    }
}
