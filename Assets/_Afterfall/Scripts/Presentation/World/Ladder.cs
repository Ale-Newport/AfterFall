using Afterfall.Domain.Events;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// A fixed ladder the survivor can climb (the farm silo's caged ladder), with a landing at its top. Its
    /// frame: the origin on the rungs' centre line at the prop's ground level, +z out from the rungs toward a
    /// climber, +x along the rungs. Rungs every <see cref="Spacing"/> from <see cref="FirstRung"/> up to the
    /// landing's floor (<see cref="TopY"/>); the stiles go on above it as grab rails. It also works out where a
    /// climber's hands and feet go on it (<see cref="Limbs"/>).
    /// </summary>
    public sealed class Ladder : MonoBehaviour, IInteractable
    {
        /// <summary>Rung spacing (m).</summary>
        public const float Spacing = 0.3f;

        /// <summary>How far out from the rungs a climber's body (its feet's centre) is.</summary>
        public const float BodyOut = 0.36f;

        /// <summary>
        /// How much farther out a climber's body is over the last rungs. There the hands stay on the stiles while the shoulders
        /// pass them: close in, the arms would have to fold up and the fists would close before the uprights.
        /// </summary>
        public const float TopOut = 0.06f;

        /// <summary>How many rungs above a foot its opposite hand holds (the left hand climbs with the right foot).</summary>
        private const int HandRungs = 5;

        /// <summary>About how far above a climber's lower foot the shoulders are (for the hands' grip).</summary>
        private const float ShoulderUp = 1.36f;

        /// <summary>About how far out from the rungs a climber's shoulders are (leaning in a little).</summary>
        private const float ShoulderOut = 0.23f;

        /// <summary>Height of the lowest rung (local).</summary>
        public float FirstRung = 0.3f;

        /// <summary>The landing's floor (local), level with the top rung.</summary>
        public float TopY;

        /// <summary>Half the distance between the stiles.</summary>
        public const float HalfWidth = 0.22f;
        public const float RungRadius = .012f, StileRadius = .02f;
        public const int RodSides = 10;
        private const float RailStep = .21f;

        /// <summary>How high the stiles go (local): grab rails above the landing.</summary>
        public float StileTop;

        /// <summary>Where a climber stands on the landing after stepping off (local).</summary>
        public Vector3 Landing;

        private Vector3 _asked = new Vector3(0f, 1f, 0f);

        public string Prompt(GameController gc)
        {
            if (gc.Player.Climbing) return null;
            _asked = transform.InverseTransformPoint(gc.Player.transform.position);
            return NearTop(gc.Player.transform.position) ? "[E] Climb down the ladder" : "[E] Climb the ladder";
        }

        public void Interact(GameController gc)
        {
            if (gc.Player.Climbing) return;
            Vector3 p = transform.InverseTransformPoint(gc.Player.transform.position);
            bool top = NearTop(gc.Player.transform.position);
            float reach = top ? new Vector2(p.x - Landing.x, p.z - Landing.z).magnitude : new Vector2(p.x, p.z - BodyOut).magnitude;
            if (reach > 2.2f || (!top && p.y > FirstRung + 1.2f))
            {
                gc.Toast("Step up to the foot of the ladder, or to the top of it, to climb.", Severity.Warning);
                return;
            }
            gc.Player.StartClimb(this, top);
        }

        public bool HoldToInteract => false;
        public void InteractHeld(GameController gc, float dt) { }
        public bool PrimaryHarvests => false;
        public Vector3 FocusPoint => transform.TransformPoint(new Vector3(0f, Mathf.Clamp(_asked.y + 1f, FirstRung, StileTop), 0.1f));

        /// <summary>True when <paramref name="position"/> (feet, world) is up on the landing rather than at the foot.</summary>
        public bool NearTop(Vector3 position) => transform.InverseTransformPoint(position).y > TopY - 0.6f;

        /// <summary>Where a climber's feet are (world) when their lower foot is <paramref name="y"/> up the ladder (local).</summary>
        public Vector3 Stance(float y) => transform.TransformPoint(new Vector3(0f, y, BodyOut + TopOut * AtStiles(y)));

        /// <summary>How far a climber whose lower foot is <paramref name="y"/> up has come from the rungs onto the stiles with the hands (0..1): they lean back from them there.</summary>
        public float AtStiles(float y) => Mathf.SmoothStep(0f, 1f, (y - TopY + 1.5f) / 0.5f);

        /// <summary>Facing the rungs.</summary>
        public Quaternion Facing => Quaternion.LookRotation(Flat(-transform.forward));

        /// <summary>The standing spot on the landing (world) and the way a climber faces there after stepping off (along the landing).</summary>
        public Vector3 LandingPoint => transform.TransformPoint(Landing);

        public Quaternion LandingFacing => Quaternion.LookRotation(Flat(transform.TransformPoint(Landing) - Stance(TopY)));

        /// <summary>The ground under the foot of the ladder (local height), found once when a climb starts.</summary>
        public float GroundY()
        {
            Vector3 from = Stance(1.2f);
            if (Physics.Raycast(from, Vector3.down, out RaycastHit hit, 3f, Layers.SolidMask, QueryTriggerInteraction.Ignore))
                return Mathf.Clamp(transform.InverseTransformPoint(hit.point).y, -0.6f, FirstRung - 0.05f);
            return 0f;
        }

        /// <summary>
        /// Where the hands and feet go when the climber's lower foot is <paramref name="y"/> up the ladder (local):
        /// the feet stand on alternate rungs, one stepping two rungs up while the other stays, and each hand holds
        /// a rung five above the foot opposite it, moving with that foot (the stiles above the top rung). Below the
        /// first rung a foot stands on the ground at <paramref name="ground"/>. Ankles and hand holds are world space.
        /// </summary>
        public void Limbs(float y, float ground, out Vector3 ankleL, out Vector3 ankleR, out HandHold handL, out HandHold handR)
        {
            float s = (y - FirstRung) / Spacing + 1f;
            // The climber faces the rungs (-z), so their left is +x.
            ankleL = Foot(s, 0, ground, 1f);
            ankleR = Foot(s, 1, ground, -1f);
            handL = Hand(s, 1, 1f);
            handR = Hand(s, 0, -1f);
        }

        /// <summary>
        /// The starting rung that the foot with <paramref name="parity"/> (0 left, 1 right) is
        /// on at stage <paramref name="s"/>, and how far through a step it is (0 planted, 0..1 moving).
        /// </summary>
        private static float Step(float s, int parity, out float swing)
        {
            float u = (s - parity) * 0.5f;
            float m = Mathf.Floor(u), f = u - m;
            swing = f < 0.5f ? 0f : (f - 0.5f) * 2f;
            return parity + 2f * m;
        }

        private Vector3 Foot(float s, int parity, float ground, float side)
        {
            float rung = Step(s, parity, out float swing) + 2f * Mathf.SmoothStep(0f, 1f, swing);
            float h = Mathf.Clamp(FirstRung + rung * Spacing, ground, TopY);
            float lift = Mathf.Sin(swing * Mathf.PI);
            // The ball of the foot on the rung, the ankle above and behind it; a moving foot swings out round the rung.
            return transform.TransformPoint(new Vector3(side * 0.11f, h + 0.095f + lift * 0.05f, 0.12f + lift * 0.1f));
        }

        // A shorter stride on the grab rails keeps the next hold within reach as the torso leans
        // back. On the final pair of steps both hands have reached the ends and stay there.
        private float GripHeight(float rung)
        {
            float h = FirstRung + rung * Spacing;
            if (h <= TopY) return h;
            float above = (h - TopY) / Spacing;
            return Mathf.RoundToInt(above) >= 4 ? StileTop - .08f : TopY + above * RailStep;
        }

        private HandHold Hand(float s, int parity, float side)
        {
            float from = Step(s, parity, out float swing) + HandRungs;
            float start = GripHeight(from), end = GripHeight(from + 2f);
            float h = Mathf.Lerp(start, end, Mathf.SmoothStep(0f, 1f, swing));
            float stile = Mathf.Clamp01((h - TopY) / RailStep);
            float lift = Mathf.Sin(swing * Mathf.PI) * Mathf.Clamp01((end - start) / Spacing);
            float pull = .06f * lift;
            float lateral = Mathf.Lerp(0.15f, HalfWidth, stile);
            var local = new Vector3(side * lateral, h, pull);
            // On a rung, an overhand grip: the fingers go on from the forearm (the reach from about where the
            // shoulder is) over the rung, the palm onto it: down for a rung at shoulder height, toward the
            // ladder for one overhead. On a stile the palm faces in and the fingers go round it.
            float y = FirstRung + (s - 1f) * Spacing;
            Vector3 reach = local - new Vector3(side * 0.18f, y + ShoulderUp, ShoulderOut);
            // Lead the reach upward so a folded elbow can stay below the wrist.
            Vector2 f = new Vector2(reach.y + .23f, reach.z).normalized;
            Vector3 rungFingers = new Vector3(0f, f.x, f.y);
            // Roll around the fingers, keeping them in the plane of the reach during the transfer.
            Vector3 fingers = Vector3.Slerp(rungFingers, Vector3.back, stile);
            Vector3 palm = Vector3.Slerp(Vector3.Cross(fingers, Vector3.right), -side * Vector3.right, stile);
            return new HandHold(transform.TransformPoint(local), transform.TransformDirection(palm), transform.TransformDirection(fingers))
            {
                Stile = stile,
                Release = Mathf.SmoothStep(0f, 1f, lift * 1.6f)
            };
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward;
        }
    }
}
