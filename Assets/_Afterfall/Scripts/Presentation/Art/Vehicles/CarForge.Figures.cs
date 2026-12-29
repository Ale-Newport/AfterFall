using System;
using System.Collections.Generic;
using System.Numerics;
using static Afterfall.Presentation.Art.CarWork;

namespace Afterfall.Presentation.Art
{
    /// <summary>What the rest of the game asks about a model: where its handles, lamps, hooks and pipes are, and how solid it is.</summary>
    public sealed partial class CarForge
    {
        private CarFigures Figures()
        {
            CarPlan p = _plan;
            var f = new CarFigures
            {
                Wheels = new[] { V(-p.HalfTrack, p.Radius, p.FrontAxle), V(p.HalfTrack, p.Radius, p.FrontAxle), V(-p.HalfTrack, p.Radius, p.RearAxle), V(p.HalfTrack, p.Radius, p.RearAxle) },
                WheelRadius = p.Radius, Seat = p.Seat, Eye = Driver, Filler = p.Filler,
                SteeringWheel = p.SteeringWheel, SteeringRadius = p.SteeringRadius, SteeringLean = p.SteeringLean, Plates = _plates.ToArray()
            };
            if (p.Lower == null) OfQuad(f);
            else OfCar(f);
            f.LidOpen = _model.Lids.Count > 0 ? Vector3.Transform(f.LidHand, _model.Lids[0].Pose(1f)) : f.LidHand;
            const int steps = 8;
            foreach (CarPart lid in _model.Lids)
                for (int i = 0; i <= steps; i++)
                {
                    Matrix4x4 pose = lid.Pose(i / (float)steps);
                    foreach (CarVertex v in lid.Mesh.Vertices) f.LidSweep = MathF.Max(f.LidSweep, f.Tail - Vector3.Transform(v.P, pose).Z);
                }
            f.Badges = _badges.ToArray();
            foreach (CarPart part in _model.Parts()) LampsOf(part, f);
            if (_model.Bar != null) LampsOf(_model.Bar, f);
            return f;
        }

        private static void OfQuad(CarFigures f)
        {
            f.Nose = 1.05f;
            f.Tail = -1.01f;
            f.Side = 0.6f;
            f.Roof = 0.985f;
            f.HitchFront = V(0f, 0.52f, 1.04f);
            f.HitchRear = V(0f, 0.6f, -0.93f);
            f.Exhaust = V(0.2f, 0.6f, -0.93f);
            f.RoofMount = V(0f, 0.985f, 0.7f);
            f.BonnetTip = V(0f, 0.985f, 0.94f);
            f.LidHand = V(0f, 0.95f, -0.9f);
            f.BonnetHand = V(0f, 0.95f, 0.8f);
            f.Solids.Add(new CarSolid
            {
                Name = "Body",
                Points = Sides(V(0.6f, 0.62f, 0.9f), V(0.6f, 0.62f, -0.88f), V(0.4f, 0.3f, 0.9f), V(0.4f, 0.3f, -0.85f), V(0.37f, 0.95f, 0.95f), V(0.38f, 0.93f, -0.99f), V(0.22f, 0.6f, 1.035f))
            });
        }

        private void OfCar(CarFigures f)
        {
            CarPlan p = _plan;
            f.Nose = p.Lower.Foot.Front;
            f.Tail = p.Tail;
            f.Side = MathF.Max(p.SideAt(0.6f, 0f), p.Box != null ? p.Box.Foot.HalfMiddle : 0f);
            float over = p.Box != null ? p.Box.Foot.Front - 0.4f : p.Seat.Z - 0.15f;
            f.Roof = p.Box != null ? p.Box.LidAt(0f, 0f) : p.RoofAt(0f, over);
            f.RoofMount = p.Box != null ? V(0f, p.RoofAt(0f, 1.28f), 1.28f) : V(0f, p.RoofAt(0f, over), over);
            // Behind the sign on the roof of a taxi (Taxi in CarForge.Works).
            if (p.Visual == "taxi") f.RoofMount = V(0f, p.RoofAt(0f, over - 0.25f), over - 0.25f);
            f.Glovebox = V(p.Seat.X < 0f ? 0.4f : -0.4f, MathF.Min(p.TopLine.At(p.ScreenAt(0f)), p.SteeringWheel.Y) - 0.2f, p.DashZ);
            var doors = new List<CarDoor>();
            foreach (DoorPlan d in p.Doors)
                foreach (int side in new[] { -1, 1 })
                {
                    float front = float.MinValue, back = float.MaxValue, low = float.MaxValue;
                    foreach (Vector2 q in d.Region)
                    {
                        front = MathF.Max(front, q.X);
                        back = MathF.Min(back, q.X);
                        low = MathF.Min(low, q.Y);
                    }
                    doors.Add(new CarDoor { Side = side, Front = front, Back = back, Low = low, Belt = p.TopLine.At(d.HandleZ), Handle = V(side * (p.SideAt(d.HandleY, d.HandleZ) + 0.02f), d.HandleY + 0.012f, d.HandleZ) });
                }
            f.Doors = doors.ToArray();
            f.HitchFront = V(0f, Middle(p.FrontBumper, p.SillLine.At(f.Nose) + 0.1f), f.Nose + (p.FrontBumper != null ? Reach(p.FrontBumper) : 0f));
            f.HitchRear = V(0f, Middle(p.RearBumper, p.Box != null ? 0.42f : p.SillLine.At(f.Tail) + 0.1f), f.Tail - (p.RearBumper != null ? Reach(p.RearBumper) : p.Box != null ? 0.12f : 0f));
            f.Exhaust = ExhaustEnd();
            float tip = f.Nose - 0.17f;
            f.BonnetTip = V(0f, p.Deck(0f, tip), tip);
            f.BonnetHand = V(0f, p.Deck(0f, f.Nose - 0.08f), f.Nose - 0.05f);
            f.BonnetBack = p.ScreenAt(0f) - 0.1f;
            f.BonnetLow = Lowest(p.Grille) - 0.06f;
            f.LidLow = Lowest(p.LidBack) - 0.05f;
            float last = f.Doors[f.Doors.Length - 1].Back;
            switch (p.Back)
            {
                case BackDoor.Lid:
                    f.LidFront = last - 0.05f;
                    f.LidHand = V(0f, p.TopLine.At(f.Tail) - 0.04f, f.Tail);
                    break;
                case BackDoor.Hatch:
                    f.LidFront = last - 0.05f;
                    f.LidHand = V(0f, f.LidLow + 0.12f, f.Tail - 0.02f);
                    break;
                case BackDoor.Drop:
                    f.LidFront = p.CabinBack - 0.12f;
                    f.LidHand = V(0f, p.TopLine.At(f.Tail), f.Tail);
                    break;
                default:
                    f.LidFront = f.Tail + 1f;
                    f.LidHand = V(-0.09f, p.Box != null ? 1.12f : 1.02f, f.Tail - 0.03f);
                    break;
            }
            float room = p.Box != null ? f.Side - 0.05f : p.SideAt(0.6f, p.Seat.Z) - 0.07f;
            f.CabinLow = V(-room, p.FloorY - 0.05f, p.Open ? f.Tail + 0.06f : p.CabinBack);
            f.CabinHigh = V(room, f.Roof - 0.03f, (p.Upper.Top.Front + p.ScreenAt(0f)) * 0.5f);
            f.Solids.Add(Hull("Body", p.Lower, new[] { 0f, 0.35f, 0.97f }));
            f.Solids.Add(Hull("Cabin", p.Upper, new[] { 0f, 0.5f, 0.93f }));
            if (p.Box != null) f.Solids.Add(Hull("Box", p.Box, new[] { 0f, 1f }));
        }

