using System.Collections.Generic;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The uncommon infected as bodies: the same models, changed so that each can be told apart at a glance. One drags itself
    /// along on its arms, one is swollen, one is thin, pale and upright, three wear the gear they died in.
    /// </summary>
    public sealed partial class HumanoidRig
    {
        /// <summary>What sets an infected body apart from the usual ones.</summary>
        public enum BodyKind
        {
            Usual,
            Crawler,
            Bloated,
            Screamer,
            Police,
            Soldier,
            Fire,

            /// <summary>One of the living: a soldier on duty, and a volunteer (see <see cref="PutOnDuty"/>).</summary>
            Guard,
            Aid
        }

        /// <summary>A bone that gear hangs on: how the gear is turned and sized there. Taken while the model stands at rest.</summary>
        private struct Peg
        {
            public string Part;
            public Transform Bone;
            public Quaternion Turn;
            public float Size;
        }

        private BodyKind _kind;
        private Peg[] _pegs;
        private readonly List<GameObject> _kit = new List<GameObject>();
        private Dictionary<string, Transform> _bones;
        private bool _crawls, _crawling;
        private float _girth;

        /// <summary>It lies, gets up or crawls: struck from above, and nowhere near the height of a face.</summary>
        public bool Low => IsDown || _crawls;

        private void TakePegs(Transform model)
        {
            _bones = new Dictionary<string, Transform>();
            foreach (Transform t in model.GetComponentsInChildren<Transform>(true)) _bones[t.name] = t;
            Peg At(string part, string bone, string towards = null)
            {
                Transform b = _bones[bone];
                Quaternion turn = transform.rotation;
                if (towards != null) turn = Quaternion.FromToRotation(transform.up, _bones[towards].position - b.position) * turn;
                return new Peg { Part = part, Bone = b, Turn = Quaternion.Inverse(b.rotation) * turn, Size = model.lossyScale.x / Mathf.Max(1e-5f, b.lossyScale.x) };
            }
            _pegs = new[]
            {
                At("Head", "head"), At("Chest", "spine_03"), At("Hips", "pelvis"), At("UpperArm", "upperarm_l", "lowerarm_l"), At("UpperArm", "upperarm_r", "lowerarm_r"),
                At("Forearm", "lowerarm_l", "hand_l"), At("Forearm", "lowerarm_r", "hand_r")
            };
        }

        /// <summary>Makes the body one of a kind: its gear and girth, and how it moves. What the last one had is taken off.</summary>
        public void Become(BodyKind kind)
        {
            bool crawls = kind == BodyKind.Crawler;
            if (crawls != _crawls) _crawling = false;
            _crawls = crawls;
            _breath = _screams = 0f;
            if (_face != null) _face.Gape = 0f;
            if (kind != _kind)
            {
                _kind = kind;
                foreach (GameObject part in _kit)
                {
                    _renderers.Remove(part.GetComponent<Renderer>());
                    Destroy(part);
                }
                _kit.Clear();
                if (_pegs != null && (kind == BodyKind.Police || kind == BodyKind.Soldier || kind == BodyKind.Fire)) PutOn(MeshFactory.InfectedKit(kind));
            }
            SetGirth(kind == BodyKind.Bloated ? 1f : kind == BodyKind.Screamer ? -0.5f : 0f);
        }

        private void PutOn(CharacterModel kit)
        {
            foreach (Peg peg in _pegs)
                foreach (KeyValuePair<CharacterSurface, Mesh> piece in kit.PartsOf(peg.Part))
                {
                    GameObject go = Shapes.Mesh(peg.Bone, "Kit " + peg.Part, piece.Value, MaterialLibrary.HoldsLamp(Material(piece.Key)), Vector3.zero, peg.Turn);
                    go.transform.localScale = Vector3.one * peg.Size;
                    go.layer = gameObject.layer;
                    var r = go.GetComponent<Renderer>();
                    r.enabled = _visible;
                    _renderers.Add(r);
                    _kit.Add(go);
                }
        }

        /// <summary>What swells or wastes on one bone: how much wider (across, front to back) at a girth of 1, and the depth of flesh before and behind it (metres).</summary>
        private readonly struct Flesh
        {
            public readonly string Bone;
            public readonly float Wide, Deep, Front, Back;

            public Flesh(string bone, float wide, float deep, float front = 0f, float back = 0f)
            {
                Bone = bone;
                Wide = wide;
                Deep = deep;
                Front = front;
                Back = back;
            }
        }

        // The belly is the fullest; hips and chest go along with it, so that a shirt keeps its trousers.
        private static readonly Flesh[] Fleshes =
        {
            new Flesh("pelvis", 0.27f, 0.4f, 0.11f, 0.12f), new Flesh("spine_01", 0.33f, 0.5f, 0.12f, 0.09f), new Flesh("spine_02", 0.31f, 0.49f, 0.13f, 0.09f),
            new Flesh("spine_03", 0.17f, 0.3f, 0.13f, 0.12f), new Flesh("neck_01", 0.16f, 0.16f),
            new Flesh("thigh_l", 0.27f, 0.27f), new Flesh("thigh_r", 0.27f, 0.27f), new Flesh("calf_l", 0.1f, 0.1f), new Flesh("calf_r", 0.1f, 0.1f),
            new Flesh("upperarm_l", 0.2f, 0.2f), new Flesh("upperarm_r", 0.2f, 0.2f), new Flesh("lowerarm_l", 0.1f, 0.1f), new Flesh("lowerarm_r", 0.1f, 0.1f)
        };

        /// <summary>
        /// The bones of <see cref="Fleshes"/> as the skin follows them: each a child of its bone with nothing hanging on it, so that
        /// it is widened without moving, widening or shearing the rest of the body. Made for the first body that needs them.
        /// </summary>
        private Transform[] _flesh;
        private Vector3 _headAt;

        private void LoosenFlesh()
        {
            _flesh = new Transform[Fleshes.Length];
            for (int i = 0; i < _flesh.Length; i++)
            {
                _flesh[i] = new GameObject(Fleshes[i].Bone + "_flesh").transform;
                _flesh[i].SetParent(_bones[Fleshes[i].Bone], false);
            }
            _headAt = _bones["head"].localPosition;
            foreach (SkinnedMeshRenderer r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Transform[] bones = r.bones;
                for (int i = 0; i < bones.Length; i++)
                    for (int k = 0; k < _flesh.Length; k++)
                        if (bones[i] == _flesh[k].parent) bones[i] = _flesh[k];
                r.bones = bones;
            }
        }

        /// <summary>
        /// How stout the body is: 0 as modelled, 1 swollen, below 0 wasted away. Flesh cannot grow into the ground: on a body that
        /// lies there it all rises on the upper side.
        /// </summary>
        private void SetGirth(float g)
        {
            if (_bones == null || Mathf.Approximately(g, _girth)) return;
            _girth = g;
            if (_flesh == null) LoosenFlesh();
            // Standing, half of what the back would gain goes to the belly.
            float faceUp = _dead ? _chest.forward.y : 0.5f, lies = Mathf.Abs(faceUp);
            for (int i = 0; i < _flesh.Length; i++)
            {
                Flesh f = Fleshes[i];
                float deep = f.Deep * g;
                _flesh[i].localScale = new Vector3(1f + f.Wide * g, 1f, 1f + deep);
                _flesh[i].localPosition = new Vector3(0f, 0f, deep * lies * (faceUp > 0f ? f.Back : -f.Front));
            }
            // The thin one has a long neck and long arms.
            float thin = Mathf.Max(0f, -g);
            _bones["head"].localPosition = _headAt * (1f + 0.3f * thin);
            _flesh[4].localScale = Vector3.Scale(_flesh[4].localScale, new Vector3(1f, 1f + 0.3f * thin, 1f));
            _bones["upperarm_l"].localScale = _bones["upperarm_r"].localScale = Vector3.one * (1f + 0.2f * thin);
        }

        // ------------------------------------------------------------------ the swollen one

        /// <summary>Seconds after its death until a swollen body has burst and sunk in.</summary>
        public const float FesterSeconds = Afterfall.Domain.AI.GasCloud.SwellSeconds + 0.4f;

        /// <summary>A swollen body <paramref name="seconds"/> after it fell: it fills, faster and faster, and then it is empty.</summary>
        public void Fester(float seconds)
        {
            if (_kind != BodyKind.Bloated) return;
            float fill = Mathf.Clamp01(seconds / Afterfall.Domain.AI.GasCloud.SwellSeconds), empty = Mathf.Clamp01((seconds - Afterfall.Domain.AI.GasCloud.SwellSeconds) / 0.25f);
            float full = 1f + 0.55f * fill * fill + 0.05f * fill * Mathf.Sin(seconds * (14f + 20f * fill));
            SetGirth(Mathf.Lerp(full, -0.35f, Ease(empty)));
        }

        // ------------------------------------------------------------------ gaits and gestures

        private float _breath, _screams;

        /// <summary>How far a screamer has filled its lungs (0: it does not).</summary>
        public void DrawBreath(float share) => _breath = share;

        /// <summary>It screams.</summary>
        public void Scream()
        {
            _breath = 0f;
            _screams = ScreamSeconds;
            _swing = -1f;
        }

        private const float ScreamSeconds = 1.5f;

        /// <summary>The usual shamble as a body of this kind carries itself.</summary>
        private Pose AsKind(Pose p, float speed, float dt)
        {
            switch (_kind)
            {
                case BodyKind.Bloated: return Waddle(p, speed);
                case BodyKind.Screamer: return Stalk(p, dt);
                case BodyKind.Police:
                case BodyKind.Soldier:
                case BodyKind.Fire:
                    // The plates hold the back straighter.
                    p.ChestRot.x -= 9f;
                    p.HeadRot.x += 7f;
                    return p;
                default: return p;
            }
        }

        /// <summary>Legs apart, leaning back against the weight in front, rolling from foot to foot, the arms held off by the sides.</summary>
        private Pose Waddle(Pose p, float speed)
        {
            float roll = Mathf.Sin(_limpGait * Mathf.PI * 2f) * Mathf.Clamp01(speed / 0.8f), heave = Mathf.Sin(_time * 1.6f + _variant);
            p.PelvisRot = new Vector3(-3f, p.PelvisRot.y, p.PelvisRot.z * 0.5f + roll * 7f);
            p.ChestRot = new Vector3(4f + heave * 2f, p.ChestRot.y * 0.6f, -roll * 5f);
            p.HeadRot = new Vector3(-6f + heave * 2f, p.HeadRot.y, p.HeadRot.z * 0.7f);
            p.FootL.x -= 0.055f;
            p.FootR.x += 0.055f;
            p.ArmL = new Vector3(-12f + roll * 10f, 0f, -36f - heave * 2f);
            p.ArmR = new Vector3(-16f + roll * 10f, 0f, 36f + heave * 2f);
            p.ForeL = -26f;
            p.ForeR = -30f;
            return p;
        }

        /// <summary>Upright and stiff with its hands drawn up; it throws the head back for a breath and forward for the scream.</summary>
        private Pose Stalk(Pose p, float dt)
        {
            float twitch = Mathf.Sin(_time * 2.7f + _variant) * Mathf.Sin(_time * 1.1f);
            p.PelvisRot.x = 2f;
            p.ChestRot = new Vector3(6f, p.ChestRot.y, twitch * 3f);
            p.HeadRot = new Vector3(-4f, twitch * 12f, 13f + twitch * 5f);
            p.ArmL = new Vector3(-20f, 0f, -7f);
            p.ArmR = new Vector3(-24f, 0f, 7f);
            p.ForeL = -92f + twitch * 6f;
            p.ForeR = -100f - twitch * 6f;
            if (_breath > 0f)
            {
                float k = Ease(_breath * 1.25f), shake = Mathf.Sin(_time * 34f) * _breath;
                Pose b = p;
                b.ChestRot = new Vector3(-24f + shake, 0f, 0f);
                b.HeadRot = new Vector3(-26f, shake * 2f, 0f);
                b.ArmL = new Vector3(-12f, 0f, -64f + shake);
                b.ArmR = new Vector3(-12f, 0f, 64f - shake);
                b.ForeL = b.ForeR = -58f;
                b.Pelvis.y += 0.02f;
                p = Blend(p, b, k);
            }
            if (_screams > 0f)
            {
                _screams = Mathf.Max(0f, _screams - dt);
                float since = ScreamSeconds - _screams, k = Ease(since / 0.12f) * Ease(_screams / 0.3f), shake = Mathf.Sin(_time * 47f) * 1.6f;
                Pose s = p;
                s.PelvisRot.x = 10f;
                s.ChestRot = new Vector3(30f + shake, 0f, shake);
                s.HeadRot = new Vector3(-38f + shake, 0f, shake);
                s.ArmL = new Vector3(34f, 0f, -34f + shake);
                s.ArmR = new Vector3(34f, 0f, 34f - shake);
                s.ForeL = s.ForeR = -24f;
                s.Pelvis += new Vector3(0f, -0.05f, 0.04f);
                p = Blend(p, s, k);
            }
            if (_face != null) _face.Gape = _screams > 0.15f ? 1f : _breath > 0f ? 0.35f + 0.3f * _breath : 0f;
            return p;
        }

        // ------------------------------------------------------------------ the crawling one

        /// <summary>Metres a crawling body covers with one pull of each arm.</summary>
        private const float CrawlStride = 0.84f;

        private float _crawlIn, _crawled;
        private Quaternion _crawlTilt = Quaternion.identity;
        private float _crawlHeight;

        private static readonly Rest OnArms = new Rest
        {
            HandR = new Vector3(0.25f, 1.55f, 0.055f), ElbowR = new Vector3(1f, -0.25f, 0.6f), HandL = new Vector3(-0.25f, 1.55f, 0.055f), ElbowL = new Vector3(-1f, -0.25f, 0.6f),
            AnkleR = new Vector3(0.13f, 0.06f, 0.1f), KneeR = new Vector3(0.8f, 0f, -0.6f), AnkleL = new Vector3(-0.2f, 0.12f, 0.1f), KneeL = new Vector3(-0.9f, 0f, -0.45f),
            Trunk = new Vector3(-3f, 0f, 0f), Chest = new Vector3(-19f, 0f, 0f), Head = new Vector3(-38f, 0f, 7f), PalmDownR = true, PalmDownL = true, ToeR = 60f, ToeL = 52f
        };

        /// <summary>Along the ground on its arms, the legs dragged behind. False for a body that walks.</summary>
        private bool AnimateCrawl(float speed, float dt)
        {
            if (!_crawls) return false;
            _fallForward = true;
            transform.localRotation = Quaternion.identity;
            if (!_crawling)
            {
                // From where it lies, or at once if it has not been seen before.
                _crawlIn = _lieReady ? 0f : 1f;
                if (_lieReady) Take(_riseLow);
                _rest = OnArms;
                SurveyGround(1f);
                _crawlTilt = _lieTilt;
                _crawlHeight = _lieHeight;
                _crawled = 0f;
                _crawling = true;
                ForgetFall();
            }
            _phase = Mathf.Repeat(_phase + speed * dt / CrawlStride, 1f);
            _crawled += speed * dt;
            if (_crawled > 0.3f)
            {
                _crawled = 0f;
                Quaternion tilt = _lieTilt;
                float height = _lieHeight;
                SurveyGround(1f);
                _crawlTilt = _lieTilt;
                _crawlHeight = _lieHeight;
                _lieTilt = tilt;
                _lieHeight = height;
            }
            _lieTilt = Quaternion.Slerp(_lieTilt, _crawlTilt, dt * 5f);
            _lieHeight = Mathf.Lerp(_lieHeight, _crawlHeight, dt * 5f);

            float moves = Mathf.Clamp01(speed / 0.3f), pull = Mathf.Sin(_phase * Mathf.PI * 2f) * moves, loll = Mathf.Sin(_time * 0.8f + _variant * 2f);
            Rest r = OnArms;
            r.HandR = Pulling(r.HandR, _phase, moves);
            r.HandL = Pulling(r.HandL, Mathf.Repeat(_phase + 0.5f, 1f), moves);
            r.Trunk += new Vector3(0f, pull * 4f, pull * 5f);
            r.Chest += new Vector3(Mathf.Sin(_time * 1.4f) * 1.5f, pull * 9f, pull * 7f);
            r.Head += new Vector3(loll * 5f, loll * 12f - pull * 12f, loll * 5f);
            // One leg still pushes a little.
            r.AnkleR.y += 0.1f * Mathf.Max(0f, pull);
            float lunge = Claw(ref r, dt);
            Flinch(ref r, dt);
            transform.localPosition = new Vector3(0f, 0f, lunge);
            _rest = r;
            Lay(1f, 0f);
            if (_crawlIn < 1f)
            {
                _crawlIn = Mathf.Min(1f, _crawlIn + dt / 0.8f);
                Take(_riseSquat);
                float k = Ease(_crawlIn);
                Show(_riseLow, _riseSquat, k, k, k);
            }
            _skin?.Sync();
            _skin?.Curl(0.4f, 0.4f);
            FitBoxes();
            _face?.Update(dt, false, _swing >= 0f);
            return true;
        }

        /// <summary>A hand on the ground stays there while the body goes on, then it is lifted ahead.</summary>
        private static Vector3 Pulling(Vector3 rest, float phase, float moves)
        {
            const float planted = 0.6f, near = 1.32f, far = 1.8f;
            bool down = phase < planted;
            float q = down ? phase / planted : (phase - planted) / (1f - planted);
            var hand = new Vector3(rest.x, down ? Mathf.Lerp(far, near, q) : Mathf.Lerp(near, far, Ease(q)), rest.z + (down ? 0f : 0.13f * Mathf.Sin(q * Mathf.PI)));
            return Vector3.Lerp(rest, hand, moves);
        }

        /// <summary>One arm goes up and comes down on whatever is in front of it; returns how far the body throws itself after it.</summary>
        private float Claw(ref Rest r, float dt)
        {
            if (_swing < 0f) return 0f;
            _swing += dt * (_swing < SwingContact ? _swingRate : SwingRate);
            float t = Mathf.Min(_swing, 1f), up = Ease(t / 0.34f), slam = Mathf.Pow(Mathf.Clamp01((t - 0.34f) / 0.16f), 1.5f), left = 1f - Ease((t - 0.55f) / 0.45f);
            if (_swing >= 1f) _swing = -1f;
            bool right = _variant != 1;
            float side = right ? 1f : -1f;
            Vector3 hand = right ? r.HandR : r.HandL;
            hand = Vector3.Lerp(hand, Vector3.Lerp(new Vector3(0.2f * side, 1.66f, 0.62f), new Vector3(0.07f * side, 1.98f, 0.24f), slam), up * left);
            if (right) r.HandR = hand;
            else r.HandL = hand;
            r.Chest += new Vector3(-13f * up * (1f - 0.6f * slam), -9f * side * up, 0f) * left;
            r.Head.x -= 8f * up * left;
            return 0.2f * slam * left;
        }

        private void Flinch(ref Rest r, float dt)
        {
            if (_reel >= 0f)
            {
                _reel += dt / _reelSeconds;
                float k = Mathf.Sin(Mathf.Clamp01(_reel) * Mathf.PI);
                r.Chest += new Vector3(15f * k, 0f, 16f * k * (_reelDir.x < 0f ? 1f : -1f));
                r.Head += new Vector3(24f * k, 20f * k * (_reelDir.x < 0f ? -1f : 1f), 0f);
                if (_reel >= 1f) _reel = -1f;
            }
            if (_hitFlash <= 0f) return;
            _hitFlash -= dt;
            float hit = Mathf.Max(0f, _hitFlash) / 0.18f;
            r.Chest.x += 9f * hit;
            r.Head.x += 16f * hit;
        }
    }
}
