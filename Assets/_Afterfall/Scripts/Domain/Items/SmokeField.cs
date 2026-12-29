using System;
using System.Collections.Generic;
using Afterfall.Core;

namespace Afterfall.Domain.Items
{
    /// <summary>What smoke runs into: the walls, floors and ceilings of the world as it stands (the presentation knows them).</summary>
    public interface ISmokeSpace
    {
        /// <summary>How far smoke gets on the way from <paramref name="a"/> to <paramref name="b"/>: 1 when nothing is between them, else the share of the way up to the wall.</summary>
        float Way(Vec3 a, Vec3 b);

        /// <summary>The floor under a point and the ceiling over it, looked for no further than <paramref name="up"/> metres above it.</summary>
        void Column(Vec3 at, float up, out float floor, out float ceiling);

        /// <summary>The height of what a thing let fall from <paramref name="from"/> comes to lie on: how high a wall, a fence or a roof reaches there.</summary>
        float Top(Vec3 from);

        /// <summary>Whether everything that belongs round a place stands there: a building far from the survivor has no floors yet.</summary>
        bool Stands(Vec3 at);
    }

    /// <summary>
    /// Where a cloud of smoke gets to from the point it pours out of: along the floor, round corners and through doors, over
    /// what is lower than it stands, but through no wall. A grid of squares holds how far the smoke has to go to each. The
    /// simulation asks it what the smoke hides and whom it chokes, and the cloud is drawn from the same grid by the same
    /// reckoning (AfterfallSmoke.hlsl), so what is seen is what counts. It is worked out as the smoke comes to it
    /// (<see cref="Spread"/>), a few squares at a time.
    /// </summary>
    public sealed class SmokeField
    {
        /// <summary>Squares along a side, and metres along a square.</summary>
        public const int Side = 32;

        public const float Cell = 0.5f;

        /// <summary>The farthest a cloud can spread (m).</summary>
        public const float Farthest = (Side / 2 - 1) * Cell - 0.6f;

        /// <summary>
        /// A sight line is lost once this much of it lies in thick smoke (m). The picture has whoever stands behind less of it plain to
        /// see, and nothing of who stands behind more: a ninth of the light gets through just so much (AfterfallSmokeLeft in
        /// AfterfallSmoke.hlsl). Of thin smoke it takes more.
        /// </summary>
        public const float HidesAfter = 1.5f;

        /// <summary>The thickness of the smoke at the edge it has spread to: from here inward one is in it.</summary>
        public const float InIt = 0.4f;

        /// <summary>Metres beyond its reach in which it thins to nothing.</summary>
        public const float Rim = 0.55f;

        /// <summary>The height in a plan of a square to which a blast has no way at all, and to one it gets to along the ground (<see cref="Square"/>).</summary>
        public const float Shut = 1000f, Free = -2f;

        /// <summary>Higher over the floor than any smoke is drawn (m).</summary>
        private const float Sky = 9f;

        /// <summary>Height above the floor (m) at which smoke finds its way: over tables and kerbs, not over walls.</summary>
        private const float Breast = 1.1f;

        /// <summary>How low what stands in the way must be for the smoke of a blast to come down again behind it (m).</summary>
        private const float RollsOver = 1.9f;

        /// <summary>How much of a step up it follows from one square to the next (m): up a stair, but no pillar of it stands on a wall it rolls over.</summary>
        private const float Rises = 0.45f;

        private const float Never = 1e6f, Beyond = 200f, Over = 0.25f;

        // Lengths are kept in 128ths of a metre, so that what a save brings back is the same to the last digit.
        private const float Grain = 128f, OpenGrain = 1024f;

        // While it spreads. For each square: metres from the middle, floor and ceiling, from where up the smoke stands there, how far
        // it gets into it past the face of a wall, and the corner it was reached from.
        private float[] _way, _ground, _roof, _base, _face;
        private int[] _from;
        private bool[] _done;
        private List<(float Far, int At)> _queue;
        private ISmokeSpace _space;
        private readonly bool _blast;
        private bool _blocked;
        private float _source;

