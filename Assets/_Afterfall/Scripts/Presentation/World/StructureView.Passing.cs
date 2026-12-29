using UnityEngine;

namespace Afterfall.Presentation
{
    // The door swings for people of the street who go in or come out (StreetDoors). Only the leaf moves, with its sounds: for the
    // world it stays shut, and carves the NavMesh as before.
    public sealed partial class StructureView
    {
        private int _swungFor = -10;
        private float _swungTo;
        private bool _swungOpen;

        /// <summary>How far the leaf stands open, in degrees.</summary>
        internal float LeafAngle => Mathf.Max(0f, -_leafAngle);

        /// <summary>The leaf stands so many degrees open in this picture; <paramref name="open"/>: it is being held, and not falling shut.</summary>
        internal void SwingFor(float degrees, bool open)
        {
            _swungFor = Time.frameCount;
            _swungTo = degrees;
            _swungOpen = open;
        }
    }
}
