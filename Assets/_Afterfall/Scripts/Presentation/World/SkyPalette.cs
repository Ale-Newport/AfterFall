using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Everything the sky, the lights, the fog and the colour grade need at one moment of the day.
    /// Colours are authored in sRGB (as picked in a colour picker); intensities are linear.
    /// </summary>
    public struct SkyLook
    {
        public Color Zenith, Horizon, HorizonGlow, SunHalo, CloudLit, CloudShade;
        public Color SunLight, AmbientSky, AmbientEquator, AmbientGround;
        public float SunIntensity, MoonIntensity, ShadowStrength, FogDensity, Stars;
        /// <summary>Colour grade: post exposure (EV), white balance temperature, saturation and contrast.</summary>
        public float Exposure, Temperature, Saturation, Contrast;
        /// <summary>How far the dark parts of the picture are lifted, as the eye opens after sunset; lamps and lit windows hardly change. 0 by day.</summary>
        public float Lift;

        public static SkyLook Lerp(SkyLook a, SkyLook b, float t)
        {
            return new SkyLook
            {
                Zenith = Color.Lerp(a.Zenith, b.Zenith, t),
                Horizon = Color.Lerp(a.Horizon, b.Horizon, t),
                HorizonGlow = Color.Lerp(a.HorizonGlow, b.HorizonGlow, t),
                SunHalo = Color.Lerp(a.SunHalo, b.SunHalo, t),
                CloudLit = Color.Lerp(a.CloudLit, b.CloudLit, t),
                CloudShade = Color.Lerp(a.CloudShade, b.CloudShade, t),
                SunLight = Color.Lerp(a.SunLight, b.SunLight, t),
                AmbientSky = Color.Lerp(a.AmbientSky, b.AmbientSky, t),
                AmbientEquator = Color.Lerp(a.AmbientEquator, b.AmbientEquator, t),
                AmbientGround = Color.Lerp(a.AmbientGround, b.AmbientGround, t),
                SunIntensity = Mathf.Lerp(a.SunIntensity, b.SunIntensity, t),
                MoonIntensity = Mathf.Lerp(a.MoonIntensity, b.MoonIntensity, t),
                ShadowStrength = Mathf.Lerp(a.ShadowStrength, b.ShadowStrength, t),
                FogDensity = Mathf.Lerp(a.FogDensity, b.FogDensity, t),
                Stars = Mathf.Lerp(a.Stars, b.Stars, t),
                Exposure = Mathf.Lerp(a.Exposure, b.Exposure, t),
                Temperature = Mathf.Lerp(a.Temperature, b.Temperature, t),
                Saturation = Mathf.Lerp(a.Saturation, b.Saturation, t),
                Contrast = Mathf.Lerp(a.Contrast, b.Contrast, t),
                Lift = Mathf.Lerp(a.Lift, b.Lift, t),
            };
        }
    }

    /// <summary>
    /// The time-of-day model: where the sun and moon are, and a keyed palette over the sun's
    /// elevation (night, blue hour, twilight, golden hour, day) for a slightly warm, hazy,
    /// post-collapse mood. Pure function of the time of day, so saves and the gallery look the same.
    /// </summary>
    public static class SkyPalette
    {
        // A summer day at 40°N: sunrise about 05:45, solar noon 12:30, sunset about 19:15 (the clock's
        // daylight ramps over 05:00–07:00 and 18:30–20:00). The noon sun stays 63° high, so shadows always
        // have a direction. The yaw keeps the compass of the original sun path (sunrise towards +X).
        private const float Latitude = 40f, Declination = 13f, SolarNoonHours = 12.5f, CompassYaw = -35f;

        /// <summary>Unit vector from the ground towards the sun at a time of day (0..1, 0.5 = noon).</summary>
        public static Vector3 SunDirection(float timeOfDay01) => Celestial(timeOfDay01, Declination);

        /// <summary>The colour of the moon's light.</summary>
        public static readonly Color MoonLight = new Color(0.62f, 0.72f, 0.98f);

        /// <summary>Unit vector towards the moon: roughly opposite the sun, on a slightly lower arc.</summary>
        public static Vector3 MoonDirection(float timeOfDay01) => Celestial(timeOfDay01 + 0.5f, -Declination * 0.6f);

        private static Vector3 Celestial(float timeOfDay01, float declination)
        {
            float hourAngle = (timeOfDay01 * 24f - SolarNoonHours) * 15f * Mathf.Deg2Rad;
            float lat = Latitude * Mathf.Deg2Rad, dec = declination * Mathf.Deg2Rad;
            // East = +X, north = +Z. The noon direction is south, raised by (90° - latitude).
            var east = new Vector3(1f, 0f, 0f);
            var noon = new Vector3(0f, Mathf.Cos(lat), -Mathf.Sin(lat));
            var pole = new Vector3(0f, Mathf.Sin(lat), Mathf.Cos(lat));
            Vector3 dir = east * (-Mathf.Sin(hourAngle) * Mathf.Cos(dec)) + noon * (Mathf.Cos(hourAngle) * Mathf.Cos(dec)) + pole * Mathf.Sin(dec);
            return (Quaternion.Euler(0f, CompassYaw, 0f) * dir).normalized;
        }

        /// <summary>
        /// Turns a clear-sky look into the same moment under weather: clouds grey and darken the sky,
        /// soften the sun and its shadows and hide the stars; rain and storms thicken the fog. By day the
        /// light the sun loses comes from the whole sky instead, so an overcast noon stays a noon, under trees too. After
        /// sunset clouds take nothing from what the sky gives, but it comes from overhead and less of it from the side; and while the
        /// ground is <paramref name="wet"/> (0–1), long after the rain too, the sky gives as much more as the dark earth swallows, so
        /// that it is no black hole under whoever stands on it: no night is lighter for its clouds, and no evening darker than the
        /// night after it. A lightning <paramref name="flash"/> (0–1) briefly lights everything a cold blue-white.
        /// </summary>
        public static SkyLook ApplyWeather(SkyLook look, float cloud, float rain, float storm, float flash, float wet)
        {
            float o = Mathf.Clamp01((cloud - 0.15f) / 0.85f);
            // How much of a day it is. What falls from the sky at night makes up for the dark of wet earth (AfterfallWet.hlsl: 0.7).
            float day = Mathf.Clamp01(look.SunIntensity / 1.8f), spread = o * day, night = 1f - day;
            float glow = 0.175f * Mathf.Clamp01(wet) * night, aside = 0.05f * o * night;
            float dim = 1f - 0.32f * o + 0.12f * spread - 0.18f * storm;
            // At night the sky keeps more of its light than by day: woods and roofs stay outlines against it, however thick the clouds.
            look.Zenith = Grey(look.Zenith, 0.7f * o, dim + 0.1f * o * night);
            look.Horizon = Grey(look.Horizon, 0.6f * o, dim + (0.08f + 0.2f * night) * o);
            look.HorizonGlow = Grey(look.HorizonGlow, 0.8f * o, dim);
            look.SunHalo = Grey(look.SunHalo, 0.8f * o, 1f - 0.7f * o);
            look.CloudLit = Grey(look.CloudLit, 0.6f * o, 1f - 0.35f * o - 0.2f * storm);
            look.CloudShade = Grey(look.CloudShade, 0.5f * o, 1f - 0.4f * o - 0.25f * storm);
            look.AmbientSky = Grey(look.AmbientSky, 0.5f * o, 1f + 0.19f * spread - 0.16f * storm * day + glow);
            look.AmbientEquator = Grey(look.AmbientEquator, 0.4f * o, 1f + 0.12f * spread - 0.08f * storm * day - aside);
            look.AmbientGround = Grey(look.AmbientGround, 0.2f * o, 1f + 0.2f * spread);
            look.SunIntensity *= 1f - 0.62f * o;
            // A closed cloud leaves no moon to glint in a wet street.
            look.MoonIntensity *= 1f - 0.96f * o;
            look.ShadowStrength *= 1f - 0.75f * o;
            look.Stars *= 1f - o;
            look.FogDensity *= 1f + 1.6f * rain + 1.2f * storm;
            look.Saturation -= 18f * o;
            look.Exposure += 0.18f * spread - 0.15f * storm * day;
            look.Contrast -= 3f * spread;
            look.Temperature -= 7f * storm;
            if (flash > 0f)
            {
                var white = new Color(0.82f, 0.86f, 1f);
                look.Zenith = Color.Lerp(look.Zenith, white, flash * 0.6f);
                look.Horizon = Color.Lerp(look.Horizon, white, flash * 0.5f);
                look.CloudLit = Color.Lerp(look.CloudLit, white, flash * 0.8f);
                look.CloudShade = Color.Lerp(look.CloudShade, white * 0.8f, flash * 0.7f);
                look.AmbientSky = Color.Lerp(look.AmbientSky, white, flash * 0.75f);
                look.AmbientEquator = Color.Lerp(look.AmbientEquator, white * 0.8f, flash * 0.6f);
                look.Exposure += 0.6f * flash;
            }
            return look;
        }

        private static Color Grey(Color c, float amount, float brightness)
        {
            float l = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
            Color g = Color.Lerp(c, new Color(l, l, l * 1.04f, c.a), amount) * brightness;
            g.a = c.a;
            return g;
        }

        /// <summary>The palette at a sun elevation in degrees (negative = below the horizon).</summary>
        public static SkyLook Evaluate(float sunElevationDegrees)
        {
            if (sunElevationDegrees <= Keys[0].Elevation) return Keys[0].Look;
            for (int i = 1; i < Keys.Length; i++)
            {
                if (sunElevationDegrees > Keys[i].Elevation) continue;
                float t = Mathf.InverseLerp(Keys[i - 1].Elevation, Keys[i].Elevation, sunElevationDegrees);
                return SkyLook.Lerp(Keys[i - 1].Look, Keys[i].Look, Mathf.SmoothStep(0f, 1f, t));
            }
            return Keys[Keys.Length - 1].Look;
        }

        private struct Key
        {
            public float Elevation;
            public SkyLook Look;
        }

        private static Color C(float r, float g, float b) => new Color(r, g, b, 1f);

        private static readonly Key[] Keys =
        {
            // Deep night: moonlit blue, readable silhouettes against a lighter horizon, and enough from the sky to see the ground under trees.
            // The film curve swallows what is darkest, so by night the grade takes nothing off the dark parts (Contrast 0).
            new Key { Elevation = -16f, Look = new SkyLook
            {
                Zenith = C(0.035f, 0.05f, 0.1f), Horizon = C(0.12f, 0.15f, 0.21f), HorizonGlow = C(0f, 0f, 0f), SunHalo = C(0f, 0f, 0f),
                CloudLit = C(0.15f, 0.17f, 0.23f), CloudShade = C(0.07f, 0.08f, 0.12f),
                SunLight = C(1f, 0.4f, 0.2f), SunIntensity = 0f, MoonIntensity = 0.37f, ShadowStrength = 0.6f,
                AmbientSky = C(0.355f, 0.41f, 0.55f), AmbientEquator = C(0.23f, 0.25f, 0.33f), AmbientGround = C(0.13f, 0.13f, 0.14f),
                FogDensity = 0.006f, Stars = 1f, Exposure = 1.1f, Temperature = -16f, Saturation = -28f, Contrast = 0f, Lift = 0.22f,
            } },
            // Blue hour.
            new Key { Elevation = -7f, Look = new SkyLook
            {
                Zenith = C(0.08f, 0.12f, 0.24f), Horizon = C(0.27f, 0.26f, 0.32f), HorizonGlow = C(0.2f, 0.1f, 0.07f), SunHalo = C(0.08f, 0.04f, 0.03f),
                CloudLit = C(0.3f, 0.22f, 0.25f), CloudShade = C(0.11f, 0.11f, 0.16f),
                SunLight = C(1f, 0.4f, 0.2f), SunIntensity = 0f, MoonIntensity = 0.24f, ShadowStrength = 0.6f,
                AmbientSky = C(0.41f, 0.46f, 0.61f), AmbientEquator = C(0.35f, 0.33f, 0.38f), AmbientGround = C(0.147f, 0.134f, 0.147f),
                FogDensity = 0.005f, Stars = 0.45f, Exposure = 1f, Temperature = -9f, Saturation = -16f, Contrast = 0f, Lift = 0.2f,
            } },
            // Civil twilight, the sun just under the horizon. The side of the sky it went down on lights whoever stands upright; the ground
            // has only what falls from overhead, and must not go black under them.
            new Key { Elevation = -1.5f, Look = new SkyLook
            {
                Zenith = C(0.17f, 0.25f, 0.43f), Horizon = C(0.58f, 0.45f, 0.42f), HorizonGlow = C(0.55f, 0.24f, 0.1f), SunHalo = C(0.5f, 0.24f, 0.12f),
                CloudLit = C(0.86f, 0.48f, 0.36f), CloudShade = C(0.28f, 0.25f, 0.32f),
                SunLight = C(1f, 0.42f, 0.2f), SunIntensity = 0f, MoonIntensity = 0f, ShadowStrength = 0.75f,
                AmbientSky = C(0.48f, 0.52f, 0.67f), AmbientEquator = C(0.52f, 0.43f, 0.42f), AmbientGround = C(0.16f, 0.13f, 0.12f),
                FogDensity = 0.0042f, Stars = 0.04f, Exposure = 0.95f, Temperature = 3f, Saturation = -6f, Contrast = 0f, Lift = 0.18f,
            } },
            // Golden hour, low sun.
            new Key { Elevation = 4f, Look = new SkyLook
            {
                Zenith = C(0.27f, 0.41f, 0.62f), Horizon = C(0.86f, 0.7f, 0.54f), HorizonGlow = C(0.6f, 0.32f, 0.14f), SunHalo = C(1f, 0.6f, 0.32f),
                CloudLit = C(1f, 0.74f, 0.54f), CloudShade = C(0.46f, 0.42f, 0.48f),
                SunLight = C(1f, 0.58f, 0.32f), SunIntensity = 1.5f, MoonIntensity = 0f, ShadowStrength = 0.82f,
                AmbientSky = C(0.66f, 0.7f, 0.84f), AmbientEquator = C(0.8f, 0.67f, 0.56f), AmbientGround = C(0.3f, 0.24f, 0.18f),
                FogDensity = 0.0034f, Stars = 0f, Exposure = 0.85f, Temperature = 10f, Saturation = 0f, Contrast = 6f, Lift = 0.035f,
            } },
            // Morning / late afternoon.
            new Key { Elevation = 16f, Look = new SkyLook
            {
                Zenith = C(0.3f, 0.47f, 0.7f), Horizon = C(0.79f, 0.77f, 0.7f), HorizonGlow = C(0.16f, 0.1f, 0.05f), SunHalo = C(0.9f, 0.76f, 0.56f),
                CloudLit = C(1f, 0.94f, 0.86f), CloudShade = C(0.56f, 0.57f, 0.63f),
                SunLight = C(1f, 0.82f, 0.62f), SunIntensity = 2.05f, MoonIntensity = 0f, ShadowStrength = 0.86f,
                AmbientSky = C(0.66f, 0.71f, 0.77f), AmbientEquator = C(0.75f, 0.71f, 0.63f), AmbientGround = C(0.32f, 0.28f, 0.21f),
                FogDensity = 0.0027f, Stars = 0f, Exposure = 0.6f, Temperature = 5f, Saturation = -3f, Contrast = 7f,
            } },
            // High sun: dusty pale-blue sky, warm haze at the horizon.
            new Key { Elevation = 45f, Look = new SkyLook
            {
                Zenith = C(0.29f, 0.47f, 0.72f), Horizon = C(0.74f, 0.78f, 0.78f), HorizonGlow = C(0f, 0f, 0f), SunHalo = C(0.85f, 0.8f, 0.7f),
                CloudLit = C(1f, 0.99f, 0.96f), CloudShade = C(0.6f, 0.63f, 0.69f),
                SunLight = C(1f, 0.94f, 0.84f), SunIntensity = 2.3f, MoonIntensity = 0f, ShadowStrength = 0.88f,
                AmbientSky = C(0.56f, 0.62f, 0.7f), AmbientEquator = C(0.64f, 0.67f, 0.64f), AmbientGround = C(0.3f, 0.27f, 0.21f),
                FogDensity = 0.0024f, Stars = 0f, Exposure = 0.35f, Temperature = 4f, Saturation = -5f, Contrast = 7f,
            } },
        };
    }
}
