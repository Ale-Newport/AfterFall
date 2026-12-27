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
        private Vector3 FillerLocal => new Vector3(Def.FillerX, Def.FillerY, Def.FillerZ);

        /// <summary>The part of the vehicle at a world point (the aim's hit point).</summary>
        public Aimed PartAt(Vector3 world)
        {
            Vector3 lp = transform.InverseTransformPoint(world);
            if ((lp - FillerLocal).magnitude < (IsAtv ? 0.3f : 0.42f)) return new Aimed(VehiclePart.FuelFiller);
            if (IsAtv) return lp.z < -0.55f || lp.z > 0.62f ? new Aimed(VehiclePart.Trunk) : new Aimed(VehiclePart.Seat);

            float half = Def.SizeX * 0.5f;
            bool pickup = Def.Cargo == VehicleCargo.Bed;
            VehicleState v = State;
            // An open door sticks out from the side: aiming at it means that door.
            for (int i = 0; i < _doors.Length; i++)
            {
                if (v == null || !v.DoorOpen(i) || Mathf.Sign(lp.x) != _doorSides[i] || Mathf.Abs(lp.x) < half + 0.04f) continue;
                if (lp.z > _doorSpanBack[i] - 0.35f && lp.z < _doorSpanFront[i] + 0.1f && lp.y > 0.2f) return new Aimed(VehiclePart.Door, i);
            }
            if (lp.z > 0.95f && lp.y > 0.55f || lp.z > Def.SizeZ * 0.5f - 0.25f) return new Aimed(VehiclePart.Hood);
            if (!pickup && (lp.z < -1.15f && lp.y > 0.55f || lp.z < -Def.SizeZ * 0.5f + 0.25f)) return new Aimed(VehiclePart.Trunk);
            if (pickup && lp.z < -0.58f) return new Aimed(VehiclePart.Trunk);
            if (Mathf.Abs(lp.x) > half * 0.6f)
                for (int i = 0; i < _doors.Length; i++)
                {
                    if (Mathf.Sign(lp.x) != _doorSides[i] || lp.z < _doorSpanBack[i] || lp.z > _doorSpanFront[i]) continue;
                    // High on a side whose front door is open: reaching into the cabin.
                    if (v != null && v.DoorOpen(i) && lp.y > 0.9f && i < 2) return new Aimed(i == 0 ? VehiclePart.Seat : VehiclePart.Glovebox, i);
                    return new Aimed(VehiclePart.Door, i);
                }
            return new Aimed(VehiclePart.Body);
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
            if (door < 0 || door >= _doors.Length) return transform.TransformPoint(new Vector3(-Def.SizeX * 0.5f, 0.9f, 0f));
            float len = _doorSpanFront[door] - _doorSpanBack[door];
            return _doors[door].TransformPoint(new Vector3(_doorSides[door] * 0.02f, 0.26f, -len + 0.14f));
        }

        /// <summary>
        /// The door's pull handle as a hand takes it: the palm against the door and the fingers hooked down
        /// behind the bar (across it, so they can close round it, and in line with a forearm reaching down to it).
        /// </summary>
        public HandHold DoorHold(int door)
        {
            Vector3 point = DoorHandle(door);
            if (door < 0 || door >= _doors.Length) return new HandHold(point, Vector3.zero, Vector3.zero);
            Transform d = _doors[door];
            return new HandHold(point, d.TransformDirection(new Vector3(-_doorSides[door], 0f, 0f)), d.TransformDirection(Vector3.down));
        }

        /// <summary>Where the survivor reaches to use an aimed part.</summary>
        public Vector3 ReachPoint(Aimed a)
        {
            switch (a.Part)
            {
                case VehiclePart.Door: return DoorHandle(a.Door);
                case VehiclePart.Trunk: return transform.TransformPoint(new Vector3(0f, IsAtv ? 0.9f : 0.95f, IsAtv ? -0.86f : -Def.SizeZ * 0.5f + 0.1f));
                case VehiclePart.Hood: return transform.TransformPoint(new Vector3(0f, 0.92f, Def.SizeZ * 0.5f - 0.1f));
                case VehiclePart.FuelFiller: return transform.TransformPoint(FillerLocal);
                case VehiclePart.Glovebox: return transform.TransformPoint(new Vector3(0.42f, 0.88f, 0.65f));
                default: return transform.TransformPoint(new Vector3(0f, 0.9f, 0f));
            }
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
            Vector3 centre = transform.TransformPoint((_wheelLeft + _wheelRight) * 0.5f);
            if (IsAtv)
            {
                Vector3 fwd = transform.rotation * Quaternion.Euler(0f, Steer * 25f, 0f) * Vector3.forward;
                left = new HandHold(l, -transform.up, fwd);
                right = new HandHold(r, -transform.up, fwd);
                return;
            }
            Quaternion tilt = transform.rotation * Quaternion.Euler(-30f, 0f, 0f);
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
            Vector3 centre = (_wheelLeft + _wheelRight) * 0.5f;
            float r = (_wheelRight - _wheelLeft).magnitude * 0.5f;
            if (IsAtv)
            {
                // Handlebars swing about the steering column: turning right brings the left grip forward.
                Quaternion bar = Quaternion.Euler(0f, Steer * 25f, 0f);
                left = transform.TransformPoint(centre + bar * new Vector3(-r, 0f, 0f));
                right = transform.TransformPoint(centre + bar * new Vector3(r, 0f, 0f));
                return;
            }
            // The rim leans back 60° (its plane holds X and (0, 0.87, −0.5)); turning right (clockwise) raises the left hand and lowers the right.
            float a = Steer * 70f * Mathf.Deg2Rad;
            Quaternion tilt = Quaternion.Euler(-30f, 0f, 0f);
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
            if (door < 0 || door >= _doors.Length) return true;
            float len = _doorSpanFront[door] - _doorSpanBack[door];
            float side = _doorSides[door];
            float a = DoorOpenDegrees * 0.75f * Mathf.Deg2Rad;
            // The door's open position (a slab from the hinge, out and back), sampled at its middle.
            Vector3 hinge = _doors[door].parent.TransformPoint(_doors[door].localPosition);
            Vector3 outDir = transform.TransformDirection(new Vector3(side * Mathf.Sin(a), 0f, -Mathf.Cos(a)));
            Vector3 centre = hinge + outDir * (len * 0.55f) + Vector3.up * 0.32f;
            Quaternion rot = Quaternion.LookRotation(outDir, Vector3.up);
            int mask = Layers.Mask(Layers.Structure, Layers.Prop, Layers.Vehicle, Layers.Resource) | 1;
            foreach (Collider c in Physics.OverlapBox(centre, new Vector3(0.05f, 0.4f, len * 0.42f), rot, mask, QueryTriggerInteraction.Ignore))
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
