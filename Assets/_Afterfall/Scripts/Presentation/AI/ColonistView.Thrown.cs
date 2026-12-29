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
            if (!_flight.Active)
            {
                // It comes down beside those that lie there already.
                Vector3 rests = c.Position.ToUnity();
                if (transform.position != rests && (transform.position - rests).sqrMagnitude < 1.5f) transform.position = Vector3.MoveTowards(transform.position, rests, ZombieView.SettlePace * dt);
                return;
            }
            bool landed = _flight.Step(transform, Rig.transform, dt);
            c.Position = transform.position.ToSim();
            if (!landed) return;
            Rig.LieHere();
            // Where a car throws somebody is known only now, and so is who lies there already.
            _gc.Session.Colony.FallBeside(c);
        }
    }
}
