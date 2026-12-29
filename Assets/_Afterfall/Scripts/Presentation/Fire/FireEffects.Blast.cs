using Afterfall.Core;
using Afterfall.Domain.Audio;
using Afterfall.Domain.Items;
using Afterfall.Domain.Vehicles;
using UnityEngine;

namespace Afterfall.Presentation
{
    internal sealed partial class FireEffects
    {
        /// <summary>By quality level: puffs in the ring of dust, sparks, and pieces torn out of the ground, for a blast that reaches 6 m.</summary>
        private static readonly int[] Dusts = { 20, 40, 62, 78 }, Glints = { 24, 44, 64, 80 }, Torn = { 8, 14, 20, 24 };

        /// <summary>The white of the first moment, before the fire is yellow, that of an electric arc, and burning powder.</summary>
        internal static readonly Color WhiteHot = new Color(1f, 0.93f, 0.8f), ArcLight = new Color(0.72f, 0.8f, 1f), Spark = new Color(1f, 0.8f, 0.52f);

        /// <summary>A burnt place that still smokes.</summary>
        private struct Ember
        {
            public Transform At;
            public float Radius, Begun, Seconds, Next;
        }

        private readonly Ember[] _embers = new Ember[8];
        private int _nextEmber;

        /// <summary>What the last blast cost to work out, in milliseconds (the tour).</summary>
        internal double LastBlastMs { get; private set; }

        private static int Level => Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, 3);

        /// <summary>
        /// Everything that is seen of a blast at <paramref name="at"/> which reaches <paramref name="radius"/> metres: the flash, the
        /// ball of fire and its smoke, dust driven along the ground, sparks, what it tears loose, and the burnt place it leaves.
        /// Walls and ceilings hold it in.
        /// </summary>
        internal void Blast(Vector3 at, float radius)
        {
            long begun = System.Diagnostics.Stopwatch.GetTimestamp();
            float size = Mathf.Clamp(radius / 6f, 0.35f, 2f);
            bool stands = Physics.Raycast(at + Vector3.up * 0.4f, Vector3.down, out RaycastHit hit, 2.5f, Layers.SolidMask, QueryTriggerInteraction.Ignore);
            Vector3 ground = stands ? hit.point : at;
            Ground under = stands ? Under(ground, hit.collider) : Ground.Dirt;

            var field = new SmokeField(ground.ToSim(), Mathf.Min(3f + 2f * size, SmokeField.Farthest), 8f, Space, true);
            Clouds.Blast(ground, radius, field);
            Flash(ground, size, field.Overhead);
            if ((ground - Eye).sqrMagnitude < 120f * 120f)
            {
                Dust(ground, stands ? hit.normal : Vector3.up, size, under);
                Sparks.Throw(ground + Vector3.up * 0.3f, Vector3.up * 0.35f, Mathf.RoundToInt(Glints[Level] * Mathf.Min(size, 1.2f)), 19f * size, 1.5f, 0.017f);
                Clods.Throw(ground, under, Mathf.RoundToInt(Torn[Level] * Mathf.Min(size, 1.3f)), 13f * Mathf.Sqrt(size));
            }
            if (under != Ground.Water)
            {
                // Soot is thrown over a street in rays; in grass and earth they would be the leaves of a palm.
                Scorches.Burn(ground, radius * 0.5f, under, true, under >= Ground.Asphalt ? 0.45f : 0.2f, 0.9f, 2.4f);
                Smoulder(ground, radius * 0.16f, 22f);
            }
            LastBlastMs = (System.Diagnostics.Stopwatch.GetTimestamp() - begun) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        }

