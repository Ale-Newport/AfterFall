using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The runtime half of the atmosphere, created next to the sun by <see cref="DayNightCycle.CreateLights"/>:
    /// the Afterfall/Sky skybox material, a realtime reflection probe that captures only the sky (so
    /// metal and water reflect the current sky instead of a fixed default), and a global volume that
    /// carries the time-of-day colour grade (exposure, white balance, saturation, contrast) on top
    /// of the scene's base grade. URP and Core RP types are reached by reflection so Presentation
    /// does not depend on the render pipeline assemblies (see <see cref="CameraSetup"/>).
    /// </summary>
    public sealed class SkyRig : MonoBehaviour
    {
        private const string VolumeTypeName = "UnityEngine.Rendering.Volume, Unity.RenderPipelines.Core.Runtime";
        private const string ProfileTypeName = "UnityEngine.Rendering.VolumeProfile, Unity.RenderPipelines.Core.Runtime";
        private const string ColorAdjustmentsTypeName = "UnityEngine.Rendering.Universal.ColorAdjustments, Unity.RenderPipelines.Universal.Runtime";
        private const string BloomTypeName = "UnityEngine.Rendering.Universal.Bloom, Unity.RenderPipelines.Universal.Runtime";
        private const string LiftGammaGainTypeName = "UnityEngine.Rendering.Universal.LiftGammaGain, Unity.RenderPipelines.Universal.Runtime";
        private const string WhiteBalanceTypeName = "UnityEngine.Rendering.Universal.WhiteBalance, Unity.RenderPipelines.Universal.Runtime";

        private static Material _sky;
        private static bool _skyLoaded;
        private static readonly int ZenithId = Shader.PropertyToID("_ZenithColor");
        private static readonly int HorizonId = Shader.PropertyToID("_HorizonColor");
        private static readonly int HorizonGlowId = Shader.PropertyToID("_HorizonGlowColor");
        private static readonly int SunHaloId = Shader.PropertyToID("_SunHaloColor");
        private static readonly int SunDiscId = Shader.PropertyToID("_SunDiscColor");
        private static readonly int SunDirectionId = Shader.PropertyToID("_SunDirection");
        private static readonly int MoonColorId = Shader.PropertyToID("_MoonColor");
        private static readonly int MoonDirectionId = Shader.PropertyToID("_MoonDirection");
        private static readonly int StarsId = Shader.PropertyToID("_StarIntensity");
        private static readonly int CloudLitId = Shader.PropertyToID("_CloudLitColor");
        private static readonly int CloudShadeId = Shader.PropertyToID("_CloudShadeColor");
        private static readonly int CloudCoverId = Shader.PropertyToID("_CloudCover");
        private static readonly int CloudDriftId = Shader.PropertyToID("_CloudDrift");

        /// <summary>Cloud cover (0–1) and drift speed multiplier pushed to the sky; set from the weather each frame.</summary>
        public static float CloudCover = 0.42f;

        public static float CloudDrift = 1f;

        /// <summary>How many stops the eye has opened in a dark room (or closed under bright lamps); see <see cref="RoomLighting"/>.</summary>
        public static float Adaptation;

        /// <summary>The player's own brightness setting; 1 leaves the picture as it is graded (<see cref="AppSettings.Brightness"/>).</summary>
        internal static float Brightness = 1f;

        /// <summary>How the picture is exposed now, in stops; what glows is drawn the dimmer for it (<see cref="FireMaterials"/>).</summary>
        public static float Exposure { get; private set; } = 0.35f;

        /// <summary>How much colour the picture is given (above 0) or loses (below) at this hour, as the grading has it: -100 to 100.</summary>
        public static float Saturation { get; private set; }

        /// <summary>
        /// How much firelight there is where the player looks from, 0 to 1. In the dark the eye sees hardly any colour, by a fire it
        /// does again, so the night's cold and grey grading gives way there (<see cref="FireLights"/> says so).
        /// </summary>
        public static float Firelight;

        /// <summary>The same for the lamps of a lit street (<see cref="CityNight"/>), which give back some of the colour.</summary>
        internal static float Lamplight;

        private ReflectionProbe _probe;
        private float _probeElevation = float.NaN, _probeCover, _probeGlow;
        private int _capture = -1;
        private ScriptableObject _gradeProfile;
        private Action<float> _exposure, _contrast, _saturation, _temperature, _bloomThreshold, _bloomScatter;
        private Action<Vector4> _gamma;

        /// <summary>The shared skybox material, or null when the sky shader is unavailable (then cameras clear to the fog colour).</summary>
        public static Material SkyMaterial
        {
            get
            {
                if (_skyLoaded) return _sky;
                _skyLoaded = true;
                Material asset = Resources.Load<Material>("Materials/AfterfallSky");
                if (asset != null && asset.shader != null && asset.shader.isSupported) _sky = new Material(asset) { name = "AfterfallSky (runtime)" };
                else Debug.LogWarning("[Afterfall] Sky material Resources/Materials/AfterfallSky is missing or unsupported; using a solid background.");
                return _sky;
            }
        }

        /// <summary>Adds the sky rig to the sun and creates its probe and grade volume under <paramref name="parent"/>.</summary>
        public static SkyRig Create(Transform parent, Light sun)
        {
            SkyRig rig = sun.gameObject.AddComponent<SkyRig>();
            rig.CreateProbe(parent);
            rig.CreateGradeVolume(parent);
            return rig;
        }

        private void CreateProbe(Transform parent)
        {
            var go = new GameObject("SkyReflection");
            go.transform.SetParent(parent, false);
            _probe = go.AddComponent<ReflectionProbe>();
            _probe.mode = ReflectionProbeMode.Realtime;
            _probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            _probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
            _probe.clearFlags = ReflectionProbeClearFlags.Skybox;
            _probe.cullingMask = 0;
            _probe.resolution = 128;
            _probe.hdr = true;
            _probe.boxProjection = false;
            _probe.importance = 0;
            _probe.blendDistance = 0f;
            _probe.size = new Vector3(8000f, 8000f, 8000f);
        }

        private void CreateGradeVolume(Transform parent)
        {
            Type volumeType = Type.GetType(VolumeTypeName), profileType = Type.GetType(ProfileTypeName);
            Type adjustType = Type.GetType(ColorAdjustmentsTypeName), balanceType = Type.GetType(WhiteBalanceTypeName);
            MethodInfo add = profileType?.GetMethod("Add", new[] { typeof(Type), typeof(bool) });
            if (volumeType == null || add == null || adjustType == null || balanceType == null)
            {
                Debug.LogWarning("[Afterfall] Volume types not found; the time-of-day grade is off (the base grade still applies).");
                return;
            }
            _gradeProfile = ScriptableObject.CreateInstance(profileType);
            _gradeProfile.name = "TimeOfDayGrade (runtime)";
            object adjust = add.Invoke(_gradeProfile, new object[] { adjustType, false });
            object balance = add.Invoke(_gradeProfile, new object[] { balanceType, false });
            _exposure = Parameter(adjust, "postExposure");
            _contrast = Parameter(adjust, "contrast");
            _saturation = Parameter(adjust, "saturation");
            _temperature = Parameter(balance, "temperature");
            Parameter(balance, "tint")?.Invoke(2f);
            Type gammaType = Type.GetType(LiftGammaGainTypeName);
            if (gammaType != null) _gamma = Parameter<Vector4>(add.Invoke(_gradeProfile, new object[] { gammaType, false }), "gamma");
            Type bloomType = Type.GetType(BloomTypeName);
            if (bloomType != null)
            {
                object bloom = add.Invoke(_gradeProfile, new object[] { bloomType, false });
                _bloomThreshold = Parameter(bloom, "threshold");
                _bloomScatter = Parameter(bloom, "scatter");
            }

            // Configured while inactive so the volume registers with its final priority and profile.
            var go = new GameObject("TimeOfDayGrade");
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            Component volume = go.AddComponent(volumeType);
            SetMember(volume, "isGlobal", true);
            SetMember(volume, "priority", 10f);
            SetMember(volume, "weight", 1f);
            SetMember(volume, "sharedProfile", _gradeProfile);
            go.SetActive(true);
        }

        /// <summary>Pushes one moment of the day to the sky material, the grade and (when the sky changed enough) the reflection probe.</summary>
        public void Apply(in SkyLook look, Vector3 toSun, Vector3 toMoon, float sunElevation)
        {
            Material sky = SkyMaterial;
            if (sky != null)
            {
                // The clouds of the sky thin out towards the horizon, where a disc would shine through the rain: a closed sky shows none.
                float open = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.72f, 0.9f, CloudCover));
                float sunUp = Mathf.Clamp01((toSun.y + 0.03f) / 0.06f) * open;
                float moonUp = Mathf.Clamp01((toMoon.y + 0.03f) / 0.06f) * Mathf.Clamp01(-sunElevation / 6f) * open;
                sky.SetVector(ZenithId, Linear(look.Zenith));
                sky.SetVector(HorizonId, Linear(look.Horizon));
                sky.SetVector(HorizonGlowId, Linear(look.HorizonGlow));
                sky.SetVector(SunHaloId, Linear(look.SunHalo));
                sky.SetVector(SunDiscId, Linear(look.SunLight) * (28f * sunUp));
                sky.SetVector(SunDirectionId, toSun);
                sky.SetVector(MoonColorId, Linear(new Color(0.86f, 0.89f, 0.97f)) * (1.6f * moonUp));
                sky.SetVector(MoonDirectionId, toMoon);
                sky.SetFloat(StarsId, look.Stars);
                sky.SetVector(CloudLitId, Linear(look.CloudLit));
                sky.SetVector(CloudShadeId, Linear(look.CloudShade));
                sky.SetFloat(CloudCoverId, CloudCover);
                sky.SetVector(CloudDriftId, new Vector4(0.0035f, 0.0012f, 0f, 0f) * CloudDrift);
                if (RenderSettings.skybox != sky) RenderSettings.skybox = sky;
            }

            if (_gradeProfile != null)
            {
                Exposure = look.Exposure + Adaptation;
                _exposure?.Invoke(Exposure);
                _contrast?.Invoke(look.Contrast);
                float warm = Mathf.Max(Firelight * 0.8f, Lamplight * 0.5f);
                Saturation = Mathf.Lerp(look.Saturation, Mathf.Max(look.Saturation, -4f), warm);
                _saturation?.Invoke(Saturation);
                _temperature?.Invoke(Mathf.Lerp(look.Temperature, Mathf.Max(look.Temperature, 0f), warm));
                // An exponent on the light, so that the dark parts move and a lamp does not burn out.
                _gamma?.Invoke(new Vector4(1f, 1f, 1f, 0.6f * (Brightness - 1f) + look.Lift));
                // After dark lamps glow wider; the day keeps the values of the base profile.
                float night = Mathf.Clamp01(-sunElevation / 8f);
                _bloomThreshold?.Invoke(Mathf.Lerp(1f, 0.95f, night));
                _bloomScatter?.Invoke(Mathf.Lerp(0.62f, 0.7f, night));
            }

            // The first capture has no previous elevation. Spread it and each
            // subsequent update over multiple frames, including after a time jump.
            if (_probe != null && _probe.isActiveAndEnabled && sky != null &&
                // Wet streets mirror the sky, so a front that moves in counts as much as the sun, and the glow of a city that loses its power.
                (float.IsNaN(_probeElevation) || Mathf.Abs(sunElevation - _probeElevation) >= 1f || Mathf.Abs(CloudCover - _probeCover) >= 0.06f || Mathf.Abs(CityNight.Overhead - _probeGlow) >= 0.08f) &&
                (_capture < 0 || _probe.IsFinishedRendering(_capture)))
            {
                _capture = _probe.RenderProbe();
                if (_capture >= 0)
                {
                    _probeElevation = sunElevation;
                    _probeCover = CloudCover;
                    _probeGlow = CityNight.Overhead;
                }
            }
        }

        /// <summary>Fog colour in sRGB: the sky's horizon including the faint part of the twilight band.</summary>
        public static Color FogColor(in SkyLook look) => (Linear(look.Horizon) + Linear(look.HorizonGlow) * 0.15f).gamma;

        private static Color Linear(Color c) => new Color(c.r, c.g, c.b, 1f).linear;

        // Resolve URP once when creating the volume. Per-frame reflection used
        // to box every grade value and repeatedly set the same override flags.
        private static Action<float> Parameter(object component, string field) => Parameter<float>(component, field);

        private static Action<T> Parameter<T>(object component, string field)
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance;
            object parameter = component?.GetType().GetField(field, flags)?.GetValue(component);
            Type type = parameter?.GetType();
            MethodInfo setter = type?.GetProperty("value", flags, null, typeof(T), Type.EmptyTypes, null)?.SetMethod;
            if (setter == null)
            {
                Debug.LogWarning($"[Afterfall] Grade parameter '{field}' not found.");
                return null;
            }
            SetMember(parameter, "overrideState", true);
            return (Action<T>)Delegate.CreateDelegate(typeof(Action<T>), parameter, setter);
        }

        private static void SetMember(object target, string name, object value)
        {
            Type t = target.GetType();
            PropertyInfo p = t.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            if (p != null && p.CanWrite)
            {
                p.SetValue(target, value);
                return;
            }
            FieldInfo f = t.GetField(name, BindingFlags.Public | BindingFlags.Instance);
            if (f != null) f.SetValue(target, value);
            else Debug.LogWarning($"[Afterfall] Volume member '{name}' not found.");
        }

        private void OnDestroy()
        {
            if (_gradeProfile != null) Destroy(_gradeProfile);
        }
    }
}
