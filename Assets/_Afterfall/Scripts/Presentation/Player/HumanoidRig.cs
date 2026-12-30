using System.Collections.Generic;
using Afterfall.Domain.Items;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Procedurally modelled and procedurally animated humanoid used for the survivor, the colonists and
    /// the infected (no external assets). The body is sculpted per palette (<see cref="MeshFactory.Character"/>)
    /// as rigid low-poly parts, one mesh per material per bone, on a joint hierarchy: pelvis, chest, head,
    /// upper arms, forearms, thighs, shins and feet. Legs are placed with two-bone IK so the feet plant while
    /// walking, running and crouching; arm swing, breathing, attack swings, flinches and the death fall are
    /// blended in code. The origin is at the feet and the character faces +Z.
    /// </summary>
    public sealed partial class HumanoidRig : MonoBehaviour
    {
        public enum HairStyle
        {
            Crop,
            Messy,
            Ponytail,
            Bob,
            Balding,
            Long,
            Buzz
        }

        public enum Outfit
        {
            FieldJacket,
            WorkJacket,
            Trucker,
            Vest,
            DressShirt,
            Hoodie
        }

        public enum Headwear
        {
            None,
            Cap,
            Beanie
        }

        public enum Legwear
        {
            Cargo,
            Work,
            Jeans
        }

        public enum Footwear
        {
            Boots,
            Shoes
        }

        /// <summary>
        /// The look of a character. Colours are sRGB: Shirt is the jacket/top, Accent the belt, bag or hat.
        /// Optional colours (Hair, Under for the shirt beneath, Eyes) are derived when left at zero alpha.
        /// </summary>
        public struct Palette
        {
            public Color Skin, Shirt, Pants, Shoes, Accent;
            public Color Hair, Under, Eyes;
            public HairStyle HairStyle;
            public Outfit Outfit;
            public Headwear Headwear;
            public Legwear Legwear;
            public Footwear Footwear;
            public bool Female, Beard, Backpack, Satchel, Bandana;

            /// <summary>Picks per-variant details such as how the infected's clothes are torn.</summary>
            public int Variant;

            /// <summary>A fast infected: its own gait and clothes (see <see cref="Frantic"/>).</summary>
            public bool Runner;

            /// <summary>In the other shirt that there is for this body (<see cref="Afterfall.Domain.AI.PersonLook.OtherShirt"/>).</summary>
            public bool OtherShirt;

            /// <summary>The body by name, for the infected (null: picked by sex and <see cref="Variant"/>), and which dye of its clothes.</summary>
            public string Model;
            public int Dye;

            /// <summary>Someone who turned: a survivor's model and clothes with the skin and eyes of the infected.</summary>
            public bool Turned;

            /// <summary>The infected had them: the blood of the bite is on their clothes.</summary>
            public bool Bitten;

            /// <summary>An uncommon infected: its gear, girth and gait (see <see cref="Become"/>).</summary>
            public BodyKind Kind;
        }

        /// <summary>Joint angles (degrees) and targets of one frame, so poses can be blended.</summary>
        private struct Pose
        {
            public Vector3 Pelvis;
            public Vector3 PelvisRot, ChestRot, HeadRot;
            public Vector3 ArmL, ArmR;
            public float ForeL, ForeR;
            public Vector3 FootL, FootR;
            public float FootPitchL, FootPitchR;
        }

        private Transform _body, _chest, _head, _armL, _armR, _foreL, _foreR, _wristL, _wristR, _legL, _legR, _shinL, _shinR, _footL, _footR, _hand, _held;
        private bool _shambling, _survivor;
        private bool _fallForward;
        private int _variant;
        private float _hipX;
        private bool _seated;
        private float _seatFootDrop, _seatFootForward, _seatRecline;
        private float _phase;
        private float _gait, _crouchGait, _limpGait, _turnPhase, _idleT;

        /// <summary>How fast the body turns (deg/s, smoothed; positive to the right), for stepping round on the spot.</summary>
        private float _turnRate, _lastYaw = float.NaN;
        private float _time;
        private float _swing = -1f;
        private float _deathT;
        private bool _dead;
        private float _crouch;

        /// <summary>How much farther out either foot stands crouched than upright (m).</summary>
        private const float CrouchWide = 0.03f;

        private float _air;
        private string _heldItem = "";
        private bool _heldOpen;

        /// <summary>The held item is an umbrella, open and held up over the head.</summary>
        private bool _umbrellaUp;
        private float _hitFlash;
        private bool _visible = true;
        private float _lastSpeed;
        private bool _lastCrouching, _lastGrounded = true;
        private readonly List<Renderer> _renderers = new List<Renderer>();
        private readonly List<Renderer> _heldRenderers = new List<Renderer>();

        private SkinnedBody _skin;
        private CharacterFace _face;

        /// <summary>Where held items go: the skinned model's right palm, or the procedural fist.</summary>
        public Transform Hand => _skin != null ? _skin.Grip : _hand;

        /// <summary>An umbrella is in the hand, open and held up over the head.</summary>
        public bool HoldsUmbrellaUp => _umbrellaUp && _held != null;

        /// <summary>The skinned MPFB model this rig drives, if any ("" when procedural).</summary>
        public string ModelName { get; private set; } = "";

        public static HumanoidRig Create(Transform parent, Palette p, bool shambling)
        {
            var root = new GameObject("Rig");
            root.transform.SetParent(parent, false);
            var rig = root.AddComponent<HumanoidRig>();
            rig.Build(p, shambling);
            return rig;
        }

        private void Build(Palette p, bool shambling)
        {
            _shambling = shambling;
            _fallForward = shambling || p.Backpack;
            _survivor = _backpack = !shambling && p.Backpack;
            _variant = ((p.Variant % 3) + 3) % 3;
            _runner = p.Runner;
            _bitten = p.Bitten;
            _time = p.Variant * 1.7f;
            _idleT = p.Variant * 2.3f; // people standing together do not shift their weight in step
            _hangL = Mathf.Lerp(StandElbowLeast, StandElbowMost, Mathf.Repeat(0.35f + p.Variant * 0.618f, 1f));
            _hangR = Mathf.Lerp(StandElbowLeast, StandElbowMost, Mathf.Repeat(0.6f + p.Variant * 0.414f, 1f));
            _hipX = CharacterLayout.HipX(p);
            float shoulderX = CharacterLayout.ShoulderX(p, shambling);
            // A skinned MPFB model when the assets are present; otherwise the sculpted procedural body.
            bool skinned = CharacterModels.Enabled && CharacterModels.Available;
            CharacterModel model = skinned ? null : MeshFactory.Character(p, shambling);

            _body = Bone("Body", transform, new Vector3(0f, CharacterLayout.PelvisY, 0f), model, "Pelvis");
            _legL = Bone("LegL", _body, new Vector3(-_hipX, CharacterLayout.HipY, 0f), model, "ThighL");
            _shinL = Bone("ShinL", _legL, new Vector3(0f, -CharacterLayout.Thigh, 0f), model, "ShinL");
            _footL = Bone("FootL", _shinL, new Vector3(0f, -CharacterLayout.Shin, 0f), model, "FootL");
            _legR = Bone("LegR", _body, new Vector3(_hipX, CharacterLayout.HipY, 0f), model, "ThighR");
            _shinR = Bone("ShinR", _legR, new Vector3(0f, -CharacterLayout.Thigh, 0f), model, "ShinR");
            _footR = Bone("FootR", _shinR, new Vector3(0f, -CharacterLayout.Shin, 0f), model, "FootR");
            _chest = Bone("Chest", _body, new Vector3(0f, CharacterLayout.WaistY, 0f), model, "Chest");
            _head = Bone("Head", _chest, CharacterLayout.Neck, model, "Head");
            _armL = Bone("ArmL", _chest, new Vector3(-shoulderX, CharacterLayout.ShoulderY, CharacterLayout.ShoulderZ), model, "UpperArmL");
            _foreL = Bone("ForearmL", _armL, new Vector3(0f, -CharacterLayout.UpperArm, 0f), model, "ForearmL");
            _armR = Bone("ArmR", _chest, new Vector3(shoulderX, CharacterLayout.ShoulderY, CharacterLayout.ShoulderZ), model, "UpperArmR");
            _foreR = Bone("ForearmR", _armR, new Vector3(0f, -CharacterLayout.UpperArm, 0f), model, "ForearmR");
            _hand = Bone("Hand", _foreR, CharacterLayout.Grip, null, null);
            // Wrists turn the skinned model's hands (the procedural fists are part of the forearm).
            _wristL = Bone("WristL", _foreL, new Vector3(0f, -CharacterLayout.Forearm, 0f), null, null);
            _wristR = Bone("WristR", _foreR, new Vector3(0f, -CharacterLayout.Forearm, 0f), null, null);
            if (skinned && !BindSkinned(p, shambling))
            {
                // The model could not be bound: dress the joints with the procedural body instead.
                model = MeshFactory.Character(p, shambling);
                foreach (var (t, part) in new[] { (_body, "Pelvis"), (_legL, "ThighL"), (_shinL, "ShinL"), (_footL, "FootL"), (_legR, "ThighR"), (_shinR, "ShinR"), (_footR, "FootR"),
                             (_chest, "Chest"), (_head, "Head"), (_armL, "UpperArmL"), (_foreL, "ForearmL"), (_armR, "UpperArmR"), (_foreR, "ForearmR") })
                    Dress(t, model, part);
            }
            Animate(0f, false, true, 0f);
        }

        private Transform Bone(string name, Transform parent, Vector3 localPos, CharacterModel model, string part)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            if (model != null) Dress(t, model, part);
            return t;
        }

        private void Dress(Transform t, CharacterModel model, string part)
        {
            foreach (var piece in model.PartsOf(part))
            {
                GameObject go = Shapes.Mesh(t, part + piece.Key, piece.Value, MaterialLibrary.HoldsLamp(Material(piece.Key)), Vector3.zero, null, piece.Key != CharacterSurface.Gloss && piece.Key != CharacterSurface.Glow);
                _renderers.Add(go.GetComponent<Renderer>());
            }
        }

        /// <summary>
        /// Puts the skinned model for this palette on the (still resting) joints and hangs the
        /// palette's backpack or satchel on its chest. False if the model is missing or unbindable.
        /// </summary>
        private bool BindSkinned(Palette p, bool shambling)
        {
            string name = CharacterModels.Pick(p, shambling);
            var skinRenderers = new List<Renderer>();
            GameObject go = CharacterModels.Instantiate(name, transform, shambling, skinRenderers, _tint = CharacterModels.TintOf(p));
            if (go == null) return false;
            var joints = new SkinnedBody.Joints
            {
                Body = _body, Chest = _chest, Head = _head, ArmL = _armL, ArmR = _armR, ForeL = _foreL, ForeR = _foreR, WristL = _wristL, WristR = _wristR,
                LegL = _legL, LegR = _legR, ShinL = _shinL, ShinR = _shinR, FootL = _footL, FootR = _footR, Hand = _hand
            };
            SkinnedBody body = SkinnedBody.Bind(transform, go.transform, joints, _survivor);
            if (body == null)
            {
                Destroy(go);
                return false;
            }
            _skin = body;
            _face = CharacterFace.Bind(go, shambling, p.Variant * 7919 + name.Length);
            ModelName = name;
            _skirt = CharacterModels.Load(name).skirt;
            _renderers.AddRange(skinRenderers);
            if (!shambling && (p.Backpack || p.Satchel))
            {
                var gear = new GameObject("Gear").transform;
                gear.SetParent(_chest, false);
                gear.SetParent(body.Chest, true);
                _gear = gear;
                _torso = TorsoShape.Of(name, gear, body.Chest, skinRenderers);
                if (p.Satchel) Dress(gear, MeshFactory.WornStraps(_torso, PackStraps.Across, p.Accent, true), "Chest");
            }
            if (shambling)
            {
                TakePegs(go.transform);
                Become(p.Kind);
            }
            else if (p.Kind != BodyKind.Usual) PutOnDuty(p.Kind, go.transform, skinRenderers);
            return true;
        }

        /// <summary>Shared material of a slot. Colour lives in the vertex colours, so every character shares these few materials.</summary>
        private static Material Material(CharacterSurface s)
        {
            switch (s)
            {
                case CharacterSurface.Skin: return MaterialLibrary.Surface(Art.Surface.Skin, Color.white, objectSpace: true);
                case CharacterSurface.Cloth: return MaterialLibrary.Surface(Art.Surface.Fabric, Color.white, objectSpace: true);
                case CharacterSurface.Knit: return MaterialLibrary.Surface(Art.CharacterSurfaces.Knit, Color.white, objectSpace: true);
                case CharacterSurface.Leather: return MaterialLibrary.Surface(Art.Surface.Leather, Color.white, objectSpace: true, tileScale: 0.4f);
                case CharacterSurface.Canvas: return MaterialLibrary.Surface(Art.Surface.Tarp, Color.white, objectSpace: true, tileScale: 0.35f);
                case CharacterSurface.Hair: return MaterialLibrary.Surface(Art.CharacterSurfaces.Hair, Color.white, objectSpace: true);
                case CharacterSurface.Gloss: return MaterialLibrary.Surface(Art.Surface.Plain, Color.white, 0.82f, objectSpace: true);
                case CharacterSurface.Glow: return MaterialLibrary.Emissive(new Color(1f, 0.86f, 0.42f), new Color(1f, 0.74f, 0.2f) * 3.2f);
                case CharacterSurface.Wood: return MaterialLibrary.Surface(Art.Surface.Wood, Color.white, objectSpace: true, tileScale: 0.2f);
                case CharacterSurface.Steel: return MaterialLibrary.Surface(Art.Surface.Metal, Color.white, objectSpace: true, tileScale: 0.25f);
                case CharacterSurface.Stone: return MaterialLibrary.Surface(Art.Surface.Rock, Color.white, objectSpace: true, tileScale: 0.08f);
                case CharacterSurface.Twine: return MaterialLibrary.Surface(Art.Surface.Fabric, Color.white, objectSpace: true, tileScale: 0.35f);
                default: return MaterialLibrary.Lit(Color.white);
            }
        }

        /// <summary>Something is in the hand, and the id of the item it is ("" for none).</summary>
        public bool HoldsSomething => _heldItem.Length > 0;

        public string HeldItem => _heldItem;

        /// <summary>
        /// Shows a model of the held tool, weapon or item in the right fist; one that is being <paramref name="read"/> lies open in
        /// both hands.
        /// </summary>
        public void SetHeldItem(ItemDefinition item, bool read = false, bool inUse = false)
        {
            // Asked for every frame.
            _usingItem = inUse && item != null;
            string id = item == null ? "" : item.Id;
            if (read == _heldOpen && id == _heldItem) return;
            if (item != null && _stowing != null)
            {
                _stowing.gameObject.SetActive(false);
                Destroy(_stowing.gameObject);
                _stowing = null;
            }
            _heldItem = id;
            _heldOpen = read;
            if (_held != null)
            {
                if (_survivor && _gun && item == null && !_dead && !_climbing && _visible) StowGun();
                else
                {
                    _held.gameObject.SetActive(false);
                    Destroy(_held.gameObject);
                }
                _feed = null;
            }
            _take = 0f;
            ChangeHands(_gun || item?.Firearm != null);
            _grasp = default;
            _held = null;
            _umbrellaUp = _gun = false;
            _carry = Carry.Fist;
            _flat = false;
            _flame = null;
            _heldRenderers.Clear();
            // Nothing in the fist, or a piece of furniture: that is carried in the backpack, not swung about.
            if (item == null || item.Furniture != null) return;
            _held = new GameObject("Held_" + id).transform;
            _held.SetParent(Hand, false);
            // Models are built with the handle along +X and the edge towards −Y; the fist holds along its +Z.
            _held.localRotation = Quaternion.Euler(8f, 0f, 0f) * Quaternion.Euler(0f, -90f, 0f);
            ItemModelMeshes.Built kit = ItemModelMeshes.For(item);
            if (UmbrellaRules.IsUmbrella(item))
            {
                // An umbrella in the hand is open, held up over the head (see Animate).
                ItemModelMeshes.Built open = ItemModelMeshes.As(item, "umbrella_open");
                if (open != null) kit = open;
                _umbrellaUp = open != null;
            }
            if (read) kit = ItemModelMeshes.As(item, "book_open") ?? kit;
            if (kit != null)
            {
                // Catalogue items with an art description: the item model kit, built to the same convention.
                GameObject go = Shapes.Mesh(_held, "Model", kit.Mesh, kit.Materials[0], Vector3.zero);
                SetCarry(kit, go.transform, read, item.Camera != null);
                SetFlame(item, kit, go.transform);
                // In the light of a fire it is as bright as the hand that holds it.
                go.GetComponent<Renderer>().sharedMaterials = MaterialLibrary.HoldsLamp(kit.Materials);
                go.layer = gameObject.layer;
                var r = go.GetComponent<Renderer>();
                r.enabled = _visible;
                _heldRenderers.Add(r);
            }
            else foreach (var piece in MeshFactory.HeldItem(item))
            {
                GameObject go = Shapes.Mesh(_held, piece.Key.ToString(), piece.Value, MaterialLibrary.HoldsLamp(Material(piece.Key)), Vector3.zero);
                go.layer = gameObject.layer;
                var r = go.GetComponent<Renderer>();
                r.enabled = _visible;
                _heldRenderers.Add(r);
            }
            MeasureWeapon();
            SetGun(item, kit);
            Balance();
            if (_survivor && _skin != null) FitGrip(item, kit);
            // Take the carrying pose right away (the next Animate may be a frame away, or never for a still).
            Animate(_lastSpeed, _lastCrouching, _lastGrounded, 0f);
        }

        public void PlaySwing() => PlaySwing(0f);

        public void PlaySwingIfIdle()
        {
            if (_swing < 0f) _swing = 0f;
        }

        public void Flash()
        {
            _hitFlash = 0.18f;
            _face?.Hurt();
        }

        public void SetDead(bool dead)
        {
            // One that dies on the ground stays as it lies.
            if (dead && !_dead && !_down)
            {
                _deathT = 0f;
                _rise = -1f;
                ForgetFall();
            }
            _dead = dead;
        }

        /// <summary>
        /// Sitting (driving): hips on the seat, feet forward on the pedals or footrests, hands
        /// on the wheel or handlebars, the back leaning by <paramref name="recline"/> degrees. The rig's origin is the seat's floor point.
        /// </summary>
        public void SetSeated(bool seated, float footDrop = 0f, float footForward = 0.5f, float recline = 18f)
        {
            _seated = seated;
            // In a seat nobody feels the ground: whoever dies in it does not fall with the feet as they last stood in the street.
            if (seated) LeaveGround();
            _seatFootDrop = footDrop;
            _seatFootForward = footForward;
            _seatRecline = recline;
        }

        public bool Seated => _seated;

        /// <summary>How far the wheel or handlebars are turned (-1 left .. 1 right), for the hands on them.</summary>
        public void SetSteer(float steer) => _steer = Mathf.Lerp(_steer, Mathf.Clamp(steer, -1f, 1f), 0.25f);

        private float _steer;

        private Pose SeatedPose()
        {
            float breath = Mathf.Sin(_time * 1.43f) * .68f;
            var pose = new Pose
            {
                Pelvis = new Vector3(0f, 0.3f, -0.02f),
                PelvisRot = new Vector3(-_seatRecline, 0f, 0f),
                ChestRot = new Vector3(2f + breath * 0.8f, 0f, 0f),
                HeadRot = new Vector3(2f, Mathf.Sin(_time * 0.31f) * 6f, 0f),
                FootL = new Vector3(-(_hipX + 0.04f), CharacterLayout.AnkleY - _seatFootDrop, _seatFootForward),
                FootR = new Vector3(_hipX + 0.04f, CharacterLayout.AnkleY - _seatFootDrop, _seatFootForward),
                FootPitchL = -12f,
                FootPitchR = -12f,
                // Hands on the wheel at ten to two: turning it lifts one and lowers the other.
                ArmL = new Vector3(-58f + _steer * 14f, -_steer * 6f, -14f),
                ArmR = new Vector3(-58f - _steer * 14f, -_steer * 6f, 14f),
                ForeL = -32f,
                ForeR = -32f
            };
            return pose;
        }

        public void SetVisible(bool visible)
        {
            _visible = visible;
            foreach (Renderer r in _renderers)
                if (r != null) r.enabled = visible;
            foreach (Renderer r in _heldRenderers)
                if (r != null) r.enabled = visible;
        }

        // ---------------------------------------------------------------- animation

        /// <param name="speed">Horizontal speed in m/s.</param>
        public void Animate(float speed, bool crouching, bool grounded, float dt)
        {
            if (_body == null) return;
            dt = HitStopped(dt);
            _time += dt;
            _lastSpeed = speed;
            _lastCrouching = crouching;
            _lastGrounded = grounded;
            if (!Burns) ShowFlame();
            if (_dead)
            {
                AnimateDeath(dt);
                return;
            }
            if (AnimateDown(dt) || AnimateCrawl(speed, dt)) return;
            _crouch = Mathf.MoveTowards(_crouch, crouching ? 1f : 0f, dt * 5f);
            _air = Mathf.MoveTowards(_air, grounded ? 0f : 1f, dt * 6f);
            // The body's turning (its local rotation is reset every frame, so this is its parent's).
            float yaw = transform.eulerAngles.y;
            if (dt > 0f && !float.IsNaN(_lastYaw))
                _turnRate = Mathf.Lerp(_turnRate, Mathf.Clamp(Mathf.DeltaAngle(_lastYaw, yaw) / dt, -360f, 360f), Mathf.Clamp01(dt * 6f));
            _lastYaw = yaw;

            Pose pose = _seated ? Dozing(SeatedPose(), dt) : _shambling ? (_runner ? Frantic(speed, dt) : AsKind(Shamble(speed, dt), speed, dt)) : Locomotion(speed, dt);
            if (_shambling && !_seated) pose = Cram(pose, dt);
            if (!_shambling && !_seated) pose = Flee(pose, speed, dt);
            pose = BendToBody(ApplyAction(pose, speed, dt), dt);
            pose = RaiseGun(pose, dt);
            if (!_seated) pose = PlantFeet(pose, grounded, dt);
            if (!_seated) pose = StandOnBodies(pose, grounded, dt);
            pose = Climb(pose, dt);
            pose = Vault(pose, dt);
            if (_swing >= 0f)
            {
                _swing += dt * (_swing < SwingContact ? _swingRate : SwingRate);
                pose = _shambling ? ClawSwing(pose, Mathf.Min(_swing, 1f)) : ToolSwing(pose, Mathf.Min(_swing, 1f));
                if (!_shambling) NoteStroke(BodyAction.Club, Mathf.Min(_swing, 1f));
                else if (_leafOn && !_down) LeanIntoDoor(ref pose);
                if (_swing >= 1f) _swing = -1f;
            }
            pose = Reeling(pose, dt);

            Vector3 root = Vector3.zero;
            if (_hitFlash > 0f)
            {
                _hitFlash -= dt;
                float k = Mathf.Max(0f, _hitFlash) / 0.18f;
                root.z = -0.07f * k;
                pose.ChestRot.x -= 12f * k;
                pose.HeadRot.x -= 14f * k;
                pose.ArmL.x -= 10f * k;
                pose.ArmR.x -= 10f * k;
            }
            transform.localRotation = Quaternion.identity;
            transform.localPosition = root;
            if (_survivor) Support(ref pose, speed, grounded, dt);
            Apply(pose);
            SolveHands(dt); // syncs the skinned model too
            if (_survivor && _skin != null) SettleSoles();
            // Whatever the fist does, an open umbrella stands upright over the head, tipped back a little (its shaft is +X).
            if (_umbrellaUp && _held != null)
                _held.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f) * Quaternion.Euler(-12f, 0f, 0f) * Quaternion.Euler(0f, 0f, 90f);
            TurnCarried(dt);
            if (_survivor && _skin != null)
            {
                Articulate(dt);
                ShowRound();
            }
            ShowFlame();
            FitBoxes();
            _face?.Update(dt, false, _swing >= 0f);
        }

        private Pose Locomotion(float speed, float dt)
        {
            float stride = Mathf.Clamp01(speed / 2.4f);
            float run = Mathf.Clamp01((speed - 3f) / 3.5f);
            float idle = 1f - Mathf.Clamp01(speed / 0.6f);
            float rate = speed < 0.05f ? 0f : Mathf.Min(10.5f, 3.6f + speed * 1.25f);
            _phase += dt * rate;
            float s = Mathf.Sin(_phase), c = Mathf.Cos(_phase);
            float amp = rate > 0f ? Mathf.Min(0.44f, speed / rate) : 0f;
            float lift = (0.07f + 0.12f * run) * stride;
            float breath = Mathf.Sin(_time * 1.43f) * .68f;
            bool holding = _heldItem.Length > 0;

            var pose = new Pose();
            float bob = (0.022f + run * 0.03f) * stride * (1f - Mathf.Cos(2f * _phase)) * 0.5f;
            pose.Pelvis = new Vector3(Mathf.Sin(_time * 0.5f) * 0.005f * idle, CharacterLayout.PelvisY - 0.004f - bob - run * 0.035f - _crouch * 0.33f - _air * 0.05f, _crouch * 0.02f);
            pose.PelvisRot = new Vector3(run * 6f + _crouch * 12f, s * 7f * stride, s * 2.5f * stride + Mathf.Sin(_time * 0.5f) * 0.6f * idle);
            pose.ChestRot = new Vector3(run * 7f + _crouch * 18f + breath * 0.9f, -pose.PelvisRot.y * 1.6f, -pose.PelvisRot.z * 0.6f);
            pose.HeadRot = new Vector3(-(pose.PelvisRot.x + pose.ChestRot.x) * 0.75f - breath * 0.5f, -(pose.PelvisRot.y + pose.ChestRot.y) * 0.8f + Mathf.Sin(_time * 0.31f) * 1.1f * idle, 0f);

            // Feet: stance moves the foot back under the body, swing lifts it forward.
            float spread = _hipX + 0.01f + _crouch * CrouchWide;
            float zl = amp * s + _crouch * 0.07f, zr = -amp * s - _crouch * 0.05f;
            pose.FootL = new Vector3(-spread, CharacterLayout.AnkleY + lift * Mathf.Max(0f, c), zl);
            pose.FootR = new Vector3(spread, CharacterLayout.AnkleY + lift * Mathf.Max(0f, -c), zr);
            pose.FootPitchL = stride * (45f * Mathf.Max(0f, -s) * Mathf.Max(0f, c) - 25f * Mathf.Max(0f, s) * Mathf.Max(0f, c));
            pose.FootPitchR = stride * (45f * Mathf.Max(0f, s) * Mathf.Max(0f, -c) - 25f * Mathf.Max(0f, -s) * Mathf.Max(0f, -c));
            if (_air > 0f)
            {
                pose.FootL = Vector3.Lerp(pose.FootL, new Vector3(-spread, CharacterLayout.AnkleY + 0.26f, 0.14f), _air);
                pose.FootR = Vector3.Lerp(pose.FootR, new Vector3(spread, CharacterLayout.AnkleY + 0.16f, -0.12f), _air);
                pose.FootPitchL = Mathf.Lerp(pose.FootPitchL, 10f, _air);
                pose.FootPitchR = Mathf.Lerp(pose.FootPitchR, 25f, _air);
            }

            // Arms swing against the legs, elbows bend more when running.
            float armAmp = Mathf.Lerp(2f, 30f, stride) + run * 24f;
            float elbow = Mathf.Lerp(16f, 20f, stride) + run * 60f;
            float out_ = 6f + breath * 0.6f * idle + _air * 18f;
            pose.ArmL = new Vector3(armAmp * s - 3f * idle - _crouch * 18f - _air * 25f, 0f, -out_);
            pose.ArmR = new Vector3(-armAmp * s - 3f * idle - _crouch * 18f - _air * 25f, 0f, out_);
            pose.ForeL = -(elbow + 14f * Mathf.Max(0f, -s) * stride + _crouch * 25f);
            pose.ForeR = -(elbow + 14f * Mathf.Max(0f, s) * stride + _crouch * 25f);

            // Motion capture: the walk and run cycles, played by distance so a planted foot stays put, and a
            // creeping walk while crouched; standing still, the captured weight shifts, or stepping round on
            // the spot when turning. Jumping and standing crouched stay procedural.
            if (GaitClips.Available && !_shambling)
            {
                if (speed > 0.05f) _gait = GaitClips.Advance(_gait, speed, dt);
                float k = Mathf.Clamp01((speed - 0.2f) / 0.6f) * (1f - _crouch) * (1f - _air);
                if (k > 0f)
                {
                    float rw = GaitClips.RunWeight(speed);
                    pose = Blend(pose, TravelPose(GaitClips.At(_gait, rw), run, spread, breath, rw), k);
                }

                GaitClips.Clip creep = GaitClips.Crouch;
                if (creep != null)
                {
                    if (speed > 0.05f) _crouchGait = Mathf.Repeat(_crouchGait + speed * dt / creep.stride, 1f);
                    float kc = Mathf.Clamp01((speed - 0.15f) / 0.4f) * _crouch * (1f - _air);
                    if (kc > 0f) pose = Blend(pose, CreepPose(GaitClips.At(creep, _crouchGait), spread, breath), kc);
                }

                float still = (1f - Mathf.Clamp01((speed - 0.05f) / 0.5f)) * (1f - _crouch) * (1f - _air);
                GaitClips.Clip turn = _turnRate > 0f ? GaitClips.TurnRight : GaitClips.TurnLeft;
                float kt = turn != null ? Ease(Mathf.InverseLerp(36f, 104f, Mathf.Abs(_turnRate))) * still : 0f;
                if (kt > 0f) _turnPhase = Mathf.Repeat(_turnPhase + Mathf.Abs(_turnRate) * dt / Mathf.Abs(turn.degrees), 1f);
                GaitClips.Clip stand = GaitClips.Idle;
                if (stand != null && still > 0f)
                {
                    _idleT += dt;
                    GaitClips.Sample calm = GaitClips.Mix(GaitClips.Mean(stand), GaitClips.At(stand, _idleT / stand.duration), IdleCalm);
                    pose = Blend(pose, StandPose(calm, spread, breath), still * (1f - kt));
                }
                if (kt > 0f) pose = Blend(pose, StandPose(GaitClips.At(turn, _turnPhase), spread, breath), kt);
            }
            if (speed > 0.05f && Mathf.Abs(_moveYaw) > 4f) pose = Strafe(pose, spread);
            if (holding && _umbrellaUp)
            {
                // An open umbrella held up before the chest, the elbow bent and the canopy over the head.
                pose.ArmR = new Vector3(-38f - armAmp * s * 0.1f - _crouch * 10f, -6f, 14f);
                pose.ForeR = -98f;
            }
            else if (holding && _carry == Carry.Hung) pose = HangArm(pose, armAmp * s);
            else if (holding && _carry == Carry.Read) pose = ReadPose(pose, breath);
            else if (holding && (_flat || Trails)) pose = TrailArm(pose, armAmp * s, run);
            else if (holding)
            {
                // Carry the tool ready at the hip.
                pose.ArmR = new Vector3(-12f - armAmp * s * 0.22f - _crouch * 12f, -4f, 8f);
                pose.ForeR = _grasp.Upright ? -62f - run * 20f : -42f - run * 25f;
            }
            if (_survivor) Weight(ref pose, speed, holding, dt);
            return pose;
        }

        /// <summary>The infected: hunched, dragging one leg, arms reaching (each variant a little differently).</summary>
        private Pose Shamble(float speed, float dt)
        {
            float stride = Mathf.Clamp01(speed / 1.2f);
            float rate = speed < 0.05f ? 0f : 2.6f + speed * 1.6f;
            _phase += dt * rate;
            float s = Mathf.Sin(_phase), c = Mathf.Cos(_phase);
            float amp = rate > 0f ? Mathf.Min(0.3f, speed / rate) : 0f;
            float sway = Mathf.Sin(_time * 0.9f + _variant);
            float loll = Mathf.Sin(_time * 0.7f + _variant * 2f);

            var pose = new Pose();
            float bob = 0.03f * stride * (1f - Mathf.Cos(2f * _phase)) * 0.5f;
            pose.Pelvis = new Vector3(s * 0.03f * stride + sway * 0.01f, CharacterLayout.PelvisY - 0.06f - bob, -0.02f);
            pose.PelvisRot = new Vector3(12f, s * 8f * stride, s * 6f * stride + sway * 2f);
            pose.ChestRot = new Vector3(26f + Mathf.Sin(_time * 1.3f) * 2f, -pose.PelvisRot.y * 1.3f + sway * 4f, -7f - pose.PelvisRot.z * 0.5f);
            pose.HeadRot = new Vector3(-26f + loll * 4f, sway * 10f, 10f + loll * 9f);

            float spread = _hipX + 0.035f;
            // The left leg drags: shorter step, barely lifted, toes scraping (procedural, under the captured limp below).
            pose.FootL = new Vector3(-spread, CharacterLayout.AnkleY + 0.012f * stride * Mathf.Max(0f, c), amp * 0.7f * s);
            pose.FootR = new Vector3(spread, CharacterLayout.AnkleY + 0.075f * stride * Mathf.Max(0f, -c), -amp * s);
            pose.FootPitchL = 14f * stride + 6f;
            pose.FootPitchR = stride * 30f * Mathf.Max(0f, s) * Mathf.Max(0f, -c);

            float reach = Mathf.Sin(_phase * 0.5f);
            switch (_variant)
            {
                case 0:
                    pose.ArmL = new Vector3(-72f + reach * 7f + loll * 3f, 10f, -4f);
                    pose.ArmR = new Vector3(6f - s * 12f * stride, 0f, 9f + sway * 3f);
                    pose.ForeL = -14f;
                    pose.ForeR = -8f;
                    break;
                case 1:
                    pose.ArmL = new Vector3(-74f + reach * 6f, 9f, -5f);
                    pose.ArmR = new Vector3(-66f - reach * 8f, -9f, 6f);
                    pose.ForeL = -18f;
                    pose.ForeR = -10f;
                    break;
                default:
                    pose.ArmL = new Vector3(-42f + reach * 6f + sway * 4f, 6f, -10f);
                    pose.ArmR = new Vector3(-50f - reach * 6f, -6f, 10f);
                    pose.ForeL = -30f;
                    pose.ForeR = -24f;
                    break;
            }

            // The captured limp carries the legs and hips (mirrored for one variant, so not every infected
            // drags the same leg); the hunch, the lolling head and the reaching arms stay their own.
            GaitClips.Clip limp = GaitClips.Limp;
            if (limp != null)
            {
                if (speed > 0.05f) _limpGait = Mathf.Repeat(_limpGait + speed * dt / limp.stride, 1f);
                float kl = Mathf.Clamp01((speed - 0.15f) / 0.4f) * (1f - Mathf.Clamp01((speed - 2.2f) / 0.8f)) * (1f - _air);
                if (kl > 0f)
                {
                    GaitClips.Sample g = GaitClips.At(limp, _limpGait);
                    if (_variant == 1) g = Mirror(g);
                    Pose legs = pose;
                    legs.Pelvis = new Vector3(g.Pelvis.x * 0.8f + sway * 0.01f, CharacterLayout.PelvisY - 0.06f + g.Pelvis.y, -0.02f + g.Pelvis.z);
                    legs.PelvisRot = new Vector3(12f + g.PelvisRot.x, g.PelvisRot.y, g.PelvisRot.z + sway * 2f);
                    legs.ChestRot = pose.ChestRot + g.ChestRot * 0.5f;
                    legs.FootL = new Vector3(-spread + g.FootL.x, g.FootL.y, g.FootL.z);
                    legs.FootR = new Vector3(spread + g.FootR.x, g.FootR.y, g.FootR.z);
                    legs.FootPitchL = g.PitchL;
                    legs.FootPitchR = g.PitchR;
                    pose = Blend(pose, legs, kl);
                }
            }
            return pose;
        }

        /// <summary>A captured sample seen in a mirror: left and right swapped.</summary>
        private static GaitClips.Sample Mirror(GaitClips.Sample g)
        {
            Vector3 M(Vector3 r) => new Vector3(r.x, -r.y, -r.z);
            return new GaitClips.Sample
            {
                Pelvis = new Vector3(-g.Pelvis.x, g.Pelvis.y, g.Pelvis.z),
                PelvisRot = M(g.PelvisRot),
                ChestRot = M(g.ChestRot),
                HeadRot = M(g.HeadRot),
                ArmL = M(g.ArmR),
                ArmR = M(g.ArmL),
                ForeL = g.ForeR,
                ForeR = g.ForeL,
                FootL = new Vector3(-g.FootR.x, g.FootR.y, g.FootR.z),
                FootR = new Vector3(-g.FootL.x, g.FootL.y, g.FootL.z),
                PitchL = g.PitchR,
                PitchR = g.PitchL
            };
        }

        private static float Ease(float t) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));

        /// <summary>Overhead tool swing: wind-up over the shoulder with a chest twist, fast strike, recovery.</summary>
        private static Pose ToolSwing(Pose b, float t)
        {
            var up = b;
            up.ArmR = new Vector3(-158f, -12f, 14f);
            up.ForeR = -78f;
            up.ArmL = new Vector3(-28f, 0f, -12f);
            up.ForeL = -40f;
            up.ChestRot = new Vector3(b.ChestRot.x - 7f, b.ChestRot.y + 24f, b.ChestRot.z - 3f);
            up.HeadRot = new Vector3(b.HeadRot.x, b.HeadRot.y - 18f, b.HeadRot.z);
            var hit = b;
            hit.ArmR = new Vector3(-38f, -6f, 6f);
            hit.ForeR = -12f;
            hit.ArmL = new Vector3(18f, 0f, -10f);
            hit.ForeL = -30f;
            hit.ChestRot = new Vector3(b.ChestRot.x + 16f, b.ChestRot.y - 20f, b.ChestRot.z + 2f);
            hit.HeadRot = new Vector3(b.HeadRot.x - 10f, b.HeadRot.y + 14f, b.HeadRot.z);
            hit.Pelvis = b.Pelvis + new Vector3(0f, -0.03f, 0.02f);
            if (t < 0.3f) return Blend(b, up, Ease(t / 0.3f));
            if (t < 0.48f) return Blend(up, hit, Mathf.Pow(Mathf.Clamp01((t - 0.3f) / 0.18f), 1.6f));
            return Blend(hit, b, Ease((t - 0.48f) / 0.52f));
        }

        /// <summary>The infected's two-handed claw: arms raised, then slammed down with a lunge.</summary>
        private static Pose ClawSwing(Pose b, float t)
        {
            var up = b;
            up.ArmL = new Vector3(-145f, 14f, -14f);
            up.ArmR = new Vector3(-140f, -14f, 14f);
            up.ForeL = -45f;
            up.ForeR = -45f;
            up.ChestRot = new Vector3(b.ChestRot.x - 14f, b.ChestRot.y, b.ChestRot.z);
            var hit = b;
            hit.ArmL = new Vector3(-40f, 8f, -6f);
            hit.ArmR = new Vector3(-36f, -8f, 6f);
            hit.ForeL = -8f;
            hit.ForeR = -8f;
            hit.ChestRot = new Vector3(b.ChestRot.x + 18f, b.ChestRot.y, b.ChestRot.z);
            hit.HeadRot = new Vector3(b.HeadRot.x - 12f, b.HeadRot.y, b.HeadRot.z);
            hit.Pelvis = b.Pelvis + new Vector3(0f, -0.03f, 0.05f);
            if (t < 0.32f) return Blend(b, up, Ease(t / 0.32f));
            if (t < 0.5f) return Blend(up, hit, Mathf.Pow(Mathf.Clamp01((t - 0.32f) / 0.18f), 1.6f));
            return Blend(hit, b, Ease((t - 0.5f) / 0.5f));
        }

        /// <summary>A captured gait sample on the rig's posture: its lean when running, its hips' spread, a head that keeps looking ahead.</summary>
        private static Pose MocapPose(GaitClips.Sample g, float run, float spread, float breath)
        {
            var p = new Pose
            {
                Pelvis = new Vector3(g.Pelvis.x, CharacterLayout.PelvisY - 0.004f - run * 0.035f + g.Pelvis.y, g.Pelvis.z),
                PelvisRot = new Vector3(run * 6f + g.PelvisRot.x, g.PelvisRot.y, g.PelvisRot.z),
                ChestRot = new Vector3(run * 7f + breath * 0.9f + g.ChestRot.x, g.ChestRot.y, g.ChestRot.z),
                FootL = new Vector3(-spread + g.FootL.x, g.FootL.y, g.FootL.z),
                FootR = new Vector3(spread + g.FootR.x, g.FootR.y, g.FootR.z),
                FootPitchL = g.PitchL,
                FootPitchR = g.PitchR,
                ArmL = g.ArmL,
                ArmR = g.ArmR,
                ForeL = g.ForeL,
                ForeR = g.ForeR
            };
            p.HeadRot = new Vector3(-(p.PelvisRot.x + p.ChestRot.x) * 0.75f + g.HeadRot.x, -(p.PelvisRot.y + p.ChestRot.y) * 0.8f, 0f);
            return p;
        }

        // Preserve the ankle tracks and stride clock. Dampen lateral weight transfer and
        // counter-rotation together, before compensating the gaze and solving the legs.
        private static Pose TravelPose(GaitClips.Sample g, float run, float spread, float breath, float runWeight)
        {
            float weight = Mathf.Lerp(.68f, .86f, run);
            g.Pelvis.x *= weight;
            g.PelvisRot.z *= weight;
            g.ChestRot.z *= weight;
            g.ChestRot.y *= Mathf.Lerp(.78f, .92f, run);
            g.HeadRot.x *= .72f;
            Pose p = MocapPose(g, run, spread, breath);
            // Keep the captured timing and allow more arm drive at a sprint.
            float gain = Mathf.Lerp(WalkArmGain, Mathf.Lerp(RunArmGain, 1.52f, run), runWeight);
            float centre = Mathf.Lerp(WalkArmCentre, RunArmCentre, runWeight);
            float meanL = Mathf.Lerp(GaitClips.Walk.ArmMean(true), GaitClips.Run.ArmMean(true), runWeight);
            float meanR = Mathf.Lerp(GaitClips.Walk.ArmMean(false), GaitClips.Run.ArmMean(false), runWeight);
            float swingL = (p.ArmL.x - meanL) * gain, swingR = (p.ArmR.x - meanR) * gain;
            p.ArmL.x = centre + swingL;
            p.ArmR.x = centre + swingR;
            p.ForeL = Mathf.Lerp(p.ForeL * WalkElbowShare, -(RunElbow - swingL * RunElbowFollow), runWeight);
            p.ForeR = Mathf.Lerp(p.ForeR * WalkElbowShare, -(RunElbow - swingR * RunElbowFollow), runWeight);
            return p;
        }

        private const float WalkArmGain = 1.38f, RunArmGain = 1.16f;
        private const float WalkArmCentre = 1f, RunArmCentre = 6f;
        private const float RunElbow = 80f, RunElbowFollow = 0.40f;

        /// <summary>The walk's captured elbows (22–35°) held the forearms up; a relaxed walk hangs them straighter.</summary>
        private const float WalkElbowShare = 0.62f;

        /// <summary>
        /// Standing, the captured elbows are bent by 20° to 29°, stepping round by 27° to 40°, which held the forearms out as if with
        /// a tray on them. Of that bend each arm of each person keeps a share of its own.
        /// </summary>
        private const float StandElbowLeast = 0.3f, StandElbowMost = 0.66f;

        private float _hangL = StandElbowLeast, _hangR = StandElbowLeast;

        /// <summary>
        /// Standing (the captured weight shifts, calmed by <see cref="IdleCalm"/>, or stepping round on the spot):
        /// the hips sway half as far as given, the arms hang, the hands stay clear of the hips, and the eyes wander a little.
        /// </summary>
        private Pose StandPose(GaitClips.Sample g, float spread, float breath)
        {
            Pose p = MocapPose(g, 0f, spread, breath);
            p.Pelvis.x *= 0.5f;
            p.ForeL *= _hangL;
            p.ForeR *= _hangR;
            p.ArmL.z = Mathf.Min(p.ArmL.z, -3f);
            p.ArmR.z = Mathf.Max(p.ArmR.z, 3f);
            p.HeadRot.y += Mathf.Sin(_time * 0.31f) * 1.1f;
            return p;
        }

        /// <summary>
        /// Fraction of the weight shift about the captured mean. The gallery compares a complete
        /// loop with the original capture. Breathing remains independent of the weight shift.
        /// </summary>
        public static float IdleCalm = 0.14f;

        /// <summary>The captured creeping walk at the rig's crouch: hips lowered and leaning forward, the steps and arms captured.</summary>
        private static Pose CreepPose(GaitClips.Sample g, float spread, float breath)
        {
            Pose p = MocapPose(g, 0f, spread, breath);
            p.Pelvis = new Vector3(g.Pelvis.x * 0.5f, CharacterLayout.PelvisY - 0.004f - 0.33f + g.Pelvis.y, 0.02f + g.Pelvis.z);
            p.PelvisRot.x += 12f;
            p.ChestRot.x += 18f;
            p.HeadRot = new Vector3(-(p.PelvisRot.x + p.ChestRot.x) * 0.75f + g.HeadRot.x, -(p.PelvisRot.y + p.ChestRot.y) * 0.8f, 0f);
            return p;
        }

        private static Pose Blend(Pose a, Pose b, float t) => new Pose
        {
            Pelvis = Vector3.Lerp(a.Pelvis, b.Pelvis, t),
            PelvisRot = Vector3.Lerp(a.PelvisRot, b.PelvisRot, t),
            ChestRot = Vector3.Lerp(a.ChestRot, b.ChestRot, t),
            HeadRot = Vector3.Lerp(a.HeadRot, b.HeadRot, t),
            ArmL = Vector3.Lerp(a.ArmL, b.ArmL, t),
            ArmR = Vector3.Lerp(a.ArmR, b.ArmR, t),
            ForeL = Mathf.Lerp(a.ForeL, b.ForeL, t),
            ForeR = Mathf.Lerp(a.ForeR, b.ForeR, t),
            FootL = Vector3.Lerp(a.FootL, b.FootL, t),
            FootR = Vector3.Lerp(a.FootR, b.FootR, t),
            FootPitchL = Mathf.Lerp(a.FootPitchL, b.FootPitchL, t),
            FootPitchR = Mathf.Lerp(a.FootPitchR, b.FootPitchR, t)
        };

        private void Apply(Pose p)
        {
            _body.localPosition = p.Pelvis;
            Quaternion pelvis = Quaternion.Euler(p.PelvisRot);
            _body.localRotation = pelvis;
            _chest.localRotation = Quaternion.Euler(p.ChestRot);
            _head.localRotation = Quaternion.Euler(p.HeadRot);
            _armL.localRotation = Quaternion.Euler(p.ArmL);
            _armR.localRotation = Quaternion.Euler(p.ArmR);
            _foreL.localRotation = Quaternion.Euler(p.ForeL, 0f, 0f);
            _foreR.localRotation = Quaternion.Euler(p.ForeR, 0f, 0f);
            _wristL.localRotation = Quaternion.identity;
            _wristR.localRotation = Quaternion.identity;
            SolveLeg(_legL, _shinL, _footL, p.FootL, p.FootPitchL, pelvis, p.PelvisRot.x);
            SolveLeg(_legR, _shinR, _footR, p.FootR, p.FootPitchR, pelvis, p.PelvisRot.x);
        }

        /// <summary>Two-bone IK in the leg's sagittal plane: puts the ankle on <paramref name="ankle"/> (rig space), knee forward.</summary>
        private void SolveLeg(Transform thigh, Transform shin, Transform foot, Vector3 ankle, float footPitch, Quaternion pelvis, float pelvisPitch)
        {
            Vector3 hip = _body.localPosition + pelvis * thigh.localPosition;
            Vector3 d = Quaternion.Inverse(pelvis) * (ankle - hip);
            float lt = CharacterLayout.Thigh, ls = CharacterLayout.Shin;
            float dist = Mathf.Clamp(new Vector2(d.y, d.z).magnitude, 0.2f, lt + ls - 0.002f);
            float aim = Mathf.Atan2(-d.z, -d.y) * Mathf.Rad2Deg;
            float a = Mathf.Acos(Mathf.Clamp((lt * lt + dist * dist - ls * ls) / (2f * lt * dist), -1f, 1f)) * Mathf.Rad2Deg;
            float b = Mathf.Acos(Mathf.Clamp((ls * ls + dist * dist - lt * lt) / (2f * ls * dist), -1f, 1f)) * Mathf.Rad2Deg;
            float side = Mathf.Atan2(d.x, -d.y) * Mathf.Rad2Deg;
            float hipPitch = aim - a;
            // Enough sideways reach at the hip for side steps (strafing) and feet on a cross slope.
            thigh.localRotation = Quaternion.Euler(hipPitch, 0f, Mathf.Clamp(side, -26f, 26f));
            shin.localRotation = Quaternion.Euler(a + b, 0f, 0f);
            foot.localRotation = Quaternion.Euler(footPitch - (pelvisPitch + hipPitch + a + b), 0f, 0f);
        }
    }
}
