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

    /// <summary>A simple solid around a stretch of a vehicle, for the physics: the corners of a convex body.</summary>
    public sealed class CarSolid
    {
        public string Name;
        public Vector3[] Points;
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
        public Vector3 Filler, Glovebox;

        /// <summary>Where the chain is hooked in, and the open end of the exhaust.</summary>
        public Vector3 HitchFront, HitchRear, Exhaust;

        /// <summary>Where a light bar stands on the roof; the front of the bonnet's middle line, where an ornament stands.</summary>
        public Vector3 RoofMount, BonnetTip;

        /// <summary>Where a hand takes the bonnet and the lid of the boot.</summary>
        public Vector3 BonnetHand, LidHand;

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

        /// <summary>A wheel of the left and of the right side, turning about x at the origin.</summary>
        public CarPart WheelLeft, WheelRight;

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

        public IEnumerable<CarPart> Parts()
        {
            yield return Body;
            foreach (CarPart p in Doors) yield return p;
            if (Bonnet != null) yield return Bonnet;
            foreach (CarPart p in Lids) yield return p;
            if (Glovebox != null) yield return Glovebox;
        }

        /// <summary>Everything in one mesh with all of it shut, with or without the wheels.</summary>
        public CarMesh Whole(bool wheels)
        {
            var m = new CarMesh();
            foreach (CarPart p in Parts()) m.Add(p.Mesh);
            if (!wheels || WheelLeft == null) return m;
            foreach (Vector3 at in Figures.Wheels) m.Add((at.X < 0f ? WheelLeft : WheelRight).Mesh.Moved(Matrix4x4.CreateTranslation(at)));
            return m;
        }
    }
}
