using System;
using System.Collections.Generic;
using System.Numerics;
using static Afterfall.Presentation.Art.CarWork;

namespace Afterfall.Presentation.Art
{
    /// <summary>The ten bodies of the Kessel Basin, drawn after no maker's car: what stood in the streets from the late eighties on.</summary>
    internal static partial class CarPlans
    {
        public static readonly string[] Visuals = { "sedan", "hatchback", "wagon", "suv", "pickup", "van", "taxi", "police", "ambulance", "atv" };

        public static readonly Coat Paint = new Coat(CarStuff.Paint, 1f, 1f, 1f, 0.35f);
        public static readonly Coat Black = new Coat(CarStuff.Plastic, 0.022f, 0.022f, 0.024f);
        public static readonly Coat Grey = new Coat(CarStuff.Plastic, 0.075f, 0.077f, 0.08f);
        public static readonly Coat Chrome = new Coat(CarStuff.Chrome, 0.62f, 0.63f, 0.65f, 0.15f);
        public static readonly Coat Rubber = new Coat(CarStuff.Rubber, 0.016f, 0.016f, 0.017f);
        public static readonly Coat Under = new Coat(CarStuff.Under, 0.03f, 0.028f, 0.026f, 0.6f);
        public static readonly Coat Steel = new Coat(CarStuff.Steel, 0.2f, 0.2f, 0.21f, 0.5f);
        public static readonly Coat Red = new Coat(CarStuff.Lens, 0.42f, 0.012f, 0.01f);
        public static readonly Coat Amber = new Coat(CarStuff.Lens, 0.75f, 0.2f, 0.01f);
        public static readonly Coat White = new Coat(CarStuff.Lens, 0.55f, 0.55f, 0.56f);
        public static readonly Coat Clear = new Coat(CarStuff.Glass, 0.9f, 0.93f, 0.95f);
        public static readonly Coat Glass = new Coat(CarStuff.Glass, 0.42f, 0.5f, 0.47f);
        public static readonly Coat Bowl = new Coat(CarStuff.Bowl, 0.75f, 0.76f, 0.78f);

        public static CarPlan Of(string visual)
        {
            switch (visual)
            {
                case "hatchback": return Hatchback();
                case "wagon": return Wagon();
                case "suv": return OffRoader();
                case "pickup": return Pickup();
                case "van": return Van();
                case "taxi": return Taxi();
                case "police": return Police();
                case "ambulance": return Ambulance();
                case "atv": return Quad();
                default: return Sedan();
            }
        }

        // ---------------------------------------------------------------- pieces of plans

        /// <summary>The section of a bumper from its foot up: how far it stands out, and from which to which height.</summary>
        private static Vector2[] Bumper(float low, float high, float outs) => new[]
        {
            V(-0.07f, low - 0.02f), V(-0.02f, low - 0.012f), V(outs * 0.45f, low + 0.01f), V(outs * 0.85f, low + 0.055f), V(outs, low + 0.11f), V(outs, (low + high) * 0.5f),
            V(outs * 0.98f, high - 0.055f), V(outs * 0.8f, high - 0.018f), V(outs * 0.45f, high - 0.003f), V(-0.05f, high + 0.004f)
        };

        /// <summary>A beam of a bumper, as older cars and trucks carry it before the body.</summary>
        private static Vector2[] Beam(float low, float high, float outs) => new[]
        {
            V(-0.05f, low + 0.01f), V(outs * 0.7f, low), V(outs * 0.95f, low + 0.012f), V(outs, low + 0.03f), V(outs * 0.94f, (low + high) * 0.5f), V(outs, high - 0.03f), V(outs * 0.95f, high - 0.012f), V(outs * 0.7f, high), V(-0.05f, high - 0.005f)
        };

        /// <summary>Steps of the nets near by: a lower body, and a cabin on it.</summary>
        private static CarShell Net(CarShell s, bool cabin)
        {
            s.Front = s.Back = cabin ? 5 : 6;
            s.Corner = cabin ? 4 : 5;
            s.Side = cabin ? 10 : 24;
            s.Rows = cabin ? 5 : 8;
            s.Edge = cabin ? 3 : 2;
            s.Across = 5;
            return s;
        }

        /// <summary>Where the front edge of the cabin's side runs at a height.</summary>
        private static float FrontPost(CarPlan p, float y)
        {
            float low = p.TopLine.At(p.Upper.Foot.FrontSide), high = p.RoofLine.At(p.Upper.Top.FrontSide);
            return Mix(p.Upper.Foot.FrontSide, p.Upper.Top.FrontSide, (y - low) / (high - low));
        }

        private static float BackPost(CarPlan p, float y)
        {
            float low = p.TopLine.At(p.Upper.Foot.BackSide), high = p.RoofLine.At(p.Upper.Top.BackSide);
            return Mix(p.Upper.Foot.BackSide, p.Upper.Top.BackSide, (y - low) / (high - low));
        }

