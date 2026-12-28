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
                    float skin = m.Body.Mesh.Vertices.Where(v => MathF.Abs(Vector3.Dot(v.P - g.Point, g.Along)) < 0.03f).Min(v => MathF.Abs((v.P - g.Point - g.Along * Vector3.Dot(v.P - g.Point, g.Along)).Length() - 0.014f));
                    Assert.Less(skin, 0.004f, $"a rim in the {(right ? "right" : "left")} hand at {steer}");
                }
        }
    }
}
