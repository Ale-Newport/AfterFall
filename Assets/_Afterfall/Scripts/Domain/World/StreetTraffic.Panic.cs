using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Items;
using Afterfall.Domain.Outbreak;

namespace Afterfall.Domain.World
{
    /// <summary>
    /// What the walkers of the crossings do when the infected come: freeze, run for a door, hide, come back or get caught.
    /// Decided four times a second for the crossings around the survivor only, moved with the traffic. It needs no
    /// outbreak: the infected, a shot or an alarm empty a living street in any game of the coast.
    /// </summary>
    public sealed partial class StreetTraffic : IPreySource
    {
        /// <summary>People notice the infected this near, and a chase from further off.</summary>
        public const float NoticeRadius = 16f, NoticeChaseRadius = 28f;

        /// <summary>A crowd of them is seen from this far down an open street: so many within so many metres of each other.</summary>
        public const float NoticeCrowdRadius = 45f, CrowdReach = 10f;
        public const int CrowdOf = 6;

        /// <summary>Fear jumps this far from someone running.</summary>
        public const float ContagionRadius = 20f;

        /// <summary>How far people look for a door, and how far they run in the open.</summary>
        public const float DoorRadius = 45f, RunRadius = 75f;

        /// <summary>The bell of an alarm carries far, but only those beside it think it is meant for them.</summary>
        public const float AlarmFright = 30f;

        /// <summary>Whoever is hiding stays there while the infected are this near in the same street, or this close even behind a wall.</summary>
        public const float HidingRadius = 30f, HidingClose = 12f, HidingCrowdRadius = 52f;

        /// <summary>Turned walkers up and about at once around the survivor, at normal infected density.</summary>
        public const int MaxTurned = 6;

        /// <summary>How long getting up takes.</summary>
        public const float RiseSeconds = 1.3f;

        private const float ScreamNoise = 22f, ForgetDistance = 400f;

        private struct Hazard
        {
            public Vec3 At;
            public bool Hunting, Crowd;
        }

        private OutbreakState _fall;
        private OutbreakTimeline _timeline;
        private StreetMap _map;
        private NoiseBoard _noise;
        private IStreetHost _host;
        private readonly List<Hazard> _infected = new List<Hazard>();
        private readonly List<(Vec3 At, float Radius)> _bangs = new List<(Vec3, float)>();
        private readonly List<StreetMap.Door> _doors = new List<StreetMap.Door>();
        private double _crowdAt = -1000;
        private bool _held;

        /// <summary>People on foot whose day the infected interrupted.</summary>
        public IReadOnlyList<StreetPerson> People => _fall != null ? _fall.People : (IReadOnlyList<StreetPerson>)Array.Empty<StreetPerson>();

        /// <summary>
        /// From now on the streets know about the infected. Takes up a saved panic where it was. Until an outbreak begins
        /// every district counts as calm: people come back once the danger has passed.
        /// </summary>
        public void MindInfected(OutbreakState fall, StreetMap map, NoiseBoard noise, IStreetHost host)
        {
            if (_districts.Count == 0) return;
            _fall = fall;
            _map = map;
            _noise = noise;
            _host = host;
            fall.Taken = Sized(fall.Taken, _districts.Count);
            fall.Home = Sized(fall.Home, _districts.Count);
            foreach (District area in _districts)
            {
                area.Taken = fall.Taken[area.Index];
                area.Indoors = fall.Home[area.Index];
            }
            for (int i = fall.People.Count - 1; i >= 0; i--)
            {
                StreetPerson p = fall.People[i];
                if (p.IsDriver) continue;
                // A save from another edition of the streets: nobody there to be afraid.
                if (p.Key < 0 || p.Key >= _districts.Count || !_districts[p.Key].HasPedestrian) fall.People.RemoveAt(i);
                else _districts[p.Key].Panic = p;
            }
            // Their place on the crossing is kept, but nobody is walking there: the cars must not wait for them.
            foreach (District area in _districts)
                if (!area.OnStreet) area.Walking = false;
            RestoreDrivers();
        }

