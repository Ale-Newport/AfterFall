using Afterfall.Presentation.Art.Items;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Carrying what is no tool: a bag, a can of fuel or an extinguisher hangs from the fist by its handle, the arm down beside
    /// the leg; a tin, a bottle or a pan is held upright by its side against the palm; a book or a cloth lies flat in the palm.
    /// </summary>
    public sealed partial class HumanoidRig
    {
        // Handled items run along local +X. The rod ends at its last ring, beyond the hand and reel.
        private float _rodLength;
        internal Vector3 RodTip => _held != null ? _held.TransformPoint(Vector3.right * _rodLength) : Hand.position;

        private enum Carry
        {
            /// <summary>Fixed in the hand: tools and weapons, and what is flat (HumanoidRig.Shaft.cs).</summary>
            Fist,

            /// <summary>Hangs from the fist by its handle.</summary>
            Hung,

            /// <summary>Stands upright beside the palm.</summary>
            Level,

            /// <summary>Lies open in both hands before the chest.</summary>
            Read
        }

        /// <summary>Half the width of the hips with the leg's swing (metres).</summary>
        private const float ClearHip = 0.2f;

        private Carry _carry;
        /// <summary>How far what is poured from tips forward (degrees).</summary>
        private const float PourTip = 72f;

        /// <summary>How far from the shoulder the other hand still steadies what is poured from (metres).</summary>
        private const float SteadyReach = 0.7f;

        private float _tip, _carryTurn, _carryYaw, _hungDrop, _hungOut;
        private Vector3? _spout;
        private Bounds _hung;

        // The near side of what is poured from, in the body's own space: found once it is turned, used in the next frame.
        private Vector3 _steadyAt;

        /// <summary>Where the thing in the hand lets out what it holds (the end of an extinguisher's hose); the hand when it has no such place.</summary>
        public Vector3 Spout => _spout.HasValue && _held != null ? _held.TransformPoint(_spout.Value) : Hand.position;

        /// <summary>A camera is raised to the eye: its back to the face, its lens ahead, its right end in the hand.</summary>
        private bool AtEye => _sights && _act == BodyAction.Reach && _actTrack == Finder;

        /// <summary>What the hand follows to look through a camera, and nothing else it reaches for with one in it.</summary>
        public System.Func<HandHold> Finder => _finder ??= CameraHold;

        private System.Func<HandHold> _finder;

        private bool _sights;
        private float _eyed;

        /// <summary>Where the hand holds a camera by its end when the survivor looks through it.</summary>
        public HandHold CameraHold()
        {
            Transform t = transform;
            Vector3 eye = EyeLine;
            // The finder is at the top of the camera's back: its middle is below the right eye, and clear of the nose.
            Vector3 middle = eye + t.right * 0.032f - t.up * 0.028f + t.forward * (0.125f + _hung.extents.z);
            return new HandHold(middle + t.right * (_hung.extents.x - 0.015f), -t.right, (t.up + t.forward * 0.7f).normalized);
        }

        // The eyes are so far above and before the head's joint in every model; the drawn head need not be where the pose has it.
        private Vector3 EyeLine => _skin != null ? _skin.Head.position + transform.up * 0.037f : HeadPosition - transform.up * 0.005f;

        /// <summary>Where the hand holds something so many metres <paramref name="before"/> the mouth, however tall the survivor and whether they crouch.</summary>
        public HandHold MouthHold(float before) => new HandHold(EyeLine - transform.up * 0.06f + transform.forward * before, Vector3.zero, Vector3.zero);

        /// <summary>Lays the model of something that is no tool into the hand.</summary>
        private void SetCarry(ItemModelMeshes.Built kit, Transform model, bool read, bool camera)
        {
            _carry = read ? Carry.Read : Carry.Fist;
            _carryTurn = _tip = _eyed = 0f;
            _sights = false;
            _spout = null;
            _rodLength = kit != null && kit.Model.Pose == ItemPose.Handled ? kit.Mesh.bounds.max.x : 0f;
            _flat = false;
            if (kit == null || read || _umbrellaUp || kit.Model.Pose == ItemPose.Handled) return;
            Bounds b = kit.Mesh.bounds;
            if (kit.Model.Pose == ItemPose.Flat)
            {
                LayFlat(model, b);
                return;
            }
            // Clothes hang from the collar or the waistband.
            P3? handle = kit.Model.Pose == ItemPose.Garment && b.size.y > 0.3f ? new P3(b.center.x, b.max.y - 0.035f, b.center.z) : kit.Model.Handle;
            if (handle is P3 h)
            {
                _carry = Carry.Hung;
                // Along the way it is carried, its face outwards; one with a spout has that in front.
                _carryYaw = kit.Model.Mesh.Spout is P3 o && o.X > h.X ? -90f : 90f;
                _hungDrop = h.Y - b.min.y;
                _hungOut = Mathf.Max(b.max.z - h.Z, h.Z - b.min.z);
                model.localPosition = new Vector3(-h.X, -h.Y, -h.Z);
                _hung = new Bounds(b.center + model.localPosition, b.size);
            }
            else
            {
                _carry = Carry.Level;
                // Its narrower side goes across the palm.
                bool across = b.extents.x > b.extents.z * 1.2f;
                _carryYaw = across ? 90f : 0f;
                float beside = Mathf.Max(0f, (across ? b.extents.z : b.extents.x) - SkinnedBody.GraspDepth);
                model.localPosition = -b.center + (across ? new Vector3(0f, 0f, -beside) : new Vector3(-beside, 0f, 0f));
            }
            _sights = camera;
            if (_sights) _hung = new Bounds(b.center + model.localPosition, b.size);
            if (kit.Model.Mesh.Spout is P3 s) _spout = model.localPosition + new Vector3(s.X, s.Y, s.Z);
        }

        /// <summary>The arm of one with a bag in the hand: down beside the leg, far enough out and up that the bag clears both leg and ground.</summary>
        private Pose HangArm(Pose p, float swing)
        {
            float shoulder = Mathf.Abs(_armR.localPosition.x), fore = -CharacterLayout.Grip.y, down = CharacterLayout.UpperArm + fore;
            float side = Mathf.Asin(Mathf.Clamp((ClearHip + _hungOut - shoulder) / down, 0.08f, 0.5f)) * Mathf.Rad2Deg;
            float fist = CharacterLayout.PelvisY + CharacterLayout.WaistY + CharacterLayout.ShoulderY - down - _crouch * 0.36f;
            float bend = Mathf.Acos(Mathf.Clamp(1f - Mathf.Max(0f, _hungDrop + 0.05f - fist) / fore, -0.4f, 0.99f)) * Mathf.Rad2Deg;
            p.ArmR = new Vector3(-2f - swing * 0.5f - _crouch * 8f, 0f, side);
            p.ForeR = -bend;
            return p;
        }

        /// <summary>Reading: the elbows at the sides, the forearms up, the eyes on the page.</summary>
        private Pose ReadPose(Pose p, float breath)
        {
            p.ArmR = new Vector3(-14f, -18f, 6f);
            p.ArmL = new Vector3(-14f, 18f, -6f);
            p.ForeR = p.ForeL = -92f;
            p.HeadRot = new Vector3(27f + breath * 0.4f + Mathf.Sin(_time * 0.23f), Mathf.Sin(_time * 0.55f) * 2.5f, 0f);
            return p;
        }

        /// <summary>Where the open book is: before the breastbone, tilted to the eyes.</summary>
        private void Leaves(out Vector3 at, out Quaternion slope)
        {
            slope = transform.rotation * Quaternion.Euler(-38f, 0f, 0f);
            at = _chest.TransformPoint(new Vector3(0f, 0.12f, 0.36f));
        }

        /// <summary>The hands take the open book by its outer edges, the fingers under the covers and the thumbs on the pages.</summary>
        private void PlaceReadingHands()
        {
            if (_carry != Carry.Read || _held == null || _dead || _down || _act != BodyAction.None) return;
            Leaves(out Vector3 at, out Quaternion slope);
            float half = _held.childCount > 0 ? _held.GetChild(0).GetComponent<MeshFilter>().sharedMesh.bounds.extents.x - 0.02f : 0.14f;
            Vector3 up = slope * Vector3.up, side = slope * Vector3.right, top = slope * Vector3.forward;
            _holdL = new HandHold(at - side * half - top * 0.02f - up * 0.012f, up, (side + top * 0.7f).normalized);
            _holdR = new HandHold(at + side * half - top * 0.02f - up * 0.012f, up, (top * 0.7f - side).normalized);
            _ikTargetL = _holdL.Point;
            _ikTargetR = _holdR.Point;
            _ikWeightL = _ikWeightR = 1f;
        }

        /// <summary>A can that is tipped out by its handle is steadied by the other hand, flat on its near side, when the arm gets there.</summary>
        private void PlacePouringHand()
        {
            if (_carry != Carry.Hung || _held == null || _act != BodyAction.Pour || _tip <= 0f || _dead || _down) return;
            Vector3 at = transform.TransformPoint(_steadyAt), palm = transform.right;
            _holdL = new HandHold(at, palm, transform.forward - transform.up);
            _ikTargetL = at;
            _ikWeightL = Ease(_tip) * Mathf.Clamp01((SteadyReach - Vector3.Distance(_armL.position, at)) * 20f);
            if (!_spout.HasValue || !_actHasTarget) return;
            // The spout goes to what is filled when that is a filler at the height of the hips, not a dish on the ground.
            Vector3 mouth = transform.InverseTransformPoint(_actTarget);
            if (mouth.y < 0.55f || mouth.y > 1.25f || mouth.z < 0.15f || mouth.z > 1.1f) return;
            _ikTargetR = _actTarget - transform.forward * 0.03f + Vector3.up * 0.05f - Tipped * Vector3.Scale(_spout.Value, _held.lossyScale);
            _ikWeightR = Mathf.Max(_ikWeightR, Ease(_tip));
            _holdR = new HandHold(_ikTargetR, Vector3.zero, Vector3.zero);
            // The elbow goes out over the can, not down into it.
            _elbowBack = Ease(_tip);
        }

        // A can that is filled is held by its handle before the right thigh, at the height of the hips, its mouth turned in toward the
        // other hand by so much; and the way the nozzle leans out of it, with the spout of the can.
        private static readonly Vector3 FillAt = new Vector3(0.14f, 0.9f, 0.33f);
        private const float FillTurn = 35f, FillLean = 28f;

        private bool Fills => _carry == Carry.Hung && _spout.HasValue && _held != null && _act == BodyAction.Pump && !_dead && !_down;

        /// <summary>Filling a can: one hand has it by the handle, the other the nozzle that is in its mouth.</summary>
        private void PlaceFillingHands()
        {
            if (!Fills) return;
            float weight = Ease(_actWeight);
            Vector3 handle = transform.TransformPoint(FillAt - Vector3.up * (_crouch * 0.3f));
            Quaternion can = Quaternion.Euler(0f, transform.eulerAngles.y + _carryYaw - FillTurn, 0f), nozzle = NozzleIn(can);
            Vector3 along = nozzle * MeshFactory.NozzleRuns, down = Vector3.ProjectOnPlane(Vector3.down, along).normalized, over = Vector3.Cross(along, down);
            if (Vector3.Dot(over, transform.forward) < 0f) over = -over;
            _holdR = new HandHold(handle, Vector3.Cross(Leans(can), Vector3.up), Vector3.down);
            _holdL = new HandHold(handle + can * Vector3.Scale(_spout.Value, _held.lossyScale) + nozzle * MeshFactory.NozzleGrip, down, over);
            _ikTargetR = _holdR.Point;
            _ikTargetL = _holdL.Point;
            _ikWeightR = _ikWeightL = weight;
        }

        /// <summary>The way the mouth of a can looks, seen from above.</summary>
        private Vector3 Leans(Quaternion can) => can * (_spout.Value.x < 0f ? Vector3.left : Vector3.right);

        private Quaternion NozzleIn(Quaternion can)
        {
            Vector3 up = Quaternion.AngleAxis(FillLean, Vector3.Cross(Vector3.up, Leans(can))) * Vector3.up;
            return Quaternion.LookRotation(Vector3.ProjectOnPlane(-transform.right - transform.forward * 0.55f, up), up);
        }

        /// <summary>Whether the nozzle of a pump is in the can in the hand now, and where: about the can's mouth, as <see cref="MeshFactory.NozzleInHand"/> is made.</summary>
        internal bool HoldsNozzle(out Vector3 at, out Quaternion turn)
        {
            bool holds = Fills && _actWeight > 0.6f;
            at = holds ? Spout : Vector3.zero;
            turn = holds ? NozzleIn(_held.rotation) : Quaternion.identity;
            return holds;
        }

        /// <summary>How far what is poured from tips over the hand now.</summary>
        private Quaternion TipOver => Quaternion.AngleAxis(Ease(_tip) * PourTip, transform.right);

        /// <summary>How something hung stands while it is poured from, once the arms are placed: whatever the fist does.</summary>
        private Quaternion Tipped => TipOver * Quaternion.Euler(0f, transform.eulerAngles.y + _carryYaw, 0f);

        /// <summary>
        /// What hangs or stands upright does so whatever the fist does, until it is put to the mouth, thrown or tipped out: then
        /// it turns with the hand. Called once the arms are placed.
        /// </summary>
        private void TurnCarried(float dt)
        {
            if (_carry == Carry.Fist || _held == null) return;
            if (_carry == Carry.Read)
            {
                Leaves(out Vector3 at, out Quaternion slope);
                _held.SetPositionAndRotation(at, slope);
                return;
            }
            bool lies = _dead || _down;
            bool tipped = _act == BodyAction.Eat || _act == BodyAction.Drink || _act == BodyAction.Throw;
            _carryTurn = lies || _strokeWeight > 0f ? 1f : Mathf.MoveTowards(_carryTurn, tipped ? 1f : 0f, dt * 4f);
            Quaternion upright = Quaternion.Euler(0f, transform.eulerAngles.y + _carryYaw - (Fills ? Ease(_actWeight) * FillTurn : 0f), 0f);
            if (_carryTurn > 0f)
            {
                // In the fist's own frame: the handle along it, or the thing standing on it, as with the forearm held level.
                Quaternion fixedTo = Hand.rotation * (_carry == Carry.Hung ? Quaternion.LookRotation(Vector3.right, Vector3.up)
                    : Quaternion.LookRotation(Vector3.down, Vector3.forward) * Quaternion.Euler(0f, _carryYaw, 0f));
                upright = Quaternion.Slerp(upright, fixedTo, Ease(_carryTurn));
            }
            upright = Dipped(upright);
            if (_sip > 0f) upright = Quaternion.Slerp(upright, _atMouth, _sip);
            if (_sights)
            {
                _eyed = Mathf.MoveTowards(_eyed, AtEye && !_actStopping && !lies ? 1f : 0f, dt * 5f);
                float up = Ease(_eyed);
                upright = Quaternion.Slerp(upright, Quaternion.Euler(0f, transform.eulerAngles.y, 0f), up);
                _held.position = Hand.position + upright * -Vector3.Scale(_hung.center + Vector3.right * (_hung.extents.x - 0.015f), Vector3.one * up);
            }
            // Poured from, it tips forward over the hand.
            _tip = Mathf.MoveTowards(_tip, _act == BodyAction.Pour && !_actStopping ? 1f : 0f, dt * 2.5f);
            _held.rotation = TipOver * upright;
            if (_tip > 0f && _carry == Carry.Hung)
                _steadyAt = transform.InverseTransformPoint(_held.TransformPoint(_hung.center)) - Vector3.right * (Mathf.Min(_hung.extents.x, _hung.extents.z) + SkinnedBody.GraspDepth);
        }
    }
}
