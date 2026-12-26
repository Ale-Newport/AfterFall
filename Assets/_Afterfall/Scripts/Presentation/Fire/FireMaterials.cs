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

        /// <summary>The noise all flames are made of is there for the shaders after this.</summary>
        internal static void NeedNoise()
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
            Publish(0.35f, 0f);
        }

        public static Material Flames => _flames != null ? _flames : _flames = Load("Flames");

        internal static Material Load(string shader)
        {
            NeedNoise();
            return new Material(Resources.Load<Shader>(shader)) { name = shader };
        }

        /// <summary>
        /// Tells the shaders how the picture is exposed now: the eye opens up after dark, and a flame that stands out by day
        /// would be a white blot then. The picture of the night is drained of colour as well, which a fire must not be: it is
        /// given beforehand what it will lose.
        /// </summary>
        public static void Publish(float exposure, float saturation)
        {
            Brightness = 0.8f * Mathf.Pow(2f, (0.35f - exposure) * 1.5f);
            float richer = Mathf.Clamp(1f / (1f + saturation * 0.01f), 1f, 1.5f);
            Shader.SetGlobalVector(LookId, new Vector4(Brightness, HasDepth ? 1f : 0f, richer, 0f));
            if (Mathf.Abs(richer - _richer) < 0.01f) return;
            _richer = richer;
            Color warm = Firelight.linear;
            float grey = warm.r * 0.2126f + warm.g * 0.7152f + warm.b * 0.0722f;
            // As AfterfallFireHue does it.
            warm = new Color(grey + (warm.r - grey) * richer, Mathf.Max(0f, grey + (warm.g - grey) * richer) * (1f + 0.6f * (richer - 1f)), Mathf.Max(0f, grey + (warm.b - grey) * richer));
            Warm = (warm / warm.maxColorComponent).gamma;
        }

        private static readonly Color Firelight = new Color(1f, 0.62f, 0.3f);

        private static float _richer = 1f;

        /// <summary>What the light of a fire looks like on what stands round it, for this hour's grading.</summary>
        public static Color Warm { get; private set; } = Firelight;

        /// <summary>What everything that glows is multiplied by at this hour: 0.8 at noon, less than half of that at night.</summary>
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