        /// <summary>The districts fall one after another from here on, and their streets empty with them.</summary>
        public void BeginOutbreak(OutbreakTimeline timeline)
        {
            if (_fall == null) return;
            _timeline = timeline;
            RestoreDuty();
        }

        /// <summary>
        /// The cars keep to the hours of the day in a game without an outbreak too: vans and most private cars are at home by
        /// night, patrols, ambulances and taxis go on. Who is off the road is in the save only then.
        /// </summary>
        public void KeepHours()
        {
            if (_fall != null && _timeline == null) RestoreDuty();
        }

        private DistrictStage StageAt(Vec3 at, double now) => _timeline?.StageAt(at, now) ?? DistrictStage.Calm;

        private static bool[] Sized(bool[] bits, int count)
        {
            if (bits != null && bits.Length == count) return bits;
            var to = new bool[count];
            if (bits != null) Array.Copy(bits, to, Math.Min(bits.Length, count));
            return to;
        }

        /// <summary>A number 0..1 that depends only on the world, who, what for and when (to a quarter second).</summary>
        private float Roll(int key, string what) =>
            DeterministicRandom.Derive(_world.Seed, "street:" + key + ":" + what + ":" + (long)(_world.Clock.ElapsedSeconds * 4)).NextFloat();

        private Vec3 Ground(Vec3 p) => new Vec3(p.X, _basin.CoarseHeight(p.X, p.Z), p.Z);

        // ------------------------------------------------------------------ four times a second

        /// <summary>Everyone near the survivor looks up: who is afraid, of what, and what they do next.</summary>
        public void Panic(double dt)
        {
            if (_fall == null || _world.Player == null) return;
            Vec3 eye = _world.Player.Position;
            double now = _world.Clock.ElapsedSeconds;
            float seconds = (float)dt;
            RefreshWindow(eye);
            GatherInfected(eye);
            GatherBangs(eye);
            for (int i = _fall.People.Count - 1; i >= 0; i--) Think(_fall.People[i], eye, now, seconds);
            if (_infected.Count > 0 || _bangs.Count > 0 || _fall.People.Count > 0 || _fall.Scared.Count > 0)
            {
                foreach (District area in _near)
                    if (area.OnStreet) Notice(area);
                Crowd(now);
            }
            NerveDrivers(eye, now);
            if (_fleet.Count > 0) Thin(eye, now);
        }

        private void GatherInfected(Vec3 eye)
        {
            _infected.Clear();
            foreach (ZombieState z in _world.Zombies.Values)
            {
                if (z.IsDead || Math.Abs(z.Position.X - eye.X) > 330 || Math.Abs(z.Position.Z - eye.Z) > 330) continue;
                _infected.Add(new Hazard { At = z.Position, Hunting = z.Mode == ZombieMode.Chase || z.Mode == ZombieMode.Attack });
            }
            if (_infected.Count < CrowdOf) return;
            for (int i = 0; i < _infected.Count; i++)
            {
                Hazard z = _infected[i];
                int near = 0;
                for (int j = 0; j < _infected.Count && near < CrowdOf; j++)
                    if (Math.Abs(_infected[j].At.X - z.At.X) < CrowdReach && Vec3.DistanceXZ(_infected[j].At, z.At) < CrowdReach) near++;
                z.Crowd = near >= CrowdOf;
                _infected[i] = z;
            }
        }

        private void GatherBangs(Vec3 eye)
        {
            _bangs.Clear();
            foreach (NoiseEvent e in _noise.Events)
            {
                float reach = FrightReach(e);
                if (reach > 0f && Vec3.DistanceXZ(e.Position, eye) < ForgetDistance) _bangs.Add((e.Position, reach));
            }
        }

        /// <summary>Shots, blasts, screams and alarms clear a street. Engines, horns, alarm clocks and footsteps are what a street sounds like.</summary>
        public static bool Frightening(NoiseEvent e) => FrightReach(e) > 0f;

