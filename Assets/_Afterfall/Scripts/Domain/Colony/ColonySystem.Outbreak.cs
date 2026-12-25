using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Colony
{
    /// <summary>Whether someone standing at a point would be afraid now, and of what.</summary>
    public delegate bool FrightRule(Vec3 at, out Vec3 from);

    /// <summary>A door to run to from a point, away from what frightens them.</summary>
    public delegate bool RefugeRule(Vec3 at, Vec3 from, out Vec3 step);

    /// <summary>The nearest door of a point.</summary>
    public delegate bool ShelterRule(Vec3 at, out Vec3 step);

    // How the named people of the coast take the infected: they run for a door and stay there until it has been quiet.
    public sealed partial class ColonySystem
    {
        /// <summary>Seconds of quiet before someone who hid goes back to their day.</summary>
        public const double HideSeconds = 45.0;

        /// <summary>Set while there is an outbreak; without it people only hide from the infected hunting near them.</summary>
        public FrightRule Frightens { get; set; }

        public RefugeRule Refuge { get; set; }

        /// <summary>The nearest door of a point, whichever way.</summary>
        public ShelterRule Shelter { get; set; }

        /// <summary>The timeline of the fall; null in a game without one, where people keep their own stories.</summary>
        public OutbreakTimeline Outbreak { get; set; }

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

        /// <summary>
        /// True while the state of the district decides what someone not yet recruited does: traders close early, and
        /// once the infected have the streets the people who stayed keep to a doorway.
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
            if (_world.Outbreak.Inside.Add(c.Id.Value) && Shelter != null && Shelter(c.Position, out Vec3 step)) c.Anchor = step;
            if (toPlayer < 5f)
            {
                c.HasMoveTarget = false;
                c.Activity = ColonistActivity.Idle;
                c.Status = "Talking to you";
                return true;
            }
            StayAt(c, c.Anchor, "Getting off the street", "Keeping out of sight", dt);
            return true;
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

        /// <summary>True while fear decides what someone not yet recruited does.</summary>
        private bool TakeFright(ColonistState c, double now, float dt)
        {
            if (Frightens == null) return false;
            var scared = _world.Outbreak.Scared;
            bool known = scared.TryGetValue(c.Id.Value, out double until);
            if (Frightens(c.Position, out Vec3 from))
            {
                scared[c.Id.Value] = now + HideSeconds + c.Id.Value % 30;
                // Choose once, and again only when it catches up with them at the door.
                if (!known || !c.HasMoveTarget)
                {
                    Vec3 step = c.Anchor;
                    bool door = Refuge != null && Refuge(c.Position, from, out step);
                    if (!door) step = c.Anchor;
                    if (door || Vec3.DistanceXZ(c.Anchor, from) > Vec3.DistanceXZ(c.Position, from))
                    {
                        c.MoveTarget = step;
                        c.HasMoveTarget = true;
                    }
                }
            }
            else if (!known) return false;
            else if (now >= until)
            {
                scared.Remove(c.Id.Value);
                c.HasMoveTarget = false;
                return false;
            }
            if (c.HasMoveTarget && !Movement.CannotReach(c) && !Movement.Step(c, WalkSpeed * 1.4f, .8f, dt))
            {
                c.Activity = ColonistActivity.Moving;
                c.Status = "Running from the infected";
                return true;
            }
            c.HasMoveTarget = false;
            c.Activity = ColonistActivity.Idle;
            c.Status = "Hiding from the infected";
            return true;
        }
    }
}
