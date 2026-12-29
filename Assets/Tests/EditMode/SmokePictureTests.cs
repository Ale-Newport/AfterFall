using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Afterfall.Core;
using Afterfall.Domain.Items;
using Afterfall.Presentation;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>
    /// The smoke the player sees against the smoke the infected see through: what AfterfallSmoke.hlsl lets through of a line of
    /// sight, reckoned here as the shader does it, with the noise it takes, and <see cref="SmokeField.Metres"/> of the same line.
    /// </summary>
    public class SmokePictureTests
    {
        private const float Thick = 1f, Closes = 0.09f, Mean = 0.43f, Radius = 6f, Seconds = 30f;

        private static readonly byte[] Noise = CloudNoise.Build();

        private static float Clamp(float v) => Math.Max(0f, Math.Min(1f, v));

        private static float Step(float a, float b, float v)
        {
            float t = Clamp((v - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        private static float Mix(float a, float b, float t) => a + (b - a) * t;

        /// <summary>AfterfallSmokeLeft: the light that gets through so many metres of thick smoke.</summary>
        internal static float Left(float metres)
        {
            metres = Math.Min(metres, 4f);
            return (float)Math.Exp(-metres * (Thick + Closes * metres * metres * metres * metres));
        }

        private static float Fair(float left, float plain)
        {
            float counted = Left(Math.Max(plain - 0.05f, 0f)), most = Math.Max(counted, Clamp((SmokeField.HidesAfter - 0.05f - plain) / 0.6f)), least = Math.Min(counted, 0.22f);
            return Math.Max(least, Math.Min(most, left));
        }

        /// <summary>One look at the noise, as a texture that repeats is read between its texels.</summary>
        private static void Sample(float x, float y, float z, float[] into)
        {
            const int size = CloudNoise.Size;
            x = (x - (float)Math.Floor(x)) * size - 0.5f;
            y = (y - (float)Math.Floor(y)) * size - 0.5f;
            z = (z - (float)Math.Floor(z)) * size - 0.5f;
            int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y), zi = (int)Math.Floor(z);
            float fx = x - xi, fy = y - yi, fz = z - zi;
            Array.Clear(into, 0, 4);
            for (int k = 0; k < 8; k++)
            {
                int a = k & 1, b = k >> 1 & 1, c = k >> 2, at = (((zi + c + size) % size * size + (yi + b + size) % size) * size + (xi + a + size) % size) * 4;
                float w = (a == 1 ? fx : 1f - fx) * (b == 1 ? fy : 1f - fy) * (c == 1 ? fz : 1f - fz) / 255f;
                for (int i = 0; i < 4; i++) into[i] += Noise[at + i] * w;
            }
        }

        private sealed class Cloud
        {
            public float Reach, Thickness, Height, Age, Seed, DriftX, DriftZ;
            private readonly float[] _broad = new float[4], _small = new float[4];

            /// <summary>AfterfallCloudAt in the open on level ground: how thick it is drawn, and how thick without its billows.</summary>
            private void At(Vec3 p, out float body, out float plain)
            {
                body = plain = 0f;
                float far = (float)Math.Sqrt(p.X * p.X + p.Z * p.Z), front = Reach + SmokeField.Rim, share = Clamp(far / front);
                float dome = Height * (float)Math.Sqrt(1f - share * share * 0.8f) * (0.45f + 0.55f * Clamp(Reach / 4f));
                float shape = Math.Min(1f, Math.Min((front - far) / (0.5f + front * 0.28f), (dome - p.Y) / (0.35f + dome * 0.42f)));
                if (shape <= -0.42f || p.Y < -0.4f) return;
                float swell = 4.6f / (Reach + 1.2f);
                float x = p.X * swell * 0.21f - DriftX * 0.1f + Seed * 0.37f, y = p.Y * Mix(swell, 1f, 0.5f) * 0.21f + Seed * 0.61f - Age * 0.022f, z = p.Z * swell * 0.21f - DriftZ * 0.1f + Seed * 0.17f + Age * 0.012f;
                Sample(x, y, z, _broad);
                Sample(x * 2.7f + (_broad[3] - 0.5f) * 0.22f, y * 2.7f + (_broad[2] - 0.5f) * 0.22f - Age * 0.03f, z * 2.7f + (_broad[3] - 0.5f) * 0.22f, _small);
                float billow = _broad[0] * 0.66f + (_small[0] * 0.55f + _small[1] * 0.45f) * 0.34f - Mean;
                float rolls = billow * 1.9f * (1.25f - 0.65f * Clamp(shape)) * (billow > 0f ? Mix(0.8f, 1f, Clamp(shape * 3f)) : 1f);
                body = Clamp(shape * 1.75f + rolls) * Clamp((shape + 0.42f) * 6f) * Thickness * Clamp(1f + billow * 3.2f * (1f - Thickness));
                plain = Clamp(shape * 1.75f) * Thickness;
            }

            /// <summary>What a pixel shows of somebody at <paramref name="to"/>, from an eye out of the smoke (AfterfallCloudRay, on the finest quality).</summary>
            public float Shows(Vec3 eye, Vec3 to, bool fair)
            {
                float solid = Vec3.Distance(eye, to), sum = 0f;
                Vec3 ray = (to - eye) * (1f / solid);
                // The box round it.
                float wide = Reach + 1.55f, near = 0.05f, ends = solid;
                foreach ((float o, float d, float low, float high) in new[] { (eye.X, ray.X, -wide, wide), (eye.Y, ray.Y, -1.85f, Height + 1.2f), (eye.Z, ray.Z, -wide, wide) })
                {
                    if (Math.Abs(d) < 1e-6f) continue;
                    float a = (low - o) / d, b = (high - o) / d;
                    near = Math.Max(near, Math.Min(a, b));
                    ends = Math.Min(ends, Math.Max(a, b));
                }
                if (ends <= near) return 1f;
                const float count = 34f;
                foreach (float dither in new[] { 0.125f, 0.625f, 0.875f, 0.375f })
                {
                    float step = Math.Max((ends - near) / count, 0.12f), first = step * 0.45f, grow = 2f * (step - first) / (count - 1f), pace = first, from = near, metres = 0f, plain = 0f;
                    for (int i = 0; i < count && from < ends; i++)
                    {
                        float over = Math.Min(pace, ends - from), t = from + over * dither, close = Clamp((t + 0.1f) / 0.9f) * over;
                        At(eye + ray * t, out float body, out float counted);
                        plain += counted * close;
                        if (Left(metres) >= 0.012f) metres += body * close;
                        from += pace;
                        pace += grow;
                    }
                    sum += fair ? Fair(Left(metres), plain) : Left(metres);
                }
                return sum * 0.25f;
            }
        }

        private static string Shader()
        {
            foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
                for (string dir = start; !string.IsNullOrEmpty(dir); dir = Path.GetDirectoryName(dir))
                {
                    string probe = Path.Combine(dir, "Assets", "_Afterfall", "Shaders", "AfterfallSmoke.hlsl");
                    if (File.Exists(probe)) return File.ReadAllText(probe);
                }
            throw new FileNotFoundException("Could not locate AfterfallSmoke.hlsl.");
        }

        [Test]
        public void TheShaderAndTheSimulation_CountInTheSameMeasures()
        {
            string shader = Shader();
            float Of(string name) => float.Parse(Regex.Match(shader, "#define " + name + @" ([\d.]+)").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            Assert.AreEqual(SmokeField.HidesAfter, Of("AFTERFALL_SMOKE_HIDES"));
            Assert.AreEqual(SmokeField.Side * SmokeField.Cell, Of("AFTERFALL_SMOKE_SPAN"));
            // What the picture is reckoned with below.
            Assert.AreEqual(Thick, Of("AFTERFALL_SMOKE_THICK"));
            Assert.AreEqual(Closes, Of("AFTERFALL_SMOKE_CLOSE"));
            Assert.AreEqual(Mean, Of("AFTERFALL_SMOKE_MEAN"));
        }

        [Test]
        public void SomebodyIsPlainToSee_UpToTheMetreThatHidesThem_AndLostBehindIt()
        {
            Assert.Greater(Left(0.7f), 0.45f);
            Assert.Greater(Left(1.2f), 0.22f);
            Assert.That(Left(SmokeField.HidesAfter), Is.InRange(0.1f, 0.13f));
            Assert.Less(Left(2f), 0.01f);
        }

        /// <summary>
        /// Lines of sight from an eye out of the smoke to people in it, behind it and beside it, while it pours, stands and thins, for
        /// several shapes of it.
        /// </summary>
        [Test]
        public void WhomTheSimulationHides_ThePictureHides_AndNobodyElse()
        {
            var field = new SmokeField(Vec3.Zero, Radius, DeviceRules.SmokeHeight(Radius), null);
            var rng = new DeterministicRandom(11);
            // The steps of the march and the squares of the simulation differ by up to this many metres of smoke: so near the line it is
            // decided, but neither quite as dark nor quite as clear.
            const float near = 0.12f;
            var wrong = new List<string>();
            int hidden = 0, seen = 0, wrongWithout = 0;
            foreach (float age in new[] { 0.4f, 1f, 2.5f, 12f, 24.5f, 26f, 27f, 28f, 29f, 29.6f })
                for (int owner = 1; owner <= 8; owner++)
                {
                    float turn = rng.Range(0f, 6.28f);
                    var cloud = new Cloud
                    {
                        Reach = DeviceRules.SmokeReach(Radius, age), Thickness = DeviceRules.SmokeThickness(Seconds, age), Height = field.Height, Age = age,
                        Seed = owner * 1.618f % 7f, DriftX = (float)Math.Cos(turn) * age * 0.2f, DriftZ = (float)Math.Sin(turn) * age * 0.2f
                    };
                    for (int i = 0; i < 60; i++)
                    {
                        float a = rng.Range(0f, 6.28f), b = rng.Range(0f, 6.28f), away = rng.Range(8.2f, 14f), off = rng.Range(0f, cloud.Reach + 3f);
                        var eye = new Vec3((float)Math.Cos(a) * away, 1.2f, (float)Math.Sin(a) * away);
                        var chest = new Vec3((float)Math.Cos(b) * off, 1.2f, (float)Math.Sin(b) * off);
                        float metres = field.Metres(eye, chest, cloud.Reach, cloud.Thickness, 99f), shows = cloud.Shows(eye, chest, true), drawn = cloud.Shows(eye, chest, false);
                        string who = $"{age} s, cloud {owner}, {off:0.0} m from its middle, {metres:0.00} m of smoke, {shows * 100f:0} % left";
                        float line = SmokeField.HidesAfter;
                        if (metres >= line)
                        {
                            hidden++;
                            if (shows > (metres < line + near ? 0.19f : metres < 2f ? 0.14f : 0.03f)) wrong.Add("hidden and seen: " + who);
                        }
                        else
                        {
                            seen++;
                            if (shows < (metres > line - near ? 0.08f : metres > 1.2f ? 0.12f : 0.19f)) wrong.Add("in sight and lost: " + who);
                        }
                        if (metres >= SmokeField.HidesAfter ? drawn > 0.16f : drawn < 0.1f) wrongWithout++;
                    }
                }
            Assert.IsEmpty(wrong, $"{wrong.Count} of {hidden + seen}\n" + string.Join("\n", wrong));
            Assert.Greater(hidden, 1000);
            Assert.Greater(seen, 1000);
            TestContext.WriteLine($"{hidden} hidden, {seen} in sight; the billows alone would have {wrongWithout} of them wrong");
        }
    }
}
