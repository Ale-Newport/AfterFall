using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Colony
{
    // How the named people of the coast take the fall: what they say, and where they keep to as their district goes.
    public sealed partial class ColonySystem
    {
        /// <summary>The timeline of the fall; null in a game without one, where people keep their own stories.</summary>
        public OutbreakTimeline Outbreak { get; set; }

        private readonly List<Vec3> _kept = new List<Vec3>();

        /// <summary>Market traders shut up shop at this hour once their district is uneasy.</summary>
        public const double MarketCloses = 16;

        private const string LeftStory = "I couldn't live like that at your place. A bed under a roof and food in store, and I might give it another try.";

        /// <summary>Someone who lived at the settlement and walked out.</summary>
        public static bool LeftSettlement(ColonistState c) => c.Story == LeftStory;

        /// <summary>What someone not yet recruited says and asks for now.</summary>
        public StreetStories.Terms TermsOf(ColonistState c)
        {
            // Someone who left the settlement has their own reasons.
            if (Outbreak == null || c.SeedKey.Length == 0 || LeftSettlement(c)) return new StreetStories.Terms { Story = c.Story, Item = c.WantsItem, Count = c.WantsCount };
            string job = "";
            float best = 0;
            foreach (KeyValuePair<JobType, float> kv in c.Skills)
                if (kv.Value > best || (kv.Value == best && string.CompareOrdinal(kv.Key.ToString(), job) < 0))
                {
                    best = kv.Value;
                    job = kv.Key.ToString();
                }
            return Terms(c.SeedKey, job, c.Anchored ? c.Anchor : c.Position, c.Story, c.WantsItem, c.WantsCount);
        }

        /// <summary>The same for a walker at one of the city's crossings.</summary>
        public StreetStories.Terms TermsOf(StreetTraffic.District walker) => TermsOf(walker.Identity, walker.A);

        private StreetStories.Terms TermsOf(SurvivorSeed seed, Vec3 at)
        {
            string job = "";
            float best = 0;
            foreach (KeyValuePair<string, float> kv in seed.Skills)
                if (kv.Value > best || (kv.Value == best && string.CompareOrdinal(kv.Key, job) < 0))
                {
                    best = kv.Value;
                    job = kv.Key;
                }
            return Terms(seed.Key, job, at, seed.Story, seed.WantsItem, seed.WantsCount);
        }

        private StreetStories.Terms Terms(string key, string job, Vec3 at, string story, string item, int count)
        {
            if (Outbreak == null) return new StreetStories.Terms { Story = story ?? "", Item = item ?? "", Count = count };
            OutbreakTimeline.Place place = Outbreak.PlaceAt(at.X, at.Z);
            return StreetStories.Of(_world.Seed, key, SurvivorSeeds.TradeOf(job), Outbreak.StageOf(place, _world.Clock.ElapsedSeconds), place.Name, story ?? "", item, count);
        }

        private const string Inside = "Keeping out of sight";

        /// <summary>The infected have the streets where someone not yet recruited lives, or are about to.</summary>
        private bool StaysIndoors(ColonistState c, double now) => Outbreak != null && c.SeedKey.Length > 0 && Outbreak.StageAt(c.Anchor, now) >= DistrictStage.Falling;

        /// <summary>
        /// True while the state of the district decides what someone not yet recruited does: traders close early, and
        /// once the infected have the streets the people who stayed go in at a door and come out to the survivor who stands before it.
        /// </summary>
        private bool FollowStage(ColonistState c, double now, float dt, float toPlayer)
        {
            if (Outbreak == null || c.SeedKey.Length == 0) return false;
            DistrictStage stage = Outbreak.StageAt(c.Anchor, now);
            if (stage < DistrictStage.Uneasy) return false;
            if (stage < DistrictStage.Falling)
            {
                if (_world.Clock.Hours24 < MarketCloses || !c.SeedKey.StartsWith("survivor:market:", StringComparison.Ordinal)) return false;
                if (toPlayer < 5f) return false;
                StayAt(c, c.Anchor, "Packing up the stall", "Closed early today", dt);
                return true;
            }
            long id = c.Id.Value;
            // At the first sight of it, and again when the door they went to has been locked or boarded up since.
            if ((_world.Outbreak.Inside.Add(id) || (Vec3.DistanceXZ(c.Position, c.Anchor) < 1.6f && (id + (long)(now * 4)) % 8 == 0 && !(Streets?.AtDoor(c.Anchor) ?? true))) &&
                Streets != null && Streets.Shelter(c.Position, DoorsKept(c), out Vec3 step)) c.Anchor = step;
            if (toPlayer < 5f)
            {
                c.HasMoveTarget = false;
                c.Activity = ColonistActivity.Idle;
                c.Status = "Talking to you";
                return true;
            }
            StayAt(c, c.Anchor, "Getting off the street", Inside, dt);
            if (!c.HasMoveTarget && toPlayer > CallRadius && Streets != null && Vec3.DistanceXZ(c.Position, c.Anchor) < 1.6f && Streets.AtDoor(c.Position)) _world.Outbreak.Hidden.Add(c.Id.Value);
            return true;
        }

        // Where the others who stayed in the fallen districts keep to: everybody has a doorway of their own.
        private List<Vec3> DoorsKept(ColonistState but)
        {
            _kept.Clear();
            foreach (ColonistState c in _world.Colonists.Values)
                if (c != but && !c.Recruited && _world.Outbreak.Inside.Contains(c.Id.Value)) _kept.Add(c.Anchor);
            return _kept;
        }

        private void StayAt(ColonistState c, Vec3 spot, string going, string there, float dt)
        {
            if (Vec3.DistanceXZ(c.Position, spot) > 1f && !(c.HasMoveTarget && Movement.CannotReach(c)))
            {
                c.MoveTarget = spot;
                c.HasMoveTarget = true;
                if (!Movement.Step(c, WalkSpeed * .6f, .8f, dt))
                {
                    c.Activity = ColonistActivity.Moving;
                    c.Status = going;
                    return;
                }
            }
            c.HasMoveTarget = false;
            c.Activity = ColonistActivity.Idle;
            c.Status = there;
        }
    }
}
