using System.Collections;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;
using Afterfall.Presentation.UI;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The scripted tour's first-aid scene: the survivor has a deep gash on the left forearm, glass in the right hand and a
    /// broken left leg. The glass comes out with tweezers, the gash is cleaned, stitched with a needle and a needle holder
    /// and dressed, the glass cut is dressed and the leg splinted, each with a body motion and the treatment at its
    /// contact moment; the backpack lists the wounds as they are.
    /// </summary>
    public sealed partial class AutoTour
    {
        private IEnumerator WoundsScene(GameController gc)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            var before = new Dictionary<string, int>();
            foreach (KeyValuePair<string, int> kv in bag.Totals()) before[kv.Key] = kv.Value;
            float health = s.Player.Vitals.Health;
            s.Player.Vitals.Health = s.Player.Vitals.MaxHealth;

            Wound gash = s.Injure(WoundKind.Deep, "left forearm", "The fall leaves");
            Wound glass = s.Injure(WoundKind.Shard, "right hand", "The fall leaves");
            Wound leg = s.Injure(WoundKind.Fracture, "left leg", "The fall leaves");
            Check(gash != null && glass != null && leg != null && WoundRules.IsBleeding(s.Player.Vitals) && Mathf.Approximately(WoundRules.SpeedFactor(s.Player.Vitals), WoundRules.LegBroken),
                $"Hurt: {WoundRules.Status(s.Player.Vitals)}; the survivor limps (speed ×{WoundRules.SpeedFactor(s.Player.Vitals):0.00})");
            if (gash == null || glass == null || leg == null) yield break;

            foreach (string id in new[] { "tweezers", "disinfectant", "suture_needle", "suture_needle_holder", "bandage", "bandage", "splint" })
                Grant(bag, id, 1);
            yield return TreatOn(gc, glass, "tweezers");
            yield return TreatOn(gc, gash, "disinfectant");
            yield return TreatOn(gc, gash, "suture_needle");
            yield return TreatOn(gc, gash, "bandage");
            yield return TreatOn(gc, glass, "bandage");
            yield return TreatOn(gc, leg, "splint");

            Check(!glass.Embedded && !glass.Bleeding && glass.Dressed, "The glass came out with tweezers and the cut is dressed: " + WoundRules.Describe(glass));
            Check(gash.Stitched && gash.Dressed && gash.CleanHours > 0f && !gash.Bleeding, "The gash is cleaned, stitched and dressed: " + WoundRules.Describe(gash));
            Check(leg.Splinted && Mathf.Approximately(WoundRules.SpeedFactor(s.Player.Vitals), WoundRules.LegSplinted),
                $"The leg is splinted: the survivor walks better (speed ×{WoundRules.SpeedFactor(s.Player.Vitals):0.00})");
            Check(!WoundRules.IsBleeding(s.Player.Vitals), "No wound is bleeding: " + WoundRules.Status(s.Player.Vitals));

            var window = new InventoryWindow(gc.Ui, gc, false);
            gc.Ui.OpenWindow(window);
            yield return Seconds(0.6f);
            yield return Capture("20p_a_wounds_treated");
            gc.Ui.CloseWindow();

            // Healed for the scenes after this one, and the backpack as it was.
            s.Player.Vitals.Wounds.Clear();
            s.Player.Vitals.Health = health;
            var extra = new List<KeyValuePair<string, int>>();
            foreach (KeyValuePair<string, int> kv in bag.Totals())
            {
                int was = before.TryGetValue(kv.Key, out int n) ? n : 0;
                if (kv.Value > was) extra.Add(new KeyValuePair<string, int>(kv.Key, kv.Value - was));
            }
            foreach (KeyValuePair<string, int> kv in extra) bag.TryRemove(kv.Key, kv.Value);
        }

        /// <summary>Treats <paramref name="w"/> with the backpack's <paramref name="item"/>: the hands work at the wound, the treatment lands at the contact moment.</summary>
        private IEnumerator TreatOn(GameController gc, Wound w, string item)
        {
            GameSession s = gc.Session;
            s.Player.NextActionTime = 0;
            int index = s.Player.Vitals.Wounds.IndexOf(w);
            int slot = SlotOf(s.Player.Inventory, item);
            int had = s.Player.Inventory.Count(item);
            OpResult r = gc.TreatWound(index, slot);
            if (!r.Ok)
            {
                Line($"FAIL: treating {WoundRules.Name(w)} with the {item}: {r.Message}");
                yield break;
            }
            yield return UntilContact(gc, BodyAction.Treat);
            yield return Seconds(0.35f);
            ItemDefinition def = s.Content.Items.Get(item);
            if (def.FirstAid != null && s.Player.Inventory.Count(item) >= had) Line($"FAIL: the {item} was not used on {WoundRules.Name(w)}");
            yield return Seconds(0.4f);
        }
    }
}
