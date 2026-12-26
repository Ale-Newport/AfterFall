using System.Threading.Tasks;
using UnityEngine;
#if AFTERFALL_URP
using UnityEngine.Rendering.Universal;
#endif

namespace Afterfall.Presentation
{
    /// <summary>What all fire and smoke shares: one material for each shader and the cube of noise they are made of.</summary>
    internal static class FireMaterials
    {
        private static readonly int NoiseId = Shader.PropertyToID("_AfterfallCloudNoise"), LookId = Shader.PropertyToID("_AfterfallFireLook");

        private static Task<byte[]> _making;
        private static Texture3D _noise;
        private static Material _flames;

        /// <summary>Begins to make the noise away from the main thread; whoever needs it first waits for the rest of it.</summary>
        public static void Prepare()
        {
            if (_noise == null && _making == null) _making = Task.Run(CloudNoise.Build);
        }

        private static void NeedNoise()
        {
            if (_noise != null) return;
            Prepare();
            _noise = new Texture3D(CloudNoise.Size, CloudNoise.Size, CloudNoise.Size, TextureFormat.RGBA32, true)
            {
                name = "Cloud noise", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.DontUnloadUnusedAsset
            };
            _noise.SetPixelData(_making.Result, 0);
            _noise.Apply(true, true);
            _making = null;
            Shader.SetGlobalTexture(NoiseId, _noise);
            Publish(0.35f);
        }

        public static Material Flames => _flames != null ? _flames : _flames = Load("Flames");

        internal static Material Load(string shader)
        {
            NeedNoise();
            return new Material(Resources.Load<Shader>(shader)) { name = shader };
        }

        /// <summary>
        /// Tells the shaders how the picture is exposed now: the eye opens up after dark, and a flame that stands out by day
        /// would be a white blot then.
        /// </summary>
        public static void Publish(float exposure)
        {
            Brightness = 0.8f * Mathf.Pow(2f, (0.35f - exposure) * 1.15f);
            Shader.SetGlobalVector(LookId, new Vector4(Brightness, HasDepth ? 1f : 0f, 0f, 0f));
        }

        /// <summary>What everything that glows is multiplied by at this hour: 0.8 at noon, about half of that at night.</summary>
        public static float Brightness { get; private set; } = 0.8f;

        /// <summary>Whether what has been drawn so far can be asked for its distance.</summary>
        public static bool HasDepth
        {
            get
            {
#if AFTERFALL_URP
                return UniversalRenderPipeline.asset != null && UniversalRenderPipeline.asset.supportsCameraDepthTexture;
#else
                return false;
#endif
            }
        }
    }
}
