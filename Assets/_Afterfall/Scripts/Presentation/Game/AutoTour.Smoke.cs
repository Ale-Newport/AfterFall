using System.Collections;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The scripted tour's smoke step, in the devices scene: the survivor walks into the smoke bomb's cloud bare-faced and
    /// coughs and tires, then puts on a gas mask and breathes clean while its filter is used.
    /// </summary>
    public sealed partial class AutoTour
    {
        private IEnumerator BreatheSmoke(GameController gc, Structure smoke, Vector3 smokeAt, Vector3 forward)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            SurvivalState v = s.Player.Vitals;
            bool live = smoke != null && smoke.EndsAt > s.Now + 8.0;

            // Bare-faced in the cloud: the smoke takes stamina and the survivor coughs, a noise the infected hear.
            StandAndLook(gc, smokeAt - forward * 0.8f, smokeAt + forward * 6f + Vector3.up * 1.4f);
            v.Stamina = v.MaxStamina;
            bool coughed = false;
            double from = s.Now;
            float start = Time.realtimeSinceStartup;
            while (s.Now - from < 2.0 && Time.realtimeSinceStartup - start < P(5f))
            {
                coughed |= s.Zombies.Noise.Events.Any(n => n.Source == "cough");
                yield return null;
            }
            bool choked = s.InSmoke && !s.BreathingFiltered && coughed && v.Stamina < v.MaxStamina - MaskRules.StaminaPerSecond;
            float bare = v.MaxStamina - v.Stamina;
            yield return Capture("20s_b_choking_in_smoke");

            // A gas mask on: its filter takes the smoke, and the survivor's stamina comes back.
            Grant(bag, "hat_gas_mask", 1);
            OpResult worn = s.Wear(SlotOf(bag, "hat_gas_mask"));
            v.Stamina = v.MaxStamina;
            from = s.Now;
            start = Time.realtimeSinceStartup;
            while (s.Now - from < 2.0 && Time.realtimeSinceStartup - start < P(5f)) yield return null;
            int mask = MaskRules.WornMask(s.Worn, s.Content.Items, out bool working);
            float left = mask >= 0 ? MaskRules.FilterLeft(s.Worn.GetSlot(mask)) : 0f;
            bool filtered = worn.Ok && working && s.BreathingFiltered && v.Stamina > v.MaxStamina - 1f && left < 1f;
            Check(live && choked && filtered,
                $"Walked into the smoke bare-faced: coughed and lost {bare:0} stamina in 2 s; with a gas mask on breathed clean, its filter {left * 100f:0} % left{(worn.Ok ? "" : " (" + worn.Message + ")")}");

            // Taken off and put away, so later scenes see the survivor as before.
            if (mask >= 0 && s.TakeOff(mask).Ok) bag.TryRemove("hat_gas_mask", 1);
        }
    }
}
