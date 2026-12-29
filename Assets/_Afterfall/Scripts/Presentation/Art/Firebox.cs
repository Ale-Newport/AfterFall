using UnityEngine;

namespace Afterfall.Presentation.Art
{
    /// <summary>
    /// The light of a fire that burns behind an opening, in metres from the middle of its flames with the opening at +z. A light
    /// without shadows shines through masonry, so there are two. One falls out through the opening: it stands deep inside and looks
    /// down, so that it passes under the lintel and leaves the front over it alone. The other stands before the flames, looks in at
    /// them and lights the sooty walls behind; it ends inside the masonry.
    /// </summary>
    public readonly struct Firebox
    {
        public static readonly Firebox
            Hearth = new Firebox(new Vector3(0f, 0.48f, 0.12f), 2.3f, 29f, 144f, 92f, new Vector3(0f, 0.38f, 0.32f), 2.6f, 0.76f),
            Furnace = new Firebox(new Vector3(0f, 0.28f, 0.02f), 1.6f, 28f, 144f, 92f, new Vector3(0f, 0.22f, 0.15f), 1.5f, 0.62f),
            // Behind the glass of its door nothing is seen but the fire.
            Stove = new Firebox(new Vector3(0f, 0.12f, -0.05f), 0.8f, 0f, 165f, 110f, default, 0f, 0f);

        /// <summary>Degrees by which the light within looks down.</summary>
        public const float DownWithin = 8f;

        /// <summary>Where the light stands that falls out, and the one that looks in.</summary>
        public readonly Vector3 At, Within;

        /// <summary>The strength of both; that within is 0 where there is none.</summary>
        public readonly float Candela, CandelaWithin;

        /// <summary>Degrees by which the light that falls out looks down, how wide its cone is, and how wide the part of it that is evenly bright.</summary>
        public readonly float Down, Cone, Core;

        /// <summary>Metres the light within reaches.</summary>
        public readonly float ReachWithin;

        private Firebox(Vector3 at, float candela, float down, float cone, float core, Vector3 within, float candelaWithin, float reachWithin)
        {
            At = at;
            Candela = candela;
            Down = down;
            Cone = cone;
            Core = core;
            Within = within;
            CandelaWithin = candelaWithin;
            ReachWithin = reachWithin;
        }
    }
}
