using System;

namespace Afterfall.Services
{
    /// <summary>
    /// What the survivor means when nothing is under the crosshair, and what is not offered in a fight: a prompt stands in the
    /// middle of the screen, and the keys do what it says.
    /// </summary>
    public static class ReachRules
    {
        /// <summary>How far aside of the view, in degrees, a thing within reach may be; one right at the feet may be anywhere.</summary>
        public const float Cone = 35f, AtFeet = 0.5f;

        /// <summary>One of the infected that is after the survivor this near makes it a fight; one this near to a window is in it.</summary>
        public const float FightRange = 4f, AtWindow = 1.6f;

        /// <summary>
        /// Whether something that was found only because it is near is meant. A window never is: it is looked at or left alone.
        /// </summary>
        /// <param name="view">Which way the camera looks (degrees, 0 north).</param>
        /// <param name="east">Where the thing is from the survivor; <paramref name="north"/> likewise.</param>
        public static bool Meant(KeyTarget at, float view, float east, float north)
        {
            if (at == KeyTarget.Window) return false;
            if (east * east + north * north < AtFeet * AtFeet) return true;
            double off = Math.Atan2(east, north) * 180.0 / Math.PI - view;
            return Math.Abs(off - 360.0 * Math.Round(off / 360.0)) <= Cone;
        }

        /// <summary>
        /// Whether something waits until the fight is over, also under the crosshair: the dead do while there is one
        /// (<paramref name="fight"/>), a window while the survivor strikes or takes aim (<paramref name="busy"/>) or one of the
        /// infected is in it (<paramref name="foe"/>). Doors never do: they are shut in its face.
        /// </summary>
        public static bool Waits(KeyTarget at, bool fight, bool busy, bool foe) => at == KeyTarget.Body ? fight || busy : at == KeyTarget.Window && (busy || foe);
    }
}
