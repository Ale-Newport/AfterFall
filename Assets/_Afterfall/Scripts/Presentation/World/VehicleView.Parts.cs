using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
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
                case VehiclePart.Trunk: return Lip(_body.Lids.Length > 0 ? _body.Lids[0] : null, Figures.LidHand, 1.95f);
                case VehiclePart.Hood: return Lip(_body.Bonnet, Figures.BonnetHand, 1.8f);
                case VehiclePart.FuelFiller: return transform.TransformPoint(Figures.Filler.Local());
                case VehiclePart.Glovebox: return transform.TransformPoint(Figures.Glovebox.Local());
                default: return transform.TransformPoint(new Vector3(0f, 0.9f, 0f));
            }
        }

        /// <summary>
        /// Where somebody on foot at <paramref name="from"/> steps to reach the glovebox: into the opening of the open front door on
        /// their side, by way of <paramref name="by"/> and <paramref name="then"/> if its leaf is between; <paramref name="hand"/> is how far they get in from
        /// there. False if no door on that side stands open.
        /// </summary>
        public bool ReachIn(Vector3 from, out Vector3 spot, out Vector3? by, out Vector3? then, out Vector3 hand)
        {
            spot = from;
            by = then = null;
            hand = ReachPoint(new Aimed(VehiclePart.Glovebox));
            Vector3 here = transform.InverseTransformPoint(from);
            int door = here.x < 0f ? 0 : 1;
            VehicleState v = State;
            // From before the nose or behind the tail the straight way would lead through the body.
            if (v == null || !v.DoorOpen(door) || door >= Figures.Doors.Length || Mathf.Abs(here.x) < Figures.Side) return false;
            Art.CarDoor d = Figures.Doors[door];
            const float body = PlayerCharacter.BodyRadius;
            System.Numerics.Vector3 to = Art.CarReach.Opening(Figures, d, DoorOpenDegrees, body);
            if (Art.CarReach.Past(Figures, d, DoorOpenDegrees, body, here.ToNumerics(), to, out System.Numerics.Vector3 outside, out System.Numerics.Vector3 inside))
            {
                by = transform.TransformPoint(outside.Local());
                if (outside != inside) then = transform.TransformPoint(inside.Local());
            }
            spot = transform.TransformPoint(to.Local());
            hand = transform.TransformPoint(Art.CarReach.Hand(to, Figures.Glovebox).Local());
            return true;
        }

        /// <summary>
        /// Where somebody on foot at <paramref name="from"/> steps to work with both hands in the open trunk or load space, on the bed or
        /// rack, or under the open hood, by way of <paramref name="by"/> if the body or an open door is between; <paramref name="hold"/>
        /// is the place for the hands. False for any other part, and while it is shut.
        /// </summary>
        public bool ReachOver(VehiclePart part, Vector3 from, out Vector3 spot, out Vector3? by, out System.Func<HandHold> hold)
        {
            spot = from;
            by = null;
            hold = null;
            VehicleState v = State;
            bool hood = part == VehiclePart.Hood;
            if (v == null || !(hood ? Def.HasHood && v.HoodOpen : part == VehiclePart.Trunk && (v.TrunkOpen || Def.Cargo != VehicleCargo.Trunk))) return false;
            System.Numerics.Vector3 to = Art.CarReach.Over(Figures, hood, v.TrunkOpen, PlayerCharacter.BodyRadius, transform.InverseTransformPoint(from).ToNumerics(), out System.Numerics.Vector3 hand, out System.Numerics.Vector3? round);
            if (round.HasValue) by = transform.TransformPoint(round.Value.Local());
            spot = transform.TransformPoint(to.Local());
            hold = Within(hand.Local(), new Vector3(0f, -0.5f, hood ? -1f : 1f));
            return true;
        }

        /// <summary>A place for the hands in the vehicle, palms down and the fingers along <paramref name="inward"/> (both in its own space).</summary>
        private System.Func<HandHold> Within(Vector3 at, Vector3 inward)
        {
            inward = inward.normalized;
            HandHold last = default;
            // The search goes on while its window is open, and the vehicle may be gone before that shuts.
            return () => this == null ? last : (last = new HandHold(transform.TransformPoint(at), -transform.up, transform.TransformDirection(inward)));
        }

        /// <summary>The place for the hands of somebody who reaches from <paramref name="spot"/> for <paramref name="hand"/>, both found by <see cref="ReachIn"/>.</summary>
        public System.Func<HandHold> HoldWithin(Vector3 spot, Vector3 hand)
        {
            Vector3 at = transform.InverseTransformPoint(hand), way = at - transform.InverseTransformPoint(spot);
            way.y = 0f;
            return Within(at, way.normalized + Vector3.down * 0.3f);
        }

        /// <summary>Whether somebody at <paramref name="at"/> stands in the opening of a door that is to be shut; <paramref name="clear"/> is where its leaf passes them.</summary>
        public bool InTheWayOf(int door, Vector3 at, out Vector3 clear)
        {
            clear = at;
            VehicleState v = State;
            if (v == null || v.DoorOpen(door) || door < 0 || door >= Figures.Doors.Length || _doorAngles[door] < DoorOpenDegrees * 0.5f) return false;
            if (!Art.CarReach.Swept(Figures, Figures.Doors[door], DoorOpenDegrees, PlayerCharacter.BodyRadius, transform.InverseTransformPoint(at).ToNumerics(), out System.Numerics.Vector3 spot)) return false;
            clear = transform.TransformPoint(spot.Local());
            return true;
        }

        /// <summary>Whether somebody at <paramref name="at"/> stands where the lid, tailgate or rear doors pass that are to be shut; <paramref name="clear"/> is out of their way.</summary>
        public bool UnderTheLid(Vector3 at, out Vector3 clear)
        {
            clear = at;
            VehicleState v = State;
            if (v == null || v.TrunkOpen || _body.Lids.Length == 0 || _body.Lids[0].Share < 0.5f) return false;
            if (!Art.CarReach.UnderLid(Figures, PlayerCharacter.BodyRadius, transform.InverseTransformPoint(at).ToNumerics(), out System.Numerics.Vector3 spot)) return false;
            clear = transform.TransformPoint(spot.Local());
            return true;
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

        /// <summary>Where a hand takes a lid; the edge it shuts against while the lid is up out of reach, above <paramref name="high"/>.</summary>
        private Vector3 Lip(Bodywork.Flap flap, System.Numerics.Vector3 hand, float high)
        {
            Vector3 shut = transform.TransformPoint(hand.Local());
            if (flap == null || flap.Share == 0f) return shut;
            Vector3 now = On(flap, hand);
            return now.y - transform.position.y < high ? now : shut;
        }

        /// <summary>
        /// Holds a door where it is for <paramref name="seconds"/> (until the hand has the handle), so it swings
        /// with the pull rather than before the survivor touches it.
        /// </summary>
        public void LatchDoor(int door, float seconds)
        {
            if (door >= 0 && door < _doorLatch.Length) _doorLatch[door] = seconds;
        }

        /// <summary>Holds the lid, tailgate or rear doors where they are for <paramref name="seconds"/>, as <see cref="LatchDoor"/> does a door.</summary>
        public void LatchLid(float seconds) => _lidLatch = seconds;

        /// <summary>The driver's holds on the wheel, or on a quad bike's grips; they follow the steering (<see cref="Art.CarGrips"/>).</summary>
        public void SteeringHolds(out HandHold left, out HandHold right)
        {
            left = Hold(transform, Grip(false));
            right = Hold(transform, Grip(true));
        }

        /// <summary>How the fists of <paramref name="driver"/> lie round the rim or the grips now.</summary>
        internal Grasp HeldBy(HumanoidRig driver) => new Grasp(driver, transform, Grip(false), Grip(true));

        private Art.CarGrip Grip(bool right) => IsAtv ? Art.CarGrips.Bar(Figures, right, HandsTurn) : Art.CarGrips.Rim(Figures, right, HandsTurn);

        private static HandHold Hold(Transform root, Art.CarGrip g) =>
            new HandHold(root.TransformPoint(g.Point.Local()), root.TransformDirection(g.Palm.Local()), root.TransformDirection(g.Fingers.Local()));

        /// <summary>A driver's hands measured on the figure as it is seen, against what they hold; of both the worse.</summary>
        internal readonly struct Grasp
        {
            /// <summary>From the palm to its place (m); between the fist's own axis and the rim; between the palm and the way it should face (degrees).</summary>
            public readonly float Gap, Askew, Palm;

            public Grasp(HumanoidRig driver, Transform root, Art.CarGrip left, Art.CarGrip right)
            {
                Gap = Askew = Palm = 0f;
                foreach (bool r in new[] { false, true })
                {
                    Art.CarGrip g = r ? right : left;
                    Vector3 palm = root.InverseTransformDirection(driver.PalmDirection(r)), fingers = root.InverseTransformDirection(driver.FingerDirection(r));
                    Gap = Mathf.Max(Gap, Vector3.Distance(driver.GripPoint(r), root.TransformPoint(g.Point.Local())));
                    Askew = Mathf.Max(Askew, Vector3.Angle(Vector3.Cross(fingers, palm) * (r ? -1f : 1f), g.Along.Local()));
                    Palm = Mathf.Max(Palm, Vector3.Angle(palm, g.Palm.Local()));
                }
            }

            /// <summary>Both fists are closed round it.</summary>
            public bool Holds(float gap, float askew) => Gap < gap && Askew < askew && Palm < 35f;

            public override string ToString() => $"within {Gap * 100f:0.0} cm of their places, the fists {Askew:0}° askew to what they hold, the palms off by {Palm:0}°";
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
                    if (v.Locked) return (key ? $"[E] Unlock and open the {door} (you have its key)" : $"Locked: the {door} needs its key ({AddressWords.Shown(v.LockId)})") + locked + inspect;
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
                    return "[E] Inspect the " + VehicleWords.Noun(Def) + (v.Locked ? locked : "");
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
