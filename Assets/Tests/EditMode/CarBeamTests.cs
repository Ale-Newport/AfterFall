using System;
using System.Linq;
using System.Numerics;
using Afterfall.Domain.Vehicles;
using Afterfall.Presentation.Art;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>The headlights on the road, worked out as the pipeline does it: no white patch before the bumper, and the same reach.</summary>
    public sealed class CarBeamTests
    {
        private static readonly string[] Bodies = CarForge.Visuals.ToArray();
        private static readonly ushort[] Cookie = CarBeam.Cookie();

        private static double Cos(double degrees) => Math.Cos(degrees * Math.PI / 180.0);

        /// <summary>What the cookie lets through, read between its pixels like the graphics card does.</summary>
        private static double Read(double x, double y)
        {
            double u = Math.Clamp((x * 0.5 + 0.5) * CarBeam.Size - 0.5, 0.0, CarBeam.Size - 1.001), v = Math.Clamp((y * 0.5 + 0.5) * CarBeam.Size - 0.5, 0.0, CarBeam.Size - 1.001);
            int i = (int)u, j = (int)v;
            double At(int a, int b) => Cookie[b * CarBeam.Size + a] / 65535.0;
            double Row(int b) => At(i, b) + (At(i + 1, b) - At(i, b)) * (u - i);
            return Row(j) + (Row(j + 1) - Row(j)) * (v - j);
        }

        /// <summary>The light of one lamp on level ground, so far ahead of it and aside, with the cookie or without.</summary>
        private static double Ground(float lamp, float strength, double ahead, double aside, bool cookie = true)
        {
            double height = lamp + CarBeam.Raise, far = Math.Sqrt(ahead * ahead + aside * aside + height * height);
            // Into the light's own directions, dipped a little.
            double y = -height * Cos(CarBeam.Dip) + ahead * Math.Sin(CarBeam.Dip * Math.PI / 180.0), z = ahead * Cos(CarBeam.Dip) + height * Math.Sin(CarBeam.Dip * Math.PI / 180.0);
            double cone = Math.Clamp((z / far - Cos(CarBeam.Angle * 0.5)) / (Cos(CarBeam.Inner * 0.5) - Cos(CarBeam.Angle * 0.5)), 0.0, 1.0);
            double end = Math.Clamp(1.0 - Math.Pow(far / CarBeam.Range, 4.0), 0.0, 1.0), wide = z * Math.Tan(CarBeam.Angle * 0.5 * Math.PI / 180.0);
            return strength / (far * far) * (height / far) * cone * cone * end * end * (cookie ? Read(aside / wide, y / wide) : 1.0);
        }

        private static (float height, float strength, int lamps) Lamp(string visual)
        {
            Vector3?[] lamps = CarForge.Make(visual, 2).Figures.FrontLamps;
            Vector3? at = lamps[(int)CarLight.HeadLeft] ?? lamps[(int)CarLight.HeadRight];
            Assert.IsNotNull(at, visual + " has a headlight");
            return (at.Value.Y, visual == "atv" ? CarBeam.QuadStrength : CarBeam.Strength, visual == "atv" ? 1 : 2);
        }

        /// <summary>The light of a tail lamp or an indicator falls on the road, not on the bumper below it: the whole vehicle lies outside its cone.</summary>
        [Test]
        public void LampsOnTheRoad_LeaveTheirOwnBodyDark([ValueSource(nameof(Bodies))] string visual)
        {
            CarModel car = CarForge.Make(visual, 0);
            CarFigures f = car.Figures;
            CarVertex[] body = car.Whole(false).Vertices.ToArray();
            int lamps = 0;
            foreach (bool front in new[] { true, false })
                foreach (CarLight light in new[] { CarLight.TurnLeft, CarLight.TurnRight, CarLight.TailLeft, CarLight.TailRight })
                {
                    if (!((front ? f.FrontLamps : f.RearLamps)[(int)light] is Vector3 lamp)) continue;
                    lamps++;
                    Vector3 at = CarGlow.Before(f, lamp, front), way = CarGlow.Way(front);
                    Assert.Less(Vector3.Distance(at, lamp), 0.4f, "from the lamp itself");
                    foreach (CarVertex v in body)
                    {
                        Vector3 to = v.P - at;
                        Assert.IsFalse(to.Length() < CarGlow.Range && Vector3.Dot(to, way) > to.Length() * Cos(CarGlow.Angle * 0.5), $"{light} at {at} shines on the body at {v.P}");
                    }
                    // On the road right under it, before it and beside it there is light.
                    foreach (Vector3 spot in new[] { new Vector3(at.X, 0f, at.Z + (front ? 0.1f : -0.1f)), new Vector3(at.X, 0f, at.Z + (front ? 3f : -3f)), new Vector3(at.X + 0.8f, 0f, at.Z + (front ? 0.6f : -0.6f)) })
                        Assert.Greater(Vector3.Dot(Vector3.Normalize(spot - at), way), Cos(CarGlow.Angle * 0.5), $"{light} lights the road at {spot}");
                }
            Assert.Greater(lamps, 0, "lamps");
        }

        /// <summary>
        /// Open, only the back doors of a van and the tailgate of a pickup come close before the lamps beside them, and there the light goes
        /// out (<see cref="CarGlow.ReachesTheOpenBack"/>); no other door or lid does.
        /// </summary>
        [Test]
        public void LampsOnTheRoad_ShineOnNoOpenLid_ButWhereTheyGoOut([ValueSource(nameof(Bodies))] string visual)
        {
            CarModel car = CarForge.Make(visual, 0);
            CarFigures f = car.Figures;
            bool bed = TestSupport.Content.Vehicles.Values.First(d => d.Visual == visual).Cargo == VehicleCargo.Bed;
            float Nearest(CarPart part, bool front)
            {
                Matrix4x4 open = part.Pose(1f);
                float nearest = float.MaxValue;
                foreach (CarLight light in new[] { CarLight.TurnLeft, CarLight.TurnRight, CarLight.TailLeft, CarLight.TailRight })
                {
                    if (!((front ? f.FrontLamps : f.RearLamps)[(int)light] is Vector3 lamp)) continue;
                    Vector3 at = CarGlow.Before(f, lamp, front), way = CarGlow.Way(front);
                    foreach (CarVertex v in part.Mesh.Vertices)
                    {
                        Vector3 to = Vector3.Transform(v.P, open) - at;
                        if (Vector3.Dot(to, way) > to.Length() * Cos(CarGlow.Angle * 0.5)) nearest = Math.Min(nearest, to.Length());
                    }
                }
                return nearest;
            }
            foreach (CarPart part in car.Doors.Concat(car.Lids).Append(car.Bonnet).Where(p => p != null))
            {
                Assert.Greater(Nearest(part, true), 0.6f, part.Name + " before the lamps at the front");
                if (car.Lids.Contains(part) && CarGlow.ReachesTheOpenBack(car.Lids.Count, bed)) Assert.Less(Nearest(part, false), 0.6f, part.Name + ": the lamps need not go out for it");
                else Assert.Greater(Nearest(part, false), 0.6f, part.Name + " before the lamps at the back");
            }
        }

        [Test]
        public void Headlights_LightTheRoadEvenly_FromTheBumperOn([ValueSource(nameof(Bodies))] string visual)
        {
            (float height, float strength, int lamps) = Lamp(visual);
            double most = 0.0, before = 0.0;
            for (double ahead = 0.5; ahead < 12.0; ahead += 0.1)
                for (double aside = -4.0; aside <= 4.0; aside += 0.5)
                {
                    most = Math.Max(most, lamps * Ground(height, strength, ahead, aside));
                    before = Math.Max(before, lamps * Ground(height, strength, ahead, aside, false));
                }
            double ten = lamps * Ground(height, strength, 10.0, 0.0);
            // Two are the white of a picture taken at night on asphalt; eight and more made the patch.
            Assert.Less(most, 1.7, $"{visual}: the brightest of the ground before it (without the cookie {before:0.0})");
            Assert.Less(most, ten * 1.8, $"{visual}: nor is it much lighter than the road ten meters ahead ({ten:0.00})");
            Assert.Greater(before, 8.0, $"{visual}: which is what the cookie is for");
            Assert.Greater(lamps * Ground(height, strength, 4.0, 0.0), ten * 0.6, $"{visual}: and no dark hole is left between");
        }

        [Test]
        public void Headlights_KeepTheirReach([ValueSource(nameof(Bodies))] string visual)
        {
            (float height, float strength, _) = Lamp(visual);
            for (double ahead = 15.0; ahead < CarBeam.Range; ahead += 1.0)
                foreach (double aside in new[] { 0.0, 1.5, 4.0 })
                    Assert.AreEqual(Ground(height, strength, ahead, aside, false), Ground(height, strength, ahead, aside), 1e-6, $"{visual}: the road {ahead} m ahead");
            // Whatever stands up into the beam is lit as before.
            for (float y = 0f; y <= 1f; y += 0.05f)
                for (float x = -1f; x <= 1f; x += 0.05f)
                    Assert.AreEqual(1f, CarBeam.Share(x, y), $"nothing is taken back at ({x}, {y})");
        }

        [Test]
        public void TheOneLampOfATrafficCar_LightsTheRoadLikeTheSurvivorsTwo([ValueSource(nameof(Bodies))] string visual)
        {
            (float height, _, _) = Lamp(visual);
            // The end of its light is nearer: taken out of the longer reach and put in again.
            double Road(double ahead, double aside)
            {
                double up = height + CarBeam.Raise, far = Math.Sqrt(ahead * ahead + aside * aside + up * up);
                double End(double range) => Math.Pow(Math.Clamp(1.0 - Math.Pow(far / range, 4.0), 0.0, 1.0), 2.0);
                return Ground(height, CarBeam.TrafficStrength, ahead, aside) / End(CarBeam.Range) * End(CarBeam.TrafficRange);
            }
            double most = 0.0, ten = Road(10.0, 0.0);
            for (double ahead = 0.5; ahead < 12.0; ahead += 0.1)
                for (double aside = -4.0; aside <= 4.0; aside += 0.5) most = Math.Max(most, Road(ahead, aside));
            Assert.Less(most, 1.2, $"{visual}: no white patch before it");
            Assert.Greater(Road(4.0, 0.0), ten * 0.6, $"{visual}: no dark hole either");
            Assert.Greater(ten, 0.1, $"{visual}: one sees the road by it ({ten:0.00})");
            Assert.Greater(Road(20.0, 0.0), ten * 0.08, $"{visual}: and where it leads");
        }

        [Test]
        public void TheRoad_ShowsNoSteps()
        {
            for (int x = 0; x < CarBeam.Size; x += 9)
                for (int y = 1; y < CarBeam.Size; y++)
                {
                    int below = Cookie[(y - 1) * CarBeam.Size + x], here = Cookie[y * CarBeam.Size + x];
                    Assert.GreaterOrEqual(here, below, "the lower, the less");
                    Assert.Greater(below, 200, "and never too little for sixteen bits, or for the ten of the pipeline's atlas");
                }
            // From one hand's breadth to the next the light changes no faster than it falls off by itself.
            for (double ahead = 5.0; ahead < 20.0; ahead += 0.1)
            {
                double here = Ground(0.65f, CarBeam.Strength, ahead, 0.0), next = Ground(0.65f, CarBeam.Strength, ahead + 0.1, 0.0);
                Assert.Less(Math.Abs(next / here - 1.0), 0.035, $"{ahead:0.0} m ahead");
            }
        }
    }
}
