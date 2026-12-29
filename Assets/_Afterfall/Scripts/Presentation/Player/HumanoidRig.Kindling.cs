using Afterfall.Domain.Items;
using Afterfall.Presentation.Art.Items;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Lighting a fire: down on the heels before it, or bent over a brazier, the flame is struck above the kindling and held down to
    /// it, the other hand cupped round it. Both hands are solved onto the kindling itself.
    /// </summary>
    public sealed partial class HumanoidRig
    {
        /// <summary>Where the flame is held to, in the body's own space, as far as arms reach from there.</summary>
        private Vector3 KindlingTarget()
        {
            if (!_actHasTarget) return new Vector3(0.05f, 0.2f, 0.5f);
            Vector3 l = transform.InverseTransformPoint(_actTarget);
            return new Vector3(Mathf.Clamp(l.x, -0.15f, 0.25f), Mathf.Clamp(l.y, 0.06f, 1.15f), Mathf.Clamp(l.z, 0.35f, 0.68f));
        }

        private Pose KindlePose(Pose b, float t)
        {
            float high = Mathf.Clamp01((KindlingTarget().y - 0.25f) / 0.6f);
            Pose p = b;
            p.Pelvis = new Vector3(b.Pelvis.x, Mathf.Min(b.Pelvis.y, CharacterLayout.PelvisY - Mathf.Lerp(0.43f, 0.05f, high)), b.Pelvis.z - 0.05f);
            p.PelvisRot = new Vector3(Mathf.Lerp(18f, 6f, high), b.PelvisRot.y, 0f);
            p.ChestRot = new Vector3(Mathf.Lerp(32f, 16f, high), 0f, 0f);
            p.HeadRot = new Vector3(Mathf.Lerp(0f, 14f, high), 0f, 0f);
            p.FootL = new Vector3(b.FootL.x - 0.05f, CharacterLayout.AnkleY, 0.12f);
            // On its toes, the heel off the ground.
            p.FootR = new Vector3(b.FootR.x + 0.05f, CharacterLayout.AnkleY + Mathf.Lerp(0.055f, 0.01f, high), Mathf.Lerp(-0.16f, -0.08f, high));
            p.FootPitchL = 0f;
            p.FootPitchR = Mathf.Lerp(30f, 8f, high);
            Vector3 fire = KindlingTarget();
            AimArm(ref p, true, fire + new Vector3(0.05f, 0.05f, 0f));
            AimArm(ref p, false, fire + new Vector3(-0.08f, 0.04f, 0f));
            return Blend(b, p, Env(t, 0.25f, 0.2f));
        }

        /// <summary>The share of the action at which the match is struck, as its sound says (<see cref="GameController.LightFire"/>).</summary>
        internal static float Struck => BodyActions.Contact(BodyAction.Kindle) - 0.27f;

        /// <summary>So long after it was held to the kindling the flame is gone from the hand (a share of the action).</summary>
        private const float HeldTo = 0.07f;

        private static Material _flameBody, _flameTip;

        // The flame of what is in the hand, in its frame; a candle or a torch burns already when it is held to the fire.
        private (Vector3 At, Vector3 Blown, float High)? _flame;
        private bool _burnsAlready;
        private Transform _flameView;
        private Light _flameLight;

        /// <summary>Whether what the fire is lit with burns in the hand now.</summary>
        internal bool FlameInHand => _flameView != null && _flameView.gameObject.activeSelf;

        private void SetFlame(ItemDefinition item, ItemModelMeshes.Built kit, Transform model)
        {
            _burnsAlready = item.Light != null;
            _flame = null;
            if (kit.Model.Mesh.Flame is { } f)
                _flame = (model.localPosition + model.localRotation * new Vector3(f.At.X, f.At.Y, f.At.Z), model.localRotation * new Vector3(f.Blown.X, f.Blown.Y, f.Blown.Z), f.High);
        }

        private bool Burns
        {
            get
            {
                if (_act != BodyAction.Kindle || !_flame.HasValue || _held == null || _actStopping || _dead || _down || _seated || !_visible) return false;
                float t = _actT / BodyActions.Duration(_act);
                return t < BodyActions.Contact(_act) + HeldTo && (_burnsAlready || t > Struck);
            }
        }

        /// <summary>The flame at the match, the lighter or whatever else the fire is lit with, once that is where the hand has it.</summary>
        private void ShowFlame()
        {
            bool burns = Burns;
            if (_flameView == null && burns) MakeFlame();
            if (_flameView == null) return;
            if (_flameView.gameObject.activeSelf != burns) _flameView.gameObject.SetActive(burns);
            if (!burns) return;
            (Vector3 at, Vector3 blown, float high) = _flame.Value;
            float t = Time.time * 9f, flicker = Mathf.PerlinNoise(t, 0.3f), caught = _burnsAlready ? 1f : Mathf.Clamp01((_actT / BodyActions.Duration(_act) - Struck) / 0.05f);
            Vector3 way = blown.sqrMagnitude > 0f ? _held.TransformDirection(blown).normalized : (Vector3.up + transform.right * ((Mathf.PerlinNoise(t * 0.6f, 5.1f) - 0.5f) * 0.4f)).normalized;
            _flameView.SetPositionAndRotation(_held.TransformPoint(at), Quaternion.FromToRotation(Vector3.up, way));
            // A flame is as large whoever holds it, and shoots up when it is struck.
            float tall = high * caught * (1.15f - 0.35f * flicker) * (1f + 0.5f * (1f - Mathf.Abs(caught * 2f - 1f)));
            Vector3 body = transform.lossyScale;
            _flameView.localScale = new Vector3(high * caught / body.x, tall / body.y, high * caught / body.z);
            MaterialLibrary.SetEmission(_flameBody, new Color(3.4f, 2.3f, 0.95f) * FireMaterials.Brightness);
            MaterialLibrary.SetEmission(_flameTip, new Color(3f, 1.15f, 0.22f) * FireMaterials.Brightness);
            _flameLight.color = FireMaterials.Warm;
            _flameLight.intensity = Mathf.Sqrt(high / 0.03f) * 0.5f * caught * (0.8f + 0.4f * flicker);
        }

        private void MakeFlame()
        {
            if (_flameBody == null) _flameBody = MaterialLibrary.EmissiveInstance(new Color(1f, 0.8f, 0.45f), Color.black);
            if (_flameTip == null) _flameTip = MaterialLibrary.EmissiveInstance(new Color(1f, 0.5f, 0.15f), Color.black);
            _flameView = new GameObject("Flame").transform;
            _flameView.SetParent(transform, false);
            Mesh[] parts = MeshFactory.SmallFlame();
            Shapes.Mesh(_flameView, "Body", parts[0], _flameBody, Vector3.zero, null, false).layer = gameObject.layer;
            Shapes.Mesh(_flameView, "Tip", parts[1], _flameTip, Vector3.zero, null, false).layer = gameObject.layer;
            _flameLight = new GameObject("Light").AddComponent<Light>();
            _flameLight.transform.SetParent(_flameView, false);
            _flameLight.transform.localPosition = Vector3.up * 1.4f;
            _flameLight.type = LightType.Point;
            _flameLight.range = 3.5f;
            _flameLight.shadows = LightShadows.None;
        }

        private void PlaceKindlingHands()
        {
            if (_act != BodyAction.Kindle || !_actHasTarget || _dead || _down || _seated) return;
            float t = Mathf.Clamp01(_actT / BodyActions.Duration(_act)), weight = Env(t, 0.24f, 0.2f) * _actWeight;
            if (weight <= 0f) return;
            // Struck with a flick of the right hand, then down to the kindling, where the flame is at the contact.
            float above = 1f - Ease((t - 0.4f) / 0.14f), flick = Mathf.Clamp01(1f - Mathf.Abs(t - 0.33f) / 0.07f);
            Vector3 fire = KindlingTarget();
            Vector3 right = fire + new Vector3(0.04f + 0.1f * flick, 0.02f + 0.13f * above, -0.02f), left = fire + new Vector3(-0.075f, 0.015f + 0.1f * above, -0.03f);
            _holdR = new HandHold(transform.TransformPoint(right), Vector3.zero, Vector3.zero);
            _holdL = new HandHold(transform.TransformPoint(left), transform.TransformDirection(new Vector3(1f, 0.1f, 0.25f)).normalized, transform.TransformDirection(new Vector3(0.1f, 0.25f, 1f)).normalized);
            _ikTargetR = _holdR.Point;
            _ikTargetL = _holdL.Point;
            _ikWeightR = _ikWeightL = weight;
        }
    }
}
