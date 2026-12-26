using System;
using System.Collections.Generic;
using Afterfall.Core;

namespace Afterfall.Domain.Vehicles
{
    /// <summary>The lamps at a vehicle's corners.</summary>
    [Flags]
    public enum CarLamps
    {
        None = 0,
        HeadLeft = 1,
        HeadRight = 2,
        TailLeft = 4,
        TailRight = 8
    }

    /// <summary>
    /// The marks crashes leave: where a vehicle was hit and how deep it went in. Each is one number, so a save keeps a car's whole
    /// story in a line. They break the lamps beside them and are hammered out with the body's repairs.
    /// </summary>
    public static class DentRules
    {
        /// <summary>The most marks a vehicle keeps: a new one takes the place of the slightest.</summary>
        public const int Most = 24;

        /// <summary>Metres a second from which a hit leaves a mark, and metres of the deepest one.</summary>
        public const float MarkFrom = 5f, Deepest = 0.25f;

        /// <summary>Hits this near to an old mark make it deeper instead of leaving another.</summary>
        private const float Near = 0.35f;

        /// <summary>How near a mark breaks a lamp, and how deep it must be.</summary>
        private const float LampReach = 0.55f, LampDepth = 0.045f;

        private const float Step = 0.02f, Height = 0.01f, Fine = 0.002f;

        /// <summary>Condition of the body below which the windscreen is cracked, and below which it is crazed all over.</summary>
        public const float Cracked = 50f, Crazed = 25f;

        /// <summary>Condition of the engine below which it smokes under the hood, and below which it smokes badly.</summary>
        public const float Smokes = 30f, SmokesBadly = 15f;

        public static float DepthAt(float speed) => speed < MarkFrom ? 0f : Math.Min(Deepest, 0.03f + (speed - MarkFrom) * 0.015f);

        /// <summary>Half the width a mark can lie at (in steps), and how far the ends of a long vehicle are drawn in to fit the byte.</summary>
        private const int Across = 63, DrawnIn = 64;

        /// <summary>
        /// A mark as one number: across and along in steps of 2 cm, up in centimetres, deep in steps of 2 mm. A byte reaches 2.5 m
        /// along: beyond that, at the ends of a van, the mark is written further in and its place across moved out of the range any
        /// vehicle is wide, which tells them apart.
        /// </summary>
        public static int Pack(Vec3 at, float depth)
        {
            int x = Math.Max(-Across, Math.Min(Across, (int)Math.Round(at.X / Step))), z = (int)Math.Round(at.Z / Step);
            if (z < -128 || z > 127)
            {
                z = Math.Sign(z) * Math.Min(127, Math.Abs(z) - DrawnIn);
                x += x < 0 ? -DrawnIn : DrawnIn;
            }
            return (x + 128) | Byte(at.Y / Height) << 8 | (z + 128) << 16 | Byte(depth / Fine) << 24;
        }

        public static Vec3 At(int dent)
        {
            int x = (dent & 255) - 128, z = (dent >> 16 & 255) - 128;
            if (Math.Abs(x) >= DrawnIn)
            {
                x -= Math.Sign(x) * DrawnIn;
                z += Math.Sign(z) * DrawnIn;
            }
            return new Vec3(x * Step, (dent >> 8 & 255) * Height, z * Step);
        }
        public static float Depth(int dent) => (dent >> 24 & 255) * Fine;

        private static int Byte(float v) => Math.Max(0, Math.Min(255, (int)Math.Round(v)));

        /// <summary>
        /// The way a mark goes in: from the end or the side it is on, a little of both at a corner, never up or down.
        /// </summary>
        public static Vec3 Inward(Vec3 at, VehicleDefinition def)
        {
            float x = at.X / (def.SizeX * 0.5f), z = at.Z / (def.SizeZ * 0.5f);
            // The nearer face counts most.
            x = x * x * x;
            z = z * z * z;
            float length = (float)Math.Sqrt(x * x + z * z);
            return length < 0.01f ? new Vec3(0f, 0f, 0f) : new Vec3(-x / length, 0f, -z / length);
        }