        /// <summary>
        /// A front door: from the wing to a post that leans back by some centimetres, its window behind the sloping post of the
        /// screen. Over a front wheel its edge follows the arch.
        /// </summary>
        private static DoorPlan Fore(CarPlan p, float post, float lean, float low, float high)
        {
            float belt = p.TopLine.At(post + 0.3f), front = FrontPost(p, belt) - 0.035f, slope = (FrontPost(p, belt) - FrontPost(p, high)) / (high - belt), wide = 0.062f * MathF.Sqrt(1f + slope * slope);
            var o = new List<Vector3>();
            float round = p.Arch + 0.05f, behind = p.FrontAxle - round;
            if (front > behind)
            {
                float a0 = MathF.Acos(Math.Clamp((front - p.FrontAxle) / round, -1f, 1f)) * 180f / MathF.PI;
                o.Add(new Vector3(behind, low, 0.03f));
                for (int i = 0; i <= 12; i++) o.Add(On(p.FrontAxle, p.Radius, round, Mix(180f, a0, i / 12f)));
            }
            else o.Add(new Vector3(front, low, 0.05f));
            o.Add(new Vector3(front, belt + 0.02f, 0.03f));
            o.Add(new Vector3(FrontPost(p, high) - 0.02f, high, 0.04f));
            o.Add(new Vector3(post - lean, high + 0.012f, 0.012f));
            o.Add(new Vector3(post, belt + 0.02f, 0.02f));
            o.Add(new Vector3(post, low, 0.05f));
            return new DoorPlan
            {
                Region = Round(3, o.ToArray()),
                Window = Round(4, new Vector3(FrontPost(p, belt + 0.03f) - wide - 0.02f, belt + 0.036f, 0.02f), new Vector3(FrontPost(p, high - 0.045f) - wide * 0.75f, high - 0.045f, 0.045f), new Vector3(post - lean + 0.05f, high - 0.036f, 0.02f), new Vector3(post + 0.045f, belt + 0.032f, 0.015f)),
                HingeZ = front, HandleZ = post + 0.13f, HandleY = belt - 0.115f
            };
        }

        /// <summary>A back door between two posts; its lower corner follows the wheel arch.</summary>
        private static DoorPlan Aft(CarPlan p, float post, float lean, float low, float high, float back, float backHigh, float glass = 0.07f)
        {
            float belt = p.TopLine.At(post - 0.3f), round = p.Arch + 0.05f;
            var o = new List<Vector3> { new Vector3(post, low, 0.05f), new Vector3(post, belt + 0.02f, 0.02f), new Vector3(post - lean, high + 0.012f, 0.012f), new Vector3(backHigh, high - 0.004f, 0.06f), new Vector3(back, belt + 0.02f, 0.05f) };
            float a0 = MathF.Acos(Math.Clamp((back - p.RearAxle) / round, -1f, 1f)) * 180f / MathF.PI;
            for (int i = 0; i <= 12; i++) o.Add(On(p.RearAxle, p.Radius, round, Mix(a0, 0f, i / 12f)));
            o.Add(new Vector3(p.RearAxle + round, low, 0.03f));
            return new DoorPlan
            {
                Region = Round(3, o.ToArray()),
                Window = Round(4, new Vector3(post - 0.058f, belt + 0.032f, 0.015f), new Vector3(post - lean - 0.058f, high - 0.036f, 0.02f), new Vector3(backHigh + glass, high - 0.048f, 0.05f), new Vector3(back + glass + 0.015f, belt + 0.036f, 0.025f)),
                HingeZ = post, HandleZ = MathF.Max(back, p.RearAxle + round * 0.72f) + 0.14f, HandleY = belt - 0.1f
            };
        }

        private static Vector3 On(float z, float y, float r, float degrees) => new Vector3(z + MathF.Cos(degrees * MathF.PI / 180f) * r, y + MathF.Sin(degrees * MathF.PI / 180f) * r, 0f);

        /// <summary>The dark post between the windows of two doors.</summary>
        private static Vector2[] Post(DoorPlan front, DoorPlan back)
        {
            Vector2[] a = front.Window, b = back.Window;
            // The hind edge of the one window and the front edge of the next: their lowest and highest points towards each other.
            Vector2 a0 = Far(a, V(-1f, -0.6f)), a1 = Far(a, V(-1f, 0.6f)), b0 = Far(b, V(1f, -0.6f)), b1 = Far(b, V(1f, 0.6f));
            return new[] { a0, a1, b1, b0 };
        }

        private static Vector2 Far(Vector2[] o, Vector2 way)
        {
            Vector2 best = o[0];
            foreach (Vector2 q in o)
                if (Vector2.Dot(q, way) > Vector2.Dot(best, way)) best = q;
            return best;
        }

        /// <summary>The outline of a bonnet from above: a hand's breadth inside the wings, along the nose, and along the foot of the windscreen.</summary>
        private static Vector2[] Hood(CarPlan p, float front, float back, float edge, float cowl)
        {
            var o = new List<Vector2>();
            for (int i = 0; i <= 8; i++)
            {
                float x = -front * i / 8f;
                o.Add(V(x, p.NoseAt(x) - p.Lower.In(Vector2.UnitY, p.TopLine.At(p.Lower.Foot.Front)) - edge));
            }
            for (int i = 1; i < 6; i++) o.Add(V(-front - (back - front) * MathF.Sin(i * MathF.PI / 12f), Mix(o[8].Y - 0.02f, p.ScreenAt(back) + cowl, i / 5f)));
            for (int i = 0; i <= 8; i++)
            {
                float x = -back * (1f - i / 8f);
                o.Add(V(x, p.ScreenAt(x) + cowl));
            }
            return Both(o.ToArray());
        }