        /// <summary>
        /// The light of a blast: a white blink, and the glow of the ball of fire, which lights the ground as long as it lasts and climbs
        /// with it. Under a ceiling, <paramref name="overhead"/> metres up, both are one light that stays in the room. How high the smoke
        /// stands is no measure for that: a stairwell and a hall are higher.
        /// </summary>
        private void Flash(Vector3 ground, float size, float overhead)
        {
            // Farther off only the shell of a house stands. Nobody sees into it, so all one would see of the light is what leaks out.
            if (_gc.CityBuildings != null && _gc.CityBuildings.Hides(ground.ToSim())) return;
            float high = 1.6f * size, blink = 130f * size, glow = 52f * size, reach = 14f + 16f * size;
            const float seconds = 1.8f;
            if (overhead >= SmokeField.Shut)
            {
                Vec3 from = (ground + Vector3.up * high).ToSim();
                Space.Column(from, BlastLight.Up, out _, out float ceiling);
                if (ceiling < from.Y + BlastLight.Up - 0.05f && BlastLight.Walls(from, Space) <= BlastLight.Hall) overhead = ceiling - ground.y;
            }
            if (overhead >= SmokeField.Shut)
            {
                Lights.Burst(ground + Vector3.up * (1.3f * size), WhiteHot, blink, 20f + 32f * size, FireLights.Blink);
                Lights.Burst(ground + Vector3.up * high, FireMaterials.Warm, glow, reach, seconds, high);
                return;
            }
            float up = BlastLight.Height(high, overhead), climbs = BlastLight.Height(high * 2f, overhead) - up;
            Vector3 at = ground + Vector3.up * up;
            float walls = BlastLight.Walls(at.ToSim(), Space);
            Lights.Burst(at, FireMaterials.Warm, glow, BlastLight.Held(walls, reach), seconds, climbs, blink, BlastLight.Shadowed(walls, reach));
        }

        /// <summary>What a blast tears up. The terrain is asked for what was painted on it, so that a street gives no earth.</summary>
        private Ground Under(Vector3 ground, Collider on)
        {
            Ground g = _gc.Audio.Place != null ? _gc.Audio.Place.GroundOf(ground, on) : Ground.Dirt;
            if (g == Ground.Water || !(on is TerrainCollider) || _gc.TerrainTiles == null) return g;
            switch (_gc.TerrainTiles.SurfaceAt(ground))
            {
                case RoadSurface.Asphalt: return Ground.Asphalt;
                case RoadSurface.Gravel: return Ground.Gravel;
                case RoadSurface.Rock: return Ground.Concrete;
                case RoadSurface.Sand: return Ground.Sand;
                case RoadSurface.Snow: return Ground.Snow;
                default: return Ground.Dirt;
            }
        }

        /// <summary>A ring of dust driven along the ground, which faces <paramref name="up"/>.</summary>
        private void Dust(Vector3 ground, Vector3 up, float size, Ground under)
        {
            // Under grass there is earth.
            (float r, float g, float b) = TyreRules.DustColour(under == Ground.Grass || under == Ground.Mud ? Ground.Dirt : under);
            // There is soot in it; what is ground off a street or a floor is pale enough to show it.
            float soot = Mathf.Lerp(1f, 0.76f, Mathf.InverseLerp(0.6f, 0.8f, g));
            // A small blast throws up less of it, but as one ring too and not as single balls.
            float wide = Mathf.Sqrt(size);
            var colour = new Color(r * soot, g * soot, b * soot, Mathf.Lerp(0.6f, 0.78f, Mathf.InverseLerp(0.5f, 1f, size)));
            int count = Mathf.RoundToInt(Dusts[Level] * Mathf.Clamp(size, 0.8f, 1.3f));
            float turn = Random.value * 6.28f, start = Random.value;
            var faces = new Vec3(up.x, up.y, up.z);
            for (int i = 0; i < count; i++)
            {
                float a = turn + (i + Random.Range(-0.15f, 0.15f)) * Mathf.PI * 2f / count, push = Mathf.Lerp(9f, 17f, BlastDust.Push(i, start)) * size;
                Vec3 along = BlastDust.Along(faces, a);
                var way = new Vector3(along.X, along.Y, along.Z);
                Vector3 from = ground + way * (0.5f * size);
                const float drag = 2.6f;
                float room = BlastDust.Free(Space, from.ToSim(), along, push / drag), grown = Random.Range(1.7f, 2.9f) * wide * Mathf.Lerp(0.5f, 1f, room);
                Puffs.Release(new Puffs.Puff
                {
                    // Its middle climbs as it swells, or the ground would cut it off in a line. It is wide from the start: small ones
                    // driven apart would be a row of bushes.
                    At = from + Vector3.up * 0.25f, Push = way * (push * room) + Vector3.up * (0.75f * grown), Drag = drag, Rise = 0.035f * grown, Wind = 0.35f,
                    // Puffs of one size and one moment would all be the same picture (Puffs.shader).
                    Radius = Random.Range(0.8f, 1f) * wide, Grown = grown, Seconds = Random.Range(3f, 6.5f), Colour = colour, Glow = FireMaterials.Warm * 0.8f, GlowSeconds = 0.35f
                });
            }
            // Indoors it shakes the dust out of the ceiling.
            if (!Physics.Raycast(ground + Vector3.up * 0.5f, Vector3.up, out RaycastHit over, 5f, Layers.SolidMask, QueryTriggerInteraction.Ignore)) return;
            for (int i = 0; i < 6; i++)
            {
                Vector2 aside = Random.insideUnitCircle * (2.4f * size);
                Puffs.Release(new Puffs.Puff
                {
                    At = new Vector3(ground.x + aside.x, over.point.y - 0.12f, ground.z + aside.y), Push = Vector3.down * 0.5f, Drag = 1f, Rise = -0.22f, Radius = 0.18f, Grown = 0.75f, Seconds = Random.Range(3f, 6f),
                    Colour = new Color(0.7f, 0.68f, 0.64f, 0.34f)
                });
            }
        }

