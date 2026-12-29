using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Afterfall.Presentation.Art;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>The driver's hands: a fist closes round what runs across its fingers, on every wheel and wherever it is turned.</summary>
    public sealed class CarGripTests
    {
        private static readonly string[] Bodies = CarForge.Visuals.ToArray();
        private static readonly Dictionary<string, CarModel> Made = new Dictionary<string, CarModel>();

        private static CarModel Car(string visual)
        {
            lock (Made)
            {
                if (!Made.TryGetValue(visual, out CarModel m)) Made[visual] = m = CarForge.Make(visual, 0);
                return m;
            }
        }

        private static float Angle(Vector3 a, Vector3 b) => MathF.Acos(Math.Clamp(Vector3.Dot(Vector3.Normalize(a), Vector3.Normalize(b)), -1f, 1f)) * 180f / MathF.PI;

        /// <summary>The way a closed fist is open: out at the thumb.</summary>
        private static Vector3 Tunnel(CarGrip g, bool right) => Vector3.Cross(g.Fingers, g.Palm) * (right ? -1f : 1f);

        [Test]
        public void Fists_CloseRoundTheRim_WhereverItIsTurned([ValueSource(nameof(Bodies))] string visual)
        {
            CarFigures f = Car(visual).Figures;
            bool bar = visual == "atv";
            Vector3 axis = Vector3.TransformNormal(Vector3.UnitZ, Matrix4x4.CreateRotationX(f.SteeringLean * MathF.PI / 180f));
            for (float steer = -1f; steer <= 1f; steer += 0.125f)
                foreach (bool right in new[] { false, true })
                {
                    string who = $"the {(right ? "right" : "left")} hand in the {visual}, steering {steer}";
                    CarGrip g = bar ? CarGrips.Bar(f, right, steer) : CarGrips.Rim(f, right, steer);
                    Vector3 toHub = f.SteeringWheel - g.Point;
                    Assert.AreEqual(f.SteeringRadius, toHub.Length(), 1e-4f, who + " is on the rim");
                    Assert.AreEqual(1f, g.Palm.Length(), 1e-4f, who);
                    Assert.AreEqual(1f, g.Fingers.Length(), 1e-4f, who);
                    Assert.AreEqual(0f, Vector3.Dot(g.Palm, g.Fingers), 1e-4f, who + ": the fingers leave the palm along it");
                    // What is gripped, worked out from the wheel alone.
                    Vector3 runs = bar ? toHub : Vector3.Cross(axis, toHub) * (right ? -1f : 1f);
                    Assert.Less(Angle(runs, g.Along), 0.1f, who + ": the rim runs past the thumb");
                    Assert.Less(Angle(runs, Tunnel(g, right)), 20.1f, who + ": the fist closes round it");
                    Assert.Less(Angle(g.Palm, bar ? -Vector3.UnitY : toHub), 10.1f, who + ": the palm lies on it");
                    Assert.Less(Angle(g.Fingers, bar ? new Vector3(MathF.Sin(steer * CarGrips.BarTurn * MathF.PI / 180f), 0f, MathF.Cos(steer * CarGrips.BarTurn * MathF.PI / 180f)) : axis), 23f, who + ": the fingers go over the far side");
                    if (!bar) Assert.Greater(right ? g.Point.X - f.SteeringWheel.X : f.SteeringWheel.X - g.Point.X, f.SteeringRadius * 0.5f, who + " stays on its side");
                }
        }

        [Test]
        public void Hands_FollowTheWheel_AndHoldWhatIsThere([ValueSource(nameof(Bodies))] string visual)
        {
            CarModel m = Car(visual);
            CarFigures f = m.Figures;
            if (visual == "atv")
            {
                Assert.Greater(CarGrips.Bar(f, false, 1f).Point.Z, CarGrips.Bar(f, true, 1f).Point.Z + 0.05f, "to the right the left grip goes forward");
                return;
            }
            Assert.Greater(CarGrips.Rim(f, false, 1f).Point.Y, CarGrips.Rim(f, true, 1f).Point.Y + 0.1f, "to the right the left hand goes up");
            Assert.AreEqual(CarGrips.Rim(f, false, 0f).Point.Y, CarGrips.Rim(f, true, 0f).Point.Y, 1e-4f, "both hands lie level when it goes straight on");
            foreach (float steer in new[] { -1f, -0.5f, 0f, 0.5f, 1f })
                foreach (bool right in new[] { false, true })
                {
                    CarGrip g = CarGrips.Rim(f, right, steer);
                    float skin = Wheel(m).Mesh.Vertices.Where(v => MathF.Abs(Vector3.Dot(v.P - g.Point, g.Along)) < 0.03f).Min(v => MathF.Abs((v.P - g.Point - g.Along * Vector3.Dot(v.P - g.Point, g.Along)).Length() - 0.014f));
                    Assert.Less(skin, 0.004f, $"a rim in the {(right ? "right" : "left")} hand at {steer}");
                }
        }

        private static CarPart Wheel(CarModel m) => m.Turning.Single(p => p.Name == CarModel.Steering);

        /// <summary>The wheel turns under the hands exactly as far as they go round, so no hand slides along it or through a spoke.</summary>
        [Test]
        public void Wheels_TurnWithTheHands([ValueSource(nameof(Bodies))] string visual)
        {
            CarModel m = Car(visual);
            CarFigures f = m.Figures;
            CarPart wheel = Wheel(m);
            Assert.Less(Vector3.Distance(f.SteeringWheel, wheel.Hinge), 1e-4f);
            foreach (float steer in new[] { -1f, -0.4f, 0.7f, 1f })
                foreach (bool right in new[] { false, true })
                {
                    CarGrip At(float s) => visual == "atv" ? CarGrips.Bar(f, right, s) : CarGrips.Rim(f, right, s);
                    Matrix4x4 turned = wheel.Pose(steer);
                    Assert.Less(Vector3.Distance(Vector3.Transform(At(0f).Point, turned), At(steer).Point), 1e-3f, $"the {(right ? "right" : "left")} hand at {steer}");
                    Assert.Less(Angle(Vector3.TransformNormal(At(0f).Fingers, turned), At(steer).Fingers), 0.1f);
                }
        }

        /// <summary>
        /// Straight on, the driver sees a needle over the boss and the spokes from idling and walking pace to nine tenths of its way,
        /// and most of it at rest: nothing that stands nearer hides it.
        /// </summary>
        [Test]
        public void Needles_AreSeenFromTheSeat([ValueSource(nameof(Bodies))] string visual)
        {
            CarModel m = Car(visual);
            Vector3 eye = m.Figures.Eye;
            var before = new List<(Vector3 A, Vector3 B, Vector3 C, string What)>();
            foreach ((CarMesh mesh, string what) in new[] { (m.Body.Mesh, "body"), (Wheel(m).Mesh, "wheel") })
                for (int t = 0; t < mesh.Solid.Count; t += 3)
                {
                    CarVertex a = mesh.Vertices[mesh.Solid[t]];
                    if ((a.P - m.Figures.SteeringWheel).Length() < 0.5f) before.Add((a.P, mesh.Vertices[mesh.Solid[t + 1]].P, mesh.Vertices[mesh.Solid[t + 2]].P, $"{(CarStuff)(int)a.K.X} of the {what}"));
                }
            foreach (CarPart needle in m.Turning.Where(p => p.Name != CarModel.Steering))
            {
                Vector3 tip = needle.Mesh.Vertices.OrderByDescending(v => (v.P - needle.Hinge).Length()).First().P;
                foreach ((float share, float least) in new[] { (0f, 0.5f), (0.11f, 0.9f), (0.3f, 0.95f), (0.6f, 0.95f), (0.9f, 0.9f) })
                {
                    Vector3 end = Vector3.Transform(tip, needle.Pose(share)), hub = needle.Hinge - needle.Axis * 0.0027f;
                    int seen = 0;
                    string hides = null;
                    for (int i = 1; i <= 40; i++)
                    {
                        Vector3 to = Vector3.Lerp(hub, end, i / 40f);
                        string first = before.FirstOrDefault(b => Between(eye, to, b.A, b.B, b.C)).What;
                        if (first == null) seen++;
                        else hides = first;
                    }
                    Assert.GreaterOrEqual(seen / 40f, least, $"the needle of {needle.Name} at {share} of its way is hidden by {hides}");
                }
            }
        }

        /// <summary>Whether a face stands on the way from an eye to a point, right up to it.</summary>
        private static bool Between(Vector3 eye, Vector3 to, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 d = to - eye, e = b - a, f = c - a, h = Vector3.Cross(d, f);
            float det = Vector3.Dot(e, h);
            if (MathF.Abs(det) < 1e-14f) return false;
            Vector3 s = eye - a;
            float u = Vector3.Dot(s, h) / det;
            if (u < 0f || u > 1f) return false;
            Vector3 q = Vector3.Cross(s, e);
            float v = Vector3.Dot(d, q) / det, t = Vector3.Dot(f, q) / det;
            return v >= 0f && u + v <= 1f && t > 0.01f && t < 0.999f;
        }

        /// <summary>Speed and revs move the needles clockwise from the first stroke to the last, a hair over the face of the dial.</summary>
        [Test]
        public void Needles_GoRoundTheirDials([ValueSource(nameof(Bodies))] string visual)
        {
            CarModel m = Car(visual);
            CarPart[] needles = m.Turning.Where(p => p.Name != CarModel.Steering).ToArray();
            CollectionAssert.AreEqual(visual == "atv" ? new[] { CarModel.Speed } : new[] { CarModel.Speed, CarModel.Revs, CarModel.Fuel }, needles.Select(p => p.Name).ToArray());
            CarVertex[] strokes = m.Body.Mesh.Vertices.Where(v => (CarStuff)(int)v.K.X == CarStuff.Dial && v.C.Z > 0.3f).ToArray();
            Vector3 eye = m.Figures.Eye;
            foreach (CarPart needle in needles)
            {
                Vector3 up = Vector3.Normalize(Vector3.UnitY - needle.Axis * needle.Axis.Y), right = Vector3.Cross(up, needle.Axis);
                float Turn(Vector3 p) => MathF.Atan2(Vector3.Dot(p - needle.Hinge, right), Vector3.Dot(p - needle.Hinge, up)) * 180f / MathF.PI;
                Vector3 tip = needle.Mesh.Vertices.OrderByDescending(v => (v.P - needle.Hinge).Length()).First().P;
                Assert.AreEqual(-135f, Turn(tip), 3f, needle.Name + " rests at the lower left");
                Assert.AreEqual(0f, Turn(Vector3.Transform(tip, needle.Pose(0.5f))), 3f, needle.Name + " stands upright at half of it");
                Assert.AreEqual(135f, Turn(Vector3.Transform(tip, needle.Pose(1f))), 3f, needle.Name + " ends at the lower right");
                Assert.Greater(Vector3.Dot(eye - needle.Hinge, -needle.Axis), 0f, "the face looks at the driver");
                foreach (float share in new[] { 0f, 0.3f, 0.6f, 1f })
                {
                    Matrix4x4 pose = needle.Pose(share);
                    foreach (CarVertex v in needle.Mesh.Vertices)
                    {
                        float over = Vector3.Dot(Vector3.Transform(v.P, pose) - needle.Hinge, -needle.Axis);
                        Assert.That(over, Is.InRange(0.002f, 0.004f), needle.Name + " floats over its strokes");
                    }
                }
                float reach = (tip - needle.Hinge).Length();
                Assert.IsTrue(strokes.Any(v => MathF.Abs((v.P - needle.Hinge).Length() - reach) < 0.006f && MathF.Abs(Vector3.Dot(v.P - needle.Hinge, needle.Axis)) < 0.003f), "its tip is among the strokes");
            }
        }
    }
}
