using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Content;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Corpses
{
    /// <summary>
    /// Everybody who lies on the ground around a place, whoever they were and whether or not they are a body already: the dead,
    /// the infected that are down, people of the street and settlers who have just fallen. Whoever falls next comes down beside
    /// them (<see cref="CorpseRules.Beside"/>), not in them.
    /// </summary>
    public static class LyingAround
    {
        /// <summary>
        /// Fills <paramref name="into"/> with where the feet of those within <paramref name="near"/> metres rest and which way they
        /// lie from there. The one who falls now is left out: an infected or a settler by id, somebody of the street by themselves.
        /// </summary>
        public static void Gather(WorldState world, ContentDatabase content, Vec3 at, float near, EntityId but, StreetPerson who, List<(Vec3 Feet, Vec3 Along)> into)
        {
            into.Clear();
            foreach (CorpseState c in world.Corpses.Values)
                if (!c.Held && Vec3.Distance(c.Position, at) < near) into.Add((c.Position, CorpseRules.Along(c)));
            foreach (ZombieState z in world.Zombies.Values)
                if ((z.IsDead || z.Down > 0f) && !z.Id.Equals(but) && Vec3.Distance(z.Position, at) < near) into.Add(Of(z, content?.Archetype(z.Archetype)?.Crawls == true));
            foreach (ColonistState c in world.Colonists.Values)
                if (c.Activity == ColonistActivity.Down && !c.Id.Equals(but) && Vec3.Distance(c.Position, at) < near) into.Add((c.Position, CorpseRules.Along(c.Yaw, c.FellForward)));
            foreach (StreetPerson p in world.Outbreak.People)
                if (p != who && (p.Mood == StreetMood.Down || p.Mood == StreetMood.Dead) && Vec3.Distance(p.At, at) < near) into.Add((p.At, CorpseRules.Along(p.Yaw, p.OnFace)));
        }

        /// <summary>Where the feet of an infected on the ground come to rest and which way it lies from there (see <see cref="CorpseRules.Of(ZombieState, WorldState, bool)"/>).</summary>
        public static (Vec3 Feet, Vec3 Along) Of(ZombieState z, bool crawls)
        {
            Vec3 along = CorpseRules.Along(z.Yaw, z.FellForward || crawls), rests = z.Position + new Vec3(z.PushX, 0f, z.PushZ);
            return (crawls ? rests - along * z.Ahead : rests, along);
        }
    }
}
