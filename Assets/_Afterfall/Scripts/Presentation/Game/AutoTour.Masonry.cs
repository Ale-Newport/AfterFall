using System.Collections;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Crafting;
using Afterfall.Domain.Items;
using Afterfall.Domain.Weather;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The scripted tour's masonry scene: a brick house on a foundation (two brick walls, a glazed window wall, a doorway
    /// and a tiled roof) with a brick fireplace lit inside and potatoes planted in a clay pot by the window; a quern that
    /// mills wheat sheaves into flour; a sandbag wall and a barbed wire fence, and a folding barricade set up from the
    /// backpack and folded away again.
    /// </summary>
    public sealed partial class AutoTour
    {
        private IEnumerator MasonryScene(GameController gc, Settlement town)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            var before = new Dictionary<string, int>();
            foreach (KeyValuePair<string, int> kv in bag.Totals()) before[kv.Key] = kv.Value;

            Structure foundation = null;
            yield return Construct(gc, "foundation", town.Site + new Vector3(12f, 0f, -26f), x => foundation = x);
            if (foundation == null) yield break;
            Vector3 c = foundation.Position.ToUnity();
            Structure hearth = null, pot = null, door = null, glazed = null, roof = null;
            var walls = new List<Structure>();
            // Free-standing pieces go on the floor before the roof covers it: the fireplace backs onto the far wall.
            yield return Construct(gc, "fireplace", c + new Vector3(0f, 0f, 0.75f), x => hearth = x, 0f, 0.5f, 180f);
            yield return Construct(gc, "clay_pot_planter", c + new Vector3(-0.9f, 0f, -0.75f), x => pot = x, 0f, 0.6f);
            yield return Construct(gc, "brick_wall", c + new Vector3(0f, 0f, 1.4f), x => walls.Add(x), 0f, 0.5f);
            yield return Construct(gc, "brick_wall", c + new Vector3(1.4f, 0f, 0f), x => walls.Add(x), 0f, 0.5f);
            yield return Construct(gc, "glazed_window_wall", c + new Vector3(-1.4f, 0f, 0f), x => glazed = x, 0f, 0.5f);
            yield return Construct(gc, "doorway", c + new Vector3(0f, 0f, -1.4f), x => door = x, 0f, 0.5f);
            yield return Construct(gc, "tiled_roof", c, x => roof = x, 0f, 0.5f);
            Check(walls.Count == 2 && glazed != null && door != null && roof != null,
                $"A brick house: {walls.Count} brick walls, {(glazed != null ? "a" : "no")} glazed window, {(door != null ? "a" : "no")} doorway and {(roof != null ? "a" : "no")} tiled roof on a foundation " +
                $"(a brick wall takes {s.Content.Building("brick_wall").MaxHealth:0} damage, a wooden one {s.Content.Building("wall").MaxHealth:0})");
            Vector3 floor = c + Vector3.up * (s.Content.Building("foundation").SizeY + 0.05f);
            Check(s.ClimateAt((floor + new Vector3(0.6f, 0.5f, -0.6f)).ToSim()).Sheltered, "The tiled roof shelters the room under it");
            yield return Seconds(0.5f);
            StandAndLook(gc, c + new Vector3(-6f, 0f, -6.5f), c + new Vector3(0f, 1.5f, 0f));
            yield return Seconds(0.8f);
            yield return Capture("20k_a_brick_house");

            // A clay pot of potatoes by the window: planted and watered by hand, because no rain falls indoors.
            if (pot != null)
            {
                StandAndLook(gc, floor + new Vector3(0.3f, 0f, -0.6f), pot.Position.ToUnity());
                yield return null;
                Grant(bag, "seed_potato", 1);
                Grant(bag, "water_bottle", 1);
                OpResult planted = s.PlantCrop(pot.Id);
                OpResult watered = s.WaterCrop(pot.Id);
                Check(planted.Ok && watered.Ok && !Climate.IsExposed(s.World, s.Content, pot), $"Potatoes planted in a clay pot indoors and watered by hand ({planted.Message} {watered.Message})");
            }

            // The fireplace, laid with logs and lit with a lighter from inside the room.
            if (hearth != null)
            {
                StandAndLook(gc, floor + new Vector3(0.5f, 0f, -0.5f), hearth.Position.ToUnity() + Vector3.up * 0.5f);
                yield return null;
                hearth.Heater.Fuel.TryAdd("wood", 2);
                Grant(bag, "lighter", 1);
                OpResult lit = OpResult.Fail("none", "not tried");
                for (int i = 0; i < 10 && !hearth.Enabled; i++)
                {
                    s.Player.NextActionTime = 0;
                    lit = s.LightFire(hearth.Id);
                }
                yield return Seconds(1.5f);
                ClimateReading corner = s.ClimateAt((floor + new Vector3(1.1f, 0.5f, -1.1f)).ToSim());
                bool cooks = s.StationsInRange().Contains("campfire");
                Check(hearth.Heater.Lit && corner.HeatC > 5f && corner.Sheltered && cooks,
                    $"The brick fireplace burns indoors ({lit.Message}): the far corner is {corner.HeatC:0} °C warmer, and it cooks like a campfire ({cooks})");
                StandAndLook(gc, c + new Vector3(0f, 0f, -3.4f), hearth.Position.ToUnity() + Vector3.up * 0.6f);
                yield return Seconds(1f);
                yield return Capture("20l_fire_in_the_hearth");
            }

            // A quern beside the house mills ten wheat sheaves into flour.
            Structure quern = null;
            yield return Construct(gc, "quern", c + new Vector3(4.5f, 0f, -1f), x => quern = x, 0f, 6f);
            if (quern != null)
            {
                StandAndLook(gc, StandSpot(gc, quern), quern.Position.ToUnity());
                yield return null;
                Grant(bag, "wheat_sheaf", 10);
                int flour = bag.Count("flour");
                OpResult milled = s.Craft("mill_flour_wheat");
                RecipeDefinition r = s.Content.Recipe("mill_flour_wheat");
                yield return Until(() => bag.Count("flour") > flour, ((r != null ? r.Duration : 10f) + 1f) * 3f);
                Check(milled.Ok && bag.Count("flour") == flour + 1, $"The quern milled ten wheat sheaves into flour ({milled.Message})");
            }

            // Sandbags and barbed wire in front of the house, and a folding barricade from the backpack.
            Structure sandbags = null, wire = null, folded = null;
            yield return Construct(gc, "sandbag_wall", c + new Vector3(-2f, 0f, -6.5f), x => sandbags = x, 0f, 6f);
            yield return Construct(gc, "barbed_wire_fence", c + new Vector3(2f, 0f, -6.5f), x => wire = x, 0f, 6f);
            Grant(bag, "barricade_cube_folded", 1);
            Vector3 gap = Ground(gc, c + new Vector3(0f, 0f, -4.5f));
            StandAndLook(gc, gap + new Vector3(1.5f, 0f, -2f), gap);
            yield return null;
            OpResult set = gc.Build.FromItemAt(s.Content.Building("unfolded_barricade"), SlotOf(bag, "barricade_cube_folded"), gap, 0f, out folded);
            Check(sandbags != null && wire != null && set.Ok && folded != null && bag.Count("barricade_cube_folded") == 0,
                $"A sandbag wall and a barbed wire fence stand without a foundation; a folding barricade was set up from the backpack ({set.Message})");
            StandAndLook(gc, c + new Vector3(1f, 0f, -14f), c + new Vector3(0f, 0.6f, -5f));
            yield return Seconds(0.8f);
            yield return Capture("20m_sandbags_wire_and_a_barricade");
            if (folded != null)
            {
                StandAndLook(gc, StandSpot(gc, folded), folded.Position.ToUnity());
                yield return null;
                OpResult packed = s.Demolish(folded.Id);
                Check(packed.Ok && bag.Count("barricade_cube_folded") == 1 && !s.World.Structures.ContainsKey(folded.Id), $"The folding barricade folded up again ({packed.Message})");
            }

            // Leave the settlement as it was: the fire out (colonists would keep it fed), the pot cleared, the backpack restored.
            if (hearth != null && hearth.Enabled) s.ToggleEnabled(hearth.Id);
            if (pot != null) s.Demolish(pot.Id);
            var extra = new List<KeyValuePair<string, int>>();
            foreach (KeyValuePair<string, int> kv in bag.Totals())
            {
                int was = before.TryGetValue(kv.Key, out int n) ? n : 0;
                if (kv.Value > was) extra.Add(new KeyValuePair<string, int>(kv.Key, kv.Value - was));
            }
            foreach (KeyValuePair<string, int> kv in extra) bag.TryRemove(kv.Key, kv.Value);
        }
    }
}