        /// <summary>The outline of a boot lid from above; it runs on over the edge of the tail.</summary>
        private static Vector2[] Boot(CarPlan p, float half, float gap)
        {
            var o = new List<Vector2>();
            CarLoop f = p.Upper.Foot;
            float hb = f.HalfAt(f.BackSide);
            for (int i = 0; i <= 8; i++)
            {
                float x = -half * i / 8f;
                o.Add(V(x, f.Back + (f.BackSide - f.Back) * x * x / (hb * hb) - gap));
            }
            o.Add(V(-half, -4f));
            return Both(o.ToArray());
        }

        /// <summary>Half the width of the cabin's back at its foot, at a stretch round from its middle.</summary>
        private static float BackHalf(CarPlan p, float stretch)
        {
            Vector2[] o = p.Upper.Foot.Points(12, 12, 12, 12, out float[] at);
            for (int i = 1; i < o.Length; i++)
                if (at[i] >= 5f - stretch) return -Mix(o[i - 1].X, o[i].X, (5f - stretch - at[i - 1]) / (at[i] - at[i - 1]));
            return 0f;
        }

        /// <summary>A tailgate: narrower below, where the lamps are, and round the corners of the cabin above.</summary>
        private static void Gate(CarPlan p, float half, float low, float round, float stretch, float top)
        {
            float belt = p.TopLine.At(p.Tail) - p.Lower.BackEdge - 0.012f, wide = BackHalf(p, stretch);
            p.LidBack = Both(Halved(Round(4, new Vector3(-half, low, round), new Vector3(-half, belt - 0.02f, 0.015f), new Vector3(-wide, belt + 0.005f, 0.01f), new Vector3(-wide, belt + 0.4f, 0f), new Vector3(wide, belt + 0.4f, 0f), new Vector3(wide, belt + 0.005f, 0.01f), new Vector3(half, belt - 0.02f, 0.015f), new Vector3(half, low, round))));
            p.LidHigh = Pane(-stretch, -0.5f, stretch, top, 0f);
        }

        private static Vector2[] Halved(Vector2[] o)
        {
            var left = new List<Vector2>();
            foreach (Vector2 q in o)
                if (q.X < 0f) left.Add(q);
            return left.ToArray();
        }

        /// <summary>A lamp cover between two places round the body and two heights.</summary>
        private static LampPlan Cover(Coat coat, CarLight light, float from, float to, float low, float high, float round = 0.012f, float slant = 0f) => new LampPlan
        {
            Region = Round(3, new Vector3(from, low, round), new Vector3(from, high, round), new Vector3(to + slant, high, round), new Vector3(to, low, round)), Cover = coat, Light = light
        };

        private static LampPlan Lamp(float from, float to, float low, float high, float size, params float[] at) => new LampPlan
        {
            Region = Pane(from, low, to, high, 0.014f, 3), Cover = Clear, Light = CarLight.HeadLeft, Bowl = 0.06f, BowlAt = at, BowlUp = (low + high) * 0.5f, BowlSize = size
        };

        private static float Mix(float a, float b, float t) => a + (b - a) * t;

        // ---------------------------------------------------------------- the bodies