        /// <summary>How far a sound frightens people: 0 for the everyday ones.</summary>
        public static float FrightReach(NoiseEvent e)
        {
            switch (e.Source)
            {
                case "gunshot":
                case "scream": return e.Radius * 1.5f;
                case "device": return e.Radius >= DeviceRules.BlastHeard ? e.Radius * 1.5f : 0f;
                case "alarm": return Math.Min(e.Radius, AlarmFright);
                case CityEventRules.ShotsSource:
                case CityEventRules.BlastSource: return e.Radius;
                default: return 0f;
            }
        }

        /// <summary>Whether someone standing there would be afraid, and of what. Buildings hide the infected, not a shot.</summary>
        public bool Frightens(Vec3 at, out Vec3 from)
        {
            from = default;
            float best = float.MaxValue;
            foreach (Hazard z in _infected)
            {
                float d = Vec3.DistanceXZ(z.At, at);
                if (d >= best || d > (z.Crowd ? NoticeCrowdRadius : z.Hunting ? NoticeChaseRadius : NoticeRadius) || Math.Abs(z.At.Y - at.Y) > 6f) continue;
                if (d > 5f && _map.Blocked(at, z.At)) continue;
                best = d;
                from = z.At;
            }
            if (best < float.MaxValue) return true;
            foreach (var bang in _bangs)
            {
                float d = Vec3.DistanceXZ(bang.At, at);
                if (d > bang.Radius || d >= best) continue;
                best = d;
                from = bang.At;
            }
            return best < float.MaxValue;
        }

        private float NearestInfected(Vec3 at)
        {
            float best = float.MaxValue;
            foreach (Hazard z in _infected) best = Math.Min(best, Vec3.DistanceXZ(z.At, at));
            return best;
        }

        private void Notice(District area)
        {
            Vec3 at = Ground(area.Position);
            if (Frightens(at, out Vec3 from)) Alarm(area, at, from, .6f + .8f * Roll(area.Index, "notice"));
            else if (Contagion(at, out from, 0)) Alarm(area, at, from, .5f + Roll(area.Index, "notice"));
        }

        private StreetPerson Alarm(District area, Vec3 at, Vec3 from, float freeze)
        {
            var p = new StreetPerson
            {
                Key = area.Index, Look = area.Look, Mood = StreetMood.Alert, At = at, Threat = from,
                Timer = freeze, Yaw = Heading(from - at)
            };
            area.Walking = false;
            area.Panic = p;
            _fall.People.Add(p);
            return p;
        }

        internal static float Heading(Vec3 d) => (float)(Math.Atan2(d.X, d.Z) * 180 / Math.PI);

        private void Think(StreetPerson p, Vec3 eye, double now, float dt)
        {
            if (Vec3.DistanceXZ(p.At, eye) > ForgetDistance)
            {
                Settle(p);
                return;
            }
            Vec3 from;
            switch (p.Mood)
            {
                case StreetMood.Alert:
                    p.Timer -= dt;
                    if (p.Timer > 0) return;
                    if (Frightens(p.At, out from)) p.Threat = from;
                    p.ToDoor = false;
                    if (now - _fall.ScreamAt > 3 && Roll(p.Key, "scream") < .35f) Scream(p, now);
                    Bolt(p);
                    return;
                case StreetMood.Flee:
                    p.Timer -= dt;
                    if (!Frightens(p.At, out from)) return;
                    p.Threat = from;
                    // Someone in the way: look for another way, but not at every step.
                    if (p.Timer > 0 || p.Path.Count == 0 || !Towards(p.At, p.Path[0], from, 14f)) return;
                    Bolt(p);
                    return;
                case StreetMood.Cower:
                    if (NearestInfected(p.At) < 25f)
                    {
                        p.Timer = Math.Max(p.Timer, 8f);
                        // Now and then they look for a way out again.
                        if ((p.Key + (long)(now * 4)) % 8 != 0) return;
                        if (Frightens(p.At, out from)) p.Threat = from;
                        if (Escape(p)) Run(p);
                        return;
                    }
                    p.Timer -= dt;
                    if (p.Timer <= 0) GoBack(p);
                    return;
                case StreetMood.Shelter:
                    if (Unsafe(p.At))
                    {
                        p.Timer = Math.Max(p.Timer, 30f);
                        return;
                    }
                    p.Timer -= dt;
                    if (p.Timer <= 0) GoBack(p);
                    return;
                case StreetMood.Return:
                case StreetMood.Leave:
                    if (!Frightens(p.At, out from)) return;
                    p.Mood = StreetMood.Alert;
                    p.Threat = from;
                    p.Path.Clear();
                    p.ToDoor = false;
                    p.Timer = .3f;
                    p.Yaw = Heading(from - p.At);
                    return;
                case StreetMood.Down:
                    p.Timer -= dt;
                    if (p.Timer > 0) return;
                    if (p.Hurt)
                    {
                        p.Mood = StreetMood.Rising;
                        p.Timer = RiseSeconds;
                    }
                    else Stir(p, eye);
                    return;
                case StreetMood.Rising:
                    p.Timer -= dt;
                    if (p.Timer > 0) return;
                    if (p.Hurt)
                    {
                        p.Hurt = false;
                        Bolt(p);
                        return;
                    }
                    _host.Rise(p);
                    Forget(p);
                    return;
                default:
                    // The dead stay where they are, as bodies.
                    p.Timer -= dt;
                    if (p.Timer > 0) return;
                    _host.LieDead(p);
                    Forget(p);
                    return;
            }
        }

