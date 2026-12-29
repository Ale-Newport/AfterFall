using Afterfall.Domain.Audio;
using UnityEngine;
using UnityEngine.Rendering;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Burnt ground: where a blast went off or fuel burnt. Grass and earth are charred, with ash on them and torn up by a blast; a
    /// street or a floor only gets sooty. As with blood and tyre marks only so many stay, the oldest making
    /// room; one goes with the place it lies on, and none is kept far from the survivor.
    /// </summary>
    internal sealed class Scorches
    {
        internal const int Most = 24;
        private const float KeptTo = 140f;

        private static readonly int BurnId = Shader.PropertyToID("_Burn"), KindId = Shader.PropertyToID("_Kind");

        private struct Mark
        {
            public Transform At;
            public MeshRenderer Renderer;
            public Collider On;
            public float Strength, Heat, Cools, Rays, Seed, Embers, Soft, Torn;
            public bool Used, Shown;
        }

        private readonly Mark[] _marks = new Mark[Most];
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly Material _material;
        private int _next, _look;
        private bool _depth = true;

        /// <summary>Marks on show now.</summary>
        internal int Shown { get; private set; }

        internal Scorches(Transform parent)
        {
            _material = FireMaterials.Load("Scorch");
            Mesh box = MeshFactory.Box(Vector3.one);
            for (int i = 0; i < Most; i++)
            {
                var go = new GameObject("Scorch " + i);
                go.transform.SetParent(parent, false);
                _marks[i].At = go.transform;
                _marks[i].Renderer = Puffs.Draw(go, box, _material);
            }
        }

        internal void Dispose() => Object.Destroy(_material);

        /// <summary>
        /// Burns the ground <paramref name="at"/> a place. <paramref name="torn"/>: by a blast, which digs itself in, and not by fuel;
        /// <paramref name="rays"/>: how far it is thrown out in rays; <paramref name="heat"/> is how brightly it glows at first and
        /// <paramref name="cools"/> for how many seconds. Nothing in the air is burnt.
        /// </summary>
        internal int Burn(Vector3 at, float radius, Ground under, bool torn, float rays, float heat, float cools)
        {
            if (!Physics.Raycast(at + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 1.6f, Layers.SolidMask, QueryTriggerInteraction.Ignore)) return -1;
            int i = Same(hit.point, radius);
            bool again = i >= 0;
            if (!again)
            {
                i = _next;
                _next = (_next + 1) % Most;
            }
            ref Mark m = ref _marks[i];
            if (again && m.At.localScale.x >= radius * 1.6f)
            {
                // Fuel has burnt there: a blast still tears it up.
                if (torn && m.Torn <= 0f)
                {
                    m.Torn = 1f;
                    m.Rays = rays;
                }
                m.Heat = Mathf.Max(m.Heat, heat);
                m.Cools = Mathf.Max(m.Cools, cools);
                return i;
            }
            m.On = hit.collider;
            m.At.SetPositionAndRotation(hit.point, Quaternion.FromToRotation(Vector3.up, hit.normal));
            m.At.localScale = new Vector3(radius * 2f, Mathf.Max(0.6f, radius * 0.5f), radius * 2f);
            if (!again) m.Strength = 0f;
            m.Heat = heat;
            m.Cools = Mathf.Max(0.1f, cools);
            m.Rays = rays;
            m.Embers = Embers(under);
            m.Soft = Soft(under);
            m.Torn = torn ? 1f : 0f;
            m.Seed = Mathf.Repeat(hit.point.x * 0.73f + hit.point.z * 1.31f + Conversions.Origin.x, 17f);
            m.Used = m.Shown = true;
            m.Renderer.enabled = true;
            Write(ref m);
            return i;
        }

        /// <summary>How much is left glowing in burnt ground: on a street, on tiles or on metal there is little that could.</summary>
        private static float Embers(Ground under) => under >= Ground.Asphalt && under != Ground.Wood ? 0.3f : 1f;

        /// <summary>How far the ground itself chars and can be torn up, and does not only get sooty.</summary>
        private static float Soft(Ground under)
        {
            switch (under)
            {
                case Ground.Sand:
                case Ground.Gravel: return 0.6f;
                case Ground.Wood: return 0.25f;
                default: return under >= Ground.Asphalt ? 0f : 1f;
            }
        }

        // What burns twice in one place is not twice as black: the mark there serves again.
        private int Same(Vector3 at, float radius)
        {
            for (int i = 0; i < Most; i++)
                if (_marks[i].Used && (_marks[i].At.position - at).sqrMagnitude < radius * radius * 0.2f) return i;
            return -1;
        }

        /// <summary>Keeps a mark hot while a fire burns on it.</summary>
        internal void Heat(int mark, float heat)
        {
            if (mark >= 0 && _marks[mark].Used) _marks[mark].Heat = Mathf.Max(_marks[mark].Heat, heat);
        }

        private void Write(ref Mark m)
        {
            _block.SetVector(BurnId, new Vector4(m.Strength, m.Heat * m.Embers, m.Rays, m.Seed));
            _block.SetVector(KindId, new Vector4(m.Soft, m.Torn));
            m.Renderer.SetPropertyBlock(_block);
        }

        /// <summary>
        /// Whether there still is something under a mark. A storey is made again whole when a window or a piece of furniture
        /// changes: its floor is another object then, in the same place, and as burnt as before.
        /// </summary>
        private static bool Lies(ref Mark m)
        {
            if (m.On != null && m.On.enabled && m.On.gameObject.activeInHierarchy) return true;
            if (!Physics.Raycast(m.At.position + m.At.up * 0.15f, -m.At.up, out RaycastHit hit, 0.3f, Layers.SolidMask, QueryTriggerInteraction.Ignore)) return false;
            m.On = hit.collider;
            return true;
        }

        internal void Update(Vector3 eye, float dt)
        {
            bool depth = FireMaterials.HasDepth;
            if (depth != _depth)
            {
                _depth = depth;
                _material.SetFloat("_DepthTest", (float)(depth ? CompareFunction.Always : CompareFunction.LessEqual));
            }
            // One a frame is looked at: is what it lies on still there, and near enough?
            _look = (_look + 1) % Most;
            ref Mark seen = ref _marks[_look];
            if (seen.Used && (!Lies(ref seen) || (seen.At.position - eye).sqrMagnitude > KeptTo * KeptTo))
            {
                seen.Used = false;
                seen.Renderer.enabled = false;
            }
            Shown = 0;
            for (int i = 0; i < Most; i++)
            {
                ref Mark m = ref _marks[i];
                if (!m.Used) continue;
                Shown++;
                if (m.Strength >= 1f && m.Heat <= 0f) continue;
                m.Strength = Mathf.MoveTowards(m.Strength, 1f, dt * 4f);
                m.Heat = Mathf.Max(0f, m.Heat - dt / m.Cools);
                Write(ref m);
            }
        }
    }
}
