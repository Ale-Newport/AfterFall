using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Outbreak;

namespace Afterfall.Domain.World
{
    /// <summary>What the named people of the coast ask the street when they are afraid. They walk by themselves; it knows the doors and the danger.</summary>
    public sealed partial class StreetTraffic
    {
        /// <summary>How far someone runs over open ground where there is neither a door nor a street.</summary>
        private const float OpenRun = 24f;

        /// <summary>How near a shop somebody looks into it, and how far off a street they still turn to it.</summary>
        private const float WindowRadius = 6f, LookRadius = 45f;

        /// <summary>Whether someone standing there would run: from what they see or hear, or because everybody else is running.</summary>
        public bool Alarms(Vec3 at, out Vec3 from, long who = 0) => Frightens(at, out from) || Contagion(at, out from, who);

        /// <summary>
        /// Whether someone in hiding had better stay there: the infected are close, or further off in the same street, or
        /// something has just been heard. One in the next courtyard keeps nobody indoors for ever.
        /// </summary>
        public bool Unsafe(Vec3 at)
        {
            foreach (Hazard z in _infected)
            {
                float d = Vec3.DistanceXZ(z.At, at);
                if (d < (z.Crowd ? HidingCrowdRadius : HidingRadius) && (d < HidingClose || !_map.Blocked(at, z.At))) return true;
            }
            return Heard(at);
        }

        /// <summary>Whether the infected are near enough to be what someone is afraid of (otherwise it was a noise).</summary>
        public bool InfectedAbout(Vec3 at) => NearestInfected(at) < NoticeChaseRadius * 1.5f;

        /// <summary>Whether the way from a point to where someone is running leads straight past the threat.</summary>
        public static bool InTheWay(Vec3 at, Vec3 goal, Vec3 threat) => Towards(at, goal, threat, 14f);

        /// <summary>
        /// Where someone who lives here (<paramref name="who"/>, by id) should run: before the nearest door that opens and is not on
        /// the threat's side, or else along the street or over open ground away from it. False when every way is worse than staying.
        /// </summary>
        public bool Refuge(Vec3 at, Vec3 from, long who, out Vec3 to)
        {
            Vec3 away = at - from;
            away.Y = 0;
            away = away.Normalized;
            if (NearestDoor(at, away, from, true, null, out StreetMap.Door door)) to = FreePlace(door, null, who);
            else if (!OpenStreet(at, from, away, out to) && !OpenGround(at, away, out to))
            {
                to = at;
                return false;
            }
            to = _world.Layout.Ground(to.X, to.Z);
            return true;
        }

        /// <summary>The step of the nearest door that opens and nobody else keeps to yet; with none left, they share the nearest.</summary>
        public bool Shelter(Vec3 at, IReadOnlyList<Vec3> kept, out Vec3 step)
        {
            bool found = NearestDoor(at, default, default, false, null, out StreetMap.Door door);
            if (found && Kept(door))
            {
                float best = float.MaxValue;
                _doors.Clear();
                _map.DoorsNear(at, DoorRadius * 2.2f, _doors);
                foreach (StreetMap.Door d in _doors)
                {
                    float length = Vec3.DistanceXZ(at, d.Kerb) + Vec3.DistanceXZ(d.Kerb, d.Step);
                    if (length >= best || Kept(d) || !Opens(d) || _map.Blocked(at, d.Kerb) || _map.Blocked(d.Kerb, d.Step)) continue;
                    best = length;
                    door = d;
                }
            }
            step = found ? _world.Layout.Ground(door.Step.X, door.Step.Z) : at;
            return found;

            bool Kept(StreetMap.Door d)
            {
                foreach (Vec3 other in kept)
                    if (Vec3.DistanceXZ(other, d.Step) < 1.5f) return true;
                return false;
            }
        }

        /// <summary>Whether a point is on the step of a door that opens, where someone can go in.</summary>
        public bool AtDoor(Vec3 at)
        {
            _doors.Clear();
            _map.DoorsNear(at, 1.6f, _doors);
            foreach (StreetMap.Door d in _doors)
                if (Opens(d)) return true;
            return false;
        }

        /// <summary>Whether a point is one of the places before a door that opens where those stand who run to it.</summary>
        public bool RunsToDoor(Vec3 goal)
        {
            if (AtDoor(goal)) return true;
            if (!DoorAt(goal, out StreetMap.Door door) || !Opens(door)) return false;
            for (int i = 0; i < StreetMap.Door.Places; i++)
                if (Vec3.DistanceXZ(door.Place(i), goal) < .1f) return true;
            return false;
        }

        /// <summary>Whether somebody can go straight from one point to another and stand about there: not in a house, and not in the road.</summary>
        public bool GoodToStand(Vec3 from, Vec3 to) => _map == null || (!_map.Blocked(from, to) && _basin.StreetWidth(to.X, to.Z) <= 0f);

        /// <summary>
        /// Which way somebody looks who stands about in a street: into a shop beside them, or at the street and along it, a little
        /// this way and that by <paramref name="turn"/>. Never at a wall: where there is no street they turn to where it is open.
        /// </summary>
        public bool LooksAt(Vec3 at, int turn, out float yaw)
        {
            yaw = 0f;
            if (_map == null) return false;
            if (turn % 3 == 0)
            {
                _doors.Clear();
                _map.DoorsNear(at, WindowRadius * 2f, _doors);
                foreach (StreetMap.Door d in _doors)
                {
                    Vec3 window = d.At(d.Window, 0f);
                    if (d.Window == 0f || d.Local(at).Z < .6f || Vec3.DistanceXZ(at, window) > WindowRadius) continue;
                    yaw = Heading(window - at);
                    return true;
                }
            }
            float first = _basin.NearestStreet(at, LookRadius, out Vec3 street) ? Heading(street - at) : turn * 97f;
            for (int i = 0; i < 9; i++)
            {
                // To the street and a little along it, then further and further round.
                yaw = first + (i == 0 ? (turn % 5 - 2) * 24f : (i + 1) / 2 * (i % 2 == 0 ? -40f : 40f));
                double r = yaw * Math.PI / 180;
                if (!_map.Blocked(at, at + new Vec3((float)Math.Sin(r), 0f, (float)Math.Cos(r)) * 5f)) return true;
            }
            return false;
        }

        // Straight away from it, or as nearly as the houses, the water and the other infected allow.
        private bool OpenGround(Vec3 at, Vec3 away, out Vec3 to)
        {
            float here = NearestInfected(at);
            for (int i = 0; i < 5; i++)
            {
                double turn = (i + 1) / 2 * (i % 2 == 0 ? .7 : -.7);
                float sin = (float)Math.Sin(turn), cos = (float)Math.Cos(turn);
                to = at + new Vec3(away.X * cos - away.Z * sin, 0, away.X * sin + away.Z * cos) * OpenRun;
                if (!_world.Layout.IsInsideMap(to.X, to.Z, 8f) || _world.Layout.IsWater(to.X, to.Z) || NearestInfected(to) < here || _map.Blocked(at, to)) continue;
                return true;
            }
            to = at;
            return false;
        }

        // ------------------------------------------------------------------ a word with someone frightened

        /// <summary>What a walker who is running, frozen or crouching says to the survivor; null when they are calm, or past talking.</summary>
        public string AfraidLine(District area) => area?.Panic == null || !area.Panic.Alive || area.Panic.Mood == StreetMood.Leave || area.Panic.Mood == StreetMood.Return ? null
            : StreetStories.Afraid(_world.Seed, area.SurvivorKey, area.Panic.Mood == StreetMood.Cower, InfectedAbout(area.Panic.At));
    }
}
