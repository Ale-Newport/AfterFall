using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The lit lenses of all traffic signals and of the signs for people on foot, and the indicators and brake lamps of the buses: one
    /// material for each colour (<see cref="SignalColours"/>).
    /// </summary>
    internal static class SignalLenses
    {
        private static readonly Material[] Lenses = new Material[SignalColours.Lit.Length];
        private static float _share = 1f;

        /// <summary>The lens of a phase: red, amber, green; or <see cref="SignalColours.Indicator"/>, <see cref="SignalColours.Brake"/>.</summary>
        internal static Material Of(int phase)
        {
            if (Lenses[phase] == null) Lenses[phase] = MaterialLibrary.EmissiveInstance(Colour(SignalColours.Glass[phase], 1f), Colour(SignalColours.Lit[phase], _share));
            return Lenses[phase];
        }

        /// <summary>Keeps their colour while the eye opens and closes.</summary>
        internal static void Follow(float exposure)
        {
            float share = SignalColours.Share(exposure);
            if (Mathf.Abs(share - _share) < 0.01f) return;
            _share = share;
            for (int i = 0; i < Lenses.Length; i++)
                if (Lenses[i] != null) MaterialLibrary.SetEmission(Lenses[i], Colour(SignalColours.Lit[i], share));
        }

        private static Color Colour((float R, float G, float B) light, float share) => new Color(light.R * share, light.G * share, light.B * share);
    }
}
