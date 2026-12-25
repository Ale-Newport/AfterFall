using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>How much blood is shown.</summary>
    public enum Gore
    {
        Full,
        Reduced,
        Off
    }

    /// <summary>
    /// Blood of blows and shots: drops that fly off and fall, splats on the ground and walls behind the body, and a pool that
    /// spreads under one that stays down. All of it is two meshes with one material, filled again and again: the oldest splat
    /// makes room for the newest. It dries dark, rain washes it off, and it is not saved. The object hangs under the world, so
    /// it moves with the floating origin.
    /// </summary>
    public sealed class BloodEffects : MonoBehaviour
    {
        private const int Splats = 128, Drops = 96;
        private const int Rim = 14, Specks = 3, SplatVertices = 1 + Rim + Specks * 4, SplatIndices = (Rim + Specks * 2) * 3;
        private const int DropVertices = 6, DropIndices = 24;

        /// <summary>Metres off the surface, seconds to dry, seconds a pool takes to spread, seconds heavy rain takes to wash a splat off.</summary>
        private const float Lift = 0.012f, DrySeconds = 150f, SpreadSeconds = 6f, WashSeconds = 70f;

        /// <summary>Beyond this many metres nobody looks at a splat; it makes room.</summary>
        private const float Reach = 120f, SeenFrom = 70f;

        private const float Gravity = 9.8f, Step = 0.25f;

        // Linear colours: wet and dry.
        private static readonly Color Wet = new Color(0.17f, 0.006f, 0.005f, 1f), Dry = new Color(0.045f, 0.009f, 0.006f, 1f);

        private struct Splat
        {
            public bool Used, Open, Pool;
            public Vector3 At, Normal, Along;
            public float Size, Grown, Age, Left;
            public uint Shape;
        }

        private struct Drop
        {
            public Vector3 At, Velocity;
            public float Size, Floor, Left;
            public bool Stains;
        }

        private GameController _gc;
        private Mesh _splatMesh, _dropMesh;
        private GameObject _splatObject, _dropObject;
        private readonly Splat[] _splats = new Splat[Splats];
        private readonly Vector3[] _splatAt = new Vector3[Splats * SplatVertices], _splatNormals = new Vector3[Splats * SplatVertices];
        private readonly Color[] _splatColours = new Color[Splats * SplatVertices];
        private readonly Drop[] _drops = new Drop[Drops];
        private readonly Vector3[] _dropAt = new Vector3[Drops * DropVertices], _dropNormals = new Vector3[Drops * DropVertices];
        private int _next, _used, _flying, _nextDrop, _check;
        private float _stepAt;
        private bool _stale;

        /// <summary>Splats and pools on show, and drops in the air (the tour checks them).</summary>
        public int SplatsShown => _used;

        public int DropsFlying => _flying;

        public static BloodEffects Create(GameController gc)
        {
            var go = new GameObject("Blood");
            go.transform.SetParent(gc.WorldRoot, false);
            var b = go.AddComponent<BloodEffects>();
            b._gc = gc;
            b.Build();
            return b;
        }

        private void Build()
        {
            Material wet = MaterialLibrary.Lit(Color.white, 0.72f);
            var indices = new int[Splats * SplatIndices];
            int n = 0;
            for (int s = 0; s < Splats; s++)
            {
                int v = s * SplatVertices;
                for (int i = 0; i < Rim; i++)
                {
                    indices[n++] = v;
                    indices[n++] = v + 1 + i;
                    indices[n++] = v + 1 + (i + 1) % Rim;
                }
                for (int k = 0; k < Specks; k++)
                {
                    int q = v + 1 + Rim + k * 4;
                    indices[n++] = q;
                    indices[n++] = q + 1;
                    indices[n++] = q + 2;
                    indices[n++] = q;
                    indices[n++] = q + 2;
                    indices[n++] = q + 3;
                }
            }
            _splatMesh = Dynamic("Blood splats", _splatAt, _splatNormals, _splatColours, indices);
            _splatObject = Part("Splats", _splatMesh, wet);

            // Eight faces of a small stretched octahedron.
            int[] faces = { 2, 0, 4, 1, 2, 4, 3, 1, 4, 0, 3, 4, 0, 2, 5, 2, 1, 5, 1, 3, 5, 3, 0, 5 };
            var dropIndices = new int[Drops * DropIndices];
            for (int d = 0; d < Drops; d++)
                for (int i = 0; i < DropIndices; i++) dropIndices[d * DropIndices + i] = d * DropVertices + faces[i];
            var red = new Color[_dropAt.Length];
            for (int i = 0; i < red.Length; i++) red[i] = Wet * 1.3f;
            _dropMesh = Dynamic("Blood drops", _dropAt, _dropNormals, red, dropIndices);
            _dropObject = Part("Drops", _dropMesh, wet);
        }

        private static Mesh Dynamic(string name, Vector3[] at, Vector3[] normals, Color[] colours, int[] indices)
        {
            var m = new Mesh { name = name };
            m.MarkDynamic();
            m.SetVertices(at);
            m.SetNormals(normals);
            m.SetColors(colours);
            m.SetIndices(indices, MeshTopology.Triangles, 0, false);
            return m;
        }

        private GameObject Part(string name, Mesh mesh, Material material)
        {
            GameObject go = Shapes.Mesh(transform, name, mesh, material, Vector3.zero, null, false);
            go.SetActive(false);
            return go;
        }

        private void OnDestroy()
        {
            Destroy(_splatMesh);
            Destroy(_dropMesh);
        }

        // ------------------------------------------------------------------ making it

        /// <summary>
        /// A wound at <paramref name="at"/> struck along <paramref name="direction"/>: drops fly on that way, and what lies behind
        /// is stained. <paramref name="strength"/> 0.3 is a graze, 1 a deep cut or a bullet.
        /// </summary>
        public void Hit(Vector3 at, Vector3 direction, float strength)
        {
            Gore gore = _gc.Settings.Gore;
            if (gore == Gore.Off)
            {
                WorldEffects.Impact(at, _gc.CameraRig.ViewTransform.position, 0.05f);
                return;
            }
            if (strength <= 0f || (at - _gc.CameraRig.ViewTransform.position).sqrMagnitude > SeenFrom * SeenFrom) return;
            if (gore == Gore.Reduced) strength *= 0.4f;
            Settle();
            Vector3 way = direction.sqrMagnitude > 1e-4f ? direction.normalized : Vector3.up;
            Vector3 flat = new Vector3(way.x, 0f, way.z);
            Vector3 behind = at + flat * Random.Range(0.35f, 0.9f);
            bool ground = Physics.Raycast(behind + Vector3.up * 0.2f, Vector3.down, out RaycastHit floor, 4f, Layers.SolidMask, QueryTriggerInteraction.Ignore);
            float floorAt = ground ? floor.point.y : at.y - 2f;

            int count = Mathf.RoundToInt(Mathf.Lerp(3f, 18f, Mathf.Clamp01(strength)));
            for (int i = 0; i < count; i++)
            {
                ref Drop d = ref _drops[_nextDrop];
                _nextDrop = (_nextDrop + 1) % Drops;
                if (d.Left <= 0f) _flying++;
                d.At = transform.InverseTransformPoint(at + Random.insideUnitSphere * 0.06f);
                d.Velocity = way * Random.Range(0.6f, 3.6f) + Vector3.up * Random.Range(-0.2f, 2.2f) + Random.insideUnitSphere * 1.1f;
                d.Size = Random.Range(0.006f, 0.016f) * Mathf.Lerp(0.8f, 1.3f, strength);
                d.Floor = transform.InverseTransformPoint(new Vector3(0f, floorAt, 0f)).y;
                d.Left = 1.4f;
                d.Stains = ground && i % 4 == 0;
            }
            if (ground) Stain(floor, flat, Random.Range(0.09f, 0.2f) * Mathf.Lerp(0.7f, 1.5f, strength), false);
            if (Physics.Raycast(at, way, out RaycastHit wall, 2.5f, Layers.SolidMask, QueryTriggerInteraction.Ignore) && Mathf.Abs(wall.normal.y) < 0.6f)
                Stain(wall, Vector3.down, Random.Range(0.12f, 0.24f) * Mathf.Lerp(0.7f, 1.5f, strength) * Mathf.Lerp(1f, 0.6f, wall.distance / 2.5f), false);
        }

        /// <summary>A pool that spreads under a body lying at <paramref name="at"/>.</summary>
        public void Pool(Vector3 at)
        {
            Gore gore = _gc.Settings.Gore;
            if (gore == Gore.Off || (at - _gc.CameraRig.ViewTransform.position).sqrMagnitude > SeenFrom * SeenFrom) return;
            if (!Physics.Raycast(at + Vector3.up * 0.5f, Vector3.down, out RaycastHit floor, 2.5f, Layers.SolidMask, QueryTriggerInteraction.Ignore)) return;
            Settle();
            Stain(floor, Random.onUnitSphere, gore == Gore.Full ? Random.Range(0.4f, 0.5f) : 0.2f, true);
        }

        /// <summary>With nothing on show the object comes to where the fight is: far from the world's own origin a splat has no millimetres.</summary>
        private void Settle()
        {
            if (_used == 0 && _flying == 0) transform.position = Vector3.zero;
        }

        /// <summary>Only what stays where it is takes a stain: not a car, a door or a crate that moves.</summary>
        private static bool Takes(Collider c)
        {
            int layer = c.gameObject.layer;
            return (layer == Layers.Terrain || layer == Layers.Structure || layer == Layers.Prop || layer == 0) && c.attachedRigidbody == null;
        }

        private void Stain(RaycastHit on, Vector3 along, float size, bool pool)
        {
            if (!Takes(on.collider)) return;
            ref Splat s = ref _splats[_next];
            _next = (_next + 1) % Splats;
            if (!s.Used) _used++;
            s.Used = true;
            s.Pool = pool;
            s.At = transform.InverseTransformPoint(on.point);
            s.Normal = on.normal;
            Vector3 lies = Vector3.ProjectOnPlane(along, on.normal);
            s.Along = lies.sqrMagnitude > 1e-4f ? lies.normalized : Vector3.Cross(on.normal, Mathf.Abs(on.normal.x) < 0.8f ? Vector3.right : Vector3.forward).normalized;
            s.Size = size;
            s.Grown = pool ? 0.3f : 1f;
            s.Age = 0f;
            s.Left = 1f;
            s.Shape = (uint)Random.Range(1, int.MaxValue);
            s.Open = !Physics.Raycast(on.point + on.normal * 0.1f, Vector3.up, 30f, Layers.SolidMask, QueryTriggerInteraction.Ignore);
            WriteSplat(_next == 0 ? Splats - 1 : _next - 1);
            _stale = true;
        }

        // ------------------------------------------------------------------ keeping it

        private void Update()
        {
            if (_gc == null || _gc.Session == null) return;
            if (_gc.Settings.Gore == Gore.Off && _used > 0) WipeAll();
            if (_flying > 0) MoveDrops(Mathf.Min(Time.deltaTime, 0.05f));
            if (_used > 0)
            {
                CheckOne();
                if (Time.time >= _stepAt)
                {
                    _stepAt = Time.time + Step;
                    AgeSplats(Step);
                }
            }
            if (!_stale) return;
            _stale = false;
            _splatMesh.SetVertices(_splatAt);
            _splatMesh.SetNormals(_splatNormals);
            _splatMesh.SetColors(_splatColours);
            _splatMesh.RecalculateBounds();
            _splatObject.SetActive(_used > 0);
        }

        /// <summary>One splat a frame: gone when the player has gone far, or when the wall, floor or door it was on has.</summary>
        private void CheckOne()
        {
            _check = (_check + 1) % Splats;
            ref Splat s = ref _splats[_check];
            if (!s.Used) return;
            Vector3 at = transform.TransformPoint(s.At);
            if ((at - _gc.Player.transform.position).sqrMagnitude < Reach * Reach &&
                Physics.Raycast(at + s.Normal * 0.15f, -s.Normal, 0.3f, Layers.SolidMask, QueryTriggerInteraction.Ignore)) return;
            Remove(_check);
        }

        /// <summary>Turned off in the settings: what is there goes at once.</summary>
        private void WipeAll()
        {
            for (int i = 0; i < Splats; i++)
                if (_splats[i].Used) Remove(i);
        }

        private void Remove(int i)
        {
            _splats[i].Used = false;
            _used--;
            int v = i * SplatVertices;
            for (int k = 0; k < SplatVertices; k++) _splatAt[v + k] = Vector3.zero;
            _stale = true;
        }

        private void AgeSplats(float dt)
        {
            float rain = _gc.Session.WeatherNow.Rain;
            for (int i = 0; i < Splats; i++)
            {
                ref Splat s = ref _splats[i];
                if (!s.Used) continue;
                bool changed = false;
                if (s.Pool && s.Grown < 1f)
                {
                    s.Grown = Mathf.Min(1f, s.Grown + 0.7f * dt / SpreadSeconds);
                    changed = true;
                }
                if (s.Age < DrySeconds)
                {
                    // Every few steps is often enough to see it darken.
                    float before = s.Age;
                    s.Age += dt;
                    changed |= Mathf.FloorToInt(before / 5f) != Mathf.FloorToInt(s.Age / 5f);
                }
                if (s.Open && rain > 0.05f)
                {
                    s.Left -= rain * dt / WashSeconds;
                    if (s.Left <= 0.1f)
                    {
                        Remove(i);
                        continue;
                    }
                    changed = true;
                }
                if (!changed) continue;
                WriteSplat(i);
                _stale = true;
            }
        }

        /// <summary>The corners of one splat: a wobbly blob with a few long fingers, thicker in the middle, and specks thrown past it.</summary>
        private void WriteSplat(int index)
        {
            ref Splat s = ref _splats[index];
            uint seed = s.Shape;
            float Roll()
            {
                seed ^= seed << 13;
                seed ^= seed >> 17;
                seed ^= seed << 5;
                return (seed & 0xffff) / 65535f;
            }

            Vector3 across = Vector3.Cross(s.Normal, s.Along);
            float size = s.Size * s.Grown * Mathf.Sqrt(s.Left);
            Color colour = Color.Lerp(Wet, Dry, Mathf.Sqrt(Mathf.Clamp01(s.Age / DrySeconds)));
            // Washed out it goes pale before it goes.
            colour = Color.Lerp(new Color(0.12f, 0.06f, 0.05f, 1f), colour, Mathf.Clamp01(s.Left * 1.6f));
            int v = index * SplatVertices;
            Vector3 flat = s.At + s.Normal * Lift;
            Put(v, flat + s.Normal * (s.Pool ? 0.006f : 0.004f), s.Normal, colour);
            for (int i = 0; i < Rim; i++)
            {
                float a = (i + Roll() * 0.6f) * Mathf.PI * 2f / Rim, r = 0.75f + 0.3f * Roll();
                bool finger = !s.Pool && Roll() > 0.72f;
                Vector3 d = s.Along * Mathf.Cos(a) + across * Mathf.Sin(a);
                // Fingers run the way the blood flew.
                if (finger) r += 0.5f + 0.7f * Mathf.Max(0f, Mathf.Cos(a));
                Put(v + 1 + i, flat + d * (size * r), (s.Normal + d * 0.35f).normalized, colour);
            }
            for (int k = 0; k < Specks; k++)
            {
                float a = (Roll() - 0.5f) * 1.8f, far = 1.4f + Roll() * 1.4f, w = s.Pool ? 0f : (0.07f + 0.1f * Roll()) * size;
                Vector3 c = flat + (s.Along * Mathf.Cos(a) + across * Mathf.Sin(a)) * (size * far);
                int q = v + 1 + Rim + k * 4;
                Put(q, c + s.Along * (w * 1.6f), s.Normal, colour);
                Put(q + 1, c + across * w, s.Normal, colour);
                Put(q + 2, c - s.Along * (w * 1.6f), s.Normal, colour);
                Put(q + 3, c - across * w, s.Normal, colour);
            }
        }

        private void Put(int i, Vector3 at, Vector3 normal, Color colour)
        {
            _splatAt[i] = at;
            _splatNormals[i] = normal;
            _splatColours[i] = colour;
        }

        private void MoveDrops(float dt)
        {
            for (int i = 0; i < Drops; i++)
            {
                ref Drop d = ref _drops[i];
                if (d.Left <= 0f) continue;
                d.Left -= dt;
                d.Velocity.y -= Gravity * dt;
                d.At += d.Velocity * dt;
                int v = i * DropVertices;
                if (d.Left <= 0f || d.At.y <= d.Floor)
                {
                    if (d.Stains && d.Left > 0f && Physics.Raycast(transform.TransformPoint(d.At) + Vector3.up * 0.3f, Vector3.down, out RaycastHit floor, 0.8f, Layers.SolidMask, QueryTriggerInteraction.Ignore))
                        Stain(floor, d.Velocity, d.Size * Random.Range(1.6f, 3f), false);
                    d.Left = 0f;
                    _flying--;
                    for (int k = 0; k < DropVertices; k++) _dropAt[v + k] = Vector3.zero;
                    continue;
                }
                // Stretched along its way.
                Vector3 along = d.Velocity.normalized, side = Vector3.Cross(along, Mathf.Abs(along.y) < 0.9f ? Vector3.up : Vector3.right).normalized, up = Vector3.Cross(side, along);
                Corner(v, d.At, side, d.Size);
                Corner(v + 1, d.At, -side, d.Size);
                Corner(v + 2, d.At, up, d.Size);
                Corner(v + 3, d.At, -up, d.Size);
                Corner(v + 4, d.At, along, d.Size * 2.2f);
                Corner(v + 5, d.At, -along, d.Size * 3f);
            }
            _dropMesh.SetVertices(_dropAt);
            _dropMesh.SetNormals(_dropNormals);
            _dropMesh.RecalculateBounds();
            _dropObject.SetActive(_flying > 0);
        }

        private void Corner(int i, Vector3 at, Vector3 outward, float r)
        {
            _dropAt[i] = at + outward * r;
            _dropNormals[i] = outward;
        }
    }
}
