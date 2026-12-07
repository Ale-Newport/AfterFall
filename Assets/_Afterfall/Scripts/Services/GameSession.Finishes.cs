using System;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;

namespace Afterfall.Services
{
    // Wall finishes: painting, papering and plastering the inside of the walls the survivor stands among.
    public sealed partial class GameSession
    {
        /// <summary>Seconds of work a wall finish takes the survivor.</summary>
        public const float FinishWallSeconds = 2.5f;

        /// <summary>The complete wall nearest the survivor whose inside face they stand in front of, within reach; or null.</summary>
        public Structure WallToFinishNear(Vec3 p)
        {
            Structure best = null;
            float bestD = float.MaxValue;
            foreach (Structure s in World.StructuresNear(p, WallFinishRules.Reach + 3f))
            {
                if (!s.IsComplete) continue;
                float d = InsideDistance(s, p);
                if (d >= 0f && d < bestD)
                {
                    best = s;
                    bestD = d;
                }
            }
            return best;
        }

        /// <summary>
        /// How far in front of a wall's inside face (local −z, toward its foundation) a point stands; −1 when it is outside,
        /// past the wall's ends, on another floor or out of reach, or the structure is not a wall.
        /// </summary>
        private float InsideDistance(Structure wall, Vec3 p)
        {
            BuildingDefinition def = Content.Building(wall.DefId);
            if (!WallFinishRules.Finishable(def) || Math.Abs(p.Y - wall.Position.Y) > 1.5f) return -1f;
            double r = -wall.Yaw * Math.PI / 180.0;
            float dx = p.X - wall.Position.X, dz = p.Z - wall.Position.Z;
            float lx = (float)(dx * Math.Cos(r) + dz * Math.Sin(r));
            float lz = (float)(-dx * Math.Sin(r) + dz * Math.Cos(r));
            if (lz > 0f || Math.Abs(lx) > def.SizeX * 0.5f + 0.2f) return -1f;
            float d = Math.Max(0f, -lz - def.SizeZ * 0.5f);
            return d <= WallFinishRules.Reach ? d : -1f;
        }

        /// <summary>
        /// Paints, papers or plasters the inside of a wall with the item in <paramref name="slot"/> (<see cref="WallFinishRules"/>):
        /// the survivor stands inside the room, in front of it, with the tool the finish needs.
        /// </summary>
        public OpResult FinishWall(EntityId wallId, int slot)
        {
            if (Player.Vitals.IsDead) return OpResult.Fail("dead", DeadReason);
            if (!World.Structures.TryGetValue(wallId, out Structure s)) return OpResult.Fail("missing", "There is no wall there.");
            BuildingDefinition def = Content.Building(s.DefId);
            if (!WallFinishRules.Finishable(def)) return OpResult.Fail("not_wall", "Only walls can be painted, papered or plastered.");
            if (InsideDistance(s, Player.Position) < 0f)
                return OpResult.Fail("outside", "Stand inside the room, in front of the wall: finishes go on its inside face.");
            if (Now < Player.NextActionTime) return OpResult.Fail("busy", "");
            OpResult r = WallFinishRules.Apply(s, def, Player.Inventory, slot);
            if (!r.Ok) return r;
            Player.NextActionTime = Now + FinishWallSeconds;
            Events.Publish(new Notification(r.Message, Severity.Success));
            return r;
        }
    }
}