        private bool Heard(Vec3 at)
        {
            foreach (var bang in _bangs)
                if (Vec3.DistanceXZ(bang.At, at) <= bang.Radius) return true;
            return false;
        }

        private static bool Towards(Vec3 at, Vec3 next, Vec3 threat, float within)
        {
            if (Vec3.DistanceXZ(at, threat) > within) return false;
            float ax = next.X - at.X, az = next.Z - at.Z, bx = threat.X - at.X, bz = threat.Z - at.Z;
            float dot = ax * bx + az * bz;
            return dot > 0 && dot * dot > .25f * (ax * ax + az * az) * (bx * bx + bz * bz);
        }

        private void Scream(StreetPerson p, double now)
        {
            _fall.ScreamAt = now;
            _host.Cry(StreetSound.Scream, p.At, ScreamNoise, "scream");
        }

        private void Crowd(double now)
        {
            if (now - _crowdAt < 25) return;
            int running = 0;
            Vec3 middle = default;
            foreach (StreetPerson p in _fall.People)
            {
                if (p.Mood != StreetMood.Flee) continue;
                running++;
                middle += p.At;
            }
            if (running < 3) return;
            _crowdAt = now;
            _host.Cry(StreetSound.Crowd, middle * (1f / running), 0, "");
        }

        // ------------------------------------------------------------------ where to

        private void Bolt(StreetPerson p)
        {
            if (Escape(p)) Run(p);
            else
            {
                p.Mood = StreetMood.Cower;
                p.Path.Clear();
                p.Timer = 10f;
            }
        }

        private static void Run(StreetPerson p)
        {
            p.Mood = StreetMood.Flee;
            p.Timer = 1f;
        }

        /// <summary>
        /// Finds a way out and writes it down: the nearest door that is not on the threat's side, along the pavement and
        /// never through a building, or else a stretch of open street away from it.
        /// </summary>
        private bool Escape(StreetPerson p)
        {
            Vec3 away = p.At - p.Threat;
            away.Y = 0;
            away = away.Normalized;
            if (NearestDoor(p.At, away, p.Threat, true, p.Shut, out StreetMap.Door door))
            {
                TakeDoor(p, door);
                return true;
            }
            if (!OpenStreet(p.At, p.Threat, away, out Vec3 open)) return false;
            p.Path.Clear();
            p.Path.Add(open);
            p.ToDoor = false;
            return true;
        }

        /// <summary>A crossing further down the street, away from the threat and in plain sight.</summary>
        private bool OpenStreet(Vec3 at, Vec3 threat, Vec3 away, out Vec3 best)
        {
            best = default;
            float score = 0;
            foreach (District area in _near)
                for (int side = 0; side < 2; side++)
                {
                    Vec3 to = side == 0 ? area.A : area.B;
                    float run = Vec3.DistanceXZ(at, to);
                    if (run < 12f || run > RunRadius) continue;
                    if (((to.X - at.X) * away.X + (to.Z - at.Z) * away.Z) / run < .3f) continue;
                    float gain = Vec3.DistanceXZ(threat, to) - run * .4f;
                    if (gain <= score || _map.Blocked(at, to)) continue;
                    score = gain;
                    best = to;
                }
            return score > 0;
        }