        private static CarPlan Sedan()
        {
            var p = new CarPlan
            {
                Visual = "sedan", FrontAxle = 1.35f, RearAxle = -1.35f, HalfTrack = 0.78f, Radius = 0.32f, Tyre = 0.19f, Arch = 0.375f, Rim = RimStyle.Capped,
                SillLine = new CarCurve(-2.2f, 0.3f, -1.6f, 0.23f, 1.6f, 0.21f, 2.2f, 0.25f),
                TopLine = new CarCurve(-2.2f, 0.93f, -2.0f, 0.965f, -1.5f, 0.965f, -0.9f, 0.95f, 0f, 0.93f, 0.9f, 0.9f, 1.4f, 0.86f, 1.9f, 0.785f, 2.2f, 0.72f),
                CrownLine = new CarCurve(-2.2f, 0.03f, -1.2f, 0.03f, 0.9f, 0.04f, 1.6f, 0.06f, 2.2f, 0.035f),
                RoofLine = new CarCurve(-1.1f, 1.375f, -0.7f, 1.405f, -0.25f, 1.413f, 0.1f, 1.4f, 0.32f, 1.375f), RoofCrown = 0.035f,
                Lower = Net(new CarShell
                {
                    Foot = new CarLoop { Front = 2.2f, FrontSide = 2.03f, Back = -2.21f, BackSide = -2.1f, RoundFront = 0.24f, RoundBack = 0.2f, Half = new CarCurve(-2.2f, 0.82f, -1.35f, 0.885f, 0f, 0.892f, 1.35f, 0.882f, 2.2f, 0.8f) },
                    SideIn = new CarCurve(0.2f, 0.06f, 0.3f, 0.022f, 0.45f, 0.004f, 0.6f, 0f, 0.78f, 0.004f, 0.8f, 0.012f, 0.96f, 0.042f), Creases = new[] { 0.78f, 0.8f },
                    FrontIn = new CarCurve(0.25f, 0.1f, 0.42f, 0.03f, 0.58f, 0.01f, 0.72f, 0.045f, 0.78f, 0.07f), BackIn = new CarCurve(0.3f, 0.09f, 0.5f, 0.02f, 0.65f, 0f, 0.85f, 0.025f, 0.98f, 0.06f),
                    SideEdge = 0.06f, FrontEdge = 0.05f, BackEdge = 0.05f
                }, false),
                Upper = Net(new CarShell
                {
                    Foot = new CarLoop { Front = 1.08f, FrontSide = 0.9f, Back = -1.66f, BackSide = -1.54f, HalfFront = 0.745f, HalfMiddle = 0.8f, HalfBack = 0.71f, RoundFront = 0.1f, RoundBack = 0.17f },
                    Top = new CarLoop { Front = 0.33f, FrontSide = 0.22f, Back = -1.12f, BackSide = -1.04f, HalfFront = 0.56f, HalfMiddle = 0.6f, HalfBack = 0.55f, RoundFront = 0.1f, RoundBack = 0.13f },
                    SideOut = 0.028f, FrontOut = 0.02f, BackOut = 0.02f, SideEdge = 0.075f, FrontEdge = 0.05f, BackEdge = 0.06f
                }, true),
                Windscreen = Pane(-1.02f, 0.07f, 1.02f, 0.9f, 0.09f), RearPane = Pane(-0.99f, 0.08f, 0.99f, 0.88f, 0.1f),
                Back = BackDoor.Lid, LidHinge = V(0f, 0.98f, -1.62f), BonnetHinge = V(0f, 0.92f, 1.08f),
                Filler = V(0.9f, 0.82f, -1.72f), Flap = Pane(-1.8f, 0.745f, -1.64f, 0.895f, 0.03f), Seat = V(-0.38f, 0.2f, -0.02f), RearSeatZ = -0.92f, FloorY = 0.236f, CabinBack = -1.42f, DashZ = 0.62f, SteeringWheel = V(-0.38f, 0.92f, 0.42f),
                MirrorZ = 0.64f, MirrorY = 1.03f, StripLow = 0.47f, StripHigh = 0.535f, Strip = Black, PlateText = "KB 48 217"
            };
            p.Joined();
            p.Doors = new[] { Fore(p, -0.13f, 0.04f, 0.27f, 1.38f), Aft(p, -0.13f, 0.04f, 0.27f, 1.38f, -1.16f, -0.93f) };
            p.Posts = new[] { Post(p.Doors[0], p.Doors[1]) };
            p.Bonnet = Hood(p, 0.68f, 0.735f, 0.045f, 0.035f);
            p.LidTop = Boot(p, 0.665f, 0.05f);
            p.LidBack = Round(3, new Vector3(-0.665f, 1.2f, 0f), new Vector3(0.665f, 1.2f, 0f), new Vector3(0.665f, 0.9f, 0f), new Vector3(0.43f, 0.88f, 0.03f), new Vector3(0.43f, 0.66f, 0.04f), new Vector3(-0.43f, 0.66f, 0.04f), new Vector3(-0.43f, 0.88f, 0.03f), new Vector3(-0.665f, 0.9f, 0f));
            p.FrontLamps = new[] { Lamp(0.43f, 0.79f, 0.6f, 0.703f, 0.044f, 0.52f, 0.67f), Cover(Amber, CarLight.TurnLeft, 0.8f, 1.01f, 0.6f, 0.7f, 0.012f, 0.04f) };
            p.RearLamps = new[] { Cover(Amber, CarLight.TurnLeft, 0.455f, 0.965f, 0.665f, 0.735f, 0.008f, 0.025f), Cover(Red, CarLight.BrakeLeft, 0.455f, 0.7f, 0.74f, 0.872f, 0.008f), Cover(Red, CarLight.TailLeft, 0.705f, 1f, 0.74f, 0.875f, 0.012f, 0.04f) };
            p.Grille = Pane(-0.41f, 0.605f, 0.41f, 0.7f, 0.015f);
            p.GrilleCoat = Black;
            p.FrontBumper = new BumperPlan { Section = Bumper(0.24f, 0.585f, 0.05f), Coat = Paint, StripLow = 0.45f, StripHigh = 0.51f, Strip = Black, Intake = Pane(-0.5f, 0.285f, 0.5f, 0.36f, 0.02f) };
            p.RearBumper = new BumperPlan { Section = Bumper(0.29f, 0.64f, 0.045f), Coat = Paint, StripLow = 0.47f, StripHigh = 0.54f, Strip = Black };
            return p;
        }

