using UnityEngine;

namespace Afterfall.Presentation
{
    public sealed partial class HumanoidRig
    {
        private bool _pump, _atReady, _box;
        private float _loading, _loadT;
        private Transform _feed, _stowing;
        private Vector3 _readyGrip;
        private Quaternion _readyLine;

        private bool TwoHandsOnGun => _gun && _held != null && (_atReady || _gunWeight > 0f);

        private Pose ReadyGun(Pose b, float raise)
        {
            _loadT = _act == BodyAction.Reload ? ActionProgress : 0f;
            _loading = Env(_loadT, .23f, .22f) * _actWeight;
            float moving = Mathf.Clamp01(_lastSpeed / PlayerCharacter.RunSpeed);
            float step = moving * Mathf.Sin(StepPhase * 2f * Mathf.PI);
            float cant = _pump ? 27f : _longGun ? 18f : 32f;
            Vector3 rest = _longGun ? new Vector3(.105f, -.205f, .285f) : new Vector3(.035f, -.148f, .354f);
            rest.y -= moving * .025f + step * .012f;
            rest.x += step * .012f;
            Vector3 load = new Vector3(.075f, -.16f, .287f);
            _readyGrip = Vector3.Lerp(rest, load, _loading);
            Quaternion resting = Quaternion.Euler(cant + 5f * moving, _longGun ? -24f : -7f, _longGun ? -5f : 0f);
            Quaternion inspect = Quaternion.Euler(_pump ? 8f : -10f, _longGun ? -29f : -11f, _pump ? -34f : -19f);
            _readyLine = Quaternion.Slerp(resting, inspect, _loading);
            if (_longGun)
            {
                // Place the heel of the stock just forward of the jacket. Rotating a low grip
                // about the chest instead sweeps the stock through the shoulder on a reload.
                Vector3 shoulder = Vector3.Lerp(new Vector3(.255f, -.024f - .026f * moving, .126f),
                    new Vector3(.263f, -.133f, .117f), _loading);
                _readyGrip = Quaternion.Inverse(_readyLine) * shoulder - new Vector3(-.013f, .059f, -.36f);
            }
            _held.localRotation = GunHold;
            float brace = 1f - raise;
            b.ChestRot.x += brace * (_longGun ? 6f : 3f);
            b.ChestRot.y += brace * (_longGun ? 21f : 8f);
            b.HeadRot.y -= brace * (_longGun ? 19f : 7f);
            b.HeadRot.x += 12f * _loading - brace * 3f;
            b.Pelvis.z -= .023f * _recoil;
            b.PelvisRot.y -= 3f * _recoil;
            return b;
        }

        // Coordinates in the artwork. The grip translation lives on the model child.
        private Vector3 FeedPoint
        {
            get
            {
                if (_pump) return new Vector3(.107f, -.017f, 0f);
                if (!_box) return new Vector3(.027f, .046f, .022f);
                return _longGun ? new Vector3(.096f, -.048f, 0f) : new Vector3(-.013f, -.052f, 0f);
            }
        }

        private float Feeding => Env(_loadT, .175f, .215f);
        private float AtBelt => Ease((_loadT - .175f) / .192f) * (1f - Ease((_loadT - .406f) / .274f));

        private void LoadWithLeft()
        {
            Transform weapon = _grasp.Model;
            Vector3 seat = weapon.TransformPoint(FeedPoint);
            Vector3 behind = _pump ? -weapon.right : -weapon.up;
            float withdraw = .024f + .11f * Mathf.Sin(Mathf.PI * AtBelt);
            Vector3 belt = transform.TransformPoint(new Vector3(-.21f, _body.localPosition.y + .025f, .19f));
            Vector3 path = Vector3.Lerp(seat + behind * withdraw, belt, AtBelt);
            path += transform.forward * (.105f * Mathf.Sin(AtBelt * Mathf.PI));
            _ikTargetL = Vector3.Lerp(_ikTargetL, path, Feeding);
            _holdL = new HandHold(_ikTargetL, Vector3.Slerp(_holdL.Palm, _pump ? weapon.up : -weapon.forward, Feeding),
                Vector3.Slerp(_holdL.Fingers, _pump ? weapon.right : weapon.up, Feeding));
        }

        // This is a visual part only. ReloadAt owns the inventory and the round count.
        private void ShowRound()
        {
            bool visible = _atReady && _held != null && _loadT >= .35f && _loadT < BodyActions.Contact(BodyAction.Reload);
            if (!visible)
            {
                if (_feed != null) _feed.gameObject.SetActive(false);
                return;
            }
            if (_feed == null)
            {
                _feed = new GameObject("Loading").transform;
                _feed.SetParent(_held, false);
                Material dark = MaterialLibrary.Surface(Art.Surface.Metal, new Color(.15f, .165f, .18f));
                Material brass = MaterialLibrary.Surface(Art.Surface.Metal, new Color(.81f, .56f, .24f));
                if (_box)
                {
                    float l = _longGun ? .151f : .103f, w = _longGun ? .045f : .03f;
                    Shapes.BevelBox(_feed, "Magazine", dark, Vector3.zero, new Vector3(w, l, .022f), .003f, false);
                    Shapes.Box(_feed, "Shoe", dark, Vector3.down * l * .5f, new Vector3(w + .005f, .009f, .026f), false);
                    Shapes.Part(_feed, "Top round", MeshFactory.Cylinder(10), brass, new Vector3(-w * .36f, l * .5f, 0f),
                        new Vector3(.011f, w * .78f, .011f), Quaternion.Euler(0, 0, -90));
                }
                else
                {
                    Material hull = _pump ? MaterialLibrary.Surface(Art.Surface.Fabric, new Color(.7f, .12f, .06f)) : brass;
                    Shapes.Part(_feed, "Hull", MeshFactory.Cylinder(12), hull, new Vector3(-.035f, 0, 0),
                        new Vector3(.022f, .069f, .022f), Quaternion.Euler(0, 0, -90));
                    Shapes.Part(_feed, "Base", MeshFactory.Cylinder(12), brass, new Vector3(-.037f, 0, 0),
                        new Vector3(.024f, .017f, .024f), Quaternion.Euler(0, 0, -90));
                }
                Shapes.SetLayerRecursive(_feed.gameObject, gameObject.layer);
            }
            _feed.gameObject.SetActive(true);
            Transform gun = _grasp.Model;
            float seat = Ease((_loadT - .58f) / .14f);
            Vector3 slide = gun.TransformPoint(FeedPoint);
            Vector3 point = Vector3.Lerp(GripPoint(false), slide, seat);
            _feed.SetPositionAndRotation(point, gun.rotation * Quaternion.Euler(0f, 0f, _box ? (_longGun ? 8f : -14f) : 0f));
        }

        private void StowGun()
        {
            if (_stowing != null) Destroy(_stowing.gameObject);
            _stowing = _held;
            // Keep the weapon with the retreating hand until it reaches the hip.
            Destroy(_stowing.gameObject, .113f);
        }
    }
}
