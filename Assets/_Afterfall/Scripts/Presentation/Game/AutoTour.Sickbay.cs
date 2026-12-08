using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Services;
using UnityEngine;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The scripted tour's sickbay scene, after the amusements: a folding cot, a drip stand and a medical scale set down by
    /// the settlement's crate. The cot is a bed ("[E] Folding Camp Cot: rest — set respawn point") the survivor rests on,
    /// and the colonist counts a sickbay with proper equipment. The respawn point is put back and the pieces packed up.
    /// </summary>
    public sealed partial class AutoTour
    {
        private IEnumerator SickbayScene(GameController gc, Settlement town)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            RemoveZombies(gc);
            string sickbay = ComfortStats.KindOf("infirmary").Reason;
            EntityId spawn = s.Player.SpawnStructureId;

            OpenGround(gc, town.Crate.Position.ToUnity(), out Vector3 open, out Vector3 forward);
            Vector3 side = Vector3.Cross(Vector3.up, forward);
            Vector3 spot = Ground(gc, open - forward * 3f);
            Vector3 stand = spot + forward * 3.6f;
            StandAndLook(gc, stand, spot);
            yield return Seconds(0.5f);
            float face = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            // The cot lies across the survivor's view, the drip stand at its head and the scale beyond.
            var pieces = new (string Id, Vector3 At, float Yaw)[]
            {
                ("folding_cot", spot, face + 90f), ("drip_stand", spot - side * 1.4f, face), ("medical_scale", spot + side * 1.6f, face),
            };
            var placed = new List<Structure>();
            var problems = new List<string>();
            foreach (var p in pieces)
            {
                Grant(bag, p.Id, 1);
                ItemDefinition item = s.Content.Items.Get(p.Id);
                OpResult r = gc.Build.FromItemAt(s.Content.Building(FurnitureRules.BuildingOf(item.Furniture)), SlotOf(bag, p.Id), Ground(gc, p.At), p.Yaw, out Structure st);
                if (r.Ok && st != null) placed.Add(st);
                else problems.Add($"{p.Id}: {r.Message}");
                yield return Seconds(0.3f);
            }
            Check(placed.Count == pieces.Length,
                "Set down a folding cot, a drip stand and a medical scale by the settlement's crate" + (problems.Count > 0 ? " (" + string.Join("; ", problems) + ")" : ""));
            Structure cot = placed.FirstOrDefault(x => x.SourceItem == "folding_cot");

            // The cot is a bed: its prompt offers a rest, and resting on it from beside it makes it the respawn point.
            StandAndLook(gc, spot + forward * 1.2f, spot);
            yield return Seconds(1f);
            StructureView view = cot != null ? gc.Sync.StructureViewOf(cot.Id) : null;
            string prompt = view != null ? view.Prompt(gc) : "";
            OpResult rest = cot != null ? s.SetSpawnPoint(cot.Id) : OpResult.Fail("missing", "no cot");
            Check(cot != null && s.Content.Building(cot.DefId).IsBed && prompt.StartsWith("[E] Folding Camp Cot: rest") && rest.Ok && s.Player.SpawnStructureId == cot.Id,
                $"The cot is a bed the survivor rests on: \"{prompt}\" ({rest.Message})");

            // The drip stand and the scale make a sickbay the colonist counts.
            float start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < P(4f) && !town.Mara.MoraleReasons.Any(m => m.Reason == sickbay)) yield return null;
            Check(town.Mara.MoraleReasons.Any(m => m.Reason == sickbay), $"{town.Mara.Name} counts '{sickbay}'");
            StandAndLook(gc, stand + side * 0.5f + Vector3.up * 0.3f, spot + Vector3.up * 0.5f);
            gc.CameraRig.Look(face + 180f - 10f, 18f);
            yield return Seconds(0.8f);
            yield return Capture("21j_a_cot_and_a_sickbay");

            // The old respawn point back, the pieces packed up one at a time.
            s.Player.SpawnStructureId = spawn;
            int back = 0;
            foreach (Structure st in placed)
            {
                string id = st.SourceItem;
                if (s.Construction.PackUp(st, bag).Ok && bag.Count(id) == 1) back++;
                bag.TryRemove(id, bag.Count(id));
            }
            Check(back == placed.Count, $"Packed the cot, the drip stand and the scale up again ({back} of {placed.Count})");
        }
    }
}
