using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Events;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Threats;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Colony
{
    /// <summary>
    /// The named people of the coast and the infected, with or without an outbreak: they run for a door and stay behind it
    /// until it has been quiet, or run down the street, or crouch where they are. Whoever is too slow is caught.
    /// </summary>
    public sealed partial class ColonySystem
    {
        /// <summary>Seconds of quiet before someone who was afraid goes back to their day.</summary>
        public const double HideSeconds = 45.0;

        /// <summary>With the survivor this near and nothing out there, they pull themselves together this much sooner.</summary>
        public const float ComfortRadius = 4f;
        public const double ComfortSeconds = 3.0;

        /// <summary>Where the infected have the streets, those behind a door call out to a survivor this near, and open to one who comes to it.</summary>
        public const float CallRadius = 12f;

        /// <summary>Someone the infected killed lies there this long before they get up.</summary>
        public const float LiesFrom = 12f, LiesTo = 25f;

        private const string Running = "Running from the infected", Hiding = "Hiding from the infected", Fleeing = "Fleeing from the infected!", Homewards = "Running back to their hideout";

        /// <summary>The one cause of death after which people get up again.</summary>
        private const string TheInfected = "the infected", DeadOfThem = "Dead (" + TheInfected + ")";

        /// <summary>The living streets, which know the doors and the danger; null where there are none.</summary>
        public StreetTraffic Streets { get; set; }

        private readonly List<ColonistState> _open = new List<ColonistState>();
        // Who has whispered through the door, and who has called from behind it, since the survivor last came by.
        private readonly HashSet<long> _whispered = new HashSet<long>(), _called = new HashSet<long>();

        /// <summary>Whether it was the infected that somebody who is down died of.</summary>
        public static bool KilledByInfected(ColonistState c) => c.Activity == ColonistActivity.Down && c.Status == DeadOfThem;

        /// <summary>They run for their life: from the infected near the settlement, down the street, or back to their hideout.</summary>
        public static bool IsFleeing(ColonistState c) => c.Activity == ColonistActivity.Moving && (c.Status == Running || c.Status == Fleeing || c.Status == Homewards);

        /// <summary>They are afraid of the infected, whether they run, crouch or stand still in their hideout.</summary>
        public static bool IsAfraid(ColonistState c) => IsFleeing(c) || (c.Activity != ColonistActivity.Down && c.Status == Hiding);

        /// <summary>Behind a door: there is nobody to see, to talk to or to catch.</summary>
        public bool IsHidden(ColonistState c) => _world.Outbreak.Hidden.Contains(c.Id.Value);

        /// <summary>What someone not yet recruited says while they are afraid; null when they can be talked to.</summary>
        public string AfraidLine(ColonistState c) =>
            Streets == null || c.Recruited || !_world.Outbreak.Scared.ContainsKey(c.Id.Value) ? null
                : StreetStories.Afraid(_world.Seed, c.SeedKey, !c.HasMoveTarget, Streets.InfectedAbout(c.Position));

        /// <summary>
        /// The people of the city's streets whom the infected can catch now: not recruited, out of doors, and near enough to
        /// the survivor for their day to go on. Those who live out in the country have their hideouts.
        /// </summary>
        public IReadOnlyList<ColonistState> InTheOpen()
        {
            _open.Clear();
            PlayerState player = _world.Player;
            if (Streets == null || player == null) return _open;
            foreach (ColonistState c in _world.Colonists.Values)
                if (!c.Recruited && c.Activity != ColonistActivity.Down && Vec3.DistanceXZ(c.Position, player.Position) <= RoutineNear &&
                    SurvivorSeeds.OfTheStreets(c.SeedKey) && !IsHidden(c) && Movement.CanWalk(c)) _open.Add(c);
            return _open;
        }

        /// <summary>True while fear decides what someone not yet recruited does.</summary>
        private bool TakeFright(ColonistState c, double now, float dt, float toPlayer)
        {
            if (Streets == null) return false;
            OutbreakState streets = _world.Outbreak;
            long id = c.Id.Value;
            bool afraid = streets.Scared.TryGetValue(id, out double until);
            if (streets.Hidden.Contains(id)) return StayBehindDoor(c, now, until, toPlayer);

            // Others running past are a reason to begin, not to go on: two would keep each other running for ever.
            if (afraid ? Streets.Frightens(c.Position, out Vec3 from) : Streets.Alarms(c.Position, out from, id))
            {
                until = streets.Scared[id] = now + HideSeconds + id % 30;
                // Once, then again when the way there leads past them, and every other second from where there was no way at all.
                bool again = (id + (long)(now * 4)) % 8 == 0;
                if (!afraid || (again && (!c.HasMoveTarget || StreetTraffic.InTheWay(c.Position, c.MoveTarget, from)))) RunFrom(c, from);
            }
            else if (!afraid) return false;
            else
            {
                if (toPlayer < ComfortRadius && !c.HasMoveTarget && until > now + ComfortSeconds && !Streets.Unsafe(c.Position))
                    until = streets.Scared[id] = now + ComfortSeconds;
                if (now >= until)
                {
                    streets.Scared.Remove(id);
                    c.HasMoveTarget = false;
                    return false;
                }
            }
            if (c.HasMoveTarget && !Movement.CannotReach(c) && !Movement.Step(c, WalkSpeed * 1.4f, .8f, dt))
            {
                c.Activity = ColonistActivity.Moving;
                c.Status = Running;
                return true;
            }
            if (c.HasMoveTarget && Vec3.DistanceXZ(c.Position, c.MoveTarget) < 1.6f && Streets.RunsToDoor(c.MoveTarget)) streets.Hidden.Add(id);
            c.HasMoveTarget = false;
            // Arms round their knees, unless there is a door between them and it.
            c.Activity = ColonistActivity.Resting;
            c.Status = Hiding;
            return true;
        }

        private void RunFrom(ColonistState c, Vec3 from)
        {
            if (!Streets.Refuge(c.Position, from, c.Id.Value, out Vec3 to))
            {
                // Nowhere to go but home, if home is not where it comes from.
                to = c.Anchor;
                c.HasMoveTarget = Vec3.DistanceXZ(to, from) > Vec3.DistanceXZ(c.Position, from) + 2f;
                if (!c.HasMoveTarget) return;
            }
            c.MoveTarget = to;
            c.HasMoveTarget = true;
        }

        private bool StayBehindDoor(ColonistState c, double now, double until, float toPlayer)
        {
            OutbreakState streets = _world.Outbreak;
            long id = c.Id.Value;
            c.HasMoveTarget = false;
            c.Activity = ColonistActivity.Idle;
            c.Status = Hiding;
            if (toPlayer > CallRadius * 2f)
            {
                // Whoever comes back later is spoken to again.
                _whispered.Remove(id);
                _called.Remove(id);
            }
            if (Streets.Unsafe(c.Position))
            {
                streets.Scared[id] = now + HideSeconds + id % 30;
                if (toPlayer < ComfortRadius && _whispered.Add(id))
                    _bus?.Publish(new Notification($"{c.Name}, behind the door: \"{StreetStories.BehindDoor(_world.Seed, c.SeedKey)}\"", Severity.Info));
                return true;
            }
            if (toPlayer < ComfortRadius && until > now + ComfortSeconds) until = streets.Scared[id] = now + ComfortSeconds;
            if (now < until || Streets.ShutIn(c.Position)) return true;
            // Nobody goes back to their day in a district the infected have. They wait for somebody living before the door.
            if (StaysIndoors(c, now) && toPlayer > ComfortRadius)
            {
                c.Status = Inside;
                if (toPlayer < CallRadius && !_world.Player.InVehicle && _called.Add(id))
                    _bus?.Publish(new Notification($"{c.Name}, behind a door to the {ThreatDirector.Compass(c.Position - _world.Player.Position)}: \"{StreetStories.CallFromDoor(_world.Seed, c.SeedKey)}\"", Severity.Info));
                return true;
            }
            streets.Hidden.Remove(id);
            streets.Scared.Remove(id);
            _whispered.Remove(id);
            _called.Remove(id);
            return false;
        }

        /// <summary>
        /// Someone died who was not one of ours yet. The survivor is told, and the street keeps the body: whom the infected got
        /// gets up again as one of them, anybody else stays dead and lies there like the rest (<see cref="ColonistState.DiedAt"/>).
        /// </summary>
        private void Caught(ColonistState c, string source)
        {
            OutbreakState streets = _world.Outbreak;
            long id = c.Id.Value;
            c.Activity = ColonistActivity.Down;
            c.HasMoveTarget = false;
            c.Status = $"Dead ({source})";
            c.DiedAt = _world.Clock.ElapsedSeconds;
            DropPack(c);
            FallBeside(c);
            streets.Scared.Remove(id);
            streets.Hidden.Remove(id);
            if (source == TheInfected) streets.Lying[id] = _world.Clock.ElapsedSeconds + DeterministicRandom.Derive(_world.Seed, "caught:" + c.SeedKey).Range(LiesFrom, LiesTo);
            _bus?.Publish(new Notification(source == TheInfected ? $"The infected have caught {c.Name}." : $"{c.Name} is dead ({source}).", Severity.Danger));
        }
    }
}
