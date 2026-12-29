using System.Collections.Generic;
using Afterfall.Presentation.Art;
using UnityEngine;
using UnityEngine.Rendering;

namespace Afterfall.Presentation
{
    /// <summary>
    /// One open fire, whatever burns: it flares up when it is lit, burns as strongly as its fuel lets it, and dies down to embers
    /// and a last wisp of smoke. Its light comes from the few that <see cref="FireLights"/> has, its smoke from
    /// <see cref="Puffs"/>. A cold fire costs nothing.
    /// </summary>
    internal sealed class FlameView : MonoBehaviour
    {
        /// <summary>Metres from the eye beyond which no flame is drawn, and beyond which no smoke is let go.</summary>
        internal const float SeenTo = 220f;

        private const float SmokesTo = 90f;

        /// <summary>The walls of a room throw the light of burning fuel back, which nobody works out: there the same fire is given so much of it.</summary>
        private const float InARoom = 0.13f;

        /// <summary>Seconds the coals go on glowing, and seconds a fire that went out goes on smoking.</summary>
        private const float CoalsLast = 32f, WispLasts = 16f;

        // How much of its strength a fire loses in a second when its fuel is gone.
        private const float BurnsDown = 0.32f;

        private static readonly int FireId = Shader.PropertyToID("_Fire"), OfId = Shader.PropertyToID("_Of");

        /// <summary>The fires that give light now, for <see cref="FireLights"/>.</summary>
        internal static readonly List<FlameView> Giving = new List<FlameView>();

        private static readonly Stack<Mesh> SpareGround = new Stack<Mesh>();
        private static readonly FlameCards GroundCards = new FlameCards();
        private static MaterialPropertyBlock _block;

        private MeshRenderer _renderer;
        private Mesh _own;
        private Vector3 _lightAt, _smokeAt;
        private Color _smokeColour;
        private float _candela, _smokeEvery, _smokeSize, _spread, _spilt, _seed, _wind;
        private float _strength, _glow, _flare, _wisp, _nextSmoke, _nextLook, _dies = BurnsDown;
        private bool _chimney, _roofed, _begun, _quenched;

        /// <summary>Where its smoke comes out, from the fire itself: the world's origin moves under both.</summary>
        private Vector3 _outlet;

        /// <summary>How strongly it burns now: 0 out, 1 at its height, a little more while it flares up.</summary>
        internal float Strength => _strength;

        /// <summary>How brightly its coals glow, 0 to 1.</summary>
        internal float Glow => _glow;

        /// <summary>How strongly it ought to burn, by its fuel: 0 to 1.</summary>
        internal float Wanted { get; private set; }

        /// <summary>When somebody last said how strongly it ought to burn.</summary>
        internal float Told { get; private set; }

        /// <summary>Metres its light reaches.</summary>
        internal float Reach { get; private set; }

        /// <summary>Its light may throw shadows: it stands free, with nothing of its own in front of it.</summary>
        internal bool Free { get; private set; }

        /// <summary>It burns behind an opening: its light falls out to the front, along its z, and not through its back onto the wall it stands at.</summary>
        internal bool Enclosed { get; private set; }

        /// <summary>How the light of an <see cref="Enclosed"/> fire falls.</summary>
        internal Firebox Box { get; private set; }

        internal Vector3 LightAt => transform.TransformPoint(_lightAt);

        /// <summary>Where the light stands that looks in at an <see cref="Enclosed"/> fire.</summary>
        internal Vector3 LightWithinAt => transform.TransformPoint(new Vector3(Box.Within.X, Box.Within.Y, Box.Within.Z));

        /// <summary>Metres from its light within which nothing throws a shadow: what the fire itself lies in does not, or the bars of a basket would lie on the ground as a wheel.</summary>
        internal float Clear { get; private set; } = 0.5f;

        /// <summary>The strength of its light at this moment.</summary>
        internal float Candela
        {
            get
            {
                float t = Time.time + _seed * 7f, flicker = 0.8f + 0.28f * Mathf.PerlinNoise(t * 4.6f, _seed) - 0.16f * Mathf.PerlinNoise(_seed, t * 11f);
                return _candela * (_spilt > 0f && _roofed ? InARoom : 1f) * (_strength * flicker + 0.12f * _glow);
            }
        }

