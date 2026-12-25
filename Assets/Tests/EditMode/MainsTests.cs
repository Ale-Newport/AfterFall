using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Outbreak;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>The city's mains through the fall: on, failing, and off for good.</summary>
    public sealed class MainsTests
    {
        private const double Minute = 1 / 60.0;

        [Test]
        public void TheMainsHoldWhileADistrictStandsFailWhileItFallsAndGoOffForGood()
        {
            OutbreakTimeline t = OutbreakTests.Start(OutbreakMode.FirstDays).Outbreak;
            foreach (OutbreakTimeline.Place p in t.Places.Where(p => !p.HoldsOut))
            {
                double fallen = OutbreakTimeline.HourOf(p, DistrictStage.Fallen);
                Assert.That(p.DarkAt - fallen, Is.InRange(OutbreakTimeline.MainsLeast, OutbreakTimeline.MainsMost), p.Id);
                for (double h = 0; h < p.FallsAt; h += .1) Assert.AreEqual(1f, t.MainsAt(p, t.TimeOf(h)), $"{p.Id} at {h}");
                int on = 0, minutes = 0, cuts = 0;
                bool dim = false, lit = true;
                for (double h = p.FallsAt; h < fallen; h += Minute, minutes++)
                {
                    float power = t.MainsAt(p, t.TimeOf(h));
                    if (power == 1f) on++;
                    else if (power > 0f) dim = true;
                    if (lit && power < 1f) cuts++;
                    lit = power == 1f;
                }
                Assert.GreaterOrEqual(cuts, 5, p.Id);
                Assert.IsTrue(dim, "The lamps flicker as they go: " + p.Id);
                Assert.That(on / (float)minutes, Is.InRange(.5f, .95f), p.Id);
                for (double h = fallen; h < p.DarkAt; h += .1) Assert.AreEqual(1f, t.MainsAt(p, t.TimeOf(h)), $"{p.Id} at {h}");
                for (double h = p.DarkAt + Minute; h < 600; h += 1.7) Assert.AreEqual(0f, t.MainsAt(p, t.TimeOf(h)), $"{p.Id} at {h}");
            }
            foreach (OutbreakTimeline.Place p in t.Places.Where(p => p.HoldsOut))
                for (double h = 0; h < 600; h += .7) Assert.AreEqual(1f, t.MainsAt(p, t.TimeOf(h)), p.Id);
            Assert.AreEqual(t.Places.Count(p => !p.HoldsOut), t.Places.Where(p => !p.HoldsOut).Select(p => p.DarkAt - p.FallsAt).Distinct().Count(), "Each district goes at an hour of its own");
        }

        [Test]
        public void TheSameSeedAndAReloadGiveTheSameCuts()
        {
            GameSession g = OutbreakTests.Start(OutbreakMode.FirstDays), quick = OutbreakTests.Start(OutbreakMode.FirstDays, pace: 2f), other = OutbreakTests.Start(OutbreakMode.FirstDays, 77);
            Vec3 at = g.Outbreak.Find("northbridge").Center;
            List<float> Through(GameSession s, Vec3 place) => Enumerable.Range(0, 60 * 60).Select(i => s.Outbreak.MainsAt(place, s.Outbreak.TimeOf(i * Minute))).ToList();
            List<float> cuts = Through(g, at);
            Assert.IsTrue(cuts.Contains(0f) && cuts.Contains(1f));
            CollectionAssert.AreEqual(cuts, Through(OutbreakTests.Reload(g), at));
            CollectionAssert.AreEqual(cuts, Through(quick, at), "The pace stretches them like the rest of the fall");
            CollectionAssert.AreNotEqual(cuts, Through(other, at));
        }

        [Test]
        public void WeeksLaterOnlyThePlacesThatHoldOutHaveLight()
        {
            GameSession g = OutbreakTests.Start(OutbreakMode.WeeksLater);
            foreach (OutbreakTimeline.Place p in g.Outbreak.Places) Assert.AreEqual(p.HoldsOut ? 1f : 0f, g.MainsAt(p.Center), p.Id);
        }

        [Test]
        public void WithoutAnOutbreakTheMainsStayOn()
        {
            GameSession g = OutbreakTests.Start(OutbreakMode.Off);
            var middle = new Vec3(1360, 0, 6970);
            Assert.AreEqual(1f, g.MainsAt(middle));
            OpResult r = g.StartOutbreak(OutbreakMode.WeeksLater);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual(0f, g.MainsAt(middle), "Begun by hand it counts as well");
        }
    }
}