        /// <summary>
        /// The nearest door to go to. Whoever goes home, and anybody who lives here (<paramref name="shut"/> is null), goes to one that
        /// opens; a stranger in fright sees the planks on a door but not its lock, and remembers those they have tried.
        /// </summary>
        private bool NearestDoor(Vec3 at, Vec3 away, Vec3 threat, bool afraid, List<Vec3> shut, out StreetMap.Door door)
        {
            door = default;
            _doors.Clear();
            _map.DoorsNear(at, DoorRadius, _doors);
            float best = afraid ? 62f : 90f;
            bool found = false;
            foreach (StreetMap.Door d in _doors)
            {
                float first = Vec3.DistanceXZ(at, d.Kerb), length = first + Vec3.DistanceXZ(d.Kerb, d.Step);
                if (length >= best) continue;
                if (afraid)
                {
                    // Not within sixty degrees of what they are running from, and not where it gets first.
                    if (first > 1.5f && ((d.Kerb.X - at.X) * away.X + (d.Kerb.Z - at.Z) * away.Z) / first < -.5f) continue;
                    if (Vec3.DistanceXZ(threat, d.Step) < length * .7f) continue;
                }
                if (shut == null ? !Opens(d) : Tried(d, shut) || BoardedUp(d)) continue;
                if (_map.Blocked(at, d.Kerb) || _map.Blocked(d.Kerb, d.Step)) continue;
                best = length;
                door = d;
                found = true;
            }
            return found;
        }

        /// <summary>To the door along the pavement, and there behind those who are on their way to it already.</summary>
        private void TakeDoor(StreetPerson p, StreetMap.Door door)
        {
            int place = 0;
            for (bool taken = door.Real; taken && place < StreetMap.Door.Places - 1;)
            {
                taken = false;
                foreach (StreetPerson other in _fall.People)
                    if (other != p && other.ToDoor && Vec3.DistanceXZ(Goal(other), door.Place(place)) < .2f) taken = true;
                if (taken) place++;
            }
            p.Path.Clear();
            p.Path.Add(door.Kerb);
            p.Path.Add(door.Place(place));
            p.ToDoor = true;
        }

        /// <summary>The danger has passed: back to the crossing, or home for good when the district is falling or the car is gone.</summary>
        private void GoBack(StreetPerson p)
        {
            bool inside = p.Mood == StreetMood.Shelter;
            if (p.IsDriver || StageAt(p.At, _world.Clock.ElapsedSeconds) >= DistrictStage.Falling)
            {
                if (inside) StayHome(p);
                else if (NearestDoor(p.At, default, default, false, null, out StreetMap.Door home))
                {
                    TakeDoor(p, home);
                    p.Mood = StreetMood.Leave;
                }
                else if (_host.Seen(p.At))
                {
                    p.Mood = StreetMood.Cower;
                    p.Timer = 6f;
                }
                else StayHome(p);
                return;
            }
            District area = _districts[p.Key];
            Vec3 start = p.At;
            if (inside && !Outside(p.At, out start)) start = p.At;
            Vec3 post = Vec3.DistanceXZ(start, area.A) <= Vec3.DistanceXZ(start, area.B) ? area.A : area.B;
            if (_map.Blocked(start, post))
            {
                // No straight way back. Wait for the player to look elsewhere, then simply be there again.
                if (_host.Seen(p.At) || _host.Seen(post)) p.Timer = 6f;
                else Settle(p);
                return;
            }
            p.Path.Clear();
            if (inside) p.Path.Add(start);
            p.Path.Add(post);
            p.ToDoor = false;
            p.Mood = StreetMood.Return;
            p.Timer = inside ? OutSeconds : 0f;
        }

