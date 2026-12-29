using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Events;
using Afterfall.Domain.Vehicles;
using UnityEngine;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    // Bodies on the bumper (ImpactRules). A vehicle that is driven, or still rolls, does not bump into people as if they were
    // posts: they are found in front of it, knocked down or thrown, and each takes a little of its speed. A parked one is as
    // solid to everybody as before.
    public sealed partial class VehicleView
    {
        private const float RollingFrom = 1.5f, WayPause = 0.25f, PushAside = 3f;

        private struct Met
        {
            public long Who;
            public float At;
        }

        private static readonly Collider[] _around = new Collider[48];
        private readonly Met[] _met = new Met[32];
        private int _nextMet;
        private float _nextWay;
        private bool _passable;

        /// <summary>Bodies hit or shoved in the last second (the tour checks them, and what they do to the speed).</summary>
        public int BodiesOnBumper { get; private set; }

        /// <summary>Bodies struck hard enough to fall since the vehicle was built.</summary>
        public int BodiesStruck { get; private set; }

        /// <summary>Parked: nobody walks through it.</summary>
        private void StandSolid()
        {
            _passable = false;
            _rb.excludeLayers = 0;
            BodiesOnBumper = 0;
        }

        private void MeetBodies()
        {
            Vector3 velocity = _rb.linearVelocity;
            bool passable = Driven || velocity.sqrMagnitude > RollingFrom * RollingFrom;
            if (passable != _passable)
            {
                _passable = passable;
                _rb.excludeLayers = passable ? Layers.Mask(Layers.Zombie, Layers.Character) : 0;
            }
            BodiesOnBumper = 0;
            if (!passable) return;
            for (int i = 0; i < _met.Length; i++)
                if (_met[i].Who != 0 && Time.time - _met[i].At < 1f) BodiesOnBumper++;

            float dt = Time.fixedDeltaTime, ahead = Vector3.Dot(velocity, transform.forward);
            float halfX = Def.SizeX * 0.5f, halfZ = Def.SizeZ * 0.5f, sweep = Mathf.Abs(ahead) * dt;
            var middle = new Vector3(0f, 0.75f, Mathf.Sign(ahead) * sweep * 0.5f);
            int n = Physics.OverlapBoxNonAlloc(transform.TransformPoint(middle), new Vector3(halfX + 0.05f, 0.7f, halfZ + 0.05f + sweep * 0.5f), _around, transform.rotation,
                Layers.Mask(Layers.Zombie, Layers.Character), QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                // What is hit of an infected is a child of it (ZombieView.Create), and so is whoever sleeps on the ground (ColonistView.Cover).
                ZombieView z = _around[i].GetComponentInParent<ZombieView>();
                if (z != null) MeetInfected(z, velocity, halfX, halfZ, dt);
                else if (_around[i].GetComponentInParent<ColonistView>() is ColonistView c && c != null) MeetColonist(c, velocity, halfX, halfZ, dt);
            }
            MeetWalkers(velocity, ahead, halfX, halfZ + sweep);
            // A crowd on the bumper holds it back.
            float speed = velocity.magnitude;
            if (BodiesOnBumper > 0 && speed > 0.05f)
                _rb.AddForce(-velocity / speed * Mathf.Min(ImpactRules.Drag(BodiesOnBumper), speed / dt), ForceMode.Acceleration);
        }

        /// <summary>
        /// Where a body stands against the vehicle: <paramref name="closing"/> is how fast it comes at them there, <paramref name="aside"/>
        /// the way out from under it.
        /// </summary>
        private void Against(Vector3 body, Vector3 velocity, float halfX, float halfZ, out float closing, out Vector3 aside)
        {
            Vector3 p = transform.InverseTransformPoint(body);
            float ahead = Vector3.Dot(velocity, transform.forward), end = Mathf.Sign(ahead);
            float side = p.x >= 0f ? 1f : -1f;
            // The end that leads, for anybody who is not just brushed by the flank.
            bool struck = Mathf.Abs(ahead) >= ImpactRules.ShoveFrom && Mathf.Abs(p.x) < halfX + 0.1f && p.z * end > halfZ - 0.9f - Mathf.Abs(ahead) * Time.fixedDeltaTime;
            closing = struck ? Mathf.Abs(ahead) : Mathf.Max(0f, Vector3.Dot(velocity, transform.right) * side);
            // Slowly it always turns them towards its flank, where they can get at the doors.
            aside = transform.right * side + (struck || Mathf.Abs(p.z) > halfZ - 0.3f ? transform.forward * (Mathf.Sign(p.z) * 0.6f) : Vector3.zero);
            aside.y = 0f;
            aside.Normalize();
        }

        /// <summary>Counts a body against the vehicle; false while the last blow it had from it is not over.</summary>
        private bool MeetAgain(long who)
        {
            for (int i = 0; i < _met.Length; i++)
                if (_met[i].Who == who && Time.time - _met[i].At < ImpactRules.AgainSeconds) return false;
            _met[_nextMet] = new Met { Who = who, At = Time.time };
            _nextMet = (_nextMet + 1) % _met.Length;
            return true;
        }

        private void MeetInfected(ZombieView z, Vector3 velocity, float halfX, float halfZ, float dt)
        {
            if (z.Thrown || !_gc.Session.World.Zombies.TryGetValue(z.Id, out ZombieState state) || state.IsDead) return;
            Against(z.transform.position, velocity, halfX, halfZ, out float closing, out Vector3 aside);
            bool lying = state.IsDown;
            if (closing < ImpactRules.KnockFrom)
            {
                if (lying) return;
                z.Budge(aside * (Mathf.Max(PushAside, closing * 1.3f) * dt));
                if (closing >= ImpactRules.ShoveFrom && MeetAgain(z.Id.Value)) _gc.Session.Vehicles.ShoveInfected(Id, z.Id);
                return;
            }
            if (!MeetAgain(z.Id.Value) || !_gc.Session.Vehicles.HitInfected(Id, z.Id, closing).Ok) return;
            Strike(z.transform.position, velocity, closing, lying);
            if (!lying && ImpactRules.BlowAt(closing) == BodyBlow.Throw) z.Throw(Launch(z.transform.position, velocity, closing));
        }

        private void MeetColonist(ColonistView c, Vector3 velocity, float halfX, float halfZ, float dt)
        {
            Vector3 body = c.Underfoot;
            Against(body, velocity, halfX, halfZ, out float closing, out Vector3 aside);
            if (closing < ImpactRules.KnockFrom)
            {
                c.Budge(aside * (Mathf.Max(PushAside, closing * 1.3f) * dt));
                return;
            }
            if (!MeetAgain(c.Id.Value)) return;
            OpResult hit = _gc.Session.Vehicles.HitPerson(Id, c.Id, closing);
            if (!hit.Ok) return;
            bool killed = _gc.Session.World.Colonists.TryGetValue(c.Id, out var state) && state.Activity == Domain.Colony.ColonistActivity.Down;
            Strike(body, velocity, closing, c.OnBed);
            c.Struck(killed ? Launch(body, velocity, closing) : velocity, killed);
        }

        /// <summary>The people of the streets have no bodies to bump into: the traffic says who stands where.</summary>
        private void MeetWalkers(Vector3 velocity, float ahead, float halfX, float halfZ)
        {
            Domain.World.StreetTraffic traffic = _gc.Session.Traffic;
            if (traffic == null || traffic.Nearby.Count == 0) return;
            float speed = Mathf.Abs(ahead);
            Vector3 heading = transform.forward * Mathf.Sign(ahead);
            Vec3 at = transform.position.ToSim(), way = new Vec3(heading.x, 0f, heading.z);
            if (Driven && Time.time >= _nextWay)
            {
                _nextWay = Time.time + WayPause;
                traffic.MakeWay(at, way * speed, halfX, HornSounding);
            }
            if (speed < ImpactRules.KnockFrom || !traffic.TryInPath(at, way, halfX + 0.2f, halfZ + 0.2f, 0f, out int key, out Vec3 who)) return;
            Vector3 body = who.ToUnity();
            if (!_gc.Session.Vehicles.HitWalker(Id, key, way * speed).Ok) return;
            MeetAgain(-1 - key);
            Strike(body, velocity, speed, false);
        }

        /// <summary>The way a body leaves the bumper: along the road, up, and off to the side it was caught on.</summary>
        private Vector3 Launch(Vector3 body, Vector3 velocity, float closing)
        {
            ImpactRules.Throw(closing, out float along, out float up);
            Vector3 way = new Vector3(velocity.x, 0f, velocity.z).normalized;
            float side = Mathf.Clamp(transform.InverseTransformPoint(body).x / (Def.SizeX * 0.5f), -1f, 1f);
            return way * along + transform.right * (side * along * 0.22f) + Vector3.up * up;
        }

        /// <summary>What everybody feels of it: the thud, blood on the road, the car checked in its stride and, over a body, off the ground.</summary>
        private void Strike(Vector3 body, Vector3 velocity, float closing, bool lying)
        {
            BodiesStruck++;
            float hard = Mathf.Clamp01(closing / 16f);
            _rb.linearVelocity = velocity * (ImpactRules.SpeedAfter(closing, Def.Mass, lying) / closing);
            if (lying) _rb.AddForceAtPosition(Vector3.up * (Def.Mass * 0.35f), new Vector3(body.x, transform.position.y, body.z), ForceMode.Impulse);
            Vector3 at = body + Vector3.up * (lying ? 0.25f : 0.9f), way = new Vector3(velocity.x, 0f, velocity.z);
            _gc.Blood?.Hit(at, way, 0.35f + 0.75f * hard);
            _gc.Audio?.PlayAt("hit_flesh", at, 0.6f + 0.4f * hard);
            if (!lying) _gc.Audio?.PlayAt("impact_metal", at, 0.25f + 0.55f * hard);
            if (!Driven) return;
            _gc.CameraRig.Shake(0.15f + 0.4f * hard);
        }
    }
}
