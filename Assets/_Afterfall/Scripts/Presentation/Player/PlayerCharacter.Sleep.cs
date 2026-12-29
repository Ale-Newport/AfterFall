using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;
using Afterfall.Presentation.Art;
using Afterfall.Services;
using UnityEngine;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    // Going to sleep and getting up: the survivor stays beside the bed, the figure lies in it (Sleeper).
    public sealed partial class PlayerCharacter
    {
        private static readonly Collider[] Furniture = new Collider[16];

        private Sleeper _sleeper;
        private bool _toBed, _outQuickly;

        /// <summary>In bed, or on the way into it or out of it.</summary>
        public bool Abed => _sleeper != null && _sleeper.Away;

        /// <summary>Off their feet, on the bed.</summary>
        public bool OnBed => _sleeper != null && _sleeper.Sits;

        /// <summary>On their back in it.</summary>
        public bool LiesInBed => _sleeper != null && _sleeper.Lies;

        /// <summary>Goes to bed there; in the seat of a vehicle the head only sinks.</summary>
        public void LieDown(SleepSpot spot)
        {
            EndAction();
            _toBed = true;
            if (Vehicle != null) return;
            if (_crouching) ToggleCrouch();
            _velocity = Vector3.zero;
            if (_sleeper == null) _sleeper = new Sleeper(Rig, transform, 1u);
            _sleeper.GoTo(PlaceOf(spot), false, HorizontalSpeed);
        }

        /// <summary>In it at once: the screen is dark.</summary>
        public void SleepNow()
        {
            if (Abed) _sleeper.LieAtOnce();
        }

        /// <summary>Wakes up and gets out of bed, <paramref name="quickly"/> when there is no time to lose.</summary>
        public void GetUp(bool quickly)
        {
            _toBed = false;
            _outQuickly = quickly;
        }

        /// <summary>On their feet at once, for whoever is put somewhere else.</summary>
        public void LeaveBed()
        {
            if (Abed) _sleeper.Leave();
        }

        /// <summary>The frame of somebody in bed; false while on their feet.</summary>
        private bool UpdateBed(float dt, bool dead)
        {
            if (!Abed) return false;
            if (dead)
            {
                _sleeper.Die(transform.rotation);
                return false;
            }
            bool gone = _bed.IsValid && !_gc.Session.World.Structures.ContainsKey(_bed);
            // Whoever wants to be off does not get up slowly.
            if (!_toBed && _gc.LookInputActive && _gc.Input.Move.ReadValue<Vector2>().sqrMagnitude > 0.1f) _outQuickly = true;
            // The bag comes off the back first.
            if (_sleeper.Sits) Rig.WearPack(null);
            else ShowPack();
            HorizontalSpeed = 0f;
            _sleeper.Step(_toBed, gone, _outQuickly, dt);
            _gc.Session.ReportPlayerTransform(transform.position.ToSim(), _yaw, default);
            return true;
        }

        private EntityId _bed;

        private BedPlace PlaceOf(SleepSpot spot)
        {
            _bed = spot.Bed;
            if (spot.Bed.IsValid && _gc.Session.World.Structures.TryGetValue(spot.Bed, out Structure bed)) return BedPlace.Of(bed, _gc.Session.Content);
            if (spot.Place == SleepPlace.Sofa && SetDown(spot.Position, out BedPlace couch)) return couch;
            return spot.Place != SleepPlace.Floor && Fitted(spot.Position.ToUnity(), out BedPlace fitted) ? fitted : OnTheFloor();
        }

        /// <summary>The couch the survivor has set down at a place.</summary>
        private bool SetDown(Vec3 at, out BedPlace place)
        {
            place = default;
            GameSession s = _gc.Session;
            foreach (Structure couch in s.World.StructuresNear(at, 0.1f))
            {
                if (Vec3.Distance(couch.Position, at) > 0.05f || s.PlacedUse(couch) != "sofa") continue;
                FurnitureStats f = FurnitureRules.StatsOf(s.Content, couch);
                place = new BedPlace { At = couch.Position, Yaw = couch.Yaw, Berth = Berths.Fitted("sofa", f.Width, f.Depth) };
                _bed = couch.Id;
                return true;
            }
            return false;
        }

        /// <summary>The bed or sofa a building is furnished with at a place.</summary>
        private static bool Fitted(Vector3 at, out BedPlace place)
        {
            place = default;
            int n = Physics.OverlapSphereNonAlloc(at, 0.2f, Furniture, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                if (!(Furniture[i] is BoxCollider box) || !box.TryGetComponent(out FittingView fitting) || (fitting.Kind != "bed" && fitting.Kind != "sofa")) continue;
                if ((fitting.FocusPoint - at).sqrMagnitude > 0.04f) continue;
                Vector3 size = Vector3.Scale(box.size, box.transform.lossyScale);
                Vector3 foot = box.transform.TransformPoint(box.center) + Vector3.down * (size.y * 0.5f);
                place = new BedPlace { At = foot.ToSim(), Yaw = box.transform.eulerAngles.y, Berth = Berths.Fitted(fitting.Kind, size.x, size.z) };
                return true;
            }
            return false;
        }

        /// <summary>The floor where the survivor stands: lying back, or the way round there is room for the length of a body.</summary>
        private BedPlace OnTheFloor()
        {
            Vector3 at = transform.position;
            float best = _yaw, bestRoom = -1f;
            for (int i = 0; i < 8; i++)
            {
                // Straight back first, then further and further round to either side.
                float yaw = _yaw + (i % 2 == 0 ? 1f : -1f) * ((i + 1) / 2) * 45f;
                Vector3 back = Quaternion.Euler(0f, yaw, 0f) * Vector3.back;
                float room = 1.5f;
                if (Physics.SphereCast(at + Vector3.up * 0.45f, 0.22f, back, out RaycastHit hit, room, Layers.SolidMask | Layers.Mask(Layers.Vehicle), QueryTriggerInteraction.Ignore)) room = hit.distance;
                if (room <= bestRoom + 0.05f) continue;
                bestRoom = room;
                best = yaw;
                if (room >= 1.5f) break;
            }
            return new BedPlace { At = at.ToSim(), Yaw = best, Berth = Berths.Floor() };
        }
    }
}