        // As it is used. Metres from the middle; 1 where the smoke gets, less than a half beyond a wall; floor and ceiling over the middle.
        private readonly float[] _far = new float[Side * Side], _open = new float[Side * Side], _floor = new float[Side * Side], _ceiling = new float[Side * Side];

        public Vec3 Middle { get; }

        /// <summary>Metres it spreads from the middle, and how high it stands where no ceiling is lower.</summary>
        public float Radius { get; }

        public float Height { get; }

        /// <summary>Squares the smoke gets into.</summary>
        public int Reached { get; private set; }

        /// <summary>Whether anything at all holds it in: false for a cloud in the open on level ground.</summary>
        public bool Bounded { get; private set; }

        /// <summary>The ceiling over the middle, in metres over it; <see cref="Shut"/> where none is lower than the smoke stands.</summary>
        public float Overhead { get; private set; } = Shut;

        /// <summary>Metres from the middle out to which it is worked out.</summary>
        public float Known { get; private set; } = -1f;

        /// <summary>It is worked out for good, and with walls that stood.</summary>
        public bool Settled { get; private set; }

        /// <summary>When (s of game time) to look again whether the walls stand by now.</summary>
        internal double NextLook;

        /// <summary>Changes whenever more of it is known (for its picture).</summary>
        public int Version { get; private set; }

        /// <param name="blast">The smoke of an explosion: it stands far higher than a wall and shows above one it cannot get over.</param>
        public SmokeField(Vec3 middle, float radius, float height, ISmokeSpace space, bool blast = false)
        {
            Middle = middle;
            Radius = Math.Min(radius, Farthest);
            Height = height;
            _space = space;
            _blast = blast;
            Settled = space != null && space.Stands(middle);
            Begin();
        }

        /// <summary>The four numbers of a square, for drawing it: metres from the middle, whether it is open, floor and ceiling over the middle.</summary>
        /// <remarks>
        /// The ceiling of a blast's square is the height from which it shows there: <see cref="Free"/> where it gets along the ground,
        /// unless it is next to one that it does not get to. With no ceiling over it smoke is told of the open sky.
        /// </remarks>
        public void Square(int x, int z, out float far, out float open, out float floor, out float ceiling)
        {
            int i = z * Side + x;
            far = _far[i];
            open = _open[i];
            floor = _floor[i];
            ceiling = !_blast && _ceiling[i] - floor >= Height - 0.05f ? floor + Sky : _ceiling[i];
        }

        private Vec3 Centre(int i, float y) => new Vec3(Middle.X + (i % Side - Side / 2 + 0.5f) * Cell, y, Middle.Z + (i / Side - Side / 2 + 0.5f) * Cell);

        /// <summary>How high the smoke stands <paramref name="far"/> metres from the middle when it has spread <paramref name="reach"/> metres.</summary>
        private static float Dome(float height, float far, float reach)
        {
            float share = Math.Min(1f, far / (reach + Rim));
            return height * (float)Math.Sqrt(1f - share * share * 0.8f) * (0.45f + 0.55f * Math.Min(1f, reach / 4f));
        }

        // ------------------------------------------------------------------ how it spreads