        /// <summary>The pavement in front of the door someone is hiding behind.</summary>
        private bool Outside(Vec3 step, out Vec3 kerb)
        {
            bool found = _map.DoorAt(step, out StreetMap.Door door);
            kerb = door.Kerb;
            return found;
        }

        // ------------------------------------------------------------------ on foot, with the traffic

        private void MovePeople(float dt)
        {
            for (int i = _fall.People.Count - 1; i >= 0; i--)
            {
                // Whoever reaches a locked door sends those behind them away as well, but takes nobody out of the list.
                StreetPerson p = _fall.People[i];
                if (p.Mood == StreetMood.Return && p.Timer > 0f)
                {
                    p.Timer -= dt;
                    continue;
                }
                float left = p.Speed * dt;
                if (left <= 0) continue;
                Vec3 at = p.At;
                while (left > 0 && p.Path.Count > 0)
                {
                    Vec3 to = p.Path[0];
                    float d = Vec3.DistanceXZ(at, to);
                    if (d > .01f) p.Yaw = Heading(to - at);
                    if (d > left)
                    {
                        at = Vec3.Lerp(at, to, left / d);
                        break;
                    }
                    at = to;
                    left -= d;
                    p.Path.RemoveAt(0);
                }
                p.At = Ground(at);
                if (p.Path.Count == 0) Arrive(p);
            }
            HoldCrossings();
        }

        private void Arrive(StreetPerson p)
        {
            switch (p.Mood)
            {
                case StreetMood.Flee when FindsShut(p):
                    break;
                case StreetMood.Leave when FindsShut(p):
                    GoBack(p);
                    break;
                case StreetMood.Flee:
                    p.Mood = p.ToDoor ? StreetMood.Shelter : StreetMood.Cower;
                    p.Timer = p.ToDoor ? 60f + 60f * Roll(p.Key, "hide") : 6f + 8f * Roll(p.Key, "breath");
                    break;
                case StreetMood.Leave:
                    StayHome(p);
                    break;
                default:
                    Settle(p);
                    break;
            }
        }

        // Cars wait at the lines for as long as somebody on foot is on the crossing itself.
        private void HoldCrossings()
        {
            if (!_held && _fall.People.Count == 0) return;
            _held = false;
            foreach (District area in _near)
            {
                area.Held = false;
                foreach (StreetPerson p in _fall.People)
                {
                    if (!p.InStreet || p.Mood == StreetMood.Dead || !area.BlockedBy(p.At) ||
                        Vec3.DistanceXZ(p.At, area.A) < 2.4f || Vec3.DistanceXZ(p.At, area.B) < 2.4f) continue;
                    area.Held = _held = true;
                    break;
                }
            }
        }

        // ------------------------------------------------------------------ endings

        private void Forget(StreetPerson p)
        {
            _fall.People.Remove(p);
            if (!p.IsDriver && _districts[p.Key].Panic == p) _districts[p.Key].Panic = null;
        }

        private void StayHome(StreetPerson p)
        {
            if (!p.IsDriver) SetIndoors(_districts[p.Key], true);
            Forget(p);
        }

        private void SetIndoors(District area, bool home)
        {
            area.Indoors = _fall.Home[area.Index] = home;
            if (home) area.Settle(_world, area.Progress > .5f);
        }

        /// <summary>Back at the crossing, or wherever they were going, without anyone having to watch them get there.</summary>
        private void Settle(StreetPerson p)
        {
            if (p.IsDriver || !(p.Alive || p.Mood == StreetMood.Shelter))
            {
                Forget(p);
                return;
            }
            District area = _districts[p.Key];
            if (StageAt(area.A, _world.Clock.ElapsedSeconds) >= DistrictStage.Falling) SetIndoors(area, true);
            else area.Settle(_world, Vec3.DistanceXZ(p.At, area.B) < Vec3.DistanceXZ(p.At, area.A));
            Forget(p);
        }

        /// <summary>The time has come: they start to get up, unless enough of them walk the street already or the base is too close.</summary>
        private void Stir(StreetPerson p, Vec3 eye)
        {
            if (RoomForTurned(eye) && _host.CanRise(p.At))
            {
                p.Mood = StreetMood.Rising;
                p.Timer = RiseSeconds;
                return;
            }
            p.Mood = StreetMood.Dead;
            p.Timer = CorpseRules.SettleSeconds;
        }

