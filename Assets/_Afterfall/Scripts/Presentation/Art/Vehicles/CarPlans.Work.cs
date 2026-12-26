using System.Numerics;
using static Afterfall.Presentation.Art.CarWork;

namespace Afterfall.Presentation.Art
{
    /// <summary>The bodies that work for their living: pickup, van, police car, ambulance; and the quad bike.</summary>
    internal static partial class CarPlans
    {
        private static CarPlan Pickup()
        {
            var p = new CarPlan
            {
                Visual = "pickup", FrontAxle = 1.42f, RearAxle = -1.5f, HalfTrack = 0.8f, Radius = 0.36f, Tyre = 0.21f, Arch = 0.43f, Rim = RimStyle.Steel,
                SillLine = new CarCurve(-2.2f, 0.42f, -1.8f, 0.36f, 1.7f, 0.34f, 2.2f, 0.4f),
                TopLine = new CarCurve(-2.25f, 0.985f, -0.3f, 0.985f, 1.0f, 0.965f, 1.6f, 0.935f, 2.05f, 0.89f, 2.2f, 0.86f),
                CrownLine = new CarCurve(-0.5f, 0.012f, 1.0f, 0.03f, 1.6f, 0.045f, 2.2f, 0.025f),
                RoofLine = new CarCurve(-0.4f, 1.47f, -0.1f, 1.5f, 0.25f, 1.503f, 0.6f, 1.468f), RoofCrown = 0.03f,
                Lower = Net(new CarShell
                {
                    Foot = new CarLoop { Front = 2.21f, FrontSide = 2.12f, Back = -2.24f, BackSide = -2.22f, RoundFront = 0.13f, RoundBack = 0.06f, Half = new CarCurve(-2.2f, 0.885f, -1.5f, 0.9f, 0f, 0.898f, 1.42f, 0.892f, 2.2f, 0.84f) },
                    SideIn = new CarCurve(0.35f, 0.045f, 0.46f, 0.01f, 0.58f, 0f, 0.8f, 0.002f, 0.82f, 0.014f, 1.0f, 0.03f), Creases = new[] { 0.8f, 0.82f },
                    FrontIn = new CarCurve(0.4f, 0.06f, 0.56f, 0.01f, 0.7f, 0f, 0.88f, 0.025f), BackIn = new CarCurve(0.42f, 0.04f, 0.56f, 0f, 1.0f, 0.006f),
                    SideEdge = 0.035f, FrontEdge = 0.035f, BackEdge = 0.02f
                }, false),
                Upper = Net(new CarShell
                {
                    Foot = new CarLoop { Front = 1.2f, FrontSide = 1.06f, Back = -0.46f, BackSide = -0.44f, HalfFront = 0.755f, HalfMiddle = 0.8f, HalfBack = 0.775f, RoundFront = 0.09f, RoundBack = 0.12f },
                    Top = new CarLoop { Front = 0.62f, FrontSide = 0.52f, Back = -0.36f, BackSide = -0.34f, HalfFront = 0.62f, HalfMiddle = 0.65f, HalfBack = 0.63f, RoundFront = 0.09f, RoundBack = 0.11f },
                    SideOut = 0.018f, FrontOut = 0.016f, BackOut = 0.008f, SideEdge = 0.06f, FrontEdge = 0.045f, BackEdge = 0.05f, Side = 8
                }, true),
                Windscreen = Pane(-1.02f, 0.07f, 1.02f, 0.9f, 0.09f), RearPane = Pane(-0.86f, 0.12f, 0.86f, 0.84f, 0.08f),
                Back = BackDoor.Drop, LidHinge = V(0f, 0.55f, -2.2385f), BonnetHinge = V(0f, 0.98f, 1.2f), RearSeats = false,
                Bed = Pane(-0.815f, -2.185f, 0.815f, -0.5f, 0.03f), BedFloor = 0.56f,
                Filler = V(0.92f, 0.85f, -0.9f), Flap = Pane(-0.98f, 0.835f, -0.82f, 0.945f, 0.02f), Seat = V(-0.4f, 0.32f, 0.12f), FloorY = 0.362f, CabinBack = -0.36f, DashZ = 0.74f, SteeringWheel = V(-0.4f, 1.0f, 0.55f),
                MirrorZ = 0.84f, MirrorY = 1.1f, PlateText = "AF 95 331", ExhaustX = -0.58f, PlateBackY = 0.45f, PlateBackOnBumper = true, PlateFrontY = 0.52f, MirrorCoat = Chrome, HandleCoat = Chrome,
                Cloth = new Coat(CarStuff.Cloth, 0.085f, 0.06f, 0.042f), Fascia = new Coat(CarStuff.Trim, 0.05f, 0.043f, 0.037f)
            };
            p.Joined();
            p.Doors = new[] { Fore(p, -0.32f, -0.03f, 0.41f, 1.475f) };
            p.Bonnet = Hood(p, 0.74f, 0.76f, 0.035f, 0.032f);
            p.LidBack = new[] { V(-0.7f, 0.55f), V(-0.7f, 2f), V(0.7f, 2f), V(0.7f, 0.55f) };
            p.Seams = new[] { new[] { V(-0.476f, 0f), V(-0.476f, 2f), V(-0.483f, 2f), V(-0.483f, 0f) } };
            p.FrontLamps = new[] { Lamp(0.49f, 0.76f, 0.665f, 0.835f, 0.066f, 0.625f), Cover(Amber, CarLight.TurnLeft, 0.77f, 1.0f, 0.665f, 0.83f, 0.012f) };
            p.RearLamps = new[] { Cover(Red, CarLight.TailLeft, 0.735f, 0.99f, 0.79f, 0.93f, 0.01f), Cover(Amber, CarLight.TurnLeft, 0.735f, 0.99f, 0.7f, 0.785f, 0.006f), Cover(Red, CarLight.BrakeLeft, 0.735f, 0.99f, 0.62f, 0.695f, 0.01f) };
            p.Grille = Pane(-0.47f, 0.67f, 0.47f, 0.83f, 0.012f);
            p.GrilleBars = 3;
            p.GrilleCoat = Chrome;
            p.FrontBumper = new BumperPlan { Section = Beam(0.43f, 0.625f, 0.075f), Coat = Chrome };
            p.RearBumper = new BumperPlan { Section = Beam(0.41f, 0.55f, 0.09f), Coat = Chrome };
            return p;
        }

