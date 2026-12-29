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
    /// The scripted tour's washroom scene, after the cooking: a porcelain toilet and a kitchen sink set down by the
    /// settlement's crate are no comfort, for no water pump runs near it. Packed up and set down again by the lake pump
    /// outpost, beside a steel locker that makes the spot part of the settlement, with the pump's generator fuelled, the
    /// colonist counts "a washroom with running water". The pieces are packed up again.
    /// </summary>
    public sealed partial class AutoTour
    {
        private IEnumerator WashroomScene(GameController gc, Settlement town)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            RemoveZombies(gc);
            string washroom = ComfortStats.KindOf("washroom").Reason;
            // The toilet and the sink are heavy: the heaviest things carried wait in the crate meanwhile.
            List<ItemAmount> left = MakeRoom(s, bag, town.Crate.Storage, s.Content.Items.Get("kitchen_sink").Weight + 2f);

            // A toilet and a sink side by side on open ground by the crate, their fronts towards where the survivor stands.
            OpenGround(gc, town.Crate.Position.ToUnity(), out Vector3 open, out Vector3 forward);
            Vector3 spot = Ground(gc, open - forward * 3f);
            StandAndLook(gc, spot + forward * 3.5f, spot);
            yield return Seconds(0.5f);
            Vector3 side = Vector3.Cross(Vector3.up, forward);
            var dry = new List<Structure>();
            yield return SetDown(gc, new[] { ("porcelain_toilet", spot - side * 0.7f), ("kitchen_sink", spot + side * 0.7f) }, forward, dry,
                "Set down a porcelain toilet and a kitchen sink by the settlement's crate");
            yield return Seconds(2f);
            bool none = !town.Mara.MoraleReasons.Any(m => m.Reason == washroom);
            int back = PackUpEach(s, bag, dry);
            Check(none && back == 2, $"With no water pump running near the crate the washroom cheers nobody ({none}); packed up again ({back} of 2)");

            // The lake pump outpost: its generator fuelled, a locker set down there as the settlement's storage, and the
            // toilet and the sink beside it.
            Structure pump = s.World.Structures.Values.FirstOrDefault(x => x.PlayerBuilt && x.IsComplete
                && s.Content.Building(x.DefId).Machine?.Station == FurnitureRules.WaterPumpStation);
            Structure gen = pump == null ? null
                : s.World.Structures.Values.FirstOrDefault(x => x.Generator != null && s.World.HasPowerLink(x.Id, pump.Id));
            if (pump == null || gen == null)
            {
                Check(false, "The lake pump outpost and its generator stand for the washroom");
                foreach (ItemAmount a in left) InventoryTransfers.TryTransfer(town.Crate.Storage, bag, a.ItemId, a.Quantity);
                yield break;
            }
            gen.Generator.Fuel.TryAdd("fuel_can", 1);
            if (!gen.Enabled) s.ToggleEnabled(gen.Id);
            Vector3 at = PumpSideSpot(gc, pump, Flat(town.Site - pump.Position.ToUnity()).normalized, out Vector3 toward);
            Vector3 across = Vector3.Cross(Vector3.up, toward);
            Vector3 stand = at + toward * 3.6f;
            StandAndLook(gc, stand, at);
            yield return Seconds(0.5f);
            var placed = new List<Structure>();
            yield return SetDown(gc, new[] { ("steel_locker", at), ("porcelain_toilet", at - across * 1.2f), ("kitchen_sink", at + across * 1.4f) },
                toward, placed, "Set down a steel locker, the toilet and the sink by the lake pump");
            float start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < P(4f) && !town.Mara.MoraleReasons.Any(m => m.Reason == washroom)) yield return null;
            bool cheered = town.Mara.MoraleReasons.Any(m => m.Reason == washroom);
            Check(cheered, $"By the powered pump {Vector3.Distance(Flat(at), Flat(pump.Position.ToUnity())):0} m away {town.Mara.Name} counts '{washroom}'");
            float face = Mathf.Atan2(toward.x, toward.z) * Mathf.Rad2Deg;
            StandAndLook(gc, stand + across * 1.2f + Vector3.up * 0.3f, at + Vector3.up * 0.5f);
            gc.CameraRig.Look(face + 180f - 15f, 14f);
            yield return Seconds(0.8f);
            Vector3 middle = at + Vector3.up * 0.65f;
            FilmAt(gc, middle, new[] { middle, middle - across * 1.2f, middle + across * 1.4f }, 4.2f, 1.4f, face, 54f, "washroom", inTheWood: true);
            yield return Capture("21h_a_washroom_with_running_water");
            Film(gc, false);

            // Packed up one at a time, each comes back whole; the pump stays.
            back = PackUpEach(s, bag, placed);
            Check(back == placed.Count && placed.Count == 3, $"Packed the locker, the toilet and the sink up again ({back} of {placed.Count})");
            foreach (ItemAmount a in left) InventoryTransfers.TryTransfer(town.Crate.Storage, bag, a.ItemId, a.Quantity);
        }

        /// <summary>Sets down one of each item at its spot, fronts towards <paramref name="toward"/>, and checks they all stand.</summary>
        private IEnumerator SetDown(GameController gc, (string Id, Vector3 At)[] pieces, Vector3 toward, List<Structure> placed, string what)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            float face = Mathf.Atan2(toward.x, toward.z) * Mathf.Rad2Deg;
            var problems = new List<string>();
            foreach (var p in pieces)
            {
                Grant(bag, p.Id, 1);
                ItemDefinition item = s.Content.Items.Get(p.Id);
                OpResult r = gc.Build.FromItemAt(s.Content.Building(FurnitureRules.BuildingOf(item.Furniture)), SlotOf(bag, p.Id), Ground(gc, p.At), face, out Structure st);
                if (r.Ok && st != null) placed.Add(st);
                else
                {
                    problems.Add($"{p.Id}: {r.Message}");
                    bag.TryRemove(p.Id, bag.Count(p.Id));
                }
                yield return Seconds(0.3f);
            }
            Check(placed.Count == pieces.Length, what + (problems.Count > 0 ? " (" + string.Join("; ", problems) + ")" : ""));
        }

        /// <summary>Packs each piece up into the bag and takes it out again, one at a time; how many came back whole.</summary>
        private static int PackUpEach(GameSession s, Inventory bag, List<Structure> placed)
        {
            int back = 0;
            foreach (Structure st in placed)
            {
                string id = st.SourceItem;
                if (s.Construction.PackUp(st, bag).Ok && bag.Count(id) == 1) back++;
                bag.TryRemove(id, bag.Count(id));
            }
            return back;
        }

        /// <summary>
        /// Dry, open ground 11–17 m from <paramref name="pump"/>, as near the bearing <paramref name="toTown"/> as can be,
        /// clear of trees, props and the outpost's own generator and bed for a row of three pieces and the survivor before them.
        /// </summary>
        private static Vector3 PumpSideSpot(GameController gc, Structure pump, Vector3 toTown, out Vector3 toward)
        {
            int blockers = Layers.Mask(Layers.Resource, Layers.Prop, Layers.Structure, Layers.Vehicle);
            Vector3 p = pump.Position.ToUnity();
            foreach (float turn in new[] { 0f, 30f, -30f, 60f, -60f, 90f, -90f, 135f, -135f })
                foreach (float d in new[] { 11f, 14f, 17f })
                {
                    Vector3 f = Quaternion.Euler(0f, turn, 0f) * toTown;
                    Vector3 at = Ground(gc, p + f * d);
                    if (gc.Session.World.Layout.IsWater(at.x, at.z) || gc.Session.World.Layout.IsWater(at.x + f.x * 4f, at.z + f.z * 4f)) continue;
                    if (Mathf.Abs(gc.GroundHeight(at + f * 3.6f) - at.y) > 1f) continue;
                    if (Physics.CheckBox(at + f * 1.5f + Vector3.up * 1.3f, new Vector3(2.4f, 1.1f, 3f), Quaternion.LookRotation(f), blockers, QueryTriggerInteraction.Ignore)) continue;
                    toward = f;
                    return at;
                }
            toward = toTown;
            return Ground(gc, p + toTown * 12f);
        }
    }
}
