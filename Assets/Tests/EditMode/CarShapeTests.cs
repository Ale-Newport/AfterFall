using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using Afterfall.Core;
using Afterfall.Domain.Vehicles;
using Afterfall.Presentation;
using Afterfall.Presentation.Art;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>The models of the vehicles, measured: closed skins, wheels and doors that move free, and everything where the game reaches for it.</summary>
    public sealed class CarShapeTests
    {
        private static readonly Dictionary<(string, int), CarModel> Made = new Dictionary<(string, int), CarModel>();
        private static readonly string[] Bodies = CarForge.Visuals.ToArray();

        private static CarModel Car(string visual, int level = 0)
        {
            lock (Made)
            {
                if (!Made.TryGetValue((visual, level), out CarModel m)) Made[(visual, level)] = m = CarForge.Make(visual, level);
                return m;
            }
        }

        private static VehicleDefinition Def(string visual) => TestSupport.Content.Vehicles.Values.First(d => d.Visual == visual);

        [Test]
        public void EveryVehicleOfTheGame_HasABodyOfItsOwn()
        {
            foreach (VehicleDefinition d in TestSupport.Content.Vehicles.Values) Assert.Contains(d.Visual, Bodies, d.Id);
            Assert.AreEqual(10, Bodies.Distinct().Count());
        }

        [Test]
        public void Models_StandAsTheDefinitionsSay([ValueSource(nameof(Bodies))] string visual)
        {
            VehicleDefinition d = Def(visual);
            CarModel m = Car(visual);
            CarFigures f = m.Figures;
            Assert.AreEqual(d.WheelFrontZ, f.Wheels[0].Z, 1e-3f);
            Assert.AreEqual(d.WheelRearZ, f.Wheels[2].Z, 1e-3f);
            Assert.AreEqual(d.WheelHalfTrack, f.Wheels[1].X, 1e-3f);
            Assert.AreEqual(d.WheelRadius, f.WheelRadius, 1e-3f);
            Assert.Less(Vector3.Distance(new Vector3(d.FillerX, d.FillerY, d.FillerZ), f.Filler), 0.005f, "the filler");
            m.Bounds(out Vector3 low, out Vector3 high);
            // Mirrors, bumpers, a step and a push bar stand out by a few centimetres; aerials and roof signs by more, upwards only.
            Assert.Less(high.X, d.SizeX * 0.5f + 0.055f);
            Assert.Greater(low.X, -d.SizeX * 0.5f - 0.055f);
            Assert.Less(high.Z, d.SizeZ * 0.5f + 0.065f);
            Assert.Greater(low.Z, -d.SizeZ * 0.5f - 0.065f);
            Assert.Less(high.Y, d.SizeY + 0.15f);
            Assert.Less(f.Roof, d.SizeY + 0.045f);
            Assert.Greater(f.Roof, d.SizeY - (visual == "atv" ? 0.2f : 0.13f));
            Assert.AreEqual(0f, low.Y, 0.01f, "the tyres stand on the ground");
            Assert.Less(m.Body.Mesh.Vertices.Where(v => v.K.X == (float)CarStuff.Trim || v.K.X == (float)CarStuff.Cloth).Max(v => v.P.Y), f.Roof + 0.001f, "the lining stays inside");
            for (int level = 1; level < CarForge.Levels; level++)
            {
                Car(visual, level).Bounds(out Vector3 l, out Vector3 h);
                Assert.Less(Math.Abs(h.Z - high.Z) + Math.Abs(l.Z - low.Z), 0.06f, "level " + level + " is as long");
                Assert.Less(Math.Abs(h.X - high.X), 0.015f, "level " + level + " is as wide, its mirrors with it");
            }
        }

        [Test]
        public void Models_AreSound_AndWithinTheirBudget([ValueSource(nameof(Bodies))] string visual)
        {
            int[] most = { 64000, 18500, 5600 };
            for (int level = 0; level < CarForge.Levels; level++)
            {
                CarModel m = Car(visual, level);
                int count = m.Whole(true).Triangles;
                Assert.Less(count, most[level], $"triangles at level {level}");
                var wrong = new Dictionary<string, float>();
                foreach (CarPart part in m.Parts().Concat(m.Turning).Append(m.WheelLeft).Append(m.WheelRight))
                {
                    foreach (CarVertex v in part.Mesh.Vertices)
                    {
                        Assert.IsTrue(!float.IsNaN(v.P.X + v.P.Y + v.P.Z) && Math.Abs(v.N.Length() - 1f) < 0.02f, $"{part.Name}, level {level}: {v.P}, {v.N}");
                        Assert.IsTrue(v.C.X >= 0f && v.C.X <= 1f && v.C.W >= 0f && v.C.W <= 1f && v.K.X >= 0f && v.K.X <= (float)CarStuff.Thread && v.K.Y >= 0f && v.K.Y <= 15f && Math.Abs(v.K.Z) <= 1f && v.K.W >= 0f && v.K.W <= 1f, part.Name + " is dressed");
                    }
                    List<int> solid = part.Mesh.Solid;
                    for (int t = 0; t < solid.Count; t += 3)
                    {
                        CarVertex a = part.Mesh.Vertices[solid[t]], b = part.Mesh.Vertices[solid[t + 1]], c = part.Mesh.Vertices[solid[t + 2]];
                        Vector3 face = Vector3.Cross(b.P - a.P, c.P - a.P);
                        // Both the drawing order and the light must say the same of which side is out.
                        if (Vector3.Dot(Vector3.Normalize(face), a.N + b.N + c.N) < -0.6f)
                        {
                            string at = $"{part.Name} {(CarStuff)(int)a.K.X} {a.P.X:0.0} {a.P.Y:0.0} {a.P.Z:0.0}";
                            wrong[at] = (wrong.TryGetValue(at, out float area) ? area : 0f) + face.Length() * 5000f;
                        }
                    }
                    Assert.IsTrue(part.Mesh.Solid.Concat(part.Mesh.Glass).All(i => i >= 0 && i < part.Mesh.Vertices.Count));
                    Assert.IsTrue(part.Mesh.Glass.All(i => part.Mesh.Vertices[i].K.X == (float)CarStuff.Glass), part.Name + ": only glass is seen through");
                }
                Assert.Less(wrong.Values.Sum(), 130f, $"square centimetres turned inside out at level {level}: " + string.Join("; ", wrong.OrderByDescending(w => w.Value).Take(9).Select(w => $"{w.Value:0.00} {w.Key}")));
                if (level == 2) Assert.AreEqual(0, m.Whole(true).Glass.Count, "far off one mesh hides all");
            }
        }

        /// <summary>
        /// Looks at the vehicle from seven sides and asks of every spot whether the nearest face there looks back: a hole in the skin
        /// or a panel turned inside out shows the back of something.
        /// </summary>
        [Test]
        public void Skins_AreClosed_AndLookOutwards([ValueSource(nameof(Bodies))] string visual)
        {
            var ways = new[] { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitZ, -Vector3.UnitZ, Vector3.UnitY, Vector3.Normalize(new Vector3(-1f, 0.5f, 1f)), Vector3.Normalize(new Vector3(1f, 0.5f, -1f)) };
            for (int level = 0; level < CarForge.Levels; level++)
            {
                CarMesh mesh = Car(visual, level).Whole(true);
                foreach (Vector3 way in ways)
                {
                    (int seen, int backs, string where) = Look(mesh, way, 0.012f);
                    Assert.Greater(seen, 5000);
                    Assert.Less(backs / (float)seen, 0.002f, $"backs seen from {way} at level {level}: {backs} of {seen}, most of {where}");
                }
            }
        }

        /// <summary>How many cells of the picture a mesh covers (<see cref="Picture"/>), and how many of them show the back of a face.</summary>
        private static (int Seen, int Backs, string Where) Look(CarMesh mesh, Vector3 way, float cell)
        {
            int[] on = Picture(mesh, way, cell, out float[] depth);
            (Vector3 right, Vector3 up) = Axes(way);
            int seen = 0, backs = 0;
            var where = new Dictionary<string, int>();
            for (int i = 0; i < on.Length; i++)
            {
                if (on[i] == 0) continue;
                seen++;
                // Down a shut line one sees a hem from behind: a hole is wider than a slit.
                if (on[i] > 0 || on[i - 1] >= 0 || on[i - Wide] >= 0 || on[i - Wide - 1] >= 0) continue;
                CarVertex v = mesh.Vertices[-on[i] - 1];
                backs++;
                Vector3 spot = right * ((i % Wide - Wide / 2 + 0.5f) * cell) + up * ((i / Wide - Wide / 2 + 0.5f) * cell) + way * depth[i];
                string at = $"{(CarStuff)(int)v.K.X} at {spot.X:0.0} {spot.Y:0.0} {spot.Z:0.0}";
                where[at] = where.TryGetValue(at, out int n) ? n + 1 : 1;
            }
            return (seen, backs, string.Join("; ", where.OrderByDescending(w => w.Value).Take(6).Select(w => $"{w.Value} {w.Key}")));
        }

        /// <summary>Cells along a side of a picture.</summary>
        private const int Wide = 520;

        private static (Vector3 Right, Vector3 Up) Axes(Vector3 way)
        {
            Vector3 right = Vector3.Normalize(Vector3.Cross(Math.Abs(way.Y) > 0.9f ? Vector3.UnitZ : Vector3.UnitY, way));
            return (right, Vector3.Cross(way, right));
        }

        /// <summary>
        /// What one sees of a mesh from far off to the side of <paramref name="way"/>, in cells of so many metres: one more than the
        /// first corner of the nearest face, below nought where that face shows its back, and nought beside the vehicle.
        /// </summary>
        private static int[] Picture(CarMesh mesh, Vector3 way, float cell, out float[] depth)
        {
            (Vector3 right, Vector3 up) = Axes(way);
            var on = new int[Wide * Wide];
            depth = new float[on.Length];
            for (int i = 0; i < depth.Length; i++) depth[i] = float.MinValue;
            Vector3 On(int i)
            {
                Vector3 p = mesh.Vertices[i].P;
                return new Vector3(Vector3.Dot(p, right) / cell + Wide / 2f, Vector3.Dot(p, up) / cell + Wide / 2f, Vector3.Dot(p, way));
            }
            foreach (List<int> faces in new[] { mesh.Solid, mesh.Glass })
                for (int t = 0; t < faces.Count; t += 3)
                {
                    // What is left of a smashed window is not there while the window is.
                    if (mesh.Vertices[faces[t]].K.Y == (float)CarLight.Shards) continue;
                    Vector3 a = On(faces[t]), b = On(faces[t + 1]), c = On(faces[t + 2]);
                    float area = (b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y);
                    if (Math.Abs(area) < 1e-6f) continue;
                    int x0 = Math.Max(0, (int)MathF.Ceiling(MathF.Min(a.X, MathF.Min(b.X, c.X)) - 0.5f)), x1 = Math.Min(Wide - 1, (int)MathF.Floor(MathF.Max(a.X, MathF.Max(b.X, c.X)) - 0.5f));
                    int y0 = Math.Max(0, (int)MathF.Ceiling(MathF.Min(a.Y, MathF.Min(b.Y, c.Y)) - 0.5f)), y1 = Math.Min(Wide - 1, (int)MathF.Floor(MathF.Max(a.Y, MathF.Max(b.Y, c.Y)) - 0.5f));
                    for (int y = y0; y <= y1; y++)
                        for (int x = x0; x <= x1; x++)
                        {
                            float px = x + 0.5f, py = y + 0.5f, w1 = ((px - a.X) * (c.Y - a.Y) - (c.X - a.X) * (py - a.Y)) / area, w2 = ((b.X - a.X) * (py - a.Y) - (px - a.X) * (b.Y - a.Y)) / area;
                            if (w1 < 0f || w2 < 0f || w1 + w2 > 1f) continue;
                            float z = a.Z + (b.Z - a.Z) * w1 + (c.Z - a.Z) * w2;
                            // Two sheets that lie on each other to a tenth of a millimetre are one.
                            if (z <= depth[y * Wide + x] + (area > 0f ? -1e-4f : 1e-4f)) continue;
                            depth[y * Wide + x] = z;
                            on[y * Wide + x] = area < 0f ? -faces[t] - 1 : faces[t] + 1;
                        }
                }
            return on;
        }

        /// <summary>
        /// From across the street the gap of a door is finer than a pixel, and drawn as it is it falls apart into dashes. With its ribbon
        /// opened to a pixel, as the shader does it, every spot along it shows, unless something else stands before it.
        /// </summary>
        [Test]
        public void ShutLines_ShowWithoutABreak_FromAcrossTheStreet([Values("sedan", "hatchback", "wagon", "suv", "pickup", "van", "taxi", "police", "ambulance")] string visual, [Values(0, 1)] int level)
        {
            Assert.Greater(ShownOfShutLines(visual, level, -Vector3.UnitX, 0.013f, 0.5f, out float metres), 0.985f); // of a picture 900 high, ten metres away
            Assert.Greater(metres, 5f, "metres of shut lines on a side");
        }

        /// <summary>The same for a person who stands before the car and sees its bonnet nearly edge on.</summary>
        [Test]
        public void ShutLines_ShowWithoutABreak_OverTheBonnet([Values("sedan", "hatchback", "wagon", "suv", "pickup", "van", "taxi", "police", "ambulance")] string visual, [Values(0, 1)] int level)
        {
            Assert.Greater(ShownOfShutLines(visual, level, Vector3.Normalize(new Vector3(-0.42f, 0.2f, 0.88f)), 0.0095f, 0.12f, out float metres), 0.985f);
            Assert.Greater(metres, 3f, "metres of shut lines");
        }

        /// <summary>
        /// How much of the shut lines on the left half that face a view at least so far is seen in it, with their ribbons opened to a pixel as
        /// CarLine in AfterfallCar.hlsl does it.
        /// </summary>
        private static float ShownOfShutLines(string visual, int level, Vector3 way, float pixel, float facing, out float metres)
        {
            CarMesh mesh = CarForge.Make(visual, level).Whole(true);
            var lines = new List<(Vector3 A, Vector3 B)>();
            for (int t = 0; t < mesh.Solid.Count; t += 3)
            {
                CarVertex a = mesh.Vertices[mesh.Solid[t]], b = mesh.Vertices[mesh.Solid[t + 2]];
                if (a.K.X == (float)CarStuff.Line && Vector3.Dot(a.N, way) > facing && a.P.X < 0f && (a.P - b.P).LengthSquared() > 1e-8f) lines.Add((a.P, b.P));
            }
            // Folded they are not in the picture: whatever is before a line there hides it.
            Picture(mesh, way, pixel, out float[] depth);
            for (int i = 0; i < mesh.Vertices.Count; i++)
            {
                CarVertex v = mesh.Vertices[i];
                if (v.K.X != (float)CarStuff.Line) continue;
                var across = new Vector3(CarForge.Unpacked(v.C.X), CarForge.Unpacked(v.C.Y), CarForge.Unpacked(v.C.Z));
                Assert.AreEqual(1f, across.Length(), 0.02f);
                Assert.Less(Math.Abs(Vector3.Dot(across, v.N)), 0.2f, "it lies in the panel");
                float along = Vector3.Dot(way, Vector3.Cross(v.N, across)), wide = 0.6f * pixel / MathF.Max(0.12f, MathF.Abs(Vector3.Dot(way, v.N)) / MathF.Sqrt(MathF.Max(0.01f, 1f - along * along)));
                v.P += across * wide + way * (0.003f + wide);
                mesh.Vertices[i] = v;
            }
            int[] on = Picture(mesh, way, pixel, out _);
            (Vector3 right, Vector3 up) = Axes(way);
            int all = 0, shown = 0;
            var missing = new Dictionary<string, int>();
            foreach ((Vector3 a, Vector3 b) in lines)
            {
                int n = (int)(Vector3.Distance(a, b) / pixel) + 1;
                // The next pixel across the line will do, but not the next one along it: that is a dash.
                int aside = MathF.Abs(Vector3.Dot(b - a, right)) > MathF.Abs(Vector3.Dot(b - a, up)) ? Wide : 1;
                for (int i = 0; i <= n; i++)
                {
                    Vector3 p = Vector3.Lerp(a, b, i / (float)n);
                    int x = (int)MathF.Floor(Vector3.Dot(p, right) / pixel + Wide / 2f), y = (int)MathF.Floor(Vector3.Dot(p, up) / pixel + Wide / 2f), k = y * Wide + x;
                    if (depth[k] > Vector3.Dot(p, way) + 0.009f) continue;
                    all++;
                    if (new[] { k, k - aside, k + aside }.Any(c => on[c] != 0 && Stuff(mesh, on[c]) == CarStuff.Line)) shown++;
                    else Count(missing, $"{p.Y:0.0} {p.Z:0.0}");
                }
            }
            TestContext.WriteLine($"{visual} {level}, {way.Y:0.0}: {shown} of {all} spots; missing at " + string.Join(", ", missing.OrderByDescending(m => m.Value).Take(8).Select(m => $"{m.Key} ({m.Value})")));
            // Two faces between two corners: every spot was looked at twice.
            metres = all * pixel * 0.5f;
            return shown / (float)all;
        }

        [Test]
        public void Wheels_TurnFreeInTheirArches_AtFullLock([ValueSource(nameof(Bodies))] string visual)
        {
            CarModel m = Car(visual);
            float r = m.Figures.WheelRadius - 0.012f, lockAt = Def(visual).MaxSteerDegrees * MathF.PI / 180f;
            m.WheelRight.Mesh.Bounds(out Vector3 low, out Vector3 high);
            for (int w = 0; w < 4; w++)
                foreach (float turn in w < 2 ? new[] { -lockAt, 0f, lockAt } : new[] { 0f })
                {
                    Matrix4x4 into = Matrix4x4.CreateTranslation(-m.Figures.Wheels[w]) * Matrix4x4.CreateRotationY(-turn);
                    float half = (high.X - low.X) * 0.5f - 0.012f;
                    CarMesh body = m.Body.Mesh;
                    for (int t = 0; t < body.Solid.Count; t += 3)
                    {
                        CarVertex a = body.Vertices[body.Solid[t]], b = body.Vertices[body.Solid[t + 1]], c = body.Vertices[body.Solid[t + 2]];
                        foreach (Vector3 q in new[] { a.P, (a.P + b.P) * 0.5f, (b.P + c.P) * 0.5f, (c.P + a.P) * 0.5f, (a.P + b.P + c.P) / 3f })
                        {
                            Vector3 p = Vector3.Transform(q, into);
                            float off = MathF.Sqrt(p.Y * p.Y + p.Z * p.Z);
                            // The axle ends in the wheel.
                            Assert.IsFalse(Math.Abs(p.X) < half && off < r && off > r * 0.62f, $"wheel {w} at {turn * 57.3f:0} degrees rubs on {(CarStuff)(int)a.K.X} at {q}");
                        }
                    }
                }
        }

        [Test]
        public void AFoundLightBar_StandsFreeOnTheRoof([Values("sedan", "hatchback", "wagon", "suv", "pickup", "van", "taxi")] string visual, [Values(0, 1, 2)] int level)
        {
            // The police car and the ambulance have a bar of their own. The found one is 0.9 m long and 0.26 m deep.
            CarModel m = Car(visual, level);
            Vector3 at = m.Figures.RoofMount;
            int inTheWay = m.Body.Mesh.Vertices.Count(v => Math.Abs(v.P.X) < 0.45f && Math.Abs(v.P.Z - at.Z) < 0.15f && v.P.Y > at.Y + 0.03f);
            Assert.AreEqual(0, inTheWay, "corners of the body inside the bar");
        }

        [Test]
        public void Doors_SwingClearOfTheBody([ValueSource(nameof(Bodies))] string visual)
        {
            CarModel m = Car(visual);
            foreach (CarPart part in m.Doors.Concat(m.Lids).Concat(m.Bonnet != null ? new[] { m.Bonnet } : Array.Empty<CarPart>()))
            {
                // The outer skin of the body near the part, as a set of faces: in its frame a door may dip.
                part.Mesh.Bounds(out Vector3 low, out Vector3 high);
                List<int> skin = new List<int>();
                CarMesh body = m.Body.Mesh;
                for (int t = 0; t < body.Solid.Count; t += 3)
                {
                    Vector3 a = body.Vertices[body.Solid[t]].P;
                    var stuff = (CarStuff)(int)body.Vertices[body.Solid[t]].K.X;
                    if (stuff != CarStuff.Paint && stuff != CarStuff.Enamel || body.Vertices[body.Solid[t]].C.X < 0.9f) continue;
                    if (a.X > low.X - 0.3f && a.X < high.X + 0.3f && a.Z > low.Z - 0.3f && a.Z < high.Z + 0.3f && a.Y > low.Y - 0.3f && a.Y < high.Y + 0.3f) skin.Add(t);
                }
                // Outward edges of the part must not cross it on the way open.
                int crossed = 0, edges = 0;
                string where = "";
                foreach (float share in new[] { 0.1f, 0.3f, 0.6f, 1f })
                {
                    Matrix4x4 pose = part.Pose(share);
                    for (int t = 0; t < part.Mesh.Solid.Count; t += 3)
                    {
                        CarVertex a = part.Mesh.Vertices[part.Mesh.Solid[t]], b = part.Mesh.Vertices[part.Mesh.Solid[t + 1]];
                        if ((CarStuff)(int)a.K.X != CarStuff.Paint || a.C.X < 0.9f || Vector3.DistanceSquared(a.P, b.P) < 1e-5f) continue;
                        Vector3 p = Vector3.Transform(a.P, pose), q = Vector3.Transform(b.P, pose);
                        edges++;
                        foreach (int s in skin)
                            if (Crosses(p, q, body.Vertices[body.Solid[s]].P, body.Vertices[body.Solid[s + 1]].P, body.Vertices[body.Solid[s + 2]].P))
                            {
                                crossed++;
                                where = $"{p} through {(CarStuff)(int)body.Vertices[body.Solid[s]].K.X} {body.Vertices[body.Solid[s]].P} at {share}";
                                break;
                            }
                    }
                }
                Assert.Greater(edges, 0);
                Assert.Less(crossed, 3, $"{part.Name}: {crossed} of {edges} edges cut through the body, one at {where}");
            }
        }

        /// <summary>Card, pocket and handles of a door swing with it: none hangs out below its foot or into the opening over a wheel.</summary>
        [Test]
        public void DoorFittings_StayOnTheirDoor([ValueSource(nameof(Bodies))] string visual)
        {
            CarModel m = Car(visual);
            foreach (CarPart door in m.Doors)
            {
                float foot = door.Mesh.Vertices.Where(v => v.K.X == (float)CarStuff.Paint).Min(v => v.P.Y);
                foreach (CarVertex v in door.Mesh.Vertices)
                {
                    if (v.K.X != (float)CarStuff.Trim) continue;
                    Assert.Greater(v.P.Y, foot - 0.015f, $"{door.Name}: {v.P} hangs below the door");
                    foreach (Vector3 wheel in m.Figures.Wheels)
                        Assert.Greater(new Vector2(v.P.Z - wheel.Z, v.P.Y - wheel.Y).Length(), m.Figures.WheelRadius + 0.04f, $"{door.Name}: {v.P} stands in the wheel arch");
                }
            }
        }

        /// <summary>Drivers ahead read the word on the bonnet in their mirrors: its letters stand upright for who looks at it from the front, and run from right to left.</summary>
        [Test]
        public void TheWordOnTheBonnetOfAnAmbulance_IsReadInAMirror([Values(0, 1)] int level)
        {
            CarPart bonnet = Car("ambulance", level).Bonnet;
            List<Vector3> word = bonnet.Mesh.Vertices.Where(v => v.K.X == (float)CarStuff.Enamel && v.C.X > 4f * v.C.Y && v.C.Y < 0.055f).Select(v => v.P).ToList();
            Assert.Greater(word.Count, 50);
            // It begins on the left side of the vehicle, which is to the right hand of who faces it.
            float left = word.Min(p => p.X), right = word.Max(p => p.X), head = word.Min(p => p.Z), foot = word.Max(p => p.Z);
            Assert.IsTrue(word.Where(p => p.X < left + 0.004f).All(p => p.Z > foot - 0.025f), "the A at its beginning stands on its feet, its point towards the windscreen");
            List<Vector3> end = word.Where(p => p.X > right - 0.01f).ToList();
            Assert.IsTrue(end.Any(p => p.Z > foot - 0.025f) && end.Any(p => p.Z < head + 0.025f), "the E at its end holds out its arms, above and below");
            bonnet.Mesh.Bounds(out Vector3 low, out Vector3 high);
            Assert.Greater(head, low.Z + 0.02f);
            Assert.Less(foot, high.Z - 0.02f);
        }

        /// <summary>The head rests lean back with their seats: each sits on the two rods that come out of the back of the seat.</summary>
        [Test]
        public void HeadRests_SitOnTheirRods([ValueSource(nameof(Bodies))] string visual)
        {
            if (visual == "atv") return;
            CarModel m = Car(visual);
            CarMesh body = m.Body.Mesh;
            Vector3 eye = m.Figures.Eye;
            // Behind the head of the driver: chrome that stands steep and is as thin as a finger, and cloth.
            bool Behind(Vector3 p) => MathF.Abs(p.X - eye.X) < 0.14f && p.Z < eye.Z - 0.02f && p.Z > eye.Z - 0.45f && MathF.Abs(p.Y - eye.Y) < 0.25f;
            List<Vector3> rods = body.Vertices.Where(v => v.K.X == (float)CarStuff.Chrome && Behind(v.P)).Select(v => v.P).ToList();
            Assert.Greater(rods.Count, 20, "the rods");
            Vector3 top = rods.OrderByDescending(p => p.Y).First();
            List<Vector3> rest = body.Vertices.Where(v => (v.K.X == (float)CarStuff.Cloth || v.K.X == (float)CarStuff.Trim) && Behind(v.P) && v.P.Y > top.Y - 0.04f).Select(v => v.P).ToList();
            Assert.Greater(rest.Count, 20, "the rest");
            float front = rest.Where(p => MathF.Abs(p.Y - top.Y) < 0.05f).Max(p => p.Z), back = rest.Where(p => MathF.Abs(p.Y - top.Y) < 0.05f).Min(p => p.Z);
            Assert.That(top.Z, Is.InRange(back + 0.01f, front - 0.01f), $"the rods end at {top}, the rest reaches from {back} to {front}");
        }

        /// <summary>The lamps of the quad are whole, for the cowl has holes for them, and one does not look into it between them.</summary>
        [Test]
        public void LampsOfTheQuad_LookOutOfItsNose([Values(0, 1, 2)] int level)
        {
            CarModel m = Car("atv", level);
            CarMesh body = m.Body.Mesh;
            foreach (CarLight light in new[] { CarLight.HeadLeft, CarLight.HeadRight })
            {
                Vector3 lamp = m.Figures.FrontLamps[(int)light].Value;
                for (int i = 0; i < 8; i++)
                {
                    var at = new Vector3(lamp.X + 0.036f * MathF.Cos(i * 0.785f), lamp.Y + 0.036f * MathF.Sin(i * 0.785f), 2f);
                    int seen = First(body, at, -Vector3.UnitZ, out _);
                    Assert.GreaterOrEqual(seen, 0);
                    Assert.AreEqual(CarStuff.Bowl, (CarStuff)(int)body.Vertices[seen].K.X, $"in front of the lamp at {at}");
                }
            }
            for (float y = 0.63f; y < 0.77f; y += 0.02f)
            {
                Assert.GreaterOrEqual(First(body, new Vector3(0.013f, y, 2f), -Vector3.UnitZ, out float far), 0);
                Assert.Greater(2f - far, 0.88f, $"the nose is open at a height of {y}");
            }
        }

        /// <summary>The racks of the quad stand on it: their struts go down into the cowl and into the guards.</summary>
        [Test]
        public void RacksOfTheQuad_StandOnIt([Values(0, 1)] int level)
        {
            CarMesh body = Car("atv", level).Body.Mesh;
            foreach ((float x, float z) in new[] { (0.198f, 0.68f), (0.209f, -0.76f) })
                foreach (float side in new[] { -1f, 1f })
                {
                    float foot = body.Vertices.Where(v => v.K.X == (float)CarStuff.Plastic && MathF.Abs(v.P.X - side * x) < 0.016f && MathF.Abs(v.P.Z - z) < 0.016f && v.P.Y > 0.6f).Min(v => v.P.Y), skin = float.MinValue;
                    for (int t = 0; t < body.Solid.Count; t += 3)
                    {
                        Vector3 a = body.Vertices[body.Solid[t]].P, b = body.Vertices[body.Solid[t + 1]].P, c = body.Vertices[body.Solid[t + 2]].P, from = new Vector3(side * x, 2f, z);
                        if (body.Vertices[body.Solid[t]].K.X != (float)CarStuff.Paint || !Crosses(from, new Vector3(side * x, 0.5f, z), a, b, c)) continue;
                        Vector3 n = Vector3.Cross(b - a, c - a);
                        skin = MathF.Max(skin, a.Y + ((a.X - from.X) * n.X + (a.Z - from.Z) * n.Z) / n.Y);
                    }
                    Assert.Greater(skin, 0.6f);
                    Assert.Less(foot, skin - 0.002f, $"the strut at {side * x}, {z} ends in the air");
                }
        }

        /// <summary>The first solid face a ray meets, by one of its corners, or -1.</summary>
        private static int First(CarMesh mesh, Vector3 from, Vector3 way, out float far)
        {
            far = float.MaxValue;
            int first = -1;
            for (int t = 0; t < mesh.Solid.Count; t += 3)
            {
                Vector3 a = mesh.Vertices[mesh.Solid[t]].P, u = mesh.Vertices[mesh.Solid[t + 1]].P - a, v = mesh.Vertices[mesh.Solid[t + 2]].P - a, h = Vector3.Cross(way, v);
                float det = Vector3.Dot(u, h);
                if (MathF.Abs(det) < 1e-12f) continue;
                float p = Vector3.Dot(from - a, h) / det;
                Vector3 q = Vector3.Cross(from - a, u);
                float r = Vector3.Dot(way, q) / det, d = Vector3.Dot(v, q) / det;
                if (p < 0f || r < 0f || p + r > 1f || d < 0f || d >= far) continue;
                far = d;
                first = mesh.Solid[t];
            }
            return first;
        }

        private static bool Crosses(Vector3 p, Vector3 q, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 d = q - p, e = b - a, f = c - a, h = Vector3.Cross(d, f);
            float det = Vector3.Dot(e, h);
            if (Math.Abs(det) < 1e-10f) return false;
            Vector3 s = p - a;
            float u = Vector3.Dot(s, h) / det;
            if (u < 0f || u > 1f) return false;
            Vector3 k = Vector3.Cross(s, e);
            float v = Vector3.Dot(d, k) / det, t = Vector3.Dot(f, k) / det;
            return v >= 0f && u + v <= 1f && t > 0.02f && t < 0.98f;
        }

        [Test]
        public void AimedZones_ReachEveryPart([ValueSource(nameof(Bodies))] string visual)
        {
            VehicleDefinition d = Def(visual);
            CarFigures f = Car(visual).Figures;
            bool atv = d.Category == VehicleCategory.Atv;
            VehiclePart At(Vector3 p, int open, out int door) => CarZones.At(f, atv, p, open, out door);
            Assert.AreEqual(VehiclePart.FuelFiller, At(f.Filler, 0, out _));
            Assert.AreEqual(VehiclePart.Trunk, At(f.LidHand, 0, out _), "the boot, bed or rack");
            if (atv)
            {
                Assert.AreEqual(VehiclePart.Seat, At(f.Seat + new Vector3(0f, 0.3f, 0f), 0, out _));
                return;
            }
            Assert.AreEqual(d.Doors, f.Doors.Length);
            Assert.AreEqual(VehiclePart.Hood, At(f.BonnetHand, 0, out _));
            for (int i = 0; i < f.Doors.Length; i++)
            {
                CarDoor at = f.Doors[i];
                Assert.AreEqual(i % 2 == 0 ? -1 : 1, at.Side);
                Assert.AreEqual(VehiclePart.Door, At(at.Handle, 0, out int door), "the handle of door " + i);
                Assert.AreEqual(i, door);
                // Standing open, the door is where its handle went.
                CarPart part = Car(visual).Doors[i];
                Assert.AreEqual(VehiclePart.Door, At(Vector3.Transform(at.Handle, part.Pose(1f)), 1 << i, out door));
                Assert.AreEqual(i, door);
                if (i > 1) continue;
                Assert.AreEqual(i == 0 ? VehiclePart.Seat : VehiclePart.Glovebox, At(new Vector3(at.Side * f.Side * 0.95f, at.Belt + 0.12f, (at.Front + at.Back) * 0.5f), 1 << i, out _), "into the cabin");
            }
            // With all of them open each handle is still that of its own door.
            for (int i = 0; i < f.Doors.Length; i++)
            {
                Assert.AreEqual(VehiclePart.Door, At(Vector3.Transform(f.Doors[i].Handle, Car(visual).Doors[i].Pose(1f)), (1 << f.Doors.Length) - 1, out int own));
                Assert.AreEqual(i, own, "with every door open");
            }
            // Wherever the eye meets the metal some part answers, and each of them with a fair share of it.
            var hits = new Dictionary<VehiclePart, int>();
            foreach (CarVertex v in Car(visual, 2).Body.Mesh.Vertices)
            {
                VehiclePart part = At(v.P, 0, out _);
                hits[part] = hits.TryGetValue(part, out int n) ? n + 1 : 1;
            }
            foreach (VehiclePart part in new[] { VehiclePart.Hood, VehiclePart.Trunk, VehiclePart.Door, VehiclePart.FuelFiller }) Assert.Greater(hits.TryGetValue(part, out int n) ? n : 0, part == VehiclePart.FuelFiller ? 0 : 60, part.ToString());
        }

        /// <summary>The boards are shared by all vehicles of a kind, so no number may be on them; each vehicle's own lies just before them.</summary>
        [Test]
        public void Plates_AreBlank_AndCarryTheNumberOfEachVehicle([ValueSource(nameof(Bodies))] string visual)
        {
            CarPlate[] plates = Car(visual).Figures.Plates;
            Assert.AreEqual(visual == "atv" ? 1 : 2, plates.Length);
            for (int level = 0; level < CarForge.Levels; level++)
            {
                CarModel m = Car(visual, level);
                Assert.AreEqual(plates.Length, m.Figures.Plates.Length);
                for (int i = 0; i < plates.Length; i++)
                {
                    // Far off nothing opens and all of it is one body.
                    Assert.AreEqual(level < 2 ? plates[i].On : m.Body.Name, m.Figures.Plates[i].On);
                    Assert.Less(Vector3.Distance(plates[i].Pose.Translation, m.Figures.Plates[i].Pose.Translation), 0.001f, "at every distance in the same place");
                    CarPart part = m.Parts().Single(p => p.Name == m.Figures.Plates[i].On);
                    Matrix4x4.Invert(plates[i].Pose, out Matrix4x4 into);
                    int board = 0;
                    foreach (CarVertex v in part.Mesh.Vertices)
                    {
                        Vector3 p = Vector3.Transform(v.P, into);
                        if (v.K.X != (float)CarStuff.Enamel || Math.Abs(p.X) > 0.156f || Math.Abs(p.Y) > 0.079f || Math.Abs(p.Z) > 0.0125f) continue;
                        Assert.Less(MathF.Abs(v.K.Z), 0.03f, "aluminium does not rust under its paint");
                        if (v.C.X > 0.3f) board++;
                        else
                        {
                            Assert.IsTrue(level == 0 && p.Y > 0.035f, $"something is written on the shared board at {p}, level {level}");
                            Assert.That(v.K.W * CarForge.Broadest, Is.InRange(0.003f, 0.012f), "the print knows the breadth of its strokes, and pales where they are finer than a pixel");
                        }
                    }
                    Assert.GreaterOrEqual(board, 8, "the board of the plate");
                }
            }
            foreach (CarPlate plate in plates)
            {
                CarMesh one = CarForge.Number(plate, "MB-2187"), two = CarForge.Number(plate, "KC-4410");
                Matrix4x4.Invert(plate.Pose, out Matrix4x4 into);
                foreach (CarVertex v in one.Vertices.Concat(two.Vertices))
                {
                    Vector3 p = Vector3.Transform(v.P, into);
                    Assert.IsTrue(Math.Abs(p.X) < 0.146f && p.Y > -0.06f && p.Y < 0.03f, $"on the board, below the name of the district: {p}");
                    Assert.That(p.Z, Is.InRange(-0.004f, -0.001f), "just before it");
                    Assert.Less(MathF.Abs(v.K.Z), 0.03f, "no rust over the number");
                    Assert.That(v.K.W * CarForge.Broadest, Is.InRange(0.007f, 0.016f), "the breadth of its strokes");
                }
                Assert.Greater(one.Triangles, 40);
                Assert.IsFalse(one.Vertices.Select(v => v.P).SequenceEqual(two.Vertices.Select(v => v.P)));
            }
        }

        /// <summary>Paint without a share of rust is a number plate to the shader. What is written on a door is not, or it would stay whole over bare steel.</summary>
        [Test]
        public void OnlyPlates_AndTheSignOfACab_NeverRust([ValueSource(nameof(Bodies))] string visual, [Values(0, 1, 2)] int level)
        {
            CarModel m = Car(visual, level);
            Matrix4x4[] into = m.Figures.Plates.Select(p => Matrix4x4.Invert(p.Pose, out Matrix4x4 back) ? back : default).ToArray();
            foreach (CarVertex v in m.Parts().SelectMany(p => p.Mesh.Vertices).Concat(CarForge.Numbers(m.Figures, "KC-4821").Values.SelectMany(n => n.Vertices)))
            {
                if (v.K.X != (float)CarStuff.Enamel || MathF.Abs(v.K.Z) >= 0.03f || visual == "taxi" && v.P.Y > 1.4f) continue;
                Assert.IsTrue(into.Any(i => Vector3.Transform(v.P, i) is Vector3 p && MathF.Abs(p.X) < 0.16f && MathF.Abs(p.Y) < 0.08f && MathF.Abs(p.Z) < 0.02f), $"{v.P} never rusts");
            }
        }

        /// <summary>Cabs and patrol cars show on both sides which one of the fleet they are: each its own number, just before the skin and the right way round, and none on the shape they share.</summary>
        [Test]
        public void VehiclesOfAFleet_CarryTheirOwnNumberOnBothSides([ValueSource(nameof(Bodies))] string visual, [Values(0, 1)] int level)
        {
            CarModel m = Car(visual, level);
            CarBadge[] badges = m.Figures.Badges;
            Assert.AreEqual(visual == "taxi" || visual == "police" ? 2 : 0, badges.Length);
            Dictionary<string, CarMesh> one = CarForge.Numbers(m.Figures, "KC-4821"), other = CarForge.Numbers(m.Figures, "KC-9356");
            foreach (string part in one.Keys) Assert.IsTrue(m.Parts().Any(p => p.Name == part), part);
            for (int i = 0; i < badges.Length; i++)
            {
                int side = i == 0 ? -1 : 1;
                CarBadge badge = badges[i];
                CarMesh skin = m.Parts().Single(p => p.Name == badge.On).Mesh;
                Matrix4x4.Invert(badge.Pose, out Matrix4x4 into);
                bool In(Vector3 p) => MathF.Abs(p.X) < badge.Width * 0.5f && MathF.Abs(p.Y) < badge.Height * 0.5f && MathF.Abs(p.Z) < 0.01f;
                Assert.IsFalse(skin.Vertices.Any(v => v.K.X == (float)CarStuff.Enamel && (v.C.X < 0.1f || visual == "police") && In(Vector3.Transform(v.P, into))), "something is written on the shape they share");
                // To who stands beside it the figures run from left to right and stand upright.
                Assert.Greater(Vector3.TransformNormal(Vector3.UnitX, badge.Pose).Z * side, 0.99f);
                Assert.Greater(Vector3.TransformNormal(Vector3.UnitY, badge.Pose).Y, 0.95f);
                CarMesh figures = one[badge.On], others = other[badge.On];
                List<Vector3> mine = figures.Vertices.Select(v => v.P).Where(p => In(Vector3.Transform(p, into))).ToList();
                Assert.Greater(mine.Count, 20);
                Assert.IsFalse(mine.SequenceEqual(others.Vertices.Select(v => v.P).Where(p => In(Vector3.Transform(p, into)))), "two of them wear the same number");
                Vector3 way = Vector3.UnitX * -side;
                foreach (Vector3 p in mine)
                {
                    Assert.GreaterOrEqual(First(skin, p - way, way, out float far), 0);
                    Assert.That(far, Is.InRange(1.0002f, 1.012f), $"the number at {p} is not on the skin");
                }
            }
        }

        [TestCase("KC-4821", "821")]
        [TestCase("MB-2187", "187")]
        [TestCase("R9-0072", "072")]
        [TestCase("AB-7", "7")]
        public void NumberInTheFleet_IsTheEndOfThePlate(string plate, string number) => Assert.AreEqual(number, CarForge.FleetNumber(plate));

        /// <summary>Nothing of the vehicle hangs before its number: not the spare wheel on the tailgate, nor a corner of the skin.</summary>
        [Test]
        public void RearPlates_AreInFullView([ValueSource(nameof(Bodies))] string visual, [Values(0, 1, 2)] int level)
        {
            CarModel m = Car(visual, level);
            CarMesh whole = m.Whole(false);
            CarPlate plate = m.Figures.Plates[m.Figures.Plates.Length - 1];
            Vector3 way = Vector3.TransformNormal(Vector3.UnitZ, plate.Pose);
            for (float x = -0.145f; x < 0.15f; x += 0.029f)
                for (float y = -0.068f; y < 0.07f; y += 0.034f)
                {
                    Vector3 at = Vector3.Transform(new Vector3(x, y, 0f), plate.Pose);
                    int seen = First(whole, at - way, way, out float far);
                    Assert.GreaterOrEqual(seen, 0);
                    Assert.AreEqual(1f, far, 0.004f, $"{(CarStuff)(int)whole.Vertices[seen].K.X} hangs before the plate at {at}");
                }
        }

        [Test]
        public void Lamps_AreWhereTheDentsLookForThem([ValueSource(nameof(Bodies))] string visual)
        {
            VehicleDefinition d = Def(visual);
            CarFigures f = Car(visual).Figures;
            foreach (CarLight light in new[] { CarLight.HeadLeft, CarLight.HeadRight }) Assert.IsTrue(f.FrontLamps[(int)light].HasValue && f.FrontLamps[(int)light].Value.Z > f.Nose - 0.3f, light.ToString());
            foreach (CarLight light in new[] { CarLight.TailLeft, CarLight.TailRight, CarLight.BrakeLeft, CarLight.BrakeRight }) Assert.IsTrue(f.RearLamps[(int)light].HasValue && f.RearLamps[(int)light].Value.Z < f.Tail + 0.3f, light.ToString());
            if (d.Category == VehicleCategory.Atv) return;
            foreach (CarLight light in new[] { CarLight.TurnLeft, CarLight.TurnRight }) Assert.IsTrue(f.FrontLamps[(int)light].HasValue && f.RearLamps[(int)light].HasValue, light.ToString());
            void Near(CarLamps lamp, Vector3 a, Vector3 b, float reach)
            {
                Vec3 at = DentRules.LampAt(d, lamp);
                Vector3 m = (a + b) * 0.5f;
                Assert.Less(Vector2.Distance(new Vector2(at.X, at.Y), new Vector2(m.X, m.Y)), reach, lamp.ToString());
                Assert.Less(Math.Abs(at.Z - m.Z), 0.25f, lamp.ToString());
            }
            Near(CarLamps.HeadLeft, f.FrontLamps[1].Value, f.FrontLamps[1].Value, 0.05f);
            Near(CarLamps.HeadRight, f.FrontLamps[2].Value, f.FrontLamps[2].Value, 0.05f);
            Near(CarLamps.TailLeft, f.RearLamps[3].Value, f.RearLamps[5].Value, 0.1f);
            Near(CarLamps.TailRight, f.RearLamps[4].Value, f.RearLamps[6].Value, 0.1f);
        }

        /// <summary>Far off, where a grille is one flat piece, that piece is no mirror: chrome bars before the dark are grey together.</summary>
        [Test]
        public void GrillesFarOff_AreNoMirrors([ValueSource(nameof(Bodies))] string visual)
        {
            CarModel m = Car(visual, 2);
            CarMesh body = m.Body.Mesh;
            float low = m.Figures.FrontLamps[(int)CarLight.HeadLeft].Value.Y;
            foreach (float x in new[] { -0.2f, 0f, 0.2f })
            {
                int seen = First(body, new Vector3(x + 0.007f, low + 0.003f, 4f), -Vector3.UnitZ, out _);
                Assert.GreaterOrEqual(seen, 0);
                Assert.AreNotEqual(CarStuff.Chrome, (CarStuff)(int)body.Vertices[seen].K.X);
            }
        }

        /// <summary>What an ambulance and a patrol car are can still be read where nothing opens any more: the tall letters stand before the skin there, not in it.</summary>
        [Test]
        public void TallLetters_StandBeforeTheSkin_FarOff([ValueSource(nameof(Bodies))] string visual)
        {
            CarModel m = Car(visual, 2);
            Assert.AreEqual(visual == "ambulance" || visual == "police", m.Written.Count > 0);
            CarMesh body = m.Body.Mesh;
            for (int t = m.Written.From; t < m.Written.From + m.Written.Count; t += 3)
            {
                Vector3 at = (body.Vertices[body.Solid[t]].P + body.Vertices[body.Solid[t + 1]].P + body.Vertices[body.Solid[t + 2]].P) / 3f, way = Vector3.UnitX * -MathF.Sign(at.X);
                Assert.GreaterOrEqual(First(body, at - way, way, out float far), 0);
                Assert.AreEqual(1f, far, 0.001f, $"a letter at {at} lies in the skin");
            }
        }

        /// <summary>The bulbs behind the clear covers do not jump when the vehicle comes nearer.</summary>
        [Test]
        public void Bulbs_StayInTheirPlaces_AcrossTheStreet([ValueSource(nameof(Bodies))] string visual)
        {
            static List<Vector3> Bulbs(CarModel m)
            {
                // Each bulb is a small knob: the corners of a bowl that lie closest together.
                var found = new List<Vector3>();
                List<Vector3> all = m.Body.Mesh.Vertices.Where(v => v.K.X == (float)CarStuff.Bowl && v.C.X > 0.3f && v.P.X < 0f && v.P.Z > 0f).Select(v => v.P).ToList();
                while (all.Count > 0)
                {
                    List<Vector3> one = all.Where(p => Vector3.Distance(p, all[0]) < 0.115f).ToList();
                    found.Add(new Vector3((one.Min(p => p.X) + one.Max(p => p.X)) * 0.5f, (one.Min(p => p.Y) + one.Max(p => p.Y)) * 0.5f, one.Max(p => p.Z)));
                    all.RemoveAll(p => one.Contains(p));
                }
                return found.OrderBy(p => p.X).ToList();
            }

            List<Vector3> near = Bulbs(Car(visual)), far = Bulbs(Car(visual, 1));
            Assert.Greater(near.Count, 0);
            Assert.AreEqual(near.Count, far.Count);
            // The coarser net of the cover itself lies up to a finger's breadth further in.
            for (int i = 0; i < near.Count; i++) Assert.Less(Vector3.Distance(near[i], far[i]), 0.02f, $"{near[i]} near by, {far[i]} across the street");
        }

        /// <summary>The light runs over the sides across the street as it does near by, breaking at the same height of the waistline.</summary>
        [Test]
        public void LightOnTheSides_IsTheSame_AcrossTheStreet([ValueSource(nameof(Bodies))] string visual)
        {
            CarModel near = Car(visual), far = Car(visual, 1);
            CarFigures f = near.Figures;
            foreach (CarDoor door in f.Doors.Where(d => d.Side < 0))
            {
                float sum = 0f;
                int count = 0;
                for (float y = door.Belt - 0.3f; y < door.Belt - 0.04f; y += 0.01f)
                    for (float z = door.Back + 0.12f; z < door.Front - 0.12f; z += 0.07f)
                    {
                        var from = new Vector3(-f.Side - 0.3f, y, z);
                        if (!Lit(near, from, out Vector3 n) || !Lit(far, from, out Vector3 m)) continue;
                        sum += MathF.Acos(Math.Clamp(Vector3.Dot(n, m), -1f, 1f)) * 180f / MathF.PI;
                        count++;
                    }
                Assert.Greater(count, 100);
                Assert.Less(sum / count, 4.7f, $"degrees between near by and across the street, on the door that begins at {door.Front:0.00}");
            }
        }

        /// <summary>The direction of the light on the paint a ray to the right meets first.</summary>
        private static bool Lit(CarModel m, Vector3 from, out Vector3 normal)
        {
            normal = Vector3.Zero;
            float far = float.MaxValue;
            CarStuff stuff = CarStuff.Paint;
            foreach (CarPart part in m.Doors.Append(m.Body))
                for (int t = 0; t < part.Mesh.Solid.Count; t += 3)
                {
                    CarVertex a = part.Mesh.Vertices[part.Mesh.Solid[t]], b = part.Mesh.Vertices[part.Mesh.Solid[t + 1]], c = part.Mesh.Vertices[part.Mesh.Solid[t + 2]];
                    Vector3 p = a.P, u = b.P - a.P, v = c.P - a.P;
                    float det = v.Y * u.Z - u.Y * v.Z;
                    if (MathF.Abs(det) < 1e-9f) continue;
                    float y = from.Y - p.Y, z = from.Z - p.Z, r = (v.Y * z - y * v.Z) / det, s = (y * u.Z - u.Y * z) / det;
                    if (r < 0f || s < 0f || r + s > 1f) continue;
                    float x = p.X + u.X * r + v.X * s;
                    if (x < from.X || x >= far) continue;
                    far = x;
                    stuff = (CarStuff)(int)a.K.X;
                    normal = Vector3.Normalize(a.N * (1f - r - s) + b.N * r + c.N * s);
                }
            return far < float.MaxValue && (stuff == CarStuff.Paint || stuff == CarStuff.Enamel);
        }

        /// <summary>Through a window one sees the lining of the door on the other side up to its sill, not the back of its paint.</summary>
        [Test]
        public void DoorsFromInside_ShowNoPaint([ValueSource(nameof(Bodies))] string visual, [Values(0, 1)] int level)
        {
            CarModel m = Car(visual, level);
            CarMesh whole = m.Whole(false);
            foreach (CarDoor door in m.Figures.Doors)
                // In front of that the post of the windscreen leans over the sill.
                for (float z = door.Back + 0.15f; z < door.Front - 0.21f; z += 0.05f)
                    for (float down = -0.1f; down < 0.03f; down += 0.02f)
                    {
                        var from = new Vector3(door.Side * m.Figures.Side * 0.35f, door.Belt + 0.3f, z);
                        int hit = First(whole, from, Vector3.Normalize(new Vector3(door.Side * m.Figures.Side, door.Belt + down, z) - from), out _);
                        if (hit < 0) continue;
                        var stuff = (CarStuff)(int)whole.Vertices[hit].K.X;
                        Assert.IsTrue(stuff != CarStuff.Paint && stuff != CarStuff.Enamel, $"{stuff} at {z:0.00}, {down:0.00} from the belt, side {door.Side}");
                    }
        }

        /// <summary>Behind the seats of a cab stands a wall, not the front of the box with its stripes; and no lining comes out through the skin.</summary>
        [Test]
        public void CabsWithABox_HaveAWallBehindTheSeats([Values(0, 1)] int level)
        {
            CarModel m = Car("ambulance", level);
            CarMesh whole = m.Whole(false);
            Vector3 eye = m.Figures.Eye;
            for (float x = -0.8f; x <= 0.8f; x += 0.05f)
                for (float y = m.Figures.Doors[0].Belt; y < eye.Y + 0.3f; y += 0.05f)
                {
                    var from = new Vector3(x * 0.5f, eye.Y + 0.1f, eye.Z + 0.1f);
                    int hit = First(whole, from, Vector3.Normalize(new Vector3(x, y, 0.6f) - from), out _);
                    Assert.GreaterOrEqual(hit, 0);
                    var stuff = (CarStuff)(int)whole.Vertices[hit].K.X;
                    Assert.IsTrue(stuff != CarStuff.Paint && stuff != CarStuff.Enamel, $"{stuff} behind the seats at {x:0.00}, {y:0.00}");
                }
            // Nor do the stripes on its sides show within, through the windows in its doors.
            for (float x = -0.9f; x <= 0.9f; x += 0.1f)
                for (float y = 0.95f; y < 2.3f; y += 0.1f)
                {
                    var from = new Vector3(0f, 1.65f, m.Figures.Tail + 0.4f);
                    int hit = First(whole, from, Vector3.Normalize(new Vector3(x, y, m.Figures.Tail + 1.5f) - from), out float far);
                    if (hit >= 0) Assert.AreNotEqual(CarStuff.Enamel, (CarStuff)(int)whole.Vertices[hit].K.X, $"stripes in the box, {far:0.0} m before {x:0.00}, {y:0.00}");
                }
        }

        [Test]
        public void Linings_StayWithinTheSkin([Values("van", "ambulance")] string visual, [Values(0, 1)] int level)
        {
            CarModel m = Car(visual, level);
            CarMesh whole = m.Whole(false);
            // Through a window one may see them.
            whole.Solid.AddRange(whole.Glass);
            float belt = m.Figures.Doors[0].Belt;
            int looks = 0;
            var bare = new List<Vector3>();
            for (float z = m.Figures.Eye.Z - 3.3f; z < m.Figures.Eye.Z + 0.5f; z += 0.083f)
            {
                for (float y = belt - 0.1f; y < belt + 1.1f; y += 0.057f)
                    foreach (float side in new[] { -1f, 1f }) Look(new Vector3(side * 1.6f, y, z), new Vector3(-side, 0f, 0f));
                for (float x = -0.9f; x < 0.92f; x += 0.083f) Look(new Vector3(x, 3f, z), -Vector3.UnitY);
            }
            void Look(Vector3 from, Vector3 way)
            {
                looks++;
                int hit = First(whole, from, way, out float far);
                if (hit >= 0 && whole.Vertices[hit].K.X == (float)CarStuff.Trim) bare.Add(from + way * far);
            }
            // One look may fall into the slit beside a door.
            Assert.LessOrEqual(bare.Count, looks / 500, string.Join(" ", bare));
        }

        [Test]
        public void Lamps_BreakWithTheCornerTheyAreIn([ValueSource(nameof(Bodies))] string visual)
        {
            VehicleDefinition d = Def(visual);
            if (d.Category == VehicleCategory.Atv) return;
            foreach ((float side, float end, CarLamps lamp) in new[] { (-1f, 1f, CarLamps.HeadLeft), (1f, 1f, CarLamps.HeadRight), (-1f, -1f, CarLamps.TailLeft), (1f, -1f, CarLamps.TailRight) })
            {
                // As high as a bumper, by the corner; and in the middle of the grille or the lid.
                var hit = new VehicleState();
                DentRules.Add(hit, d, new Vec3(side * d.SizeX * 0.36f, 0.5f, end * d.SizeZ * 0.5f), 12f);
                Assert.AreEqual(lamp, DentRules.Broken(hit, d));
                var middle = new VehicleState();
                DentRules.Add(middle, d, new Vec3(0f, 0.5f, end * d.SizeZ * 0.5f), 12f);
                Assert.AreEqual(CarLamps.None, DentRules.Broken(middle, d));
            }
        }

        [Test]
        public void Drivers_SitUnderTheRoof_WithTheWheelInReach([ValueSource(nameof(Bodies))] string visual)
        {
            CarModel m = Car(visual);
            CarFigures f = m.Figures;
            Assert.Less(Vector3.Distance(f.SteeringWheel, f.Seat + new Vector3(0f, 0.75f, 0.05f)), 0.75f, "the hands reach the wheel");
            if (visual == "atv") return;
            float roof = float.MaxValue;
            CarMesh body = m.Body.Mesh;
            for (int t = 0; t < body.Solid.Count; t += 3)
            {
                Vector3 a = body.Vertices[body.Solid[t]].P, b = body.Vertices[body.Solid[t + 1]].P, c = body.Vertices[body.Solid[t + 2]].P;
                foreach (float z in new[] { -0.1f, 0f, 0.1f })
                    if (Crosses(f.Eye + new Vector3(0f, 0f, z), f.Eye + new Vector3(0f, 1.6f, z), a, b, c)) roof = MathF.Min(roof, (a.Y + b.Y + c.Y) / 3f);
            }
            Assert.Greater(roof - f.Eye.Y, 0.1f, "a head's height over the eyes");
            Assert.Less(roof, 2.6f);
            Assert.IsTrue(f.Eye.X > f.CabinLow.X && f.Eye.X < f.CabinHigh.X && f.Eye.Y < f.CabinHigh.Y && f.Eye.Z > f.CabinLow.Z && f.Eye.Z < f.CabinHigh.Z, "the eyes are out of the rain");
        }

        /// <summary>
        /// Whoever looks round in the seat does not see the tail lamps from within: the lining goes on behind them. (Lit they would
        /// glow in the cabin.)
        /// </summary>
        [Test]
        public void TailLamps_AreNotSeenFromTheCabin([ValueSource(nameof(Bodies))] string visual)
        {
            CarModel m = Car(visual);
            if (visual == "atv") return;
            var faces = new List<(Vector3 A, Vector3 B, Vector3 C, bool Lamp)>();
            foreach (CarPart part in m.Parts())
                for (int t = 0; t < part.Mesh.Solid.Count; t += 3)
                {
                    CarVertex a = part.Mesh.Vertices[part.Mesh.Solid[t]];
                    int light = (int)a.K.Y;
                    faces.Add((a.P, part.Mesh.Vertices[part.Mesh.Solid[t + 1]].P, part.Mesh.Vertices[part.Mesh.Solid[t + 2]].P,
                        a.P.Z < m.Figures.Seat.Z - 0.5f && (CarStuff)(int)a.K.X == CarStuff.Lens && light >= (int)CarLight.HeadLeft && light <= (int)CarLight.Reverse));
                }
            var lamps = faces.Where(f => f.Lamp && Vector3.Cross(f.B - f.A, f.C - f.A).Length() > 2e-5f).ToArray();
            Assert.Greater(lamps.Length, 3);
            foreach ((float aside, float up) in new[] { (0f, 0f), (0.2f, 0.05f), (0.4f, 0f) })
            {
                Vector3 eye = m.Figures.Eye + new Vector3(aside, up, 0f);
                var bare = lamps.Where(l =>
                {
                    // Crosses leaves out the last fiftieth of the way: this asks up to a finger before the lamp.
                    Vector3 to = eye + ((l.A + l.B + l.C) / 3f - eye) * (0.996f / 0.98f);
                    return !faces.Any(f => !f.Lamp && Crosses(eye, to, f.A, f.B, f.C));
                }).ToArray();
                // Through the slit beside a rear door a hair of one may show.
                Assert.Less(bare.Length, lamps.Length * 0.025f, $"pieces of the lamps show in the cabin, of {lamps.Length}, at " + string.Join(" ", bare.Select(l => (l.A + l.B + l.C) / 3f).Take(4)));
            }
        }

        /// <summary>In each mirror on their own side the driver sees the road at the foot of the glass, the sky at its head, and what stands behind between them.</summary>
        [Test]
        public void Mirrors_ShowTheRoadBehind([ValueSource(nameof(Bodies))] string visual)
        {
            CarModel m = Car(visual);
            if (visual == "atv") return;
            Vector3 eye = m.Figures.Eye;
            int glasses = 0;
            foreach (CarPart part in m.Parts())
                foreach (IGrouping<int, CarVertex> glass in part.Mesh.Vertices.Where(v => (CarStuff)(int)v.K.X == CarStuff.Mirror && v.N.Z < -0.5f).GroupBy(v => MathF.Abs(v.P.X) < 0.2f ? 0 : MathF.Sign(v.P.X)))
                {
                    glasses++;
                    // How high above the level the eyes look by way of the glass, and how far aside from straight back.
                    (float Up, float Aside, float Y)[] seen = glass.Select(v =>
                    {
                        Vector3 to = Vector3.Reflect(Vector3.Normalize(v.P - eye), v.N);
                        return (MathF.Asin(to.Y) * 180f / MathF.PI, MathF.Atan2(to.X, -to.Z) * 180f / MathF.PI, v.P.Y);
                    }).OrderBy(t => t.Item3).ToArray();
                    string which = $"{part.Name} {glass.Key}: from {seen[0].Up:0.0} to {seen[^1].Up:0.0} degrees up, {seen.Min(t => t.Aside):0} to {seen.Max(t => t.Aside):0} aside";
                    if (glass.Key == 1)
                    {
                        // Set like the other one; from the far seat it still shows the horizon.
                        Assert.IsTrue(seen[0].Up < 0f && seen[^1].Up > 3f, which);
                        continue;
                    }
                    Assert.IsTrue(seen[0].Up is < -0.5f and > -9f, which);
                    Assert.IsTrue(seen[^1].Up is > 5.5f and < 13f, which);
                    Assert.IsTrue(seen.All(t => MathF.Abs(t.Aside) < 24f), which);
                }
            Assert.AreEqual(3, glasses);
            // The glass of the simpler mesh is turned the same way, or the picture in it would jump as one walks up.
            CarModel far = Car(visual, 1);
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 Way(CarModel model)
                {
                    CarVertex[] glass = model.Parts().SelectMany(p => p.Mesh.Vertices).Where(v => (CarStuff)(int)v.K.X == CarStuff.Mirror && v.N.Z < -0.5f && v.P.X * side > 0.2f).ToArray();
                    Assert.GreaterOrEqual(glass.Length, 3, "a glass on side " + side);
                    return Vector3.Normalize(glass.Aggregate(Vector3.Zero, (sum, v) => sum + v.N));
                }
                Assert.Less(MathF.Acos(Math.Clamp(Vector3.Dot(Way(m), Way(far)), -1f, 1f)) * 180f / MathF.PI, 1.5f, "degrees between the glasses near and across the street, side " + side);
            }
        }

        /// <summary>A rod that is thinner than a pixel from a few steps on: the shader keeps it a pixel wide, by the radius that comes with it.</summary>
        [Test]
        public void Aerials_AreThreads_OfTheirOwnThickness([ValueSource(nameof(Bodies))] string visual, [Values(0, 1)] int level)
        {
            int threads = 0;
            foreach (CarPart part in Car(visual, level).Parts())
                foreach (List<int> faces in new[] { part.Mesh.Solid })
                    for (int t = 0; t < faces.Count; t += 3)
                    {
                        CarVertex a = part.Mesh.Vertices[faces[t]];
                        if (a.K.X != (float)CarStuff.Thread) continue;
                        threads++;
                        float radius = a.K.W * CarForge.Widest;
                        Assert.That(radius, Is.InRange(0.001f, 0.006f), "metres");
                        Assert.Less(MathF.Max(a.C.X, MathF.Max(a.C.Y, a.C.Z)), 0.15f, "a dark rod: a bright one is a white stick from a few steps on");
                        // Pushed in along its normals by its radius it is a line: so pushed out it stays round.
                        foreach (int i in new[] { faces[t], faces[t + 1], faces[t + 2] })
                        {
                            CarVertex v = part.Mesh.Vertices[i];
                            Vector3 middle = v.P - v.N * radius;
                            Assert.IsTrue(part.Mesh.Vertices.Any(w => w.K.X == (float)CarStuff.Thread && Vector3.Dot(w.N, v.N) < -0.2f && Vector3.Distance(w.P - w.N * radius, middle) < 0.0015f), $"{v.P} lies round the middle of the rod");
                        }
                    }
            if (visual != "atv" && Car(visual, 0).Parts().Any(p => p.Mesh.Vertices.Any(v => v.K.X == (float)CarStuff.Thread))) Assert.Greater(threads, 8, "it is there at both distances");
        }

        /// <summary>
        /// The lining behind the skin is cut where the skin is. Around a door and a lid it ends behind the turned-in edge of the panel:
        /// past it, it would stand out as a pale line all round the opening.
        /// </summary>
        [Test]
        public void Linings_EndBehindTheFramesOfTheOpenings([ValueSource(nameof(Bodies))] string visual)
        {
            if (visual == "atv") return;
            var out_ = new List<string>();
            int beside = 0;
            foreach (CarPart part in Car(visual).Parts())
            {
                CarVertex[] all = part.Mesh.Vertices.ToArray();
                bool Paint(CarVertex v) => v.K.X == (float)CarStuff.Paint && MathF.Abs(v.C.X - 0.7f) < 1e-3f;
                // Roof, doors and sills, the hold of a van, the treatment room.
                bool Lining(CarVertex v) => v.K.X == (float)CarStuff.Trim && new[] { 0.3f, 0.085f, 0.225f, 0.5f }.Any(c => MathF.Abs(v.C.X - c) < 1e-3f);
                CarVertex[] lining = all.Where(Lining).ToArray();
                for (int t = 0; t < part.Mesh.Solid.Count; t += 3)
                {
                    CarVertex a = all[part.Mesh.Solid[t]], b = all[part.Mesh.Solid[t + 1]], c = all[part.Mesh.Solid[t + 2]];
                    if (!Paint(a) || !Paint(b) || !Paint(c)) continue;
                    Vector3 n = Vector3.Cross(b.P - a.P, c.P - a.P);
                    float size = n.Length();
                    // Over the shoulder of the body the edge runs along the sheet and has no depth to hide anything.
                    float longest = MathF.Sqrt(MathF.Max((b.P - a.P).LengthSquared(), MathF.Max((c.P - b.P).LengthSquared(), (a.P - c.P).LengthSquared())));
                    if (size < longest * 0.012f) continue;
                    n /= Vector3.Dot(n, a.N + b.N + c.N) < 0f ? -size : size;
                    Vector3 low = Vector3.Min(a.P, Vector3.Min(b.P, c.P)) - new Vector3(0.01f), high = Vector3.Max(a.P, Vector3.Max(b.P, c.P)) + new Vector3(0.01f);
                    foreach (CarVertex v in lining)
                    {
                        if (v.P.Z < low.Z || v.P.Z > high.Z || v.P.Y < low.Y || v.P.Y > high.Y || v.P.X < low.X || v.P.X > high.X) continue;
                        float off = Vector3.Dot(v.P - a.P, n);
                        if (MathF.Abs(off) > 0.008f || MathF.Abs(Vector3.Dot(v.N, n)) > 0.5f) continue;
                        Vector3 q = v.P - n * off;
                        float Share(Vector3 from, Vector3 to) => Vector3.Dot(Vector3.Cross(to - from, q - from), Vector3.Cross(b.P - a.P, c.P - a.P)) / (size * size);
                        if (MathF.Min(Share(a.P, b.P), MathF.Min(Share(b.P, c.P), Share(c.P, a.P))) < 0f) continue;
                        beside++;
                        if (off > 0.0008f) out_.Add($"{part.Name} {v.P} by {off * 1000f:0.0} mm");
                    }
                }
            }
            Assert.Greater(beside, 50, "linings that end at a frame");
            // Where the edge turns over the shoulder of the body a corner may, and where a lamp of the van reaches over the gap of its back
            // doors the lining stays (23 % of the van's corners, a fifth and less elsewhere). Cut at the same line as the skin, 72 to 94 % did.
            Assert.LessOrEqual(out_.Count, beside * 0.24f, $"corners of a lining that stand out past a frame, of {beside}: " + string.Join(", ", out_.Take(8)));
        }

        /// <summary>
        /// Between a shut door and its frame is a gap as wide as a finger. Within, a rubber seal lies over it: the driver looks at the
        /// lining, not past the back of the door at the paint of the frame.
        /// </summary>
        [Test]
        public void ShutDoors_ShowTheDriverNoPaint([ValueSource(nameof(Bodies))] string visual)
        {
            if (visual == "atv") return;
            CarModel car = Car(visual);
            Vector3 eye = car.Figures.Eye;
            var parts = new List<CarPart>(car.Doors) { car.Body };
            int paint = Seen(parts, eye, -Vector3.UnitX, out int left) + Seen(parts, eye, Vector3.UnitZ, out int ahead);
            Assert.Greater(left + ahead, 60000, "the view is full of car");
            Assert.Less(paint, 90, "spots of paint around the windows");

            // How many spots of a square picture show paint above the waist; what lies behind a pane does not count.
            int Seen(List<CarPart> shown, Vector3 from, Vector3 way, out int filled)
            {
                const int Side = 240;
                const float Close = 0.05f;
                Vector3 right = Vector3.Cross(Vector3.UnitY, way);
                var near = new float[Side * Side];
                var painted = new bool[Side * Side];
                var cut = new List<Vector3>(4);
                foreach (CarPart part in shown)
                {
                    Matrix4x4 pose = part.Pose(0f);
                    var spots = new Vector3[part.Mesh.Vertices.Count];
                    for (int i = 0; i < spots.Length; i++)
                    {
                        Vector3 p = Vector3.Transform(part.Mesh.Vertices[i].P, pose) - from;
                        spots[i] = new Vector3(Vector3.Dot(p, right), p.Y, Vector3.Dot(p, way));
                    }
                    foreach (List<int> faces in new[] { part.Mesh.Solid, part.Mesh.Glass })
                        for (int t = 0; t < faces.Count; t += 3)
                        {
                            CarVertex v = part.Mesh.Vertices[faces[t]];
                            if (v.K.X == (float)CarStuff.Line) continue;
                            bool coat = v.K.X == (float)CarStuff.Paint && spots[faces[t]].Y + from.Y > car.Figures.Doors[0].Belt;
                            // What of the face lies before the eye, on the picture: x, y and one over the distance.
                            cut.Clear();
                            for (int k = 0; k < 3; k++)
                            {
                                Vector3 p = spots[faces[t + k]], q = spots[faces[t + (k + 1) % 3]];
                                if (p.Z > Close) cut.Add(p);
                                if (p.Z > Close != q.Z > Close) cut.Add(Vector3.Lerp(p, q, (Close - p.Z) / (q.Z - p.Z)));
                            }
                            for (int k = 0; k < cut.Count; k++) cut[k] = new Vector3((cut[k].X / cut[k].Z + 1f) * 0.5f * Side, (cut[k].Y / cut[k].Z + 1f) * 0.5f * Side, 1f / cut[k].Z);
                            for (int k = 2; k < cut.Count; k++) Fill(cut[0], cut[k - 1], cut[k], coat);
                        }
                }
                filled = near.Count(z => z > 0f);
                return painted.Count(x => x);

                void Fill(Vector3 a, Vector3 b, Vector3 c, bool coat)
                {
                    float area = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
                    if (MathF.Abs(area) < 1e-9f) return;
                    for (int y = (int)MathF.Max(0f, MathF.Min(a.Y, MathF.Min(b.Y, c.Y))); y < Side && y <= MathF.Max(a.Y, MathF.Max(b.Y, c.Y)); y++)
                        for (int x = (int)MathF.Max(0f, MathF.Min(a.X, MathF.Min(b.X, c.X))); x < Side && x <= MathF.Max(a.X, MathF.Max(b.X, c.X)); x++)
                        {
                            float px = x + 0.5f - a.X, py = y + 0.5f - a.Y, w = ((b.X - a.X) * py - (b.Y - a.Y) * px) / area, u = (px * (c.Y - a.Y) - py * (c.X - a.X)) / area;
                            float z = a.Z + (b.Z - a.Z) * u + (c.Z - a.Z) * w;
                            if (u < 0f || w < 0f || u + w > 1f || z <= near[y * Side + x]) continue;
                            near[y * Side + x] = z;
                            painted[y * Side + x] = coat;
                        }
                }
            }
        }

        /// <summary>What is left of a smashed window: low, uneven, and every spot knows how far it is from where the glass broke.</summary>
        [Test]
        public void ShardsInTheFrame_AreLow_AndKnowTheirBrokenEdges([ValueSource(nameof(Bodies))] string visual, [Values(0, 1)] int level)
        {
            if (visual == "atv") return;
            var tall = new List<float>();
            foreach (CarPart part in Car(visual, level).Parts())
                for (int t = 0; t < part.Mesh.Glass.Count; t += 3)
                {
                    CarVertex[] c = { part.Mesh.Vertices[part.Mesh.Glass[t]], part.Mesh.Vertices[part.Mesh.Glass[t + 1]], part.Mesh.Vertices[part.Mesh.Glass[t + 2]] };
                    if (c[0].K.Y != (float)CarLight.Shards) continue;
                    // The tip lies on both broken edges, the other two on one each; how far they are from the second one is the height over it.
                    CarVertex tip = c.Single(v => v.C.X == 0f && v.C.Y == 0f), p = c.Single(v => v.C.X > 0f), q = c.Single(v => v.C.Y > 0f);
                    float area = Vector3.Cross(p.P - tip.P, q.P - tip.P).Length();
                    Assert.AreEqual(MathF.Min(0.1f, area / Vector3.Distance(q.P, tip.P)), MathF.Sqrt(p.C.X) * 0.1f, 0.001f);
                    Assert.AreEqual(MathF.Min(0.1f, area / Vector3.Distance(p.P, tip.P)), MathF.Sqrt(q.C.Y) * 0.1f, 0.001f);
                    tall.Add(area / Vector3.Distance(p.P, q.P));
                }
            Assert.Greater(tall.Count, 6, "shards");
            Assert.Less(tall.Max(), 0.12f, "the longest");
            Assert.Greater(tall.Count(h => h < 0.08f) / (float)tall.Count, 0.8f, "most are short: " + string.Join(", ", tall.OrderBy(h => h).Select(h => h.ToString("0.000"))));
            Assert.Greater(tall.Max() / tall.Min(), 2f, "and uneven");
        }

        /// <summary>The angle from the level at which a point is seen, in degrees; below is negative.</summary>
        private static float Height(Vector3 eye, Vector3 at) => MathF.Atan2(at.Y - eye.Y, new Vector2(at.X - eye.X, at.Z - eye.Z).Length()) * 180f / MathF.PI;

        /// <summary>What the driver has before the eyes: the road through the screen, the wheel under it, the dials between its rim and its boss.</summary>
        [Test]
        public void Drivers_SeeTheRoad_AndTheDials([ValueSource(nameof(Bodies))] string visual)
        {
            CarModel m = Car(visual);
            CarFigures f = m.Figures;
            CarMesh body = m.Body.Mesh, wheel = m.Turning.Single(p => p.Name == CarModel.Steering).Mesh;
            float rim = MathF.Cos(f.SteeringLean * MathF.PI / 180f) * f.SteeringRadius;
            if (visual == "atv")
            {
                Assert.IsTrue(Height(f.Eye, f.SteeringWheel) is < -25f and > -45f, $"the handlebar is seen {Height(f.Eye, f.SteeringWheel)} degrees down");
                return;
            }
            foreach ((float up, float aside) in new[] { (5f, 0f), (1f, -8f), (0f, 0f), (0f, 15f), (-3f, 0f), (-5f, 12f) })
            {
                Vector3 to = f.Eye + new Vector3(MathF.Sin(aside * MathF.PI / 180f), MathF.Tan(up * MathF.PI / 180f), MathF.Cos(aside * MathF.PI / 180f)) * 1.6f;
                foreach (CarMesh mesh in new[] { body, wheel })
                    for (int t = 0; t < mesh.Solid.Count; t += 3)
                    {
                        CarVertex a = mesh.Vertices[mesh.Solid[t]];
                        if ((CarStuff)(int)a.K.X == CarStuff.Wiper) continue;
                        Assert.IsFalse(Crosses(f.Eye, to, a.P, mesh.Vertices[mesh.Solid[t + 1]].P, mesh.Vertices[mesh.Solid[t + 2]].P), $"{(CarStuff)(int)a.K.X} at {a.P} stands in the view {up} degrees up and {aside} aside");
                    }
            }
            Assert.IsTrue(Height(f.Eye, f.SteeringWheel + new Vector3(0f, rim, 0f)) is < -5f and > -20f, "the rim of the wheel ends below the road");
            Vector3[] dials = body.Vertices.Where(v => (CarStuff)(int)v.K.X == CarStuff.Dial && MathF.Abs(v.P.X - f.Eye.X) < 0.2f).Select(v => v.P).ToArray();
            Assert.Greater(dials.Length, 100);
            Assert.IsTrue(dials.All(p => Height(f.Eye, p) is < -10f and > -33f), $"the dials are seen {dials.Min(p => Height(f.Eye, p)):0} to {dials.Max(p => Height(f.Eye, p)):0} degrees down");
        }

        /// <summary>Swung as the shader swings them, the blades stay on the pane, clear of its glass, and wipe it before the driver's eyes.</summary>
        [Test]
        public void Wipers_SweepThePane([ValueSource(nameof(Bodies))] string visual)
        {
            if (visual == "atv") return;
            CarModel m = Car(visual);
            CarMesh body = m.Body.Mesh;
            CarVertex[] wipers = body.Vertices.Where(v => (CarStuff)(int)v.K.X == CarStuff.Wiper).ToArray();
            Assert.Greater(wipers.Length, 60);
            var panes = new List<(CarVertex A, Vector3 B, Vector3 C)>();
            for (int t = 0; t < body.Glass.Count; t += 3)
                if ((CarLight)(int)body.Vertices[body.Glass[t]].K.Y == CarLight.Screen) panes.Add((body.Vertices[body.Glass[t]], body.Vertices[body.Glass[t + 1]].P, body.Vertices[body.Glass[t + 2]].P));
            for (int step = 1; step <= 8; step++)
                foreach (CarVertex v in wipers)
                {
                    Vector3 at = CarWipers.Swung(v, CarWipers.Sweep * step / 8f), off = new Vector3(0f, MathF.Sqrt(1f - v.K.W * v.K.W), v.K.W);
                    Assert.IsTrue(panes.Any(p => Crosses(at, at - off * 0.056f, p.A.P, p.B, p.C)), $"{step}: {at} is not on the pane");
                }
            Assert.IsTrue(wipers.All(v => (CarWipers.Swung(v, 0f) - v.P).Length() < 1e-3f), "at rest a wiper lies as it was made");
            foreach ((float up, float aside) in new[] { (0f, 0f), (-5f, 0f), (3f, 0f), (0f, 8f), (-3f, -4f) })
            {
                Vector3 eye = m.Figures.Eye, to = eye + new Vector3(MathF.Sin(aside * MathF.PI / 180f), MathF.Tan(up * MathF.PI / 180f), MathF.Cos(aside * MathF.PI / 180f)) * 2f;
                (CarVertex A, Vector3 B, Vector3 C) = panes.First(p => Crosses(eye, to, p.A.P, p.B, p.C));
                Vector3 n = Vector3.Cross(B - A.P, C - A.P);
                Assert.IsTrue(CarWipers.Wiped(A, eye + (to - eye) * (Vector3.Dot(A.P - eye, n) / Vector3.Dot(to - eye, n))), $"unwiped {up} degrees up and {aside} aside");
            }
        }

        /// <summary>However close under a pane something lies, no rain falls on it: a wet, shining seal would glare at the driver.</summary>
        [Test]
        public void NothingUnderAPane_GetsWet([ValueSource(nameof(Bodies))] string visual)
        {
            if (visual == "atv") return;
            CarMesh body = Car(visual).Body.Mesh;
            var panes = new List<(Vector3 A, Vector3 B, Vector3 C)>();
            for (int t = 0; t < body.Glass.Count; t += 3)
                if ((CarLight)(int)body.Vertices[body.Glass[t]].K.Y == CarLight.Screen) panes.Add((body.Vertices[body.Glass[t]].P, body.Vertices[body.Glass[t + 1]].P, body.Vertices[body.Glass[t + 2]].P));
            Assert.Greater(panes.Count, 10);
            int under = 0;
            foreach (CarVertex v in body.Vertices)
            {
                if ((CarStuff)(int)v.K.X != CarStuff.Rubber) continue;
                Vector3 from = v.P + new Vector3(0f, 0.004f, 0f);
                if (!panes.Any(p => Crosses(from, from + new Vector3(0f, 0.5f, 0f), p.A, p.B, p.C))) continue;
                under++;
                Assert.Less(v.K.Z, 0f, $"rain on {v.P}");
            }
            Assert.Greater(under, 20);
        }

        [Test]
        public void Solids_FollowTheSkin([ValueSource(nameof(Bodies))] string visual)
        {
            CarModel m = Car(visual, 2);
            Assert.LessOrEqual(m.Figures.Solids.Count, 3);
            foreach (CarSolid s in m.Figures.Solids) Assert.Less(s.Points.Length, 100, s.Name + " stays simple");
            if (visual == "atv") return;
            // A hand that reaches for the side meets the metal: at the height of the handles the solid ends where the skin does.
            foreach (CarDoor d in m.Figures.Doors)
            {
                float side = 0f;
                foreach (Vector3 p in m.Figures.Solids[0].Points)
                    if (Math.Abs(p.Z - d.Handle.Z) < 1.3f) side = MathF.Max(side, p.X * d.Side);
                Assert.AreEqual(MathF.Abs(d.Handle.X), side, 0.045f);
            }
        }

        /// <summary>The light on a dent follows the faces it is drawn with, in soft shapes instead of blotches.</summary>
        [Test]
        public void LightOnADent_FollowsItsFaces([Values("van", "sedan", "ambulance")] string visual)
        {
            CarModel m = Car(visual);
            var mark = new CarMark { At = new Vector3(-m.Figures.Side, 0.72f, -0.4f), Way = Vector3.UnitX, Depth = 0.12f, Radius = 0.5f };
            CarBlock bent = CarDents.Bend(CarBlock.Of("body", m.Whole(false)), Vector3.Zero, new[] { mark });
            float sum = 0f, all = 0f;
            for (int t = 0; t < bent.Solid; t += 3)
            {
                CarCorner a = bent.Corners[bent.Indices[t]], b = bent.Corners[bent.Indices[t + 1]], c = bent.Corners[bent.Indices[t + 2]];
                Vector3 middle = (a.P + b.P + c.P) / 3f, face = Vector3.Cross(b.P - a.P, c.P - a.P);
                if (a.Stuff != (byte)CarStuff.Paint || a.N.X > -0.3f || Vector3.Distance(middle, mark.At) > 0.4f || face.Length() < 1e-8f) continue;
                float size = face.Length(), off = Vector3.Distance(a.N, b.N) + Vector3.Distance(b.N, c.N) + Vector3.Distance(c.N, a.N);
                sum += off * size;
                all += size;
            }
            Assert.Less(sum / all, 0.42f, "how far the light turns within one face");
        }

        /// <summary>A blow folds the metal in long creases: across them it changes, along them hardly. With pits all over, the shade in the mark looks like a flower painted on.</summary>
        [Test]
        public void ABlow_LeavesCreases_NotPits()
        {
            var along = new List<float>();
            var across = new List<float>();
            for (int number = 0; number < 40; number++)
            {
                var mark = new CarMark { At = new Vector3(-0.9f, 0.6f + 0.01f * number, -1.8f + 0.09f * number), Way = Vector3.UnitX, Depth = 0.15f, Radius = 0.5f };
                const float step = 0.025f;
                // How much of the hollow's even depth the metal gives there.
                float Give(int y, int z)
                {
                    var at = new Vector3(0f, y * step, z * step);
                    float hollow = 1f - at.LengthSquared() / (mark.Radius * mark.Radius), pushed = CarDents.Push(new[] { mark }, mark.At + at, out _).X;
                    Assert.That(pushed, Is.InRange(0f, mark.Depth * 1.35f), "meters pushed in");
                    return pushed / (mark.Depth * hollow * hollow);
                }
                // How fast that changes in the calmest direction and in the wildest, per meter, over the middle of the mark.
                float yy = 0f, yz = 0f, zz = 0f;
                int places = 0;
                for (int y = -9; y <= 9; y++)
                    for (int z = -9; z <= 9; z++)
                    {
                        if (y * y + z * z > 81) continue;
                        float up = (Give(y + 1, z) - Give(y - 1, z)) / (2f * step), aside = (Give(y, z + 1) - Give(y, z - 1)) / (2f * step);
                        yy += up * up;
                        yz += up * aside;
                        zz += aside * aside;
                        places++;
                    }
                float middle = (yy + zz) / 2f, apart = MathF.Sqrt((yy - zz) * (yy - zz) / 4f + yz * yz);
                along.Add(MathF.Sqrt(MathF.Max(0f, middle - apart) / places));
                across.Add(MathF.Sqrt((middle + apart) / places));
            }
            Assert.Less(along.Average(), 0.8f, "change along the creases, per meter");
            Assert.Greater(across.Average(), 1.4f, "change across the creases, per meter");
        }

        [Test]
        public void Blows_BendTheMetalInwards_AndCostLittle([ValueSource(nameof(Bodies))] string visual)
        {
            CarModel m = Car(visual);
            CarBlock body = CarBlock.Of("body", m.Whole(false));
            CarFigures f = m.Figures;
            var marks = new[] { new CarMark { At = new Vector3(-0.4f, 0.65f, f.Nose), Way = -Vector3.UnitZ, Depth = 0.2f, Radius = 0.66f }, new CarMark { At = new Vector3(-f.Side, 0.7f, -0.5f), Way = Vector3.UnitX, Depth = 0.12f, Radius = 0.5f } };
            CarBlock bent = CarDents.Bend(body, Vector3.Zero, marks), again = CarDents.Bend(body, Vector3.Zero, marks);
            Assert.IsNotNull(bent);
            Assert.AreEqual(bent.Corners.Length, again.Corners.Length);
            Assert.Less(bent.Indices.Length, body.Indices.Length * (visual == "atv" ? 1.9f : 1.6f));
            int moved = 0;
            for (int i = 0; i < body.Corners.Length; i++)
            {
                Vector3 by = bent.Corners[i].P - body.Corners[i].P;
                Assert.AreEqual(again.Corners[i].P, bent.Corners[i].P);
                Assert.Less(by.Length(), 0.4f);
                Assert.Less(Math.Abs(bent.Corners[i].N.Length() - 1f), 0.02f);
                if (by.Length() > 0.03f) moved++;
                if (body.Corners[i].P.Z < -1f && body.Corners[i].P.X > 0f) Assert.AreEqual(Vector3.Zero, by, "the far corner is as it was");
            }
            Assert.Greater(moved, 100);
            Assert.IsTrue(bent.Corners.Any(c => c.Bare > 60), "the paint is off");
            Assert.IsNull(CarDents.Bend(body, Vector3.Zero, new[] { new CarMark { At = new Vector3(9f, 0f, 0f), Way = Vector3.UnitX, Depth = 0.2f, Radius = 0.5f } }));
        }

        [Test]
        public void Wrecks_StandOnTheirRims_WithoutGlassOrTyres()
        {
            Assert.GreaterOrEqual(CarForge.Wrecks, 6);
            for (int i = 0; i < CarForge.Wrecks; i++)
                for (int level = 0; level < CarForge.Levels; level++)
                {
                    CarModel w = CarForge.Wreck(i, level);
                    CarMesh mesh = w.Body.Mesh;
                    mesh.Bounds(out Vector3 low, out Vector3 high);
                    Assert.AreEqual(0, mesh.Glass.Count, "the glass is gone");
                    Assert.IsEmpty(mesh.Vertices.Where(v => v.K.X == (float)CarStuff.Rubber || v.K.X == (float)CarStuff.Lens || v.K.X == (float)CarStuff.Cloth).Select(v => $"{(CarStuff)(int)v.K.X} {v.P}").Take(5), $"tyres, lamps and seats of wreck {i} have burnt");
                    Assert.IsTrue(mesh.Vertices.All(v => !float.IsNaN(v.P.X + v.N.X)));
                    Assert.AreEqual(-0.02f, low.Y, 0.05f, "it stands on the ground");
                    Car(w.Visual).Bounds(out _, out Vector3 whole);
                    Assert.Less(high.Y, whole.Y - 0.05f, "it has sunk");
                    Assert.Less(mesh.Triangles, new[] { 30000, 11000, 4200 }[level], $"wreck {i}, level {level}");
                }
        }

        /// <summary>
        /// Wrecks go from one mesh to the next at once, in plain view: so what hangs open or is missing near by does so across the street,
        /// and their outlines agree.
        /// </summary>
        [Test]
        public void Wrecks_HaveTheSameOutline_AtEveryDistance([Range(0, 7)] int number, [Values] bool picked, [Values(0, 1, 2)] int level)
        {
            const float cell = 0.046f;
            CarModel next = CarForge.Wreck(number, Math.Min(level + 1, 2), picked);
            CarMesh near = level < 2 ? CarForge.Wreck(number, level, picked).Whole(true) : next.Whole(true), far = level < 2 ? next.Whole(true) : CarForge.Few(next);
            foreach (Vector3 way in new[] { -Vector3.UnitX, Vector3.UnitX, Vector3.UnitZ, -Vector3.UnitZ, Vector3.Normalize(new Vector3(-1f, 0.3f, 1f)), Vector3.Normalize(new Vector3(1f, 0.3f, -1f)) })
            {
                int[] a = Picture(near, way, cell, out _), b = Picture(far, way, cell, out _);
                // The tubes of the seats are finer than a cell, so what is a cell aside counts as the same.
                int Alone(int[] one, int[] other)
                {
                    int alone = 0;
                    for (int y = 1; y < Wide - 1; y++)
                        for (int x = 1; x < Wide - 1; x++)
                        {
                            if (one[y * Wide + x] == 0) continue;
                            bool met = false;
                            for (int k = 0; k < 9; k++) met |= other[(y + k / 3 - 1) * Wide + x + k % 3 - 1] != 0;
                            if (!met) alone++;
                        }
                    return alone;
                }
                int goes = Alone(a, b), comes = Alone(b, a), all = a.Count(i => i != 0);
                // Only near by the seats have their springs, wires of eight millimetres, which are about a pixel wide where they go.
                Assert.Less((goes + comes) / (float)all, level == 0 ? 0.025f : 0.02f, $"wreck {number}{(picked ? ", picked clean" : "")}, mesh {level} to the next, from {way}: of {all} cells {goes} go and {comes} come");
            }
        }

        /// <summary>What shows under the soot is paint that cars have: no violet, no pink, and never two wrecks of a body alike.</summary>
        [Test]
        public void Wrecks_WereOncePaintedLikeCars()
        {
            var seen = new HashSet<Vector3>();
            for (int i = 0; i < CarForge.Wrecks; i++)
            {
                Vector3 c = CarForge.WreckPaint(i);
                Assert.IsTrue(seen.Add(c), $"wreck {i}");
                // Violet and pink have the least of green, and blue next to red.
                Assert.Greater(c.Y, MathF.Min(c.X, c.Z) - 1e-4f, $"wreck {i} is violet or pink: {c}");
                Assert.That(MathF.Max(c.X, MathF.Max(c.Y, c.Z)), Is.InRange(0.25f, 0.9f), $"wreck {i}");
            }
        }

        /// <summary>The underside of an open bonnet or lid lies in daylight, though it was shaded while all was shut.</summary>
        [Test]
        public void InsidesOfLids_AreNotBlack([ValueSource(nameof(Bodies))] string visual)
        {
            CarModel m = Car(visual);
            foreach (CarPart lid in m.Lids.Append(m.Bonnet).Where(p => p != null))
            {
                List<CarVertex> under = lid.Mesh.Vertices.Where(v => v.K.X == (float)CarStuff.Paint && (v.N.Y < -0.6f || lid != m.Bonnet && v.N.Z > 0.6f)).ToList();
                // The flap of a pickup shows its inside to the open bed.
                if (under.Count > 0) Assert.Greater(under.Min(v => v.C.W), 0.3f, lid.Name);
            }
        }

        /// <summary>Under an open bonnet one sees the walls and the engine, not a black hole, though all was shaded while it was shut.</summary>
        [Test]
        public void BayUnderTheBonnet_IsNotBlack([ValueSource(nameof(Bodies))] string visual)
        {
            CarModel m = Car(visual);
            if (m.Bonnet == null) return;
            CarFigures f = m.Figures;
            CarMesh body = m.Body.Mesh;
            int seen = 0;
            foreach (float side in new[] { -1f, 1f })
                for (float x = -0.7f; x <= 0.7f; x += 0.05f)
                    for (float z = f.BonnetBack; z < f.Nose - 0.1f; z += 0.05f)
                    {
                        // As one who stands beside the wing looks in.
                        Vector3 from = new Vector3(side * 1.5f, 1.7f, f.Nose), way = Vector3.Normalize(new Vector3(x, f.BonnetLow - 0.15f, z) - from);
                        int hit = First(body, from, way, out float far);
                        Vector3 at = from + way * far;
                        if (hit < 0 || at.Y > f.BonnetLow - 0.03f || at.Z > f.Nose - 0.1f || MathF.Abs(at.X) > 0.7f) continue;
                        // The houses of the wheels are the same sheet as the dark wells outside.
                        Vector3 wheel = f.Wheels[0] - at;
                        if (MathF.Abs(at.X) > 0.38f && new Vector2(wheel.Y, wheel.Z).Length() < f.WheelRadius + 0.16f) continue;
                        seen++;
                        Assert.Greater(body.Vertices[hit].C.W, 0.2f, $"{(CarStuff)(int)body.Vertices[hit].K.X} at {at}");
                    }
            // Into the short nose of a van one sees little.
            Assert.Greater(seen, 5);
        }

        /// <summary>Rain wets and beads on what is not marked as having a roof: the skin from above and from the side, but nothing in the cabin.</summary>
        [Test]
        public void Rain_FallsOnTheSkin_AndNotIntoTheCabin([ValueSource(nameof(Bodies))] string visual, [Values(0, 1)] int level)
        {
            CarModel m = Car(visual, level);
            Vector3 eye = m.Figures.Eye;
            int inside = 0, wet = 0, skin = 0, dry = 0;
            foreach (CarPart part in m.Parts().Concat(m.Turning))
                foreach (CarVertex v in part.Mesh.Vertices)
                {
                    bool roofed = v.K.Z < 0f;
                    if (Math.Abs(v.P.X) < Math.Abs(eye.X) + 0.15f && Math.Abs(v.P.Y - eye.Y + 0.25f) < 0.25f && Math.Abs(v.P.Z - eye.Z) < 0.4f)
                    {
                        inside++;
                        if (!roofed) wet++;
                    }
                    bool above = v.N.Y > 0.7f && v.P.Y > m.Figures.Roof - 0.1f, beside = Math.Abs(v.N.X) > 0.8f && Math.Abs(v.P.X) > m.Figures.Side - 0.06f && v.P.Y > 0.45f && v.P.X * v.N.X > 0f;
                    if (v.K.X != (float)CarStuff.Paint || !above && !beside) continue;
                    skin++;
                    if (roofed) dry++;
                }
            if (m.Doors.Count > 0) Assert.LessOrEqual(wet, inside * 0.02f + 3f, $"rain in the cabin, of {inside} corners");
            Assert.LessOrEqual(dry, skin * 0.12f + 3f, $"dry skin, of {skin} corners");
        }

        [Test]
        public void Models_ArePacked_WithoutLoss()
        {
            CarMesh mesh = Car("sedan").Body.Mesh;
            CarBlock b = CarBlock.Of("sedan", mesh);
            Assert.AreEqual(28, System.Runtime.InteropServices.Marshal.SizeOf<CarCorner>());
            Assert.AreEqual(mesh.Solid.Count, b.Solid);
            for (int i = 0; i < b.Corners.Length; i++)
            {
                CarVertex v = mesh.Vertices[i];
                CarCorner c = b.Corners[i];
                Assert.AreEqual(v.P, c.P);
                Assert.Less(Vector3.Distance(v.N, c.N), 1e-3f);
                Assert.AreEqual(v.C.X, c.R / 255f * (c.R / 255f), 0.005f);
                Assert.AreEqual((byte)v.K.X, c.Stuff);
            }
        }

        [Test]
        public void Models_AreMadeQuicklyEnough_ForTheLoadingScreen()
        {
            CarForge.Make("sedan", 0);
            var watch = Stopwatch.StartNew();
            foreach (string visual in Bodies)
                for (int level = 0; level < CarForge.Levels; level++) CarForge.Make(visual, level);
            // About a second and a half on one core of the development machine; several share it while a game loads.
            Assert.Less(watch.Elapsed.TotalSeconds, 25.0);
            TestContext.WriteLine($"thirty models in {watch.Elapsed.TotalMilliseconds:0} ms");
        }

        /// <summary>
        /// The mesh of few faces takes over where a cell of this size is one pixel of a picture 900 high, at the lowest quality. In such
        /// a picture it must cover what the level before it covers, in the same colours: wheels, glass and lamps in their places, no
        /// splinters beside the body and no holes in it.
        /// </summary>
        [Test]
        public void AVehicleFarOff_KeepsItsShape_WithFewFaces([ValueSource(nameof(Bodies))] string visual) => LooksAlike(visual, CarForge.Make(visual, 2));

        [Test]
        public void AWreckFarOff_KeepsItsShape_WithFewFaces([Range(0, 7)] int number, [Values] bool picked) => LooksAlike("wreck " + number, CarForge.Wreck(number, 2, picked));

        private static void LooksAlike(string name, CarModel far)
        {
            const float cell = 0.046f;
            CarMesh whole = far.Whole(true), few = CarForge.Few(far);
            Assert.AreEqual(0, few.Glass.Count);
            Assert.Less(few.Triangles, 1350);
            Assert.Greater(few.Triangles, 250);
            float worstShape = 1f, worstLook = 1f, worstBack = 0f, worstBright = 1f;
            string how = "";
            foreach (Vector3 way in new[] { -Vector3.UnitX, Vector3.UnitX, Vector3.UnitZ, -Vector3.UnitZ, Vector3.Normalize(new Vector3(-1f, 0.3f, 1f)), Vector3.Normalize(new Vector3(1f, 0.3f, -1f)), Vector3.Normalize(new Vector3(0.4f, 1f, 1f)) })
            {
                int[] a = Picture(whole, way, cell, out _), b = Picture(few, way, cell, out _);
                int either = 0, both = 0, alike = 0, backs = 0;
                var bright = new Dictionary<CarStuff, int>();
                var lost = new Dictionary<CarStuff, int>();
                for (int i = 0; i < a.Length; i++)
                {
                    if (a[i] == 0 && b[i] == 0) continue;
                    either++;
                    // Through the empty windows of a wreck one sees its other side from within, near by as well.
                    if (b[i] < 0 && a[i] >= 0) backs++;
                    if (a[i] != 0) Count(bright, Stuff(whole, a[i]));
                    if (a[i] == 0 || b[i] == 0) continue;
                    both++;
                    CarStuff was = Stuff(whole, a[i]);
                    if (was == Stuff(few, b[i])) alike++;
                    else Count(lost, was);
                }
                worstShape = MathF.Min(worstShape, both / (float)either);
                worstLook = MathF.Min(worstLook, alike / (float)both);
                worstBack = MathF.Max(worstBack, backs / (float)either);
                // Lamps and plates of more than a few pixels are still there.
                foreach (CarStuff s in new[] { CarStuff.Lens, CarStuff.Enamel })
                    if (bright.TryGetValue(s, out int all) && all >= 16) worstBright = MathF.Min(worstBright, 1f - (lost.TryGetValue(s, out int gone) ? gone : 0) / (float)all);
                how += $"\n  from {way}: {both} of {either} cells covered, {alike} alike, {backs} backs; other than before: " + string.Join(", ", lost.OrderByDescending(p => p.Value).Take(4).Select(p => $"{p.Value} {p.Key}"));
            }
            TestContext.WriteLine($"{name}: {whole.Triangles} faces, {few.Triangles} far off; shape {worstShape:0.000}, look {worstLook:0.000}, lamps and plates {worstBright:0.00}, backs {worstBack:0.0000}{how}");
            Assert.Greater(worstShape, 0.92f, name + how);
            Assert.Greater(worstLook, 0.9f, name + how);
            Assert.Greater(worstBright, 0.5f, name + how);
            Assert.Less(worstBack, 0.05f, name + how);
        }

        private static void Count<T>(Dictionary<T, int> of, T what) => of[what] = of.TryGetValue(what, out int n) ? n + 1 : 1;

        private static CarStuff Stuff(CarMesh mesh, int seen) => (CarStuff)(int)mesh.Vertices[Math.Abs(seen) - 1].K.X;

        [Test]
        public void PartsJoined_AreTheWholeVehicle_PanesAndWheelsApart()
        {
            CarModel m = CarForge.Make("sedan", 1);
            var parts = new List<CarBlock>();
            foreach (CarPart p in m.Parts()) parts.Add(CarBlock.Of(p.Name, p.Mesh));
            CarBlock wheel = CarBlock.Of("wheel", m.WheelLeft.Mesh), all = CarBlock.Join("sedan", parts, wheel);
            CarMesh whole = m.Whole(false);
            Assert.AreEqual(whole.Solid.Count, all.Solid);
            Assert.AreEqual(whole.Glass.Count, all.Indices.Length - all.Solid - all.Wheels);
            Assert.AreEqual(wheel.Indices.Length, all.Wheels);
            for (int i = 0; i < all.Indices.Length; i++)
                Assert.AreEqual(i >= all.Solid && i < all.Solid + whole.Glass.Count, all.Corners[all.Indices[i]].Stuff == (byte)CarStuff.Glass, $"index {i}");
        }

        [Test]
        public void SolidsForThePhysics_AreClosedAndConvex([ValueSource(nameof(Bodies))] string visual)
        {
            foreach (CarSolid solid in CarForge.Make(visual, 2).Figures.Solids)
            {
                int[] faces = solid.Faces();
                Assert.Greater(faces.Length, 11, solid.Name);
                float volume = 0f;
                Vector3 low = new Vector3(float.MaxValue), high = new Vector3(float.MinValue);
                foreach (int i in faces)
                {
                    low = Vector3.Min(low, solid.Points[i]);
                    high = Vector3.Max(high, solid.Points[i]);
                }
                for (int t = 0; t < faces.Length; t += 3)
                {
                    Vector3 a = solid.Points[faces[t]], b = solid.Points[faces[t + 1]], c = solid.Points[faces[t + 2]], n = Vector3.Normalize(Vector3.Cross(b - a, c - a));
                    volume += Vector3.Dot(a, Vector3.Cross(b, c)) / 6f;
                    // A face no wider than a finger looks where rounding turns it.
                    if (Vector3.Cross(b - a, c - a).Length() < 0.01f * MathF.Max((b - a).Length(), MathF.Max((c - b).Length(), (a - c).Length()))) continue;
                    foreach (Vector3 p in solid.Points) Assert.Less(Vector3.Dot(p - a, n), 0.02f, $"{visual} {solid.Name}: a point outside a face");
                }
                foreach (Vector3 p in solid.Points)
                    for (int k = 0; k < 3; k++) Assert.That(Axis(p, k), Is.InRange(Axis(low, k) - 0.001f, Axis(high, k) + 0.001f), $"{visual} {solid.Name}");
                Vector3 size = high - low;
                Assert.Greater(volume, 0.45f * size.X * size.Y * size.Z, $"{visual} {solid.Name}");
            }
        }

        /// <summary>The cabin leans in toward its roof: the top of the grid behind the front seats is as much narrower as that.</summary>
        [Test]
        public void TheGridOfThePoliceCar_StaysWithinItsSkin()
        {
            CarModel m = Car("police");
            CarMesh whole = m.Whole(false);
            whole.Solid.AddRange(whole.Glass);
            float at = m.Figures.Seat.Z - 0.5f;
            // Its rods, and not the lining of the pillar beside them, which is of the same stuff.
            Vector3[] rods = m.Body.Mesh.Vertices.Where(v => v.K.X == (float)CarStuff.Plastic && MathF.Abs(v.P.Z - at) < 0.0145f && v.P.Y > m.Figures.Seat.Y + 0.3f).Select(v => v.P).ToArray();
            Assert.Greater(rods.Length, 200);
            Assert.Greater(rods.Max(r => r.Y), m.Figures.Roof - 0.16f, "it reaches the roof");
            foreach (Vector3 rod in rods)
            {
                if (MathF.Abs(rod.X) < 0.3f) continue;
                float side = MathF.Sign(rod.X);
                int hit = First(whole, new Vector3(side * 1.6f, rod.Y, rod.Z), new Vector3(-side, 0f, 0f), out float far);
                Assert.GreaterOrEqual(hit, 0);
                Assert.Greater(1.6f - far, MathF.Abs(rod.X) + 0.02f, $"a rod of the grid comes out through the skin at {rod}");
            }
        }

        [Test]
        public void WrecksPickedClean_HaveLostTheirDoorsAndLids()
        {
            for (int i = 0; i < CarForge.Wrecks; i++)
            {
                int whole = CarForge.Wreck(i, 1).Body.Mesh.Solid.Count, picked = CarForge.Wreck(i, 1, true).Body.Mesh.Solid.Count;
                Assert.Less(picked, whole * 0.97f, $"wreck {i}");
            }
        }

        private static float Axis(Vector3 v, int k) => k == 0 ? v.X : k == 1 ? v.Y : v.Z;
    }
}
