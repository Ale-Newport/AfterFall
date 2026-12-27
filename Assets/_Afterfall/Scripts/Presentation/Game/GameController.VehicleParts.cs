using System.Collections;
using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Vehicles;
using UnityEngine;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    // Vehicle parts: crouched at the wheel, the panel or the engine bay, the part goes on at the contact moment.
    public sealed partial class GameController
    {
        private bool _vehicleWorkPending;

        /// <summary>
        /// Fits the vehicle part in backpack <paramref name="slot"/> to <paramref name="vehicleId"/>: the survivor crouches at
        /// the place it goes and works, and <see cref="Services.VehicleService.FitPart"/> happens at the contact moment.
        /// A part that cannot go on says why at once, without the motion.
        /// </summary>
        public OpResult FitVehiclePart(EntityId vehicleId, int slot)
        {
            if (Busy()) return OpResult.Fail("busy", "");
            VehicleState v = Session.Vehicles.Get(vehicleId);
            VehicleDefinition def = Session.Vehicles.Def(v);
            if (v == null || def == null) return OpResult.Fail("missing", "There is no vehicle there.");
            if (Session.Player.VehicleId == vehicleId) return OpResult.Fail("inside", "Get out to work on it.");
            ItemStack st = Session.Player.Inventory.GetSlot(slot);
            if (st.IsEmpty || !Session.Content.Items.TryGet(st.ItemId, out ItemDefinition part) || !VehicleFitRules.IsPart(part))
                return OpResult.Fail("not_part", "That is not a vehicle part.");
            string problem = VehicleFitRules.Problem(v, def, part, Session.Content.Items);
            if (problem.Length > 0) return OpResult.Fail("cannot_fit", problem);
            return Work(Session.InHandToFit(part), WorkPoint(v, def, part.VehicleFit.Slot), () => Session.Vehicles.FitPart(vehicleId, slot));
        }

        /// <summary>Pumps the tyres with a foot pump: crouched at the nearest wheel.</summary>
        public OpResult PumpVehicleTyres(EntityId vehicleId)
        {
            if (Busy()) return OpResult.Fail("busy", "");
            VehicleState v = Session.Vehicles.Get(vehicleId);
            VehicleDefinition def = Session.Vehicles.Def(v);
            if (v == null || def == null) return OpResult.Fail("missing", "There is no vehicle there.");
            return Work(Session.InHandToPumpTyres(), WorkPoint(v, def, "tyre"), () => Session.Vehicles.PumpTyres(vehicleId));
        }

        /// <summary>Clips a battery charger on, or takes it off: a hand into the engine bay.</summary>
        public OpResult VehicleCharger(EntityId vehicleId, bool clip)
        {
            if (Busy()) return OpResult.Fail("busy", "");
            VehicleState v = Session.Vehicles.Get(vehicleId);
            VehicleDefinition def = Session.Vehicles.Def(v);
            if (v == null || def == null) return OpResult.Fail("missing", "There is no vehicle there.");
            return Work(clip ? VehicleFitRules.ChargerItem : "", WorkPoint(v, def, "hood"), () => clip ? Session.Vehicles.ClipCharger(vehicleId) : Session.Vehicles.UnclipCharger(vehicleId),
                BodyAction.Reach);
        }

        /// <summary>
        /// Hitches the vehicle behind the one parked with its back to its front, or unhitches the tow it is in: crouched at its
        /// front (or, for the tower, its back), the chain goes on or comes off at the contact moment.
        /// </summary>
        public OpResult VehicleTow(EntityId vehicleId, bool hitch)
        {
            if (Busy()) return OpResult.Fail("busy", "");
            VehicleState v = Session.Vehicles.Get(vehicleId);
            VehicleDefinition def = Session.Vehicles.Def(v);
            if (v == null || def == null) return OpResult.Fail("missing", "There is no vehicle there.");
            if (Session.Player.InVehicle) return OpResult.Fail("inside", "Get out to reach the chain.");
            bool tower = !hitch && v.Towing.IsValid;
            return Work(hitch ? Session.InHandToTow() : "", WorkPoint(v, def, tower ? "lid" : "hood"), () => hitch ? Session.Vehicles.Hitch(vehicleId) : Session.Vehicles.Unhitch(vehicleId));
        }

        private bool Busy() => _vehicleWorkPending || _finishPending || _treatPending || _strikePending || _callPending || _whistlePending || _vesselPending || _triggerPending || _sprayPending || _photoPending || _shearPending || Session.Now < Session.Player.NextActionTime;

        /// <summary>Plays the work with <paramref name="with"/> in the hand ("" for none) and does it at the contact moment.</summary>
        private OpResult Work(string with, Vector3 at, System.Func<OpResult> effect, BodyAction action = BodyAction.Repair)
        {
            float contact = Player.ActWith(with, action, at);
            StartCoroutine(WorkAt(effect, contact));
            return OpResult.Success("");
        }

        private IEnumerator WorkAt(System.Func<OpResult> effect, float delay)
        {
            _vehicleWorkPending = true;
            if (delay > 0f) yield return new WaitForSeconds(delay);
            _vehicleWorkPending = false;
            OpResult r = effect();
            if (r.Ok) Toast(r.Message);
            else Warn(r);
        }

        /// <summary>Where on the vehicle a part goes, in the world: the nearest wheel, the side door, the hood, the rear or the roof.</summary>
        private Vector3 WorkPoint(VehicleState v, VehicleDefinition def, string slot)
        {
            float side = Mathf.Sign(Vector3.Dot(Player.transform.position - v.Position.ToUnity(), Quaternion.Euler(0f, v.Yaw, 0f) * Vector3.right));
            if (side == 0f) side = 1f;
            float x = side * def.SizeX * 0.5f, front = def.SizeZ * 0.5f;
            Vec3 p;
            switch (slot)
            {
                case "tyre":
                case VehicleFitRules.Brakes:
                case VehicleFitRules.Suspension:
                {
                    // The wheel nearer the survivor, front or rear.
                    Vector3 local = Quaternion.Inverse(Quaternion.Euler(0f, v.Yaw, 0f)) * (Player.transform.position - v.Position.ToUnity());
                    float z = local.z >= 0f ? def.WheelFrontZ : def.WheelRearZ;
                    p = VehicleRules.Local(v, side * def.WheelHalfTrack, def.WheelRadius, z);
                    break;
                }
                case VehicleFitRules.Muffler:
                case VehicleFitRules.Tank:
                    p = VehicleRules.Local(v, x * 0.6f, 0.3f, -front * 0.6f);
                    break;
                case "hood":
                case VehicleFitRules.Ornament:
                    p = VehicleRules.Local(v, 0f, 0.9f, front - 0.4f);
                    break;
                case "lid":
                case VehicleFitRules.Trunk:
                    p = VehicleRules.Local(v, 0f, 0.8f, -front + 0.3f);
                    break;
                case VehicleFitRules.Lightbar:
                    p = VehicleRules.Local(v, x * 0.8f, def.SizeY, 0f);
                    break;
                default:
                    p = VehicleRules.Local(v, x, 1.0f, 0.3f);
                    break;
            }
            return p.ToUnity();
        }
    }
}
