using System.Collections;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Domain.Vehicles;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The scripted tour's vehicle-parts scene: a battered sedan parked by a fuelled generator gets its soft tyres pumped,
    /// three wheels changed with a jack and a lug wrench, a new front door, door glass for its smashed window and a
    /// windshield, vented brakes, a quiet muffler, a light bar on the roof and an ornament on the hood; its flat
    /// battery charges from the generator, and the light bar flashes.
    /// </summary>
    public sealed partial class AutoTour
    {
        private IEnumerator VehicleFittingScene(GameController gc, Settlement town)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            var before = new Dictionary<string, int>();
            foreach (KeyValuePair<string, int> kv in bag.Totals()) before[kv.Key] = kv.Value;

            Structure gen = null;
            yield return Construct(gc, "generator", town.Site + new Vector3(30f, 0f, -16f), x => gen = x, 0f, 10f);
            if (gen == null) yield break;
            gen.Generator.Fuel.TryAdd("fuel_can", 1);
            VehicleDefinition def = s.Content.Vehicle("sedan");
            if (!ClearSpotForVehicle(gc, gen.Position.ToUnity(), def, out Vector3 spot, out float yaw))
            {
                Line("FAIL: no clear spot for the tour's sedan beside the generator");
                yield break;
            }
            VehicleState v = VehicleService.Create(s.World, s.Content, def, spot.ToSim(), yaw);
            v.Tyres = 15f;
            v.Body = 45f;
            v.Battery = 12f;
            v.Fuel = 6f;
            v.WindowBroken = true;
            v.Known = true;
            s.World.AddVehicle(v);
            VehicleView view = null;
            for (int i = 0; i < 120 && view == null; i++)
            {
                yield return null;
                view = gc.Sync.VehicleViewOf(v.Id);
            }
            if (view == null)
            {
                Line("FAIL: the tour's sedan got no view");
                s.World.RemoveVehicle(v.Id);
                yield break;
            }
            Vector3 beside = Ground(gc, view.transform.position + view.transform.right * (def.SizeX * 0.5f + 1.1f));
            StandAndLook(gc, beside, view.transform.position + Vector3.up * 0.6f);
            yield return Seconds(0.4f);

            Grant(bag, "jack", 1);
            Grant(bag, "lug_wrench", 1);
            Grant(bag, "screwdriver", 1);
            Grant(bag, "tire_pump", 1);
            yield return Pump(gc, v);
            float pumped = v.Tyres;
            foreach (string part in new[] { "normal_tire", "normal_tire", "modern_tire", "front_car_door", "front_window", "windshield", "modern_brake",
                                            "modern_car_muffler", "lightbar", "hood_ornament" })
                yield return FitOn(gc, v, part);

            ItemCatalog items = s.Content.Items;
            Check(pumped >= 35f - 0.01f && v.Tyres >= 99.5f, $"Pumped up ({pumped:0}%) and with three wheels changed, the tyres are sound ({v.Tyres:0}%)");
            Check(!v.WindowBroken && v.Body >= 69.5f, $"A new front door, door glass and a windshield: body {v.Body:0}%, the smashed window replaced");
            Check(Mathf.Approximately(VehicleFitRules.BrakeTorque(v, def, items), def.BrakeTorque * 1.2f)
                  && Mathf.Approximately(VehicleFitRules.EngineNoise(v, def, items), def.EngineNoise * 0.7f),
                $"Vented brakes ({VehicleFitRules.BrakeTorque(v, def, items):0} N·m) and a quiet muffler (heard {VehicleFitRules.EngineNoise(v, def, items):0} m away)");
            Check(v.Claimed && VehicleFitRules.FittedSummary(v, items).Length > 0, "Fitted: " + VehicleFitRules.FittedSummary(v, items));

            // The flat battery on charge from the generator, the hood up.
            OpResult hood = s.Vehicles.SetHood(v.Id, true);
            Grant(bag, VehicleFitRules.ChargerItem, 1);
            yield return Seconds(0.3f);
            s.Player.NextActionTime = 0;
            OpResult clip = gc.VehicleCharger(v.Id, true);
            yield return UntilContact(gc, BodyAction.Reach);
            yield return Seconds(0.4f);
            float charging = v.Battery;
            yield return Seconds(3f);
            Check(hood.Ok && clip.Ok && v.ChargingFrom == gen.Id && v.Battery > charging,
                $"The charger clipped on and plugged into the generator: battery {charging:0.0}% -> {v.Battery:0.0}% ({s.Power.NetworkOf(gen.Id)?.SuppliedWatts ?? 0f:0} W drawn)");
            s.Vehicles.SetHood(v.Id, false);

            // Lit up: the light bar flashes on the roof, the ornament stands on the hood.
            OpResult lit = s.Vehicles.SetLightbar(v.Id, true);
            yield return Seconds(0.5f);
            Transform bar = view.transform.Find("Model/Lightbar");
            Transform ornament = view.transform.Find("Model/Bonnet/Ornament");
            Transform lamp = view.transform.Find("Model/Flash");
            Light flash = lamp != null ? lamp.GetComponent<Light>() : null;
            Check(lit.Ok && bar != null && ornament != null && flash != null && flash.enabled,
                $"The light bar stands on the roof and flashes ({(flash != null && flash.enabled ? "on" : "off")}); the ornament stands on the hood ({(ornament != null ? "yes" : "no")})");
            StandAndLook(gc, ViewpointOf(gc, view.transform, def), view.transform.position + Vector3.up * 0.8f);
            yield return Seconds(0.8f);
            yield return Capture("20o_a_sedan_refitted");

            // The lure off before the defence scenes, the charger back off, and the backpack as it was.
            s.Vehicles.SetLightbar(v.Id, false);
            v.HoodOpen = true;
            s.Vehicles.UnclipCharger(v.Id);
            v.HoodOpen = false;
            var extra = new List<KeyValuePair<string, int>>();
            foreach (KeyValuePair<string, int> kv in bag.Totals())
            {
                int was = before.TryGetValue(kv.Key, out int n) ? n : 0;
                if (kv.Value > was) extra.Add(new KeyValuePair<string, int>(kv.Key, kv.Value - was));
            }
            foreach (KeyValuePair<string, int> kv in extra) bag.TryRemove(kv.Key, kv.Value);
            // The scenes after this one build around here.
            s.World.RemoveVehicle(v.Id);
        }

        /// <summary>Grants <paramref name="part"/> and fits it: crouched at its place, it goes on at the contact moment.</summary>
        private IEnumerator FitOn(GameController gc, VehicleState v, string part)
        {
            GameSession s = gc.Session;
            Grant(s.Player.Inventory, part, 1);
            s.Player.NextActionTime = 0;
            int had = s.Player.Inventory.Count(part);
            OpResult r = gc.FitVehiclePart(v.Id, SlotOf(s.Player.Inventory, part));
            if (!r.Ok)
            {
                Line($"FAIL: fitting the {part}: {r.Message}");
                yield break;
            }
            yield return UntilContact(gc, BodyAction.Repair);
            yield return Seconds(0.35f);
            if (s.Player.Inventory.Count(part) >= had) Line($"FAIL: the {part} did not go on the sedan");
            yield return Seconds(0.4f);
        }

        private IEnumerator Pump(GameController gc, VehicleState v)
        {
            gc.Session.Player.NextActionTime = 0;
            float was = v.Tyres;
            OpResult r = gc.PumpVehicleTyres(v.Id);
            yield return UntilContact(gc, BodyAction.Repair);
            yield return Seconds(0.35f);
            if (!r.Ok || v.Tyres <= was) Line($"FAIL: pumping the tyres ({was:0}% -> {v.Tyres:0}%): {r.Message}");
            yield return Seconds(0.4f);
        }

        /// <summary>
        /// Where to stand to show the car from a front or rear corner: the first of the four with open ground and nothing
        /// built between the camera (a few metres behind the survivor) and the car.
        /// </summary>
        private static Vector3 ViewpointOf(GameController gc, Transform car, VehicleDefinition def)
        {
            // Buildings, props and trees (world buildings are on the default layer too); not the ground.
            int solid = Layers.Mask(Layers.Structure, Layers.Prop, Layers.Resource) | 1;
            Vector3 target = car.position + Vector3.up * 0.8f;
            foreach (float along in new[] { 1f, -1f })
                foreach (float across in new[] { 1f, -1f })
                {
                    Vector3 p = Ground(gc, car.position + car.forward * along * (def.SizeZ * 0.5f + 3.2f) + car.right * across * 2.2f);
                    Vector3 look = car.position - p;
                    look.y = 0f;
                    look.Normalize();
                    Vector3 eye = p - look * 4f + Vector3.up * 2.4f;
                    if (Physics.CheckSphere(p + Vector3.up * 1.2f, 1.2f, solid, QueryTriggerInteraction.Ignore)) continue;
                    if (Physics.Linecast(eye, target, solid, QueryTriggerInteraction.Ignore) || Physics.Linecast(p + Vector3.up * 1.6f, eye, solid, QueryTriggerInteraction.Ignore)) continue;
                    return p;
                }
            return Ground(gc, car.position + car.forward * (def.SizeZ * 0.5f + 3.2f) + car.right * 2.2f);
        }

        /// <summary>A spot for a vehicle 4–6 m from <paramref name="near"/> where its body fits clear of structures, props and other vehicles.</summary>
        private static bool ClearSpotForVehicle(GameController gc, Vector3 near, VehicleDefinition def, out Vector3 spot, out float yaw)
        {
            int solid = Layers.Mask(Layers.Structure, Layers.Prop, Layers.Resource, Layers.Vehicle);
            for (float d = 4.5f; d <= 7f; d += 0.75f)
                for (int i = 0; i < 12; i++)
                {
                    float a = i * Mathf.PI / 6f;
                    Vector3 p = Ground(gc, near + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d));
                    // Side-on to the generator, so the charger's lead is short.
                    yaw = Mathf.Atan2(Mathf.Cos(a), -Mathf.Sin(a)) * Mathf.Rad2Deg;
                    Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
                    Vector3 half = new Vector3(def.SizeX * 0.5f + 0.4f, 0.7f, def.SizeZ * 0.5f + 0.4f);
                    if (Physics.CheckBox(p + Vector3.up * 1.0f, half, rot, solid, QueryTriggerInteraction.Ignore)) continue;
                    spot = p;
                    return true;
                }
            spot = near;
            yaw = 0f;
            return false;
        }
    }
}