        /// <summary>What its light will be worth once it has caught: a fire that is just blazing up is not passed over for being small.</summary>
        internal float Promise => _candela * (_spilt > 0f && _roofed ? InARoom : 1f) * Mathf.Max(Mathf.Max(_strength, Wanted), 0.12f * _glow);

        /// <summary>
        /// Flames of a shape under <paramref name="parent"/>. <paramref name="lightAt"/> is where its light comes from, from
        /// <paramref name="at"/> (behind an opening its <see cref="Firebox"/> says it); <paramref name="reach"/> how many metres that goes.
        /// </summary>
        internal static FlameView Create(Transform parent, FireShape shape, Vector3 at, Vector3 lightAt, float reach)
        {
            FlameView f = Under(parent, at, FlameCards.For(shape));
            f._lightAt = lightAt;
            f.Reach = reach;
            f.Free = shape == FireShape.Campfire || shape == FireShape.Brazier || shape == FireShape.Pyre;
            f.Enclosed = shape == FireShape.Hearth || shape == FireShape.StoveWindow || shape == FireShape.Furnace;
            f._wind = f.Free || shape == FireShape.Grill ? 1f : 0f;
            // Many thin puffs that begin wide, still in the flames: few and small ones would hang over the fire as single balls.
            f._smokeAt = new Vector3(0f, 0.4f, 0f);
            f._smokeColour = new Color(0.52f, 0.51f, 0.5f, 0.23f);
            f._smokeEvery = 0.11f;
            f._smokeSize = 1f;
            switch (shape)
            {
                case FireShape.Campfire: f._candela = 2.5f; break;
                case FireShape.Brazier: f._candela = 2.2f; f.Clear = 1.05f; break;
                case FireShape.Grill: f._candela = 0.9f; f._smokeEvery = 0.16f; f._smokeSize = 0.55f; f._smokeAt = new Vector3(0f, 0.12f, 0f); break;
                case FireShape.Hearth: f.Box = Firebox.Hearth; break;
                case FireShape.StoveWindow: f.Box = Firebox.Stove; f._smokeEvery = 0f; break;
                case FireShape.Furnace: f.Box = Firebox.Furnace; f._smokeColour = new Color(0.36f, 0.35f, 0.34f, 0.23f); break;
                default:
                    f._candela = 3.4f;
                    f._smokeColour = new Color(0.2f, 0.19f, 0.18f, 0.24f);
                    f._smokeSize = 1.5f;
                    f._smokeAt = new Vector3(0f, 0.55f, 0.86f);
                    break;
            }
            if (!f.Enclosed) return f;
            f._candela = f.Box.Candela;
            f._lightAt = new Vector3(f.Box.At.X, f.Box.At.Y, f.Box.At.Z);
            return f;
        }

        /// <summary>Fuel burning on the ground out to <paramref name="radius"/> metres round <paramref name="at"/> (Unity metres).</summary>
        internal static FlameView OnGround(Transform parent, Vector3 at, float radius, int salt)
        {
            GroundCards.Clear();
            Vector3 middle = at + Vector3.up * 0.4f;
            bool under = Physics.Raycast(middle, Vector3.up, out RaycastHit ceiling, 4.5f, Layers.SolidMask, QueryTriggerInteraction.Ignore);
            GroundCards.Ground(radius, salt & 1023, under ? Mathf.Clamp(ceiling.distance / 3.4f, 0.4f, 1f) : 1f, under ? 0.6f : 1f, (x, z) =>
            {
                Vector3 over = middle + new Vector3(x, 0f, z);
                // It neither runs through a wall nor over the edge of a roof.
                if (Physics.Linecast(middle, over, Layers.SolidMask, QueryTriggerInteraction.Ignore)) return float.NaN;
                return Physics.Raycast(over + Vector3.up * 0.6f, Vector3.down, out RaycastHit hit, 2f, Layers.SolidMask, QueryTriggerInteraction.Ignore) ? hit.point.y - at.y : float.NaN;
            });
            Mesh mesh = SpareGround.Count > 0 ? SpareGround.Pop() : new Mesh { name = "Burning ground" };
            GroundCards.WriteTo(mesh);
            FlameView f = Under(parent, Vector3.zero, mesh);
            f.transform.position = at;
            f._own = mesh;
            // From the height of its flames, or they would light nothing but the ground at their own foot.
            f._lightAt = new Vector3(0f, under ? 1.3f : 2f, 0f);
            f._candela = 11f + radius * 13f;
            f.Reach = 9f + radius * 4f;
            f._spilt = 1f;
            f.Free = true;
            f._wind = 1f;
            f._smokeAt = new Vector3(0f, 1f, 0f);
            f._smokeColour = new Color(0.16f, 0.155f, 0.15f, 0.44f);
            f._smokeEvery = 0.085f;
            f._smokeSize = 1f + radius * 0.35f;
            f._spread = radius * 0.6f;
            f._seed = salt % 97 * 0.13f;
            return f;
        }

