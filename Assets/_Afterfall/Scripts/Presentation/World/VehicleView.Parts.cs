using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Vehicles;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// What someone outside a vehicle can do with each part of it. The part is the one under the aim
    /// (the point the interaction ray hit, in the vehicle's own frame), so a door, the trunk, the hood,
    /// the fuel filler and the glovebox (through an open front door) each have their own place and
    /// their own actions, and nothing about clicking a car turns it into scrap. E does the part's main
    /// action, F the second one (close, siphon), R opens the vehicle's window, held X smashes a window.
    /// </summary>
    public sealed partial class VehicleView
    {
        /// <summary>A part under the aim: which part and, for a door, which one.</summary>
        public struct Aimed
        {
            public VehiclePart Part;
            public int Door;

            public Aimed(VehiclePart part, int door = -1)
            {
                Part = part;
                Door = door;
            }
        }

        public bool HoldToInteract => false;
        public bool PrimaryHarvests => false;
        public Vector3 FocusPoint => transform.position + Vector3.up * 0.9f;

        private bool IsAtv => Def.Category == VehicleCategory.Atv;

        /// <summary>The part of the vehicle at a world point (the aim's hit point).</summary>
        public Aimed PartAt(Vector3 world)
        {
            Vector3 p = transform.InverseTransformPoint(world);
            VehicleState v = State;
            VehiclePart part = CarZones.At(Figures, IsAtv, new System.Numerics.Vector3(p.x, p.y, p.z), v != null ? v.DoorsOpen : 0, out int door);
            return new Aimed(part, door);
        }

        private VehicleState State => _gc != null && _gc.Session != null && _gc.Session.World.Vehicles.TryGetValue(Id, out VehicleState v) ? v : null;

        /// <summary>The part the survivor is aiming at now (the aim's hit point, or the nearest point to them).</summary>
        public Aimed Current(GameController gc) => PartAt(gc.AimPoint ?? ClosestPoint(gc.Player.transform.position + Vector3.up * 1.1f));

        private Vector3 ClosestPoint(Vector3 from)
        {
            Vector3 best = transform.position;
            float bestD = float.MaxValue;
            foreach (Collider c in _colliders)
            {
                if (c == null || c is WheelCollider) continue;
                Vector3 p = c.ClosestPoint(from);
                float d = (p - from).sqrMagnitude;
                if (d < bestD)
                {
                    bestD = d;
                    best = p;
                }
            }
            return best;
        }

        // ------------------------------------------------------------ geometry for the survivor's hands and feet

        /// <summary>Where a door's handle is in the world (its rear edge, at the belt line).</summary>
        public Vector3 DoorHandle(int door)
        {
            if (door < 0 || door >= _body.Doors.Length) return transform.TransformPoint(new Vector3(-Def.SizeX * 0.5f, 0.9f, 0f));
            return On(_body.Doors[door], Figures.Doors[door].Handle);
        }

        /// <summary>Where a point of a door or lid is in the world, however far it stands open.</summary>
        private static Vector3 On(Bodywork.Flap flap, System.Numerics.Vector3 point) => flap.Pivot.TransformPoint(flap.On(point.Local()));

        /// <summary>
        /// The door's pull handle as a hand takes it: the palm against the door and the fingers hooked down
        /// behind the bar (across it, so they can close round it, and in line with a forearm reaching down to it).
        /// </summary>
        public HandHold DoorHold(int door)
        {
            Vector3 point = DoorHandle(door);
            if (door < 0 || door >= _body.Doors.Length) return new HandHold(point, Vector3.zero, Vector3.zero);
            Transform d = _body.Doors[door].Pivot;
            return new HandHold(point, d.TransformDirection(new Vector3(-Figures.Doors[door].Side, 0f, 0f)), d.TransformDirection(Vector3.down));
        }

        /// <summary>Where the survivor reaches to use an aimed part.</summary>
        public Vector3 ReachPoint(Aimed a)
        {
            switch (a.Part)
            {
                case VehiclePart.Door: return DoorHandle(a.Door);
                case VehiclePart.Trunk: return Lip(_body.Lids.Length > 0 ? _body.Lids[0] : null, Figures.LidHand);
                case VehiclePart.Hood: return Lip(_body.Bonnet, Figures.BonnetHand);
                case VehiclePart.FuelFiller: return transform.TransformPoint(Figures.Filler.Local());
                case VehiclePart.Glovebox: return transform.TransformPoint(Figures.Glovebox.Local());
                default: return transform.TransformPoint(new Vector3(0f, 0.9f, 0f));
            }
        }

        /// <summary>Which way the side with the filler looks (level); that of <paramref name="stands"/> on a quad bike, which has it in the middle.</summary>
        internal Vector3 FillerSide(Vector3 stands)
        {
            float x = Figures.Filler.X;
            if (Mathf.Abs(x) < 0.3f) x = transform.InverseTransformPoint(stands).x;
            Vector3 side = transform.right * (x < 0f ? -1f : 1f);
            side.y = 0f;
            return side.normalized;
        }

        /// <summary>Where a hand takes a lid; the edge it shuts against while the lid is up out of reach.</summary>
        private Vector3 Lip(Bodywork.Flap flap, System.Numerics.Vector3 hand)
        {
            Vector3 shut = transform.TransformPoint(hand.Local());
            if (flap == null || flap.Share == 0f) return shut;
            Vector3 now = On(flap, hand);
            return now.y - transform.position.y < 1.8f ? now : shut;
        }

        /// <summary>
        /// Holds a door where it is for <paramref name="seconds"/> (until the hand has the handle), so it swings
        /// with the pull rather than before the survivor touches it.
        /// </summary>
        public void LatchDoor(int door, float seconds)
        {
            if (door >= 0 && door < _doorLatch.Length) _doorLatch[door] = seconds;
        }

        /// <summary>Hands on the wheel (world points) for the seated driver.</summary>
        public void SteeringGrips(out Vector3 left, out Vector3 right)
        {
            SteeringHolds(out HandHold l, out HandHold r);
            left = l.Point;
            right = r.Point;
        }

        /// <summary>
        /// The driver's holds on the wheel: on the rim at twenty to three, palms toward the wheel and its
        /// centre, fingers up along the rim; on a quad bike's grips, palms down, fingers forward.
        /// </summary>
        public void SteeringHolds(out HandHold left, out HandHold right)
        {
            GripPoints(out Vector3 l, out Vector3 r);
            Vector3 centre = transform.TransformPoint(Figures.SteeringWheel.Local());
            if (IsAtv)
            {
                Vector3 fwd = transform.rotation * Quaternion.Euler(0f, Steer * 25f, 0f) * Vector3.forward;
                left = new HandHold(l, -transform.up, fwd);
                right = new HandHold(r, -transform.up, fwd);
                return;
            }
            Quaternion tilt = transform.rotation * Quaternion.Euler(Figures.SteeringLean, 0f, 0f);
            Vector3 away = tilt * Vector3.forward, wheelUp = tilt * Vector3.up;
            left = RimHold(l, centre, away, wheelUp);
            right = RimHold(r, centre, away, wheelUp);
        }

        private static HandHold RimHold(Vector3 at, Vector3 centre, Vector3 away, Vector3 wheelUp)
        {
            Vector3 inward = (centre - at).normalized;
            Vector3 along = Vector3.Cross(away, inward);
            if (Vector3.Dot(along, wheelUp) < 0f) along = -along;
            return new HandHold(at, (away + inward).normalized, along);
        }

        private void GripPoints(out Vector3 left, out Vector3 right)
        {
            // The wheel turns with the steering: the grips orbit its centre.
            Vector3 centre = Figures.SteeringWheel.Local();
            float r = Figures.SteeringRadius;
            if (IsAtv)
            {
                // Handlebars swing about the steering column: turning right brings the left grip forward.
                Quaternion bar = Quaternion.Euler(0f, Steer * 25f, 0f);
                left = transform.TransformPoint(centre + bar * new Vector3(-r, 0f, 0f));
                right = transform.TransformPoint(centre + bar * new Vector3(r, 0f, 0f));
                return;
            }
            // Turning right (clockwise) raises the left hand and lowers the right.
            float a = Steer * 70f * Mathf.Deg2Rad;
            Quaternion tilt = Quaternion.Euler(Figures.SteeringLean, 0f, 0f);
            left = transform.TransformPoint(centre + tilt * new Vector3(-Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f));
            right = transform.TransformPoint(centre + tilt * new Vector3(Mathf.Cos(a) * r, -Mathf.Sin(a) * r, 0f));
        }

        /// <summary>
        /// Whether a door can swing open without hitting a wall, a post or another vehicle (the space it
        /// sweeps beside the body); names what is in the way when it cannot.
        /// </summary>
        public bool DoorSwingClear(int door, out string blocker)
        {
            blocker = "";
            if (door < 0 || door >= _body.Doors.Length) return true;
            Art.CarDoor d = Figures.Doors[door];
            float len = d.Front - d.Back, a = DoorOpenDegrees * 0.75f * Mathf.Deg2Rad;
            // The door's open position (a slab from the hinge, out and back), sampled at its middle.
            Vector3 hinge = _body.Doors[door].Hinge;
            hinge.y = (d.Low + d.Belt) * 0.5f;
            Vector3 outDir = transform.TransformDirection(new Vector3(d.Side * Mathf.Sin(a), 0f, -Mathf.Cos(a)));
            Vector3 centre = transform.TransformPoint(hinge) + outDir * (len * 0.55f);
            Quaternion rot = Quaternion.LookRotation(outDir, Vector3.up);
            int mask = Layers.Mask(Layers.Structure, Layers.Prop, Layers.Vehicle, Layers.Resource) | 1;
            foreach (Collider c in Physics.OverlapBox(centre, new Vector3(0.05f, (d.Belt - d.Low) * 0.5f, len * 0.42f), rot, mask, QueryTriggerInteraction.Ignore))
            {
                if (c.transform.IsChildOf(transform)) continue;
                blocker = c.GetComponentInParent<VehicleView>() != null ? "another vehicle" : "something in the way";
                return false;
            }
            return true;
        }

        // ------------------------------------------------------------ prompts and actions

        public string Prompt(GameController gc)
        {
            VehicleState v = State;
            if (v == null) return null;
            Aimed a = Current(gc);
            string act = PromptFor(gc, v, a);
            return $"{act}\n{Def.Name}: {VehicleRules.Summary(v, Def, _gc.Session.Content.Items)}";
        }

        private string PromptFor(GameController gc, VehicleState v, Aimed a)
        {
            Inventory bag = gc.Session.Player.Inventory;
            bool key = VehicleRules.HasKey(bag, v);
            string inspect = " · [R] Inspect";
            string locked = key ? "" : " · [Hold X] smash a window (loud)";
            switch (a.Part)
            {
                case VehiclePart.Seat:
                    if (IsAtv) return "[E] Get on" + inspect;
                    return "[E] Get in behind the wheel · [F] Shut the door" + inspect;
                case VehiclePart.Door:
                    string door = VehicleRules.DoorName(Def, a.Door);
                    if (v.DoorOpen(a.Door))
                        return a.Door == 0 ? $"[E] Get in · [F] Shut the {door}" + inspect
                            : a.Door == 1 && Def.HasGlovebox ? $"[E] {(v.GloveboxOpen ? "Search" : "Open")} the glovebox · [F] Shut the {door}" + inspect
                            : $"[E] Shut the {door}" + inspect;
                    if (v.Locked) return (key ? $"[E] Unlock and open the {door} (you have its key)" : $"Locked: the {door} needs its key ({v.LockId})") + locked + inspect;
                    return $"[E] Open the {door}" + inspect;
                case VehiclePart.Glovebox:
                    return v.GloveboxOpen ? "[E] Search the glovebox · [F] Shut it" + inspect : "[E] Open the glovebox · [F] Shut the door" + inspect;
                case VehiclePart.Trunk:
                    if (Def.Cargo == VehicleCargo.Rack) return "[E] Search the rack" + inspect;
                    if (Def.Cargo == VehicleCargo.Bed) return $"[E] Search the bed · [F] {(v.TrunkOpen ? "Raise" : "Drop")} the tailgate" + inspect;
                    string cargo = VehicleWords.Cargo(Def);
                    if (v.TrunkOpen) return $"[E] Search the {cargo} · [F] Shut the {VehicleWords.TrunkDoor(Def)}" + inspect;
                    if (v.Locked) return (key ? $"[E] Unlock and open the {cargo}" : $"The {cargo} is locked") + locked + inspect;
                    return $"[E] Open the {cargo}" + inspect;
                case VehiclePart.Hood:
                    if (v.HoodOpen) return "[E] Work on the engine and battery · [F] Shut the hood" + inspect;
                    return (v.Locked && !key ? "The hood release is inside, and it is locked" + locked : "[E] Open the hood") + inspect;
                case VehiclePart.FuelFiller:
                    return FillerPrompt(gc, v) + inspect;
                default:
                    if (IsAtv) return "[E] Get on" + inspect;
                    return "[E] Inspect the " + Def.Name.ToLowerInvariant() + (v.Locked ? locked : "");
            }
        }

        private string FillerPrompt(GameController gc, VehicleState v)
        {
            Inventory bag = gc.Session.Player.Inventory;
            string tank = $"Fuel filler ({v.Fuel:0.0}/{VehicleFitRules.FuelCapacity(v, Def, _gc.Session.Content.Items):0} L)";
            int full = FuelRules.CanWithFuel(bag);
            int room = FuelRules.CanWithRoom(bag);
            string pour = full >= 0 ? $"[E] Pour from your jerrycan ({FuelRules.CanLitres(bag.GetSlot(full)):0.0} L)"
                : bag.Available(VehicleRules.FuelItem) > 0 ? "[E] Pour in a sealed fuel can" : "Bring a jerrycan or a fuel can";
            string siphon = room >= 0 && v.Fuel > 0.1f ? " · [F] Siphon into a jerrycan" : "";
            return $"{pour}{siphon} — {tank}";
        }

        /// <summary>E: the aimed part's main action.</summary>
        public void Interact(GameController gc)
        {
            VehicleState v = State;
            if (v == null) return;
            Aimed a = Current(gc);
            VehicleService vs = gc.Session.Vehicles;
            switch (a.Part)
            {
                case VehiclePart.Seat:
                    if (!IsAtv && !v.DoorOpen(0))
                    {
                        OpenDoor(gc, 0);
                        return;
                    }
                    gc.EnterVehicle(this);
                    return;
                case VehiclePart.Door:
                    if (!v.DoorOpen(a.Door)) OpenDoor(gc, a.Door);
                    else if (a.Door == 0) gc.EnterVehicle(this);
                    else if (a.Door == 1 && Def.HasGlovebox) Glovebox(gc, v);
                    else gc.VehicleAction(this, a, vs.SetDoor(Id, a.Door, false));
                    return;
                case VehiclePart.Glovebox:
                    Glovebox(gc, v);
                    return;
                case VehiclePart.Trunk:
                    if (Def.Cargo == VehicleCargo.Trunk && !v.TrunkOpen)
                    {
                        gc.VehicleAction(this, a, vs.SetTrunk(Id, true));
                        return;
                    }
                    gc.OpenVehicle(this, Afterfall.Presentation.UI.VehicleWindow.Mode.Cargo);
                    return;
                case VehiclePart.Hood:
                    if (!v.HoodOpen) gc.VehicleAction(this, a, vs.SetHood(Id, true));
                    else gc.OpenVehicle(this, Afterfall.Presentation.UI.VehicleWindow.Mode.Engine);
                    return;
                case VehiclePart.FuelFiller:
                    Pour(gc, v);
                    return;
                default:
                    if (IsAtv) gc.EnterVehicle(this);
                    else gc.OpenVehicle(this);
                    return;
            }
        }

        /// <summary>F: the aimed part's second action (shut what is open, drop the tailgate, siphon).</summary>
        public void Secondary(GameController gc)
        {
            VehicleState v = State;
            if (v == null) return;
            Aimed a = Current(gc);
            VehicleService vs = gc.Session.Vehicles;
            switch (a.Part)
            {
                case VehiclePart.Seat:
                    if (v.DoorOpen(0)) gc.VehicleAction(this, new Aimed(VehiclePart.Door, 0), vs.SetDoor(Id, 0, false));
                    return;
                case VehiclePart.Door:
                    if (v.DoorOpen(a.Door)) gc.VehicleAction(this, a, vs.SetDoor(Id, a.Door, false));
                    return;
                case VehiclePart.Glovebox:
                    if (v.GloveboxOpen) gc.VehicleAction(this, a, vs.SetGlovebox(Id, false));
                    else if (v.DoorOpen(1)) gc.VehicleAction(this, new Aimed(VehiclePart.Door, 1), vs.SetDoor(Id, 1, false));
                    return;
                case VehiclePart.Trunk:
                    if (Def.Cargo == VehicleCargo.Bed) gc.VehicleAction(this, a, vs.SetTrunk(Id, !v.TrunkOpen));
                    else if (Def.Cargo == VehicleCargo.Trunk && v.TrunkOpen) gc.VehicleAction(this, a, vs.SetTrunk(Id, false));
                    return;
                case VehiclePart.Hood:
                    if (v.HoodOpen) gc.VehicleAction(this, a, vs.SetHood(Id, false));
                    return;
                case VehiclePart.FuelFiller:
                    int room = FuelRules.CanWithRoom(gc.Session.Player.Inventory);
                    if (room < 0)
                    {
                        gc.Toast("You need a jerrycan with room in it.", Severity.Warning);
                        return;
                    }
                    gc.StartFuel(FuelEnd.Vehicle(Id), FuelEnd.Can(room), this, a);
                    return;
            }
        }

        private void OpenDoor(GameController gc, int door)
        {
            if (!DoorSwingClear(door, out string blocker))
            {
                gc.Toast($"The {VehicleRules.DoorName(Def, door)} cannot open: {blocker}.", Severity.Warning);
                return;
            }
            gc.VehicleAction(this, new Aimed(VehiclePart.Door, door), gc.Session.Vehicles.SetDoor(Id, door, true));
        }

        private void Glovebox(GameController gc, VehicleState v)
        {
            if (!v.GloveboxOpen)
            {
                gc.VehicleAction(this, new Aimed(VehiclePart.Glovebox), gc.Session.Vehicles.SetGlovebox(Id, true));
                return;
            }
            gc.OpenVehicle(this, Afterfall.Presentation.UI.VehicleWindow.Mode.Glovebox);
        }

        private void Pour(GameController gc, VehicleState v)
        {
            Inventory bag = gc.Session.Player.Inventory;
            int can = FuelRules.CanWithFuel(bag);
            if (can >= 0)
            {
                gc.StartFuel(FuelEnd.Can(can), FuelEnd.Vehicle(Id), this, new Aimed(VehiclePart.FuelFiller));
                return;
            }
            if (bag.Available(VehicleRules.FuelItem) > 0)
            {
                gc.VehicleAction(this, new Aimed(VehiclePart.FuelFiller), gc.Session.Vehicles.Refuel(Id));
                return;
            }
            gc.Toast("You need a jerrycan with fuel in it, or a sealed fuel can.", Severity.Warning);
        }

        public void InteractHeld(GameController gc, float dt) { }
    }
}
