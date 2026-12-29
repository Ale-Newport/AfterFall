using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// A body on the ground: falling, lying and getting up. Where it will lie is felt out when the fall begins (the slope
    /// under the back, the ground under each hand and heel) and again where it stops if it was thrown or dropped on the way,
    /// the limbs are laid on that with IK, and everything between is a blend from pose to pose, held clear of the ground.
    /// </summary>
    public sealed partial class HumanoidRig
    {
        /// <summary>Every joint at one moment: the pelvis in the parent's space, the others turned as they hang on each other.</summary>
        private sealed class Frame
        {
            public Vector3 Pelvis;
            public Quaternion PelvisRot;
            /// <summary>Where the ankles are, in the parent's space: feet stay where they stand while the body goes from pose to pose.</summary>
            public Vector3 AnkleL, AnkleR;
            public readonly Quaternion[] Joints = new Quaternion[14];
        }

        /// <summary>
        /// How a body comes to rest, for the right side up: points as sideways, up along the body and above the ground, for the hands and ankles
        /// in turn, with the way each elbow and knee points. Angles of the trunk and head are about the body's own axes.
        /// </summary>
        private struct Rest
        {
            public Vector3 HandR, ElbowR, HandL, ElbowL, AnkleR, KneeR, AnkleL, KneeL;
            public Vector3 Trunk, Chest, Head;
            public bool PalmDownR, PalmDownL;
            public float ToeR, ToeL;
        }

        /// <summary>How far the joints of the trunk run above the ground, lying on the back and on the face, and those of the limbs.</summary>
        private const float BackDepth = 0.12f, BellyDepth = 0.15f, LimbDepth = 0.05f;

        /// <summary>A hand higher than this rests on the body and not on the ground; and how much thicker the body is in protective gear (metres).</summary>
        private const float OnBody = 0.15f, GearDepth = 0.08f;

        private static readonly Rest[] OnBack =
        {
            // One arm thrown out, the other hand fallen on the belly, one knee dropped outward.
            new Rest
            {
                HandR = new Vector3(0.6f, 1.24f, 0.045f), ElbowR = new Vector3(0.2f, -1f, -0.1f), HandL = new Vector3(-0.06f, 1.12f, 0.27f), ElbowL = new Vector3(-1f, -0.2f, -0.55f),
                AnkleR = new Vector3(0.19f, 0.075f, 0.075f), KneeR = new Vector3(0.55f, 0f, 0.8f), AnkleL = new Vector3(-0.13f, 0.27f, 0.08f), KneeL = new Vector3(-1f, 0f, 0.2f),
                Trunk = new Vector3(0f, 3f, 0f), Chest = new Vector3(0f, -4f, 3f), Head = new Vector3(-6f, 34f, 5f), ToeR = 30f, ToeL = 28f
            },
            // Both arms loose at the sides, the head rolled the other way.
            new Rest
            {
                HandR = new Vector3(0.43f, 0.98f, 0.045f), ElbowR = new Vector3(1f, 0f, -0.1f), HandL = new Vector3(-0.56f, 1.5f, 0.05f), ElbowL = new Vector3(-0.4f, -1f, -0.1f),
                AnkleR = new Vector3(0.13f, 0.07f, 0.085f), KneeR = new Vector3(0.45f, 0f, 0.9f), AnkleL = new Vector3(-0.25f, 0.08f, 0.085f), KneeL = new Vector3(-0.6f, 0f, 0.8f),
                Trunk = new Vector3(0f, -3f, 0f), Chest = new Vector3(0f, 3f, -4f), Head = new Vector3(-8f, -44f, -4f), ToeR = 32f, ToeL = 26f
            }
        };

        private static readonly Rest[] OnFace =
        {
            // One arm crooked beside the head, the knee of that side drawn up, the other arm trailing.
            new Rest
            {
                HandR = new Vector3(0.36f, 1.68f, 0.065f), ElbowR = new Vector3(1f, -0.5f, 0.1f), HandL = new Vector3(-0.36f, 0.95f, 0.05f), ElbowL = new Vector3(-1f, 0f, 0.2f),
                AnkleR = new Vector3(0.36f, 0.3f, 0.085f), KneeR = new Vector3(1f, 0.2f, 0.12f), AnkleL = new Vector3(-0.15f, 0.07f, 0.1f), KneeL = new Vector3(-0.8f, 0f, -0.55f),
                Trunk = new Vector3(0f, 6f, 0f), Chest = new Vector3(4f, 3f, 4f), Head = new Vector3(-4f, 62f, 4f), PalmDownR = true, ToeR = 40f, ToeL = 58f
            },
            // Pitched over full length, one arm out ahead, one caught beside the ribs.
            new Rest
            {
                HandR = new Vector3(0.36f, 1.2f, 0.065f), ElbowR = new Vector3(1f, -0.3f, 0.35f), HandL = new Vector3(-0.42f, 1.8f, 0.065f), ElbowL = new Vector3(-1f, 0f, 0.1f),
                AnkleR = new Vector3(0.2f, 0.07f, 0.1f), KneeR = new Vector3(0.75f, 0f, -0.6f), AnkleL = new Vector3(-0.17f, 0.08f, 0.1f), KneeL = new Vector3(-0.8f, 0f, -0.6f),
                Trunk = new Vector3(0f, -4f, 0f), Chest = new Vector3(4f, -4f, -3f), Head = new Vector3(-4f, -66f, -4f), PalmDownR = true, PalmDownL = true, ToeR = 60f, ToeL = 52f
            }
        };

        private readonly Frame _lieFrom = new Frame(), _lieTo = new Frame();
        private Frame _lieVia = new Frame(), _lieNow = new Frame();
        private Transform[] _lieJoints;
        private Rest _rest;
        private Quaternion _lieTilt = Quaternion.identity;
        private float _lieHeight, _writhe;
        private bool _lieReady, _lieStill, _backpack;

        /// <summary>What the ground under each hand and ankle lies above the slope of the whole (right hand, left hand, right ankle, left ankle).</summary>
        private readonly float[] _lieUneven = new float[4];

        /// <summary>How far the trunk is bent up from the hips, because the head lies on the stone of a curb (degrees).</summary>
        private float _lieBent;

        /// <summary>Where the parent stood when the ground was felt out (nowhere if that was in the air), and at the last step.</summary>
        private Vector3 _lieAt, _lieWas;

        /// <summary>How far hips, trunk and limbs had come down when the body was given another place to lie.</summary>
        private Vector3 _lieShare;

        /// <summary>The ground the body lies on, in its parent's space: its height at the feet and its slope (the hit volume follows).</summary>
        public float LieHeight => _lieHeight;

        public Quaternion LieTilt => _lieTilt;

        /// <summary>Counts the times the ground was felt out: when it changes, the two above have.</summary>
        public int GroundsFelt { get; private set; }

        /// <summary>
        /// Where the ground is felt out. The pose itself is laid out in the figure's own space, which is the same (<see cref="BeginFall"/>
        /// sets it straight) until a car throws it: then the figure turns over in the air, and its legs have to go with it.
        /// </summary>
        private Transform Stage => transform.parent != null ? transform.parent : transform;

        private Transform[] Joints => _lieJoints ??= new[] { _chest, _head, _armL, _foreL, _wristL, _armR, _foreR, _wristR, _legL, _shinL, _footL, _legR, _shinR, _footR };

        /// <summary>A body used again, or raised from the dead: the next fall starts afresh.</summary>
        private void ForgetFall()
        {
            _lieReady = _lieStill = false;
            BoxUpright();
        }

        /// <summary>The body has been carried off while it fell: it is laid on the ground where it is now.</summary>
        public void LieHere()
        {
            if (!_lieReady || !(_dead || _down)) return;
            SurveyGround(_fallForward ? 1f : -1f);
            Lay(_fallForward ? 1f : -1f, 0f);
            Take(_lieTo);
            _lieStill = false;
        }

        // ------------------------------------------------------------------ frames

        private void Take(Frame f)
        {
            f.Pelvis = _body.localPosition;
            f.PelvisRot = _body.localRotation;
            f.AnkleL = transform.InverseTransformPoint(_footL.position);
            f.AnkleR = transform.InverseTransformPoint(_footR.position);
            Transform[] j = Joints;
            for (int i = 0; i < j.Length; i++) f.Joints[i] = j[i].localRotation;
        }

        private void Show(Frame f)
        {
            _body.localPosition = f.Pelvis;
            _body.localRotation = f.PelvisRot;
            Transform[] j = Joints;
            for (int i = 0; i < j.Length; i++) j[i].localRotation = f.Joints[i];
        }

        /// <summary>
        /// Between two frames: the hips by one share, the trunk by another, the limbs by a third (what is loose arrives last). The
        /// feet go straight from place to place, nothing goes into the ground, and the body rides on knees that reach it.
        /// </summary>
        private void Show(Frame a, Frame b, float hips, float trunk, float limbs)
        {
            _body.localPosition = Sink(a.Pelvis, b.Pelvis, hips);
            _body.localRotation = Quaternion.Slerp(a.PelvisRot, b.PelvisRot, trunk);
            Transform[] j = Joints;
            for (int i = 0; i < j.Length; i++) j[i].localRotation = Quaternion.Slerp(a.Joints[i], b.Joints[i], i < 2 ? trunk : limbs);
            Raise(Mathf.Max(Under(_body.position, BackDepth - 0.015f), Mathf.Max(Under(_chest.TransformPoint(new Vector3(0f, 0.3f, 0f)), BackDepth - 0.03f), Under(_head.TransformPoint(new Vector3(0f, 0.11f, 0f)), 0.09f))));
            Vector3 left = Sink(a.AnkleL, b.AnkleL, limbs), right = Sink(a.AnkleR, b.AnkleR, limbs);
            for (int pass = 0; pass < 2; pass++)
            {
                StandLeg(_legL, _shinL, left);
                StandLeg(_legR, _shinR, right);
                float knee = Mathf.Max(Under(_shinL.position, LimbDepth), Under(_shinR.position, LimbDepth));
                if (pass > 0 || knee < 0.004f) break;
                Raise(knee);
            }
            KeepArm(_armL, _foreL, _wristL);
            KeepArm(_armR, _foreR, _wristR);
        }

        /// <summary>From place to place, straight; off a bed over its edge first and down only then.</summary>
        private Vector3 Sink(Vector3 from, Vector3 to, float share)
        {
            Vector3 at = Vector3.Lerp(from, to, share);
            if (_offBed) at.y = Mathf.Lerp(from.y, to.y, share * share);
            return at;
        }

        private void Raise(float by)
        {
            if (by > 0f) _body.localPosition += new Vector3(0f, Mathf.Min(by, 0.5f), 0f);
        }

        private void StandLeg(Transform leg, Transform shin, Vector3 ankle) => LayLimb(leg, shin, transform.TransformPoint(ankle), leg.forward, true);

        /// <summary>An arm that would reach into the ground lies on it instead.</summary>
        private void KeepArm(Transform arm, Transform fore, Transform wrist)
        {
            float hand = Under(wrist.position, 0.05f), elbow = Under(fore.position, LimbDepth);
            if (hand <= 0f && elbow <= 0f) return;
            Vector3 up = transform.TransformDirection(_lieTilt * Vector3.up);
            Vector3 points = Vector3.ProjectOnPlane(fore.position - arm.position, up).normalized + up * (elbow > 0f ? 0.4f : 0f);
            LayLimb(arm, fore, wrist.position + up * Mathf.Max(0f, hand), points, false);
        }

        /// <summary>How far a point that should keep <paramref name="depth"/> above the ground is short of that.</summary>
        private float Under(Vector3 world, float depth)
        {
            Vector3 p = transform.InverseTransformPoint(world), n = _lieTilt * Vector3.up;
            return depth - (p.y - (_lieHeight - (n.x * p.x + n.z * p.z) / Mathf.Max(0.3f, n.y)));
        }

        // ------------------------------------------------------------------ the ground

        /// <summary>
        /// Feels out the ground the body will lie on: its slope along and across, how far the whole must come up, and what is
        /// left under the hands and heels. What is far above or below (a table, the edge of a roof) is not lain on.
        /// </summary>
        private void SurveyGround(float dir)
        {
            GroundsFelt++;
            _lieAt = _lieWas = Stage.position;
            if (!_lastGrounded || _dragged)
            {
                // Off the ground there is no telling what it will lie on: level at its feet, until it has landed.
                _lieAt = Vector3.positiveInfinity;
                _lieTilt = Quaternion.identity;
                _lieHeight = 0f;
                System.Array.Clear(_lieUneven, 0, _lieUneven.Length);
                _lieBent = 0f;
                return;
            }
            float feet = GroundAt(0f, 0.05f * dir, 0f), hips = GroundAt(0f, 0.9f * dir, feet), head = GroundAt(0f, 1.6f * dir, hips);
            float left = GroundAt(-0.35f, 0.9f * dir, hips), right = GroundAt(0.35f, 0.9f * dir, hips);
            // The body bridges a hollow and rests on a hump.
            float slope = Mathf.Atan2(head - feet, 1.55f) * Mathf.Rad2Deg, roll = Mathf.Atan2(right - left, 0.7f) * Mathf.Rad2Deg;
            _lieTilt = Quaternion.Euler(-Mathf.Clamp(slope, -38f, 38f) * dir, 0f, Mathf.Clamp(roll, -22f, 22f));
            float line = Mathf.Lerp(feet, head, 0.85f / 1.55f);
            _lieHeight = Mathf.Clamp(feet - (head - feet) * 0.05f / 1.55f, -0.3f, 0.3f) + Mathf.Clamp(Mathf.Max(hips, (left + right) * 0.5f) - line, -0.05f, 0.14f);
            // Whoever crawls goes on over the stones of a curb: the hands would jump.
            bool stones = !_crawls || _dead;
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = i == 0 ? _rest.HandR : i == 1 ? _rest.HandL : i == 2 ? _rest.AnkleR : _rest.AnkleL;
                if (p.z > OnBody)
                {
                    _lieUneven[i] = 0f;
                    continue;
                }
                float above = Above(p, dir, stones);
                // The fingers run on past the wrist: they lie on the curb it came down before, not in it.
                if (i < 2) above = Mathf.Max(above, Above(p + AlongForearm(p, i == 0 ? _rest.ElbowR : _rest.ElbowL, i == 0 ? 1f : -1f) * HandLength, dir, stones));
                _lieUneven[i] = Mathf.Clamp(above, -0.12f, 0.16f);
            }
            // The trunk hides the stone it lies across; a head would be half in it.
            _lieBent = stones ? Mathf.Max(StoneUnder(HeadAlong, dir), StoneUnder(HeadAlong + 0.09f, dir)) / HeadReach * Mathf.Rad2Deg : 0f;
        }

        /// <summary>The middle of the head: how far along the body it lies, and from the waist (metres).</summary>
        private const float HeadAlong = 1.57f, HeadReach = 0.56f;

        /// <summary>How high the stone of a curb is on the ground so far along the body.</summary>
        private float StoneUnder(float along, float dir)
        {
            if (Stones == null) return 0f;
            Vector3 at = OnGround(new Vector3(0f, along, 0f), dir, 0f);
            return GroundAt(at.x, at.z, at.y, true) - GroundAt(at.x, at.z, at.y);
        }

        /// <summary>From the wrist to the tips of the fingers (metres).</summary>
        private const float HandLength = 0.15f;

        /// <summary>How far the ground at a point of the lying body is above the slope it lies on, on request with the stone of a curb there.</summary>
        private float Above(Vector3 p, float dir, bool stones)
        {
            Vector3 at = OnGround(new Vector3(p.x, p.y, 0f), dir, 0f);
            return GroundAt(at.x, at.z, at.y, stones) - at.y;
        }

        /// <summary>Which way the forearm of an arm at rest runs on over the ground: sideways and along the body.</summary>
        private static Vector3 AlongForearm(Vector3 hand, Vector3 elbow, float side)
        {
            var shoulder = new Vector3(0.18f * side, CharacterLayout.PelvisY + CharacterLayout.WaistY + CharacterLayout.ShoulderY, 0f);
            var reach = new Vector3(hand.x - shoulder.x, hand.y - shoulder.y, 0f);
            float d = Mathf.Clamp(reach.magnitude, 0.08f, CharacterLayout.UpperArm + CharacterLayout.Forearm - 0.004f), bend = Mathf.Sqrt(Mathf.Max(0f, CharacterLayout.UpperArm * CharacterLayout.UpperArm - d * d * 0.25f));
            Vector3 out_ = Vector3.ProjectOnPlane(new Vector3(elbow.x, elbow.y, 0f), reach).normalized;
            Vector3 fore = hand - (shoulder + reach * 0.5f + out_ * bend);
            fore.z = 0f;
            return fore.normalized;
        }

        /// <summary>
        /// How high the stone of a curb is over the ground at a place (<see cref="StreetViews.StoneAt"/>), since rays go through it;
        /// null in a world without such streets.
        /// </summary>
        public static System.Func<Vector3, float> Stones;

        /// <summary>
        /// The height of the ground in the parent's space, or <paramref name="expected"/> where there is none within a step of that;
        /// with <paramref name="stones"/> that of the curb on it.
        /// </summary>
        private float GroundAt(float x, float z, float expected, bool stones = false)
        {
            Transform stage = Stage;
            Vector3 from = stage.TransformPoint(new Vector3(x, expected + 0.7f, z));
            if (!Physics.Raycast(from, Vector3.down, out RaycastHit hit, 1.6f, GroundMask, QueryTriggerInteraction.Ignore)) return expected;
            // Under a floor somebody has laid there is no telling.
            float stone = stones && Stones != null && hit.collider.gameObject.layer == Layers.Terrain ? Stones(hit.point) : 0f;
            return stage.InverseTransformPoint(hit.point + Vector3.up * stone).y;
        }

        /// <summary>A point given as sideways, along the body and above the ground, in the parent's space.</summary>
        private Vector3 OnGround(Vector3 p, float dir, float uneven) => _lieTilt * new Vector3(p.x, 0f, dir * p.y) + new Vector3(0f, _lieHeight + uneven, 0f) + _lieTilt * new Vector3(0f, p.z, 0f);

        // ------------------------------------------------------------------ lying

        private static Vector3 Other(Vector3 p) => new Vector3(-p.x, p.y, p.z);

        private static Rest Other(Rest r) => new Rest
        {
            HandR = Other(r.HandL), HandL = Other(r.HandR), ElbowR = Other(r.ElbowL), ElbowL = Other(r.ElbowR), AnkleR = Other(r.AnkleL), AnkleL = Other(r.AnkleR),
            KneeR = Other(r.KneeL), KneeL = Other(r.KneeR), Trunk = new Vector3(r.Trunk.x, -r.Trunk.y, -r.Trunk.z), Chest = new Vector3(r.Chest.x, -r.Chest.y, -r.Chest.z),
            Head = new Vector3(r.Head.x, -r.Head.y, -r.Head.z), PalmDownR = r.PalmDownL, PalmDownL = r.PalmDownR, ToeR = r.ToeL, ToeL = r.ToeR
        };

        /// <summary>Chooses how this body will lie and feels out the ground there; the pose it falls from is taken as it stands.</summary>
        private void BeginFall()
        {
            transform.localRotation = Quaternion.identity;
            transform.localPosition = Vector3.zero;
            float dir = _fallForward ? 1f : -1f;
            Vector3 at = Stage.position;
            // By who it is, or else by where it fell: two side by side do not lie alike.
            uint look = _lieSeed ?? unchecked((uint)(Mathf.FloorToInt(at.x * 7.3f) * 73856093 ^ Mathf.FloorToInt(at.z * 5.1f) * 19349663) + (uint)_variant * 83492791u);
            look = unchecked((look ^ look >> 15) * 0x85EBCA77u);
            look ^= look >> 13;
            _rest = WayToLie(look);
            Take(_lieFrom);
            SurveyGround(dir);
            // Those who lay already without being crawlers lay in a bed (FallOutOfBed).
            _offBed = _crawling && !_crawls;
            _fallPace = 1f;
            if (_crawling)
            {
                // It lay already: nothing gives under it, it only comes to rest.
                Take(_lieVia);
                _deathT = Mathf.Max(_deathT, Folded);
                _crawling = false;
                FallTo(dir);
                return;
            }

            // Half way the knees have given and the body folds over them, or sits back.
            Pose b = _shambling ? Shamble(0f, 0f) : Locomotion(0f, 0f);
            Pose via = b;
            if (_fallForward)
            {
                via.Pelvis = new Vector3(0f, CharacterLayout.PelvisY - 0.4f, 0.16f);
                via.PelvisRot = new Vector3(34f, 0f, 4f);
                via.ChestRot = new Vector3(16f, 6f, -5f);
                via.HeadRot = new Vector3(-22f, 0f, 0f);
                via.FootL = new Vector3(-(_hipX + 0.05f), CharacterLayout.AnkleY, -0.12f);
                via.FootR = new Vector3(_hipX + 0.05f, CharacterLayout.AnkleY, -0.02f);
                via.FootPitchL = via.FootPitchR = 34f;
                via.ArmL = new Vector3(-62f, 0f, -30f);
                via.ArmR = new Vector3(-54f, 0f, 34f);
                via.ForeL = -26f;
                via.ForeR = -34f;
            }
            else
            {
                // Thrown off its heels: the hips are already behind the feet, the arms are left in front.
                via.Pelvis = new Vector3(0.02f, CharacterLayout.PelvisY - 0.24f, -0.36f);
                via.PelvisRot = new Vector3(-30f, 0f, 5f);
                via.ChestRot = new Vector3(4f, 9f, -7f);
                via.HeadRot = new Vector3(26f, -6f, 0f);
                via.FootL = new Vector3(-(_hipX + 0.06f), CharacterLayout.AnkleY + 0.02f, 0.1f);
                via.FootR = new Vector3(_hipX + 0.07f, CharacterLayout.AnkleY + 0.07f, 0.2f);
                via.FootPitchL = -14f;
                via.FootPitchR = -28f;
                via.ArmL = new Vector3(-58f, 0f, -42f);
                via.ArmR = new Vector3(-42f, 0f, 52f);
                via.ForeL = -30f;
                via.ForeR = -44f;
            }
            Apply(Planted(via));
            Take(_lieVia);
            FallTo(dir);
        }

        private void FallTo(float dir)
        {
            Lay(dir, 0f);
            Take(_lieTo);
            // The longer the way off a bed or out of a tent, the longer it takes.
            if (_offBed) _fallPace = Mathf.Clamp(0.75f / Mathf.Max(0.1f, Vector3.Distance(_lieFrom.Pelvis, _lieTo.Pelvis)), 0.35f, 1f);
            _skin?.Sync();
            BoxLying();
            Show(_lieFrom);
            _lieShare = Vector3.zero;
            _lieReady = true;
            _lieStill = false;
        }

        /// <summary>
        /// Whether the body has stopped where its ground was felt out. A blow throws it on while it falls, and one struck in the
        /// air drops first: as soon as it no longer moves, the ground is felt out again there.
        /// </summary>
        private bool AtRest()
        {
            Vector3 at = Stage.position;
            bool moves = !_lastGrounded || (at - _lieWas).sqrMagnitude > 1e-6f;
            _lieWas = at;
            if (moves) return false;
            if ((at - _lieAt).sqrMagnitude > 4e-4f) LieAnew();
            return true;
        }

        /// <summary>Another place to lie: the fall goes on from the pose the body has now, or its end is played again.</summary>
        private void LieAnew()
        {
            float dir = _fallForward ? 1f : -1f;
            _deathT = Mathf.Min(_deathT, Landing);
            Take(_lieNow);
            SurveyGround(dir);
            Lay(dir, 0f);
            Take(_lieTo);
            _skin?.Sync();
            BoxLying();
            Show(_lieNow);
            if (_deathT <= Folded) return;
            (_lieVia, _lieNow) = (_lieNow, _lieVia);
            _lieShare = Landed(_deathT);
        }

        /// <summary>The share of a fall after which the knees have given and the body goes down.</summary>
        private const float Folded = 0.3f;

        /// <summary>The share after which it is about to touch the ground.</summary>
        private const float Landing = 0.55f;

        /// <summary>How far hips, trunk and limbs (x, y, z) have come from folded to lying at a moment of the fall.</summary>
        private static Vector3 Landed(float u)
        {
            float drop = Mathf.Clamp01((u - Folded) / 0.42f), late = Mathf.Clamp01((u - 0.34f) / 0.44f), loose = Mathf.Clamp01((u - 0.36f) / 0.56f);
            return new Vector3(drop * drop * (1.6f - 0.6f * drop), late * late * (3f - 2f * late), 1f - (1f - loose) * (1f - loose));
        }

        /// <summary>The same share for a body that had come <paramref name="had"/> of the way when it was given another place.</summary>
        private static float Onward(float share, float had) => (share - had) / (1f - had);

        /// <summary>
        /// Lays every joint where the body rests: hips and trunk along the ground, then each limb onto it. One that still lives
        /// is never quite still: <paramref name="life"/> 0..1.
        /// </summary>
        private void Lay(float dir, float life)
        {
            float slow = Mathf.Sin(_time * 1.9f + _variant), quick = Mathf.Sin(_time * 3.3f + _variant * 2f), claw = Mathf.Sin(_time * 5.1f);
            float breath = Mathf.Sin(_time * 2.2f) * life;
            Quaternion flat = _lieTilt * Quaternion.Euler(dir * 90f, 0f, 0f);
            _body.localPosition = OnGround(new Vector3(0f, CharacterLayout.PelvisY - 0.02f, dir > 0f ? BellyDepth : BackDepth), dir, 0f);
            _body.localRotation = flat * Quaternion.Euler(_rest.Trunk + new Vector3(0f, slow * 5f * life, 0f));
            _chest.localRotation = Quaternion.Euler(_rest.Chest + new Vector3(breath * 1.5f - dir * (3f * life + _lieBent), quick * 5f * life, slow * 4f * life));
            _head.localRotation = Quaternion.Euler(_rest.Head * (1f - 0.35f * life) + new Vector3((dir > 0f ? -16f : 14f) * life * (0.6f + 0.4f * slow), quick * 14f * life, claw * 3f * life));
            Transform own = transform;
            Vector3 World(Vector3 p, int limb) => own.TransformPoint(OnGround(p, dir, _lieUneven[limb]));
            // Which way an elbow or knee points: sideways, along the body, up from the ground.
            Vector3 Way(Vector3 v) => own.TransformDirection(_lieTilt * new Vector3(v.x, v.z, dir * v.y));
            LayLimb(_armR, _foreR, World(_rest.HandR + new Vector3(0.05f * claw, 0.06f * slow, 0.05f * Mathf.Max(0f, quick)) * life, 0), Way(_rest.ElbowR), false);
            LayLimb(_armL, _foreL, World(_rest.HandL + new Vector3(0.05f * slow, 0.05f * claw, 0.06f * Mathf.Max(0f, -quick)) * life, 1), Way(_rest.ElbowL), false);
            LayHand(true, Way(_rest.PalmDownR ? Vector3.back : Vector3.forward), _rest.HandR.z > OnBody);
            LayHand(false, Way(_rest.PalmDownL ? Vector3.back : Vector3.forward), _rest.HandL.z > OnBody);
            LayLimb(_legR, _shinR, World(_rest.AnkleR + new Vector3(0f, 0.05f * Mathf.Max(0f, slow), 0f) * life, 2), Way(_rest.KneeR), true);
            LayLimb(_legL, _shinL, World(_rest.AnkleL + new Vector3(0f, 0.07f * Mathf.Max(0f, -quick), 0f) * life, 3), Way(_rest.KneeL), true);
            _footR.localRotation = Quaternion.Euler(_rest.ToeR, 0f, 0f);
            _footL.localRotation = Quaternion.Euler(_rest.ToeL, 0f, 0f);
        }

        /// <summary>Two-bone IK in world space for a limb at rest: its end on <paramref name="end"/>, the joint between pointing towards <paramref name="points"/>.</summary>
        private static void LayLimb(Transform upper, Transform lower, Vector3 end, Vector3 points, bool leg)
        {
            float l1 = leg ? CharacterLayout.Thigh : CharacterLayout.UpperArm, l2 = leg ? CharacterLayout.Shin : CharacterLayout.Forearm;
            Vector3 root = upper.position, to = end - root;
            float d = Mathf.Clamp(to.magnitude, Mathf.Abs(l1 - l2) + 0.06f, l1 + l2 - 0.004f);
            Vector3 dir = to.sqrMagnitude > 1e-8f ? to.normalized : -upper.up;
            Vector3 pole = Vector3.ProjectOnPlane(points, dir);
            if (pole.sqrMagnitude < 1e-6f) pole = Vector3.ProjectOnPlane(upper.forward, dir);
            pole.Normalize();
            float a = Mathf.Acos(Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f));
            Vector3 middle = root + (dir * Mathf.Cos(a) + pole * Mathf.Sin(a)) * l1;
            float inner = Mathf.Acos(Mathf.Clamp((l1 * l1 + l2 * l2 - d * d) / (2f * l1 * l2), -1f, 1f)) * Mathf.Rad2Deg;
            // A knee points the way its toes do, an elbow away from the bend of the arm.
            Vector3 up = (root - middle).normalized, front = Vector3.ProjectOnPlane(leg ? pole : -pole, up);
            if (front.sqrMagnitude < 1e-8f) front = Vector3.ProjectOnPlane(upper.forward, up);
            upper.rotation = Quaternion.LookRotation(front, up);
            lower.localRotation = Quaternion.Euler(leg ? 180f - inner : inner - 180f, 0f, 0f);
        }

        /// <summary>
        /// A loose hand: along the forearm, palm the way it fell (on the body: towards it). One with the palm on the ground lies
        /// flat on it, however steeply the forearm comes down.
        /// </summary>
        private void LayHand(bool right, Vector3 palm, bool onBody)
        {
            Transform fore = right ? _foreR : _foreL, wrist = right ? _wristR : _wristL;
            wrist.localRotation = Quaternion.identity;
            Vector3 up = transform.TransformDirection(_lieTilt * Vector3.up), fingers = -fore.up;
            if (!onBody && Vector3.Dot(palm, up) < -0.5f)
            {
                Vector3 level = Vector3.ProjectOnPlane(fingers, up);
                if (level.sqrMagnitude > 0.01f) fingers = level;
            }
            if (Aim(right, fingers, onBody ? -up : palm, out Quaternion hand))
                TurnHand(fore, wrist, Quaternion.RotateTowards(wrist.rotation, hand, MaxHandTurn));
        }

        /// <summary>The knees give, the body goes down over them or sits back, and what is loose lands last.</summary>
        private void AnimateDeath(float dt)
        {
            bool rests = true;
            if (!_lieReady) BeginFall();
            else if (_lieStill && _dead) return;
            else rests = dt > 0f && AtRest();
            // While it is still thrown on it does not land: where it is by then, the ground may be another.
            float until = rests || _deathT > Landing ? 1f : Landing;
            _deathT = Mathf.Clamp(_deathT + dt * FallRate * _fallPace, 0f, until);
            float dir = _fallForward ? 1f : -1f, u = _deathT;
            if (u < 1f)
            {
                float give = Ease(u / 0.36f);
                if (u <= Folded) Show(_lieFrom, _lieVia, give, give, give);
                else
                {
                    Vector3 share = Landed(u);
                    Show(_lieVia, _lieTo, Onward(share.x, _lieShare.x), Onward(share.y, _lieShare.y), Onward(share.z, _lieShare.z));
                    // The trunk gives a little on landing.
                    float land = Mathf.Clamp01((u - 0.76f) / 0.24f);
                    if (land > 0f) _body.localPosition += new Vector3(0f, Mathf.Sin(land * Mathf.PI) * 0.018f, 0f);
                }
                _writhe = 0f;
            }
            else
            {
                _writhe = Mathf.MoveTowards(_writhe, _dead ? 0f : 1f, dt * (_dead ? 2.4f : 1.2f));
                Lay(dir, _writhe);
                if (_dead && _writhe <= 0f && rests) _lieStill = true;
            }
            _skin?.Sync();
            _skin?.Curl(0.34f, _heldItem.Length > 0 ? 0.6f : 0.3f);
            FitBoxes();
            // It is not posed again once it lies still, seen or not.
            if (_lieStill) _face?.Rest();
            else _face?.Update(dt, _dead, false);
        }

        private const float FallRate = 1.35f;

        private float _fallPace = 1f;
        private bool _offBed;

        // ------------------------------------------------------------------ getting up

        private readonly Frame _riseLow = new Frame(), _riseSquat = new Frame();
        private bool _riseReady;

        /// <summary>The two poses between lying and standing: pushed up on hands and knees, or sitting; then one foot under the body.</summary>
        private void BeginRise()
        {
            transform.localRotation = Quaternion.identity;
            transform.localPosition = Vector3.zero;
            if (!_lieReady) BeginFall();
            Take(_lieFrom);
            float dir = _fallForward ? 1f : -1f;
            Transform stage = Stage;
            Vector3 At(float x, float z, float h) => stage.TransformPoint(OnGround(new Vector3(x, dir * z, h), dir, 0f));
            Vector3 up = stage.TransformDirection(_lieTilt * Vector3.up), ahead = stage.forward, right = stage.right;
            if (_fallForward)
            {
                // Thighs upright over the knees, the arms straight under the shoulders, the head still hanging.
                _body.localPosition = OnGround(new Vector3(0f, 0.36f, 0.5f), dir, 0f);
                _body.localRotation = _lieTilt * Quaternion.Euler(68f, 0f, 0f);
                _chest.localRotation = Quaternion.Euler(10f, 6f, 0f);
                _head.localRotation = Quaternion.Euler(-20f, 14f, 8f);
                LayLimb(_legL, _shinL, At(-0.12f, -0.03f, 0.07f), ahead * 0.3f - up, true);
                LayLimb(_legR, _shinR, At(0.14f, 0.03f, 0.07f), ahead * 0.3f - up, true);
                _footL.localRotation = _footR.localRotation = Quaternion.Euler(20f, 0f, 0f);
                LayLimb(_armL, _foreL, At(-0.24f, 0.98f, 0.04f), -ahead - right * 0.4f, false);
                LayLimb(_armR, _foreR, At(0.26f, 0.9f, 0.04f), -ahead + right * 0.4f, false);
                LayHand(false, -up, false);
                LayHand(true, -up, false);
            }
            else
            {
                // Sitting up over drawn-in knees, one hand planted behind.
                _body.localPosition = OnGround(new Vector3(0f, 0.5f, 0.12f), dir, 0f);
                _body.localRotation = _lieTilt * Quaternion.Euler(2f, 0f, 0f);
                _chest.localRotation = Quaternion.Euler(20f, -8f, 4f);
                _head.localRotation = Quaternion.Euler(-8f, 10f, 4f);
                // In a skirt with the knees together: between two that fall apart its hem would hang down in shreds.
                float apart = _skirt ? 0.02f : 0.35f;
                LayLimb(_legL, _shinL, At(_skirt ? -0.08f : -0.15f, _skirt ? 0.03f : 0.06f, 0.08f), up - right * apart, true);
                LayLimb(_legR, _shinR, At(_skirt ? 0.08f : 0.17f, _skirt ? 0f : -0.02f, 0.08f), up + right * apart, true);
                _footL.localRotation = _footR.localRotation = Quaternion.Euler(-6f, 0f, 0f);
                LayLimb(_armR, _foreR, At(0.34f, -0.72f, 0.04f), -ahead, false);
                LayLimb(_armL, _foreL, At(-0.3f, -0.14f, 0.44f), -right - up, false);
                LayHand(true, -up, false);
                LayHand(false, -up, false);
            }
            Take(_riseLow);

            // On the balls of the feet with the trunk well forward, one hand just off the ground.
            Pose b = _shambling ? Shamble(0f, 0f) : Locomotion(0f, 0f);
            FindFooting(b);
            Pose squat = b;
            squat.Pelvis = new Vector3(0.02f, CharacterLayout.PelvisY - 0.43f, -0.16f);
            squat.PelvisRot = new Vector3(38f, 0f, 3f);
            squat.ChestRot = new Vector3(28f, 4f, -4f);
            squat.HeadRot = new Vector3(-38f, 0f, 6f);
            squat.FootL = new Vector3(-(_hipX + 0.05f), CharacterLayout.AnkleY, 0.12f);
            squat.FootR = new Vector3(_hipX + 0.05f, CharacterLayout.AnkleY + 0.05f, -0.2f);
            squat.FootPitchL = 0f;
            squat.FootPitchR = 38f;
            squat.ArmL = new Vector3(-54f, 6f, -14f);
            squat.ArmR = new Vector3(-66f, -4f, 12f);
            squat.ForeL = -38f;
            squat.ForeR = -14f;
            Apply(Planted(squat));
            Take(_riseSquat);
            Show(_lieFrom);
            _riseReady = true;
        }

        /// <summary>Getting up: onto hands and knees or up to sitting, a foot under the body, and straight.</summary>
        private void Rise(float t)
        {
            if (!_riseReady) BeginRise();
            if (t < 0.4f)
            {
                float k = Ease(t / 0.4f);
                Show(_lieFrom, _riseLow, k, k, Ease(t / 0.32f));
            }
            else if (t < 0.7f)
            {
                float k = Ease((t - 0.4f) / 0.3f);
                Show(_riseLow, _riseSquat, k, k, k);
            }
            else
            {
                Apply(Planted(_shambling ? Shamble(0f, 0f) : Locomotion(0f, 0f)));
                Take(_lieTo);
                float k = Ease((t - 0.7f) / 0.3f);
                Show(_riseSquat, _lieTo, k, k, k);
            }
        }
    }
}
