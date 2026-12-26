using System.Collections.Generic;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The glow of the coast's cities on the night sky (<see cref="SkyGlow"/>), for the sky and the air of AfterfallAir.hlsl. Every part of a
    /// city counts with the mains it has, so the sky goes dark district by district. A few sources are worked out each frame.
    /// </summary>
    internal sealed class CitySkyGlow
    {
        private const int EveryFrame = 14;

        private static readonly int GlowId = Shader.PropertyToID("_AfterfallSkyGlow"), LightId = Shader.PropertyToID("_AfterfallSkyGlowLight"), MoreId = Shader.PropertyToID("_AfterfallSkyGlowMore");

        /// <summary>How much brighter than the clear air beside it a cloud over the city is.</summary>
        private const float Clouds = 2f;

        private static Texture2D _picture;

        private readonly List<GlowSource> _sources;
        private readonly SkyGlow _making = new SkyGlow();
        private readonly float[] _low = new float[SkyGlow.Sides], _high = new float[SkyGlow.Sides], _toLow = new float[SkyGlow.Sides], _toHigh = new float[SkyGlow.Sides], _power;
        private readonly ushort[] _texels = new ushort[SkyGlow.Sides * 4];
        private int _at = -1;
        private bool _first = true;

        internal CitySkyGlow(WorldLayout layout)
        {
            _sources = layout.Chunks is BasinWorld basin ? basin.GlowSources() : new List<GlowSource>();
            _power = new float[_sources.Count];
        }

        /// <summary>The glow over one's head, and the share of the coast's light that still shines.</summary>
        internal float Overhead { get; private set; }
        internal float Share { get; private set; } = 1f;

        /// <summary>The strongest glow over the land on any side, for the tour.</summary>
        internal float Strongest { get; private set; }

        internal static void Clear() => Shader.SetGlobalVector(LightId, Vector4.zero);

        /// <summary>The glow right over the land that way (linear), as AfterfallSkyGlowAt has it there.</summary>
        internal Color Horizon(Vector3 way)
        {
            if (Overhead + Strongest <= 0.0005f) return Color.clear;
            float side = Mathf.Repeat(Mathf.Atan2(way.z, way.x) / (2f * Mathf.PI) * SkyGlow.Sides - 0.5f, SkyGlow.Sides), next = side - Mathf.Floor(side);
            int a = (int)side % SkyGlow.Sides, b = (a + 1) % SkyGlow.Sides;
            return CityNight.SkyColour * (CityLights.Night * (Mathf.Lerp(_low[a], _low[b], next) * 1.9f + Mathf.Lerp(_high[a], _high[b], next) * 0.63f));
        }

        internal void Update(Vector3 world, float cloud, float rain, float storm, float dt)
        {
            float night = CityLights.Night;
            if (_sources.Count == 0 || CityLights.Grid <= 0f || night <= 0f || !CityNight.Shown)
            {
                _at = -1;
                _first = true;
                Overhead = Strongest = 0f;
                Clear();
                return;
            }
            // All of it at once at nightfall or after a journey through time, then in steps.
            do Step(world, cloud, rain, storm);
            while (_first && _at > 0);
            bool jump = _first;
            _first = false;
            float follow = jump ? 1f : 1f - Mathf.Exp(-dt * 2.2f), over = 0f, most = 0f;
            for (int i = 0; i < SkyGlow.Sides; i++)
            {
                _low[i] += (_toLow[i] - _low[i]) * follow;
                _high[i] += (_toHigh[i] - _high[i]) * follow;
                over += _high[i];
                most = Mathf.Max(most, _low[i]);
                _texels[i * 4] = Mathf.FloatToHalf(_low[i]);
                _texels[i * 4 + 1] = Mathf.FloatToHalf(_high[i]);
            }
            Overhead = over / SkyGlow.Sides;
            Strongest = most;
            if (_picture == null) _picture = new Texture2D(SkyGlow.Sides, 1, TextureFormat.RGBAHalf, false, true) { name = "City glow", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            _picture.SetPixelData(_texels, 0);
            _picture.Apply(false);
            Shader.SetGlobalTexture(GlowId, _picture);
            Color light = CityNight.SkyColour * night;
            Shader.SetGlobalVector(LightId, new Vector4(light.r, light.g, light.b, most + over > 0.0005f ? 1f : 0f));
            Shader.SetGlobalVector(MoreId, new Vector4(Overhead, Clouds, 0f, 0f));
        }

        private void Step(Vector3 world, float cloud, float rain, float storm)
        {
            if (_at <= 0)
            {
                _at = 0;
                _making.Begin(world.x, world.z, cloud, rain, storm);
            }
            for (int n = 0; n < EveryFrame && _at < _sources.Count; n++, _at++)
            {
                GlowSource s = _sources[_at];
                _power[_at] = CityLights.Power(new Vector3(s.X, 0f, s.Z));
                _making.Add(s, _power[_at]);
            }
            if (_at < _sources.Count) return;
            _at = 0;
            _making.Finish();
            _making.Low.CopyTo(_toLow, 0);
            _making.High.CopyTo(_toHigh, 0);
            Share = SkyGlow.Share(_sources, _power);
        }
    }
}