        /// <summary>A hit at a point of the vehicle (its own frame, metres) leaves its mark.</summary>
        public static void Add(VehicleState v, VehicleDefinition def, Vec3 at, float speed)
        {
            float depth = DepthAt(speed);
            if (depth <= 0f || def == null) return;
            at = new Vec3(Clamp(at.X, def.SizeX * 0.5f), Math.Max(0.2f, Math.Min(def.SizeY, at.Y)), Clamp(at.Z, def.SizeZ * 0.5f));
            for (int i = 0; i < v.Dents.Count; i++)
            {
                if (Vec3.Distance(At(v.Dents[i]), at) > Near) continue;
                v.Dents[i] = Pack(At(v.Dents[i]), Math.Min(Deepest, Math.Max(depth, Depth(v.Dents[i])) + 0.3f * Math.Min(depth, Depth(v.Dents[i]))));
                return;
            }
            if (v.Dents.Count >= Most)
            {
                int least = Slightest(v.Dents);
                if (Depth(v.Dents[least]) >= depth) return;
                v.Dents.RemoveAt(least);
            }
            v.Dents.Add(Pack(at, depth));
        }

        /// <summary>One repair of the body: the worse half of the marks comes out, and all of them once the body is as good as new.</summary>
        public static void Hammer(VehicleState v)
        {
            int left = v.Body >= 95f ? 0 : v.Dents.Count / 2;
            while (v.Dents.Count > left)
            {
                int worst = 0;
                for (int i = 1; i < v.Dents.Count; i++)
                    if (Depth(v.Dents[i]) > Depth(v.Dents[worst])) worst = i;
                v.Dents.RemoveAt(worst);
            }
        }

        /// <summary>The lamps that are smashed.</summary>
        public static CarLamps Broken(VehicleState v, VehicleDefinition def)
        {
            CarLamps broken = CarLamps.None;
            foreach (int dent in v.Dents)
            {
                if (Depth(dent) < LampDepth) continue;
                Vec3 at = At(dent);
                for (int i = 0; i < 4; i++)
                    if (Vec3.Distance(LampAt(def, (CarLamps)(1 << i)), at) < LampReach) broken |= (CarLamps)(1 << i);
            }
            return broken;
        }

        /// <summary>Where a lamp is on the vehicle. A quad bike has one of each in the middle, and both names mean it.</summary>
        public static Vec3 LampAt(VehicleDefinition def, CarLamps lamp)
        {
            bool head = lamp == CarLamps.HeadLeft || lamp == CarLamps.HeadRight, left = lamp == CarLamps.HeadLeft || lamp == CarLamps.TailLeft;
            if (def.Category == VehicleCategory.Atv) return new Vec3(0f, 0.76f, def.SizeZ * (head ? 0.5f : -0.5f));
            (float x, float y) = head ? HeadOf(def.Visual) : TailOf(def.Visual);
            return new Vec3(left ? -x : x, y, def.SizeZ * (head ? 0.5f : -0.5f));
        }

        /// <summary>How far from the middle and how high the lamps of each body are (measured on the models; CarShapeTests holds them to it).</summary>
        private static (float X, float Y) HeadOf(string visual)
        {
            switch (visual)
            {
                case "hatchback": return (0.56f, 0.65f);
                case "wagon": return (0.6f, 0.7f);
                case "suv": return (0.63f, 0.885f);
                case "pickup": return (0.62f, 0.75f);
                case "van": return (0.61f, 0.75f);
                case "police": return (0.62f, 0.7f);
                case "ambulance": return (0.62f, 0.78f);
                default: return (0.6f, 0.65f);
            }
        }

        private static (float X, float Y) TailOf(string visual)
        {
            switch (visual)
            {
                case "hatchback": return (0.68f, 0.8f);
                case "wagon": return (0.74f, 0.78f);
                case "suv": return (0.82f, 0.92f);
                case "pickup": return (0.81f, 0.78f);
                case "van": return (0.88f, 0.98f);
                case "ambulance": return (0.93f, 0.9f);
                default: return (0.68f, 0.8f);
            }
        }

        private static int Slightest(List<int> dents)
        {
            int least = 0;
            for (int i = 1; i < dents.Count; i++)
                if (Depth(dents[i]) < Depth(dents[least])) least = i;
            return least;
        }

        private static float Clamp(float x, float most) => Math.Max(-most, Math.Min(most, x));
    }
}
