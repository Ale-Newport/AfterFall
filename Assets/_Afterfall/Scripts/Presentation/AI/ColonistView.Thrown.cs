using Afterfall.Domain.Colony;
using UnityEngine;

namespace Afterfall.Presentation
{
    // On the bumper of a car (VehicleView.Impacts).
    public sealed partial class ColonistView
    {
        private BodyFlight _flight;

        /// <summary>Struck by a car going <paramref name="velocity"/>: thrown when it was the end of them, sent reeling otherwise. Whoever is in bed does not leave the ground, but is up at once.</summary>
        public void Struck(Vector3 velocity, bool killed)
        {
            if (Abed)
            {
                _startled = 6f;
                return;
            }
            var along = new Vector3(velocity.x, 0f, velocity.z);
            if (!killed)
            {
                Rig.Reel(along, 0.9f);
                Budge(along.normalized * 0.8f);
                return;
            }
            if (Agent.enabled) Agent.enabled = false;
            _flight.Begin(transform, velocity, Id.Value);
        }

        /// <summary>Moves the body aside by <paramref name="offset"/>.</summary>
        public void Budge(Vector3 offset)
        {
            if (_flight.Active || Abed) return;
            if (OnNavMesh) Agent.Move(offset);
            else transform.position += offset;
        }

        private void Fly(ColonistState c, float dt)
        {
            if (!_flight.Active) return;
            if (_flight.Step(transform, Rig.transform, dt)) Rig.LieHere();
            c.Position = transform.position.ToSim();
        }
    }
}
