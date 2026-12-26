using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The shared material of the street trees' crowns (Afterfall/Foliage) with the sheet of leaf sprays that cuts them out.
    /// Like the surfaces, the sheet is painted on a worker thread from launch on and uploaded while a game loads.
    /// </summary>
    public static class LeafMaterial
    {
        private static readonly Dictionary<float, Material> Cache = new Dictionary<float, Material>();
        private static Texture2D _sheet;
        private static Task<byte[][]> _painting;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Begin()
        {
            if (_sheet == null && _painting == null) _painting = Task.Run(LeafAtlas.Generate);
        }

        internal static Task FinishWarmup() => _painting ?? Task.CompletedTask;

        /// <summary>The painted levels while they are still in main memory (null once the sheet is on the graphics card).</summary>
        internal static Task<byte[][]> Painting
        {
            get
            {
                Begin();
                return _painting;
            }
        }

        /// <summary>The material for crowns that sway with <paramref name="wind"/>, the strength their trunk has too.</summary>
        public static Material Get(float wind)
        {
            if (Cache.TryGetValue(wind, out Material m) && m != null) return m;
            var asset = Resources.Load<Material>("Materials/AfterfallFoliage");
            if (asset == null)
            {
                Debug.LogWarning("[Afterfall] Material asset Resources/Materials/AfterfallFoliage missing; crowns use the plain foliage surface.");
                return Cache[wind] = MaterialLibrary.Surface(Surface.Foliage, Color.white, wind: wind, doubleSided: true);
            }
            m = new Material(asset) { name = "Leaves " + wind.ToString("0.##"), enableInstancing = true };
            m.SetTexture("_BaseMap", Sheet());
            m.SetFloat("_WindStrength", wind);
            m.SetFloat("_Cutoff", LeafAtlas.Cutoff);
            return Cache[wind] = m;
        }

        /// <summary>The sheet itself (tone, slope, cover), for the trees of the forest too.</summary>
        internal static Texture2D Sheet()
        {
            if (_sheet != null) return _sheet;
            byte[][] levels;
            try
            {
                levels = _painting?.Result ?? LeafAtlas.Generate();
            }
            catch (AggregateException e)
            {
                Debug.LogWarning("[Afterfall] Painting the leaves in the background failed, painting them now: " + e.InnerException?.Message);
                levels = LeafAtlas.Generate();
            }
            _painting = null;
            _sheet = new Texture2D(LeafAtlas.Size, LeafAtlas.High, TextureFormat.RGBA32, levels.Length, true)
            {
                name = "Leaf sprays", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 2
            };
            for (int i = 0; i < levels.Length; i++) _sheet.SetPixelData(levels[i], i);
            _sheet.Apply(false, true);
            return _sheet;
        }
    }
}
