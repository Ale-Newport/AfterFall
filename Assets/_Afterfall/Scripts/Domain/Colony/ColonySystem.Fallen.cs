using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Colony
{
    // Where somebody comes to lie, and what those who cross the middle junction do about a body on their way (BodySight).
    public sealed partial class ColonySystem
    {
        private readonly List<(Vec3 Feet, Vec3 Along)> _lying = new List<(Vec3, Vec3)>();
        private readonly List<BodySight.Lies> _bodies = new List<BodySight.Lies>();

        /// <summary>
        /// Somebody who dies where others lie already comes down beside them. It is settled as they fall: the body that is laid
        /// there later (<see cref="CorpseRules.SettleSeconds"/>) must not move any more.
        /// </summary>
        public void FallBeside(ColonistState c)
        {
            if (!(Movement is IColonistRoom room)) return;
            LyingAround.Gather(_world, _content, c.Position, 2f * CorpseRules.Length + CorpseRules.MostAside, c.Id, null, _lying);
            if (_lying.Count > 0) c.Position = CorpseRules.Beside(c.Position, CorpseRules.Along(c.Yaw, c.FellForward), _lying, place => room.Towards(c, place));
        }

        /// <summary>The key a crossing of the middle junction has among those of the streets.</summary>
        private static int BodyKey(int arm) => -1 - arm;

        /// <summary>Whether someone who crosses the middle junction stands there and looks at a body.</summary>
        public bool LooksAtBody(ColonistState c)
        {
            if (_world.Outbreak.Looked.Count == 0 || c.HasMoveTarget) return false;
            int arm = NorthbridgeJunction.Crossing(c.SeedKey);
            return arm >= 0 && _world.Outbreak.Looked.TryGetValue(BodyKey(arm), out double looked) && _world.Clock.ElapsedSeconds < looked + BodySight.LookSeconds;
        }

        /// <summary>True while the sight of a body keeps them where they are; whoever turns back from it has their way changed here.</summary>
        private bool StopsAtBody(ColonistState c, int arm, Vec3 a, Vec3 b, double now, bool onStreet)
        {
            OutbreakState streets = _world.Outbreak;
            if (_world.Corpses.Count == 0) return false;
            int key = BodyKey(arm);
            if (!streets.Looked.TryGetValue(key, out double looked)) looked = OutbreakState.Never;
            _bodies.Clear();
            foreach (CorpseState one in _world.Corpses.Values)
                if (!one.Held && one.DiedAt > looked && Vec3.Distance(one.Position, c.Position) < 40f) _bodies.Add(new BodySight.Lies(one));
            if (_bodies.Count > 0 && BodySight.News(_bodies, c.Position, a, b, onStreet, looked, null, out Vec3 body))
            {
                streets.Looked[key] = looked = now;
                if (onStreet && c.HasMoveTarget && BodySight.TurnsBack(_world.Seed, key, looked))
                {
                    Vec3 back = Vec3.DistanceXZ(c.MoveTarget, a) < Vec3.DistanceXZ(c.MoveTarget, b) ? b : a;
                    c.MoveTarget = _world.Layout.Ground(back.X, back.Z);
                }
                c.Yaw = (float)(Math.Atan2(body.X - c.Position.X, body.Z - c.Position.Z) * 180.0 / Math.PI);
            }
            if (now < looked + BodySight.LookSeconds)
            {
                c.HasMoveTarget = false;
                c.Activity = ColonistActivity.Idle;
                c.Status = "Looking at the body";
                return true;
            }
            if (onStreet)
            {
                // Out of the road again, to where they had made up their mind to go.
                if (now < looked + BodySight.LookSeconds + 1.0 && Math.Min(Vec3.DistanceXZ(c.MoveTarget, a), Vec3.DistanceXZ(c.MoveTarget, b)) < 1f) c.HasMoveTarget = true;
                return false;
            }
            if (now >= looked + BodySight.WarySeconds || !BodySight.TurnsBack(_world.Seed, key, looked)) return false;
            c.HasMoveTarget = false;
            c.Activity = ColonistActivity.Idle;
            c.Status = "Keeping away from the body";
            return true;
        }
    }
}