        private static FlameView Under(Transform parent, Vector3 at, Mesh mesh)
        {
            var go = new GameObject("Flames");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            var f = go.AddComponent<FlameView>();
            f._renderer = Puffs.Draw(go, mesh, FireMaterials.Flames);
            f._renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            Vector3 p = Conversions.Origin + go.transform.position;
            f._seed = Mathf.Repeat(p.x * 0.37f + p.z * 0.71f, 13f);
            f.enabled = false;
            return f;
        }

        /// <summary>The smoke leaves by a chimney whose top is <paramref name="top"/> (from the fire's own middle), or by the roof over that.</summary>
        internal void Through(Vector3 top)
        {
            _chimney = true;
            _smokeEvery = 0.24f;
            _smokeColour.a = 0.42f;
            _smokeAt = top;
            _wind = 0f;
        }

        /// <summary>
        /// It ought to burn this strongly from now on. The first call finds it as it is: a fire that has burnt for hours does not
        /// flare up because the survivor comes round the corner.
        /// </summary>
        internal void Burn(float wanted, bool lights = false)
        {
            wanted = Mathf.Clamp01(wanted);
            Told = Time.time;
            if (!_begun && !lights)
            {
                _strength = wanted;
                _glow = wanted > 0f ? 1f : 0f;
            }
            else if (wanted > 0f && Wanted <= 0f) _flare = 1f;
            // Fuel that burns out has died down by itself before; when it stops at its height it was put out.
            if (_spilt > 0f && wanted <= 0f && Wanted > 0.3f) _dies = 1.7f;
            if (wanted > 0f && _quenched)
            {
                _quenched = false;
                _dies = BurnsDown;
            }
            _begun = true;
            Wanted = wanted;
            if (wanted > 0f && !enabled) enabled = true;
        }

        /// <summary>Foam, powder or water took it with fuel left to burn: the flames are gone in a moment and the coals soon after.</summary>
        internal void Quench()
        {
            if (_quenched) return;
            _quenched = true;
            _dies = 2.5f;
        }

        /// <summary>Burns exactly so now, for what times its own fire (a pyre).</summary>
        internal void Drive(float strength, float glow)
        {
            _begun = true;
            if (_strength > 0f && strength <= 0f) _wisp = WispLasts;
            Wanted = _strength = strength;
            _glow = glow;
            if (strength > 0f && !enabled) enabled = true;
        }

        private void OnEnable()
        {
            if (!Giving.Contains(this)) Giving.Add(this);
        }

        private void OnDisable()
        {
            Giving.Remove(this);
            if (_renderer != null) _renderer.enabled = false;
        }

        private void OnDestroy()
        {
            Giving.Remove(this);
            if (_own != null) SpareGround.Push(_own);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _flare = Mathf.MoveTowards(_flare, 0f, dt / 1.5f);
            float to = Wanted * (1f + 0.3f * _flare);
            bool burnt = _strength > 0f;
            // Logs take a moment to catch, spilt fuel is in flames at once.
            _strength = Mathf.MoveTowards(_strength, to, dt * (to > _strength ? 1.5f + 4.5f * _spilt : _dies));
            if (burnt && _strength <= 0f) _wisp = WispLasts;
            _glow = Mathf.MoveTowards(_glow, Wanted > 0f ? 1f : 0f, dt / (Wanted > 0f ? 4f : _quenched ? CoalsLast * 0.15f : CoalsLast));
            _wisp = Mathf.Max(0f, _wisp - dt);
            if (Wanted <= 0f && _strength <= 0f && _glow <= 0f && _wisp <= 0f)
            {
                enabled = false;
                return;
            }
            FireEffects here = FireEffects.Here;
            Vector3 at = transform.position;
            float away = here != null ? Vector3.Distance(at, here.Eye) : 0f;
            bool seen = away < SeenTo && (_strength > 0f || _glow > 0f);
            if (_renderer.enabled != seen) _renderer.enabled = seen;
            if (seen) Show();
            if (here != null && away < SmokesTo) Smoke(here, away > ThreadTo);
        }

