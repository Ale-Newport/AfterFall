using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The city after dark around the camera: the soft light of its lamps in the streets (<see cref="StreetField"/>), its glow in the sky
    /// (<see cref="CitySkyGlow"/>), the lamps that wet ground mirrors (<see cref="WetMirrors"/>), and how the eye takes it. All of it follows
    /// the mains. Presentation only: how dark it is for the infected and the survivor is worked out elsewhere and does not change.
    /// </summary>
    internal sealed class CityNight
    {
        private static readonly int AirId = Shader.PropertyToID("_AfterfallNightAir");

        /// <summary>Switches all of it off at once, for the tour's comparison of what it costs and gives.</summary>
        internal static bool Shown = true;

        /// <summary>The same for the lit haze and for the mirrors of wet ground alone.</summary>
        internal static bool AirShown = true, WetShown = true;

        /// <summary>The sky's glow over the camera, 0 to about 1.5 (0 out in the country, by day and without power).</summary>
        internal static float Overhead { get; private set; }

        /// <summary>The light of the street the camera is in, of its lamps and of a burning house, and how much there is about, 0 to 1.</summary>
        internal static float Light { get; private set; }
        internal static float Around { get; private set; }

        /// <summary>How much of the moon the clouds hide, 0 to 1.</summary>
        internal static float Cloud { get; private set; }

        /// <summary>How far the lamps around outdo the moon now, 0 to 1 (<see cref="NightStreets.HighMoon"/>): only in a lit city, late on a clear night.</summary>
        internal static float High { get; private set; }

        // How much of a lit city the eye is used to, 0 to 1, and the sine of the moon's height.
        private static float _among, _moonUp;

        /// <summary>The colour of the light a city sends up (linear): its lamps, and the whiter light of its windows and shops.</summary>
        internal static readonly Color SkyColour = new Color(1f, 0.58f, 0.3f) * 0.061f;

        private readonly GameController _gc;
        internal readonly StreetField Streets;
        internal readonly CitySkyGlow Sky;
        internal readonly WetMirrors Mirrors;
        private float _look, _indoors;

        /// <summary>In a room so much of the air before the eye is clear (m): the street's haze stays outside, and shows through the window.</summary>
        private const float RoomAir = 5f;

        internal CityNight(GameController gc)
        {
            _gc = gc;
            Reset();
            Streets = new StreetField(gc);
            Sky = new CitySkyGlow(gc.Session.World.Layout);
            Mirrors = new WetMirrors(Streets);
        }

        /// <summary>Forgets a finished game's city.</summary>
        internal static void Reset()
        {
            Overhead = Light = Around = Cloud = High = _among = _moonUp = 0f;
            Shown = AirShown = WetShown = true;
            SkyRig.Lamplight = 0f;
            CityLights.Sea(false);
            Shader.SetGlobalVector(AirId, Vector4.zero);
            StreetField.Clear();
            CitySkyGlow.Clear();
            WetMirrors.Clear();
            BlazeField.Reset();
        }

        internal void Update(Vector3 eye, Camera view, float dt)
        {
            var weather = _gc.Session.WeatherNow;
            Cloud = Mathf.Clamp01((weather.Cloud - 0.15f) / 0.85f);
            Streets.Update(eye, dt);
            Sky.Update(eye.ToWorld(), weather.Cloud, weather.Rain, weather.Storm, dt);
            Mirrors.Update(eye, view, _gc.Wet != null ? _gc.Wet.Film : 0f, dt);
            Overhead = Shown ? Sky.Overhead * CityLights.Night : 0f;

            _look -= dt;
            if (_look <= 0f)
            {
                _look = 0.2f;
                Survey(eye.ToWorld());
                CityLights.Sea(Shown && CityLights.Night > 0f && QualitySettings.GetQualityLevel() > 0 && Ashore(eye.ToWorld()));
            }
            // When the lamps go out it takes some seconds until one sees by the moon again.
            float among = Among;
            _among = Mathf.Lerp(_among, among, 1f - Mathf.Exp(-dt * (among > _among ? 1.5f : 0.4f)));
            High = NightStreets.HighMoon(_moonUp) * _among * (1f - Cloud);
            float colour = NightStreets.Colour(Light, CityLights.Night);
            SkyRig.Lamplight = Mathf.Lerp(SkyRig.Lamplight, colour, 1f - Mathf.Exp(-dt * 1.2f));

            float air = NightStreets.Air(_gc.Mist != null ? _gc.Mist.Thickness : 0f, weather.Rain, weather.Storm);
            // Through the door it clears within a moment, not in one frame.
            _indoors = Mathf.MoveTowards(_indoors, RoomLighting.Shows(eye) ? RoomAir : 0f, dt * 8f);
            Shader.SetGlobalVector(AirId, Shown && AirShown && CityLights.Night > 0f ? new Vector4(air, Mathf.Max(0f, (0.0045f * air + 0.0016f) * air - 0.0004f), _indoors, 0f) : Vector4.zero);
        }

        // Lamps around, and a city that lights the sky.
        private static float Among => Mathf.Clamp01((Overhead - 0.16f) * 4f) * Around;

        // Whether there is sea within some hundred metres, farther from a height.
        private bool Ashore(Vector3 at)
        {
            WorldLayout layout = _gc.Session.World.Layout;
            float up = at.y - layout.SeaLevel;
            if (!(layout.Chunks is BasinWorld) || up < 0f || up > 120f) return false;
            float far = up > 25f ? 1200f : 400f;
            for (int i = 0; i < 8; i++)
            {
                Vector3 way = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
                for (int n = 1; n <= 3; n++)
                {
                    float x = at.x + way.x * far * n / 3f, z = at.z + way.z * far * n / 3f;
                    if (x > 0f && z > 0f && x < layout.Size && z < layout.Size && layout.MapHeightAt(x, z) < layout.SeaLevel - 0.5f) return true;
                }
            }
            return false;
        }

        // The light around the eye: of the lamps and of a burning house.
        private void Survey(Vector3 at)
        {
            float fire = Shown ? BlazeField.At(at) : 0f;
            Light = fire + (Shown ? Streets.At(at) : 0f);
            Around = NightStreets.About(Shown ? Streets.Around(at) : 0f, fire);
        }

        /// <summary>
        /// Under the glow of a city the night's own light is a little warmer and less blue: by the glow overhead, so not outside it. Clouds
        /// give the streets less of it than of the moon they hide, so that an alley is darker under them. What is left of the moon behind
        /// them drowns in it, or it would glint blue in the wet street. Among street lamps its shadows are filled (<see cref="NightStreets.MoonAmong"/>).
        /// A high moon and the clear sky around it are held back there (<see cref="NightStreets.Late"/>); <paramref name="moonUp"/> is the
        /// sine of its height.
        /// </summary>
        internal static void Tint(ref SkyLook look, float moonUp)
        {
            _moonUp = moonUp;
            if (look.SunIntensity <= 0.005f)
            {
                (float moon, float shadow) = NightStreets.MoonAmong(SkyRig.Lamplight);
                look.MoonIntensity *= moon;
                look.ShadowStrength *= shadow;
            }
            if (High > 0.001f)
            {
                (float moon, float sky) = NightStreets.Late(High);
                look.MoonIntensity *= moon;
                look.AmbientSky = Dimmer(look.AmbientSky, sky);
                look.AmbientEquator = Dimmer(look.AmbientEquator, sky);
                look.AmbientGround = Dimmer(look.AmbientGround, sky);
                look.Zenith = Dimmer(look.Zenith, sky);
                look.Horizon = Dimmer(look.Horizon, sky);
                look.CloudLit = Dimmer(look.CloudLit, sky);
                look.CloudShade = Dimmer(look.CloudShade, sky);
            }
            float over = Mathf.Max(0f, Overhead - 0.16f);
            if (over <= 0f) return;
            float city = Mathf.Clamp01(over * 4f), glow = over * (1f - 0.5f * Cloud), dim = 1f - 0.25f * city * Cloud;
            look.AmbientSky = (Paler(look.AmbientSky.linear, 0.4f * city) * dim + SkyColour * (glow * 0.3f)).gamma;
            look.AmbientEquator = (Paler(look.AmbientEquator.linear, 0.4f * city) * dim + SkyColour * (glow * 0.25f)).gamma;
            look.MoonIntensity *= 1f - city * Mathf.InverseLerp(0.3f, 0.8f, Cloud);
        }

        private static Color Dimmer(Color c, float by)
        {
            Color light = c.linear * by;
            light.a = c.a;
            return light.gamma;
        }

        // As bright as before.
        private static Color Paler(Color c, float by)
        {
            float l = c.r * 0.2126f + c.g * 0.7152f + c.b * 0.0722f;
            return Color.Lerp(c, new Color(l, l, l, c.a), by);
        }

        /// <summary>The eye is used to the light of this place at once: in the menu's first picture and in the tour's.</summary>
        internal void Settle(Vector3 eye)
        {
            Survey(eye.ToWorld());
            _among = Among;
            High = NightStreets.HighMoon(_moonUp) * _among * (1f - Cloud);
            _indoors = RoomLighting.Shows(eye) ? RoomAir : 0f;
            SkyRig.Lamplight = NightStreets.Colour(Light, CityLights.Night);
            if (!RoomLighting.Shows(eye)) SkyRig.Adaptation = NightStreets.Eye(Light, Around, CityLights.Night, Cloud, High);
        }
    }
}