        /// <summary>Whether one more of the people the infected caught may walk the streets around the survivor.</summary>
        public bool RoomForTurned(Vec3 eye)
        {
            int about = 0;
            foreach (ZombieState z in _world.Zombies.Values)
                if (!z.IsDead && z.Look.Length > 0 && Vec3.DistanceXZ(z.Position, eye) < 150f) about++;
            foreach (StreetPerson other in _fall.People)
                if (other.Mood == StreetMood.Rising && !other.Hurt) about++;
            return about < Math.Max(3, Math.Min(10, (int)Math.Round(MaxTurned * _world.Settings.EnemyDensity)));
        }

        // ------------------------------------------------------------------ prey

        public bool TryNearest(Vec3 from, float range, out int key, out Vec3 position)
        {
            key = -1;
            position = default;
            if (_fall == null) return false;
            float best = range;
            foreach (District area in _near)
            {
                if (!area.OnStreet) continue;
                float d = Vec3.DistanceXZ(area.Position, from);
                if (d >= best) continue;
                best = d;
                key = area.Index;
                position = area.Position;
            }
            foreach (StreetPerson p in _fall.People)
            {
                if (!p.Alive) continue;
                float d = Vec3.DistanceXZ(p.At, from);
                if (d >= best) continue;
                best = d;
                key = p.Key;
                position = p.At;
            }
            if (key < 0) return false;
            position = Ground(position);
            return true;
        }

        public bool TryLocate(int key, out Vec3 position)
        {
            position = default;
            if (_fall == null) return false;
            foreach (StreetPerson p in _fall.People)
                if (p.Key == key)
                {
                    position = p.At;
                    return p.Alive;
                }
            if (key < 0 || key >= _districts.Count || !_districts[key].OnStreet) return false;
            position = Ground(_districts[key].Position);
            return true;
        }

        /// <summary>One bite is enough: they go down, and get up again as one of them.</summary>
        public void Strike(int key, EntityId by, float damage)
        {
            if (damage <= 0 || !TryLocate(key, out Vec3 at)) return;
            StreetPerson caught = null;
            foreach (StreetPerson p in _fall.People)
                if (p.Key == key) caught = p;
            Vec3 from = _world.Zombies.TryGetValue(by, out ZombieState z) ? z.Position : at;
            if (caught == null) caught = Alarm(_districts[key], at, from, 0);
            caught.Mood = StreetMood.Down;
            caught.Hurt = false;
            caught.Threat = from;
            caught.Path.Clear();
            caught.ToDoor = false;
            caught.Timer = 12f + 13f * Roll(key, "turn");
            if (!caught.IsDriver) _districts[key].Taken = _fall.Taken[key] = true;
            Scream(caught, _world.Clock.ElapsedSeconds);
        }
    }

    public sealed partial class StreetTraffic
    {
        public sealed partial class District
        {
            /// <summary>The walker's fright, while it lasts.</summary>
            public StreetPerson Panic { get; internal set; }

            /// <summary>The infected took the walker who used this crossing.</summary>
            public bool Taken { get; internal set; }

            /// <summary>The walker is at home: for the night, or for good once the district falls.</summary>
            public bool Indoors { get; internal set; }

            /// <summary>Somebody on foot is on the crossing out of turn.</summary>
            internal bool Held;

            /// <summary>The walker is going about their day here and can be spoken to.</summary>
            public bool OnStreet => HasPedestrian && !Taken && !Indoors && Panic == null;

            /// <summary>There is a body to draw: calm, running, or lying in the street.</summary>
            public bool Shown => HasPedestrian && (Panic != null ? Panic.InStreet : !Taken && !Indoors);

            /// <summary>Puts the walker at one of the two kerbs, ready for the next green light.</summary>
            internal void Settle(WorldState world, bool farKerb)
            {
                Progress = farKerb ? 1 : 0;
                Returning = farKerb;
                Walking = false;
                world.TrafficDelays[Key] = Progress;
            }
        }
    }
}
