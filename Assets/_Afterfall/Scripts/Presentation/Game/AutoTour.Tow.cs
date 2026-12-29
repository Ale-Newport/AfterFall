using System.Collections;
using Afterfall.Core;
using Afterfall.Domain.Items;
using Afterfall.Domain.Vehicles;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The scripted tour's towing step, at the end of the vehicle scene: on the road west of the gas station a sedan with an
    /// empty tank stands behind a pickup. A heavy chain hitches it from the vehicle window's command, the pickup drives along
    /// the road with the sedan pulled after it on the chain, and the chain is unhitched from the pickup's back.
    /// </summary>
    public sealed partial class AutoTour
    {
        private IEnumerator TowScene(GameController gc)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            Vector3 before = gc.Player.transform.position;
            Line("— Towing —");
            VehicleDefinition pd = s.Content.Vehicle("pickup"), sd = s.Content.Vehicle("sedan");
            // The straight stretch of road the sedan drove earlier, heading east toward the gas station.
            Vector3 a = new Vector3(205f, 0f, 263f), b = new Vector3(262f, 0f, 257f);
            Vector3 dir = (b - a).normalized, right = Vector3.Cross(Vector3.up, dir);
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            Vector3 towerAt = Ground(gc, a), towedAt = Ground(gc, a - dir * (pd.SizeZ * 0.5f + 2.2f + sd.SizeZ * 0.5f));
            VehicleState pickup = VehicleService.Create(s.World, s.Content, pd, towerAt.ToSim(), yaw);
            pickup.KeyInIgnition = true;
            pickup.Known = true;
            VehicleState sedan = VehicleService.Create(s.World, s.Content, sd, towedAt.ToSim(), yaw);
            sedan.Fuel = 0f;
            sedan.Known = true;
            s.World.AddVehicle(pickup);
            s.World.AddVehicle(sedan);
            gc.TeleportTo(towedAt + right * 4f, "the road west of the gas station", false);
            VehicleView pv = null, sv = null;
            for (int i = 0; i < 180 && (pv == null || sv == null); i++)
            {
                yield return null;
                pv = gc.Sync.VehicleViewOf(pickup.Id);
                sv = gc.Sync.VehicleViewOf(sedan.Id);
            }
            if (pv == null || sv == null)
            {
                Line("FAIL: the towing scene's vehicles got no views");
                s.World.RemoveVehicle(pickup.Id);
                s.World.RemoveVehicle(sedan.Id);
                yield break;
            }
            yield return Seconds(1.2f);

            // Hitched at the sedan's front with a heavy chain from the backpack.
            Grant(bag, "heavy_chain", 1);
            Vector3 front = sv.transform.TransformPoint(new Vector3(0f, 0f, sd.SizeZ * 0.5f));
            StandAndLook(gc, Ground(gc, front + right * 1.3f - dir * 0.6f), front + Vector3.up * 0.3f);
            yield return Seconds(0.3f);
            s.Player.NextActionTime = 0;
            OpResult hitch = gc.VehicleTow(sedan.Id, true);
            yield return Until(() => sedan.TowedBy.IsValid, 3f);
            yield return Seconds(0.4f);
            bool hitched = hitch.Ok && sedan.TowedBy == pickup.Id && pickup.Towing == sedan.Id && bag.Count("heavy_chain") == 0 && sv.Towed;
            Vector3 middle = (sv.transform.position + pv.transform.position) * 0.5f;
            StandAndLook(gc, Ground(gc, middle + right * 7f - dir * 2f), middle + Vector3.up * 0.4f);
            yield return Seconds(0.5f);
            yield return Capture("64b_a_dead_car_on_a_tow_chain");
            Check(hitched, $"Hitched the sedan with an empty tank behind the pickup with a heavy chain (the chain left the backpack; the sedan is pulled, not driven){(hitch.Ok ? "" : ": " + hitch.Message)}");

            float lowest = sv.ChainAboveRoad(out int lying);
            Check(lowest > 0.005f && lying >= 5, $"The slack chain lies on the road between them, not in it: {lying} links down, the lowest {lowest * 100f:0} cm above it");

            // The pickup drives along the road and the sedan follows on its chain.
            StandAndLook(gc, Ground(gc, pv.transform.position - pv.transform.right * 2.6f), pv.transform.position + Vector3.up);
            yield return null;
            gc.EnterVehicle(pv);
            yield return UntilSeated(gc);
            OpResult start = s.Vehicles.ToggleEngine();
            Vector3 s0 = sv.transform.position;
            float fuel0 = pickup.Fuel;
            yield return DriveRoute(gc, pv, new[] { b }, 30f, P(40f), null);
            float pulled = Vector3.Distance(Flat(s0), Flat(sv.transform.position));
            float chain = Vector3.Distance(Flat(sv.transform.TransformPoint(new Vector3(0f, 0f, sd.SizeZ * 0.5f))), Flat(pv.transform.TransformPoint(new Vector3(0f, 0f, -pd.SizeZ * 0.5f))));
            float upright = Vector3.Dot(sv.transform.up, Vector3.up);
            gc.ExitVehicle(true);
            yield return Seconds(0.8f);
            middle = (sv.transform.position + pv.transform.position) * 0.5f;
            StandAndLook(gc, Ground(gc, middle + right * 7f + dir * 2f), middle + Vector3.up * 0.4f);
            yield return Seconds(0.5f);
            yield return Capture("64c_towed_along_the_road");
            Check(start.Ok && pulled > 30f && chain <= TowRules.ChainLength + 0.4f && upright > 0.95f && sedan.Fuel == 0f && pickup.Fuel < fuel0,
                $"Drove the pickup along the road towing the sedan: it was pulled {pulled:0} m, the chain {chain:0.0} m between them, upright {upright:0.00}, its tank still empty; the pickup burned {fuel0 - pickup.Fuel:0.000} L{(start.Ok ? "" : " (" + start.Message + ")")}");

            // Unhitched from the pickup's back: the chain comes back and the sedan stands on its own wheels again.
            Vector3 back = pv.transform.TransformPoint(new Vector3(0f, 0f, -pd.SizeZ * 0.5f));
            StandAndLook(gc, Ground(gc, back + right * 1.4f + dir * 0.4f), back + Vector3.up * 0.3f);
            yield return Seconds(0.3f);
            s.Player.NextActionTime = 0;
            OpResult unhitch = gc.VehicleTow(pickup.Id, false);
            yield return Until(() => !sedan.TowedBy.IsValid, 3f);
            yield return Seconds(0.6f);
            Check(unhitch.Ok && !sedan.TowedBy.IsValid && !pickup.Towing.IsValid && bag.Count("heavy_chain") == 1 && !sv.Towed,
                "Unhitched the chain at the pickup's back: it is back in the backpack and the sedan stands free");

            // Neither stays on the road for the scenes at the gas station.
            s.World.RemoveVehicle(pickup.Id);
            s.World.RemoveVehicle(sedan.Id);

            // Back where the quad bike stopped, so the scenes after this one start where they always have (the creative
            // scene's flight is measured from there).
            gc.TeleportTo(before, "where the quad bike stopped", false);
            yield return Until(() => Vector3.Distance(Flat(gc.Player.transform.position), Flat(before)) < 2f, 5f);
            yield return Seconds(0.5f);
        }
    }
}
