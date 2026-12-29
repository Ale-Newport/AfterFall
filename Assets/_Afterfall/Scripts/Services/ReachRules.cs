using System;

namespace Afterfall.Services
{
    /// <summary>How the thing under the crosshair is taken while there is a fight.</summary>
    public enum Reached
    {
        /// <summary>It is named, and the keys work at it.</summary>
        Offered,

        /// <summary>It is not named, but the keys and blows still go to it, or it says why not.</summary>
        Unnamed,

        /// <summary>It is neither named nor touched. Nothing beside it takes its place.</summary>
        LeftAlone
    }

    /// <summary>
    /// What the survivor means when nothing is under the crosshair, and what is not offered in a fight: a prompt stands in the
    /// middle of the screen, and the keys do what it says.
    /// </summary>
    public static class ReachRules
    {
        /// <summary>How far aside of the view, in degrees, a thing within reach may be; one right at the feet may be anywhere.</summary>
        public const float Cone = 35f, AtFeet = 0.5f;

        /// <summary>
        /// Whoever looks further up than this (degrees above the horizon) means nothing that ends below their eyes, at this many
        /// metres: it is not even in the picture.
        /// </summary>
        public const float LooksUp = 20f, Eyes = 1.5f;

        /// <summary>How far aside of the view, in degrees, open water may be: it lies wide before whoever looks at it.</summary>
        public const float WaterCone = 55f;

        /// <summary>One of the infected that is after the survivor this near makes it a fight.</summary>
        public const float FightRange = 4f;

        /// <summary>
        /// Whether something that was found only because it is near is meant. A window never is: it is looked at or left alone.
        /// </summary>
        /// <param name="view">Which way the camera looks (degrees, 0 north).</param>
        /// <param name="pitch">How far up it looks (degrees above the horizon).</param>
        /// <param name="east">Where the thing is from the survivor; <paramref name="north"/> likewise.</param>
        /// <param name="top">How high it reaches above the ground the survivor stands on.</param>
        public static bool Meant(KeyTarget at, float view, float pitch, float east, float north, float top)
        {
            if (at == KeyTarget.Window) return false;
            if (east * east + north * north < AtFeet * AtFeet) return true;
            if (pitch > LooksUp && top < Eyes) return false;
            double off = Math.Atan2(east, north) * 180.0 / Math.PI - view;
            return Math.Abs(off - 360.0 * Math.Round(off / 360.0)) <= Cone;
        }

        /// <summary>
        /// How something within reach is taken. The dead wait while there is a <paramref name="fight"/>, a blow under way
        /// (<paramref name="striking"/>) or an aim held, unless they are being worked at (<paramref name="inHand"/>): what was
        /// begun goes on until the key is let go. A window never waits: it is boarded up or shut under attack, and a blow
        /// goes into it. Only its name gives way, to the aim and to one of the infected that is in it or before it
        /// (<paramref name="blocked"/>, <see cref="GameSession.WindowBlocked"/>). Doors are shut in their faces.
        /// </summary>
        public static Reached InFight(KeyTarget at, bool fight, bool striking, bool aiming, bool inHand, bool blocked)
        {
            if (at == KeyTarget.Body) return !inHand && (fight || striking || aiming) ? Reached.LeftAlone : Reached.Offered;
            return at == KeyTarget.Window && (aiming || blocked) ? Reached.Unnamed : Reached.Offered;
        }
    }
}
