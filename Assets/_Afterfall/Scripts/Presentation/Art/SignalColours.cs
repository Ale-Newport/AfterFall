using System;

namespace Afterfall.Presentation.Art
{
    /// <summary>
    /// What the lenses of a traffic signal shine with: red, amber and green, in the order of <see cref="Domain.World.NorthbridgeJunction.Light"/>,
    /// and after them those of a bus that burn at any hour: its indicators and its brake lamps.
    /// The film curve the picture ends with bends whatever is too bright towards white, green long before red, so each colour
    /// has its own strength, just under where it would begin to pale, and gets no more of it from an eye that is open at night.
    /// </summary>
    public static class SignalColours
    {
        /// <summary>The places of the two lenses of a bus.</summary>
        public const int Indicator = 3, Brake = 4;

        /// <summary>
        /// The light of the lenses at noon (linear). A brake lamp may pale a little: it has to burn brighter than the tail lamp beside it
        /// (<see cref="BusSaloon.Tail"/>).
        /// </summary>
        public static readonly (float R, float G, float B)[] Lit = { (0.95f, 0f, 0f), (0.75f, 0.28f, 0f), (0f, 0.48f, 0.16f), (0.95f, 0.15f, 0f), (1.9f, 0f, 0f) };

        /// <summary>The coloured glass itself (sRGB), for the light that falls on it: dark, or the sun would wash its lamp out.</summary>
        public static readonly (float R, float G, float B)[] Glass = { (0.24f, 0.02f, 0.015f), (0.24f, 0.12f, 0.01f), (0.01f, 0.2f, 0.08f), (0.24f, 0.08f, 0.01f), (0.24f, 0.02f, 0.015f) };

        /// <summary>The exposure the strengths are chosen for (stops): that of noon.</summary>
        public const float Noon = 0.35f;

        /// <summary>The share of its light a lens is drawn with when the picture is exposed by so many stops: it looks the same by day and by night.</summary>
        public static float Share(float exposure) => (float)Math.Pow(2, Noon - Math.Max(exposure, Noon));
    }
}
