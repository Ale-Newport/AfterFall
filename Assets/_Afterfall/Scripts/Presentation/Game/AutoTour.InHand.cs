using System.Collections;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Domain.Vehicles;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// What is in the hands (<c>-afterfall-tour-scene in_hand</c>), seen from the side: things carried by their handle, a book
    /// being read, a jerrycan emptied into a car, and work done with a tool from the backpack while a tin is picked on the hotbar.
    /// </summary>
    public sealed partial class AutoTour
    {
        private static readonly string[] CarriedThings =
            { "bag_field_pack", "bag_duffel_bag", "suitcase", "toolbox", "jerrycan", "extinguisher", "lantern_hurricane", "water_bottle", "canned_potato", "book_carpentry", "schematic_generator" };

        private IEnumerator InHandScene(GameController gc)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            ItemStack[] had = Enumerable.Range(0, bag.SlotCount).Select(bag.GetSlot).ToArray(); // the key of one's own house among it
            RemoveZombies(gc);
            SteadyBody(gc);
            SkipTo(gc, 10.0);
            OpenGround(gc, gc.Player.transform.position, out Vector3 spot, out Vector3 forward);
            StandAndLook(gc, spot, spot + forward * 10f);
            yield return Seconds(1f);
            Camera side = SideCamera(gc);
            try
            {
                side.fieldOfView = 36f;
                side.enabled = true;
                int shot = 0;
                foreach (string id in CarriedThings)
                {
                    TakeInHand(s, id, default);
                    yield return Seconds(0.7f);
                    LookFrom(gc, side, 2.1f, 1.1f, 1.25f, 0.95f);
                    Check(gc.Player.Rig.HoldsSomething, $"{s.Content.Items.Get(id).Name} is in the hand");
                    yield return Capture($"hand_{++shot:00}_{id}");
                }
                yield return ReadingShots(gc, side);
                yield return PouringShots(gc, side);
                StandAndLook(gc, spot, spot + forward * 10f);
                yield return Seconds(0.5f);
                yield return WorkShots(gc, side, spot, forward);
            }
            finally
            {
                UnityEngine.Object.Destroy(side.gameObject);
                for (int i = 0; i < had.Length; i++) bag.SetSlotRaw(i, had[i]);
            }
        }

        /// <summary>The side camera this far to the right and in front of the survivor, whichever way the body has turned.</summary>
        private static void LookFrom(GameController gc, Camera side, float right, float ahead, float up, float at)
        {
            Transform body = gc.Player.Rig.transform;
            Look(side, body.position + body.right * right + body.forward * ahead + Vector3.up * up, body.position + Vector3.up * at);
        }

        private static void Look(Camera side, Vector3 from, Vector3 at) => side.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));

        private IEnumerator ReadingShots(GameController gc, Camera side)
        {
            GameSession s = gc.Session;
            // An axe on the hotbar, a manual in the backpack: the book is what is in the hands while it is read.
            TakeInHand(s, "metal_axe", default);
            Grant(s.Player.Inventory, "book_carpentry", 1);
            OpResult reading = s.Read(SlotOf(s.Player.Inventory, "book_carpentry"));
            Check(reading.Ok, "Reading: " + reading.Message);
            yield return Seconds(1f);
            LookFrom(gc, side, 0.7f, 1.9f, 1.6f, 1.2f);
            string title = s.Content.Items.Get("book_carpentry").Name;
            Check(gc.Ui.Hud.InHandLine.Contains(title), $"While it is read the status box names the book, not the axe on the hotbar: \"{gc.Ui.Hud.InHandLine}\"");
            yield return Capture("hand_20_reading_from_the_front");
            LookFrom(gc, side, 1.4f, 0.1f, 2.2f, 1.2f);
            yield return Capture("hand_21_reading_from_the_side");
            ReadingRules.Stop(s.Player);
            yield return Seconds(0.2f);
            Check(!gc.Ui.Hud.InHandLine.Contains(title), $"With the book put away it names the tool again: \"{gc.Ui.Hud.InHandLine}\"");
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
            // From beside the front seat: they walk along the car and stand before its filler.
            StandAndLook(gc, Ground(gc, filler + outward * 0.9f + view.transform.forward * 1.2f), filler);
            yield return Seconds(0.6f);
            float tank = car.Fuel;
            gc.StartFuel(FuelEnd.Can(FuelRules.CanWithFuel(s.Player.Inventory)), FuelEnd.Vehicle(car.Id), view, new VehicleView.Aimed(VehiclePart.FuelFiller));
            yield return Until(() => car.Fuel > tank + 1f, 25f);
            Vector3 at = gc.Player.transform.position + Vector3.up * 1.05f, along = Vector3.Cross(Vector3.up, outward);
            Look(side, at + along * 2.1f + outward * 0.8f + Vector3.up * 0.4f, at);
            yield return Capture("hand_30_pouring");
            float gap = Vector3.Distance(gc.Player.Rig.Spout, filler);
            Check(gap < 0.15f, $"The can's spout is at the filler ({gap:0.00} m from it)");
            float turned = Vector3.Angle(Vector3.ProjectOnPlane(gc.Player.transform.forward, Vector3.up), -outward);
            Check(turned < 20f, $"Facing the side of the car while it pours ({turned:0} degrees off)");
            Check(car.Fuel > tank && gc.Player.Rig.Action == BodyAction.Pour, $"Poured from the jerrycan with a knife on the hotbar ({tank:0.0} -> {car.Fuel:0.0} L)");
            s.Fuel.Stop();
            yield return Seconds(0.8f);
        }

        /// <summary>Building, mending, breaking ground and sowing: the tin on the hotbar is never what they are done with.</summary>
        private IEnumerator WorkShots(GameController gc, Camera side, Vector3 spot, Vector3 forward)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            const string picked = "canned_potato";
            float yaw = Quaternion.LookRotation(forward).eulerAngles.y;
            Structure barricade = null, plot = null;
            try
            {
                TakeInHand(s, picked, default);
                Grant(bag, "hammer", 1);
                barricade = BeginSite(gc, "barricade", spot + forward * 1.3f, yaw);
                yield return WorkAt(gc, side, barricade, BodyAction.Hammer, "hammer", "hand_40_building");
                FinishSite(gc, barricade);

                barricade.PlayerBuilt = true;
                barricade.Health *= 0.4f;
                foreach (ItemAmount a in s.RepairCostOf(barricade)) Grant(bag, a.ItemId, a.Quantity);
                yield return Until(() => gc.Player.Rig.Action == BodyAction.None, 3f);
                gc.Sync.StructureViewOf(barricade.Id)?.Interact(gc);
                yield return UntilContact(gc, BodyAction.Hammer);
                yield return Still("hand_41_mending");
                Check(gc.Player.Rig.HeldItem == "hammer" && barricade.Health > s.Content.Building(barricade.DefId).MaxHealth * 0.4f,
                    $"Mending it, {InHand(gc)} is in the hand");
                yield return Until(() => gc.Player.Rig.Action == BodyAction.None, 3f);
                TakeAway(gc, barricade);
                barricade = null;

                TakeInHand(s, picked, default);
                Grant(bag, "garden_hoe", 1);
                Grant(bag, "wheat_seed", 2);
                plot = BeginSite(gc, "tilled_plot", spot + forward * 1.2f, yaw);
                yield return WorkAt(gc, side, plot, BodyAction.Mine, "garden_hoe", "hand_42_breaking_ground");
                FinishSite(gc, plot);
                yield return Until(() => gc.Player.Rig.Action == BodyAction.None, 3f);
                gc.Sync.StructureViewOf(plot.Id)?.Interact(gc);
                yield return UntilContact(gc, BodyAction.Harvest);
                yield return Still("hand_43_sowing");
                Vector3 sows = Quaternion.Euler(0f, -plot.Yaw, 0f) * (gc.Player.Rig.GripPoint(true) - plot.Position.ToUnity());
                BuildingDefinition bed = s.Content.Building(plot.DefId);
                Check(Mathf.Abs(sows.x) < bed.SizeX * 0.5f + 0.1f && Mathf.Abs(sows.z) < bed.SizeZ * 0.5f + 0.1f, $"The hand that sows is over the bed ({sows.x:0.0}, {sows.z:0.0} from its middle)");
                Check(gc.Player.Rig.HeldItem == "wheat_seed" && plot.Crop != null && plot.Crop.Planted, $"Sowing it, {InHand(gc)} is in the hand");
                Check(!gc.Sync.StructureViewOf(plot.Id).GetComponentsInChildren<MeshRenderer>().Any(r => r.enabled && r.sharedMaterial == WoodsKit.Crown), "Nothing green stands in the bed that is just being sown");
                yield return Until(() => gc.Player.Rig.Action == BodyAction.None, 3f);
                yield return Seconds(0.3f);
                Check(gc.Player.Rig.HeldItem == picked, $"Then {InHand(gc)} is there again");
            }
            finally
            {
                if (barricade != null) TakeAway(gc, barricade);
                if (plot != null) TakeAway(gc, plot);
            }
        }

        private static string InHand(GameController gc) => string.IsNullOrEmpty(gc.Player.Rig.HeldItem) ? "nothing" : gc.Session.Content.Items.NameOf(gc.Player.Rig.HeldItem);

        /// <summary>A building site with its materials in the backpack.</summary>
        private Structure BeginSite(GameController gc, string def, Vector3 at, float yaw)
        {
            GameSession s = gc.Session;
            Structure st = StructureFactory.Create(s.World, s.Content.Building(def), Ground(gc, at).ToSim(), yaw, StructureState.Blueprint);
            s.World.AddStructure(st);
            foreach (ItemAmount a in s.Construction.RemainingCost(st)) Grant(s.Player.Inventory, a.ItemId, a.Quantity);
            return st;
        }

        private static void FinishSite(GameController gc, Structure st)
        {
            for (int i = 0; i < 60 && !st.IsComplete; i++) gc.Session.BuildStep(st.Id, 0.5f);
        }

        /// <summary>E held at a building site for three strokes. The tool has to stay in the hand between them.</summary>
        private IEnumerator WorkAt(GameController gc, Camera side, Structure site, BodyAction stroke, string tool, string shot)
        {
            yield return Until(() => gc.Sync.StructureViewOf(site.Id) != null, 5f);
            StructureView view = gc.Sync.StructureViewOf(site.Id);
            Check(view != null, $"There is a {site.DefId} to work at");
            if (view == null) yield break;
            StandAndLook(gc, gc.Player.transform.position, site.Position.ToUnity());
            yield return Seconds(0.4f);
            int strokes = 0, without = 0;
            bool struck = false;
            float until = Time.realtimeSinceStartup + P(6f);
            while (strokes < 3 && !site.IsComplete && Time.realtimeSinceStartup < until)
            {
                view.InteractHeld(gc, Time.deltaTime);
                yield return null;
                if (gc.Player.Rig.HeldItem != tool) without++;
                bool down = gc.Player.Rig.Action == stroke && gc.Player.Rig.ActionProgress >= BodyActions.Contact(stroke);
                if (down && !struck && ++strokes == 2)
                {
                    if (stroke == BodyAction.Mine)
                    {
                        // Where the blade meets the ground.
                        Transform body = gc.Player.Rig.transform;
                        Look(side, body.position + body.right * 2.7f + body.forward * 0.9f + Vector3.up * 1.4f, body.position + body.forward * 0.6f + Vector3.up * 0.45f);
                    }
                    else LookFrom(gc, side, 2.3f, 0.7f, 1.4f, 0.85f);
                    yield return Still(shot);
                }
                struck = down;
            }
            Check(strokes >= 3 && without == 0, $"Working at the {site.DefId}, {InHand(gc)} is in the hand through {strokes} strokes ({without} frames without it)");
        }
    }
}
