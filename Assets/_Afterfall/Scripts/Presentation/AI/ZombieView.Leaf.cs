using Afterfall.Domain.AI;
using Afterfall.Domain.Construction;
using UnityEngine;

namespace Afterfall.Presentation
{
    public sealed partial class ZombieView
    {
        /// <summary>Its arms go up for a blow. One that falls on a closed door ends at the leaf, on the side it stands on.</summary>
        public void Strike(ZombieState z, in ZombieDecision d)
        {
            Rig.PlaySwing(z.WindUp);
            if (!d.Breaks || !_gc.Session.World.Structures.TryGetValue(z.BreachTarget, out Structure door)) return;
            BuildingDefinition def = _gc.Session.Content.Building(door.DefId);
            if (def == null || !def.IsDoor) return;
            Vector3 at = door.Position.ToUnity(), outward = Quaternion.Euler(0f, door.Yaw, 0f) * (DoorRules.InFront(door, z.Position) ? Vector3.forward : Vector3.back);
            Rig.StrikesOn(at + outward * (StructureModels.DoorLeafThickness * .5f), outward, def.SizeX, def.SizeZ);
        }
    }
}
