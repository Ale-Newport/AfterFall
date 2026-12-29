using UnityEngine;

namespace Afterfall.Presentation
{
    // Pushed and struck by what stops for nobody (TransitFleet.Buses).
    public sealed partial class PlayerCharacter
    {
        /// <summary>Moves the survivor aside by <paramref name="offset"/>, out of something that comes through.</summary>
        public void Shove(Vector3 offset)
        {
            if (_cc != null && _cc.enabled) _cc.Move(offset);
        }

        /// <summary>Sends the survivor flying with <paramref name="velocity"/> (m/s): off their feet, and on them again.</summary>
        public void Knock(Vector3 velocity)
        {
            if (_cc == null || !_cc.enabled) return;
            _velocity = new Vector3(velocity.x, 0f, velocity.z);
            _verticalSpeed = 2.4f;
            Rig.Reel(_velocity, 1f);
        }
    }
}