        /// <summary>How much of a way of so many metres is free of walls, 0 to 1.</summary>
        private static float Free(Vector3 from, Vector3 way, float metres) =>
            Physics.Raycast(from, way, out RaycastHit wall, metres, Layers.SolidMask, QueryTriggerInteraction.Ignore) ? Mathf.Clamp01((wall.distance - 0.3f) / metres) : 1f;

        /// <summary>Wisps go on rising from a burnt place for some <paramref name="seconds"/>.</summary>
        internal void Smoulder(Vector3 at, float radius, float seconds)
        {
            ref Ember e = ref _embers[_nextEmber];
            _nextEmber = (_nextEmber + 1) % _embers.Length;
            if (e.At == null)
            {
                e.At = new GameObject("Smouldering").transform;
                e.At.SetParent(transform, false);
            }
            e.At.position = at;
            e.Radius = radius;
            e.Begun = Time.time;
            e.Seconds = seconds;
            e.Next = Time.time + 1.2f;
        }

        private void TickSmoulder()
        {
            for (int i = 0; i < _embers.Length; i++)
            {
                ref Ember e = ref _embers[i];
                if (e.Seconds <= 0f || Time.time < e.Next) continue;
                float left = 1f - (Time.time - e.Begun) / e.Seconds;
                if (left <= 0f)
                {
                    e.Seconds = 0f;
                    continue;
                }
                e.Next = Time.time + Random.Range(0.25f, 0.45f) / Mathf.Lerp(0.5f, 1f, left);
                if ((e.At.position - Eye).sqrMagnitude > 60f * 60f) continue;
                Vector2 aside = Random.insideUnitCircle * e.Radius;
                Puffs.Release(new Puffs.Puff
                {
                    At = e.At.position + new Vector3(aside.x, 0.05f, aside.y), Push = Vector3.up * 0.35f, Drag = 0.8f, Rise = 0.5f, Wind = 0.6f, Radius = 0.08f, Grown = Random.Range(0.35f, 0.6f), Seconds = Random.Range(2f, 3.4f),
                    Colour = new Color(0.36f, 0.35f, 0.34f, 0.3f * left)
                });
            }
        }

        // ------------------------------------------------------------------ smaller things that go off

