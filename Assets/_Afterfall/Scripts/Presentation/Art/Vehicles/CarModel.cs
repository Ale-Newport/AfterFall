using System;
using System.Collections.Generic;
using System.Numerics;

namespace Afterfall.Presentation.Art
{
    /// <summary>A piece of a vehicle that moves by itself, in the frame of the vehicle: it turns about its hinge.</summary>
    public sealed class CarPart
    {
        public string Name;
        public CarMesh Mesh = new CarMesh();
        public Vector3 Hinge;

        /// <summary>The axis it swings about, and how far it swings, in degrees, when it stands open.</summary>
        public Vector3 Axis = Vector3.UnitY;
        public float Swing;

        /// <summary>The part's mesh as it lies when it stands open by a share of its swing.</summary>
        public Matrix4x4 Pose(float share) => Matrix4x4.CreateTranslation(-Hinge) * Matrix4x4.CreateFromAxisAngle(Axis, Swing * share * MathF.PI / 180f) * Matrix4x4.CreateTranslation(Hinge);
    }

    /// <summary>Where a door is: its stretch along the side, the foot of its window and its handle.</summary>
    public struct CarDoor
    {
        /// <summary>-1 on the left, 1 on the right.</summary>
        public int Side;
        public float Front, Back, Low, Belt;
        public Vector3 Handle;
    }

    /// <summary>Where a number plate is: its face looks along -z before it is posed.</summary>
    public struct CarPlate
    {
        public Matrix4x4 Pose;

        /// <summary>The name of the part it is screwed to.</summary>
        public string On;
    }

    /// <summary>Where a cab or a patrol car shows on its side which one of the fleet it is: the figures look along -z before they are posed.</summary>
    public struct CarBadge
    {
        public Matrix4x4 Pose;

        /// <summary>The name of the part it is painted on.</summary>
        public string On;
        public float Height, Width;

        /// <summary>White on dark paint, not dark on light.</summary>
        public bool Pale;
    }

    /// <summary>A simple solid around a stretch of a vehicle, for the physics: the corners of a convex body.</summary>
    public sealed class CarSolid
    {
        public string Name;
        public Vector3[] Points;

        /// <summary>The faces of the hull round the points, three corners each, seen from outside.</summary>
        public int[] Faces()
        {
            // No four of them may lie in one plane: each is moved by a hair.
            var at = new Vector3[Points.Length];
            for (int i = 0; i < at.Length; i++) at[i] = Points[i] + new Vector3(CarDents.Hash(i, 1, 3) - 0.5f, CarDents.Hash(i, 2, 3) - 0.5f, CarDents.Hash(i, 3, 3) - 0.5f) * 0.0003f;
            // Four points that span a body, and then every other one that still lies outside pulls the skin over itself.
            Vector3 P(int i) => at[i];
            int b = Farthest(q => (P(q) - P(0)).Length()), c = Farthest(q => Vector3.Cross(P(b) - P(0), P(q) - P(0)).Length());
            Vector3 up = Vector3.Cross(P(b) - P(0), P(c) - P(0));
            int d = Farthest(q => MathF.Abs(Vector3.Dot(P(q) - P(0), up)));
            if (Vector3.Dot(P(d) - P(0), up) > 0f) (b, c) = (c, b);
            var faces = new List<(int A, int B, int C)> { (0, b, c), (0, d, b), (b, d, c), (c, d, 0) };
            var edges = new List<(int From, int To)>();
            for (int q = 1; q < Points.Length; q++)
            {
                if (q == b || q == c || q == d) continue;
                edges.Clear();
                for (int i = faces.Count - 1; i >= 0; i--)
                {
                    (int fa, int fb, int fc) = faces[i];
                    if (Vector3.Dot(P(q) - P(fa), Vector3.Normalize(Vector3.Cross(P(fb) - P(fa), P(fc) - P(fa)))) < 2e-6f) continue;
                    faces.RemoveAt(i);
                    foreach ((int from, int to) in new[] { (fa, fb), (fb, fc), (fc, fa) })
                        if (!edges.Remove((to, from))) edges.Add((from, to));
                }
                foreach ((int from, int to) in edges) faces.Add((from, to, q));
            }
            var corners = new int[faces.Count * 3];
            for (int i = 0; i < faces.Count; i++) (corners[i * 3], corners[i * 3 + 1], corners[i * 3 + 2]) = faces[i];
            return corners;
        }

        private int Farthest(Func<int, float> far)
        {
            int best = 0;
            for (int i = 1; i < Points.Length; i++)
                if (far(i) > far(best)) best = i;
            return best;
        }
    }

    /// <summary>Where things are on a vehicle, measured on its model: what the hands, the lamps, the physics and the camera of the game go by.</summary>
    public sealed class CarFigures
    {
        /// <summary>The middle of each wheel: front left, front right, rear left, rear right.</summary>
        public Vector3[] Wheels;
        public float WheelRadius;

        /// <summary>The floor under the driver's seat, and where the driver's eyes are.</summary>
        public Vector3 Seat, Eye;

        /// <summary>The middle of the steering wheel or handlebar, the reach of the hands on it, and how far it leans from the upright, in degrees.</summary>
        public Vector3 SteeringWheel;
        public float SteeringRadius, SteeringLean;

        public CarDoor[] Doors = Array.Empty<CarDoor>();