        private void Begin()
        {
            if (_space == null)
            {
                // Level open ground.
                for (int i = 0; i < _far.Length; i++)
                {
                    _far[i] = Grained(Vec3.DistanceXZ(Centre(i, 0f), Middle));
                    _open[i] = 1f;
                    _ceiling[i] = Grained(Height);
                    if (_far[i] <= Radius) Reached++;
                }
                Known = Never;
                Version++;
                return;
            }
            _way = new float[Side * Side];
            _ground = new float[Side * Side];
            _roof = new float[Side * Side];
            _base = new float[Side * Side];
            _face = new float[Side * Side];
            _from = new int[Side * Side];
            _done = new bool[Side * Side];
            _queue = new List<(float Far, int At)>(256);
            for (int i = 0; i < _way.Length; i++)
            {
                _way[i] = Never;
                _face[i] = 1f;
                _ground[i] = _base[i] = Middle.Y;
                _roof[i] = Middle.Y + Height;
                _from[i] = -1;
            }
            _space.Column(Middle + new Vec3(0f, Breast, 0f), Height, out float ground, out float roof);
            _source = ground = Math.Max(ground, Middle.Y - 0.6f);
            if (roof < ground + Height - 0.05f) Overhead = Grained(roof - Middle.Y);
            for (int k = 0; k < 4; k++)
            {
                int x = Side / 2 - 1 + (k & 1), z = Side / 2 - 1 + (k >> 1), i = z * Side + x;
                Vec3 to = Centre(i, ground + Breast);
                if (_space.Way(new Vec3(Middle.X, ground + Breast, Middle.Z), to) < 1f) continue;
                _ground[i] = _base[i] = ground;
                _roof[i] = Math.Min(roof, ground + Height);
                _way[i] = Vec3.DistanceXZ(to, Middle);
                Push(_queue, _way[i], i);
            }
        }

        /// <summary>Metres to the last square that is looked at.</summary>
        private float Limit => Radius + 1.2f;

        /// <summary>
        /// Works it out as far as <paramref name="to"/> metres from the middle. Whoever asks about the smoke does so by itself; the
        /// picture asks for a little more than it shows. Everything is known once and stays as it was then.
        /// </summary>
        public void Spread(float to)
        {
            if (to <= Known) return;
            // By half metres, whoever asks and however often.
            to = to > Limit ? Never : (float)Math.Ceiling(to * 2f) * 0.5f;
            // Shortest ways first, bending only at corners: a square is reached straight from the corner its neighbour was
            // reached from, if that is in sight.
            while (_queue.Count > 0 && _queue[0].Far <= to)
            {
                (float far, int at) = Pop(_queue);
                if (_done[at] || far > _way[at]) continue;
                _done[at] = true;
                if (far <= Radius) Reached++;
                if (far <= Limit) From(at, far);
            }
            Known = _queue.Count == 0 ? Never : to;
            Settle();
            if (_blast)
            {
                bool rises = Known >= Never && _blocked;
                if (rises) Aloft();
                Outward(rises ? Limit : 0f);
            }
            Version++;
            if (Known < Never) return;
            _way = _ground = _roof = _base = _face = null;
            _from = null;
            _done = null;
            _queue = null;
            _space = null;
        }

        private void From(int at, float far)
        {
            Vec3 here = Centre(at, _ground[at] + Breast);
            int corner = _from[at];
            Vec3 bend = corner < 0 ? new Vec3(Middle.X, _source + Breast, Middle.Z) : Centre(corner, _ground[corner] + Breast);
            float before = corner < 0 ? 0f : _way[corner];
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int x = at % Side + dx, z = at / Side + dz, next = z * Side + x;
                    if ((dx == 0 && dz == 0) || x < 0 || z < 0 || x >= Side || z >= Side || _done[next]) continue;
                    Vec3 to = Centre(next, here.Y);
                    float straight = before + Vec3.DistanceXZ(bend, to), step = far + (dx != 0 && dz != 0 ? Cell * 1.4142f : Cell);
                    if (Math.Min(straight, step) >= _way[next] - 1e-4f) continue;
                    float way = _space.Way(here, to);
                    if (way < 1f)
                    {
                        Bounded = true;
                        if (dx != 0 && dz != 0) continue;
                        _blocked = true;
                        // The picture ends at the wall itself: between the two squares the openness falls through a half just there.
                        _face[next] = Math.Min(_face[next], 1f - 0.5f / Math.Max(way, 0.06f));
                        if (Climbs(at, here, to, way, step, out float top)) Reach(at, next, step + (top - here.Y), at, new Vec3(to.X, top + Over, to.Z));
                        continue;
                    }
                    bool direct = _space.Way(bend, to) >= 1f;
                    Reach(at, next, direct ? straight : step, direct ? corner : at, to);
                }
        }

