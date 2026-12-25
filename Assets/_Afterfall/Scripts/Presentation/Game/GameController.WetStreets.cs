using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>The street surface and its trees in a chunked world.</summary>
    public sealed partial class GameController
    {
        /// <summary>Kerbs, road paint and litter around the camera (null outside the chunked worlds).</summary>
        public StreetViews Streets { get; private set; }

        /// <summary>The trees along the streets and in the squares (null outside the chunked worlds).</summary>
        public StreetTrees Avenues { get; private set; }

        partial void InitializeWetStreets()
        {
            if (Session.World.Layout.IsChunked)
            {
                Streets = gameObject.AddComponent<StreetViews>();
                Streets.Initialize(this, Session.World.Layout, _worldRoot);
                Avenues = gameObject.AddComponent<StreetTrees>();
                Avenues.Initialize(this, Session.World.Layout);
            }
        }
    }
}