        /// <summary>The sedan's body as the cab company bought it: its own upright front, black bumpers, steel wheels.</summary>
        private static CarPlan Taxi()
        {
            CarPlan p = Sedan();
            p.Visual = "taxi";
            p.Rim = RimStyle.Steel;
            p.FrontLamps = new[] { Lamp(0.45f, 0.63f, 0.595f, 0.705f, 0.047f, 0.54f), Lamp(0.64f, 0.82f, 0.595f, 0.705f, 0.047f, 0.73f), Cover(Amber, CarLight.TurnLeft, 0.83f, 1.0f, 0.595f, 0.7f, 0.01f, 0.02f) };
            p.Grille = Pane(-0.43f, 0.59f, 0.43f, 0.712f, 0.012f);
            p.GrilleUpright = true;
            p.GrilleBars = 13;
            p.GrilleCoat = Chrome;
            p.FrontBumper = new BumperPlan { Section = Bumper(0.25f, 0.575f, 0.055f), Coat = Black, StripLow = 0.46f, StripHigh = 0.49f, Strip = Chrome };
            p.RearBumper = new BumperPlan { Section = Bumper(0.3f, 0.63f, 0.05f), Coat = Black, StripLow = 0.5f, StripHigh = 0.53f, Strip = Chrome };
            p.StripLow = p.StripHigh = 0f;
            p.MirrorCoat = Black;
            p.HandleCoat = Chrome;
            p.PlateText = "KT 3107";
            p.Cloth = new Coat(CarStuff.Trim, 0.035f, 0.03f, 0.027f);
            return p;
        }

        private static CarPlan Hatchback()
        {
            var p = new CarPlan
            {
                Visual = "hatchback", FrontAxle = 1.24f, RearAxle = -1.24f, HalfTrack = 0.74f, Radius = 0.3f, Tyre = 0.17f, Arch = 0.35f, Rim = RimStyle.Steel,
                SillLine = new CarCurve(-1.9f, 0.3f, -1.4f, 0.22f, 1.5f, 0.21f, 1.9f, 0.25f),
                TopLine = new CarCurve(-1.92f, 0.96f, -1.3f, 0.965f, -0.4f, 0.95f, 0.7f, 0.915f, 1.2f, 0.875f, 1.65f, 0.81f, 1.92f, 0.745f),
                CrownLine = new CarCurve(-1.9f, 0.02f, 0.7f, 0.035f, 1.4f, 0.05f, 1.9f, 0.03f),
                RoofLine = new CarCurve(-1.45f, 1.375f, -1.0f, 1.418f, -0.4f, 1.434f, 0f, 1.422f, 0.25f, 1.39f), RoofCrown = 0.032f,
                Lower = Net(new CarShell
                {
                    Foot = new CarLoop { Front = 1.925f, FrontSide = 1.8f, Back = -1.92f, BackSide = -1.83f, RoundFront = 0.17f, RoundBack = 0.17f, Half = new CarCurve(-1.9f, 0.785f, -1.24f, 0.838f, 0f, 0.842f, 1.24f, 0.832f, 1.9f, 0.765f) },
                    SideIn = new CarCurve(0.2f, 0.05f, 0.32f, 0.015f, 0.46f, 0f, 0.74f, 0.002f, 0.76f, 0.014f, 0.96f, 0.045f), Creases = new[] { 0.74f, 0.76f },
                    FrontIn = new CarCurve(0.25f, 0.08f, 0.42f, 0.02f, 0.6f, 0f, 0.76f, 0.03f), BackIn = new CarCurve(0.3f, 0.08f, 0.5f, 0.01f, 0.7f, 0f, 0.97f, 0.03f),
                    SideEdge = 0.045f, FrontEdge = 0.035f, BackEdge = 0.03f
                }, false),
                Upper = Net(new CarShell
                {
                    Foot = new CarLoop { Front = 0.92f, FrontSide = 0.76f, Back = -1.86f, BackSide = -1.77f, HalfFront = 0.7f, HalfMiddle = 0.752f, HalfBack = 0.7f, RoundFront = 0.09f, RoundBack = 0.14f },
                    Top = new CarLoop { Front = 0.25f, FrontSide = 0.14f, Back = -1.42f, BackSide = -1.35f, HalfFront = 0.545f, HalfMiddle = 0.585f, HalfBack = 0.55f, RoundFront = 0.09f, RoundBack = 0.12f },
                    SideOut = 0.024f, FrontOut = 0.018f, BackOut = 0.018f, SideEdge = 0.065f, FrontEdge = 0.045f, BackEdge = 0.05f
                }, true),
                Windscreen = Pane(-1.02f, 0.07f, 1.02f, 0.9f, 0.09f), RearPane = Pane(-0.94f, 0.14f, 0.94f, 0.86f, 0.1f),
                Back = BackDoor.Hatch, LidHinge = V(0f, 1.4f, -1.39f), BonnetHinge = V(0f, 0.93f, 0.92f), Open = true,
                Filler = V(0.85f, 0.84f, -1.45f), Flap = Pane(-1.53f, 0.79f, -1.38f, 0.92f, 0.06f), Seat = V(-0.36f, 0.2f, -0.02f), RearSeatZ = -0.86f, FloorY = 0.236f, CabinBack = -1.12f, DashZ = 0.56f, SteeringWheel = V(-0.36f, 0.92f, 0.4f),
                MirrorZ = 0.53f, MirrorY = 1.04f, StripLow = 0.44f, StripHigh = 0.5f, Strip = Black, PlateText = "NB 71 604", ExhaustX = -0.46f, PlateBackY = 0.74f, PlateFrontY = 0.44f,
                Cloth = new Coat(CarStuff.Cloth, 0.06f, 0.062f, 0.066f, 0f, CarLight.None, 0.5f)
            };
            p.Joined();
            p.Doors = new[] { Fore(p, -0.14f, 0.035f, 0.27f, 1.395f), Aft(p, -0.14f, 0.035f, 0.27f, 1.395f, -1.06f, -0.95f) };
            p.Panes = new[] { Round(4, new Vector3(-1.13f, 1.0f, 0.02f), new Vector3(-1.045f, 1.325f, 0.03f), new Vector3(-1.21f, 1.31f, 0.05f), new Vector3(-1.44f, 1.0f, 0.04f)) };
            p.Posts = new[] { Post(p.Doors[0], p.Doors[1]) };
            p.Bonnet = Hood(p, 0.68f, 0.69f, 0.035f, 0.032f);
            Gate(p, 0.56f, 0.6f, 0.05f, 1.45f, 0.97f);
            p.FrontLamps = new[] { Lamp(0.44f, 0.71f, 0.585f, 0.715f, 0.056f, 0.575f), Cover(Amber, CarLight.TurnLeft, 0.72f, 0.92f, 0.585f, 0.71f, 0.014f, 0.015f) };
            p.RearLamps = new[] { Cover(Red, CarLight.TailLeft, 0.6f, 0.93f, 0.8f, 0.93f, 0.012f, 0.02f), Cover(Amber, CarLight.TurnLeft, 0.6f, 0.92f, 0.715f, 0.795f, 0.008f), Cover(Red, CarLight.BrakeLeft, 0.6f, 0.76f, 0.625f, 0.71f, 0.008f), Cover(White, CarLight.Reverse, 0.765f, 0.91f, 0.625f, 0.71f, 0.008f) };
            p.Grille = Pane(-0.425f, 0.6f, 0.425f, 0.7f, 0.012f);
            p.GrilleBars = 4;
            p.GrilleCoat = Black;
            p.FrontBumper = new BumperPlan { Section = Bumper(0.24f, 0.57f, 0.05f), Coat = Grey, Intake = Pane(-0.42f, 0.285f, 0.42f, 0.37f, 0.02f) };
            p.RearBumper = new BumperPlan { Section = Bumper(0.29f, 0.6f, 0.05f), Coat = Grey };
            return p;
        }