        /// <summary>The smoke comes from one square into the next, looked at from <paramref name="to"/>.</summary>
        private void Reach(int at, int next, float far, int from, Vec3 to)
        {
            if (far >= _way[next] - 1e-4f) return;
            _space.Column(to, Height, out float floor, out float ceiling);
            // Over an edge it hangs in the air for a while before it sinks.
            _ground[next] = Math.Max(floor, _ground[at] - 0.6f);
            _base[next] = floor = Math.Min(Math.Max(floor, _base[at] - 0.6f), _base[at] + Rises);
            _roof[next] = Math.Min(ceiling, floor + Height);
            if (_roof[next] < floor + Height - 0.05f) Bounded = true;
            _way[next] = far;
            _from[next] = from;
            Push(_queue, far, next);
        }

        /// <summary>Whether the smoke stands higher than what is in its way between two squares, and how high that is.</summary>
        private bool Climbs(int at, Vec3 here, Vec3 to, float way, float far, out float top)
        {
            float highest = Math.Min(_blast ? _ground[at] + RollsOver : _base[at] + Dome(Height, far, Radius) - 0.3f, _roof[at] - 0.35f);
            top = here.Y;
            if (highest <= here.Y) return false;
            // Looked at from above just behind its face; one that is higher yet shows by barring the way there as well.
            float into = way + 0.06f / Cell;
            top = Math.Max(here.Y, _space.Top(new Vec3(here.X + (to.X - here.X) * into, highest + 0.2f, here.Z + (to.Z - here.Z) * into)));
            return top <= highest && _space.Way(new Vec3(here.X, top + Over, here.Z), new Vec3(to.X, top + Over, to.Z)) >= 1f;
        }

        /// <summary>From what is known so far to the squares as they are used.</summary>
        private void Settle()
        {
            float front = Math.Min(Radius, Known - Cell * 1.5f);
            for (int i = 0; i < _far.Length; i++)
            {
                float far = _way[i], open = 1f, floor = _base[i], ceiling = _roof[i];
                if (!_done[i])
                {
                    // Beyond a wall, or beyond the edge of the cloud: the numbers of the nearest square it does get to, a step farther.
                    float least = Never;
                    int near = -1;
                    for (int dz = -1; dz <= 1; dz++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int x = i % Side + dx, z = i / Side + dz, k = z * Side + x;
                            if (x < 0 || z < 0 || x >= Side || z >= Side || !_done[k] || _way[k] >= least) continue;
                            least = _way[k];
                            near = k;
                        }
                    far = Never;
                    floor = Middle.Y;
                    ceiling = Middle.Y + Height;
                    if (near >= 0)
                    {
                        far = least + Cell * 0.5f;
                        floor = _base[near];
                        ceiling = _roof[near];
                        open = _face[i] < 1f ? _face[i] : least < front ? 0f : 1f;
                    }
                }
                _far[i] = Grained(Math.Min(far, Beyond));
                _open[i] = (float)Math.Round(open * OpenGrain) / OpenGrain;
                _floor[i] = Grained(floor - Middle.Y);
                // A blast is held down by the ceiling over its middle alone; what it needs to know is where it shows (Aloft).
                _ceiling[i] = !_blast ? Grained(ceiling - Middle.Y) : open >= 0.5f ? Free : Shut;
            }
        }

