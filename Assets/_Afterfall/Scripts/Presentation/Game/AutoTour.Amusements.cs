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
    /// The scripted tour's amusements scene, after the washroom: an arcade cabinet, a bass drum and a guitar amplifier set
    /// down by the settlement's crate while the generator runs; the colonist then counts an arcade machine to play, an
    /// instrument and a stage set up with amplifiers. The pieces are packed up again.
    /// </summary>
    public sealed partial class AutoTour
    {
        private IEnumerator AmusementScene(GameController gc, Settlement town)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            RemoveZombies(gc);
            town.Gen.Generator.Fuel.TryAdd("fuel_can", 1);
            if (!town.Gen.Enabled) s.ToggleEnabled(town.Gen.Id);
            string[] comforts = { "amusements", "instruments", "stage" };
            string[] reasons = comforts.Select(k => ComfortStats.KindOf(k).Reason).ToArray();

            // An arcade cabinet, a drum and an amplifier in a row on open ground by the crate, facing where the survivor stands.
            OpenGround(gc, town.Crate.Position.ToUnity(), out Vector3 open, out Vector3 forward);
            Vector3 side = Vector3.Cross(Vector3.up, forward);
            Vector3 spot = Ground(gc, open - forward * 3f);
            Vector3 stand = spot + forward * 3.8f;
            StandAndLook(gc, stand, spot);
            yield return Seconds(0.5f);
            float face = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            // The arcade cabinet is heavy: the heaviest things carried wait in the crate while the pieces are set down.
            List<ItemAmount> left = MakeRoom(s, bag, town.Crate.Storage, s.Content.Items.Get("arcade_cabinet").Weight + 2f);
            var pieces = new (string Id, Vector3 At)[]
            {
                ("arcade_cabinet", spot - side * 1.3f), ("bass_drum", spot + side * 0.1f), ("guitar_amplifier", spot + side * 1.2f),
            };
            var placed = new List<Structure>();
            var problems = new List<string>();
            foreach (var p in pieces)
            {
                Grant(bag, p.Id, 1);
                ItemDefinition item = s.Content.Items.Get(p.Id);
                OpResult r = gc.Build.FromItemAt(s.Content.Building(FurnitureRules.BuildingOf(item.Furniture)), SlotOf(bag, p.Id), Ground(gc, p.At), face, out Structure st);
                if (r.Ok && st != null) placed.Add(st);
                else problems.Add($"{p.Id}: {r.Message}");
                yield return Seconds(0.3f);
            }
            Check(placed.Count == pieces.Length,
                "Set down an arcade cabinet, a bass drum and a guitar amplifier by the settlement's crate" + (problems.Count > 0 ? " (" + string.Join("; ", problems) + ")" : ""));

            // With the generator running, the colonist counts all three.
            float start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < P(4f) && !reasons.All(why => town.Mara.MoraleReasons.Any(m => m.Reason == why))) yield return null;
            string[] counted = reasons.Where(why => town.Mara.MoraleReasons.Any(m => m.Reason == why)).ToArray();
            Check(counted.Length == reasons.Length,
                $"With the generator running {town.Mara.Name} counts {string.Join(", ", reasons.Select(why => "'" + why + "'"))} (counts {string.Join(", ", counted)})");
            StandAndLook(gc, stand - side * 0.6f + Vector3.up * 0.3f, spot + Vector3.up * 0.7f);
            gc.CameraRig.Look(face + 180f + 12f, 14f);
            yield return Seconds(0.8f);
            yield return Capture("21i_an_arcade_and_a_band_corner");

            // Packed up one at a time, each comes back whole.
            int back = 0;
            foreach (Structure st in placed)
            {
                string id = st.SourceItem;
                if (s.Construction.PackUp(st, bag).Ok && bag.Count(id) == 1) back++;
                bag.TryRemove(id, bag.Count(id));
            }
            Check(back == placed.Count, $"Packed the arcade cabinet, the drum and the amplifier up again ({back} of {placed.Count})");
            foreach (ItemAmount a in left) InventoryTransfers.TryTransfer(town.Crate.Storage, bag, a.ItemId, a.Quantity);
        }
    }
}
