using Afterfall.Domain.Items;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The light the survivor carries: a beam ahead for a battery torch or a weapon light, a warm flickering glow
    /// for a candle, a torch or a lantern. It follows <c>GameSession.LightRadius</c> (what the infected see by).
    /// </summary>
    public sealed class CarriedLight : MonoBehaviour
    {
        private GameController _gc;
        private Light _beam, _glow;

        /// <summary>True while a light is shown (the tour checks it).</summary>
        public bool Active { get; private set; }

        /// <summary>The range of the light shown, in metres (0 when none).</summary>
        public float Range { get; private set; }

        public void Initialize(GameController gc)
        {
            _gc = gc;
            _beam = Make("Carried beam", LightType.Spot, new Color(1f, 0.96f, 0.86f));
            _beam.spotAngle = 58f;
            _beam.innerSpotAngle = 24f;
            _beam.shadows = LightShadows.Soft;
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
            bool flame = def?.Light != null && def.Light.Power != "battery";
            bool beam = def != null && !flame;
            Active = def != null;
            Range = Active ? radius : 0f;
            _beam.enabled = beam;
            _glow.enabled = flame;
            if (!Active) return;

            Transform body = _gc.Player.transform;
            Transform hand = _gc.Player.Rig != null ? _gc.Player.Rig.Hand : null;
            Vector3 at = hand != null ? hand.position : body.position + Vector3.up * 1.3f + body.forward * 0.3f;
            if (beam)
            {
                // The beam points where the survivor looks while aiming or shooting, else ahead and a little down.
                Vector3 dir = _gc.Player.IsAiming ? _gc.CameraRig.AimRay(false).direction : body.forward - Vector3.up * 0.18f;
                _beam.transform.position = at + body.forward * 0.15f;
                _beam.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                _beam.range = radius * 1.8f;
                _beam.intensity = 3.2f;
            }
            else
            {
                float n = Mathf.PerlinNoise(Time.time * 6f, 0.3f);
                _glow.transform.position = at + Vector3.up * 0.15f;
                _glow.range = radius * (1.25f + 0.08f * n);
                _glow.intensity = 1.1f + 0.45f * n;
            }
        }
    }
}