        private static CarPlan Van()
        {
            var p = new CarPlan
            {
                Visual = "van", FrontAxle = 1.65f, RearAxle = -1.6f, HalfTrack = 0.84f, Radius = 0.35f, Tyre = 0.205f, Arch = 0.42f, Rim = RimStyle.Heavy,
                SillLine = new CarCurve(-2.5f, 0.38f, -2.0f, 0.33f, 2.0f, 0.31f, 2.5f, 0.36f),
                TopLine = new CarCurve(-2.55f, 1.21f, 0.5f, 1.21f, 1.7f, 1.2f, 2.0f, 1.16f, 2.3f, 1.06f, 2.52f, 0.95f),
                CrownLine = new CarCurve(-2.5f, 0.005f, 1.6f, 0.02f, 2.1f, 0.045f, 2.5f, 0.03f),
                RoofLine = new CarCurve(-2.5f, 2.2f, -2.0f, 2.232f, 0.4f, 2.238f, 1.0f, 2.22f, 1.4f, 2.17f), RoofCrown = 0.04f,
                Lower = Net(new CarShell
                {
                    Foot = new CarLoop { Front = 2.52f, FrontSide = 2.37f, Back = -2.52f, BackSide = -2.5f, RoundFront = 0.2f, RoundBack = 0.07f, Half = new CarCurve(-2.5f, 0.93f, -1.6f, 0.952f, 0f, 0.955f, 1.65f, 0.94f, 2.5f, 0.86f) },
                    SideIn = new CarCurve(0.32f, 0.04f, 0.45f, 0.006f, 0.6f, 0f, 1.06f, 0.002f, 1.08f, 0.012f, 1.22f, 0.02f), Creases = new[] { 1.06f, 1.08f },
                    FrontIn = new CarCurve(0.36f, 0.06f, 0.55f, 0.01f, 0.7f, 0f, 0.98f, 0.05f), BackIn = new CarCurve(0.38f, 0.03f, 0.55f, 0f, 1.22f, 0.006f),
                    SideEdge = 0.012f, FrontEdge = 0.05f, BackEdge = 0.008f, Side = 26
                }, false),
                Upper = Net(new CarShell
                {
                    Foot = new CarLoop { Front = 2.14f, FrontSide = 1.96f, Back = -2.512f, BackSide = -2.492f, HalfFront = 0.84f, HalfMiddle = 0.928f, HalfBack = 0.908f, RoundFront = 0.12f, RoundBack = 0.07f },
                    Top = new CarLoop { Front = 1.42f, FrontSide = 1.28f, Back = -2.47f, BackSide = -2.45f, HalfFront = 0.72f, HalfMiddle = 0.84f, HalfBack = 0.83f, RoundFront = 0.12f, RoundBack = 0.08f },
                    SideOut = 0.02f, FrontOut = 0.03f, BackOut = 0.006f, SideEdge = 0.09f, FrontEdge = 0.07f, BackEdge = 0.06f, Side = 15, Rows = 6
                }, true),
                Windscreen = Pane(-1.05f, 0.06f, 1.05f, 0.84f, 0.09f), RearPane = null,
                Back = BackDoor.Pair, LidHinge = V(-0.9f, 0f, -2.5f), BonnetHinge = V(0f, 1.19f, 2.14f), RearSeats = false, Open = true,
                Filler = V(0.99f, 0.95f, 0.55f), Flap = Pane(0.47f, 0.87f, 0.63f, 1.03f, 0.02f), Seat = V(-0.44f, 0.5f, 1.02f), FloorY = 0.5f, CabinBack = 0.42f, DashZ = 1.58f, SteeringWheel = V(-0.44f, 1.17f, 1.4f), SteeringLean = 48f, SteeringRadius = 0.2f,
                MirrorZ = 1.6f, MirrorY = 1.42f, StripLow = 0.56f, StripHigh = 0.63f, Strip = Black, PlateText = "EG 20 766", ExhaustX = -0.6f, PlateBackY = 0.62f, PlateBackX = -0.4f, PlateFrontY = 0.5f, Aerial = false, WiperFeet = new[] { -0.7f, 0.0f }
            };
            p.Joined();
            p.Doors = new[] { Fore(p, 0.72f, 0f, 0.38f, 2.06f) };
            p.Seams = new[] { Round(3, new Vector3(0.41f, 0.4f, 0.04f), new Vector3(0.41f, 2.08f, 0.05f), new Vector3(-0.72f, 2.08f, 0.05f), new Vector3(-0.72f, 0.4f, 0.04f)) };
            p.Bonnet = Hood(p, 0.68f, 0.8f, 0.05f, 0.04f);
            p.LidBack = Round(3, new Vector3(-0.8f, 0.46f, 0.03f), new Vector3(-BackHalf(p, 1.3f), 1.17f, 0f), new Vector3(-BackHalf(p, 1.3f), 2f, 0f), new Vector3(0f, 2f, 0f), new Vector3(0f, 0.46f, 0f));
            p.LidHigh = new[] { V(0f, -0.5f), V(0f, 0.95f), V(1.3f, 0.95f), V(1.3f, -0.5f) };
            p.LidPane = Pane(0.13f, 0.17f, 0.86f, 0.72f, 0.05f);
            p.FrontLamps = new[] { Lamp(0.46f, 0.78f, 0.66f, 0.84f, 0.07f, 0.62f), Cover(Amber, CarLight.TurnLeft, 0.79f, 1.0f, 0.66f, 0.835f, 0.014f, 0.02f) };
            p.RearLamps = new[] { Cover(Red, CarLight.TailLeft, 0.825f, 0.985f, 1.02f, 1.17f, 0.01f), Cover(Amber, CarLight.TurnLeft, 0.825f, 0.985f, 0.92f, 1.015f, 0.006f), Cover(Red, CarLight.BrakeLeft, 0.825f, 0.985f, 0.8f, 0.915f, 0.01f), Cover(White, CarLight.Reverse, 0.825f, 0.985f, 0.72f, 0.795f, 0.008f) };
            p.Grille = Pane(-0.43f, 0.67f, 0.43f, 0.82f, 0.015f);
            p.GrilleBars = 4;
            p.GrilleCoat = Black;
            p.FrontBumper = new BumperPlan { Section = Bumper(0.34f, 0.63f, 0.055f), Coat = Grey, Intake = Pane(-0.5f, 0.38f, 0.5f, 0.44f, 0.015f) };
            p.RearBumper = new BumperPlan { Section = Beam(0.36f, 0.45f, 0.07f), Coat = Grey };
            return p;
        }

