using System;
using System.Collections.Generic;

namespace Afterfall.Domain.World
{
    /// <summary>
    /// People going in at one street door and coming out of it, as they are seen. For the rules of the street somebody is inside as
    /// soon as they reach the step; this is the second or two it takes them to open the door, go in one after another and let it
    /// fall shut. It decides nothing and is not saved. All in the frame of the door: x toward the handle from the middle of the
    /// doorway, z out from the wall, in metres.
    /// </summary>
    public sealed class Doorway
    {
        /// <summary>How far the leaf swings out, about a hinge this far to the other side, and how long it is.</summary>
        public const float OpenAngle = 95f, Hinge = -.73f, Leaf = 1.475f;

        /// <summary>So near to each other two people come at a door.</summary>
        public const float Apart = .7f;

        /// <summary>So far open (degrees) whoever pulls lets go of the handle: the leaf goes on by itself, and nobody bends after it.</summary>
        public const float LetsGo = 40f;

        private const float Opens = 260f, Shuts = 200f, WideEnough = 62f, HandSeconds = .3f, Lingers = .25f, Longest = 9f;
        private const float HandleX = .62f, HandleZ = .72f, BackX = .68f, BackZ = 1f, OutX = -.16f, ClearX = 0f, ClearZ = 1.6f;

        /// <summary>One of them.</summary>
        public sealed class Guest
        {
            public float X { get; internal set; }
            public float Z { get; internal set; }

            /// <summary>Which way they face, in degrees from the way the door looks, and how fast they go.</summary>
            public float Yaw { get; internal set; }
            public float Speed { get; internal set; }

            /// <summary>Coming out, and not going in.</summary>
            public bool Out { get; internal set; }

            /// <summary>They run.</summary>
            public bool Hurries { get; set; }

            /// <summary>Their hand goes to the handle in this step.</summary>
            public bool Reaches { get; internal set; }

            /// <summary>They are in the house and out of sight, or have caught up with where the street has them.</summary>
            public bool Done { get; internal set; }

            /// <summary>Where the street has somebody who comes out, and how fast they walk there.</summary>
            public float GoalX { get; set; }
            public float GoalZ { get; set; }
            public float GoalSpeed { get; set; }

            internal int Stage;
            internal float Hand, Age, Lane;
        }

        private readonly List<Guest> _guests = new List<Guest>();
        private float _linger;
        private int _came;

        public IReadOnlyList<Guest> Guests => _guests;

        /// <summary>How far the leaf stands open now, in degrees.</summary>
        public float Angle { get; private set; }

        /// <summary>It should be open: somebody is in it, or right behind them.</summary>
        public bool Wanted { get; private set; }

        /// <summary>The latch has just given, or the leaf has just come home.</summary>
        public bool Opened { get; private set; }
        public bool Shut { get; private set; }

        /// <summary>The door stands open by itself, or hangs broken off its hinges.</summary>
        public bool StandsOpen { get; set; }

        /// <summary>How far behind the wall they are out of sight. More where there is a room to see behind the door.</summary>
        public float Depth { get; set; } = .45f;

        /// <summary>Nobody is at the door, and it is shut or stands open by itself.</summary>
        public bool Idle => _guests.Count == 0 && (StandsOpen || Angle <= 0f);

        private bool Free => StandsOpen || Angle >= WideEnough;

        /// <summary>Somebody at a point wants in.</summary>
        public Guest GoIn(float x, float z, bool hurries)
        {
            var g = new Guest { X = x, Z = Math.Max(.1f, z), Yaw = 180f, Hurries = hurries, Lane = Lane() };
            _guests.Add(g);
            return g;
        }

        /// <summary>Somebody comes out of the house to a point.</summary>
        public Guest ComeOut(float x, float z)
        {
            var g = new Guest { X = OutX, Z = -Depth, Out = true, GoalX = x, GoalZ = z, Lane = Lane() };
            _guests.Add(g);
            return g;
        }

        // Side by side in the hall: they are not hidden from somebody who looks in at the door.
        private float Lane() => (_came++ % 3 - 1) * .42f;

        /// <summary>Somebody turns round on the way.</summary>
        public void Turn(Guest g)
        {
            g.Out = !g.Out;
            g.Done = false;
            g.Age = 0f;
            g.Hand = 0f;
            g.Stage = g.Out ? g.Z > .4f ? 2 : 0 : g.Z > .4f ? 0 : 2;
        }

        public void Leave(Guest g) => _guests.Remove(g);

        /// <summary>Takes up how far the leaf stands open already.</summary>
        public void TakeAngle(float angle) => Angle = Math.Max(0f, Math.Min(OpenAngle, angle));

        public void Step(float dt)
        {
            Opened = Shut = false;
            bool wanted = false;
            for (int i = 0; i < _guests.Count; i++)
            {
                Guest g = _guests[i];
                g.Reaches = false;
                if (g.Done) continue;
                g.Age += dt;
                if (g.Out) ComeOut(i, g, dt);
                else GoIn(i, g, dt);
                if (g.Age > Longest) g.Done = true;
                wanted |= Needs(g);
            }
            _linger = wanted ? Lingers : _linger - dt;
            Wanted = wanted || (_linger > 0f && Angle > 0f);
            float was = Angle;
            Angle = Wanted ? Math.Min(OpenAngle, Angle + Opens * dt) : Math.Max(0f, Angle - Shuts * dt);
            Opened = !StandsOpen && was <= 0f && Angle > 0f;
            Shut = !StandsOpen && was > 0f && Angle <= 0f;
        }