        /// <summary>One bang of a cracker: a white blink, sparks and a puff of grey smoke.</summary>
        internal void Crack(Vector3 at)
        {
            if ((at - Eye).sqrMagnitude > 90f * 90f) return;
            Lights.Burst(at + Vector3.up * 0.4f, Spark, 5f, 9f, 0.09f);
            Sparks.Throw(at, Vector3.up * 0.7f, 5 + Level * 3, 5.5f, 0.55f, 0.008f);
            Puffs.Release(new Puffs.Puff
            {
                At = at, Push = new Vector3(Random.Range(-0.6f, 0.6f), 0.7f, Random.Range(-0.6f, 0.6f)), Drag = 2f, Rise = 0.25f, Wind = 0.6f, Radius = 0.07f, Grown = Random.Range(0.35f, 0.55f), Seconds = Random.Range(1.3f, 2.2f),
                Colour = new Color(0.74f, 0.74f, 0.73f, 0.5f), Glow = FireMaterials.Warm * 2.5f, GlowSeconds = 0.12f
            });
        }

        /// <summary>
        /// Where lightning strikes: a blink of blue-white light, sparks, and on <paramref name="open"/> ground a burnt spot that
        /// smokes for a while and the earth it threw up.
        /// </summary>
        internal void Struck(Vector3 at, bool open)
        {
            if ((at - Eye).sqrMagnitude > 400f * 400f) return;
            Lights.Burst(at + Vector3.up * 5f, ArcLight, 90f, 70f, 0.24f);
            Lights.Burst(at + Vector3.up * 1.2f, ArcLight, 26f, 22f, 0.45f);
            if ((at - Eye).sqrMagnitude > 140f * 140f) return;
            Sparks.Throw(at + Vector3.up * 0.1f, Vector3.up * 0.6f, 16 + Level * 8, 9f, 1.1f, 0.013f, true);
            for (int i = 0; i < 6; i++)
            {
                Vector2 aside = Random.insideUnitCircle;
                Puffs.Release(new Puffs.Puff
                {
                    At = at + new Vector3(aside.x * 0.2f, 0.15f, aside.y * 0.2f), Push = new Vector3(aside.x * 2.4f, Random.Range(0.8f, 2.6f), aside.y * 2.4f), Drag = 2f, Rise = 0.3f, Wind = 0.8f, Radius = 0.15f,
                    Grown = Random.Range(0.7f, 1.2f), Seconds = Random.Range(1.8f, 3.4f), Colour = new Color(0.6f, 0.58f, 0.56f, 0.5f), Glow = ArcLight * 2f, GlowSeconds = 0.2f
                });
            }
            if (!open) return;
            Clods.Throw(at, Ground.Dirt, 4 + Level * 2, 7f);
            Scorches.Burn(at, 1.2f, Ground.Dirt, true, 0.35f, 1f, 1.8f);
            Smoulder(at, 0.2f, 14f);
        }

        /// <summary>Seconds between two puffs of a jet of powder, so close that they make one.</summary>
        internal static float PowderEvery => Level == 0 ? 0.02f : Level == 1 ? 0.012f : 0.008f;

        /// <summary>
        /// The powder of a fire extinguisher at one moment of its burst, <paramref name="done"/> from 0 to 1 of it and
        /// <paramref name="late"/> seconds ago.
        /// </summary>
        internal void Powder(Vector3 nozzle, Vector3 way, float done, float late)
        {
            const float drag = 2.3f;
            float push = Random.Range(8.5f, 11.5f) * Mathf.Lerp(1f, 0.6f, done * done);
            Vector3 to = (way + Random.insideUnitSphere * 0.11f).normalized;
            float room = Free(nozzle, to, push / drag);
            Puffs.Release(new Puffs.Puff
            {
                At = nozzle, Push = to * (push * Mathf.Max(room, 0.08f)), Drag = drag, Rise = Random.Range(-0.24f, -0.06f), Wind = 0.35f, Late = late, Radius = 0.07f, Grown = Random.Range(0.85f, 1.45f) * Mathf.Lerp(0.6f, 1f, room), Seconds = Random.Range(2.2f, 4.2f),
                Colour = new Color(0.93f, 0.93f, 0.9f, 0.55f)
            });
        }
    }
}