        private static CarPlan Police()
        {
            var p = new CarPlan
            {
                Visual = "police", FrontAxle = 1.42f, RearAxle = -1.4f, HalfTrack = 0.8f, Radius = 0.34f, Tyre = 0.205f, Arch = 0.395f, Rim = RimStyle.Steel,
                SillLine = new CarCurve(-2.3f, 0.32f, -1.7f, 0.24f, 1.7f, 0.23f, 2.3f, 0.27f),
                TopLine = new CarCurve(-2.3f, 0.95f, -2.1f, 0.975f, -1.5f, 0.98f, -0.9f, 0.965f, 0f, 0.95f, 0.95f, 0.93f, 1.5f, 0.9f, 2.0f, 0.84f, 2.29f, 0.775f),
                CrownLine = new CarCurve(-2.3f, 0.025f, -1.2f, 0.03f, 0.9f, 0.035f, 1.6f, 0.05f, 2.3f, 0.03f),
                RoofLine = new CarCurve(-1.1f, 1.4f, -0.7f, 1.432f, -0.25f, 1.441f, 0.15f, 1.428f, 0.4f, 1.4f), RoofCrown = 0.034f,
                Lower = Net(new CarShell
                {
                    Foot = new CarLoop { Front = 2.29f, FrontSide = 2.16f, Back = -2.3f, BackSide = -2.2f, RoundFront = 0.18f, RoundBack = 0.17f, Half = new CarCurve(-2.3f, 0.845f, -1.4f, 0.905f, 0f, 0.912f, 1.42f, 0.902f, 2.3f, 0.83f) },
                    SideIn = new CarCurve(0.22f, 0.055f, 0.32f, 0.02f, 0.46f, 0.002f, 0.62f, 0f, 0.8f, 0.004f, 0.82f, 0.015f, 0.98f, 0.042f), Creases = new[] { 0.8f, 0.82f },
                    FrontIn = new CarCurve(0.27f, 0.08f, 0.45f, 0.02f, 0.62f, 0f, 0.8f, 0.045f), BackIn = new CarCurve(0.32f, 0.08f, 0.52f, 0.02f, 0.68f, 0f, 0.9f, 0.02f, 1f, 0.05f),
                    SideEdge = 0.05f, FrontEdge = 0.045f, BackEdge = 0.045f
                }, false),
                Upper = Net(new CarShell
                {
                    Foot = new CarLoop { Front = 1.13f, FrontSide = 0.96f, Back = -1.66f, BackSide = -1.54f, HalfFront = 0.765f, HalfMiddle = 0.82f, HalfBack = 0.735f, RoundFront = 0.1f, RoundBack = 0.16f },
                    Top = new CarLoop { Front = 0.42f, FrontSide = 0.31f, Back = -1.14f, BackSide = -1.06f, HalfFront = 0.58f, HalfMiddle = 0.62f, HalfBack = 0.57f, RoundFront = 0.1f, RoundBack = 0.13f },
                    SideOut = 0.026f, FrontOut = 0.02f, BackOut = 0.02f, SideEdge = 0.07f, FrontEdge = 0.05f, BackEdge = 0.06f
                }, true),
                Windscreen = Pane(-1.02f, 0.07f, 1.02f, 0.9f, 0.09f), RearPane = Pane(-0.99f, 0.08f, 0.99f, 0.88f, 0.1f),
                Back = BackDoor.Lid, LidHinge = V(0f, 1f, -1.62f), BonnetHinge = V(0f, 0.95f, 1.13f),
                Filler = V(0.92f, 0.83f, -1.8f), Flap = Pane(-1.88f, 0.77f, -1.72f, 0.9f, 0.02f), Seat = V(-0.39f, 0.21f, 0.02f), RearSeatZ = -0.92f, FloorY = 0.256f, CabinBack = -1.42f, DashZ = 0.68f, SteeringWheel = V(-0.39f, 0.93f, 0.47f),
                MirrorZ = 0.7f, MirrorY = 1.05f, PlateText = "KP 0114", PlateBackY = 0.78f, ExhaustX = -0.55f
            };
            p.Joined();
            p.Doors = new[] { Fore(p, -0.09f, 0.04f, 0.29f, 1.405f), Aft(p, -0.09f, 0.04f, 0.29f, 1.405f, -1.17f, -0.95f) };
            p.Posts = new[] { Post(p.Doors[0], p.Doors[1]) };
            p.Bonnet = Hood(p, 0.71f, 0.75f, 0.04f, 0.035f);
            p.LidTop = Boot(p, 0.68f, 0.05f);
            p.LidBack = Round(3, new Vector3(-0.68f, 1.2f, 0f), new Vector3(0.68f, 1.2f, 0f), new Vector3(0.68f, 0.915f, 0f), new Vector3(0.4f, 0.895f, 0.03f), new Vector3(0.4f, 0.67f, 0.03f), new Vector3(-0.4f, 0.67f, 0.03f), new Vector3(-0.4f, 0.895f, 0.03f), new Vector3(-0.68f, 0.915f, 0f));
            p.FrontLamps = new[] { Lamp(0.46f, 0.64f, 0.645f, 0.755f, 0.048f, 0.55f), Lamp(0.65f, 0.82f, 0.645f, 0.755f, 0.048f, 0.735f), Cover(Amber, CarLight.TurnLeft, 0.83f, 1.06f, 0.645f, 0.75f, 0.012f, 0.02f) };
            p.RearLamps = new[] { Cover(Red, CarLight.BrakeLeft, 0.42f, 0.66f, 0.7f, 0.885f, 0.01f), Cover(Red, CarLight.TailLeft, 0.665f, 0.86f, 0.7f, 0.888f, 0.006f), Cover(Amber, CarLight.TurnLeft, 0.865f, 1.05f, 0.7f, 0.89f, 0.012f) };
            p.Grille = Pane(-0.44f, 0.65f, 0.44f, 0.75f, 0.012f);
            p.GrilleBars = 6;
            p.GrilleCoat = Black;
            p.FrontBumper = new BumperPlan { Section = Bumper(0.27f, 0.62f, 0.05f), Coat = Paint, StripLow = 0.48f, StripHigh = 0.545f, Strip = Black, Intake = Pane(-0.5f, 0.32f, 0.5f, 0.4f, 0.02f) };
            p.RearBumper = new BumperPlan { Section = Bumper(0.31f, 0.65f, 0.045f), Coat = Paint, StripLow = 0.49f, StripHigh = 0.555f, Strip = Black };
            return p;
        }

