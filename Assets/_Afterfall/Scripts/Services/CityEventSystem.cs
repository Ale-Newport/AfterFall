using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Afterfall.Core;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Events;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Threats;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    /// <summary>
    /// Lets things happen in the city by themselves (<see cref="CityEventRules"/>), one at a time. Each is a real noise at a
    /// real place: the infected near it go there, away from the survivor or past them. None of it is heard as far as the
    /// survivor's base, and what a jump in time has skipped does not happen afterwards.
    /// </summary>
    internal sealed class CityEventSystem : ISimulationSystem
    {
        private const double SirenEvery = 4, StrokeEvery = 3, BellSeconds = 60;

        private readonly GameSession _s;
        private readonly double _sweepHour;
        private Task<RoadNetwork> _roads;
        private bool _setOut;

        public CityEventSystem(GameSession session)
        {
            _s = session;
            _sweepHour = CityEventRules.SweepHour(World.Seed, World.Settings.Outbreak == OutbreakMode.WeeksLater);
            session.Events.Subscribe<MainsChanged>(OnMains);
        }

        public string Name => "City events";

        private WorldState World => _s.World;
        private CityEventsState State => _s.World.CityEvents;

        public void Tick(double dt)
        {
            double now = _s.Now;
            for (int i = State.Fires.Count - 1; i >= 0; i--)
                if (now >= State.Fires[i].Until) State.Fires.RemoveAt(i);
            if (State.Active != null) GoOn(State.Active, now);
            Search(now);
            Decide(now);
        }

        // ------------------------------------------------------------------ when

        private bool Quiet(double now) => World.Player == null || World.Player.Vitals.IsDead || _s.Asleep || now < CityEventRules.QuietSeconds;

        private OutbreakTimeline.Place Here(out DistrictStage stage)
        {
            Vec3 me = World.Player.Position;
            OutbreakTimeline.Place place = _s.Outbreak.PlaceAt(me.X, me.Z);
            stage = _s.Outbreak.StageOf(place, _s.Now);
            return Vec3.DistanceXZ(place.Center, me) <= OutbreakSystem.TownReach ? place : null;
        }

        private void Decide(double now)
        {
            double stretch = CityEventRules.WindowHours * World.Clock.SecondsPerGameHour;
            long window = (long)Math.Floor(now / stretch);
            if (window == State.Window || World.Player == null) return;
            bool town = Here(out DistrictStage stage) != null;
            bool happens = CityEventRules.Happens(World.Seed, window, World.Settings.CityEvents, stage, out double moment);
            double at = (window + moment) * stretch;
            if (happens && now < at) return;
            State.Window = window;
            // A moment that has passed while the clock jumped, while they slept or while something else happened is gone.
            if (!happens || now > at + 5 || State.Active != null || Quiet(now)) return;
            foreach (CityEventKind kind in CityEventRules.Order(World.Seed, window, stage))
            {
                // Out in the country only shots carry far enough.
                if (!town && kind != CityEventKind.Gunfire) continue;
                if (Begin(kind, (int)(window % 100000)).Ok) return;
            }
        }

        private void Search(double now)
        {
            if (State.SweepDone || World.Settings.CityEvents == CityEventRate.Off || World.Player == null) return;
            double hour = _s.Outbreak.Hours(now), pace = World.Settings.OutbreakPace > 0f ? World.Settings.OutbreakPace : 1f, warning = CityEventRules.SweepWarning * pace;
            if (hour < _sweepHour - warning) return;
            if (hour > _sweepHour + CityEventRules.WindowHours * pace)
            {
                State.SweepDone = true;
                return;
            }
            if (!State.SweepTold)
            {
                State.SweepTold = true;
                if (_s.HearsNews())
                {
                    var b = new Bulletin { Text = $"An army helicopter will search the coast from {_s.Outbreak.When(_s.Outbreak.TimeOf(_sweepHour))}. Stay indoors and keep quiet: the noise draws them into the streets." };
                    World.Outbreak.Radio.Add(new HeardBulletin { At = now, Text = b.Text });
                    while (World.Outbreak.Radio.Count > OutbreakState.LogSize) World.Outbreak.Radio.RemoveAt(0);
                    _s.Events.Publish(new BulletinHeard(b));
                }
            }
            if (hour < _sweepHour || State.Active != null || Quiet(now) || Here(out _) == null) return;
            if (Begin(CityEventKind.Helicopter, 7).Ok) State.SweepDone = true;
        }

        private void OnMains(MainsChanged e)
        {
            if (e.On || e.Water || State.Active != null || World.Settings.CityEvents == CityEventRate.Off || Quiet(_s.Now)) return;
            double hour = World.Clock.GameHours;
            if (hour < State.LastBlast + CityEventRules.BlastPause) return;
            if (DeterministicRandom.Derive(World.Seed, "cityevent:blast:" + e.PlaceId + ":" + (long)hour).Chance(CityEventRules.BlastChance)) Begin(CityEventKind.Transformer, (int)hour);
        }

        // ------------------------------------------------------------------ beginning

        /// <summary>Begins an event near the survivor, or says why it cannot.</summary>
        internal OpResult Begin(CityEventKind kind, int salt)
        {
            if (State.Active != null) return OpResult.Fail("busy", "Something is happening already. Wait until it is over.");
            double now = _s.Now, hour = World.Clock.SecondsPerGameHour;
            var rng = DeterministicRandom.Derive(World.Seed, $"cityevent:{kind}:{salt}");
            var e = new CityEvent { Kind = kind, Start = now, Next = now, Until = now + 5, Left = 1, Salt = rng.Range(0, 100000) };
            Vec3 at;
            switch (kind)
            {
                case CityEventKind.Gunfire:
                    if (!Around(rng, 200f, 420f, CityEventRules.Reach(kind), false, out at)) return Nowhere("nowhere quiet enough for shots");
                    e.Left = rng.Range(2, 6);
                    e.Until = now + 150;
                    break;
                case CityEventKind.Scream:
                    if (!Around(rng, 34f, 80f, CityEventRules.Reach(kind), true, out at)) return Nowhere("no street out of sight");
                    break;
                case CityEventKind.Transformer:
                    if (!Around(rng, 45f, 140f, CityEventRules.Reach(kind), true, out at)) return Nowhere("no street");
                    break;
                case CityEventKind.Bell:
                    if (!House(rng, 40f, 450f, true, out PropPlacement church)) return Nowhere("no church within 450 m");
                    at = church.Position;
                    e.Until = now + BellSeconds;
                    break;
                case CityEventKind.Fire:
                    if (State.Fires.Count >= CityEventRules.MostFires) return Nowhere("enough on fire already");
                    if (!House(rng, 80f, 330f, false, out PropPlacement house)) return Nowhere("no house at a safe distance");
                    at = house.Position;
                    State.Fires.Add(new CityFire { At = at, Yaw = house.Yaw, Size = house.Size, Start = now, Until = now + CityEventRules.FireHours * hour });
                    break;
                case CityEventKind.Sirens:
                    List<Vec3> road = Road(rng);
                    e.Cars = new List<double>();
                    if (road == null || !_s.Traffic.SendSirens(road, e.Cars, 2, i => CityEventRules.SirenKind(e.Salt, i))) return Nowhere("no main road passes here");
                    _setOut = true;
                    e.Road = road;
                    at = _s.Traffic.Sirens[0].Vehicle.Position;
                    e.Until = now + 150;
                    break;
                default:
                    // Over the survivor's own streets, or with a base there, far enough off for all of its drifting.
                    float clear = CityEventRules.Reach(kind) + CityEventRules.MostDrift;
                    if (!Around(rng, 20f, 90f, clear, false, out at) && !Around(rng, 90f, 280f, clear, false, out at)) return Nowhere("too close to a base");
                    e.Height = Summit(at) + CityEventRules.Clearance;
                    e.Until = now + rng.Range(240f, 360f);
                    break;
            }
            e.At = at;
            if (kind == CityEventKind.Transformer) State.LastBlast = World.Clock.GameHours;
            State.Active = e;
            Tell(kind, at);
            GoOn(e, now);
            return OpResult.Success($"{Label(kind)} to the {ThreatDirector.Compass(at - World.Player.Position)}.");
        }

        private static OpResult Nowhere(string why) => OpResult.Fail("nowhere", $"Not here: {why}.");

        internal static string Label(CityEventKind kind)
        {
            switch (kind)
            {
                case CityEventKind.Gunfire: return "Shots";
                case CityEventKind.Scream: return "A scream";
                case CityEventKind.Bell: return "A church bell";
                case CityEventKind.Sirens: return "Sirens";
                case CityEventKind.Fire: return "A house on fire";
                case CityEventKind.Transformer: return "A transformer";
                default: return "A helicopter";
            }
        }

        private void Tell(CityEventKind kind, Vec3 at)
        {
            if (World.Player.Vitals.IsDead) return;
            string way = ThreatDirector.Compass(at - World.Player.Position);
            (string text, Severity severity) = kind switch
            {
                CityEventKind.Gunfire => ($"Shots, a long way off to the {way}.", Severity.Info),
                CityEventKind.Scream => ($"Someone is screaming to the {way}.", Severity.Warning),
                CityEventKind.Bell => ($"A church bell rings to the {way}. Everything that hears it goes there.", Severity.Info),
                CityEventKind.Sirens => ($"Sirens are coming from the {way}.", Severity.Info),
                CityEventKind.Fire => ($"Smoke to the {way}: a house is on fire.", Severity.Warning),
                CityEventKind.Transformer => ($"A transformer blows up to the {way}.", Severity.Warning),
                _ => ("A helicopter circles over the streets. Everything that hears it follows it.", Severity.Warning)
            };
            if (kind == CityEventKind.Helicopter) _s.Events.Publish(new ThreatWarningIssued(text));
            _s.Events.Publish(new Notification(text, severity));
        }

        // ------------------------------------------------------------------ while it lasts

        private void GoOn(CityEvent e, double now)
        {
            if (e.Kind == CityEventKind.Sirens)
            {
                Drive(e, now);
                return;
            }
            if (now >= e.Until || (e.Left <= 0 && now >= e.Next))
            {
                State.Active = null;
                return;
            }
            if (now < e.Next || e.Left <= 0) return;
            bool first = e.Next == e.Start;
            switch (e.Kind)
            {
                case CityEventKind.Helicopter:
                    // One noise that goes on, under the middle of its circles.
                    Sound(e.Kind, CityEventRules.Beneath(e, now), CityEventRules.RotorSource);
                    e.Next = now + 1;
                    if (!first) return;
                    break;
                case CityEventKind.Bell:
                    Sound(e.Kind, e.At, CityEventRules.BellSource);
                    e.Next = now + StrokeEvery;
                    break;
                case CityEventKind.Gunfire:
                    Sound(e.Kind, e.At, CityEventRules.ShotsSource);
                    e.Left--;
                    e.Next = now + 6 + 14 * DeterministicRandom.Derive(e.Salt, "burst:" + e.Left).NextFloat();
                    break;
                default:
                    Sound(e.Kind, e.At, e.Kind == CityEventKind.Scream ? OutbreakSystem.ScreamSource :
                        e.Kind == CityEventKind.Fire ? CityEventRules.FireSource : CityEventRules.BlastSource);
                    e.Left = 0;
                    e.Next = e.Until;
                    break;
            }
            _s.Events.Publish(new CityEventHeard(e.Kind, e.At, first));
        }

        /// <summary>
        /// What the infected hear of it. A convoy passes a base and a base may be built under a helicopter, so the place is
        /// looked at each time: beside a base the player hears it and nothing follows it.
        /// </summary>
        private void Sound(CityEventKind kind, Vec3 at, string source)
        {
            float reach = CityEventRules.Reach(kind);
            // A bell hangs high in its tower, whose openings let it out on every side.
            if (Fair(at, reach)) _s.Zombies.Noise.Emit(at, reach, _s.Now, source, kind == CityEventKind.Bell);
        }

        private void Drive(CityEvent e, double now)
        {
            if (!_setOut)
            {
                // A game that was saved with them on the road.
                _setOut = true;
                if (e.Road == null || e.Cars == null || e.Cars.Count == 0 || !_s.Traffic.SendSirens(e.Road, e.Cars, e.Cars.Count, i => CityEventRules.SirenKind(e.Salt, i)))
                {
                    State.Active = null;
                    return;
                }
            }
            Vec3 lead = _s.Traffic.Sirens[0].Vehicle.Position;
            bool arrived = _s.Traffic.SirensLeft < CityEventsEnd, late = now > e.Until;
            // Held up for good, they are gone when nobody looks.
            if ((arrived || late) && Unseen())
            {
                _s.Traffic.EndSirens();
                State.Active = null;
                return;
            }
            if (now < e.Next || late) return;
            bool first = e.Next == e.Start;
            Sound(e.Kind, lead, CityEventRules.SirenSource);
            e.Next = now + SirenEvery;
            if (first) _s.Events.Publish(new CityEventHeard(e.Kind, lead, true));
        }

        private const float CityEventsEnd = 20f;

        private bool Unseen()
        {
            foreach (StreetTraffic.Car car in _s.Traffic.Sirens)
                if (Vec3.DistanceXZ(car.Vehicle.Position, World.Player.Position) < 240f && _s.PlaceInView?.Invoke(car.Vehicle.Position + new Vec3(0, 1, 0)) == true) return false;
            return true;
        }

        // ------------------------------------------------------------------ where

        private bool Seen(Vec3 at) => _s.PlaceInView?.Invoke(at + new Vec3(0, 1, 0)) == true;

        /// <summary>
        /// Whether something this loud may be heard at a place: never within its own reach of the survivor's base, so nothing
        /// it draws comes to their door because of it.
        /// </summary>
        private bool Fair(Vec3 at, float reach) => !_s.Threats.NearBase(at, Math.Max(ThreatDirector.BaseExclusionRadius, reach));

        /// <summary>A place in the open some way off and out of sight: in front of a door where <paramref name="street"/> asks for it.</summary>
        private bool Around(DeterministicRandom rng, float from, float to, float reach, bool street, out Vec3 spot)
        {
            Vec3 me = World.Player.Position;
            spot = default;
            if (street)
            {
                var doors = new List<StreetMap.Door>();
                _s.Streets.DoorsNear(me, to, doors);
                int first = doors.Count > 0 ? rng.Range(0, doors.Count) : 0;
                for (int i = 0; i < doors.Count; i++)
                {
                    Vec3 kerb = doors[(first + i) % doors.Count].Kerb;
                    if (Vec3.DistanceXZ(kerb, me) < from || Seen(kerb) || !Fair(kerb, reach)) continue;
                    spot = World.Layout.Ground(kerb.X, kerb.Z);
                    return true;
                }
                return false;
            }
            for (int i = 0; i < 24; i++)
            {
                double turn = rng.NextFloat() * Math.PI * 2;
                float far = from + (to - from) * rng.NextFloat();
                var p = new Vec3(me.X + (float)Math.Sin(turn) * far, 0f, me.Z + (float)Math.Cos(turn) * far);
                if (!World.Layout.IsInsideMap(p.X, p.Z, 60f) || World.Layout.CoarseWaterAt(p.X, p.Z, out _) || !Fair(p, reach)) continue;
                p.Y = World.Layout.CoarseHeightAt(p.X, p.Z);
                if (from > 100f && Seen(p)) continue;
                spot = p;
                return true;
            }
            return false;
        }

        /// <summary>No house burns this near the one the survivor woke up in or calls home: as far as from a base (m).</summary>
        private const float HomeClear = 60f;

        /// <summary>A church, or a house nobody of the survivor's is in or beside.</summary>
        private bool House(DeterministicRandom rng, float from, float to, bool church, out PropPlacement house)
        {
            Vec3 me = World.Player.Position;
            var found = new List<PropPlacement>();
            for (int z = WorldLayout.ChunkOf(me.Z - to); z <= WorldLayout.ChunkOf(me.Z + to); z++)
                for (int x = WorldLayout.ChunkOf(me.X - to); x <= WorldLayout.ChunkOf(me.X + to); x++)
                {
                    // Only of the streets that are there: none is made for this.
                    ChunkContent c = World.Layout.GetChunk(x, z);
                    if (c == null) continue;
                    foreach (PropPlacement b in c.Blocks)
                    {
                        if (church ? b.Kind != "city_church" : b.Kind != "city_semi" && b.Kind != "city_terrace" && b.Kind != "city_midrise") continue;
                        float d = Vec3.DistanceXZ(b.Position, me);
                        if (d < from || d > to || !Fair(b.Position, CityEventRules.Reach(church ? CityEventKind.Bell : CityEventKind.Fire)) || (!church && Lived(b.Position))) continue;
                        found.Add(b);
                    }
                }
            house = found.Count == 0 ? null : church ? Nearest(found, me) : found[rng.Range(0, found.Count)];
            return house != null;
        }

        private static PropPlacement Nearest(List<PropPlacement> found, Vec3 me)
        {
            PropPlacement best = found[0];
            foreach (PropPlacement b in found)
                if (Vec3.DistanceXZ(b.Position, me) < Vec3.DistanceXZ(best.Position, me)) best = b;
            return best;
        }

        private bool Lived(Vec3 at)
        {
            if (World.Home != null && Vec3.DistanceXZ(World.Home.Door, at) < HomeClear || World.Safehouse != null && Vec3.DistanceXZ(World.Safehouse.Position, at) < HomeClear) return true;
            foreach (CityFire f in State.Fires)
                if (Vec3.DistanceXZ(f.At, at) < 60f) return true;
            foreach (ColonistState c in World.Colonists.Values)
                if (!c.Vitals.IsDead && Vec3.DistanceXZ(c.Position, at) < 30f) return true;
            return false;
        }

        /// <summary>The highest ground under the helicopter's circles.</summary>
        private float Summit(Vec3 at)
        {
            float best = at.Y;
            for (int i = 0; i < 16; i++)
            {
                double a = i * Math.PI / 8;
                float r = CityEventRules.Circle * (i % 2 == 0 ? 1.25f : .8f);
                best = Math.Max(best, World.Layout.CoarseHeightAt(at.X + (float)Math.Sin(a) * r, at.Z + (float)Math.Cos(a) * r));
            }
            return best;
        }

        // ------------------------------------------------------------------ roads for the sirens

        /// <summary>Main roads only: the vehicles need room beside the traffic.</summary>
        public const float RoadWidth = 7f;

        /// <summary>
        /// The middle of a way past the survivor along main roads, 300 m or more to either side, that does not begin at their
        /// base; null where there is none.
        /// </summary>
        private List<Vec3> Road(DeterministicRandom rng)
        {
            RoadNetwork roads = Roads();
            Vec3 me = World.Player.Position;
            double turn = rng.NextFloat() * Math.PI * 2;
            for (int i = 0; i < 6; i++)
            {
                double a = turn + i * Math.PI / 3;
                var way = new Vec3((float)Math.Sin(a), 0, (float)Math.Cos(a)) * 430f;
                RoadRoute r = roads.Route(me + way, me - way);
                if (r == null || r.Direct || r.Length > 1500f) continue;
                List<Vec3> points = OnRoads(r);
                float length = 0f, near = float.MaxValue;
                for (int k = 1; k < points.Count; k++)
                {
                    length += Vec3.DistanceXZ(points[k - 1], points[k]);
                    near = Math.Min(near, WorldLayout.DistanceToSegmentXZ(me.X, me.Z, points[k - 1], points[k], out _));
                }
                if (length < 500f || near > 220f || Vec3.DistanceXZ(points[0], me) < 240f || Vec3.DistanceXZ(points[points.Count - 1], me) < 240f ||
                    !Fair(points[0], CityEventRules.Reach(CityEventKind.Sirens)) || Seen(World.Layout.Ground(points[0].X, points[0].Z))) continue;
                return points;
            }
            return null;
        }

        // Without the stretches across country to the first road and from the last.
        private static List<Vec3> OnRoads(RoadRoute r)
        {
            var points = new List<Vec3>(r.Points);
            if (points.Count > 2) points.RemoveAt(0);
            if (points.Count > 2) points.RemoveAt(points.Count - 1);
            return points;
        }

        /// <summary>Works the network out on another thread, ahead of the first time it is needed.</summary>
        internal void PrepareRoads()
        {
            if (_roads != null) return;
            WorldLayout layout = World.Layout;
            var wide = new List<RoadPath>();
            for (int i = 0; i < layout.FixedRoadCount; i++)
            {
                RoadPath road = layout.Roads[i];
                if (road.Width >= RoadWidth && road.Paved && !road.Rail && !road.FootOnly && !road.Airside) wide.Add(road);
            }
            _roads = Task.Run(() => RoadNetwork.Build(wide));
        }

        private RoadNetwork Roads()
        {
            PrepareRoads();
            return _roads.GetAwaiter().GetResult();
        }
    }
}
