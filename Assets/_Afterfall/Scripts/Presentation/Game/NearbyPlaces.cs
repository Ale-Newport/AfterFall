using System.Collections.Generic;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    /// <summary>A container within the survivor's reach, or the ground around them.</summary>
    public sealed class NearbyPlace
    {
        /// <summary>The thing in the world it is (a view, or a view and which compartment); null for the ground.</summary>
        public object View;
        public VehiclePart Part;
        public string Name;
        public float Distance;

        /// <summary>Its contents; none for furniture nobody has opened yet, and for the ground.</summary>
        public EntityId Inventory;

        /// <summary>What lies on the ground (the ground only).</summary>
        public readonly List<EntityId> Drops = new List<EntityId>();

        public bool IsGround => View == null;

        public bool Is(NearbyPlace other) => other != null && View == other.View && Part == other.Part;
    }

    public sealed partial class GameController
    {
        private readonly HashSet<IInteractable> _placesSeen = new HashSet<IInteractable>();

        /// <summary>
        /// Everything within the survivor's reach that things can be taken out of, nearest first: furniture, crates, open
        /// compartments of vehicles and what lies on the ground. Nothing behind a wall, a closed door or a lock.
        /// </summary>
        public void PlacesInReach(List<NearbyPlace> into)
        {
            into.Clear();
            _placesSeen.Clear();
            Vector3 me = Player.transform.position + Vector3.up;
            int mask = Layers.Mask(Layers.Interactable, Layers.Structure, Layers.Prop, Layers.Vehicle);
            int count = Physics.OverlapSphereNonAlloc(me, GameSession.ContainerAccessRange, _nearTargets, mask, QueryTriggerInteraction.Collide);
            Collider[] near = count == _nearTargets.Length ? Physics.OverlapSphere(me, GameSession.ContainerAccessRange, mask, QueryTriggerInteraction.Collide) : _nearTargets;
            NearbyPlace ground = null;
            WorldState w = Session.World;
            for (int i = 0; i < (near == _nearTargets ? count : near.Length); i++)
            {
                IInteractable it = near[i].GetComponentInParent<IInteractable>();
                if (it == null || !_placesSeen.Add(it)) continue;
                switch (it)
                {
                    case FittingView fitting:
                        if (!fitting.Stores || !fitting.isActiveAndEnabled || w.RemovedFittings.Contains(fitting.Key) || !Session.ReachesFitting(fitting.FocusPoint.ToSim())) break;
                        FittedStore store = w.StoreAt(fitting.Key);
                        Add(fitting, fitting.FocusPoint, Capital(FittingView.Label(fitting.Kind)), store?.Contents.Id ?? EntityId.None);
                        break;
                    case StructureView piece:
                        if (w.Structures.TryGetValue(piece.Id, out Structure s) && s.IsComplete && s.Storage != null && Session.StopFor(s.SeedKey) == null && Session.CanAccess(s.Storage.Id, out _))
                            Add(piece, piece.TakePoint(me), piece.StorageName(s), s.Storage.Id);
                        break;
                    case DropView drop:
                        if (!w.Drops.TryGetValue(drop.Id, out WorldDrop d) || !Session.CanAccess(d.Contents.Id, out _) || !InSight(drop, drop.FocusPoint)) break;
                        if (ground == null) into.Add(ground = new NearbyPlace { Name = "On the ground", Distance = float.MaxValue });
                        ground.Drops.Add(d.Contents.Id);
                        ground.Distance = Mathf.Min(ground.Distance, Vector3.Distance(me, drop.FocusPoint));
                        break;
                    case CorpseView dead:
                        if (Session.BodyInReach(dead.Id, out Afterfall.Domain.Corpses.CorpseState body))
                            Add(dead, dead.FocusPoint, Capital(BodyName(body)), body.Contents?.Id ?? EntityId.None);
                        break;
                    case VehicleView car:
                        if (!w.Vehicles.TryGetValue(car.Id, out VehicleState v)) break;
                        if (v.Storage != null && Session.CanAccess(v.Storage.Id, out _)) Add(car, car.ReachPoint(new VehicleView.Aimed(VehiclePart.Trunk)), $"{car.Def.Name}: {v.Storage.Label}", v.Storage.Id, VehiclePart.Trunk);
                        if (v.Glovebox != null && Session.CanAccess(v.Glovebox.Id, out _)) Add(car, car.ReachPoint(new VehicleView.Aimed(VehiclePart.Glovebox)), $"{car.Def.Name}: {v.Glovebox.Label}", v.Glovebox.Id, VehiclePart.Glovebox);
                        break;
                }
            }
            into.Sort((a, b) => a.Distance.CompareTo(b.Distance));

            void Add(IInteractable view, Vector3 point, string name, EntityId inventory, VehiclePart part = default)
            {
                if (InSight(view, point)) into.Add(new NearbyPlace { View = view, Part = part, Name = name, Inventory = inventory, Distance = Vector3.Distance(me, point) });
            }
        }

        /// <summary>
        /// Where a thing let go of comes to lie (<see cref="GameSession.RestingPlace"/>): short of whatever stands before the
        /// survivor, on the floor or the stair under that spot, so that it can be seen and picked up again.
        /// </summary>
        private Afterfall.Core.Vec3 RestingPlace(Afterfall.Core.Vec3 feet, Afterfall.Core.Vec3 ahead)
        {
            const float knee = 0.45f, radius = 0.18f;
            Vector3 from = feet.ToUnity(), way = Flat(ahead.ToUnity() - from);
            float far = way.magnitude;
            if (far < 0.05f || Player == null || Player.Vehicle != null) return ahead;
            way /= far;
            // From a little behind the chest: a body stands closer to a cupboard than the sphere is wide.
            Vector3 start = from + Vector3.up * knee - way * 0.15f;
            if (Physics.SphereCast(start, radius, way, out RaycastHit wall, far + 0.15f, Layers.SolidMask, QueryTriggerInteraction.Ignore)) far = Mathf.Max(0f, wall.distance - 0.15f);
            Vector3 spot = from + way * far;
            if (Physics.Raycast(spot + Vector3.up * knee, Vector3.down, out RaycastHit floor, 3f, Layers.SolidMask, QueryTriggerInteraction.Ignore)) spot.y = floor.point.y;
            return spot.ToSim();
        }

        private static string Capital(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);

        /// <summary>Puts a hand on a place within reach, stepping up to it when it is a step away.</summary>
        public void ReachInto(NearbyPlace place)
        {
            switch (place.View)
            {
                case FittingView fitting when fitting != null: Player.TakeFrom(fitting.FocusPoint, true); break;
                case StructureView piece when piece != null: Player.TakeFrom(piece.TakePoint(Player.transform.position), true); break;
                case CorpseView dead when dead != null: KneelTo(dead); break;
                case VehicleView car when car != null:
                    // Beside its trunk the hands search in it while the window is open; from a seat, or at the glovebox, one goes there.
                    ReachFor(car, new VehicleView.Aimed(place.Part), place.Part == VehiclePart.Trunk && Player.Vehicle == null ? BodyAction.Search : BodyAction.Reach, true);
                    break;
                default:
                    if (place.IsGround && place.Drops.Count > 0 && Session.World.Drops.TryGetValue(Session.World.OwnerOf(place.Drops[0]), out WorldDrop d))
                        Player.Act(BodyAction.PickUp, d.Position.ToUnity() + Vector3.up * 0.1f);
                    break;
            }
        }
    }
}