        /// <summary>The cab of a van with a box of its own behind it.</summary>
        private static CarPlan Ambulance()
        {
            var p = new CarPlan
            {
                Visual = "ambulance", FrontAxle = 1.95f, RearAxle = -1.7f, HalfTrack = 0.88f, Radius = 0.37f, Tyre = 0.215f, Arch = 0.44f, Rim = RimStyle.Heavy,
                SillLine = new CarCurve(0.5f, 0.36f, 2.3f, 0.34f, 2.8f, 0.39f),
                TopLine = new CarCurve(0.6f, 1.24f, 2.0f, 1.23f, 2.3f, 1.19f, 2.6f, 1.09f, 2.82f, 0.98f),
                CrownLine = new CarCurve(0.6f, 0.005f, 1.9f, 0.02f, 2.4f, 0.045f, 2.8f, 0.03f),
                RoofLine = new CarCurve(0.6f, 2.06f, 1.0f, 2.085f, 1.4f, 2.075f, 1.75f, 2.02f), RoofCrown = 0.04f,
                Lower = Net(new CarShell
                {
                    Foot = new CarLoop { Front = 2.82f, FrontSide = 2.67f, Back = 0.58f, BackSide = 0.58f, RoundFront = 0.2f, RoundBack = 0.03f, Half = new CarCurve(0.6f, 0.975f, 1.95f, 0.965f, 2.8f, 0.88f) },
                    SideIn = new CarCurve(0.35f, 0.04f, 0.48f, 0.006f, 0.62f, 0f, 1.08f, 0.002f, 1.1f, 0.012f, 1.25f, 0.02f), Creases = new[] { 1.08f, 1.1f },
                    FrontIn = new CarCurve(0.39f, 0.06f, 0.58f, 0.01f, 0.73f, 0f, 1.01f, 0.05f),
                    SideEdge = 0.012f, FrontEdge = 0.05f, BackEdge = 0.008f, Side = 14
                }, false),
                Upper = Net(new CarShell
                {
                    Foot = new CarLoop { Front = 2.44f, FrontSide = 2.26f, Back = 0.59f, BackSide = 0.59f, HalfFront = 0.86f, HalfMiddle = 0.94f, HalfBack = 0.952f, RoundFront = 0.12f, RoundBack = 0.03f },
                    Top = new CarLoop { Front = 1.8f, FrontSide = 1.66f, Back = 0.59f, BackSide = 0.59f, HalfFront = 0.74f, HalfMiddle = 0.84f, HalfBack = 0.86f, RoundFront = 0.12f, RoundBack = 0.03f },
                    SideOut = 0.02f, FrontOut = 0.03f, SideEdge = 0.09f, FrontEdge = 0.07f, BackEdge = 0.02f, Side = 9, Rows = 5
                }, true),
                Box = new CarShell
                {
                    Foot = new CarLoop { Front = 0.66f, FrontSide = 0.66f, Back = -2.84f, BackSide = -2.84f, HalfFront = 1.045f, HalfMiddle = 1.045f, HalfBack = 1.045f, RoundFront = 0.05f, RoundBack = 0.05f },
                    FootAt = (x, z) => 0.44f, LidAt = (x, z) => 2.5f + 0.025f * (1f - x * x / 1.1f), SideEdge = 0.05f, FrontEdge = 0.05f, BackEdge = 0.05f, Front = 4, Corner = 3, Side = 14, Back = 4, Rows = 6, Edge = 3, Across = 4
                },
                Windscreen = Pane(-1.05f, 0.06f, 1.05f, 0.84f, 0.09f), RearPane = null,
                Back = BackDoor.Pair, LidHinge = V(-0.802f, 0f, -2.838f), BonnetHinge = V(0f, 1.22f, 2.44f), RearSeats = false, Open = true,
                Filler = V(1.0f, 0.95f, 0.82f), Flap = Pane(0.74f, 0.87f, 0.9f, 1.03f, 0.02f), Seat = V(-0.45f, 0.53f, 1.3f), FloorY = 0.53f, CabinBack = 0.72f, DashZ = 1.88f, SteeringWheel = V(-0.45f, 1.2f, 1.69f), SteeringLean = 48f, SteeringRadius = 0.2f,
                MirrorZ = 1.92f, MirrorY = 1.45f, PlateText = "KB 911 07", ExhaustX = -0.6f, PlateBackY = 0.66f, PlateBackX = -0.4f, PlateFrontY = 0.53f, Aerial = false, WiperFeet = new[] { -0.7f, 0.0f }
            };
            p.Joined();
            p.Doors = new[] { Fore(p, 0.98f, 0f, 0.41f, 1.95f) };
            p.Bonnet = Hood(p, 0.7f, 0.81f, 0.05f, 0.04f);
            p.LidBack = Round(3, new Vector3(-0.8f, 0.52f, 0.03f), new Vector3(-0.8f, 2.18f, 0.03f), new Vector3(0f, 2.18f, 0f), new Vector3(0f, 0.52f, 0f));
            p.LidPane = Pane(-0.66f, 1.35f, -0.14f, 1.95f, 0.05f);
            p.FrontLamps = new[] { Lamp(0.47f, 0.79f, 0.69f, 0.87f, 0.07f, 0.63f), Cover(Amber, CarLight.TurnLeft, 0.8f, 1.02f, 0.69f, 0.865f, 0.014f, 0.02f) };
            p.RearLamps = new[] { Cover(Red, CarLight.TailLeft, 0.87f, 1.0f, 0.95f, 1.1f, 0.012f), Cover(Amber, CarLight.TurnLeft, 0.87f, 1.0f, 0.83f, 0.94f, 0.012f), Cover(Red, CarLight.BrakeLeft, 0.87f, 1.0f, 0.68f, 0.82f, 0.012f), Cover(Red, CarLight.BarLeft, 0.86f, 1.0f, 2.27f, 2.4f, 0.015f) };
            p.Seams = new[] { Round(3, new Vector3(0.42f, 0.52f, 0.03f), new Vector3(0.42f, 2.2f, 0.03f), new Vector3(-0.32f, 2.2f, 0.03f), new Vector3(-0.32f, 0.52f, 0.03f)) };
            p.Panes = new[] { Pane(-0.2f, 1.42f, 0.3f, 1.95f, 0.05f), Pane(-2.1f, 1.55f, -1.35f, 1.95f, 0.05f) };
            p.Grille = Pane(-0.44f, 0.7f, 0.44f, 0.85f, 0.015f);
            p.GrilleBars = 5;
            p.GrilleCoat = Black;
            p.FrontBumper = new BumperPlan { Section = Bumper(0.37f, 0.66f, 0.055f), Coat = Grey, Intake = Pane(-0.5f, 0.41f, 0.5f, 0.47f, 0.015f) };
            return p;
        }

        /// <summary>A quad bike has no shells; <see cref="CarForge"/> builds it from tubes and mouldings.</summary>
        private static CarPlan Quad() => new CarPlan
        {
            Visual = "atv", FrontAxle = 0.62f, RearAxle = -0.6f, HalfTrack = 0.5f, Radius = 0.3f, Tyre = 0.22f, Arch = 0.34f, Rim = RimStyle.Quad, RearSeats = false,
            Filler = V(0f, 0.86f, 0.22f), Seat = V(0f, 0.55f, -0.25f), FloorY = 0.36f, SteeringWheel = V(0f, 1.04f, 0.3f), SteeringRadius = 0.33f, PlateText = "KB 205"
        };
    }
}
