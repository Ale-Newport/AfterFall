using Afterfall.Domain.Items;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// What a shot shows at the weapon: a flash with its light, a wisp of smoke, the streak of a rifle bullet and the spent case
    /// that is thrown out and rolls on the ground. Everything is made once and used again; it moves with the world.
    /// </summary>
    public sealed class GunEffects : MonoBehaviour
    {
        private const int Cases = 24, Streaks = 4;
        private const float FlashSeconds = 0.05f, StreakSpeed = 260f, StreakLength = 5f, CaseSeconds = 14f, Gravity = 9.8f, SmokeEvery = 0.25f;

        private struct Case
        {
            public Transform Body;
            public MeshRenderer Shown;
            public Vector3 Velocity, Spin;
            public float Floor, Left, Wait;
            public int Bounces;
            public bool Resting;
        }

        private struct Streak
        {
            public Transform Body;
            public Vector3 From, To;
            public float Gone;
            public bool Flying;
        }

        private readonly Case[] _cases = new Case[Cases];
        private readonly Streak[] _streaks = new Streak[Streaks];
        private GameController _gc;
        private Transform _flash;
        private Light _light;
        private float _flashLeft, _smokeAt;
        private bool _onBarrel;
        private int _nextCase, _nextStreak, _busyCases, _busyStreaks;
        private Material _brass, _shell;

        /// <summary>Cases lying or flying about now (the tour checks them).</summary>
        public int CasesOut => _busyCases;

        public static GunEffects Create(GameController gc)
        {
            var go = new GameObject("Gun effects");
            go.transform.SetParent(gc.WorldRoot, false);
            var e = go.AddComponent<GunEffects>();
            e._gc = gc;
            e.Build();
            return e;
        }

        private void Build()
        {
            var glow = MaterialLibrary.Emissive(new Color(1f, 0.82f, 0.5f), new Color(1f, 0.62f, 0.22f) * 7f);
            _flash = Piece("Muzzle flash", FlashMesh(), glow).transform;
            // Before the barrel, so that it lights the way ahead more than the shooter's own shirt.
            var glare = new GameObject("Glare");
            glare.transform.SetParent(_flash, false);
            glare.transform.localPosition = new Vector3(0f, 0f, 0.35f);
            _light = glare.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.range = 9f;
            _light.color = new Color(1f, 0.78f, 0.45f);
            _light.shadows = LightShadows.None;
            _flash.gameObject.SetActive(false);

            Mesh streak = StreakMesh();
            var hot = MaterialLibrary.Emissive(new Color(1f, 0.9f, 0.7f), new Color(1f, 0.72f, 0.38f) * 3f);
            for (int i = 0; i < Streaks; i++)
            {
                _streaks[i].Body = Piece("Tracer", streak, hot).transform;
                _streaks[i].Body.gameObject.SetActive(false);
            }

            Mesh spent = CaseMesh();
            _brass = MaterialLibrary.Lit(new Color(0.78f, 0.6f, 0.26f), 0.6f, 0.85f);
            _shell = MaterialLibrary.Lit(new Color(0.6f, 0.1f, 0.08f), 0.35f);
            for (int i = 0; i < Cases; i++)
            {
                GameObject go = Piece("Spent case", spent, _brass);
                _cases[i].Body = go.transform;
                _cases[i].Shown = go.GetComponent<MeshRenderer>();
                go.SetActive(false);
            }
        }

        private GameObject Piece(string name, Mesh mesh, Material material)
        {
            GameObject go = Shapes.Mesh(transform, name, mesh, material, Vector3.zero);
            var r = go.GetComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        /// <summary>A shot leaves the barrel at <paramref name="muzzle"/>: flash, smoke and the spent case of weapons that throw one.</summary>
        public void Fire(ItemDefinition gun, in ShotStats stats, Vector3 muzzle, Vector3 ahead, Transform shooter)
        {
            // Far from the world's own origin small things have no millimetres: with nothing on show the object comes here.
            if (_busyCases == 0 && _busyStreaks == 0) transform.position = Vector3.zero;
            float size = Mathf.Clamp(stats.Damage * stats.Pellets / 60f, 0.5f, 1.5f);
            _flash.gameObject.SetActive(true);
            _flash.SetPositionAndRotation(muzzle, Quaternion.LookRotation(ahead) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)));
            _flash.localScale = Vector3.one * (size * Random.Range(0.85f, 1.2f));
            // By day the eye is not open for it.
            _light.intensity = 5f * size * Mathf.Lerp(1f, 0.45f, _gc.Session.World.Clock.Daylight01);
            _flashLeft = FlashSeconds;
            _onBarrel = (muzzle - _gc.Player.Rig.Muzzle).sqrMagnitude < 1e-4f;
            if (Time.time >= _smokeAt)
            {
                _smokeAt = Time.time + SmokeEvery;
                WorldEffects.Smoke(muzzle + ahead * 0.12f, _gc.CameraRig.ViewTransform.position, 0.22f * size);
            }
            // A revolver and a break-action keep their cases; a slide throws them at once, a bolt or a lever when it is worked.
            if (gun.Subcategory == "revolver" || gun.Id.Contains("double_barrel")) return;
            Eject(muzzle - ahead * (gun.Subcategory == "pistol" ? 0.12f : 0.55f), ahead, shooter, stats.Pellets > 1, stats.Cooldown >= 0.6f ? 0.35f : 0f);
        }

        private void Eject(Vector3 at, Vector3 ahead, Transform shooter, bool shell, float wait)
        {
            ref Case c = ref _cases[_nextCase];
            _nextCase = (_nextCase + 1) % Cases;
            if (c.Left <= 0f) _busyCases++;
            Vector3 right = Vector3.Cross(Vector3.up, ahead).normalized;
            c.Body.position = at;
            c.Body.rotation = Quaternion.LookRotation(ahead);
            c.Body.localScale = shell ? new Vector3(2f, 2f, 2.6f) : Vector3.one;
            c.Shown.sharedMaterial = shell ? _shell : _brass;
            c.Velocity = right * Random.Range(1.4f, 2.4f) + Vector3.up * Random.Range(1.6f, 2.5f) - ahead * Random.Range(0.1f, 0.6f);
            c.Spin = new Vector3(Random.Range(-900f, 900f), Random.Range(-500f, 500f), 0f);
            c.Bounces = 0;
            c.Resting = false;
            c.Wait = wait;
            c.Left = CaseSeconds + wait;
            // Where it will come down, near enough: beside the survivor.
            Vector3 beside = at + right * 0.8f;
            float feet = shooter.position.y;
            c.Floor = (Physics.Raycast(beside, Vector3.down, out RaycastHit hit, 4f, Layers.SolidMask, QueryTriggerInteraction.Ignore) ? hit.point.y : feet) + 0.006f;
            c.Body.gameObject.SetActive(wait <= 0f);
        }

        /// <summary>The streak of a bullet on its way.</summary>
        public void Tracer(Vector3 from, Vector3 to)
        {
            if ((to - from).sqrMagnitude < 36f) return;
            ref Streak s = ref _streaks[_nextStreak];
            _nextStreak = (_nextStreak + 1) % Streaks;
            if (!s.Flying) _busyStreaks++;
            s.Flying = true;
            s.From = transform.InverseTransformPoint(from);
            s.To = transform.InverseTransformPoint(to);
            s.Gone = 1.5f;
            s.Body.rotation = Quaternion.LookRotation(to - from);
            PlaceStreak(ref s);
            s.Body.gameObject.SetActive(true);
        }

        private static void PlaceStreak(ref Streak s)
        {
            float all = Vector3.Distance(s.From, s.To), tail = Mathf.Max(0f, s.Gone - StreakLength), tip = Mathf.Min(all, s.Gone);
            s.Body.localPosition = Vector3.Lerp(s.From, s.To, tail / all);
            s.Body.localScale = new Vector3(1f, 1f, Mathf.Max(0.01f, tip - tail));
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_flashLeft > 0f)
            {
                _flashLeft -= dt;
                if (_flashLeft <= 0f) _flash.gameObject.SetActive(false);
            }
            if (_busyStreaks > 0)
                for (int i = 0; i < Streaks; i++)
                {
                    ref Streak s = ref _streaks[i];
                    if (!s.Flying) continue;
                    s.Gone += StreakSpeed * dt;
                    if (s.Gone - StreakLength < Vector3.Distance(s.From, s.To))
                    {
                        PlaceStreak(ref s);
                        continue;
                    }
                    s.Flying = false;
                    _busyStreaks--;
                    s.Body.gameObject.SetActive(false);
                }
            if (_busyCases > 0)
                for (int i = 0; i < Cases; i++) MoveCase(ref _cases[i], dt);
        }

        /// <summary>The kick throws the barrel up in the moment of the flash, which goes with it.</summary>
        private void LateUpdate()
        {
            if (_flashLeft > 0f && _onBarrel) _flash.position = _gc.Player.Rig.Muzzle;
        }

        private void MoveCase(ref Case c, float dt)
        {
            if (c.Left <= 0f) return;
            c.Left -= dt;
            if (c.Left <= 0f)
            {
                _busyCases--;
                c.Body.gameObject.SetActive(false);
                return;
            }
            if (c.Resting) return;
            if (c.Wait > 0f)
            {
                c.Wait -= dt;
                if (c.Wait > 0f) return;
                c.Body.gameObject.SetActive(true);
            }
            c.Velocity.y -= Gravity * dt;
            Vector3 p = c.Body.position + c.Velocity * dt;
            if (p.y <= c.Floor && c.Velocity.y < 0f)
            {
                p.y = c.Floor;
                if (c.Bounces == 0) _gc.Audio.PlayAt("casing", p, 0.35f, 0.12f);
                c.Bounces++;
                c.Velocity = new Vector3(c.Velocity.x * 0.45f, -c.Velocity.y * 0.35f, c.Velocity.z * 0.45f);
                c.Spin *= 0.5f;
                if (c.Bounces >= 3)
                {
                    // It comes to lie on its side.
                    c.Resting = true;
                    c.Body.position = p;
                    c.Body.rotation = Quaternion.Euler(0f, c.Body.eulerAngles.y, 0f);
                    return;
                }
            }
            c.Body.position = p;
            c.Body.Rotate(c.Spin * dt, Space.Self);
        }

        // ------------------------------------------------------------------ meshes

        private static Mesh _flashMesh, _streakMesh, _caseMesh;

        /// <summary>Tongues of flame round a longer one, along +Z.</summary>
        private static Mesh FlashMesh()
        {
            if (_flashMesh != null) return _flashMesh;
            var b = new MeshBuilder();
            Spike(b, Vector3.forward * -0.07f, Vector3.forward, 0.41f, 0.05f);
            for (int i = 0; i < 5; i++)
            {
                float a = i * Mathf.PI * 2f / 5f;
                var side = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                Spike(b, Vector3.forward * -0.02f, (side + Vector3.forward * (i % 2 == 0 ? 0.9f : 0.4f)).normalized, i % 2 == 0 ? 0.17f : 0.12f, 0.028f);
            }
            return _flashMesh = b.Build("Muzzle flash");
        }

        /// <summary>One tongue: blunt where it leaves the barrel (it starts inside, so no gap shows), widest at a third of its length.</summary>
        private static void Spike(MeshBuilder b, Vector3 at, Vector3 along, float length, float width)
        {
            const float bore = 0.011f;
            Vector3 u = Vector3.Cross(along, Mathf.Abs(along.y) < 0.9f ? Vector3.up : Vector3.right).normalized, v = Vector3.Cross(along, u).normalized;
            Vector3 tip = at + along * length, belly = at + along * (length * 0.3f);
            Vector3[] ring = { u, v, -u, -v };
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = ring[i], q = ring[(i + 1) % 4];
                b.Face(belly, tip, belly + p * width, belly + q * width);
                b.Face(belly, at + p * bore, at + q * bore, belly + q * width, belly + p * width);
            }
        }

        /// <summary>A thin needle one metre long from the origin along +Z, scaled to the length of the streak.</summary>
        private static Mesh StreakMesh()
        {
            if (_streakMesh != null) return _streakMesh;
            var b = new MeshBuilder();
            const float w = 0.009f;
            Vector3 tail = Vector3.zero, tip = Vector3.forward, thick = Vector3.forward * 0.8f;
            Vector3[] ring = { thick + Vector3.right * w, thick + Vector3.up * w, thick - Vector3.right * w, thick - Vector3.up * w };
            for (int i = 0; i < 4; i++)
            {
                b.Face(thick, tail, ring[i], ring[(i + 1) % 4]);
                b.Face(thick, tip, ring[i], ring[(i + 1) % 4]);
            }
            return _streakMesh = b.Build("Tracer");
        }

        /// <summary>A spent case along +Z, its mouth open to the front.</summary>
        private static Mesh CaseMesh()
        {
            if (_caseMesh != null) return _caseMesh;
            var b = new MeshBuilder();
            const float r = 0.0055f, half = 0.012f;
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f, c = (i + 1) * Mathf.PI / 3f;
                Vector3 p = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f), q = new Vector3(Mathf.Cos(c) * r, Mathf.Sin(c) * r, 0f), z = Vector3.forward * half;
                b.Face(Vector3.zero, p - z, q - z, q + z, p + z);
                b.Face(Vector3.zero, -z, p - z, q - z);
                b.Face(Vector3.zero, z * 0.7f, p + z, q + z);
            }
            return _caseMesh = b.Build("Spent case");
        }
    }
}
