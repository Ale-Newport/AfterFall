using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>The controller owns movement. The pose follows its velocity, elevation and changes of direction.</summary>
    public sealed partial class HumanoidRig
    {
        private Vector3 _travel, _acceleration;
        private float _climbRate, _fallRate, _airTime, _compression, _impactTime, _leadLeg;
        private float _tired, _hurt, _load, _effort, _strain, _limping;
        private bool _onFoot, _leaping;
        private FootPlant _plantL, _plantR;
        private Pose _previous;
        private float _yield;
        private bool _hasStride;

        /// <summary>Full support, separate from the roll off the toes and the swing.</summary>
        public bool Supporting(bool right) => right ? _plantR.Down : _plantL.Down;

        public void Exertion(float tired, float hurt, float load)
        {
            _tired = Mathf.Clamp01(tired);
            _hurt = Mathf.Clamp01(hurt);
            _load = Mathf.Clamp01(load);
        }

        private void Travel(Vector3 velocity, float dt)
        {
            if (!_survivor || dt <= 0f) return;
            _onFoot = true;
            _fallRate = velocity.y;
            _climbRate = Mathf.Lerp(_climbRate, Mathf.Clamp(velocity.y, -2f, 2f), 1f - Mathf.Exp(-8f * dt));
            velocity.y = 0f;
            Vector3 a = Vector3.ClampMagnitude((velocity - _travel) / dt, 28f);
            _acceleration = Vector3.Lerp(_acceleration, a, 1f - Mathf.Exp(-11f * dt));
            _travel = velocity;
        }

        internal void ResetStride()
        {
            _plantL = _plantR = default;
            _leaping = _onFoot = _hasStride = false;
            _yield = 0f;
            LeaveGround();
            _travel = _acceleration = Vector3.zero;
            _airTime = _compression = _impactTime = _climbRate = _fallRate = 0f;
            _air = 0f;
        }

        public bool SteppingOver => _leaping && _barrier > 0f;
        private float _barrier;

        internal void Leap(float barrier)
        {
            _barrier = barrier;
            _leaping = true;
            _leadLeg = StepPhase < .5f ? -1f : 1f;
            _compression = 0f;
        }

        internal void Absorb(float drop)
        {
            _leaping = false;
            _compression = Mathf.Clamp01(Mathf.Sqrt(Mathf.Max(0f, drop) / 2.5f));
            _impactTime = 0f;
        }

        private void Weight(ref Pose p, float speed, bool holding, float dt)
        {
            float follow = 1f - Mathf.Exp(-5f * dt);
            _effort = Mathf.Lerp(_effort, _tired, follow);
            _strain = Mathf.Lerp(_strain, _load, follow);
            _limping = Mathf.Lerp(_limping, _hurt, follow);
            float contact = Ease(speed / 1.65f);
            float jog = GaitClips.RunWeight(speed) * (1f - _crouch);
            float sprint = Mathf.InverseLerp(PlayerCharacter.RunSpeed, PlayerCharacter.SprintSpeed, speed);
            float phase = StepPhase * 2f * Mathf.PI;
            float drive = Mathf.Cos(phase - .3f);
            float roll = Mathf.Sin(phase - .45f) * contact;
            Vector3 local = transform.InverseTransformDirection(_acceleration);
            Vector3 direction = transform.InverseTransformDirection(_travel).normalized;
            float forward = _onFoot ? direction.z : 1f;
            float brake = Mathf.Clamp(local.z * .37f, -7, 9);
            float turn = Mathf.Clamp(_turnRate / 330f, -1, 1) * contact;
            float stairs = Mathf.Clamp(_climbRate, -1, 1) * contact * (1f - _air);
            float lean = jog * (9f + 4f * sprint) * forward + brake + 6f * stairs + 7f * _strain + 8f * _effort + 4f * _limping;
            float bank = -Mathf.Clamp(local.x * .27f + 6f * turn + direction.x * contact * 4f, -10f, 10f);
            float twist = Mathf.Clamp(roll * (3f + 3f * jog) + 7f * turn, -11f, 11f);
            p.PelvisRot += new Vector3(.26f * lean, -twist, bank * .36f + roll * 1.6f);
            p.ChestRot += new Vector3(.74f * lean + _effort * Mathf.Sin(_time * 4.4f), twist * 1.7f, bank * .64f - roll * 2.7f);
            p.HeadRot += new Vector3(-lean * .63f + 5f * _effort, -.6f * twist, -.65f * bank);
            p.Pelvis.z += .0018f * brake - .028f * _strain;
            p.Pelvis.y += .065f * _crouch - .025f * _strain - .018f * _effort;
            if (_carry == Carry.Hung && _held != null && _act == BodyAction.None)
            {
                float burden = Mathf.InverseLerp(.2f, .52f, _hungDrop) * Ease(_take);
                p.ChestRot.z += 6f * burden;
                p.HeadRot.z -= 5f * burden;
                p.Pelvis.x -= .021f * burden;
                p.ArmL.z -= 8f * burden;
            }
            float limp = _limping * contact * Mathf.Max(0f, Mathf.Sin(phase + .45f));
            p.Pelvis.y -= .044f * limp;
            p.Pelvis.x += .03f * limp;
            p.ChestRot.z += 8f * limp;
            p.FootL.y += .026f * limp;
            // Shoulder swing precedes the elbow. On the backstroke open it, on the return fold it past the ribs.
            float bend = jog * (19f * Mathf.Sin(phase + .8f) - 7f * sprint);
            float swing = (1f - .32f * _strain - .18f * _limping) * (1f - .32f * Mathf.Abs(direction.x));
            void Arm(ref Vector3 upper, ref float elbow, float sign)
            {
                upper.x = upper.x * swing - jog * (5f + 6f * sprint) + 3f * _effort;
                upper.y += sign * (jog * (7f - 6f * drive * sign) - 3f * _effort);
                upper.z += sign * (Mathf.Abs(bank) * .55f + jog * (3f - sign * drive * 2.5f));
                elbow = Mathf.Clamp(elbow + sign * bend + jog * 6f - _strain * 11f, -127f, -4f);
            }
            Arm(ref p.ArmL, ref p.ForeL, -1f);
            if (!holding) Arm(ref p.ArmR, ref p.ForeR, 1f);
            FlightPose(ref p, holding, contact, dt);
            if (!_onFoot || dt <= 0f) return;
            if (_hasStride)
            {
                // A change of direction or of clip may put the leading leg on the opposite side.
                // Keep the swing continuous without delaying a controller input or a reach.
                float swingStep = (4.4f + .58f * speed) * dt;
                p.FootL = Vector3.MoveTowards(_previous.FootL, p.FootL, swingStep);
                p.FootR = Vector3.MoveTowards(_previous.FootR, p.FootR, swingStep);
                float sweep = (350f + 32f * speed) * dt;
                p.ArmL = Vector3.MoveTowards(_previous.ArmL, p.ArmL, sweep);
                p.ForeL = Mathf.MoveTowards(_previous.ForeL, p.ForeL, sweep);
                if (!holding)
                {
                    p.ArmR = Vector3.MoveTowards(_previous.ArmR, p.ArmR, sweep);
                    p.ForeR = Mathf.MoveTowards(_previous.ForeR, p.ForeR, sweep);
                }
            }
            _previous = p;
            _hasStride = true;
        }

        private void FlightPose(ref Pose p, bool holding, float moving, float dt)
        {
            if (!_lastGrounded)
            {
                _airTime += dt;
                if (_airTime < .09f && !_leaping) return;
                float rise = Mathf.Clamp01(_fallRate / 6f);
                float sink = Mathf.Clamp01(-_fallRate / 6f);
                float flight = 1f - rise - sink;
                float push = _leaping ? 1f - Ease(_airTime / .12f) : 0f;
                float k = Ease(_airTime / (_leaping ? .08f : .19f));
                // Leave the ground over the trailing toe. The raised knee leads the hips through the apex.
                float lead = _leadLeg == 0f ? 1f : _leadLeg;
                p.Pelvis.y -= push * .115f + flight * .046f;
                p.PelvisRot.y += lead * 8f * moving * k;
                p.ChestRot.x += 15f * push + 6f * flight - 3f * sink;
                p.ChestRot.y -= lead * 15f * moving * k;
                p.HeadRot.x += -9f * push + 9f * sink;
                Vector3 front = new Vector3(-.12f * lead, .09f + (rise * .14f + flight * .21f) * (1f + .47f * moving), .07f + .23f * moving + flight * .085f);
                Vector3 back = new Vector3(.12f * lead, .085f + flight * .25f + rise * .04f, -.06f - moving * .28f * (1f - sink));
                if (SteppingOver)
                {
                    float tuck = Ease(_airTime / .15f) * (1f - Ease((sink - .1f) / .62f));
                    p.PelvisRot.y += 15f * lead * tuck;
                    p.ChestRot.y -= 21f * lead * tuck;
                    p.ChestRot.x += 12f * tuck;
                    front.z += .1f * tuck;
                    back.y += .16f * tuck;
                    back.x += .13f * lead * tuck;
                    front.y += .12f * rise;
                }
                p.FootL = Vector3.Lerp(p.FootL, lead > 0 ? front : back, k);
                p.FootR = Vector3.Lerp(p.FootR, lead > 0 ? back : front, k);
                p.FootPitchL = Mathf.Lerp(p.FootPitchL, lead > 0 ? 8f - 12f * sink : 48f * (1f - sink), k);
                p.FootPitchR = Mathf.Lerp(p.FootPitchR, lead > 0 ? 48f * (1f - sink) : 8f - 12f * sink, k);
                float arms = -42f * rise - 25f * flight + 19f * sink;
                float split = moving * lead * (40f * rise + 32f * flight);
                p.ArmL = Vector3.Lerp(p.ArmL, new Vector3(arms + split, 3f, -18f - sink * 18f), k);
                if (!holding) p.ArmR = Vector3.Lerp(p.ArmR, new Vector3(arms - split, -3f, 18f + sink * 18f), k);
            }
            else
            {
                _airTime = 0f;
                if (_compression <= 0f) return;
                _impactTime += dt;
                float duration = .21f + .24f * _compression;
                float t = _impactTime / duration;
                float hit = _compression * Ease(t / .23f) * (1f - Ease((t - .23f) / .77f));
                p.Pelvis.y -= hit * .265f;
                p.Pelvis.z -= hit * .083f;
                p.PelvisRot.x += hit * 12f;
                p.ChestRot.x += hit * 25f;
                p.HeadRot.x -= hit * 14f;
                p.ArmL.z -= hit * 18f;
                if (!holding) p.ArmR.z += hit * 18f;
                if (t >= 1f) _compression = 0f;
            }
        }

        private struct FootPlant
        {
            public bool Down;
            public Vector3 At;
            public Quaternion Facing;
            public float Release;
        }

        private void Support(ref Pose p, float speed, bool grounded, float dt)
        {
            if (!_onFoot || !grounded || _seated || _climbing || _vaultWeight > 0f || _down || _dead ||
                _act != BodyAction.None && _act != BodyAction.Shoot && _act != BodyAction.Reload)
            {
                _plantL = _plantR = default;
                _yield = 0f;
                return;
            }
            if (dt <= 0f) return;
            float run = GaitClips.RunWeight(speed);
            float stance = Mathf.Lerp(Mathf.Lerp(.48f, .236f, run), .56f, _crouch);
            float side = Mathf.Abs(transform.InverseTransformDirection(_travel.normalized).x);
            stance *= 1f - .22f * side;
            bool pivot = speed <= .35f && Mathf.Abs(_turnRate) > 36f;
            float phase = pivot ? _turnPhase : StepPhase;
            if (pivot) stance = .5f;
            float right = Mathf.Repeat(phase + .5f, 1f);
            float leftY = _groundL, rightY = _groundR;
            // A filtered height is useful in flight, but lags a whole tread on a steep stair.
            if (GroundFeet && (speed > .35f || pivot))
            {
                if (!_plantL.Down && phase < stance) Probe(p.FootL, ref _underL, out leftY, out _);
                if (!_plantR.Down && right < stance) Probe(p.FootR, ref _underR, out rightY, out _);
            }
            Plant(ref _plantL, ref p.FootL, ref p.FootPitchL, _pitchL, leftY, phase, stance, pivot || speed > .35f, dt);
            Plant(ref _plantR, ref p.FootR, ref p.FootPitchR, _pitchR, rightY, right, stance, pivot || speed > .35f, dt);
            // Shift weight toward a distant stair rail before solving either leg. The
            // shoulder can then follow the hand without pulling a planted boot sideways.
            if (_onStairR || _onStairL)
            {
                bool nearRight = _onStairR;
                Vector3 hold = transform.InverseTransformPoint((nearRight ? _railR : _railL).Point);
                float load = Ease(RailWeight(nearRight)) * Mathf.InverseLerp(.58f, .72f, Mathf.Abs(hold.x));
                p.Pelvis.x += Mathf.Sign(hold.x) * .082f * load;
                p.Pelvis.y -= Mathf.InverseLerp(1.08f, .85f, hold.y) * .055f * load;
            }
            // Give the loaded leg room to bend. A completely straight leg has no reach left on a slope.
            float drop = _plantL.Down ? Give(p, p.FootL, _legL.localPosition) : 0f;
            if (_plantR.Down) drop = Mathf.Max(drop, Give(p, p.FootR, _legR.localPosition));
            // Begin bending the supporting knee as the other heel comes down.
            // Waiting for the first locked frame lowers the hips in a single tick.
            if (speed > .35f && _air < .18f)
            {
                if (phase > .82f) drop = Mathf.Max(drop, Prepare(p, p.FootL, _legL.localPosition, leftY, phase));
                if (right > .82f) drop = Mathf.Max(drop, Prepare(p, p.FootR, _legR.localPosition, rightY, right));
            }
            _yield = Mathf.Max(drop, _yield - dt * 1.15f);
            p.Pelvis.y -= _yield;
        }

        private static float Prepare(Pose p, Vector3 foot, Vector3 hip, float height, float phase)
        {
            foot.y = CharacterLayout.AnkleY + height;
            return Give(p, foot, hip) * Ease((phase - .82f) / .18f);
        }

        private static float Give(Pose p, Vector3 foot, Vector3 hip)
        {
            Vector3 h = p.Pelvis + Quaternion.Euler(p.PelvisRot) * hip;
            float across = new Vector2(foot.x - h.x, foot.z - h.z).sqrMagnitude;
            float reach = Mathf.Sqrt(Mathf.Max(.35f, .816f * .816f - across));
            return Mathf.Clamp(h.y - foot.y - reach, 0f, .245f);
        }

        private void Plant(ref FootPlant plant, ref Vector3 foot, ref float pitch, float slope, float height, float phase, float stance, bool stepping, float dt)
        {
            bool support = stepping && phase < stance && _air < .18f;
            if (plant.Down && Quaternion.Angle(plant.Facing, transform.rotation) > 55f) support = false;
            if (support && !plant.Down)
            {
                Vector3 contact = foot;
                Vector3 outward = transform.InverseTransformDirection(_travel.normalized);
                float behind = Vector3.Dot(outward, foot);
                // At a reversal the body may still be facing the old way. Land under the new line of travel.
                if (behind < -.03f) contact -= outward * (behind + .03f);
                contact.y = CharacterLayout.AnkleY + height;
                plant.At = transform.TransformPoint(contact);
                plant.Facing = transform.rotation * Quaternion.Euler(slope, 0, 0);
                plant.Release = 1f;
            }
            Vector3 at = transform.InverseTransformPoint(plant.At);
            float radius = at.x * at.x + at.z * at.z;
            if (radius > .58f * .58f || Mathf.Abs(at.y) > .44f) plant = default;
            plant.Down = support && plant.Release > 0f;
            if (!plant.Down) plant.Release = Mathf.MoveTowards(plant.Release, 0f, dt * 13f);
            if (plant.Release <= 0f) return;
            float k = Ease(plant.Release);
            foot = Vector3.Lerp(foot, at, k);
            pitch = Mathf.Lerp(pitch, slope, k);
        }

        private void SettleSoles()
        {
            if (_plantL.Down) _skin.SettleFoot(false, _plantL.At, _plantL.Facing);
            if (_plantR.Down) _skin.SettleFoot(true, _plantR.At, _plantR.Facing);
        }
    }
}
