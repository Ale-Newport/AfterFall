using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>What the fall leaves lying in the streets, and where it must not lie.</summary>
    public sealed class StreetDecorTests
    {
        private static readonly Vec3 Middle = new Vec3(1465, 0, 7069);

        private static GameSession City(OutbreakMode mode = OutbreakMode.FirstDays, int seed = 20261107) =>
            OutbreakTests.StandAt(OutbreakTests.Start(mode, seed, .25f), Middle + new Vec3(-9, 0, 8));

        private static List<ChunkContent> Blocks(GameSession g)
        {
            var list = new List<ChunkContent>();
            int cx = WorldLayout.ChunkOf(Middle.X), cz = WorldLayout.ChunkOf(Middle.Z);
            for (int z = cz - 1; z <= cz; z++)
                for (int x = cx - 1; x <= cx; x++) list.Add(g.World.Layout.EnsureChunk(x, z));
            return list;
        }

        // A moment at which every district that ever will has been in a stage for a minute.
        private static double Moment(GameSession g, DistrictStage stage) =>
            g.Outbreak.TimeOf(OutbreakTimeline.HourOf(g.Outbreak.PlaceAt(Middle.X, Middle.Z), stage) + .05);

        private static string Text(DecorPiece p) => $"{p.Spot} {p.Kind} {p.At} {p.Yaw} {p.Seed}";

        [Test]
        public void ADistrictOnlyGetsMoreAndTheSameSeedGivesTheSame()
        {
            GameSession g = City(), twin = City(), other = City(OutbreakMode.FirstDays, 77);
            OutbreakTimeline.Place city = g.Outbreak.PlaceAt(Middle.X, Middle.Z);
            var before = new List<string>();
            var counts = new List<int>();
            List<ChunkContent> blocks = Blocks(g), again = Blocks(twin);
            foreach (DistrictStage stage in new[] { DistrictStage.Uneasy, DistrictStage.Evacuation, DistrictStage.Falling, DistrictStage.Fallen })
            {
                double now = Moment(g, stage);
                Assert.AreEqual(stage, g.Outbreak.StageOf(city, now));
                var pieces = new List<DecorPiece>();
                for (int i = 0; i < blocks.Count; i++)
                {
                    List<DecorPiece> here = g.StreetDecor.For(blocks[i], now);
                    CollectionAssert.AreEqual(here.Select(Text), twin.StreetDecor.For(again[i], now).Select(Text));
                    CollectionAssert.AreEqual(here.Where(p => p.Kind == DecorKind.Wreck).Select(Text), g.StreetDecor.Wrecks(blocks[i], now).Select(Text));
                    pieces.AddRange(here.Where(p => g.Outbreak.PlaceAt(p.At.X, p.At.Z) == city));
                }
                var texts = pieces.Select(Text).ToList();
                foreach (string text in before) CollectionAssert.Contains(texts, text, "What lies there stays there");
                Assert.IsTrue(stage == DistrictStage.Fallen || pieces.All(p => p.Kind != DecorKind.Wreck), "Cars burn last");
                Assert.IsTrue(stage >= DistrictStage.Falling || pieces.All(p => p.Kind != DecorKind.Body));
                before = texts;
                counts.Add(texts.Count);
            }
            for (int i = 1; i < counts.Count; i++) Assert.Greater(counts[i], counts[i - 1] * 1.2, string.Join(", ", counts));
            Assert.Less(counts[0] * 6, counts[3], string.Join(", ", counts));
            foreach (DecorKind kind in Enum.GetValues(typeof(DecorKind)))
                Assert.IsTrue(before.Any(t => t.Contains(" " + kind + " ")), "No " + kind);
            CollectionAssert.AreNotEqual(before, Blocks(other).SelectMany(c => other.StreetDecor.For(c, Moment(other, DistrictStage.Fallen))).Select(Text).ToList());
            Assert.IsEmpty(blocks.SelectMany(c => g.StreetDecor.For(c, g.Outbreak.TimeOf(0))), "A calm street has nothing");
        }

        [Test]
        public void AFallenStreetIsFullOfItAndAnUneasyOneBarely()
        {
            GameSession g = City();
            OutbreakTimeline.Place city = g.Outbreak.PlaceAt(Middle.X, Middle.Z);
            List<ChunkContent> blocks = Blocks(g);
            // Streets between houses, measured inside the same four chunks and the same district.
            float metres = 0;
            foreach (RoadPath r in g.World.Layout.Roads)
            {
                if (r.Rail || r.FootOnly || !r.HasPavements || r.Points.Count < 2) continue;
                Vec3 at = Vec3.Lerp(r.Points[0], r.Points[1], .5f);
                if (blocks.Any(c => WorldLayout.ChunkOf(at.X) == c.X && WorldLayout.ChunkOf(at.Z) == c.Z) && g.Outbreak.PlaceAt(at.X, at.Z) == city)
                    metres += Vec3.DistanceXZ(r.Points[0], r.Points[1]);
            }
            Assert.Greater(metres, 1000);
            float Per100(DistrictStage stage) => blocks.SelectMany(c => g.StreetDecor.For(c, Moment(g, stage))).Count(p => g.Outbreak.PlaceAt(p.At.X, p.At.Z) == city) / metres * 100;
            float uneasy = Per100(DistrictStage.Uneasy), leaving = Per100(DistrictStage.Evacuation), falling = Per100(DistrictStage.Falling), fallen = Per100(DistrictStage.Fallen);
            string seen = $"{uneasy:0.0}, {leaving:0.0}, {falling:0.0}, {fallen:0.0} things on 100 m of {metres:0} m";
            Assert.That(uneasy, Is.InRange(.4f, 2f), seen);
            Assert.That(leaving, Is.InRange(2f, 6f), seen);
            Assert.That(falling, Is.InRange(5f, 11f), seen);
            Assert.That(fallen, Is.InRange(8f, 16f), seen);
        }

        [Test]
        public void ItLiesInNobodysWay()
        {
            GameSession g = City();
            double now = Moment(g, DistrictStage.Fallen);
            var map = new StreetMap(g.World.Layout);
            var doors = new List<StreetMap.Door>();
            var fronts = Blocks(g).SelectMany(c => c.Blocks).Where(b => BuildingPlans.IsCityBlock(b.Kind)).Select(b => (Block: b, Front: BuildingPlans.FrontOf(b))).ToList();
            var roads = g.World.Layout.Roads.Where(r => Vec3.DistanceXZ(r.Points[0], Middle) < 1200).ToList();
            int pieces = 0;
            foreach (DecorPiece p in Blocks(g).SelectMany(c => g.StreetDecor.For(c, now)))
            {
                pieces++;
                bool wall = p.Kind == DecorKind.BoardedWindow || p.Kind == DecorKind.Warning || p.Kind == DecorKind.BrokenGlass;
                // The doors stand beside the stairs, not where the path to the house ends.
                foreach ((PropPlacement b, StreetFront front) in fronts)
                {
                    if (Vec3.DistanceXZ(b.Position, p.At) > b.Size.X + b.Size.Z) continue;
                    Vec3 local = WorldGenerator.Rotate(p.At - b.Position, -b.Yaw);
                    float ahead = local.Z - b.Size.Z * .5f;
                    if (ahead < -.1f || ahead > StreetDecor.DoorClear) continue;
                    foreach (float door in front.Doors) Assert.Greater(Math.Abs(local.X - door), wall ? 1.5f : .8f, "At a door: " + Text(p));
                }
                doors.Clear();
                if (!wall) map.DoorsNear(p.At, 3f, doors);
                foreach (StreetMap.Door d in doors)
                {
                    // About the middle of the doorway, and where somebody stands who opens it: beside the handle, out of the way of the leaf.
                    Assert.Greater(Vec3.DistanceXZ(d.Middle, p.At), StreetDecor.DoorClear, Text(p));
                    // Papers lie flat, and people walk over them.
                    if (p.Kind != DecorKind.Papers) Assert.Greater(Vec3.DistanceXZ(d.Step, p.At), 1.2f, "Where the door is opened: " + Text(p));
                }
                if (wall)
                {
                    double yaw = p.Yaw * Math.PI / 180;
                    var outward = new Vec3((float)Math.Sin(yaw), 0, (float)Math.Cos(yaw));
                    Assert.IsTrue(map.Inside(p.At - outward * .3f), "On a wall: " + Text(p));
                    Assert.IsFalse(map.Inside(p.At + outward * .3f), "On the outside of it: " + Text(p));
                    continue;
                }
                Assert.IsFalse(map.Inside(p.At, .2f), Text(p));
                foreach (RoadPath r in roads)
                    for (int i = 0; i + 1 < r.Points.Count; i++)
                        Assert.Greater(WorldLayout.DistanceToSegmentXZ(p.At.X, p.At.Z, r.Points[i], r.Points[i + 1], out _), r.Width * .5f + (p.Kind == DecorKind.Wreck ? 1f : .2f), "In the road: " + Text(p));
                foreach (StreetTraffic.District d in g.Traffic.Districts)
                    Assert.Greater(Math.Min(Vec3.DistanceXZ(d.A, p.At), Vec3.DistanceXZ(d.B, p.At)), StreetDecor.CrossingClear, Text(p));
            }
            Assert.Greater(pieces, 60);
        }

        // Half a thing's footprint, across and along the way it faces (CityMesher.Aftermath; a wreck is a car).
        private static (float X, float Z) Footprint(DecorKind kind)
        {
            switch (kind)
            {
                case DecorKind.Wreck: return (.95f, 2.2f);
                case DecorKind.Body: return (.5f, 1.02f);
                case DecorKind.PoliceTape: return (1.62f, .17f);
                case DecorKind.Luggage: return (.85f, .4f);
                case DecorKind.BoardedWindow: return (1.06f, .15f);
                case DecorKind.BrokenGlass: return (.95f, .15f);
                case DecorKind.Warning: return (.45f, .05f);
                default: return (.1f, .1f);
            }
        }

        // Whether two level rectangles overlap: some side of one of them has the other wholly beyond it, or they do.
        private static bool Overlap(Vec3 a, float yawA, (float X, float Z) halfA, Vec3 b, float yawB, (float X, float Z) halfB)
        {
            (double X, double Z)[] Axes(float yaw)
            {
                double r = yaw * Math.PI / 180;
                return new[] { (Math.Cos(r), -Math.Sin(r)), (Math.Sin(r), Math.Cos(r)) };
            }
            (double X, double Z)[] own = Axes(yawA), other = Axes(yawB);
            double Reach((double X, double Z)[] axes, (float X, float Z) half, (double X, double Z) n) =>
                Math.Abs(axes[0].X * n.X + axes[0].Z * n.Z) * half.X + Math.Abs(axes[1].X * n.X + axes[1].Z * n.Z) * half.Z;
            foreach ((double X, double Z) n in own.Concat(other))
                if (Math.Abs((b.X - a.X) * n.X + (b.Z - a.Z) * n.Z) > Reach(own, halfA, n) + Reach(other, halfB, n)) return false;
            return true;
        }

        [TestCase("northbridge", 300)]
        [TestCase("gullhaven", 40)]
        [TestCase("kesselmouth", 100)]
        public void NothingBlocksARealDoorOrGrowsOutOfALampPost(string town, int fronts)
        {
            GameSession g = OutbreakTests.Start(OutbreakMode.WeeksLater);
            Vec3 centre = g.Outbreak.Find(town).Center;
            var chunks = new List<ChunkContent>();
            int cx = WorldLayout.ChunkOf(centre.X), cz = WorldLayout.ChunkOf(centre.Z);
            for (int z = cz - 2; z <= cz + 2; z++)
                for (int x = cx - 2; x <= cx + 2; x++)
                    if (g.World.Layout.EnsureChunk(x, z) is ChunkContent c) chunks.Add(c);
            var blocks = chunks.SelectMany(k => k.Blocks).Where(b => BuildingPlans.IsCityBlock(b.Kind)).Select(b => (Block: b, Front: BuildingPlans.FrontOf(b))).ToList();
            var lamps = chunks.SelectMany(k => k.TownLamps.Select(l => l.Point).Concat(k.StreetSides.Where(s => s.Detail == ChunkContent.Kerb.Lamp).Select(s => s.Point))).ToList();
            var signals = g.Traffic.Districts.SelectMany(d => d.Posts).ToList();
            Vec3 At(PropPlacement b, float x, float z) => b.Position + WorldGenerator.Rotate(new Vec3(x, 0, b.Size.Z * .5f + z), b.Yaw);

            var problems = new List<string>();
            var seen = new Dictionary<DecorKind, int>();
            foreach (DecorPiece p in chunks.SelectMany(k => g.StreetDecor.For(k, g.Now)))
            {
                seen[p.Kind] = seen.TryGetValue(p.Kind, out int n) ? n + 1 : 1;
                (float X, float Z) half = Footprint(p.Kind);
                bool wall = p.Kind == DecorKind.BoardedWindow || p.Kind == DecorKind.Warning || p.Kind == DecorKind.BrokenGlass;
                foreach ((PropPlacement b, StreetFront front) in blocks)
                {
                    if (Vec3.DistanceXZ(b.Position, p.At) > b.Size.X + b.Size.Z) continue;
                    // The door, its frame and its step.
                    foreach (float door in front.Doors)
                        if (Overlap(p.At, p.Yaw, half, At(b, door, .45f), b.Yaw, (wall ? 1.06f : .8f, .6f))) problems.Add($"{town}: at a door of {b.Kind}: {Text(p)}");
                    if (!wall || p.Kind == DecorKind.Warning || Vec3.DistanceXZ(At(b, 0, 0), p.At) > b.Size.X * .5f || Math.Abs(WorldGenerator.Rotate(p.At - b.Position, -b.Yaw).Z - b.Size.Z * .5f) > .05f) continue;
                    if (!front.Bays.Any(bay => Vec3.DistanceXZ(At(b, bay, 0), p.At) < .05f)) problems.Add($"{town}: no window there: {Text(p)}");
                }
                if (wall || p.Kind == DecorKind.Papers) continue;
                foreach (Vec3 lamp in lamps)
                    if (Vec3.DistanceXZ(lamp, p.At) < 5f && Overlap(p.At, p.Yaw, half, lamp, 0, (.16f, .16f))) problems.Add($"{town}: in a lamp post: {Text(p)}");
                foreach (Vec3 post in signals)
                    if (p.Kind == DecorKind.Wreck && Vec3.DistanceXZ(post, p.At) < 5f && Overlap(p.At, p.Yaw, half, post, 0, (.16f, .16f))) problems.Add($"{town}: in a signal: {Text(p)}");
            }
            string counts = $"{blocks.Count} fronts, {lamps.Count} lamps, " + string.Join(", ", seen.OrderBy(k => k.Key).Select(k => $"{k.Value} {k.Key}"));
            Assert.IsEmpty(problems, $"{problems.Count} of {counts}\n" + string.Join("\n", problems.OrderBy(t => t, StringComparer.Ordinal).Where((t, i) => i % (1 + problems.Count / 12) == 0)));
            Assert.GreaterOrEqual(blocks.Count, fronts, counts);
            Assert.Greater(seen.Values.Sum(), fronts, counts);
            TestContext.WriteLine(counts);
        }

        [Test]
        public void BoardsAndBrokenGlassSitOnWindowsTheRealHouseHas()
        {
            GameSession g = OutbreakTests.Start(OutbreakMode.WeeksLater);
            int on = 0, off = 0;
            foreach (ChunkContent c in Blocks(g))
            {
                var pieces = g.StreetDecor.For(c, g.Now).Where(p => p.Kind == DecorKind.BoardedWindow || p.Kind == DecorKind.BrokenGlass).ToList();
                foreach (PropPlacement b in c.Blocks.Where(b => BuildingPlans.IsCityBlock(b.Kind)))
                {
                    StreetFront real = null;
                    foreach (DecorPiece p in pieces)
                    {
                        Vec3 local = WorldGenerator.Rotate(p.At - b.Position, -b.Yaw);
                        if (Math.Abs(local.X) > b.Size.X * .5f || Math.Abs(local.Z - b.Size.Z * .5f) > .05f) continue;
                        real ??= BuildingPlans.FrontOf(BuildingPlans.PlaceCityBlock(b).Plan);
                        if (real.Windows.Any(w => Math.Abs(w - local.X) < .1f)) on++;
                        else off++;
                    }
                }
            }
            Assert.Greater(on, 60);
            // Inside some blocks of flats a wall takes a window away that the street front cannot know of.
            Assert.LessOrEqual(off, on * .03f, $"{off} of {on + off} on a bare wall");
        }

        [TestCase(DistrictStage.Evacuation)]
        [TestCase(DistrictStage.Falling)]
        [TestCase(DistrictStage.Fallen)]
        public void NoWindowIsBoardedUpOrBrokenTwice(DistrictStage stage)
        {
            GameSession g = City();
            List<DecorPiece> windows = Blocks(g).SelectMany(c => g.StreetDecor.For(c, Moment(g, stage)))
                .Where(p => p.Kind == DecorKind.BoardedWindow || p.Kind == DecorKind.BrokenGlass).ToList();
            Assert.Greater(windows.Count, 20);
            List<string> twice = windows.GroupBy(p => (Math.Round(p.At.X, 1), Math.Round(p.At.Z, 1))).Where(w => w.Count() > 1).Select(w => string.Join(" + ", w.Select(Text))).ToList();
            Assert.IsEmpty(twice, $"{twice.Count} of {windows.Count} windows:\n" + string.Join("\n", twice.Take(5)));
        }

        [Test]
        public void BurntCarsStandInFallenStreetsAndAreSalvageLikeAnyOther()
        {
            GameSession g = City();
            TestSupport.Run(g, 1.5);
            Assert.IsEmpty(Wrecks(g));
            OutbreakTests.At(g, OutbreakTimeline.HourOf(g.Outbreak.PlaceAt(Middle.X, Middle.Z), DistrictStage.Fallen) + .1);
            // They appear in the distance first.
            Assert.IsTrue(Wrecks(g).All(n => Vec3.DistanceXZ(n.Position, g.Player.Position) >= 229));
            GameSession back = OutbreakTests.Reload(g);
            back.Threats.SpawningEnabled = false;
            TestSupport.Run(back, 2.5);
            List<ResourceNodeState> wrecks = Wrecks(back);
            Assert.IsNotEmpty(wrecks, "A loaded street has them all along");
            Assert.AreEqual(wrecks.Count, wrecks.Select(n => n.SeedKey).Distinct().Count());
            GameSession twin = OutbreakTests.Reload(back);
            TestSupport.Run(twin, 2.5);
            CollectionAssert.AreEquivalent(wrecks.Select(n => n.SeedKey + n.Position), Wrecks(twin).Select(n => n.SeedKey + n.Position));

            // One that has been worked on is remembered as it is.
            ResourceNodeState one = wrecks.OrderBy(n => n.SeedKey, StringComparer.Ordinal).First();
            one.Touched = true;
            one.RemainingHarvests--;
            GameSession later = OutbreakTests.Reload(back);
            TestSupport.Run(later, 2.5);
            Assert.AreEqual(one.RemainingHarvests, Wrecks(later).Single(n => n.SeedKey == one.SeedKey).RemainingHarvests);
            Assert.AreEqual(wrecks.Count, Wrecks(later).Count);
        }

        [Test]
        public void MovingTheOutbreakBackClearsTheStreets()
        {
            GameSession g = City();
            OutbreakTests.At(g, OutbreakTimeline.HourOf(g.Outbreak.PlaceAt(Middle.X, Middle.Z), DistrictStage.Fallen) + .1);
            g = OutbreakTests.Reload(g);
            g.Creative.EnableDeveloperTools();
            TestSupport.Run(g, 2.5);
            Assert.IsNotEmpty(Wrecks(g));
            OpResult r = g.Creative.SetOutbreakDay(1);
            Assert.IsTrue(r.Ok, r.Message);
            TestSupport.Run(g, 1.5);
            Assert.IsEmpty(Wrecks(g));
        }

        [Test]
        public void AStandingWreckIsStillThereAfterASaveWhateverIsBesideIt()
        {
            GameSession g = City();
            OutbreakTests.At(g, OutbreakTimeline.HourOf(g.Outbreak.PlaceAt(Middle.X, Middle.Z), DistrictStage.Fallen) + .1);
            g = OutbreakTests.Reload(g);
            g.Threats.SpawningEnabled = false;
            TestSupport.Run(g, 2.5);
            List<ResourceNodeState> wrecks = Wrecks(g).OrderBy(n => Vec3.DistanceXZ(n.Position, g.Player.Position)).Take(3).ToList();
            Assert.AreEqual(3, wrecks.Count);
            Assert.IsTrue(wrecks.All(n => !n.Touched));
            // Nothing would be put there now: a crate the survivor built, a car they parked, and the survivor.
            TestSupport.Build(g.World, "storage_crate", wrecks[0].Position + new Vec3(3f, 0f, 0f));
            VehicleState car = g.World.Vehicles.Values.First();
            car.Position = wrecks[1].Position + new Vec3(0f, 0f, 3f);
            g.Player.Position = wrecks[2].Position + new Vec3(2f, 0f, 0f);
            string Standing(GameSession s) => string.Join("\n", wrecks.Select(w => s.World.ResourceNodes.Values.SingleOrDefault(n => n.SeedKey == w.SeedKey))
                .Select(n => n == null ? "gone" : $"{n.Id} {n.SeedKey} {n.Position} {n.Yaw} {n.RemainingHarvests} {n.Touched}"));
            string before = Standing(g);
            GameSession back = OutbreakTests.Reload(g);
            back.Threats.SpawningEnabled = false;
            Assert.AreEqual(before, Standing(back));
            TestSupport.Run(back, 2.5);
            Assert.AreEqual(before, Standing(back));

            // Untouched, they are still put away with their streets and brought back with them.
            back.Player.Position = back.World.Layout.Ground(Middle.X + 6000, Middle.Z);
            TestSupport.Run(back, 4);
            Assert.IsFalse(Wrecks(back).Any(n => wrecks.Any(w => w.SeedKey == n.SeedKey)));
        }

        [Test]
        public void WithoutAnOutbreakNothingOfItExists()
        {
            GameSession g = City(OutbreakMode.Off);
            TestSupport.Run(g, 3);
            Assert.IsNull(g.StreetDecor);
            Assert.IsEmpty(Wrecks(g));
        }

        private static List<ResourceNodeState> Wrecks(GameSession g) =>
            g.World.ResourceNodes.Values.Where(n => n.DefId == "wreck_car" && n.SeedKey.Contains(":fall")).ToList();
    }
}
