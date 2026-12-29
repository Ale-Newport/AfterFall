using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Afterfall.Presentation.Art;
using UnityEngine;
using UnityEngine.Rendering;
#if AFTERFALL_URP
using UnityEngine.Rendering.Universal;
#endif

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
    /// Blood of blows and shots: drops that fly off and fall, a splash on the ground and on a wall behind the body, and a pool
    /// that spreads under one that stays down. All of it is one mesh with one material (the Blood shader lays it over whatever
    /// is drawn there), filled again and again: the oldest splash makes room for the newest, and blood that falls where there
    /// is some already feeds that instead of lying on top. It browns as it dries, rain washes it off, and it is not saved. The
    /// object hangs under the world, so it moves with the floating origin.
    /// </summary>
    public sealed class BloodEffects : MonoBehaviour
    {
        private const int Stains = 128, Drops = 160, BoxIndices = 36, DropIndices = 6;
        private const int FirstDrop = Stains * 8, Vertices = FirstDrop + Drops * 4;

        /// <summary>Seconds to dry, seconds a pool takes to spread, seconds heavy rain takes to wash a stain off.</summary>
        private const float DrySeconds = 170f, SpreadSeconds = 16f, WashSeconds = 70f;

        /// <summary>
        /// Metres: a splash (its cell of the sheet, of which it fills four fifths), a pool likewise, how near two splashes are
        /// one, and how far a pool swallows what falls beside it.
        /// </summary>
        private const float SplashMin = 0.15f, SplashMax = 0.42f, PoolCell = 1.16f, Together = 0.16f, Crowd = 0.5f;

        /// <summary>No more stains than this within the distance above; the rest feeds them.</summary>
        private const int CrowdLimit = 4;

        /// <summary>Beyond this many metres nobody looks at a stain; it makes room.</summary>
        private const float Reach = 120f, SeenFrom = 70f;

        private const float Gravity = 9.8f, Step = 0.25f;

        private struct Stain
        {
            public bool Used, Open, Pool;
            public Vector3 At, Normal, Along;
            /// <summary>
            /// Half the cell in metres, along and across; how far over its surface it colors what is there (<see cref="StainReach"/>); how
            /// far spread (a pool), seconds old, share not washed off.
            /// </summary>
            public float Length, Width, Over, Grown, Age, Left;
            public int Cell;
        }

        private struct Drop
        {
            public Vector3 At, Velocity;
            public float Size, Floor, Left;
            public bool Stains;
        }

        /// <summary>One corner, as the shader reads it (see AfterfallBlood.shader).</summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct Corner
        {
            public Vector3 At;
            public Vector4 Middle, Along, Normal, Kind;
        }

        private GameController _gc;
        private Mesh _mesh;
        private Material _material, _dropMaterial;
        private Texture2D _shapes;
        private Task<byte[]> _sheet;
        private GameObject _shown;
        private readonly Stain[] _stains = new Stain[Stains];
        private readonly Drop[] _drops = new Drop[Drops];
        private readonly Corner[] _corners = new Corner[Vertices];
        private int _used, _flying, _nextDrop, _check, _born;
        private readonly int[] _birth = new int[Stains];
        private float _stepAt;
        private bool _stale;

        /// <summary>The material reads the depth image (as its asset is set to).</summary>
        private bool _depth = true;

        /// <summary>Splashes and pools on show, and drops in the air (the tour checks them).</summary>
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
            var asset = Resources.Load<Material>("Materials/AfterfallBlood");
            if (asset == null)
            {
                Debug.LogError("[Afterfall] The blood material is missing.");
                enabled = false;
                return;
            }
            _material = new Material(asset) { name = "Blood" };
            // After the painted panes of windows (2999) and glass, which write no depth and would be laid over drops before them.
            _dropMaterial = new Material(asset) { name = "Blood drops", renderQueue = 3001 };
            // A hand or a shoe that lies in a pool is not painted over by it. Drops fly past anybody.
            _material.SetFloat("_People", (float)CompareFunction.NotEqual);
            FollowDepth();
            _sheet = Task.Run(BloodAtlas.Generate);

            // The six sides of a box, outsides outward; a drop is the underside alone, which is the side the shader draws.
            int[] box = { 0, 1, 3, 0, 3, 2, 4, 7, 5, 4, 6, 7, 0, 4, 5, 0, 5, 1, 2, 3, 7, 2, 7, 6, 0, 2, 6, 0, 6, 4, 1, 5, 7, 1, 7, 3 };
            for (int i = 0; i < BoxIndices; i += 3) Outward(box, i);
            int[] stains = new int[Stains * BoxIndices], drops = new int[Drops * DropIndices];
            for (int i = 0; i < stains.Length; i++) stains[i] = i / BoxIndices * 8 + box[i % BoxIndices];
            for (int i = 0; i < drops.Length; i++) drops[i] = FirstDrop + i / DropIndices * 4 + box[i % DropIndices];
            for (int v = 0; v < Vertices; v++)
            {
                int c = v < FirstDrop ? v & 7 : (v - FirstDrop) & 3;
                _corners[v].At = CornerOf(c);
            }

            _mesh = new Mesh { name = "Blood" };
            _mesh.MarkDynamic();
            _mesh.SetVertexBufferParams(Vertices, new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord2, VertexAttributeFormat.Float32, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord3, VertexAttributeFormat.Float32, 4));
            _mesh.SetVertexBufferData(_corners, 0, 0, Vertices, 0, Quiet);
            _mesh.subMeshCount = 2;
            _mesh.SetIndices(stains, MeshTopology.Triangles, 0, false);
            _mesh.SetIndices(drops, MeshTopology.Triangles, 1, false);
            _shown = Shapes.Mesh(transform, "Stains and drops", _mesh, _material, Vector3.zero, null, false);
            var r = _shown.GetComponent<MeshRenderer>();
            r.sharedMaterials = new[] { _material, _dropMaterial };
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
            _shown.SetActive(false);
        }

        private const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontResetBoneBounds;

        private static Vector3 CornerOf(int c) => new Vector3((c & 1) * 2 - 1, (c >> 1 & 1) * 2 - 1, (c >> 2) * 2 - 1);

        private static void Outward(int[] box, int i)
        {
            Vector3 a = CornerOf(box[i]), b = CornerOf(box[i + 1]), c = CornerOf(box[i + 2]);
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), a + b + c) >= 0f) return;
            (box[i + 1], box[i + 2]) = (box[i + 2], box[i + 1]);
        }

        /// <summary>
        /// Without a depth image a stain is a flat sheet and drops are hidden the usual way. The graphics quality decides that,
        /// and it can be changed during a game.
        /// </summary>
        private void FollowDepth()
        {
            bool depth = HasDepth();
            if (depth == _depth) return;
            _depth = depth;
            Follow(_material, depth);
            Follow(_dropMaterial, depth);
        }

        private static void Follow(Material m, bool depth)
        {
            m.SetFloat("_Flat", depth ? 0f : 1f);
            m.SetFloat("_DepthTest", (float)(depth ? CompareFunction.Always : CompareFunction.LessEqual));
        }

        private static bool HasDepth()
        {
#if AFTERFALL_URP
            return UniversalRenderPipeline.asset != null && UniversalRenderPipeline.asset.supportsCameraDepthTexture;
#else
            return false;
#endif
        }

        private void OnDestroy()
        {
            Destroy(_mesh);
            Destroy(_material);
            Destroy(_dropMaterial);
            Destroy(_shapes);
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
            if (strength <= 0f || _mesh == null || (at - _gc.CameraRig.ViewTransform.position).sqrMagnitude > SeenFrom * SeenFrom) return;
            if (gore == Gore.Reduced) strength *= 0.4f;
            strength = Mathf.Min(strength, 1.2f);
            Settle();
            Vector3 way = direction.sqrMagnitude > 1e-4f ? direction.normalized : Vector3.up;
            Vector3 flat = new Vector3(way.x, 0f, way.z);
            Vector3 behind = at + flat * Random.Range(0.3f, 0.8f);
            bool ground = Physics.Raycast(behind + Vector3.up * 0.2f, Vector3.down, out RaycastHit floor, 4f, Layers.SolidMask, QueryTriggerInteraction.Ignore);
            float floorAt = ground ? floor.point.y : at.y - 2f;

            int count = Mathf.RoundToInt(Mathf.Lerp(8f, 40f, Mathf.Clamp01(strength)));
            for (int i = 0; i < count; i++)
            {
                ref Drop d = ref _drops[_nextDrop];
                _nextDrop = (_nextDrop + 1) % Drops;
                if (d.Left <= 0f) _flying++;
                d.At = transform.InverseTransformPoint(at + Random.insideUnitSphere * 0.06f);
                d.Velocity = way * Random.Range(0.6f, 3.6f) + Vector3.up * Random.Range(-0.2f, 2.2f) + Random.insideUnitSphere * 1.1f;
                // Many fine ones and a few heavy.
                float big = Random.value;
                d.Size = Mathf.Lerp(0.002f, 0.0075f, big * big * big) * Mathf.Lerp(0.85f, 1.2f, strength);
                d.Floor = transform.InverseTransformPoint(new Vector3(0f, floorAt, 0f)).y;
                d.Left = 1.4f;
                d.Stains = ground && i % 8 == 0;
            }
            float size = Mathf.Lerp(SplashMin, SplashMax, Mathf.Clamp01(strength * Random.Range(0.55f, 1f)));
            if (ground) Splash(floor, flat, size, strength > 0.5f || Random.value < 0.4f ? BloodAtlas.Splash : BloodAtlas.Spray);
            if (Physics.Raycast(at, way, out RaycastHit wall, 2f, Layers.SolidMask, QueryTriggerInteraction.Ignore) && Mathf.Abs(wall.normal.y) < 0.6f)
                Splash(wall, Vector3.down, size * Mathf.Lerp(1.1f, 0.6f, wall.distance * 0.5f), wall.distance < 1.1f && strength > 0.45f ? BloodAtlas.Run : BloodAtlas.Spray);
        }

        /// <summary>
        /// A pool that spreads under a body lying at <paramref name="at"/>. False while it is too far away to be seen: only then is
        /// there any use in asking again.
        /// </summary>
        public bool Pool(Vector3 at)
        {
            Gore gore = _gc.Settings.Gore;
            if (_mesh == null || (at - _gc.CameraRig.ViewTransform.position).sqrMagnitude > SeenFrom * SeenFrom) return false;
            if (gore == Gore.Off) return true;
            if (!Physics.Raycast(at + Vector3.up * 0.5f, Vector3.down, out RaycastHit floor, 2.5f, Layers.SolidMask, QueryTriggerInteraction.Ignore) || !Takes(floor.collider)) return true;
            Settle();
            Vector3 local = transform.InverseTransformPoint(floor.point);
            float cell = gore == Gore.Full ? Random.Range(0.78f, 1f) * PoolCell : 0.45f;
            for (int i = 0; i < Stains; i++)
            {
                ref Stain p = ref _stains[i];
                if (!p.Used || !p.Pool || (p.At - local).sqrMagnitude > 0.3f) continue;
                // It already lies in one: that is fed, and does not spread past its measure.
                p.Age = Mathf.Min(p.Age, DrySeconds * 0.1f);
                p.Grown = Mathf.Min(p.Grown, 0.8f);
                p.Left = 1f;
                Show(i);
                return true;
            }
            // On a slope it runs down; on the level it lies any way round.
            Vector3 down = Vector3.ProjectOnPlane(Vector3.down, floor.normal);
            bool slope = down.sqrMagnitude > 0.01f;
            int made = Lay(floor, slope ? down : Random.onUnitSphere, cell, slope ? cell * 0.74f : cell * Random.Range(0.8f, 1f), BloodAtlas.Pool + Random.Range(0, BloodAtlas.Pools));
            _stains[made].Pool = true;
            _stains[made].Grown = 0.06f;
            _stains[made].Over = Uneven(floor, cell * 0.4f, _stains[made].Over);
            Show(made);
            return true;
        }

        /// <summary>How far a pool of this radius has to reach over its middle to lie on all of the ground there.</summary>
        private static float Uneven(RaycastHit middle, float radius, float over)
        {
            Vector3 x = Vector3.ProjectOnPlane(Vector3.right, middle.normal).normalized, z = Vector3.Cross(x, middle.normal);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 0.25f;
                Vector3 at = middle.point + (x * Mathf.Cos(a) + z * Mathf.Sin(a)) * radius;
                if (Physics.Raycast(at + middle.normal * 0.2f, -middle.normal, out RaycastHit there, 0.4f, Layers.SolidMask, QueryTriggerInteraction.Ignore) && Takes(there.collider))
                    over = StainReach.With(over, Vector3.Dot(there.point - middle.point, middle.normal));
            }
            return over;
        }

        /// <summary>How far a stain reaches over the place it lies on: further where the stones of a kerb rise beside it.</summary>
        private float Rise(RaycastHit on, float radius)
        {
            if (on.collider.gameObject.layer != Layers.Terrain) return StainReach.Least;
            Vector3 at = on.point.ToWorld();
            return StainReach.Beside(_gc.Session.World.Layout.KerbAt(at.x, at.z), radius);
        }

        /// <summary>With nothing on show the object comes to where the fight is: far from the world's own origin a stain has no millimetres.</summary>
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

        /// <summary>A splash of <paramref name="size"/> metres, unless there is blood enough there: then that takes it in.</summary>
        private void Splash(RaycastHit on, Vector3 along, float size, int kind)
        {
            if (!Takes(on.collider)) return;
            Vector3 at = transform.InverseTransformPoint(on.point);
            int near = 0, nearest = -1;
            float best = Crowd * Crowd;
            for (int i = 0; i < Stains; i++)
            {
                ref Stain s = ref _stains[i];
                if (!s.Used || Vector3.Dot(s.Normal, on.normal) < 0.7f) continue;
                float d = (s.At - at).sqrMagnitude;
                // One that rain has nearly washed off takes nothing in: the splash is seen on it.
                if (s.Pool && s.Left > 0.5f && d < s.Length * s.Length * 0.5f) return;
                if (s.Pool || d > Crowd * Crowd) continue;
                near++;
                if (d >= best) continue;
                best = d;
                nearest = i;
            }
            if (nearest >= 0 && (best < Together * Together || near >= CrowdLimit))
            {
                ref Stain s = ref _stains[nearest];
                float grow = Mathf.Min(1.12f, SplashMax * 0.5f / Mathf.Max(s.Length, s.Width));
                if (grow > 1f)
                {
                    s.Length *= grow;
                    s.Width *= grow;
                }
                s.Age = Mathf.Min(s.Age, DrySeconds * 0.05f);
                s.Left = 1f;
                Show(nearest);
                return;
            }
            int count = kind == BloodAtlas.Splash ? BloodAtlas.Splashes : kind == BloodAtlas.Spray ? BloodAtlas.Sprays : kind == BloodAtlas.Run ? BloodAtlas.Runs : BloodAtlas.Drips;
            Show(Lay(on, along, size, size * Random.Range(0.8f, 1.05f), kind + Random.Range(0, count)));
        }

        private int Lay(RaycastHit on, Vector3 along, float length, float width, int cell)
        {
            // A free place, or the oldest.
            int slot = 0;
            for (int i = 0; i < Stains; i++)
            {
                if (!_stains[i].Used)
                {
                    slot = i;
                    break;
                }
                if (_birth[i] < _birth[slot]) slot = i;
            }
            ref Stain s = ref _stains[slot];
            if (!s.Used) _used++;
            _birth[slot] = ++_born;
            Vector3 lies = Vector3.ProjectOnPlane(along, on.normal);
            s = new Stain
            {
                Used = true, At = transform.InverseTransformPoint(on.point), Normal = on.normal, Length = length * 0.5f, Width = width * 0.5f, Over = Rise(on, length * 0.5f), Grown = 1f, Left = 1f, Cell = cell,
                Along = lies.sqrMagnitude > 1e-4f ? lies.normalized : Vector3.Cross(on.normal, Mathf.Abs(on.normal.x) < 0.8f ? Vector3.right : Vector3.forward).normalized,
                Open = !Physics.Raycast(on.point + on.normal * 0.1f, Vector3.up, 30f, Layers.SolidMask, QueryTriggerInteraction.Ignore)
            };
            return slot;
        }

        // ------------------------------------------------------------------ keeping it

        private void Update()
        {
            if (_gc == null || _gc.Session == null) return;
            FollowDepth();
            if (_sheet != null && _sheet.IsCompleted) Dress();
            if (_gc.Settings.Gore == Gore.Off && _used > 0) WipeAll();
            bool fly = _flying > 0;
            if (fly) MoveDrops(Mathf.Min(Time.deltaTime, 0.05f));
            if (_used > 0)
            {
                CheckOne();
                if (Time.time >= _stepAt)
                {
                    _stepAt = Time.time + Step;
                    Weather(Step);
                }
            }
            if (!_stale && !fly) return;
            if (_stale) _mesh.SetVertexBufferData(_corners, 0, 0, FirstDrop, 0, Quiet);
            if (fly) _mesh.SetVertexBufferData(_corners, FirstDrop, FirstDrop, Drops * 4, 0, Quiet);
            _stale = false;
            Bound();
            _shown.SetActive((_used > 0 || _flying > 0) && _sheet == null);
        }

        private void Dress()
        {
            if (_sheet.IsFaulted) Debug.LogException(_sheet.Exception);
            else
            {
                _shapes = new Texture2D(BloodAtlas.Size, BloodAtlas.Size, TextureFormat.RGBA32, true, true) { name = "Blood shapes", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
                _shapes.SetPixelData(_sheet.Result, 0);
                _shapes.Apply(true, true);
                _material.SetTexture("_Shapes", _shapes);
            }
            _sheet = null;
            _stale = true;
        }

        private void Bound()
        {
            bool any = false;
            var b = new Bounds();
            for (int i = 0; i < Stains + Drops; i++)
            {
                bool stain = i < Stains;
                if (stain ? !_stains[i].Used : _drops[i - Stains].Left <= 0f) continue;
                Vector3 at = stain ? _stains[i].At : _drops[i - Stains].At;
                if (any) b.Encapsulate(at);
                else b = new Bounds(at, Vector3.zero);
                any = true;
            }
            b.Expand(2f);
            _mesh.bounds = b;
        }

        /// <summary>One stain a frame: gone when the player has gone far, or when the wall, floor or door it was on has.</summary>
        private void CheckOne()
        {
            _check = (_check + 1) % Stains;
            ref Stain s = ref _stains[_check];
            if (!s.Used) return;
            Vector3 at = transform.TransformPoint(s.At);
            if ((at - _gc.Player.transform.position).sqrMagnitude < Reach * Reach &&
                Physics.Raycast(at + s.Normal * 0.15f, -s.Normal, 0.3f, Layers.SolidMask, QueryTriggerInteraction.Ignore)) return;
            Remove(_check);
        }

        /// <summary>Turned off in the settings: what is there goes at once.</summary>
        private void WipeAll()
        {
            for (int i = 0; i < Stains; i++)
                if (_stains[i].Used) Remove(i);
        }

        private void Remove(int i)
        {
            _stains[i].Used = false;
            _used--;
            for (int k = 0; k < 8; k++) _corners[i * 8 + k].Middle = _corners[i * 8 + k].Along = Vector4.zero;
            _stale = true;
        }

        private void Weather(float dt)
        {
            float rain = _gc.Session.WeatherNow.Rain;
            for (int i = 0; i < Stains; i++)
            {
                ref Stain s = ref _stains[i];
                if (!s.Used) continue;
                if (s.Open && rain > 0.05f)
                {
                    s.Left -= rain * dt / WashSeconds;
                    if (s.Left <= 0.05f)
                    {
                        Remove(i);
                        continue;
                    }
                }
                else if (s.Age >= DrySeconds && s.Grown >= 1f) continue;
                // It wells up quickly and creeps the last of the way.
                if (s.Pool) s.Grown = Mathf.Min(1f, s.Grown + (1.25f - s.Grown) * 1.7f * dt / SpreadSeconds);
                s.Age += dt;
                Show(i);
            }
        }

        private void Show(int index)
        {
            ref Stain s = ref _stains[index];
            // A pool spreads by lowering the limit at which its shape ends; drying pulls every rim in a little.
            float spread = s.Pool ? Mathf.Lerp(0.5f, 1f, s.Grown) : 1f, dry = Mathf.Clamp01(s.Age / DrySeconds);
            float limit = (s.Pool ? Mathf.Lerp(0.8f, 0.5f, s.Grown) : 0.5f) + (1f - s.Left) * 0.25f;
            var middle = new Vector4(s.At.x, s.At.y, s.At.z, s.Length * spread);
            var along = new Vector4(s.Along.x, s.Along.y, s.Along.z, s.Width * spread);
            var normal = new Vector4(s.Normal.x, s.Normal.y, s.Normal.z, s.Over);
            var kind = new Vector4(s.Cell, limit, Mathf.Sqrt(dry), Mathf.Clamp01(s.Left * 1.5f));
            for (int k = index * 8, end = k + 8; k < end; k++)
            {
                _corners[k].Middle = middle;
                _corners[k].Along = along;
                _corners[k].Normal = normal;
                _corners[k].Kind = kind;
            }
            _stale = true;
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
                int v = FirstDrop + i * 4;
                if (d.Left <= 0f || d.At.y <= d.Floor)
                {
                    if (d.Stains && d.Left > 0f && Physics.Raycast(transform.TransformPoint(d.At) + Vector3.up * 0.3f, Vector3.down, out RaycastHit floor, 0.8f, Layers.SolidMask, QueryTriggerInteraction.Ignore))
                        Splash(floor, d.Velocity, Mathf.Clamp(d.Size * 20f, 0.05f, 0.14f), BloodAtlas.Drip);
                    d.Left = 0f;
                    _flying--;
                    for (int k = 0; k < 4; k++) _corners[v + k].Middle = _corners[v + k].Along = Vector4.zero;
                    continue;
                }
                // Drawn out by its flight, as the eye (or a shutter) sees it.
                float speed = d.Velocity.magnitude;
                Vector3 way = d.Velocity / Mathf.Max(speed, 0.01f);
                var middle = new Vector4(d.At.x, d.At.y, d.At.z, d.Size * 1.1f + speed * 0.0055f);
                var along = new Vector4(way.x, way.y, way.z, d.Size);
                for (int k = 0; k < 4; k++)
                {
                    _corners[v + k].Middle = middle;
                    _corners[v + k].Along = along;
                    _corners[v + k].Normal = Vector4.zero;
                    _corners[v + k].Kind = new Vector4(0f, 0f, 0f, 1f);
                }
            }
        }
    }
}
