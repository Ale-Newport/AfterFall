using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Corpses;

namespace Afterfall.Domain.Colony
{
    // Where somebody comes to lie.
    public sealed partial class ColonySystem
    {
        private readonly List<(Vec3 Feet, Vec3 Along)> _lying = new List<(Vec3, Vec3)>();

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
    }
}
