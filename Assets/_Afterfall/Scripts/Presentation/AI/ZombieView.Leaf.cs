using Afterfall.Domain.AI;
using Afterfall.Domain.Construction;
using UnityEngine;

namespace Afterfall.Presentation
{
    public sealed partial class ZombieView
    {
        /// <summary>How far a hand is beside the middle of the body when it comes down (m).</summary>
        private const float HandsApart = 0.25f;

        /// <summary>Its arms go up for a blow. One that falls on a closed door ends at the leaf, on the side it stands on.</summary>
        public void Strike(ZombieState z, in ZombieDecision d)
        {
            Rig.PlaySwing(z.WindUp);
            if (!d.Breaks || !_gc.Session.World.Structures.TryGetValue(z.BreachTarget, out Structure door)) return;
            BuildingDefinition def = _gc.Session.Content.Building(door.DefId);
            if (def == null || !def.IsDoor) return;
            Vector3 at = door.Position.ToUnity(), outward = Quaternion.Euler(0f, door.Yaw, 0f) * (DoorRules.InFront(door, z.Position) ? Vector3.forward : Vector3.back);
            // The leaf hangs in the middle of its frame. One that others keep beside the opening strikes the jamb.
            float aside = Mathf.Abs(Vector3.Dot(z.Position.ToUnity() - at, Vector3.Cross(Vector3.up, outward)));
            Rig.StrikesOn(at + outward * (aside > def.SizeX * 0.5f - HandsApart ? def.SizeZ * 0.5f : StructureModels.DoorLeafThickness * 0.5f), outward);
        }
    }
}
