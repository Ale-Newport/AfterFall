using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Outbreak;

namespace Afterfall.Domain.World
{
    // The dead of the streets: where somebody comes to lie.
    public sealed partial class StreetTraffic
    {
        private readonly List<(Vec3 Feet, Vec3 Along)> _lying = new List<(Vec3, Vec3)>();

        /// <summary>
        /// Where somebody who goes down at <paramref name="at"/> comes to lie: beside those who lie there already and not in them,
        /// but never through a wall. Settled as they fall, so the body that is laid there later does not move any more.
        /// </summary>
        private Vec3 LieApart(StreetPerson who, Vec3 at)
        {
            LyingAround.Gather(_world, null, at, 2f * CorpseRules.Length + CorpseRules.MostAside, EntityId.None, who, _lying);
            if (_lying.Count == 0) return at;
            return Ground(CorpseRules.Beside(at, CorpseRules.Along(who.Yaw, who.OnFace), _lying, place => _map.Blocked(at, place) ? at : place));
        }
    }
}
