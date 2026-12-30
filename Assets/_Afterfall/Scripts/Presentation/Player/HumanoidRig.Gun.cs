using Afterfall.Domain.Items;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// A firearm raised: both hands bring it to the line of aim, up and down with the view, and keep it there while the legs
    /// walk. The arms are solved onto the weapon rather than posed, so the barrel points where the shot goes.
    /// </summary>
    public sealed partial class HumanoidRig
    {
        /// <summary>Raised, the grip lies in the fist and the barrel runs on from the forearm (at rest a tool stands across the fist).</summary>
        private static readonly Quaternion GunHold = Quaternion.LookRotation(Vector3.left, Vector3.forward);

        /// <summary>Seconds to raise and to lower a firearm.</summary>
        private const float RaiseSeconds = 0.13f, LowerSeconds = 0.28f;

        private bool _gun, _longGun, _gunAsked;
        private Quaternion _atRest = Quaternion.identity;
        private Vector3 _muzzle, _support;
        private Vector3 _gunDirection = Vector3.forward, _gunPivot;
        private float _gunReady, _gunWeight, _gunPitch, _gunYaw, _recoil;
        private Quaternion _handInWrist = Quaternion.identity;

        /// <summary>Readiness to skip the shot wind-up, independent of the visual lift.</summary>
        public float GunRaised => _gunReady;

        /// <summary>The end of the held firearm's barrel (world); the hand when it is no firearm.</summary>
        public Vector3 Muzzle => _gun && _held != null ? _held.TransformPoint(_muzzle) : Hand.position;

        /// <summary>Raises the held firearm along <paramref name="direction"/> (world). Call it every frame while it is aimed.</summary>
        public void AimGun(Vector3 direction)
        {
            if (direction.sqrMagnitude > 1e-6f) _gunDirection = direction.normalized;
            _gunAsked = true;
        }

        /// <summary>The kick of a shot (1: a rifle's), taken by the arms and the shoulder.</summary>
        public void Recoil(float strength) => _recoil = Mathf.Min(1.6f, _recoil + strength);

        /// <summary>Notes how the new thing in the fist is raised, if it is a firearm.</summary>
        private void SetGun(ItemDefinition item, ItemModelMeshes.Built kit)
        {
            _gun = item?.Firearm != null && kit != null;
            _gunReady = _gunWeight = _recoil = _loading = _loadT = 0f;
            _atReady = false;
            _feed = null;
            _atRest = _held.localRotation;
            if (!_gun) return;
            _longGun = item.Subcategory == "rifle" || item.Subcategory == "shotgun";
            _pump = item.Subcategory == "shotgun";
            _box = !string.IsNullOrEmpty(item.Firearm.Magazine);
            float end = kit.Mesh.bounds.max.x;
            _muzzle = new Vector3(end, _longGun ? 0.05f : 0.07f, 0f);
            // The other hand: under the fore-end, or round the first one.
            _support = _longGun ? new Vector3(Mathf.Min(0.22f, end * 0.39f), -.02f, .014f) : new Vector3(-.01f, -.023f, .035f);
        }

        private Pose RaiseGun(Pose b, float dt)
        {
            bool shooting = _act == BodyAction.Shoot && !_actStopping && _actT < BodyActions.Duration(BodyAction.Shoot) * 0.8f;
            bool free = _act == BodyAction.None || _act == BodyAction.Shoot;
            bool up = _gun && _held != null && !_seated && !_climbing && _swing < 0f && free && (_gunAsked || shooting);
            if (!_gunAsked && shooting) _gunDirection = transform.forward;
            _gunAsked = false;
            // Keep the input window for a quick shot independent of the longer visual lift.
            _gunReady = Mathf.MoveTowards(_gunReady, up ? 1f : 0f, dt / (up ? RaiseSeconds : LowerSeconds));
            _gunWeight = Mathf.MoveTowards(_gunWeight, up ? 1f : 0f, dt / (up ? (_survivor && !shooting ? .21f : RaiseSeconds) : LowerSeconds));
            _recoil *= Mathf.Exp(-13f * dt);
            _atReady = _survivor && _skin != null && _gun && _held != null && !_seated && !_climbing && !_down && !_dead &&
                _swing < 0f && (free || _act == BodyAction.Reload) && !_railDrivesL && !_railDrivesR;
            if (!_gun || _held == null) return b;
            float w = Ease(_gunWeight);
            _held.localRotation = Quaternion.Slerp(_atRest, GunHold, w);
            if (_atReady) b = ReadyGun(b, w);
            else if (w <= 0f) return b;

            Vector3 d = transform.InverseTransformDirection(_gunDirection);
            _gunPitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f)) * Mathf.Rad2Deg, -65f, 65f);
            _gunYaw = Mathf.Clamp(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -70f, 70f);
            Pose p = b;
            // The left shoulder comes forward to a long gun; the body leans into the shot and is thrown back by it.
            p.ChestRot = new Vector3(_gunPitch * 0.4f + 5f - 6f * _recoil, _gunYaw * 0.6f - b.PelvisRot.y + (_longGun ? 30f : 8f), 0f);
            p.HeadRot = new Vector3(_gunPitch - b.PelvisRot.x - p.ChestRot.x + (_longGun ? 5f : 2f), _gunYaw - b.PelvisRot.y - p.ChestRot.y, _longGun ? -8f : 0f);
            p.ArmR = new Vector3(_longGun ? -58f : -84f, -8f, 8f);
            p.ForeR = _longGun ? -70f : -12f;
            p.ArmL = new Vector3(-78f, 26f, -8f);
            p.ForeL = -36f;
            _gunPivot = new Vector3(b.Pelvis.x, b.Pelvis.y + CharacterLayout.WaistY + CharacterLayout.ShoulderY, b.Pelvis.z + 0.02f);
            return Blend(b, p, w);
        }

        /// <summary>The line the raised weapon lies along (world), thrown up by the last shot.</summary>
        private Quaternion GunLine
        {
            get
            {
                float kick = _atReady ? (_pump ? 10f : _longGun ? 6f : 12f) : 7f;
                Quaternion line = Quaternion.Euler(_gunPitch - kick * _recoil, _gunYaw, 0f);
                return transform.rotation * (_atReady ? Quaternion.Slerp(_readyLine, line, Ease(_gunWeight)) : line);
            }
        }

        /// <summary>Gives both hands their places on the raised weapon (they replace whatever the hands were to hold).</summary>
        private void PlaceGunHands()
        {
            if (!TwoHandsOnGun || _dead) return;
            float w = Ease(_gunWeight);
            Quaternion line = GunLine;
            Vector3 grip = _longGun ? new Vector3(0.12f, -0.093f, 0.352f) : new Vector3(0.05f, 0.08f, 0.5f);
            if (_atReady)
            {
                grip = Vector3.Lerp(_readyGrip, grip, w);
                w = 1f;
            }
            grip.z -= (_pump ? .071f : .05f) * _recoil;
            _ikTargetR = transform.TransformPoint(_gunPivot) + line * grip;
            _ikWeightR = w;
            _holdR = new HandHold(_ikTargetR, Vector3.zero, Vector3.zero);
            _ikWeightL = w;
            _holdL = _longGun ? new HandHold(_ikTargetR, line * new Vector3(.32f, 1f, 0f), line * new Vector3(1f, -.32f, .35f)) :
                new HandHold(_ikTargetR, line * new Vector3(1f, 0f, 0.2f), line * new Vector3(0.25f, -0.15f, 1f));
            PlaceSupport();
        }

        /// <summary>The other hand's place, read off the weapon as the first hand holds it now.</summary>
        private void PlaceSupport()
        {
            _ikTargetL = _held.TransformPoint(_support);
            if (!_atReady || _loading <= 0f) return;
            _holdL.Palm = GunLine * (_longGun ? new Vector3(.32f, 1f, 0f) : new Vector3(1f, 0f, .2f));
            _holdL.Fingers = GunLine * (_longGun ? new Vector3(1f, -.32f, .35f) : new Vector3(.25f, -.15f, 1f));
            LoadWithLeft();
        }

        /// <summary>Turns the wrist so the barrel lies along the line of aim. False when no firearm is raised.</summary>
        private bool TurnGun(Transform fore, Transform wrist)
        {
            if (!TwoHandsOnGun) return false;
            Quaternion barrel = GunLine * Quaternion.Euler(0f, -90f, 0f);
            Quaternion hold = _handInWrist * _held.localRotation;
            Quaternion desired = Quaternion.Slerp(wrist.rotation, barrel * Quaternion.Inverse(hold), _atReady ? 1f : Ease(_gunWeight));
            TurnHand(fore, wrist, Quaternion.RotateTowards(wrist.rotation, desired, MaxHandTurn));
            return true;
        }
    }
}
