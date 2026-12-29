using System.Collections.Generic;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>A light besides the lamps that wet ground mirrors: a traffic signal, a burning house. World coordinates; its owner moves it.</summary>
    internal sealed class Glint
    {
        public Vector3 World;

        /// <summary>Linear colour times candela; black while it is out.</summary>
        public Color Light;

        /// <summary>The way it shines, zero for all of them: nobody sees the streak of a signal that is turned away.</summary>
        public Vector3 Facing;

        /// <summary>How much of it shows from the camera past the buildings, 0 to 1.</summary>
        internal float Seen;
    }

    /// <summary>
    /// The lamps, shop fronts, signals and fires that wet ground mirrors as long streaks (AfterfallWetStreaks): the strongest of those in
    /// the picture, seen past the buildings and the tall vehicles of the street (<see cref="TallVehicles"/>). The last ones fade before
    /// others take their place. None by day, on dry ground or on the lowest quality.
    /// </summary>
    internal sealed class WetMirrors
    {
        internal const int Most = MirrorSides.Most; // AF_MIRRORS

        private const float Farthest = 170f, Look = 0.25f, Turn = 0.05f;

        private static readonly int CountId = Shader.PropertyToID("_AfterfallMirrorCount"), AtId = Shader.PropertyToID("_AfterfallMirrorAt"),
            AlongId = Shader.PropertyToID("_AfterfallMirrorAlong"), LightId = Shader.PropertyToID("_AfterfallMirrorLight"),
            SidesId = Shader.PropertyToID("_AfterfallMirrorSides");

        // Signals and burning houses. Whoever puts one in takes it out again: a crossing may do so before the city's night begins.
        internal static readonly List<Glint> Others = new List<Glint>();

        // By LampKind: what it shines with, a lamp in candela, as a mirror a street away sees it, the windows and the sign of a shop as a
        // surface (WetStreak); half its length (a shop's lamp knows that of its windows) and half its height, none for a lamp; and how much
        // it counts in the choice, in candela.
        private static readonly float[] Shines = { 34f, WetStreak.WindowLight, 5f, WetStreak.SignLight }, Half = { 0f, 0f, 0f, WetStreak.SignHalf },
            Tall = { 0f, WetStreak.WindowTall, 0f, WetStreak.SignTall }, Worth = { 34f, 8f, 5f, 8f };

        private struct Near
        {
            public Vector3 World, Along;
            public Color Light;
            public float Tall, Worth, Score;
        }

        private readonly StreetField _streets;
        private readonly List<Near> _near = new List<Near>(256);
        private readonly Near[] _best = new Near[Most + 1];
        private readonly Vector4[] _at = new Vector4[Most], _along = new Vector4[Most], _light = new Vector4[Most], _sides = new Vector4[MirrorSides.Sides / 2];
        private readonly MirrorSides _where = new MirrorSides();
        private readonly StreakShade.Box[] _tall = new StreakShade.Box[TallVehicles.Most];
        private int _standing;
        private Vector3 _origin;
        private float _wait, _choose;

        internal WetMirrors(StreetField streets)
        {
            _streets = streets;
        }

        /// <summary>Lights in the mirror now, for the tour.</summary>
        internal int Shown { get; private set; }

        internal static void Clear() => Shader.SetGlobalFloat(CountId, 0f);

        internal void Update(Vector3 eye, Camera view, float film, float dt)
        {
            int level = QualitySettings.GetQualityLevel(), most = level <= 0 ? 0 : level == 1 ? 12 : level == 2 ? 14 : 24;
            if (film <= 0.002f || CityLights.Night <= 0f || most == 0 || !CityNight.Shown || !CityNight.WetShown)
            {
                if (Shown > 0) Clear();
                Shown = 0;
                _wait = _choose = 0f;
                return;
            }
            _wait -= dt;
            if (_wait <= 0f)
            {
                _wait = Look;
                Gather(eye);
            }
            // At once when the world has moved under the camera (the basin's floating origin).
            _choose -= dt;
            if (_choose <= 0f || _origin != Conversions.Origin)
            {
                _choose = Turn;
                _origin = Conversions.Origin;
                Choose(eye.ToWorld(), view, most);
            }
            if (Shown == 0)
            {
                Clear();
                return;
            }
            Sides(eye);
            Shader.SetGlobalFloat(CountId, Shown);
            Shader.SetGlobalVectorArray(AtId, _at);
            Shader.SetGlobalVectorArray(AlongId, _along);
            Shader.SetGlobalVectorArray(LightId, _light);
        }

        // Which of them each side of the camera shows, every frame: the camera moves on while the choice stands.
        private void Sides(Vector3 eye)
        {
            _where.Clear();
            for (int i = 0; i < Shown; i++) _where.Add(_at[i].x - eye.x, _at[i].z - eye.z, _along[i].x, _along[i].z);
            float[] bits = _where.Lights;
            for (int s = 0; s < _sides.Length; s++) _sides[s] = new Vector4(bits[s * 4], bits[s * 4 + 1], bits[s * 4 + 2], bits[s * 4 + 3]);
            Shader.SetGlobalVectorArray(SidesId, _sides);
        }

        // The lamps near enough that burn and can be seen from here.
        private void Gather(Vector3 eye)
        {
            const float chunk = WorldLayout.ChunkSize;
            _near.Clear();
            Vector3 world = eye.ToWorld();
            _standing = TallVehicles.Around(eye, _tall);
            // Signals and fires stand behind the buildings like the lamps.
            foreach (Glint g in Others)
                if (g.Light.maxColorComponent > 0.01f) g.Seen = Mathf.MoveTowards(g.Seen, _streets.Sees(world, g.World + g.Facing * 0.8f) ? Past(world, g.World) : 0f, 0.34f);
            foreach (LampField field in LampField.Loaded)
            {
                if (field.Lamps == null) continue;
                Vector3 corner = field.transform.position, from = eye - corner;
                if (from.x < -Farthest || from.z < -Farthest || from.x > chunk + Farthest || from.z > chunk + Farthest) continue;
                float[] seen = field.Seen;
                for (int n = 0; n < field.Lamps.Length; n++)
                {
                    StreetLamp lamp = field.Lamps[n];
                    float dx = lamp.Position.x - from.x, dz = lamp.Position.z - from.z;
                    if (dx * dx + dz * dz > Farthest * Farthest) continue;
                    float strength = CityLights.LampStrength(lamp.Code);
                    if (strength <= 0f) continue;
                    Vector3 at = corner.ToWorld() + lamp.Position;
                    int kind = (int)lamp.Kind;
                    // Its lamp hangs 2.3 m behind the glass, 2.95 m up.
                    if (lamp.Kind == LampKind.Shop) at += lamp.Towards * 2.3f - Vector3.up * (2.95f - WetStreak.WindowMiddle);
                    Vector3 along = Vector3.Cross(Vector3.up, lamp.Towards) * (lamp.Kind == LampKind.Shop ? lamp.Half : Half[kind]);
                    // A lamp comes out from behind a corner within a moment, not at once.
                    seen[n] = Mathf.MoveTowards(seen[n], _streets.Sees(world, at + lamp.Towards * 0.8f) ? Past(world, at, along) : 0f, 0.34f);
                    strength *= seen[n] * CityLights.Power(at);
                    if (strength <= 0.001f) continue;
                    Color colour = lamp.Colour.linear;
                    _near.Add(new Near
                    {
                        World = at, Along = along, Tall = Tall[kind],
                        Light = colour * (strength * Shines[kind]), Worth = colour.maxColorComponent * strength * Worth[kind]
                    });
                }
            }
        }

        // How much of its streak the tall vehicles leave over; of a front that of its middle and of its two halves.
        private float Past(Vector3 eye, Vector3 at, Vector3 along = default)
        {
            if (_standing == 0) return 1f;
            float middle = StreakShade.Left(eye.x, eye.y, eye.z, at.x, at.y, at.z, _tall, _standing);
            if (along == Vector3.zero) return middle;
            Vector3 a = at - along * 0.7f, b = at + along * 0.7f;
            return (middle + StreakShade.Left(eye.x, eye.y, eye.z, a.x, a.y, a.z, _tall, _standing) + StreakShade.Left(eye.x, eye.y, eye.z, b.x, b.y, b.z, _tall, _standing)) / 3f;
        }

        private void Choose(Vector3 eye, Camera view, int most)
        {
            for (int i = 0; i <= most; i++) _best[i].Score = 0f;
            // What stands beside or behind the camera shows in no mirror before it.
            Vector3 ahead = view.transform.forward;
            float half = Mathf.Atan(Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad) * view.aspect), edge = Mathf.Cos(Mathf.Min(half + 0.22f, 3f)), whole = Mathf.Cos(half);
            var level = new Vector2(ahead.x, ahead.z);
            bool down = level.sqrMagnitude < 0.12f; // from above every side is in the picture
            level.Normalize();
            foreach (Near n in _near) Offer(n, eye, level, down, edge, whole, most);
            foreach (Glint g in Others)
            {
                if (g.Light.maxColorComponent <= 0.01f) continue;
                float shown = g.Seen * (g.Facing == Vector3.zero ? 1f : Mathf.Clamp01(Vector3.Dot(g.Facing, (eye - g.World).normalized) * 3f));
                if (shown > 0f) Offer(new Near { World = g.World, Light = g.Light * shown, Worth = g.Light.maxColorComponent * shown }, eye, level, down, edge, whole, most);
            }
            float last = _best[most].Score, night = CityLights.Night;
            int count = 0;
            for (; count < most && _best[count].Score > 0f; count++)
            {
                Near n = _best[count];
                float weight = night * Mathf.Clamp01((n.Score - last) / Mathf.Max(1e-6f, n.Score * 0.35f));
                _at[count] = n.World.FromWorld();
                // Above zero for a front, and how much of it burns and shows.
                _along[count] = new Vector4(n.Along.x, n.Tall, n.Along.z, n.Tall > 0f ? Mathf.Clamp(n.Worth * weight * 0.25f, 0.001f, 1f) : 0f);
                _light[count] = n.Light * weight;
            }
            Shown = count;
        }

        private void Offer(Near n, Vector3 eye, Vector2 level, bool down, float edge, float whole, int most)
        {
            var way = new Vector2(n.World.x - eye.x, n.World.z - eye.z);
            float d2 = way.sqrMagnitude;
            if (!down && d2 > 16f)
            {
                float side = Mathf.InverseLerp(edge, whole, Vector2.Dot(way, level) / Mathf.Sqrt(d2));
                if (side <= 0f) return;
                n.Light *= side;
                n.Worth *= side;
            }
            // Farther off a streak is as bright but smaller.
            n.Score = n.Worth / (60f + d2) * Mathf.Clamp01((Farthest * Farthest - d2) / (0.4f * Farthest * Farthest));
            if (n.Score <= _best[most].Score) return;
            int at = most;
            for (; at > 0 && _best[at - 1].Score < n.Score; at--) _best[at] = _best[at - 1];
            _best[at] = n;
        }
    }
}
