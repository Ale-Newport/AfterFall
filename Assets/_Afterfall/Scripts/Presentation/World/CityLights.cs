using System;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The city after dark: how far night has fallen, the share of homes with a lamp lit, and where the mains
    /// are on. The facade shader, the street lamps, the signs and the traffic signals all follow these values.
    /// Presentation only: nothing here is saved or simulated.
    /// </summary>
    public static class CityLights
    {
        private static readonly int CityId = Shader.PropertyToID("_AfterfallCity"), MainsId = Shader.PropertyToID("_AfterfallMains"),
            MainsAreaId = Shader.PropertyToID("_AfterfallMainsArea");

        private static readonly Func<Vector3, float> Always = _ => 1f;

        /// <summary>
        /// The mains power (0 to 1) at a place in world coordinates. Set it to switch parts of the city off: their
        /// windows, lamps, signs and signals go dark within a second. The game sets it from the fall (GameSession.MainsAt).
        /// Null restores the default, on everywhere.
        /// </summary>
        public static Func<Vector3, float> PowerAt
        {
            get => _powerAt;
            set => _powerAt = value ?? Always;
        }

        private static Func<Vector3, float> _powerAt = Always;

        /// <summary>The city's supply as a whole: 0 in a world whose city nobody runs any more.</summary>
        public static float Grid { get; set; } = 1f;

        /// <summary>The mains at a place (world coordinates), 0 to 1.</summary>
        public static float Power(Vector3 world) => Grid * Mathf.Clamp01(_powerAt(world));

        /// <summary>How far night has fallen for the city's lamps, 0 to 1 (a black storm brings some of it by day).</summary>
        public static float Night { get; private set; }

        // Homes with a lamp lit through the night (hour, share).
        private static readonly Vector2[] HomesLit =
        {
            new Vector2(0f, 0.16f), new Vector2(1.5f, 0.09f), new Vector2(3f, 0.06f), new Vector2(5f, 0.09f), new Vector2(6.5f, 0.24f),
            new Vector2(8.5f, 0.12f), new Vector2(15f, 0.16f), new Vector2(17.5f, 0.38f), new Vector2(19.5f, 0.46f), new Vector2(22f, 0.4f),
            new Vector2(23.2f, 0.24f), new Vector2(24f, 0.16f)
        };

        /// <summary>Tells every city material the hour. Called with the sky, so the gallery and the game agree.</summary>
        public static void Publish(float elevation, float timeOfDay01, float storm)
        {
            float hour = _hour = Mathf.Repeat(timeOfDay01, 1f) * 24f;
            float dusk = Mathf.InverseLerp(2.5f, -4.5f, elevation);
            Night = Mathf.Max(dusk * dusk * (3f - 2f * dusk), Mathf.InverseLerp(0.6f, 1f, storm) * 0.7f);
            float homes = HomesLit[0].y;
            for (int i = 1; i < HomesLit.Length; i++)
                if (hour >= HomesLit[i - 1].x) homes = Mathf.Lerp(HomesLit[i - 1].y, HomesLit[i].y, Mathf.InverseLerp(HomesLit[i - 1].x, HomesLit[i].x, hour));
            _homes = homes;
            Shader.SetGlobalVector(CityId, new Vector4(Night, hour, Grid, homes));
            if (_map == null) Shader.SetGlobalTexture(MainsId, Texture2D.whiteTexture);
        }

        // ------------------------------------------------------------ lamps

        // A lamp's code is its vertex alpha, read alike here and in AfterfallMains.hlsl (AfterfallLampLight).

        /// <summary>A lamp that has failed.</summary>
        public const float Dead = 0f;

        /// <summary>A sign that goes off late in the evening, and one that goes off when the shops shut.</summary>
        public const float Evening = 0.5f, ShopHours = 0.6f;

        /// <summary>The same for a shop's sign and the lamps inside: they stay on low when it has shut (<see cref="AfterHours"/>).</summary>
        internal const float EveningShop = 0.46f, DayShop = 0.64f;

        /// <summary>What is left of a shop's light after it has shut.</summary>
        internal const float AfterHours = WindowLamps.AfterHours;

        private static float _hour = 12f, _homes = 0.12f;

        /// <summary>The hour the lamps go by, 0 to 24.</summary>
        internal static float Hour => _hour;

        /// <summary>The share of homes that have a lamp lit at this hour (<see cref="WindowLamps"/>).</summary>
        internal static float Homes => _homes;

        /// <summary>The code of a street lamp: a few are dead, a few fail and stutter, the rest differ a little.</summary>
        internal static float StreetLampCode(float roll, float spread) => roll < 0.07f ? Dead : roll < 0.1f ? 0.3f + 0.06f * spread : 0.8f + 0.2f * spread;

        /// <summary>How strongly a lamp burns at this hour, 0 to 1. A failing lamp counts as out: only the shader makes it stutter.</summary>
        internal static float LampStrength(float code)
        {
            if (code < 0.45f) return 0f;
            if (code < 0.65f) return _hour > 12f && _hour < (code < 0.55f ? WindowLamps.LateShut : WindowLamps.Shut) ? 0.9f : code < 0.48f || code > 0.62f ? AfterHours : 0f;
            return code;
        }

        private static Material _streetGlow, _carGlow, _lamp, _carLamp;

        /// <summary>The city's lit lenses and signs: painted by day, their own light by night while the mains are on.</summary>
        public static Material Lamp => _lamp != null ? _lamp : _lamp = MaterialLibrary.City(Art.Surface.Plain, CityLook.Lamp, new Color(3.2f, 3.2f, 3.2f));

        /// <summary>A car's lamps, which need no mains.</summary>
        public static Material CarLamp => _carLamp != null ? _carLamp : _carLamp = MaterialLibrary.City(Art.Surface.Plain, CityLook.Lamp, new Color(3.6f, 3.6f, 3.6f), 0f);

        /// <summary>The halos and light pools of the city's lamps (MeshBuilder.Halo, MeshBuilder.LightPool).</summary>
        public static Material StreetGlow => _streetGlow != null ? _streetGlow : _streetGlow = Glow("city glow", 1f, Vector4.zero);

        /// <summary>The same for a passing car; its light on the road gives way to a real one near the camera (Headlamps).</summary>
        public static Material CarGlow => _carGlow != null ? _carGlow : _carGlow = Glow("car glow", 0f, new Vector4(TransitFleet.HeadlampStart, TransitFleet.HeadlampReach, 0f, 0f));

        /// <summary>Whether cars near the camera have real headlights; without them (the Low profile) the drawn ones do more of it up close. Never all: they lie over the road like a veil.</summary>
        internal static void RealHeadlights(bool real) =>
            CarGlow.SetVector("_Near", new Vector4(TransitFleet.HeadlampStart, TransitFleet.HeadlampReach, real ? 0.25f : 0.6f, 0f));

        private static Material Glow(string name, float mains, Vector4 near)
        {
            var m = new Material(Resources.Load<Shader>("CityGlow")) { name = name };
            m.SetFloat("_Mains", mains);
            m.SetVector("_Near", near);
            m.SetShaderPassEnabled(OnTheSea, false);
            return m;
        }

        private const string OnTheSea = "UniversalForward"; // the second pass of CityGlow.shader

        private static bool _sea;

        /// <summary>Whether the sea lies before the camera, so that the street lamps are drawn on it as well.</summary>
        internal static void Sea(bool near)
        {
            if (near == _sea) return;
            _sea = near;
            StreetGlow.SetShaderPassEnabled(OnTheSea, near);
        }

        // ------------------------------------------------------------ the mains, as a map for the shaders

        private const int Cells = 96;
        private const float CellMetres = 64f;

        private static Texture2D _map;
        private static byte[] _next, _shown;
        private static Vector2 _corner, _shownCorner;
        private static int _row = -1;

        /// <summary>
        /// Refreshes the map of the mains around a place, a few rows a frame, once somebody has set <see cref="PowerAt"/>.
        /// </summary>
        public static void UpdateMains(Vector3 world)
        {
            if (_powerAt == Always)
            {
                if (_row >= 0) Shader.SetGlobalVector(MainsAreaId, Vector4.zero);
                _row = -1;
                return;
            }
            if (_map == null)
            {
                _map = new Texture2D(Cells, Cells, TextureFormat.R8, false, true) { name = "Mains", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
                _next = new byte[Cells * Cells];
                _shown = new byte[Cells * Cells];
                Shader.SetGlobalTexture(MainsId, _map);
            }
            int rows = _row < 0 ? Cells : 2; // the first map at once
            for (; rows > 0; rows--)
            {
                if (_row <= 0)
                {
                    _row = 0;
                    _corner = new Vector2(Mathf.Floor(world.x / CellMetres) - Cells / 2, Mathf.Floor(world.z / CellMetres) - Cells / 2) * CellMetres;
                }
                for (int x = 0; x < Cells; x++)
                    _next[_row * Cells + x] = (byte)Mathf.RoundToInt(Mathf.Clamp01(_powerAt(new Vector3(_corner.x + (x + 0.5f) * CellMetres, world.y, _corner.y + (_row + 0.5f) * CellMetres))) * 255f);
                if (++_row < Cells) continue;
                _row = 0;
                _map.SetPixelData(_next, 0);
                _map.Apply(false);
                Array.Copy(_next, _shown, _next.Length);
                _shownCorner = _corner;
                Shader.SetGlobalVector(MainsAreaId, new Vector4(_corner.x, _corner.y, 1f / (Cells * CellMetres), 1f));
            }
        }

        /// <summary>The mains at a place as the shaders have them from that map (AfterfallMains): a lamp behind a window goes out with the pane before it.</summary>
        internal static float Shown(Vector3 world)
        {
            if (_row < 0) return Grid;
            float x = Mathf.Clamp((world.x - _shownCorner.x) / CellMetres - 0.5f, 0f, Cells - 1.001f), z = Mathf.Clamp((world.z - _shownCorner.y) / CellMetres - 0.5f, 0f, Cells - 1.001f);
            int i = (int)x, j = (int)z, at = j * Cells + i;
            float low = Mathf.Lerp(_shown[at], _shown[at + 1], x - i), high = Mathf.Lerp(_shown[at + Cells], _shown[at + Cells + 1], x - i);
            return Grid * Mathf.Lerp(low, high, z - j) / 255f;
        }

        /// <summary>Forgets a finished game's blackout.</summary>
        public static void Reset()
        {
            _powerAt = Always;
            Grid = 1f;
            _row = -1;
            Shader.SetGlobalVector(MainsAreaId, Vector4.zero);
        }
    }
}