        private void Show()
        {
            _block ??= new MaterialPropertyBlock();
            Vector3 lean = _roofed ? Vector3.zero : Wind.Now * (_wind * 0.11f);
            lean = Vector3.ClampMagnitude(lean, 0.75f);
            _block.SetVector(FireId, new Vector4(_strength, _glow, lean.x, lean.z));
            _block.SetVector(OfId, new Vector4(_seed, 1f, _spilt, 0f));
            _renderer.SetPropertyBlock(_block);
        }

        /// <summary>Farther than this from the eye half as many puffs, each denser, make the same thread, or a few camps would use up all there are (m).</summary>
        private const float ThreadTo = 35f;

        private void Smoke(FireEffects here, bool distant)
        {
            if (_smokeEvery <= 0f) return;
            if (Time.time >= _nextLook)
            {
                _nextLook = Time.time + 2.5f + _seed * 0.1f;
                LookUp();
            }
            if (Time.time < _nextSmoke) return;
            bool dying = _strength <= 0.02f;
            if (dying && _wisp <= 0f) return;
            // A room does not fill with smoke: what little there is under a roof is thin.
            float thick = dying ? 0.5f * _wisp / WispLasts : Mathf.Clamp01(_strength * 1.5f);
            if (_roofed && !_chimney) thick *= 0.3f;
            distant &= !_chimney;
            _nextSmoke = Time.time + _smokeEvery * Random.Range(0.8f, 1.25f) * (dying ? 1.6f : 1f) * (distant ? 2f : 1f);
            if (thick < 0.03f) return;
            Vector2 aside = Random.insideUnitCircle * (_spread + 0.06f);
            Color colour = _smokeColour;
            if (dying) colour = Color.Lerp(colour, new Color(0.66f, 0.66f, 0.66f, colour.a), 0.6f);
            colour.a *= thick;
            if (distant) colour.a *= 2f - colour.a;
            // Over burning fuel it is black from the flames on: what they light of it is soon hidden by the rest.
            float hot = _chimney ? 0f : _strength * FireMaterials.Brightness * (1f - 0.55f * _spilt);
            float low = dying ? 0.3f : _strength;
            here.Puffs.Release(new Puffs.Puff
            {
                At = transform.TransformPoint(_chimney ? _outlet : new Vector3(_smokeAt.x, _smokeAt.y * low, _smokeAt.z)) + new Vector3(aside.x, 0f, aside.y),
                Push = new Vector3(aside.x * 0.4f, dying ? 0.35f : 0.9f, aside.y * 0.4f), Drag = 1.2f, Rise = dying ? 0.4f : 0.62f, Wind = _roofed && !_chimney ? 0.05f : 0.75f,
                Radius = (_chimney ? 0.22f : 0.24f + 0.11f * _spilt) * _smokeSize * (dying ? 0.45f : 1f), Grown = (_chimney ? 1.35f : 0.85f) * _smokeSize * (dying ? 0.5f : 1f), Seconds = dying ? 3.4f : _chimney ? 8f : _roofed ? 2.4f : 4.6f + _spilt,
                Colour = colour, Glow = new Color(1.5f, 0.6f, 0.14f) * hot, GlowSeconds = 1.6f - 0.8f * _spilt
            });
        }

        /// <summary>What is over the fire: whether it stands in the open, and where its chimney comes out.</summary>
        private void LookUp()
        {
            const float storeys = 14f;
            Vector3 from = transform.TransformPoint(_smokeAt);
            _outlet = _smokeAt;
            _roofed = Physics.Raycast(from + Vector3.up * 0.25f, Vector3.up, storeys, Layers.SolidMask, QueryTriggerInteraction.Ignore);
            if (_roofed && _chimney && Physics.Raycast(from + Vector3.up * storeys, Vector3.down, out RaycastHit roof, storeys, Layers.SolidMask, QueryTriggerInteraction.Ignore))
                _outlet = transform.InverseTransformPoint(roof.point + Vector3.up * 0.35f);
        }
    }
}
