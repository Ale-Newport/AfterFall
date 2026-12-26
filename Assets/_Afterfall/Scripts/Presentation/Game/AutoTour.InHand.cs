using System.Collections;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Animals;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// What is in the hands (<c>-afterfall-tour-scene in_hand</c>), seen from the side: things carried by their handle, a book
    /// being read, a jerrycan emptied into a car; and a sheep at its feed.
    /// </summary>
    public sealed partial class AutoTour
    {
        private static readonly string[] CarriedThings =
            { "bag_field_pack", "bag_duffel_bag", "suitcase", "toolbox", "jerrycan", "extinguisher", "lantern_hurricane", "water_bottle", "canned_potato", "book_carpentry" };

        private IEnumerator InHandScene(GameController gc)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            RemoveZombies(gc);
            SteadyBody(gc);
            SkipTo(gc, 10.0);
            OpenGround(gc, gc.Player.transform.position, out Vector3 spot, out Vector3 forward);
            StandAndLook(gc, spot, spot + forward * 10f);
            yield return Seconds(1f);
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Camera side = SideCamera(gc);
            try
            {
                side.fieldOfView = 36f;
                side.enabled = true;
                int shot = 0;
                foreach (string id in CarriedThings)
                {
                    TakeInHand(s, id, default);
                    Look(side, spot + right * 2.1f + forward * 1.1f + Vector3.up * 1.25f, spot + Vector3.up * 0.95f);
                    yield return Seconds(0.7f);
                    Check(gc.Player.Rig.HoldsSomething, $"{s.Content.Items.Get(id).Name} is in the hand");
                    yield return Capture($"hand_{++shot:00}_{id}");
                }
                yield return ReadingShots(gc, side, spot, forward, right);
                yield return PouringShots(gc, side);
                yield return SheepShots(gc, side, spot, forward);
            }
            finally
            {
                UnityEngine.Object.Destroy(side.gameObject);
                bag.ClearAll();
            }
        }

        private static void Look(Camera side, Vector3 from, Vector3 at) => side.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));

        private IEnumerator ReadingShots(GameController gc, Camera side, Vector3 spot, Vector3 forward, Vector3 right)
        {
            GameSession s = gc.Session;
            // An axe on the hotbar, a manual in the backpack: the book is what is in the hands while it is read.
            TakeInHand(s, "metal_axe", default);
            Grant(s.Player.Inventory, "book_carpentry", 1);
            OpResult reading = s.Read(SlotOf(s.Player.Inventory, "book_carpentry"));
            Check(reading.Ok, "Reading: " + reading.Message);
            yield return Seconds(1f);
            Look(side, spot + forward * 1.9f + right * 0.7f + Vector3.up * 1.6f, spot + Vector3.up * 1.2f);
            yield return Capture("hand_20_reading_from_the_front");
            Look(side, spot + right * 1.9f - forward * 0.5f + Vector3.up * 1.8f, spot + Vector3.up * 1.2f);
            yield return Capture("hand_21_reading_from_the_side");
            ReadingRules.Stop(s.Player);
        }

        private IEnumerator PouringShots(GameController gc, Camera side)
        {
            GameSession s = gc.Session;
            Vector3 me = gc.Player.transform.position;
            VehicleState car = s.World.Vehicles.Values.Where(v => gc.Sync.VehicleViewOf(v.Id) != null).OrderBy(v => Vector3.Distance(v.Position.ToUnity(), me)).FirstOrDefault();
            VehicleView view = car != null ? gc.Sync.VehicleViewOf(car.Id) : null;
            Check(view != null, "There is a car to pour petrol into");
            if (view == null) yield break;
            TakeInHand(s, "hunting_knife", default);
            Grant(s.Player.Inventory, FuelRules.Jerrycan, 1);
            car.Fuel = Mathf.Min(car.Fuel, 2f);
            Vector3 filler = VehicleRules.FillerPosition(car, view.Def).ToUnity(), outward = filler - view.transform.position;
            outward = Vector3.ProjectOnPlane(Vector3.Project(outward, view.transform.right), Vector3.up).normalized;
            StandAndLook(gc, Ground(gc, filler + outward * 0.9f), filler);
            yield return Seconds(0.6f);
            float tank = car.Fuel;
            gc.StartFuel(FuelEnd.Can(FuelRules.CanWithFuel(s.Player.Inventory)), FuelEnd.Vehicle(car.Id), view, new VehicleView.Aimed(VehiclePart.FuelFiller));
            yield return Until(() => car.Fuel > tank + 1f, 25f);
            Vector3 at = gc.Player.transform.position + Vector3.up * 1.05f, along = Vector3.Cross(Vector3.up, outward);
            Look(side, at + along * 2.1f + outward * 0.8f + Vector3.up * 0.4f, at);
            yield return Capture("hand_30_pouring");
            Check(car.Fuel > tank && gc.Player.Rig.Action == BodyAction.Pour, $"Poured from the jerrycan with a knife on the hotbar ({tank:0.0} -> {car.Fuel:0.0} L)");
            s.Fuel.Stop();
            yield return Seconds(0.8f);
        }

        private IEnumerator SheepShots(GameController gc, Camera side, Vector3 spot, Vector3 forward)
        {
            GameSession s = gc.Session;
            AnimalState sheep = s.World.Animals.Values.OrderBy(a => a.Id.Value).FirstOrDefault();
            Check(sheep != null, "There is a sheep");
            if (sheep == null) yield break;
            // A tour shortcut: one of the flock stands kept beside a feed bag, hungry.
            Vector3 pen = Ground(gc, spot + forward * 6f);
            StandAndLook(gc, spot, pen);
            sheep.Position = sheep.Home = sheep.MoveTarget = Ground(gc, pen + forward * 4f).ToSim();
            sheep.Kept = true;
            sheep.Watered = 1f;
            sheep.Fed = 0.3f;
            sheep.Activity = AnimalActivity.Grazing;
            TakeInHand(s, "animal_feed_bag", default);
            OpResult set = gc.Build.FromItemAt(s.Content.Building(LivestockRules.Feeder), 0, pen, 0f, out Structure feeder);
            Check(set.Ok && feeder != null, "Set down a feed bag " + set.Message);
            if (feeder == null) yield break;
            yield return Until(() => gc.Sync.AnimalViewOf(sheep.Id) != null, 8f);
            sheep.Until = 0.0;
            yield return Until(() => sheep.Activity == AnimalActivity.Eating && sheep.Until > 0.0, 40f);
            yield return Seconds(1.2f);
            Vector3 bagAt = feeder.Position.ToUnity(), at = sheep.Position.ToUnity(), mid = (bagAt + at) * 0.5f;
            Vector3 across = Vector3.Cross(Vector3.up, (at - bagAt).normalized);
            Look(side, mid + across * 3f + Vector3.up * 1.1f, mid + Vector3.up * 0.4f);
            yield return Capture("hand_40_sheep_at_the_feed");
            float off = Vector3.Distance(new Vector3(bagAt.x, 0f, bagAt.z), new Vector3(at.x, 0f, at.z));
            Check(off > 0.6f && off < 1.3f, $"The sheep eats beside the feed bag, {off:0.00} m from its middle");
        }
    }
}
