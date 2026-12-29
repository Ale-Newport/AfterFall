using Afterfall.Domain.Audio;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// What a blast tears out of the ground, or a shovel lifts: clods of earth, chips of stone, splinters of wood. They fly in arcs,
    /// bounce once off what they hit, lie for a while and are gone. A fixed number of pieces, without colliders.
    /// </summary>
    internal sealed class Clods
    {
        internal const int Most = 40;
        private const float Pull = 9.8f, Lies = 22f, Goes = 1.5f, ShovelLies = 4f;

        private struct Piece
        {
            public Transform At;
            public MeshFilter Shape;
            public MeshRenderer Renderer;
            public Vector3 Speed, Turn;
            public float Size, Rested, Lies;
            public bool Used, Flying, Bounced;
        }

        private readonly Piece[] _pieces = new Piece[Most];
        private readonly Mesh _sliver = MeshFactory.Lathe("sliver", new[] { new Vector2(0.14f, -0.5f), new Vector2(0.42f, -0.36f), new Vector2(0.5f, 0.05f), new Vector2(0f, 0.5f) }, 4, false);
        private int _next;

        /// <summary>Pieces that fly, and all that can be seen.</summary>
        internal int Flying { get; private set; }

        internal int Shown { get; private set; }

        internal Clods(Transform parent)
        {
            for (int i = 0; i < Most; i++)
            {
                var go = new GameObject("Clod " + i);
                go.transform.SetParent(parent, false);
                _pieces[i].At = go.transform;
                _pieces[i].Shape = go.AddComponent<MeshFilter>();
                _pieces[i].Renderer = go.AddComponent<MeshRenderer>();
                _pieces[i].Renderer.enabled = false;
            }
        }

        private static Material Of(Ground under)
        {
            switch (under)
            {
                case Ground.Asphalt: return MaterialLibrary.Surface(Art.Surface.Asphalt, new Color(0.34f, 0.34f, 0.35f), objectSpace: true);
                case Ground.Concrete:
                case Ground.Tile:
                case Ground.Gravel: return MaterialLibrary.Surface(Art.Surface.Concrete, new Color(0.6f, 0.58f, 0.55f), objectSpace: true);
                case Ground.Wood: return MaterialLibrary.Surface(Art.Surface.Wood, new Color(0.62f, 0.48f, 0.34f), objectSpace: true);
                case Ground.Metal: return MaterialLibrary.Surface(Art.Surface.Rust, new Color(0.4f, 0.35f, 0.32f), objectSpace: true);
                case Ground.Sand: return MaterialLibrary.Surface(Art.Surface.Soil, new Color(0.72f, 0.62f, 0.45f), objectSpace: true);
                default: return MaterialLibrary.Surface(Art.Surface.Soil, new Color(0.4f, 0.31f, 0.23f), objectSpace: true);
            }
        }

        /// <summary><paramref name="count"/> pieces out of the ground at a point, up to about <paramref name="speed"/> metres a second.</summary>
        internal void Throw(Vector3 at, Ground under, int count, float speed)
        {
            if (under == Ground.Water) return;
            Material material = Of(under);
            // Now and then a long thin one: roots in the earth, splinters in a floor. Stone and metal have none.
            float slivers = under == Ground.Wood ? 0.85f : under == Ground.Grass || under == Ground.Mud || under == Ground.Dirt ? 0.12f : 0f;
            for (int n = 0; n < count; n++)
            {
                float a = Random.value * Mathf.PI * 2f, steep = Random.Range(0.45f, 1.35f), fast = speed * Random.Range(0.35f, 1f);
                Vector3 way = new Vector3(Mathf.Cos(a) * Mathf.Cos(steep), Mathf.Sin(steep), Mathf.Sin(a) * Mathf.Cos(steep)) * fast;
                Loose(at + new Vector3(Mathf.Cos(a), 0.5f, Mathf.Sin(a)) * Random.Range(0.1f, 0.35f), way, Mathf.Lerp(0.035f, 0.17f, Random.value * Random.value), material, n, Random.value < slivers, Lies);
            }
        }

        /// <summary>A shovelful tossed <paramref name="way"/> (metres a second): <paramref name="count"/> crumbs close together, which are soon gone again.</summary>
        internal void Toss(Vector3 at, Ground under, int count, Vector3 way)
        {
            Material material = Of(under);
            for (int n = 0; n < count; n++)
                Loose(at + Random.insideUnitSphere * 0.07f, way * Random.Range(0.7f, 1.1f) + Random.insideUnitSphere * 0.45f, Random.Range(0.035f, 0.085f), material, n, false, ShovelLies);
        }

        private void Loose(Vector3 at, Vector3 way, float size, Material material, int n, bool splinter, float lies)
        {
            ref Piece p = ref _pieces[_next];
            _next = (_next + 1) % Most;
            p.Speed = way;
            p.Turn = Random.onUnitSphere * Random.Range(200f, 900f);
            p.Size = size;
            p.Lies = lies;
            p.Shape.sharedMesh = splinter ? _sliver : MeshFactory.Rock(420 + n % 6, 0.34f, 0.75f);
            p.At.localScale = Of(p.Size, splinter);
            p.At.SetPositionAndRotation(at, Random.rotationUniform);
            p.Renderer.sharedMaterial = material;
            p.Renderer.enabled = true;
            p.Used = p.Flying = true;
            p.Bounced = false;
        }

        private static Vector3 Of(float size, bool splinter) => splinter ? new Vector3(size * 0.3f, size * 2.4f, size * 0.16f) : Vector3.one * size;

        internal void Update(float dt)
        {
            Flying = Shown = 0;
            for (int i = 0; i < Most; i++)
            {
                ref Piece p = ref _pieces[i];
                if (!p.Used) continue;
                Shown++;
                if (!p.Flying)
                {
                    float over = Time.time - p.Rested - p.Lies;
                    if (over <= 0f) continue;
                    // It sinks into the ground it lies on.
                    p.At.position += Vector3.down * (p.Size * dt / Goes);
                    if (over < Goes) continue;
                    p.Used = false;
                    p.Renderer.enabled = false;
                    continue;
                }
                Flying++;
                Vector3 from = p.At.position;
                p.Speed += Vector3.down * (Pull * dt);
                Vector3 step = p.Speed * dt;
                float length = step.magnitude;
                p.At.rotation = Quaternion.Euler(p.Turn * dt) * p.At.rotation;
                if (length < 1e-5f || !Physics.Raycast(from, step / length, out RaycastHit hit, length + p.Size * 0.3f, Layers.SolidMask, QueryTriggerInteraction.Ignore))
                {
                    p.At.position = from + step;
                    if (from.y < -200f) p.Used = p.Renderer.enabled = false;
                    continue;
                }
                p.At.position = hit.point + hit.normal * (p.Size * 0.22f);
                if (hit.normal.y > 0.55f && (p.Bounced || p.Speed.sqrMagnitude < 4f))
                {
                    p.Flying = false;
                    p.Rested = Time.time;
                    continue;
                }
                p.Speed = Vector3.Reflect(p.Speed, hit.normal) * (hit.normal.y > 0.55f ? 0.3f : 0.2f);
                p.Turn *= 0.5f;
                if (hit.normal.y > 0.55f) p.Bounced = true;
            }
        }
    }
}
