using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Events;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Threats
{
    /// <summary>
    /// Infected on the move: streets that empty toward a loud noise, roaming hordes and raids. Everyone in a group was taken out
    /// of the land, so thinning a street out also thins out what can come from it. A group far away is only a number; near the
    /// survivor its members step out of cover and walk on.
    /// </summary>
    public sealed partial class InfectedPopulation
    {
        /// <summary>A noise at least this far-reaching (m) empties the streets around it.</summary>
        public const float LoudNoise = 40f;

        /// <summary>Hordes this near a loud noise turn toward it.</summary>
        public const float DivertRange = 300f;

        /// <summary>A group of this many is announced before anyone in it shows up.</summary>
        public const int AnnouncedSize = 6;

        /// <summary>Most hordes roaming at once, and how far from the survivor they gather.</summary>
        public const int MostHordes = 3;

        private const float HordeRange = 1500f, HordeNearest = 260f;

        /// <summary>A group does not walk onto the survivor as a number: it stops here and its members come on as bodies.</summary>
        private const float StandOff = 58f;

        /// <summary>How far ahead a member of a group looks for its way (m).</summary>
        private const float MarchLeg = 45f;

        private const int MostGroups = 24;
        private const double Waiting = 1e15, LongestMove = 1800.0;

        /// <summary>
        /// A noise goes on while it is heard again within this many seconds, this near where it began, and about as loud (one is
        /// louder than another when it is so by more than this factor).
        /// </summary>
        private const double SameNoiseSeconds = 8.0;

        private const float SameNoiseRange = 40f, SameNoiseLoudness = 1.15f;
        private const float RaidSpeed = 1.4f;

        private readonly int[] _drawn = new int[8];
        private readonly float[] _drawnX = new float[8], _drawnZ = new float[8];

        public InfectedGroup GroupOf(int id)
        {
            if (id == 0) return null;
            foreach (InfectedGroup g in _state.Groups)
                if (g.Id == id) return g;
            return null;
        }

        private int Alive(InfectedGroup g) => g.Count + (_members.TryGetValue(g.Id, out int bodies) ? bodies : 0);

        private InfectedGroup Form(InfectedGroupKind kind, Vec3 from, Vec3 goal, int count, float speed, double movesAt, double endsAt)
        {
            var g = new InfectedGroup
            {
                Id = _state.NextGroupId++, Kind = kind, Position = from, Goal = goal, Count = count, Size = count, Speed = speed, MovesAt = movesAt, EndsAt = endsAt
            };
            _state.Groups.Add(g);
            return g;
        }

        // ------------------------------------------------------------------ noise

        private void OnNoise(NoiseEvent e)
        {
            if (e.Radius < LoudNoise || _world.Player == null || _world.Layout == null || !_threats.SpawningEnabled) return;
            double now = _world.Clock.ElapsedSeconds;
            if (GoesOn(e, now)) return;
            // It may be heard before this has ticked for the first time.
            Adopt();
            _state.Noises.Add(new DrawingNoise { From = e.Position, Radius = e.Radius, Until = now + SameNoiseSeconds });
            float hearing = _zombies.HearingFactor?.Invoke() ?? 1f;
            Divert(e.Position, DivertRange * hearing, now);
            DrawStreets(e.Position, Math.Min(220f, e.Radius * 2f * hearing), now);
        }

        /// <summary>
        /// A burst of shots, or a siren that goes on, is one noise for as long as it lasts, also while something else sounds
        /// further down the street: whoever would come has set out already. A quieter one beside it draws nobody more, but does
        /// not keep it going.
        /// </summary>
        private bool GoesOn(NoiseEvent e, double now)
        {
            List<DrawingNoise> noises = _state.Noises;
            bool known = false;
            for (int i = noises.Count - 1; i >= 0; i--)
            {
                DrawingNoise n = noises[i];
                if (now >= n.Until) noises.RemoveAt(i);
                else if (e.Radius <= n.Radius * SameNoiseLoudness && Vec3.DistanceXZ(e.Position, n.From) < SameNoiseRange)
                {
                    known = true;
                    if (n.Radius <= e.Radius * SameNoiseLoudness) n.Until = now + SameNoiseSeconds;
                }
            }
            return known;
        }

        /// <summary>Groups on the move near a loud noise go to it instead.</summary>
        private void Divert(Vec3 noise, float range, double now)
        {
            foreach (InfectedGroup g in _state.Groups)
            {
                if (g.MovesAt >= Waiting || Vec3.DistanceXZ(g.Position, noise) > range || Vec3.DistanceXZ(g.Goal, noise) < 12f) continue;
                g.Goal = noise;
                g.MovesAt = Math.Min(g.MovesAt, now);
                g.EndsAt = Math.Max(g.EndsAt, now + Vec3.DistanceXZ(g.Position, noise) / g.Speed + 60.0);
                if (g.Warned && Vec3.DistanceXZ(g.Position, _world.Player.Position) < 260f && Vec3.DistanceXZ(noise, _world.Player.Position) > 40f)
                    _bus?.Publish(new Notification("The group turns toward the noise.", Severity.Info));
            }
        }

        /// <summary>
        /// Part of the infected still inside the streets around a noise come out toward it: half of those next to it, a fifth at
        /// the edge. They set out in up to eight groups, one from each side.
        /// </summary>
        private void DrawStreets(Vec3 noise, float range, double now)
        {
            for (int i = 0; i < 8; i++)
            {
                _drawn[i] = 0;
                _drawnX[i] = _drawnZ[i] = 0f;
            }
            int total = 0;
            for (int z = InfectedLand.Of(noise.Z - range); z <= InfectedLand.Of(noise.Z + range); z++)
                for (int x = InfectedLand.Of(noise.X - range); x <= InfectedLand.Of(noise.X + range); x++)
                {
                    long key = InfectedLand.Key(x, z);
                    Vec3 centre = InfectedLand.Centre(key);
                    float d = Vec3.DistanceXZ(centre, noise);
                    if (d > range) continue;
                    int hidden = Hidden(key);
                    if (hidden == 0) continue;
                    int come = Math.Min(hidden, (int)Math.Floor(hidden * (0.5f - 0.3f * d / range) + _state.Rng.NextFloat()));
                    if (come == 0) continue;
                    Change(key, -come);
                    int side = (int)Math.Round(Math.Atan2(centre.X - noise.X, centre.Z - noise.Z) / (Math.PI / 4)) & 7;
                    _drawn[side] += come;
                    _drawnX[side] += centre.X * come;
                    _drawnZ[side] += centre.Z * come;
                    total += come;
                }
            // Told a moment ago: whoever is held back unwarned is announced on the way (MoveGroups).
            bool announce = total >= AnnouncedSize && now >= _state.WarnedUntil && Vec3.DistanceXZ(noise, _world.Player.Position) < 120f && !_world.Player.Vitals.IsDead;
            int most = -1;
            Vec3 mostFrom = default;
            for (int i = 0; i < 8; i++)
            {
                int n = _drawn[i];
                if (n == 0) continue;
                var from = new Vec3(_drawnX[i] / n, noise.Y, _drawnZ[i] / n);
                InfectedGroup g = _state.Groups.Count < MostGroups ? null : NearestGroup(from, InfectedGroupKind.Drawn);
                if (g != null)
                {
                    g.Count += n;
                    g.Size += n;
                }
                else g = Form(InfectedGroupKind.Drawn, from, noise, n, 1.2f, now, now + Vec3.DistanceXZ(from, noise) / 1.2 + 150.0);
                if (announce) g.Warned = true;
                if (most >= 0 && n <= _drawn[most]) continue;
                most = i;
                mostFrom = from;
            }
            if (announce)
                Announce($"The noise carries. Infected are coming, most of them from the {ThreatDirector.Compass(mostFrom - noise)}.", now);
        }

        private InfectedGroup NearestGroup(Vec3 p, InfectedGroupKind kind)
        {
            InfectedGroup best = null;
            foreach (InfectedGroup g in _state.Groups)
                if (g.Kind == kind && (best == null || Vec3.DistanceXZ(g.Position, p) < Vec3.DistanceXZ(best.Position, p))) best = g;
            return best;
        }

        private void Announce(string message, double now)
        {
            _state.WarnedUntil = now + 20.0;
            _bus?.Publish(new ThreatWarningIssued(message));
            _bus?.Publish(new Notification(message, Severity.Danger));
        }

        // ------------------------------------------------------------------ on the way

        private void MoveGroups(double now)
        {
            double elapsed = _state.MovedAt < 0 ? 0 : Math.Max(0, Math.Min(LongestMove, now - _state.MovedAt));
            _state.MovedAt = now;
            for (int i = _state.Groups.Count - 1; i >= 0; i--)
            {
                InfectedGroup g = _state.Groups[i];
                if (g.MovesAt >= Waiting) continue;
                if (Alive(g) <= 0)
                {
                    _state.Groups.RemoveAt(i);
                    continue;
                }
                if (!g.Warned && g.Size >= AnnouncedSize && now >= _state.WarnedUntil && !_world.Player.Vitals.IsDead && Threatens(g))
                {
                    g.Warned = true;
                    string from = ThreatDirector.Compass(g.Position - _world.Player.Position);
                    Announce(g.Kind == InfectedGroupKind.Horde ? $"A horde is on the move. You hear them coming from the {from}." : $"A crowd of infected is coming from the {from}.", now);
                }
                if (now < g.MovesAt) continue;
                Walk(g, (float)(g.Speed * elapsed));
                bool there = Vec3.DistanceXZ(g.Position, g.Goal) < 4f;
                if (g.Kind == InfectedGroupKind.Horde && now < g.EndsAt)
                {
                    if (there) NextLeg(g, now);
                }
                else if (there || now >= g.EndsAt)
                {
                    Scatter(g);
                    _state.Groups.RemoveAt(i);
                }
            }
            foreach (ZombieState z in _world.Zombies.Values)
                if (z.Group != 0 && !z.IsDead) March(z, now);
        }

        private void Walk(InfectedGroup g, float step)
        {
            Vec3 way = g.Goal - g.Position;
            way.Y = 0f;
            float left = way.Magnitude;
            if (left < 0.01f || step <= 0f) return;
            Vec3 next = g.Position + way * (Math.Min(step, left) / left);
            Vec3 player = _world.Player.Position;
            float d = Vec3.DistanceXZ(next, player);
            if (d < StandOff && d < Vec3.DistanceXZ(g.Position, player)) return;
            g.Position = next;
        }

        /// <summary>Whether a group's way comes within 120 m of the survivor and it is near enough to be heard.</summary>
        private bool Threatens(InfectedGroup g)
        {
            Vec3 player = _world.Player.Position;
            return Vec3.DistanceXZ(g.Position, player) < 230f && WorldLayout.DistanceToSegmentXZ(player.X, player.Z, g.Position, g.Goal, out _) < 120f;
        }

        /// <summary>Someone out of a group keeps walking to where it is going, whatever made them stop.</summary>
        private void March(ZombieState z, double now)
        {
            InfectedGroup g = GroupOf(z.Group);
            if (g != null) z.March = now < g.MovesAt ? g.Position : g.Goal;
            float left = Vec3.DistanceXZ(z.Position, z.March);
            if (left < 8f)
            {
                if (g != null && g.Kind == InfectedGroupKind.Horde) return;
                z.Group = 0;
                z.Home = z.Position;
                return;
            }
            bool stopped = Idles(z);
            if (!stopped)
            {
                if (z.Mode != ZombieMode.Investigate) return;
                // Looking into something on the side is not the way.
                float ahead = Vec3.DistanceXZ(z.Position, z.MoveTarget), after = Vec3.DistanceXZ(z.MoveTarget, z.March);
                if (after > left - ahead * 0.7f + 0.5f) return;
                if (z.ModeTime <= 12f && (after < 0.5f || ahead > MarchLeg * 0.4f)) return;
            }
            z.Mode = ZombieMode.Investigate;
            z.ModeTime = 0f;
            // Whoever has got stuck tries a little to one side (not from the saved stream: the order here is not a fixed one).
            z.MoveTarget = NextStep(z, stopped ? (Noise.Hash01(_world.Seed, (int)z.Id.Value, (int)now) - 0.5f) * 36f : 0f);
        }

        /// <summary>
        /// The next stretch of a long way: the goal of a horde can lie far beyond the ground that paths are known for, so its
        /// members walk toward it a street at a time.
        /// </summary>
        private Vec3 NextStep(ZombieState z, float aside)
        {
            Vec3 way = z.March - z.Position;
            way.Y = 0f;
            float left = way.Magnitude;
            if (left <= MarchLeg) return z.March;
            way = way * (1f / left);
            float x = z.Position.X + way.X * MarchLeg + way.Z * aside, y = z.Position.Y, d = z.Position.Z + way.Z * MarchLeg - way.X * aside;
            WorldLayout l = _world.Layout;
            return l.IsInsideMap(x, d, 4f) && (!l.IsChunked || l.HasChunk(WorldLayout.ChunkOf(x), WorldLayout.ChunkOf(d))) ? l.Ground(x, d) : new Vec3(x, y, d);
        }

        private int BringOutGroups(double now)
        {
            int left = PerTick;
            DeterministicRandom rng = _state.Rng;
            Vec3 player = _world.Player.Position;
            foreach (InfectedGroup g in _state.Groups)
            {
                if (left <= 0) break;
                if (g.Count <= 0 || g.MovesAt >= Waiting || Vec3.DistanceXZ(g.Position, player) > BodyRange + 10f) continue;
                // Nobody shows up before the warning.
                if (!g.Warned && g.Size >= AnnouncedSize && Threatens(g)) continue;
                float spread = Math.Min(34f, 10f + g.Count);
                if (Vec3.DistanceXZ(g.Position, player) < StandOff + 22f) spread = 62f;
                for (int i = 0; i < SpotTries + 3 && left > 0 && g.Count > 0; i++)
                {
                    if (_living >= ActiveCap && !MakeRoom(0f)) return PerTick - left;
                    if (!TryStand(g.Position.X + rng.Range(-spread, spread), g.Position.Z + rng.Range(-spread, spread), out Vec3 at)) continue;
                    ZombieState z = StepOut(at, now, g.Kind == InfectedGroupKind.Raid ? 0.25f : 0.12f, true);
                    g.Count--;
                    z.Group = g.Id;
                    _members.TryGetValue(g.Id, out int members);
                    _members[g.Id] = members + 1;
                    z.March = now < g.MovesAt ? g.Position : g.Goal;
                    z.MoveTarget = NextStep(z, 0f);
                    z.Mode = ZombieMode.Investigate;
                    left--;
                }
            }
            return PerTick - left;
        }

        /// <summary>A group falls apart: whoever is not a body goes into the land around it.</summary>
        private void Scatter(InfectedGroup g)
        {
            int cx = InfectedLand.Of(g.Position.X), cz = InfectedLand.Of(g.Position.Z);
            while (g.Count > 0)
            {
                g.Count--;
                bool found = false;
                for (int i = 0; i < 10 && !found; i++)
                {
                    int reach = i < 6 ? 1 : 3;
                    long key = InfectedLand.Key(cx + _state.Rng.Range(-reach, reach + 1), cz + _state.Rng.Range(-reach, reach + 1));
                    if (!Land.Habitable(key) || (i < 9 && _threats.NearBase(InfectedLand.Centre(key), HomeDistance))) continue;
                    Change(key, 1);
                    found = true;
                }
            }
        }

        // ------------------------------------------------------------------ hordes

        private void PlanHordes(double now)
        {
            double hour = _world.Clock.SecondsPerGameHour;
            DeterministicRandom rng = _state.Rng;
            // The first day has none.
            if (_state.NextHordeAt < 0) _state.NextHordeAt = Math.Max(now + 2.0 * hour, 24.0 * hour) + rng.Range(0f, 8f) * hour;
            if (now < _state.NextHordeAt) return;
            _state.NextHordeAt = now + rng.Range(6f, 12f) * hour;
            int hordes = 0;
            foreach (InfectedGroup g in _state.Groups)
                if (g.Kind == InfectedGroupKind.Horde) hordes++;
            if (hordes < MostHordes) GatherHorde(now, hour);
        }

        /// <summary>Forms a horde out of the fullest streets found within 1.5 km, if they hold enough. Returns it, or null.</summary>
        public InfectedGroup GatherHorde(double now, double secondsPerHour)
        {
            Adopt();
            DeterministicRandom rng = _state.Rng;
            Vec3 player = _world.Player.Position;
            long best = 0;
            int most = 0;
            for (int i = 0; i < 24; i++)
            {
                double angle = rng.Range(0f, (float)(Math.PI * 2));
                float r = rng.Range(HordeNearest, HordeRange);
                long key = InfectedLand.Key(InfectedLand.Of(player.X + (float)Math.Sin(angle) * r), InfectedLand.Of(player.Z + (float)Math.Cos(angle) * r));
                if (Vec3.DistanceXZ(InfectedLand.Centre(key), player) < HordeNearest) continue;
                int hidden = Hidden(key);
                if (hidden <= most) continue;
                most = hidden;
                best = key;
            }
            if (most == 0) return null;
            int size = (int)Math.Round(rng.Range(12, 41) * Math.Max(0.5f, Math.Min(1.3f, _world.Settings.EnemyDensity)));
            Vec3 centre = InfectedLand.Centre(best);
            int gathered = Gather(centre, 2, size, 0.7f, HordeNearest - InfectedLand.Size);
            if (gathered < 8)
            {
                // Too few for a horde: they stay where they were.
                var few = new InfectedGroup { Position = centre, Count = gathered };
                Scatter(few);
                return null;
            }
            InfectedGroup g = Form(InfectedGroupKind.Horde, centre, centre, gathered, 1.1f, now, now + rng.Range(9f, 16f) * secondsPerHour);
            NextLeg(g, now);
            g.MovesAt = now;
            return g;
        }

        /// <summary>
        /// Takes up to <paramref name="wanted"/> infected out of the squares around a point, nearest ring first, leaving part of
        /// each street behind. Squares nearer the survivor than <paramref name="keepOff"/> are left alone.
        /// </summary>
        private int Gather(Vec3 centre, int rings, int wanted, float share, float keepOff)
        {
            int cx = InfectedLand.Of(centre.X), cz = InfectedLand.Of(centre.Z), gathered = 0;
            for (int ring = 0; ring <= rings && gathered < wanted; ring++)
                for (int z = cz - ring; z <= cz + ring; z++)
                    for (int x = cx - ring; x <= cx + ring; x++)
                    {
                        if (Math.Max(Math.Abs(x - cx), Math.Abs(z - cz)) != ring || gathered >= wanted) continue;
                        long key = InfectedLand.Key(x, z);
                        if (Vec3.DistanceXZ(InfectedLand.Centre(key), _world.Player.Position) < keepOff) continue;
                        int take = Math.Min(wanted - gathered, (int)Math.Ceiling(Hidden(key) * share));
                        if (take <= 0) continue;
                        Change(key, -take);
                        gathered += take;
                    }
            return gathered;
        }

        /// <summary>
        /// Where a horde goes next, after a rest: usually the most built-up place of a few it could reach on dry land, now and
        /// then somewhere near the survivor.
        /// </summary>
        private void NextLeg(InfectedGroup g, double now)
        {
            DeterministicRandom rng = _state.Rng;
            Vec3 player = _world.Player.Position;
            bool passing = rng.Chance(0.3f) && Vec3.DistanceXZ(g.Position, player) < 900f;
            Vec3 best = g.Position;
            float bestScore = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                double angle = rng.Range(0f, (float)(Math.PI * 2));
                float r = passing ? rng.Range(70f, 170f) : rng.Range(220f, 650f);
                Vec3 origin = passing ? player : g.Position;
                var p = new Vec3(origin.X + (float)Math.Sin(angle) * r, 0f, origin.Z + (float)Math.Cos(angle) * r);
                if (!DryWay(g.Position, p) || _threats.NearBase(p, 70f)) continue;
                float score = Land.Full(InfectedLand.KeyOf(p)) + rng.Range(0f, 5f) - Math.Max(0f, Vec3.DistanceXZ(p, player) - HordeRange) * 0.02f;
                if (score <= bestScore) continue;
                bestScore = score;
                best = p;
            }
            g.Goal = best;
            g.MovesAt = now + rng.Range(0.3f, 1.5f) * _world.Clock.SecondsPerGameHour;
            g.Warned = false;
        }

        /// <summary>Whether a straight walk keeps to squares where someone can stand.</summary>
        private bool DryWay(Vec3 a, Vec3 b)
        {
            int steps = (int)Math.Ceiling(Vec3.DistanceXZ(a, b) / (InfectedLand.Size * 0.5f));
            for (int i = 0; i <= steps; i++)
                if (!Land.Habitable(InfectedLand.KeyOf(Vec3.Lerp(a, b, steps == 0 ? 1f : (float)i / steps)))) return false;
            return true;
        }

        // ------------------------------------------------------------------ raids

        /// <summary>
        /// Gathers a raid out of the hordes and streets within 600 m of a base, to wait at <paramref name="origin"/> until
        /// <see cref="SendRaid"/>. Returns how many there are: none when the area has been cleared.
        /// </summary>
        public int GatherRaid(Vec3 origin, Vec3 settlement, int size)
        {
            Adopt();
            CallOffRaid();
            const float range = 600f;
            int gathered = 0;
            foreach (InfectedGroup g in _state.Groups)
            {
                if (g.Kind != InfectedGroupKind.Horde || g.Count == 0 || Vec3.DistanceXZ(g.Position, settlement) > range) continue;
                int take = Math.Min(g.Count, size - gathered);
                g.Count -= take;
                gathered += take;
            }
            int rings = (int)Math.Ceiling(range / InfectedLand.Size);
            // From the side they are heard from first, then from all around.
            gathered += Gather(Vec3.Lerp(settlement, origin, 1.5f), 2, size - gathered, 0.6f, 0f);
            gathered += Gather(settlement, rings, size - gathered, 0.6f, 0f);
            if (gathered > 0) Form(InfectedGroupKind.Raid, origin, settlement, gathered, RaidSpeed, Waiting, Waiting).Warned = true;
            return gathered;
        }

        private InfectedGroup WaitingRaid()
        {
            foreach (InfectedGroup g in _state.Groups)
                if (g.Kind == InfectedGroupKind.Raid && g.MovesAt >= Waiting) return g;
            return null;
        }

        /// <summary>The announced raid sets out for the base.</summary>
        public bool SendRaid(Vec3 origin, Vec3 settlement, int size, double now)
        {
            // A save from before raids were real people has announced one without gathering it.
            if (WaitingRaid() == null) GatherRaid(origin, settlement, size);
            InfectedGroup raid = WaitingRaid();
            if (raid == null) return false;
            raid.Position = origin;
            raid.Goal = settlement;
            raid.MovesAt = now;
            raid.EndsAt = now + 420.0;
            BringOutGroups(now);
            return true;
        }

        /// <summary>The announced raid is not coming: they go back into the streets.</summary>
        public void CallOffRaid()
        {
            InfectedGroup raid = WaitingRaid();
            if (raid == null) return;
            Scatter(raid);
            _state.Groups.Remove(raid);
        }
    }
}
