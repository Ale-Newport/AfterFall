using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>The street surface and its trees in a chunked world, and wet ground, cloud shadows and mist everywhere.</summary>
    public sealed partial class GameController
    {
        /// <summary>Kerbs, road paint and litter around the camera (null outside the chunked worlds).</summary>
        public StreetViews Streets { get; private set; }

        /// <summary>The trees along the streets and in the squares (null outside the chunked worlds).</summary>
        public StreetTrees Avenues { get; private set; }

        /// <summary>How wet the open ground is.</summary>
        public WetStreets Wet { get; private set; }

        /// <summary>The shadows of the clouds on the land.</summary>
        public CloudShadows Clouds { get; private set; }

        /// <summary>Mist on the low ground.</summary>
        public GroundMist Mist { get; private set; }

        /// <summary>Before the entities: the dead of a loaded game are laid down with them, and ask how high the stones of a curb are.</summary>
        private void LayStreets()
        {
            Streets = gameObject.AddComponent<StreetViews>();
            Streets.Initialize(this, Session.World.Layout, _worldRoot);
        }

        partial void InitializeWetStreets()
        {
            if (Session.World.Layout.IsChunked)
            {
                Avenues = gameObject.AddComponent<StreetTrees>();
                Avenues.Initialize(this, Session.World.Layout);
            }
            Wet = gameObject.AddComponent<WetStreets>();
            Wet.Initialize(this);
            Clouds = gameObject.AddComponent<CloudShadows>();
            Clouds.Initialize(this);
            Mist = gameObject.AddComponent<GroundMist>();
            Mist.Initialize(this);
        }
    }
}
