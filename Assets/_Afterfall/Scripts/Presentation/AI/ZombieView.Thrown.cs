using Afterfall.Domain.AI;
using UnityEngine;
using UnityEngine.AI;

namespace Afterfall.Presentation
{
    // On the bumper of a car: shoved aside while it hardly moves, thrown when it is fast (VehicleView.Impacts).
    public sealed partial class ZombieView
    {
        private BodyFlight _flight;

        /// <summary>The body is in the air or sliding along the ground.</summary>
        public bool Thrown => _flight.Active;

        /// <summary>Leaves the bumper with <paramref name="velocity"/> (m/s) and lies where it comes to rest.</summary>
        public void Throw(Vector3 velocity)
        {
            if (Agent.enabled) Agent.enabled = false;
            _fallen = 0f;
            _flight.Begin(transform, velocity, Id.Value);
        }

        /// <summary>Moves the body aside by <paramref name="offset"/>, out of a car that stands where it wants to walk.</summary>
        public void Budge(Vector3 offset)
        {
            if (_dead || _flight.Active) return;
            if (OnNavMesh) Agent.Move(offset);
            else transform.position += offset;
        }

        /// <summary>One step of the flight; false when there is none. The simulation is told where the body is.</summary>
        private bool Fly(ZombieState z, float dt)
        {
            if (!_flight.Active) return false;
            bool rests = _flight.Step(transform, Rig.transform, dt);
            z.Position = transform.position.ToSim();
            _lastPos = transform.position;
            if (!rests) return true;
            // It lies on other ground than it fell from.
            Rig.LieHere();
            _fallen = Mathf.Min(_fallen, SettleSeconds - 0.4f);
            LayBody(z.IsDown || z.IsDead);
            if (!z.IsDead && _gc.NavReady && NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 3f, NavMesh.AllAreas))
            {
                Agent.enabled = true;
                Agent.Warp(hit.position);
            }
            return true;
        }
    }
}
