using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Colony
{
    // Which way the people of the city's streets look while they stand somewhere.
    public sealed partial class ColonySystem
    {
        /// <summary>How long they look one way, and how near two of them turn to each other.</summary>
        private const double LookSeconds = 13;
        private const float CompanyRadius = 3.2f;

        /// <summary>
        /// Traders face their counter while they sort their goods, and the lane between. Everybody else looks at whoever stands beside
        /// them, into a shop or at the street, and somewhere else after a while. It follows from the time, their id and the place.
        /// </summary>
        private void LookAbout(ColonistState c, double now, bool market, bool work)
        {
            long id = c.Id.Value;
            if (Streets == null || (id + (long)(now * 4)) % 8 != 0 || !SurvivorSeeds.OfTheStreets(c.SeedKey)) return;
            int turn = DeterministicRandom.Derive(_world.Seed, "look:" + id + ":" + (long)((now + id % 11) / LookSeconds)).Range(0, 30);
            if (market)
            {
                Structure stall = _world.StructureAtKey(c.SeedKey.Substring("survivor:".Length));
                if (stall == null) return;
                float counter = stall.Position.Z < c.Position.Z ? 180f : 0f;
                c.Yaw = work ? counter : counter + 180f + (turn % 5 - 2) * 26f;
                return;
            }
            ColonistState company = null;
            float nearest = CompanyRadius;
            foreach (ColonistState other in _world.Colonists.Values)
            {
                if (other == c || other.Recruited || other.HasMoveTarget || other.Activity == ColonistActivity.Down || IsHidden(other)) continue;
                float d = Vec3.DistanceXZ(other.Position, c.Position);
                if (d >= nearest || d < .1f) continue;
                nearest = d;
                company = other;
            }
            if (company != null) c.Yaw = StreetTraffic.Heading(company.Position - c.Position);
            else if (Streets.LooksAt(c.Position, turn, out float yaw)) c.Yaw = yaw;
        }
    }
}