        /// <summary>
        /// The smoke of a blast rises past what it cannot get over, and from there on it is seen above it: for each square behind it,
        /// how high whatever stands in the way reaches, the lowest way round.
        /// </summary>
        private void Aloft()
        {
            var queue = new List<(float Far, int At)>(128);
            var over = new float[Side * Side];
            for (int i = 0; i < over.Length; i++) over[i] = _done[i] ? Free : Never;
            float sky = Middle.Y + 60f;
            for (int i = 0; i < over.Length; i++)
            {
                // From under a roof nothing rises.
                if (!_done[i] || _roof[i] < _base[i] + Height - 0.05f) continue;
                for (int k = 0; k < 4; k++)
                {
                    int x = i % Side + (k == 0 ? 1 : k == 1 ? -1 : 0), z = i / Side + (k == 2 ? 1 : k == 3 ? -1 : 0), next = z * Side + x;
                    if (x < 0 || z < 0 || x >= Side || z >= Side || _done[next] || _way[i] >= Limit - Cell) continue;
                    Vec3 here = Centre(i, _ground[i] + Breast), to = Centre(next, here.Y);
                    float way = Math.Min(1f, _space.Way(here, to) + 0.06f / Cell);
                    float top = Math.Max(_space.Top(new Vec3(here.X + (to.X - here.X) * way, sky, here.Z + (to.Z - here.Z) * way)), _space.Top(new Vec3(to.X, sky, to.Z))) - Middle.Y;
                    if (top >= over[next] || top >= Height) continue;
                    over[next] = top;
                    Push(queue, top, next);
                }
            }
            while (queue.Count > 0)
            {
                (float high, int at) = Pop(queue);
                if (high > over[at]) continue;
                for (int k = 0; k < 4; k++)
                {
                    int x = at % Side + (k == 0 ? 1 : k == 1 ? -1 : 0), z = at / Side + (k == 2 ? 1 : k == 3 ? -1 : 0), next = z * Side + x;
                    if (x < 0 || z < 0 || x >= Side || z >= Side || _done[next] || over[next] <= high) continue;
                    Vec3 to = Centre(next, sky);
                    if (Vec3.DistanceXZ(to, Middle) > Limit) continue;
                    float top = Math.Max(high, _space.Top(to) - Middle.Y);
                    if (top >= over[next] || top >= Height) continue;
                    over[next] = top;
                    Push(queue, top, next);
                }
            }
            for (int i = 0; i < over.Length; i++)
                if (!_done[i] && (_open[i] < 0.5f || _far[i] >= Beyond)) _ceiling[i] = over[i] < Height ? Grained(over[i]) : Shut;
        }

