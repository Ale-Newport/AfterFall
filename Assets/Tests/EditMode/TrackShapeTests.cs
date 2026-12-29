using System;
using System.Collections.Generic;
using System.Numerics;
using Afterfall.Presentation.Art;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>The railway's ballast: seen from the side and almost flat it must still read as a track.</summary>
    public class TrackShapeTests
    {
        private enum Seen { Field, Gravel, Sleeper, Rail }

        // What a look at this slope meets first on its way across the track, and whether that faces the sky.
        private static Seen Look(float away, float eye, float slope, bool overSleeper, out bool lit)
        {
            const float rail = TrackShape.Gauge * 0.5f + 0.036f;
            lit = true;
            for (float x = -TrackShape.FootHalf; x <= TrackShape.FootHalf; x += 0.004f)
            {
                float y = eye + slope * (away + x), before = TrackShape.BedAt(x - 0.004f);
                if (y <= 0f && TrackShape.BedAt(x) <= 0f) return Seen.Field;
                if (y <= TrackShape.BedAt(x))
                {
                    lit = (TrackShape.BedAt(x) - before) / 0.004f < 0.8f;
                    return Seen.Gravel;
                }
                if (overSleeper && Math.Abs(x) <= TrackShape.SleeperHalf && y <= TrackShape.SleeperTop) return Seen.Sleeper;
                float aside = Math.Abs(Math.Abs(x) - rail);
                if (y <= TrackShape.RailTop && aside <= (y > TrackShape.RailTop - 0.04f ? 0.035f : y > TrackShape.SleeperTop + 0.03f ? 0.0125f : 0.065f)) return Seen.Rail;
            }
            return Seen.Field;
        }

        [Test]
        public void FromAField_PaleStoneShowsBelowTheDarkRails([Values(20f, 60f, 150f)] float away)
        {
            const float eye = 1.7f;
            var seen = new float[4];
            float low = -eye / (away - TrackShape.FootHalf), high = (TrackShape.RailTop - eye) / (away + 1f);
            for (int i = 0; i < 2000; i++)
            {
                float slope = low + (high - low) * (i + 0.5f) / 2000f;
                // Two fifths of the length are sleepers.
                Seen between = Look(away, eye, slope, false, out bool lit), over = Look(away, eye, slope, true, out bool litToo);
                if (between == Seen.Gravel) Assert.IsTrue(lit, "no upright gravel edge");
                if (over == Seen.Gravel) Assert.IsTrue(litToo, "no upright gravel edge");
                seen[(int)between] += 0.61f;
                seen[(int)over] += 0.39f;
            }
            float track = seen[1] + seen[2] + seen[3];
            TestContext.WriteLine($"{away} m: gravel {seen[1] / track:0%}, sleepers {seen[2] / track:0%}, rails {seen[3] / track:0%}, {track / 2000f * (high - low) * 780f:0.0} points high at 900 lines");
            Assert.Greater(seen[(int)Seen.Gravel] / track, 0.42f, "the slope of stones is what one sees most of");
            Assert.Greater(seen[(int)Seen.Rail] / track, 0.2f, "with the rails standing out over it");
        }

        [Test]
        public void TheGravel_LeavesSleepersAndRailsFree_AndLiesAsGravelLies()
        {
            Assert.That(TrackShape.BedTop, Is.InRange(TrackShape.SleeperBottom, TrackShape.SleeperTop - 0.03f), "between the sleepers, not over them");
            Assert.Less(TrackShape.BedTop, TrackShape.RailTop - 0.18f, "wheels run clear of it");
            Assert.Greater(TrackShape.BedHalf, TrackShape.SleeperHalf, "no sleeper hangs over the slope");
            float slope = (TrackShape.BedTop - TrackShape.Foot) / (TrackShape.FootHalf - TrackShape.BedHalf);
            Assert.That(slope, Is.InRange(0.4f, 0.8f), "loose stones hold no steeper");
            Assert.Less(TrackShape.Foot, -0.1f, "the ground under a length of track is not flat");
        }

        [Test]
        public void LengthsOfTrack_GoOnFromEachOther([Values(1.3f, 9f, 24f)] float length)
        {
            HashSet<(int, int)> Outline(int seed, float z)
            {
                var corners = new HashSet<(int, int)>();
                foreach (TrackShape.Face f in TrackShape.Bed(length, seed))
                    foreach (Vector3 p in new[] { f.A, f.B, f.C, f.D })
                        if (MathF.Abs(p.Z - z) < 1e-3f) corners.Add(((int)MathF.Round(p.X * 1000f), (int)MathF.Round(p.Y * 1000f)));
                return corners;
            }
            HashSet<(int, int)> first = Outline(3, length * 0.5f);
            Assert.AreEqual(6, first.Count);
            Assert.IsTrue(first.SetEquals(Outline(8, -length * 0.5f)), "the end of one is the beginning of the next");
            foreach (TrackShape.Face f in TrackShape.Bed(length, 3))
                foreach (Vector3 p in new[] { f.A, f.B, f.C, f.D })
                {
                    Assert.LessOrEqual(p.Y, TrackShape.SleeperTop - 0.03f);
                    Assert.LessOrEqual(MathF.Abs(p.Z), length * 0.5f + 1e-3f);
                    Assert.LessOrEqual(MathF.Abs(p.X), TrackShape.FootHalf + 0.14f);
                }
        }
    }
}