        private static CarPlan Wagon()
        {
            var p = new CarPlan
            {
                Visual = "wagon", FrontAxle = 1.4f, RearAxle = -1.42f, HalfTrack = 0.78f, Radius = 0.32f, Tyre = 0.19f, Arch = 0.37f, Rim = RimStyle.Alloy,
                SillLine = new CarCurve(-2.3f, 0.31f, -1.7f, 0.23f, 1.7f, 0.22f, 2.3f, 0.27f),
                TopLine = new CarCurve(-2.32f, 0.95f, -1.4f, 0.96f, -0.4f, 0.945f, 0.95f, 0.925f, 1.5f, 0.895f, 2.0f, 0.85f, 2.32f, 0.8f),
                CrownLine = new CarCurve(-2.3f, 0.015f, 0.9f, 0.03f, 1.6f, 0.04f, 2.3f, 0.025f),
                RoofLine = new CarCurve(-2.1f, 1.41f, -1.5f, 1.443f, -0.5f, 1.452f, 0.1f, 1.44f, 0.42f, 1.405f), RoofCrown = 0.03f,
                Lower = Net(new CarShell
                {
                    Foot = new CarLoop { Front = 2.31f, FrontSide = 2.22f, Back = -2.32f, BackSide = -2.25f, RoundFront = 0.11f, RoundBack = 0.12f, Half = new CarCurve(-2.3f, 0.835f, -1.42f, 0.882f, 0f, 0.888f, 1.4f, 0.878f, 2.3f, 0.82f) },
                    SideIn = new CarCurve(0.22f, 0.045f, 0.32f, 0.012f, 0.46f, 0f, 0.705f, 0f, 0.72f, 0.012f, 0.96f, 0.035f), Creases = new[] { 0.705f, 0.72f },
                    FrontIn = new CarCurve(0.27f, 0.06f, 0.45f, 0.01f, 0.62f, 0f, 0.82f, 0.018f), BackIn = new CarCurve(0.3f, 0.07f, 0.5f, 0.01f, 0.7f, 0f, 0.97f, 0.03f),
                    SideEdge = 0.035f, FrontEdge = 0.025f, BackEdge = 0.03f
                }, false),
                Upper = Net(new CarShell
                {
                    Foot = new CarLoop { Front = 1.13f, FrontSide = 0.98f, Back = -2.27f, BackSide = -2.2f, HalfFront = 0.76f, HalfMiddle = 0.81f, HalfBack = 0.765f, RoundFront = 0.08f, RoundBack = 0.12f },
                    Top = new CarLoop { Front = 0.44f, FrontSide = 0.34f, Back = -2.08f, BackSide = -2.02f, HalfFront = 0.595f, HalfMiddle = 0.63f, HalfBack = 0.6f, RoundFront = 0.08f, RoundBack = 0.11f },
                    SideOut = 0.018f, FrontOut = 0.016f, BackOut = 0.014f, SideEdge = 0.05f, FrontEdge = 0.04f, BackEdge = 0.045f, Side = 14
                }, true),
                Windscreen = Pane(-1.03f, 0.07f, 1.03f, 0.9f, 0.08f), RearPane = Pane(-0.95f, 0.13f, 0.95f, 0.87f, 0.08f),
                Back = BackDoor.Hatch, LidHinge = V(0f, 1.43f, -2.05f), BonnetHinge = V(0f, 0.95f, 1.13f), Open = true, Rails = true,
                Filler = V(0.9f, 0.84f, -1.85f), Flap = Pane(-1.93f, 0.77f, -1.78f, 0.91f, 0.02f), Seat = V(-0.38f, 0.2f, -0.02f), RearSeatZ = -0.95f, FloorY = 0.236f, CabinBack = -1.24f, DashZ = 0.66f, SteeringWheel = V(-0.38f, 0.92f, 0.44f),
                MirrorZ = 0.72f, MirrorY = 1.03f, StripLow = 0.44f, StripHigh = 0.51f, Strip = Black, PlateText = "MB 30 958", ExhaustX = -0.55f, PlateBackY = 0.72f, PlateFrontY = 0.42f, HandleCoat = Chrome,
                Cloth = new Coat(CarStuff.Cloth, 0.11f, 0.08f, 0.055f), Fascia = new Coat(CarStuff.Trim, 0.075f, 0.055f, 0.04f), Carpet = new Coat(CarStuff.Cloth, 0.05f, 0.038f, 0.028f, 0f, CarLight.None, 1f)
            };
            p.Joined();
            p.Doors = new[] { Fore(p, -0.1f, 0.03f, 0.28f, 1.415f), Aft(p, -0.1f, 0.03f, 0.28f, 1.415f, -1.13f, -1.06f) };
            p.Panes = new[] { Round(4, new Vector3(-1.2f, 0.99f, 0.02f), new Vector3(-1.155f, 1.365f, 0.03f), new Vector3(-1.95f, 1.355f, 0.04f), new Vector3(-2.06f, 0.995f, 0.03f)) };
            p.Posts = new[] { Post(p.Doors[0], p.Doors[1]) };
            p.Bonnet = Hood(p, 0.74f, 0.755f, 0.03f, 0.032f);
            Gate(p, 0.61f, 0.6f, 0.03f, 1.45f, 0.97f);
            p.FrontLamps = new[] { Lamp(0.47f, 0.74f, 0.62f, 0.775f, 0.06f, 0.605f), Cover(Amber, CarLight.TurnLeft, 0.75f, 0.985f, 0.62f, 0.77f, 0.01f) };
            p.RearLamps = new[] { Cover(Red, CarLight.TailLeft, 0.65f, 0.95f, 0.8f, 0.925f, 0.01f), Cover(Amber, CarLight.TurnLeft, 0.65f, 0.95f, 0.715f, 0.795f, 0.006f), Cover(Red, CarLight.BrakeLeft, 0.65f, 0.95f, 0.625f, 0.71f, 0.01f) };
            p.Grille = Pane(-0.45f, 0.63f, 0.45f, 0.77f, 0.01f);
            p.GrilleBars = 6;
            p.GrilleCoat = Chrome;
            p.FrontBumper = new BumperPlan { Section = Beam(0.4f, 0.585f, 0.06f), Coat = Chrome, StripLow = 0.47f, StripHigh = 0.515f, Strip = Black };
            p.RearBumper = new BumperPlan { Section = Beam(0.4f, 0.585f, 0.055f), Coat = Chrome, StripLow = 0.47f, StripHigh = 0.515f, Strip = Black };
            return p;
        }

