using Afterfall.Domain.Items;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The light the survivor carries: a beam ahead for a battery torch or a weapon light with some stray light round it, a
    /// glow all round for a lantern, a warm flickering one for a candle or a burning torch. It follows
    /// <c>GameSession.LightRadius</c> (what the infected see by): so far the light still shows something.
    /// </summary>
    public sealed class CarriedLight : MonoBehaviour
    {
        // The pipeline's lamps fade with the square of the distance, so a lamp is as strong as what it lights is far away:
        // this much light arrives at the end of the radius. For a beam it is a good deal more than the full moon gives: leaves and
        // litter give back a twentieth of it.
        private const float BeamAtReach = 1.2f, GlowAtReach = 0.1f;
        // Before a wall the eye gets used to the glare, so that it is never lighter than at this share of the radius, from where on
        // the beam is at its full strength. What stands in only a part of the beam (a trunk) counts for that part.
        private const float FullFrom = 1.15f, Spread = 0.16f;
        // The hand hangs low: from there every tuft of grass would put the way ahead in its shadow.
        private const float Raised = 0.35f;

        private GameController _gc;
        private Light _beam, _spill, _glow;
        private float _open = 1f;

        /// <summary>True while a light is shown (the tour checks it).</summary>
        public bool Active { get; private set; }

        /// <summary>The radius of the light shown, in metres (0 when none).</summary>
        public float Range { get; private set; }

        /// <summary>Whether what is carried throws its light ahead, and not all round.</summary>
        public bool Beam => Active && _beam.enabled;

        public void Initialize(GameController gc)
        {
            _gc = gc;
            _beam = Make("Carried beam", LightType.Spot, new Color(1f, 0.95f, 0.84f));
            _beam.spotAngle = 46f;
            _beam.innerSpotAngle = 20f;
            _beam.shadows = LightShadows.Soft;
            _beam.shadowStrength = 0.92f;
            _beam.shadowNearPlane = 0.25f;
            _spill = Make("Carried stray light", LightType.Spot, new Color(1f, 0.95f, 0.84f));
            _spill.spotAngle = 118f;
            _spill.innerSpotAngle = 30f;
            _glow = Make("Carried glow", LightType.Point, new Color(1f, 0.62f, 0.3f));
        }

        private Light Make(string name, LightType type, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            Light l = go.AddComponent<Light>();
            l.type = type;
            l.color = color;
            l.shadows = LightShadows.None;
            l.enabled = false;
            return l;
        }

        /// <summary>The light of a beam (candela) that still shows something at the end of its radius.</summary>
        public static float BeamStrength(float radius) => BeamAtReach * radius * radius;

        private void LateUpdate()
        {
            if (_gc == null || _gc.Session == null || _gc.Player == null) return;
            float radius = _gc.Session.LightRadius;
            int slot = radius > 0f ? _gc.Session.LightSlot : -1;
            ItemDefinition def = null;
            if (slot >= 0)
            {
                ItemStack st = _gc.Session.Player.Inventory.GetSlot(slot);
                if (!st.IsEmpty) _gc.Session.Content.Items.TryGet(st.ItemId, out def);
            }
            bool flame = def?.Light != null && def.Light.Power != "battery", lantern = def?.Light != null && def.Id.StartsWith("lantern", System.StringComparison.Ordinal);
            bool beam = def != null && !flame && !lantern;
            Active = def != null;
            Range = Active ? radius : 0f;
            _beam.enabled = _spill.enabled = beam;
            _glow.enabled = Active && !beam;
            if (!Active) return;

            Transform body = _gc.Player.transform;
            Transform hand = _gc.Player.Rig != null ? _gc.Player.Rig.Hand : null;
            Vector3 at = hand != null ? hand.position : body.position + Vector3.up * 1.3f + body.forward * 0.3f;
            if (beam)
            {
                // The beam points where the survivor looks while aiming or shooting, else along the way ahead: nearly level, so
                // that the ground before the feet gets its edge and the way far ahead its middle.
                Vector3 ahead = _gc.Player.IsAiming ? _gc.CameraRig.AimRay(false).direction : body.forward, dir = _gc.Player.IsAiming ? ahead : (ahead - Vector3.up * 0.04f).normalized;
                Vector3 from = at + body.forward * 0.18f + Vector3.up * Raised;
                float open = Openness(from, ahead, radius * FullFrom);
                _open = Mathf.Lerp(_open, open, 1f - Mathf.Exp(-7f * Time.deltaTime));
                _beam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(dir, Vector3.up));
                _beam.range = radius * 2.6f;
                _beam.intensity = BeamStrength(radius) * _open;
                _spill.transform.SetPositionAndRotation(from, Quaternion.LookRotation((dir - Vector3.up * 0.25f).normalized, Vector3.up));
                _spill.range = radius * 0.9f;
                _spill.intensity = BeamStrength(radius) * 0.035f * Mathf.Lerp(0.4f, 1f, _open);
            }
            else
            {
                float n = flame && !lantern ? Mathf.PerlinNoise(Time.time * 6f, 0.3f) : flame ? 0.5f + 0.25f * Mathf.PerlinNoise(Time.time * 3f, 0.3f) : 0.6f;
                _glow.color = flame ? new Color(1f, 0.62f, 0.3f) : new Color(1f, 0.93f, 0.8f);
                _glow.transform.position = at + Vector3.up * 0.15f;
                _glow.range = radius * (2f + 0.1f * n);
                _glow.intensity = GlowAtReach * radius * radius * (0.8f + 0.4f * n);
            }
        }

        /// <summary>How clear the way of the beam is (0 to 1): its middle and four points round it, each by the square of how far it is free.</summary>
        private static float Openness(Vector3 from, Vector3 ahead, float full)
        {
            Vector3 right = Vector3.Cross(Vector3.up, ahead).normalized * Spread, up = Vector3.up * (Spread * 0.5f);
            float sum = 0f;
            for (int i = 0; i < 5; i++)
            {
                Vector3 to = ahead + (i == 1 ? right : i == 2 ? -right : i == 3 ? up : i == 4 ? -up * 0.5f : Vector3.zero);
                bool blocked = Physics.Raycast(from, to, out RaycastHit hit, full, Layers.SolidMask, QueryTriggerInteraction.Ignore);
                sum += blocked ? hit.distance * hit.distance / (full * full) : 1f;
            }
            return Mathf.Max(0.02f, sum / 5f);
        }
    }
}