        /// <summary>
        /// What the ground does not lead to is as shut as what lies before it, seen from the middle, or a blast would show through
        /// from the next room. Nearer than <paramref name="looked"/> it is known how high it is shut.
        /// </summary>
        private void Outward(float looked)
        {
            for (int ring = 1; ring < Side / 2; ring++)
                for (int i = 0; i < _far.Length; i++)
                {
                    int x = i % Side, z = i / Side, dx = x < Side / 2 ? Side / 2 - 1 - x : x - Side / 2, dz = z < Side / 2 ? Side / 2 - 1 - z : z - Side / 2;
                    if (Math.Max(dx, dz) != ring || _far[i] < Beyond) continue;
                    int inner = (z + (dz == ring ? z < Side / 2 ? 1 : -1 : 0)) * Side + x + (dx == ring ? x < Side / 2 ? 1 : -1 : 0);
                    _open[i] = _open[inner];
                    _floor[i] = _floor[inner];
                    if (_open[i] >= 0.5f || Vec3.DistanceXZ(Centre(i, 0f), Middle) > looked) _ceiling[i] = _ceiling[inner];
                }
            // A square before a wall has the number of that behind it: the drawing goes from one to the next by degrees, and it
            // would show through the foot of the wall.
            for (int i = 0; i < _far.Length; i++)
            {
                if (_open[i] < 0.5f) continue;
                for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int x = i % Side + dx, z = i / Side + dz, k = z * Side + x;
                        if (x >= 0 && z >= 0 && x < Side && z < Side && _open[k] < 0.5f) _ceiling[i] = Math.Max(_ceiling[i], _ceiling[k]);
                    }
            }
        }

        private static void Push(List<(float Far, int At)> heap, float far, int at)
        {
            heap.Add((far, at));
            int i = heap.Count - 1;
            while (i > 0 && heap[(i - 1) / 2].Far > heap[i].Far)
            {
                (heap[i], heap[(i - 1) / 2]) = (heap[(i - 1) / 2], heap[i]);
                i = (i - 1) / 2;
            }
        }

        private static (float Far, int At) Pop(List<(float Far, int At)> heap)
        {
            (float Far, int At) top = heap[0];
            heap[0] = heap[heap.Count - 1];
            heap.RemoveAt(heap.Count - 1);
            int i = 0;
            while (true)
            {
                int least = i, l = i * 2 + 1;
                if (l < heap.Count && heap[l].Far < heap[least].Far) least = l;
                if (l + 1 < heap.Count && heap[l + 1].Far < heap[least].Far) least = l + 1;
                if (least == i) return top;
                (heap[i], heap[least]) = (heap[least], heap[i]);
                i = least;
            }
        }

        private static float Grained(float metres) => (float)Math.Round(metres * Grain) / Grain;

        // ------------------------------------------------------------------ what is in it

        /// <summary>
        /// How thick the smoke is at a point once it has spread <paramref name="reach"/> metres: 1 in the middle of it, thinning over
        /// the last metre or two to its edge, 0 outside. The cloud is drawn as thick, but for its billows (AfterfallCloudAt), and they have no say over whom one sees.
        /// </summary>
        public float Thick(Vec3 p, float reach)
        {
            float x = (p.X - Middle.X) / Cell + Side / 2 - 0.5f, z = (p.Z - Middle.Z) / Cell + Side / 2 - 0.5f;
            int xi = (int)Math.Floor(x), zi = (int)Math.Floor(z);
            if (xi < 0 || zi < 0 || xi >= Side - 1 || zi >= Side - 1) return 0f;
            Spread(reach + 1f);
            float fx = x - xi, fz = z - zi, front = reach + Rim;
            int i = zi * Side + xi;
            float far = Mix(_far, i, fx, fz), side = (front - far) / (0.5f + front * 0.28f);
            if (side <= 0f) return 0f;
            float floor = Mix(_floor, i, fx, fz), up = p.Y - Middle.Y - floor;
            if (up < -0.4f) return 0f;
            float dome = Dome(Height, far, reach), room = Mix(_ceiling, i, fx, fz) - floor;
            float above = dome < room ? (dome - up) / (0.35f + dome * 0.42f) : (room - up) * 20f;
            float shape = Math.Min(side, above);
            if (shape <= 0f) return 0f;
            float open = Math.Max(0f, Math.Min(1f, (Mix(_open, i, fx, fz) - 0.42f) / 0.16f));
            return Math.Min(1f, shape * 1.75f) * open * open * (3f - 2f * open);
        }

        /// <summary>Whether a point lies in the smoke once it has spread <paramref name="reach"/> metres.</summary>
        public bool Holds(Vec3 p, float reach) => Thick(p, reach) >= InIt;

        private static float Mix(float[] of, int i, float fx, float fz)
        {
            float a = of[i] + (of[i + 1] - of[i]) * fx, b = of[i + Side] + (of[i + Side + 1] - of[i + Side]) * fx;
            return a + (b - a) * fz;
        }

        /// <summary>
        /// Whether so much smoke lies on the line from <paramref name="a"/> to <paramref name="b"/> that nothing is seen along it.
        /// <paramref name="thickness"/> is 1 while it pours and falls as it thins out: then it takes a longer way through it.
        /// </summary>
        public bool Hides(Vec3 a, Vec3 b, float reach, float thickness = 1f) => Metres(a, b, reach, thickness, HidesAfter) >= HidesAfter;

        /// <summary>How much thick smoke lies on the line from <paramref name="a"/> to <paramref name="b"/> (m), counted no further than <paramref name="enough"/>.</summary>
        public float Metres(Vec3 a, Vec3 b, float reach, float thickness, float enough)
        {
            float length = Vec3.Distance(a, b);
            if (length < 1e-3f || thickness <= 0f) return 0f;
            // Only the stretch that passes over the cloud.
            Vec3 way = (b - a) * (1f / length);
            float wide = reach + Rim, flat = way.X * way.X + way.Z * way.Z, along = flat < 1e-6f ? 0f : ((Middle.X - a.X) * way.X + (Middle.Z - a.Z) * way.Z) / flat;
            float dx = a.X + way.X * along - Middle.X, dz = a.Z + way.Z * along - Middle.Z, aside = dx * dx + dz * dz;
            if (aside > wide * wide) return 0f;
            float half = flat < 1e-6f ? length : (float)Math.Sqrt((wide * wide - aside) / flat);
            const float step = 0.25f;
            float smoke = 0f;
            for (float t = Math.Max(0f, along - half) + step * 0.5f, end = Math.Min(length, along + half); t < end; t += step)
            {
                smoke += Thick(a + way * t, reach) * step * thickness;
                if (smoke >= enough) return smoke;
            }
            return smoke;
        }

        // ------------------------------------------------------------------ keeping it

        /// <summary>
        /// The whole of it as text, for a save: a game that is loaded must not ask the walls again, which may not stand yet or have
        /// another door open by then. Null for one that was worked out before they stood.
        /// </summary>
        public string Keep()
        {
            if (!Settled || _blast) return null;
            Spread(Never);
            var bytes = new byte[_far.Length * 8];
            for (int i = 0; i < _far.Length; i++)
            {
                Put(bytes, i * 8, _far[i] * Grain);
                Put(bytes, i * 8 + 2, _open[i] * OpenGrain);
                Put(bytes, i * 8 + 4, _floor[i] * Grain);
                Put(bytes, i * 8 + 6, _ceiling[i] * Grain);
            }
            return Convert.ToBase64String(bytes);
        }

        /// <summary>One that was kept (<see cref="Keep"/>), or null when the text is none.</summary>
        public static SmokeField Kept(Vec3 middle, float radius, float height, string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length != (Side * Side * 8 + 2) / 3 * 4) return null;
            byte[] bytes;
            try
            {
                bytes = Convert.FromBase64String(text);
            }
            catch (FormatException)
            {
                return null;
            }
            if (bytes.Length != Side * Side * 8) return null;
            return new SmokeField(middle, radius, height, bytes);
        }

        private SmokeField(Vec3 middle, float radius, float height, byte[] bytes)
        {
            Middle = middle;
            Radius = Math.Min(radius, Farthest);
            Height = height;
            for (int i = 0; i < _far.Length; i++)
            {
                _far[i] = Get(bytes, i * 8) / Grain;
                _open[i] = Get(bytes, i * 8 + 2) / OpenGrain;
                _floor[i] = Get(bytes, i * 8 + 4) / Grain;
                _ceiling[i] = Get(bytes, i * 8 + 6) / Grain;
                if (_open[i] >= 0.5f && _far[i] <= Radius) Reached++;
                Bounded |= _open[i] < 0.5f || _ceiling[i] - _floor[i] < Height - 0.05f;
            }
            const int source = Side / 2 * Side + Side / 2;
            if (_ceiling[source] - _floor[source] < Height - 0.05f) Overhead = _ceiling[source];
            Known = Never;
            Settled = true;
            Version = 1;
        }

        private static void Put(byte[] to, int at, float value)
        {
            var v = (short)Math.Max(short.MinValue, Math.Min(short.MaxValue, Math.Round(value)));
            to[at] = (byte)v;
            to[at + 1] = (byte)(v >> 8);
        }

        private static float Get(byte[] from, int at) => (short)(from[at] | (from[at + 1] << 8));
    }
}