        private static float Lowest(Vector2[] outline)
        {
            float y = float.MaxValue;
            foreach (Vector2 q in outline) y = MathF.Min(y, q.Y);
            return y;
        }

        private static float Middle(BumperPlan b, float otherwise)
        {
            if (b == null) return otherwise;
            float low = float.MaxValue, high = float.MinValue;
            foreach (Vector2 q in b.Section)
            {
                low = MathF.Min(low, q.Y);
                high = MathF.Max(high, q.Y);
            }
            return (low + high) * 0.5f;
        }

        private static Vector3[] Sides(params Vector3[] right)
        {
            var all = new Vector3[right.Length * 2];
            for (int i = 0; i < right.Length; i++)
            {
                all[i * 2] = right[i];
                all[i * 2 + 1] = V(-right[i].X, right[i].Y, right[i].Z);
            }
            return all;
        }

        /// <summary>A convex body round a shell: its plan with few corners at some shares of its height.</summary>
        private static CarSolid Hull(string name, CarShell shell, float[] shares)
        {
            CarLoop top = shell.Top ?? shell.Foot;
            Vector2[] foot = shell.Foot.Points(2, 2, 3, 2, out _), head = top.Points(2, 2, 3, 2, out _), outs = CarLoop.Outs(foot);
            var points = new List<Vector3>();
            foreach (float t in shares)
                for (int i = 0; i < foot.Length; i++)
                {
                    Vector2 h = head[i];
                    float low = shell.FootAt(foot[i].X, foot[i].Y), y = low + (shell.LidAt(h.X, h.Y) - low) * t;
                    Vector2 q = Vector2.Lerp(foot[i], h, t) - outs[i] * shell.In(outs[i], y);
                    points.Add(V(q.X, y, q.Y));
                    points.Add(V(-q.X, y, q.Y));
                }
            // The crown of the lid.
            foreach (float z in new[] { top.Front - 0.12f, (top.Front + top.Back) * 0.5f, top.Back + 0.12f }) points.Add(V(0f, shell.LidAt(0f, z), z));
            return new CarSolid { Name = name, Points = points.ToArray() };
        }

        private static void LampsOf(CarPart part, CarFigures f)
        {
            var low = new Vector3[2, CarFigures.Lights];
            var high = new Vector3[2, CarFigures.Lights];
            for (int k = 0; k < CarFigures.Lights; k++) low[0, k] = low[1, k] = new Vector3(float.MaxValue);
            for (int k = 0; k < CarFigures.Lights; k++) high[0, k] = high[1, k] = new Vector3(float.MinValue);
            foreach (CarVertex v in part.Mesh.Vertices)
            {
                int light = (int)v.K.Y, end = v.P.Z > 0f ? 0 : 1;
                if (light <= 0 || light >= CarFigures.Lights) continue;
                low[end, light] = Vector3.Min(low[end, light], v.P);
                high[end, light] = Vector3.Max(high[end, light], v.P);
            }
            for (int light = 1; light < CarFigures.Lights; light++)
                for (int end = 0; end < 2; end++)
                {
                    if (low[end, light].X > high[end, light].X) continue;
                    Vector3 middle = (low[end, light] + high[end, light]) * 0.5f;
                    // On its face, not halfway into it.
                    if (light <= (int)CarLight.Reverse) middle.Z = end == 0 ? high[end, light].Z : low[end, light].Z;
                    (end == 0 ? f.FrontLamps : f.RearLamps)[light] = middle;
                }
        }
    }
}
