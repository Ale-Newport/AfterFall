using System;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.World;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>The marker of the waypoint and its name are never behind a readout, past the edge of the screen or on the survivor.</summary>
    public class WaypointPlaceTests
    {
        private const float Vitals = 250f, Minimap = 322f;

        [Test]
        public void WhereverTheWaypointLies_TheMarkerAndItsNameAreClearOfTheCorners([Values(0.7f, 1f, 1.25f, 1.6f)] float scale, [Values(60f, 230f, 420f)] float name, [Values(0f, 250f)] float warnings, [Values(40f, 300f)] float messages)
        {
            float w = 1920f / scale, h = 1080f / scale;
            for (float x = -w; x <= 2f * w; x += w / 37f)
                for (float y = -h; y <= 2f * h; y += h / 41f)
                    foreach (bool behind in new[] { false, true })
                    {
                        var p = new WaypointPlace(w, h, x, y, behind, name, Vitals, Minimap, warnings, messages);
                        string at = $"waypoint at {x:0},{y:0}{(behind ? " behind" : "")}: marker at {p.X:0},{p.Y:0}, name from {p.Name:0}";
                        Assert.GreaterOrEqual(p.Name, 0f, at);
                        Assert.LessOrEqual(p.Name + name, w, at);
                        float foot = h - p.Y - WaypointPlace.Under, from = Math.Min(p.Name, p.X - 15f), to = Math.Max(p.Name + name, p.X + 15f);
                        if (to > w - WaypointPlace.RightFoot && p.X > w * 0.5f) Assert.GreaterOrEqual(foot, Minimap, at);
                        if (from < WaypointPlace.LeftFoot && p.X < w * 0.5f) Assert.GreaterOrEqual(foot, Vitals, at);
                        Assert.GreaterOrEqual(foot, WaypointPlace.MiddleFoot, at);
                        Assert.GreaterOrEqual(p.Y, 40f, at);
                        // Nor on the warnings or the messages, which are up to 460 and 440 wide; also when the waypoint itself is seen there.
                        // At the largest interface a marker at the side has no room between them and the readouts in the lower corners.
                        float head = p.Y - 15f;
                        bool squeezed = !p.OnScreen && p.Y > h * 0.2f && h - (p.X < w * 0.5f ? Vitals : Minimap) - 46f < (p.X < w * 0.5f ? warnings : messages) + 21f;
                        if (!squeezed && from < 474f && !(p.Y == WaypointPlace.TopEdge && name > w - 960f)) Assert.GreaterOrEqual(head, warnings, at + ", on the warnings");
                        if (!squeezed && to > w - 458f && !(p.Y == WaypointPlace.TopEdge && name > w - 960f)) Assert.GreaterOrEqual(head, messages, at + ", on the messages");
                        // At the top the warnings, the clock and the messages stand at its sides, if there is room between them.
                        if (!p.OnScreen && p.Y < h * 0.2f && p.X > w * 0.2f && p.X < w * 0.8f)
                        {
                            float side = Math.Min(WaypointPlace.TopSide, (w - name) * 0.5f) - 0.1f;
                            Assert.GreaterOrEqual(p.Name, side, at);
                            Assert.LessOrEqual(p.Name + name, w - side, at);
                        }
                        if (p.OnScreen)
                        {
                            Assert.AreEqual(x, p.X, 0.01f, at);
                            Assert.AreEqual(y, p.Y, 0.01f, at);
                        }
                        else if (p.Y > h * 0.2f) Assert.IsTrue(p.X < w * 0.1f || p.X > w * 0.9f, "an arrow stands at a side, not on the survivor: " + at);
                    }
        }

        [Test]
        public void WhatLiesBehind_IsPointedToFromBelow_OnItsOwnSide()
        {
            // The camera looks up: mirrored, the point comes out above the middle.
            var left = new WaypointPlace(1920f, 1080f, 900f, 400f, true, 200f, Vitals, Minimap, 40f, 40f);
            Assert.IsFalse(left.OnScreen);
            Assert.Less(left.X, 200f);
            Assert.Greater(Math.Abs(left.Angle), 90f, "it points backwards");
            var right = new WaypointPlace(1920f, 1080f, 1020f, 700f, true, 200f, Vitals, Minimap, 40f, 40f);
            Assert.Greater(right.X, 1700f);
            Assert.Greater(right.Angle, 90f);
            // Straight behind it still has a place.
            var straight = new WaypointPlace(1920f, 1080f, 960f, 540f, true, 200f, Vitals, Minimap, 40f, 40f);
            Assert.IsFalse(float.IsNaN(straight.X + straight.Y + straight.Angle));
        }

        [Test]
        public void ALongNameAtTheEdge_IsMovedIn_NotCut()
        {
            var p = new WaypointPlace(1920f, 1080f, 1860f, 500f, false, 330f, Vitals, Minimap, 40f, 40f);
            Assert.IsTrue(p.OnScreen);
            Assert.LessOrEqual(p.Name + 330f, 1912.01f);
        }

        [Test]
        public void TheNameGivesWay_OnlyToOneThatIsAfterTheSurvivor()
        {
            WorldState w = TestSupport.NewSession().World;
            w.Zombies.Clear();
            Vec3 me = w.Player.Position;
            var z = new ZombieState { Id = w.Ids.Allocate(), Health = 60f, Position = me + new Vec3(3f, 0f, 0f), Mode = ZombieMode.Wander };
            w.Zombies[z.Id] = z;
            Assert.IsFalse(StealthRules.Pressed(w, me, 12f), "it walks by");
            z.Mode = ZombieMode.Chase;
            z.Awareness = 0.4f;
            Assert.IsFalse(StealthRules.Pressed(w, me, 12f), "it is after somebody else");
            z.Awareness = 1f;
            Assert.IsTrue(StealthRules.Pressed(w, me, 12f));
            Assert.IsFalse(StealthRules.Pressed(w, me, 2f));
            z.Position = me + new Vec3(3f, 3.1f, 0f);
            Assert.IsFalse(StealthRules.Pressed(w, me, 12f), "it is on another floor");
        }
    }
}
