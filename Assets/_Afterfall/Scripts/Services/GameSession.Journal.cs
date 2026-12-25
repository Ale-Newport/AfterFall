using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Progress;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    // The journal of objectives and the small deeds it counts.
    public sealed partial class GameSession
    {
        /// <summary>What to do next, and what has been done.</summary>
        public Journal Journal { get; private set; }

        /// <summary>Counts something the survivor did (<see cref="Deeds"/>) that leaves no other trace.</summary>
        public void Did(string deed)
        {
            World.Deeds.TryGetValue(deed, out int n);
            World.Deeds[deed] = n + 1;
        }

        /// <summary>The survivor sat or lay down; it counts for the journal behind closed doors.</summary>
        private void Rested()
        {
            if (BehindClosedDoors(Player.Position)) Did(Deeds.Rest);
        }

        /// <summary>Whether a place is a room with a door or more, all of them shut.</summary>
        public bool BehindClosedDoors(Vec3 at)
        {
            if (World.Layout?.RoomAt(at, out _) == null) return false;
            bool any = false;
            foreach (Structure s in World.StructuresNear(at, 7f))
            {
                BuildingDefinition def = Content.Building(s.DefId);
                if (!DoorRules.IsDoor(s, def) || System.Math.Abs(s.Position.Y - at.Y) > 2f || Vec3.DistanceXZ(s.Position, at) > 7f) continue;
                if (DoorRules.IsPassable(s, def)) return false;
                any = true;
            }
            return any;
        }
    }
}