        /// <summary>Its number plates: the one in front, if it has one, and the one behind.</summary>
        public CarPlate[] Plates = Array.Empty<CarPlate>();

        /// <summary>The numbers on the sides of a vehicle of a fleet, left and right.</summary>
        public CarBadge[] Badges = Array.Empty<CarBadge>();
        public Vector3 Filler, Glovebox;

        /// <summary>Where the chain is hooked in, and the open end of the exhaust.</summary>
        public Vector3 HitchFront, HitchRear, Exhaust;

        /// <summary>Where a light bar stands on the roof; the front of the bonnet's middle line, where an ornament stands.</summary>
        public Vector3 RoofMount, BonnetTip;

        /// <summary>Where a hand takes the bonnet and the lid of the boot.</summary>
        public Vector3 BonnetHand, LidHand;

        /// <summary>Where that point of the lid (of a pair of doors, the left one) is while it stands open.</summary>
        public Vector3 LidOpen;

        /// <summary>How far behind the tail the lid, tailgate or rear doors get while they swing.</summary>
        public float LidSweep;

        /// <summary>The bonnet reaches back to here; the boot, bed or load door forward to here; both not below that height.</summary>
        public float BonnetBack, LidFront, BonnetLow, LidLow;

        /// <summary>The ends and the half width of the body without what is bolted to it; the height of its roof.</summary>
        public float Nose, Tail, Side, Roof;

        /// <summary>The space inside that the rain does not reach.</summary>
        public Vector3 CabinLow, CabinHigh;

        /// <summary>The middle of each lamp by <see cref="CarLight"/>, in front and behind; null where there is none.</summary>
        public readonly Vector3?[] FrontLamps = new Vector3?[Lights], RearLamps = new Vector3?[Lights];
        public const int Lights = 13;

        public readonly List<CarSolid> Solids = new List<CarSolid>();
    }

    /// <summary>A vehicle as it was drawn, at one level of detail.</summary>
    public sealed class CarModel
    {
        public string Visual;
        public int Level;
        public CarPart Body = new CarPart { Name = "Body" };

        /// <summary>Front left, front right, and the two behind them.</summary>
        public readonly List<CarPart> Doors = new List<CarPart>();
        public CarPart Bonnet, Glovebox;

        /// <summary>The boot lid, tailgate or flap; or the left and the right rear door.</summary>
        public readonly List<CarPart> Lids = new List<CarPart>();

        /// <summary>The light bar of the vehicles that are built for one: a part by itself, for it can be taken off.</summary>
        public CarPart Bar;

        /// <summary>
        /// Near by, what turns while somebody drives: the steering wheel or handlebar (<see cref="Steering"/>), and the needles of the
        /// two large dials (<see cref="Speed"/>, <see cref="Revs"/>) and of the small one for the tank (<see cref="Fuel"/>). Each lies as it stands with the wheel straight and at nought.
        /// </summary>
        public readonly List<CarPart> Turning = new List<CarPart>();
        public const string Steering = "Steering", Speed = "Speed", Revs = "Revs", Fuel = "Fuel";

        /// <summary>A wheel of the left and of the right side, turning about x at the origin.</summary>
        public CarPart WheelLeft, WheelRight;

        /// <summary>The stretch of the body's faces, by their corners, that is writing: too fine for the mesh of few faces beyond the farthest level.</summary>
        public (int From, int Count) Written;

        public CarFigures Figures;

        /// <summary>The space it takes up with everything shut, its wheels included.</summary>
        public void Bounds(out Vector3 low, out Vector3 high)
        {
            low = new Vector3(float.MaxValue);
            high = new Vector3(float.MinValue);
            foreach (CarPart p in Parts())
            {
                if (p.Mesh.Empty) continue;
                p.Mesh.Bounds(out Vector3 l, out Vector3 h);
                low = Vector3.Min(low, l);
                high = Vector3.Max(high, h);
            }
            if (Bar != null)
            {
                Bar.Mesh.Bounds(out Vector3 _, out Vector3 h);
                high.Y = MathF.Max(high.Y, h.Y);
            }
            if (WheelLeft == null) return;
            foreach (Vector3 at in Figures.Wheels)
            {
                (at.X < 0f ? WheelLeft : WheelRight).Mesh.Bounds(out Vector3 l, out Vector3 h);
                low = Vector3.Min(low, l + at);
                high = Vector3.Max(high, h + at);
            }
        }

        /// <summary>The body and what opens on it.</summary>
        public IEnumerable<CarPart> Parts()
        {
            yield return Body;
            foreach (CarPart p in Doors) yield return p;
            if (Bonnet != null) yield return Bonnet;
            foreach (CarPart p in Lids) yield return p;
            if (Glovebox != null) yield return Glovebox;
        }

        /// <summary>Everything in one mesh with all of it shut and at rest, with or without the wheels.</summary>
        public CarMesh Whole(bool wheels)
        {
            var m = new CarMesh();
            foreach (CarPart p in Parts()) m.Add(p.Mesh);
            foreach (CarPart p in Turning) m.Add(p.Mesh);
            if (!wheels || WheelLeft == null) return m;
            foreach (Vector3 at in Figures.Wheels) m.Add((at.X < 0f ? WheelLeft : WheelRight).Mesh.Moved(Matrix4x4.CreateTranslation(at)));
            return m;
        }
    }
}
