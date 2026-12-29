using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>Names on the map: each at most once, none over another, and the player's own before those of the land.</summary>
    public class MapLabelsTests
    {
        // Places are gathered first and the waypoint last, so that it is drawn on top; its name must not be the one that finds no room.
        [Test]
        public void InACrowd_TheWaypointAndTheMarkers_KeepTheirNames()
        {
            var names = new MapLabels();
            for (int i = 0; i < 12; i++) names.Add("Northbridge Junction " + i, 400f + i % 3 * 8f, 300f + i / 3 * 6f, 18f, false, MapLabels.Rank.Place);
            int marker = names.Add("Medicine here", 404f, 306f, 24f, false, MapLabels.Rank.Marker);
            int home = names.Add("Home", 400f, 304f, 24f, false, MapLabels.Rank.Home);
            int waypoint = names.Add("Waypoint (12, 40)", 401f, 302f, 24f, false, MapLabels.Rank.Waypoint);
            names.Place();
            Assert.IsTrue(names.Find(waypoint, out float first));
            Assert.AreEqual(12f, first, "right under its symbol");
            Assert.IsTrue(names.Find(home, out _));
            Assert.IsTrue(names.Find(marker, out _));
            int hidden = 0;
            for (int i = 0; i < 12; i++)
                if (!names.Find(i, out _)) hidden++;
            Assert.Greater(hidden, 8, "names of places give way");
        }

        [Test]
        public void TwoSymbolsOnOneSpot_ShareOneName()
        {
            var names = new MapLabels();
            int place = names.Add("Old Quarry", 100f, 100f, 18f, false, MapLabels.Rank.Place);
            int waypoint = names.Add("Old Quarry", 101f, 100f, 24f, false, MapLabels.Rank.Waypoint);
            names.Place();
            Assert.IsTrue(names.Find(waypoint, out _));
            Assert.IsFalse(names.Find(place, out _));
        }

        // The label of a bus at the edge of the map read "· Gullhaven – Harrowgate".
        [Test]
        public void ANameAtTheEdge_IsMovedIntoTheView_AndStaysAtItsSymbol()
        {
            var names = new MapLabels();
            names.Clear(800f);
            const string text = "Bus · Gullhaven – Harrowgate";
            int left = names.Add(text, 12f, 100f, 24f, false, MapLabels.Rank.Own);
            int right = names.Add("Bus · Harrowgate – Gullhaven", 795f, 200f, 24f, false, MapLabels.Rank.Own);
            int middle = names.Add("Old Quarry", 400f, 300f, 24f, false, MapLabels.Rank.Place);
            names.Place();
            float half = (text.Length * 7.4f + 10f) * 0.5f;
            Assert.IsTrue(names.Find(left, out _, out float aside));
            Assert.AreEqual(0f, 12f + aside - half, 0.01f, "it begins at the edge");
            Assert.IsTrue(names.Find(right, out _, out aside));
            Assert.AreEqual(800f, 795f + aside + half, 0.01f, "it ends at the edge");
            Assert.IsTrue(names.Find(middle, out _, out aside));
            Assert.AreEqual(0f, aside);
        }

        // At the foot of the map only the upper third of "Bus · Gullhaven – Saltcombe" was to be seen.
        [Test]
        public void ANameAtTheUpperOrLowerEdge_StandsWhereAllOfItIsInSight()
        {
            const float high = 600f, size = 24f;
            for (float y = 0f; y <= high; y += 5f)
            {
                var names = new MapLabels();
                names.Clear(800f, high);
                int bus = names.Add("Bus · Gullhaven – Saltcombe", 400f, y, size, false, MapLabels.Rank.Own);
                names.Place();
                Assert.IsTrue(names.Find(bus, out float top), $"at {y}: alone there it has room");
                Assert.GreaterOrEqual(y + top, 0f, $"at {y}");
                Assert.LessOrEqual(y + top + 19f, high, $"at {y}");
                Assert.AreEqual(y + size * 0.5f + 19f <= high ? size * 0.5f : -size * 0.5f - 19f, top, 0.01f, $"at {y}: under its symbol, and over it only at the foot");
            }
            // Where another one has the place above, its symbol stands alone: a third of a name says nothing.
            var two = new MapLabels();
            two.Clear(800f, high);
            int home = two.Add("Home", 400f, high - 6f, size, false, MapLabels.Rank.Home), shop = two.Add("Shop", 402f, high - 6f, size, false, MapLabels.Rank.Place);
            two.Place();
            Assert.IsTrue(two.Find(home, out _));
            Assert.IsFalse(two.Find(shop, out _));
        }

        // A symbol is still looked for a little way beyond the edge, where half of it may be in sight.
        [Test]
        public void ASymbolThatSlipsOverTheEdge_TakesItsNameWithIt_AndNeverLeavesHalfOfOne()
        {
            const float wide = 800f, high = 600f, size = 24f, half = (10 * 7.4f + 10f) * 0.5f;
            for (float beyond = 1f; beyond <= 40f; beyond += 1f)
                foreach ((float x, float y) in new[] { (400f, -beyond), (400f, high + beyond), (-beyond, 300f), (wide + beyond, 300f) })
                {
                    var names = new MapLabels();
                    names.Clear(wide, high);
                    int quarry = names.Add("Old Quarry", x, y, size, false, MapLabels.Rank.Place);
                    names.Place();
                    bool named = names.Find(quarry, out float top, out float aside);
                    Assert.AreEqual(beyond <= size * 0.5f, named, $"at {x}, {y}: as long as some of the symbol is to be seen");
                    if (!named) continue;
                    Assert.IsTrue(y + top >= 0f && y + top + 19f <= high && x + aside - half >= -0.01f && x + aside + half <= wide + 0.01f, $"at {x}, {y}: whole");
                    Assert.LessOrEqual(System.Math.Abs(aside), half + size * 0.5f, $"at {x}, {y}: beside its symbol");
                }
        }

        [Test]
        public void ThePlaceOfTheSurvivor_StaysFree()
        {
            var names = new MapLabels();
            names.KeepFree(87f, 107f, 26f, 26f);
            int marker = names.Add("Camp", 100f, 100f, 24f, false, MapLabels.Rank.Marker);
            names.Place();
            Assert.IsTrue(names.Find(marker, out float top));
            Assert.Less(top, 0f, "over its symbol: the arrow stands below it");
        }

        // A district known from the news alone has no symbol: "Crown Hill" lay under the bus that stood in its middle.
        [Test]
        public void ANameWithoutASymbol_StandsClearOfABusOnTheSameSpot([Values(0f, -8f, 5f)] float beside)
        {
            var names = new MapLabels();
            names.KeepFree(289f + beside, 189f + beside, 22f, 22f);
            int bus = names.Add("Bus · Gullhaven – Saltcombe", 300f + beside, 200f + beside, 24f, false, MapLabels.Rank.Own);
            int district = names.Add("Crown Hill", 300f, 200f, 0f, false, MapLabels.Rank.Place);
            names.Place();
            Assert.IsTrue(names.Find(bus, out float own));
            Assert.AreEqual(12f, own, "the bus keeps its own name right under it");
            Assert.IsTrue(names.Find(district, out float top));
            Assert.IsTrue(200f + top >= 211f + beside || 200f + top + 19f <= 189f + beside, $"at {top}: beside the symbol, not under it");
        }
    }
}
