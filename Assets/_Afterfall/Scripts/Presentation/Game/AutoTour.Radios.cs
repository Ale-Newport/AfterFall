using System.Collections;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Domain.Weather;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The scripted tour's radio scene: the survivor switches on a radio for the emergency broadcast's forecast, calls out
    /// on a ham radio run off a car battery (whoever answers within its range is marked on the map), blows a whistle the
    /// infected hear, and sets up a portable generator from the backpack by the settlement, then packs it away.
    /// </summary>
    public sealed partial class AutoTour
    {
        private IEnumerator RadiosScene(GameController gc, Settlement town)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            var before = new Dictionary<string, int>();
            foreach (KeyValuePair<string, int> kv in bag.Totals()) before[kv.Key] = kv.Value;
            Grant(bag, "radio", 1);
            Grant(bag, "ham_radio", 1);
            Grant(bag, RadioRules.CarBatteryItem, 1);
            Grant(bag, "generator", 1);

            OpResult on = s.ToggleRadio(SlotOf(bag, "radio"));
            WeatherForecast f = s.Forecast();
            Check(on.Ok && f.ByRadio, "The radio picks up the emergency broadcast" + (f.NextInHours >= 0 ? $": {f.NextKind} {f.NextWhen}" : ": the sky holds for the day"));

            int ham = SlotOf(bag, "ham_radio");
            OpResult hamOn = s.ToggleRadio(ham);
            float range = s.Content.Items.Get("ham_radio").Radio.Range;
            var waiting = new List<ColonistState>();
            foreach (ColonistState c in s.World.Colonists.Values)
                if (!c.Recruited && !c.Leaving && !c.HeardOnRadio && !c.Vitals.IsDead && Vec3.DistanceXZ(c.Position, s.Player.Position) <= range) waiting.Add(c);
            s.Player.NextActionTime = 0;
            OpResult call = gc.CallOnRadio(ham);
            yield return null;
            bool raised = gc.Player.Rig.Action == BodyAction.Reach;
            yield return Seconds(1.6f);
            var heard = new List<string>();
            foreach (ColonistState c in waiting)
                if (c.HeardOnRadio && s.World.Navigation.Markers.Exists(m => m.Name == "Survivor: " + c.Name)) heard.Add(c.Name);
            Check(hamOn.Ok && call.Ok && raised && (waiting.Count == 0 || heard.Count > 0),
                $"Called out on the ham radio with the handset raised: {(heard.Count > 0 ? string.Join(", ", heard) + " answered and are marked on the map" : "only static")} " +
                $"(car battery at {RadioRules.Charge(bag.GetSlot(SlotOf(bag, RadioRules.CarBatteryItem))):0} %)");

            // A whistle raised to the lips: the blast at the contact moment is a noise the infected come to.
            Grant(bag, "whistle", 1);
            s.Player.NextActionTime = 0;
            OpResult blow = gc.BlowWhistle(SlotOf(bag, "whistle"));
            yield return null;
            bool lips = gc.Player.Rig.Action == BodyAction.Reach;
            bool blast = false;
            for (float waited = 0f; waited < 2f && !blast; waited += 0.1f)
            {
                yield return Seconds(0.1f);
                foreach (NoiseEvent n in s.Zombies.Noise.Events)
                    if (n.Source == WhistleRules.NoiseSource) blast = true;
            }
            Check(blow.Ok && lips && blast,
                $"Blew the whistle with it raised to the lips: a blast the infected hear {s.Content.Items.Get("whistle").Whistle.Radius:0} m away{(blow.Ok ? "" : " (" + blow.Message + ")")}");

            // The portable generator, set up from the backpack on a clear spot by the settlement.
            Structure gen = null;
            OpResult set = OpResult.Fail("none", "no clear spot");
            foreach (Vector3 offset in new[] { new Vector3(-14f, 0f, -26f), new Vector3(-26f, 0f, -14f), new Vector3(14f, 0f, -26f), new Vector3(-30f, 0f, 8f) })
            {
                Vector3 spot = Ground(gc, town.Site + offset);
                StandAndLook(gc, spot + new Vector3(2.2f, 0f, -2.4f), spot);
                yield return null;
                set = gc.Build.FromItemAt(s.Content.Building("portable_generator"), SlotOf(bag, "generator"), spot, 0f, out gen);
                if (set.Ok) break;
            }
            Check(set.Ok && gen != null && gen.IsGear && bag.Count("generator") == 0, $"A portable generator set up from the backpack ({set.Message})");
            if (gen != null)
            {
                // From the side with no trees between the camera and the generator.
                Vector3 g = gen.Position.ToUnity();
                StandAndLook(gc, Ground(gc, g + ClearSide(s, g) * 4f), g + Vector3.up * 0.5f);
                yield return Seconds(0.8f);
                yield return Capture("20r_a_generator_set_up");
                OpResult packed = s.Demolish(gen.Id);
                Check(packed.Ok && bag.Count("generator") == 1 && !s.World.Structures.ContainsKey(gen.Id), $"The generator packed away again ({packed.Message})");
            }

            // Radios off and the backpack as it was.
            for (int i = 0; i < bag.SlotCount; i++)
                if (RadioRules.IsOn(bag.GetSlot(i))) s.ToggleRadio(i);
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