        // Whether the door has to be open for them.
        private bool Needs(Guest g)
        {
            if (g.Done) return false;
            if (g.Out) return Reach(g.X, g.Z) < Leaf + .25f || g.Stage < 2;
            return g.Stage == 0 ? g.Hand >= HandSeconds || (Angle > 0f && g.Z < 2.6f) : g.Z > -.4f;
        }

        private static float Reach(float x, float z) => (float)Math.Sqrt((x - Hinge) * (x - Hinge) + z * z);

        private void GoIn(int index, Guest g, float dt)
        {
            float speed = g.Hurries ? 3.4f : 1.5f;
            switch (g.Stage)
            {
                case 0:
                    // Whoever comes out goes first.
                    foreach (Guest other in _guests)
                        if (other.Out && !other.Done && other.Z < 1.4f)
                        {
                            if (Reach(g.X, g.Z) < Leaf + .18f) Back(g, dt);
                            else Stand(g);
                            return;
                        }
                    if (Free)
                    {
                        g.Stage = 1;
                        goto case 1;
                    }
                    if (g.Hand > 0f || !Behind(index))
                    {
                        if (g.Hand < HandSeconds)
                        {
                            if (g.Hand <= 0f && !Go(index, g, HandleX, HandleZ, speed, dt)) return;
                            g.Reaches = g.Hand <= 0f;
                            g.Hand += dt;
                            Stand(g);
                        }
                        // A step back, out of the way of the leaf.
                        else Back(g, dt);
                        return;
                    }
                    // Whoever waits leaves the first one room for that step.
                    if ((g.X - BackX) * (g.X - BackX) + (g.Z - BackZ) * (g.Z - BackZ) < Apart * Apart) Stand(g);
                    else Go(index, g, BackX, BackZ, speed, dt);
                    return;
                case 1:
                    if (Go(index, g, .12f, .22f, Math.Min(speed, 2.8f), dt)) g.Stage = 2;
                    return;
                default:
                    if (g.Z < -.35f && Depth < .5f) g.Done = true;
                    else if (Go(index, g, g.Z > -.3f ? 0f : g.Lane, -Depth, Math.Min(speed, 2.6f), dt) && (StandsOpen || Angle < 12f)) g.Done = true;
                    return;
            }
        }

        private void ComeOut(int index, Guest g, float dt)
        {
            float speed = Math.Max(2f, g.GoalSpeed * 1.35f);
            switch (g.Stage)
            {
                case 0:
                    // Not into somebody who is in the doorway on the way in.
                    foreach (Guest other in _guests)
                        if (!other.Out && !other.Done && other.Stage > 0 && other.Z > -.8f)
                        {
                            Stand(g);
                            return;
                        }
                    if (!Free || !Go(index, g, OutX, .25f, 1.9f, dt)) return;
                    g.Stage = 1;
                    return;
                case 1:
                    if (Go(index, g, OutX, 1.25f, speed, dt)) g.Stage = 2;
                    return;
                default:
                    // The street still has them on the step: they wait where the leaf does not hit them, until it is shut.
                    if (g.GoalZ < ClearZ && Angle > 0f && !StandsOpen) Go(index, g, ClearX, ClearZ, speed, dt);
                    else if (Go(index, g, g.GoalX, g.GoalZ, speed, dt)) g.Done = true;
                    return;
            }
        }

        // Somebody before them has not got to the handle yet, or stands at it.
        private bool Behind(int index)
        {
            for (int i = 0; i < _guests.Count; i++)
            {
                Guest other = _guests[i];
                if (i != index && !other.Out && !other.Done && other.Stage == 0 && (other.Hand > 0f || i < index)) return true;
            }
            return false;
        }

        private static void Stand(Guest g)
        {
            g.Speed = 0f;
        }

        private static void Back(Guest g, float dt)
        {
            float x = BackX - g.X, z = BackZ - g.Z, d = (float)Math.Sqrt(x * x + z * z), step = Math.Min(d, 1.5f * dt);
            if (d > 1e-4f)
            {
                g.X += x / d * step;
                g.Z += z / d * step;
            }
            g.Yaw = 180f;
            g.Speed = d > .02f ? .8f : 0f;
        }

        // One step toward a point, but never into somebody else. True once they are there.
        private bool Go(int index, Guest g, float x, float z, float speed, float dt)
        {
            float dx = x - g.X, dz = z - g.Z, d = (float)Math.Sqrt(dx * dx + dz * dz), step = Math.Min(d, speed * dt);
            if (d < .03f)
            {
                g.Speed = 0f;
                return true;
            }
            float nx = g.X + dx / d * step, nz = g.Z + dz / d * step;
            for (int i = 0; i < _guests.Count; i++)
            {
                Guest other = _guests[i];
                if (i == index || other.Done) continue;
                float now = Between(other, g.X, g.Z), then = Between(other, nx, nz);
                if (then >= Apart || then >= now) continue;
                // Whoever came later waits; in the hall they stand closer.
                if (other.Out == g.Out && (i > index || (nz < -.6f && then > .4f))) continue;
                g.Speed = 0f;
                return false;
            }
            g.X = nx;
            g.Z = nz;
            g.Speed = dt > 0f ? step / dt : 0f;
            g.Yaw = (float)(Math.Atan2(dx, dz) * 180 / Math.PI);
            return d - step < .03f;
        }

        private static float Between(Guest other, float x, float z) => (float)Math.Sqrt((other.X - x) * (other.X - x) + (other.Z - z) * (other.Z - z));
    }
}
