using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// A bed as the rig sees it, in the space of its parent, which stands at the foot of the sleeper on the floor, its back to
    /// where the head lies (see <see cref="Art.Berth"/>).
    /// </summary>
    public struct Bedding
    {
        /// <summary>What is lain on: how high it is at the feet and how it slopes, and how much higher the head is held.</summary>
        public float Height, Pillow;

        public Quaternion Tilt;

        /// <summary>How far a back rest is raised, and how far the feet are drawn up.</summary>
        public float Recline, Drawn;

        /// <summary>Where somebody stands before they sit down on it, and the way they face there.</summary>
        public Vector3 Stand;

        public float Facing;

        /// <summary>How far behind that they sit.</summary>
        public float Back;

        /// <summary>Which of the ways to lie.</summary>
        public uint Way;
    }

    /// <summary>
    /// Going to bed: from standing beside it to sitting on its edge to lying on it, and back again. It is one line of poses, so
    /// whoever is called half way turns back from where they are.
    /// </summary>
    public sealed partial class HumanoidRig
    {
        /// <summary>The places on that line (<see cref="AnimateBed"/>).</summary>
        public const float BedStanding = 0f, BedSitting = 1f, BedLying = 2f;

        /// <summary>From here on the bed carries them.</summary>
        public const float OnBed = 0.6f;

        private static readonly Rest[] Asleep =
        {
            // One hand on the belly, the other arm along the side.
            new Rest
            {
                HandR = new Vector3(0.3f, 0.86f, 0.05f), ElbowR = new Vector3(1f, 0f, -0.1f), HandL = new Vector3(-0.03f, 1.09f, 0.24f), ElbowL = new Vector3(-1f, -0.2f, -0.5f),
                AnkleR = new Vector3(0.13f, 0.08f, 0.085f), KneeR = new Vector3(0.45f, 0f, 0.9f), AnkleL = new Vector3(-0.12f, 0.12f, 0.085f), KneeL = new Vector3(-0.7f, 0f, 0.7f),
                Head = new Vector3(3f, 20f, 3f), ToeR = 24f, ToeL = 22f
            },
            // Both hands on the belly, the head rolled the other way.
            new Rest
            {
                HandR = new Vector3(0.05f, 1.13f, 0.25f), ElbowR = new Vector3(1f, -0.2f, -0.5f), HandL = new Vector3(-0.06f, 1.03f, 0.235f), ElbowL = new Vector3(-1f, -0.2f, -0.5f),
                AnkleR = new Vector3(0.12f, 0.08f, 0.085f), KneeR = new Vector3(0.4f, 0f, 0.9f), AnkleL = new Vector3(-0.13f, 0.075f, 0.085f), KneeL = new Vector3(-0.4f, 0f, 0.9f),
                Head = new Vector3(2f, -30f, -4f), ToeR = 26f, ToeL = 28f
            },
            // Both arms loose at the sides, one knee fallen outward.
            new Rest
            {
                HandR = new Vector3(0.31f, 0.9f, 0.05f), ElbowR = new Vector3(1f, 0f, -0.1f), HandL = new Vector3(-0.29f, 0.84f, 0.05f), ElbowL = new Vector3(-1f, 0f, -0.1f),
                AnkleR = new Vector3(0.12f, 0.24f, 0.085f), KneeR = new Vector3(1f, 0f, 0.5f), AnkleL = new Vector3(-0.11f, 0.08f, 0.085f), KneeL = new Vector3(-0.4f, 0f, 0.9f),
                Head = new Vector3(3f, -12f, -2f), ToeR = 20f, ToeL = 26f
            }
        };

        /// <summary>In bed, or on the way into it or out of it.</summary>
        public bool Abed { get; private set; }

        /// <summary>The middle of the hips and of the head, for the scripted tour to measure how somebody lies.</summary>
        public Vector3 HipsPosition => _body.position;

        public Vector3 HeadCentre => _head.TransformPoint(new Vector3(0f, 0.11f, 0f));

        /// <summary>
        /// Poses the body on or beside <paramref name="bed"/>, in place of <see cref="Animate"/>: <paramref name="along"/> goes from
        /// <see cref="BedStanding"/> to <see cref="BedLying"/>.
        /// </summary>
        public void AnimateBed(in Bedding bed, float along, float dt)
        {
            if (_body == null || _dead) return;
            bool lay = Abed && _lying;
            Abed = true;
            _lying = along >= BedLying;
            _time += dt;
            _lastSpeed = 0f;
            _lastGrounded = true;
            PutBy();
            WearGear(along < OnBed);
            transform.localRotation = Quaternion.identity;
            transform.localPosition = Vector3.zero;
            if (_lying) LayAsleep(bed);
            else
            {
                bool down = along > BedSitting;
                if (down)
                {
                    LayAsleep(bed);
                    Take(_lieTo);
                    SitOn(bed, _riseLow);
                    ToBed(_riseLow, _lieTo, along - BedSitting, true);
                }
                else
                {
                    StandBy(bed, dt, _lieFrom);
                    SitOn(bed, _riseLow);
                    ToBed(_lieFrom, _riseLow, along, false);
                }
            }
            _skin?.Sync();
            _skin?.Curl(0.3f, 0.3f);
            if (!lay || !_lying) BoxLying();
            if (_face == null) return;
            _face.Asleep = _lying;
            _face.Update(dt, false, false);
        }

        private bool _lying;

        /// <summary>Back on their feet: what follows is <see cref="Animate"/> again.</summary>
        public void LeaveBed()
        {
            if (!Abed) return;
            Abed = _lying = false;
            WearGear(true);
            if (_face != null) _face.Asleep = _dozes;
            BoxUpright();
        }

        /// <summary>
        /// Died in bed or on the way there: the parent goes to the floor beside it (<paramref name="move"/>), and the body falls there
        /// from where it is. One that <paramref name="lay"/> already has nothing give under it.
        /// </summary>
        public void FallOutOfBed(System.Action move, bool lay)
        {
            Vector3 at = _body.position;
            Quaternion turn = _body.rotation;
            move();
            transform.localRotation = Quaternion.identity;
            transform.localPosition = Vector3.zero;
            _body.SetPositionAndRotation(at, turn);
            _crawling = lay;
            LeaveBed();
        }

        // ------------------------------------------------------------------ asleep in a seat

        private bool _dozes;
        private float _doze;

        /// <summary>Asleep where they sit: the eyes shut, the head sunk to one side.</summary>
        public void Doze(bool asleep)
        {
            _dozes = asleep;
            if (_face != null && !Abed) _face.Asleep = asleep;
        }

        private Pose Dozing(Pose p, float dt)
        {
            _doze = Mathf.MoveTowards(_doze, _dozes ? 1f : 0f, dt * 0.8f);
            if (_doze <= 0f) return p;
            float k = Ease(_doze);
            p.HeadRot += new Vector3(24f + Mathf.Sin(_time * 1.25f) * 1.2f, 10f, 9f) * k;
            p.ChestRot.x += 4f * k;
            return p;
        }

        /// <summary>Nobody takes to bed what they hold.</summary>
        private void PutBy()
        {
            _stowed = true;
            if (_held != null && _held.gameObject.activeSelf) _held.gameObject.SetActive(false);
        }

        /// <summary>Nor the bag at their hip: it would hang through a thin bed.</summary>
        private void WearGear(bool worn)
        {
            if (_gear != null && _gear.gameObject.activeSelf != worn) _gear.gameObject.SetActive(worn);
        }

        /// <summary>Lies on the bed and breathes.</summary>
        private void LayAsleep(in Bedding bed)
        {
            _lieTilt = bed.Tilt;
            // What is lain on gives a little; a skirt carries no weight, so whoever wears one lies that much deeper.
            _lieHeight = bed.Height - (_skirt ? 0.03f : 0.012f);
            System.Array.Clear(_lieUneven, 0, _lieUneven.Length);
            _lieBent = 0f;
            Rest way = Asleep[(int)(bed.Way % (uint)Asleep.Length)];
            if ((bed.Way & 8u) != 0u) way = Other(way);
            if (_skirt) way = LegsTogether(way);
            // Seven breaths a minute less than awake, the chest lifting the hands that lie on it.
            float breath = Mathf.Sin(_time * 1.25f);
            way.Chest.x += bed.Recline + breath * 0.8f + bed.Pillow * 45f;
            way.Head.x += bed.Pillow * 170f - breath * 0.6f - bed.Recline * 0.2f;
            if (bed.Recline > 0f)
            {
                // Sitting half up, the hands lie in the lap.
                way.HandR = new Vector3(0.12f, 0.86f, 0.2f);
                way.HandL = new Vector3(-0.1f, 0.9f, 0.22f);
                way.ElbowR = new Vector3(1f, 0f, -0.4f);
                way.ElbowL = new Vector3(-1f, 0f, -0.4f);
            }
            if (way.HandR.z > 0.15f) way.HandR.z += breath * 0.007f;
            if (way.HandL.z > 0.15f) way.HandL.z += breath * 0.007f;
            if (bed.Drawn > 0f)
            {
                // Too short to stretch out: both knees up, leaning against the back.
                way.AnkleR.y = bed.Drawn + 0.07f;
                way.AnkleL.y = bed.Drawn + 0.05f;
                way.KneeR = new Vector3(-0.35f, 0f, 1f);
                way.KneeL = new Vector3(-0.5f, 0f, 1f);
                way.ToeR = way.ToeL = 10f;
            }
            _rest = way;
            Lay(-1f, 0f);
        }

        /// <summary>The pose of somebody who stands beside the bed, as <see cref="Animate"/> would leave them.</summary>
        private void StandBy(in Bedding bed, float dt, Frame into)
        {
            transform.localPosition = bed.Stand;
            transform.localRotation = Quaternion.Euler(0f, bed.Facing, 0f);
            Pose p = Locomotion(0f, dt);
            Apply(PlantFeet(p, true, dt));
            TakeHere(into);
        }

        /// <summary>Sitting on the edge, the feet where they stood, the hands on the knees; low down with the knees up.</summary>
        private void SitOn(in Bedding bed, Frame into)
        {
            transform.localPosition = bed.Stand;
            transform.localRotation = Quaternion.Euler(0f, bed.Facing, 0f);
            // A bed on a slope is as high there as its plane is.
            Vector3 up = bed.Tilt * Vector3.up, on = bed.Stand + transform.localRotation * Vector3.back * bed.Back;
            float seat = Mathf.Max(0f, bed.Height - (up.x * on.x + up.z * on.z) / up.y - bed.Stand.y), low = Mathf.InverseLerp(0.4f, 0.05f, seat);
            var p = new Pose
            {
                Pelvis = new Vector3(0f, seat + 0.11f, -bed.Back),
                PelvisRot = new Vector3(Mathf.Lerp(2f, -12f, low), 0f, 0f),
                ChestRot = new Vector3(Mathf.Lerp(10f, 26f, low), 0f, 0f),
                HeadRot = new Vector3(6f, 0f, 0f),
                FootL = new Vector3(-(_hipX + 0.03f), CharacterLayout.AnkleY, 0.02f),
                FootR = new Vector3(_hipX + 0.04f, CharacterLayout.AnkleY, 0.06f),
                ArmL = new Vector3(Mathf.Lerp(-22f, -52f, low), 0f, -9f),
                ArmR = new Vector3(Mathf.Lerp(-22f, -52f, low), 0f, 9f),
                ForeL = Mathf.Lerp(-46f, -34f, low),
                ForeR = Mathf.Lerp(-46f, -34f, low)
            };
            Apply(p);
            TakeHere(into);
        }

        /// <summary>Takes a frame from the rig where it has been put for it, and puts the rig back.</summary>
        private void TakeHere(Frame into)
        {
            Take(into);
            into.Pelvis = Stage.InverseTransformPoint(_body.position);
            into.PelvisRot = Quaternion.Inverse(Stage.rotation) * _body.rotation;
            // The legs are set in the figure's own space, which is the stage's again once it is back.
            into.AnkleL = Stage.InverseTransformPoint(_footL.position);
            into.AnkleR = Stage.InverseTransformPoint(_footR.position);
            transform.localRotation = Quaternion.identity;
            transform.localPosition = Vector3.zero;
        }

        /// <summary>Between two poses of going to bed. Lying down, the legs come up over the edge first and the head arrives last.</summary>
        private void ToBed(Frame a, Frame b, float t, bool legsUp)
        {
            float body = Ease(t), arms = Ease(t * 1.15f - 0.1f), feet = legsUp ? Ease(t * 1.2f) : body;
            _body.localPosition = Vector3.Lerp(a.Pelvis, b.Pelvis, body);
            _body.localRotation = Quaternion.Slerp(a.PelvisRot, b.PelvisRot, body);
            // Doubled over a little on the way down or up, as a body has to be.
            float bend = Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI) * (legsUp ? 16f : 22f);
            Transform[] j = Joints;
            for (int i = 0; i < j.Length; i++) j[i].localRotation = Quaternion.Slerp(a.Joints[i], b.Joints[i], i < 2 ? body : arms);
            _chest.localRotation *= Quaternion.Euler(bend, 0f, 0f);
            _head.localRotation *= Quaternion.Euler(-bend * 0.4f, 0f, 0f);
            Step(_legL, _shinL, a.AnkleL, b.AnkleL, feet, legsUp);
            Step(_legR, _shinR, a.AnkleR, b.AnkleR, legsUp ? Ease(t * 1.2f - 0.12f) : feet, legsUp);
        }

        private void Step(Transform leg, Transform shin, Vector3 from, Vector3 to, float t, bool over)
        {
            Vector3 at = Vector3.Lerp(from, to, t);
            if (over) at.y = Mathf.Lerp(from.y, to.y, Mathf.Min(1f, t * 1.7f)) + Mathf.Sin(t * Mathf.PI) * 0.1f;
            StandLeg(leg, shin, at);
        }
    }
}