        private static CarPlan OffRoader()
        {
            var p = new CarPlan
            {
                Visual = "suv", FrontAxle = 1.4f, RearAxle = -1.4f, HalfTrack = 0.82f, Radius = 0.39f, Tyre = 0.235f, Arch = 0.47f, Rim = RimStyle.Alloy, ArchCoat = Black,
                SillLine = new CarCurve(-2.1f, 0.48f, -1.7f, 0.42f, 1.7f, 0.41f, 2.1f, 0.46f),
                TopLine = new CarCurve(-2.15f, 1.11f, 0f, 1.11f, 0.85f, 1.1f, 1.5f, 1.075f, 2.0f, 1.03f, 2.18f, 0.995f),
                CrownLine = new CarCurve(-2.1f, 0.015f, 0.8f, 0.025f, 1.5f, 0.035f, 2.1f, 0.02f),
                RoofLine = new CarCurve(-2.05f, 1.715f, -1.4f, 1.745f, -0.4f, 1.752f, 0.2f, 1.745f, 0.56f, 1.71f), RoofCrown = 0.028f,
                Lower = Net(new CarShell
                {
                    Foot = new CarLoop { Front = 2.17f, FrontSide = 2.08f, Back = -2.14f, BackSide = -2.09f, RoundFront = 0.13f, RoundBack = 0.12f, Half = new CarCurve(-2.1f, 0.875f, -1.4f, 0.91f, 0f, 0.912f, 1.4f, 0.905f, 2.1f, 0.86f) },
                    SideIn = new CarCurve(0.42f, 0.04f, 0.52f, 0.008f, 0.62f, 0f, 0.93f, 0f, 0.955f, 0.018f, 1.12f, 0.035f), Creases = new[] { 0.93f, 0.955f },
                    FrontIn = new CarCurve(0.46f, 0.05f, 0.6f, 0.01f, 0.75f, 0f, 1.02f, 0.02f), BackIn = new CarCurve(0.48f, 0.05f, 0.62f, 0f, 1.12f, 0.02f),
                    SideEdge = 0.045f, FrontEdge = 0.035f, BackEdge = 0.03f
                }, false),
                Upper = Net(new CarShell
                {
                    Foot = new CarLoop { Front = 1.02f, FrontSide = 0.92f, Back = -2.105f, BackSide = -2.06f, HalfFront = 0.8f, HalfMiddle = 0.835f, HalfBack = 0.81f, RoundFront = 0.08f, RoundBack = 0.11f },
                    Top = new CarLoop { Front = 0.6f, FrontSide = 0.52f, Back = -2.04f, BackSide = -2.0f, HalfFront = 0.7f, HalfMiddle = 0.725f, HalfBack = 0.705f, RoundFront = 0.08f, RoundBack = 0.1f },
                    SideOut = 0.012f, FrontOut = 0.014f, BackOut = 0.01f, SideEdge = 0.05f, FrontEdge = 0.045f, BackEdge = 0.04f, Side = 14
                }, true),
                Windscreen = Pane(-1.03f, 0.07f, 1.03f, 0.9f, 0.08f), RearPane = Pane(-0.93f, 0.16f, 0.93f, 0.84f, 0.08f),
                Back = BackDoor.Hatch, LidHinge = V(0f, 1.73f, -2.03f), BonnetHinge = V(0f, 1.12f, 1.02f), Open = true, Rails = true, Spare = true, Steps = true,
                Filler = V(0.96f, 0.98f, -1.7f), Flap = Pane(-1.78f, 0.91f, -1.62f, 1.05f, 0.02f), Seat = V(-0.4f, 0.42f, -0.02f), RearSeatZ = -0.92f, FloorY = 0.436f, CabinBack = -1.2f, DashZ = 0.6f, SteeringWheel = V(-0.4f, 1.13f, 0.4f),
                MirrorZ = 0.72f, MirrorY = 1.235f, StripLow = 0.6f, StripHigh = 0.72f, Strip = Black, PlateText = "PC 12 480", ExhaustX = -0.6f, PlateBackY = 0.62f, PlateBackOnBumper = true, PlateFrontY = 0.62f,
                Cloth = new Coat(CarStuff.Cloth, 0.08f, 0.078f, 0.07f)
            };
            p.Joined();
            p.Doors = new[] { Fore(p, -0.11f, 0.02f, 0.47f, 1.71f), Aft(p, -0.11f, 0.02f, 0.47f, 1.71f, -1.04f, -1.0f, 0.06f) };
            p.Panes = new[] { Round(4, new Vector3(-1.11f, 1.145f, 0.02f), new Vector3(-1.08f, 1.665f, 0.03f), new Vector3(-1.9f, 1.66f, 0.04f), new Vector3(-1.95f, 1.145f, 0.03f)) };
            p.Posts = new[] { Post(p.Doors[0], p.Doors[1]), new[] { V(-0.95f, 1.146f), V(-0.95f, 1.66f), V(-1.13f, 1.66f), V(-1.13f, 1.146f) } };
            p.Bonnet = Hood(p, 0.78f, 0.8f, 0.035f, 0.032f);
            Gate(p, 0.735f, 0.755f, 0.03f, 1.4f, 0.97f);
            p.FrontLamps = new[] { Lamp(0.51f, 0.76f, 0.805f, 0.965f, 0.066f, 0.635f), Cover(Amber, CarLight.TurnLeft, 0.77f, 1.02f, 0.805f, 0.96f, 0.012f) };
            p.RearLamps = new[] { Cover(Red, CarLight.TailLeft, 0.775f, 1.0f, 0.96f, 1.07f, 0.01f), Cover(Amber, CarLight.TurnLeft, 0.775f, 1.0f, 0.86f, 0.955f, 0.006f), Cover(Red, CarLight.BrakeLeft, 0.775f, 1.0f, 0.77f, 0.855f, 0.01f) };
            p.Grille = Pane(-0.49f, 0.81f, 0.49f, 0.96f, 0.012f);
            p.GrilleBars = 7;
            p.GrilleUpright = true;
            p.GrilleCoat = Black;
            p.FrontBumper = new BumperPlan { Section = Beam(0.5f, 0.76f, 0.09f), Coat = Black, Intake = Pane(-0.44f, 0.545f, 0.44f, 0.6f, 0.012f) };
            p.RearBumper = new BumperPlan { Section = Beam(0.52f, 0.72f, 0.07f), Coat = Black };
            return p;
        }
    }
}
