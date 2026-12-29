using Afterfall.Domain.Corpses;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The ways a body comes to rest, by what brought it down, chosen by who it was and not by where it stands: so a body that
    /// is posed again (after loading, or coming back into view) lies as it fell.
    /// </summary>
    public sealed partial class HumanoidRig
    {
        // Dropped where they stood: the knees have folded and fallen aside under the hips.
        private static readonly Rest[] DroppedOnBack =
        {
            new Rest
            {
                HandR = new Vector3(0.42f, 1.02f, 0.045f), ElbowR = new Vector3(1f, -0.2f, -0.1f), HandL = new Vector3(-0.52f, 1.22f, 0.05f), ElbowL = new Vector3(-1f, 0f, -0.1f),
                AnkleR = new Vector3(0.3f, 0.5f, 0.08f), KneeR = new Vector3(1f, -0.3f, 0.2f), AnkleL = new Vector3(0.02f, 0.38f, 0.1f), KneeL = new Vector3(0.8f, -0.4f, 0.7f),
                Trunk = new Vector3(0f, 10f, 0f), Chest = new Vector3(0f, -13f, 2f), Head = new Vector3(-6f, 38f, 6f), ToeR = 34f, ToeL = 30f
            },
            new Rest
            {
                HandR = new Vector3(0.6f, 1.34f, 0.045f), ElbowR = new Vector3(0.6f, -1f, -0.1f), HandL = new Vector3(-0.44f, 0.98f, 0.05f), ElbowL = new Vector3(-1f, 0f, -0.1f),
                AnkleR = new Vector3(0.17f, 0.45f, 0.09f), KneeR = new Vector3(1f, -0.1f, 0.3f), AnkleL = new Vector3(-0.12f, 0.4f, 0.09f), KneeL = new Vector3(-1f, -0.1f, 0.22f),
                Trunk = new Vector3(0f, -2f, 0f), Chest = new Vector3(0f, 4f, -4f), Head = new Vector3(-12f, -28f, -6f), ToeR = 30f, ToeL = 36f
            }
        };

        private static readonly Rest[] DroppedOnFace =
        {
            // Slumped forward over folded legs, the arms left behind at the sides with the palms up.
            new Rest
            {
                HandR = new Vector3(0.42f, 0.9f, 0.05f), ElbowR = new Vector3(1f, 0f, 0.15f), HandL = new Vector3(-0.38f, 0.94f, 0.05f), ElbowL = new Vector3(-1f, 0f, 0.2f),
                AnkleR = new Vector3(0.26f, 0.42f, 0.09f), KneeR = new Vector3(1f, 0.35f, 0.1f), AnkleL = new Vector3(-0.2f, 0.36f, 0.09f), KneeL = new Vector3(-1f, 0.4f, 0.1f),
                Trunk = new Vector3(0f, 3f, 0f), Chest = new Vector3(5f, -3f, 0f), Head = new Vector3(-2f, 58f, 2f), ToeR = 46f, ToeL = 52f
            },
            new Rest
            {
                HandR = new Vector3(0.34f, 1.5f, 0.065f), ElbowR = new Vector3(1f, -0.4f, 0.2f), HandL = new Vector3(-0.42f, 0.86f, 0.05f), ElbowL = new Vector3(-1f, 0f, 0.15f),
                AnkleR = new Vector3(0.4f, 0.46f, 0.09f), KneeR = new Vector3(1f, 0.3f, 0.1f), AnkleL = new Vector3(-0.06f, 0.16f, 0.1f), KneeL = new Vector3(-1f, 0.1f, 0.1f),
                Trunk = new Vector3(0f, 9f, 0f), Chest = new Vector3(4f, 4f, 5f), Head = new Vector3(-4f, -60f, -4f), PalmDownR = true, ToeR = 40f, ToeL = 56f
            }
        };

        // Thrown or run over: the limbs flung wherever they landed, the trunk wrung.
        private static readonly Rest[] FlungOnBack =
        {
            new Rest
            {
                HandR = new Vector3(0.62f, 1.72f, 0.045f), ElbowR = new Vector3(1f, -0.3f, 0f), HandL = new Vector3(-0.74f, 1.28f, 0.05f), ElbowL = new Vector3(-0.2f, 1f, 0f),
                AnkleR = new Vector3(0.44f, 0.12f, 0.08f), KneeR = new Vector3(0.7f, 0f, 0.7f), AnkleL = new Vector3(-0.34f, 0.36f, 0.08f), KneeL = new Vector3(-1f, 0.3f, 0.2f),
                Trunk = new Vector3(0f, -9f, 0f), Chest = new Vector3(0f, 15f, 8f), Head = new Vector3(-10f, 56f, 9f), ToeR = 36f, ToeL = 20f
            },
            new Rest
            {
                HandR = new Vector3(0.1f, 0.86f, 0.28f), ElbowR = new Vector3(1f, -0.2f, -0.4f), HandL = new Vector3(-0.44f, 1.82f, 0.05f), ElbowL = new Vector3(-1f, 0f, 0f),
                AnkleR = new Vector3(-0.12f, 0.16f, 0.17f), KneeR = new Vector3(0.6f, 0f, 1f), AnkleL = new Vector3(-0.3f, 0.09f, 0.08f), KneeL = new Vector3(-0.7f, 0f, 0.7f),
                Trunk = new Vector3(0f, 13f, 0f), Chest = new Vector3(0f, -17f, -7f), Head = new Vector3(-8f, -50f, -8f), ToeR = 26f, ToeL = 34f
            }
        };

        private static readonly Rest[] FlungOnFace =
        {
            new Rest
            {
                HandR = new Vector3(0.74f, 1.3f, 0.065f), ElbowR = new Vector3(0.2f, 1f, 0.1f), HandL = new Vector3(-0.5f, 1.72f, 0.065f), ElbowL = new Vector3(-1f, -0.2f, 0.1f),
                AnkleR = new Vector3(0.48f, 0.26f, 0.09f), KneeR = new Vector3(1f, 0.3f, 0.1f), AnkleL = new Vector3(-0.3f, 0.09f, 0.1f), KneeL = new Vector3(-0.8f, 0f, -0.5f),
                Trunk = new Vector3(0f, -7f, 0f), Chest = new Vector3(4f, 10f, 7f), Head = new Vector3(-4f, 66f, 4f), PalmDownR = true, PalmDownL = true, ToeR = 38f, ToeL = 58f
            },
            new Rest
            {
                HandR = new Vector3(0.5f, 0.84f, 0.05f), ElbowR = new Vector3(1f, 0.2f, 0.2f), HandL = new Vector3(-0.7f, 1.46f, 0.065f), ElbowL = new Vector3(-0.3f, 1f, 0.1f),
                AnkleR = new Vector3(0.06f, 0.07f, 0.1f), KneeR = new Vector3(0.8f, 0f, -0.6f), AnkleL = new Vector3(-0.5f, 0.34f, 0.09f), KneeL = new Vector3(-1f, 0.3f, 0.1f),
                Trunk = new Vector3(0f, 8f, 0f), Chest = new Vector3(4f, -11f, -6f), Head = new Vector3(-4f, -62f, -4f), PalmDownL = true, ToeR = 60f, ToeL = 36f
            }
        };

        /// <summary>Dragged along by the ankles, the arms trailing behind the head.</summary>
        private static readonly Rest Dragged = new Rest
        {
            HandR = new Vector3(0.26f, 1.92f, 0.05f), ElbowR = new Vector3(1f, 0f, 0f), HandL = new Vector3(-0.32f, 1.86f, 0.05f), ElbowL = new Vector3(-1f, 0f, 0f),
            AnkleR = new Vector3(0.11f, 0.27f, 0.62f), KneeR = new Vector3(0.3f, 0f, 1f), AnkleL = new Vector3(-0.11f, 0.27f, 0.62f), KneeL = new Vector3(-0.3f, 0f, 1f),
            Chest = new Vector3(-3f, 2f, 0f), Head = new Vector3(-14f, 12f, 3f), ToeR = 6f, ToeL = 10f
        };

        /// <summary>How far ahead of whoever drags a body its feet lie (m), so that its ankles come to their hands.</summary>
        public const float HaulAhead = 0.25f;

        private float _haul, _stoop;
        private bool _hauls, _stoops, _stowed;

        /// <summary>Drags a body along this frame: bent over it, walking backwards, with nothing else in the hands.</summary>
        public void Haul() => _hauls = true;

        /// <summary>Kneels this frame over somebody who lies there, with nothing in the hands.</summary>
        public void Stoop() => _stoops = true;

        /// <summary>Whether low work is done down on one knee, as over somebody who lies there, and not squatting.</summary>
        public bool KneelsToWork { get; set; }

        /// <summary>
        /// Down on the right knee, that foot on its toes behind it, and bent over what lies ahead. Where this stands on the ground is
        /// what <see cref="Afterfall.Domain.Corpses.KneelRules"/> finds a place for.
        /// </summary>
        private Pose OnOneKnee(Pose p)
        {
            Pose low = p;
            // Whoever sneaks stands a little wider.
            float wide = 0.05f - _crouch * CrouchWide;
            low.Pelvis = new Vector3(p.Pelvis.x, Hips(p, 0.44f), p.Pelvis.z - 0.1f);
            low.PelvisRot = new Vector3(18f, 0f, 0f);
            low.ChestRot = new Vector3(34f, 0f, 0f);
            low.HeadRot = new Vector3(6f, 0f, 0f);
            low.FootL = new Vector3(p.FootL.x - wide, CharacterLayout.AnkleY, 0.1f);
            low.FootR = new Vector3(p.FootR.x + wide, CharacterLayout.AnkleY + 0.07f, -0.3f);
            low.FootPitchL = 0f;
            low.FootPitchR = 42f;
            return low;
        }

        private Pose BendToBody(Pose p, float dt)
        {
            _haul = Mathf.MoveTowards(_haul, _hauls && !_seated && !_climbing ? 1f : 0f, dt * 3f);
            _stoop = Mathf.MoveTowards(_stoop, _stoops && !_seated && !_climbing ? 1f : 0f, dt * 3f);
            _hauls = _stoops = false;
            bool stow = _haul > 0.3f || _stoop > 0.3f;
            if ((stow || _stowed) && _held != null && _held.gameObject.activeSelf == stow) _held.gameObject.SetActive(!stow);
            _stowed = stow;
            if (_stoop > 0f) p = Blend(p, OnOneKnee(p), Ease(_stoop));
            if (_haul <= 0f) return p;
            float k = Ease(_haul);
            p.Pelvis += new Vector3(0f, -0.07f, -0.1f) * k;
            p.PelvisRot.x = Mathf.Lerp(p.PelvisRot.x, 27f, k);
            p.ChestRot.x = Mathf.Lerp(p.ChestRot.x, 27f, k);
            p.HeadRot.x = Mathf.Lerp(p.HeadRot.x, -20f, k);
            return p;
        }

        private uint? _lieSeed;
        private BodyFall _fall;
        private bool _dragged, _skirt;

        /// <summary>It died, and whether it has come to rest since.</summary>
        public bool IsDead => _dead;

        public bool LiesStill => _dead && _lieStill;

        /// <summary>How this body will lie when it next goes down. One that is on the ground already stays as it lies.</summary>
        public void LieAs(uint seed, BodyFall fall, bool onFace)
        {
            if (_dead || IsDown) return;
            _lieSeed = seed;
            _fall = fall;
            // Nobody comes to lie on a backpack.
            _fallForward = onFace || _backpack;
        }

        private void ForgetHowToLie()
        {
            _lieSeed = null;
            _fall = BodyFall.Toppled;
            _dragged = false;
        }

        private Rest WayToLie(uint look)
        {
            Rest way = OverGear(AnyWayToLie(look));
            return _skirt ? LegsTogether(way) : way;
        }

        /// <summary>A hand that has fallen on the body lies on what is worn over it: a vest, pouches, a breathing set's straps.</summary>
        private Rest OverGear(Rest r)
        {
            if (_kind != BodyKind.Police && _kind != BodyKind.Soldier && _kind != BodyKind.Fire) return r;
            if (r.HandR.z > OnBody) r.HandR.z += GearDepth;
            if (r.HandL.z > OnBody) r.HandL.z += GearDepth;
            return r;
        }

        /// <summary>A skirt lets the knees and heels come apart only so far; it would stand between them like a tent.</summary>
        private static Rest LegsTogether(Rest r)
        {
            r.KneeR.x *= 0.4f;
            r.KneeL.x *= 0.4f;
            r.AnkleR = Together(r.AnkleR);
            r.AnkleL = Together(r.AnkleL);
            return r;
        }

        private static Vector3 Together(Vector3 ankle) => new Vector3(ankle.x * 0.5f, Mathf.Lerp(0.08f, ankle.y, 0.35f), ankle.z);

        private Rest AnyWayToLie(uint look)
        {
            if (_dragged) return Dragged;
            Rest[] ways = _fall == BodyFall.Toppled ? (_fallForward ? OnFace : OnBack)
                : _fall == BodyFall.Dropped ? (_fallForward ? DroppedOnFace : DroppedOnBack) : _fallForward ? FlungOnFace : FlungOnBack;
            Rest way = ways[(int)(look % (uint)ways.Length)];
            return (look & 8u) != 0u ? Other(way) : way;
        }

        /// <summary>
        /// Puts a body on the ground under its parent the way <paramref name="c"/> died, at once: to take its shape from
        /// (<see cref="CorpseView"/>). A dragged one hangs by its ankles.
        /// </summary>
        public void LayOut(CorpseState c)
        {
            _dead = false;
            _deathT = 0f;
            RestyleCombat();
            LieAs(CorpseRules.PoseSeed(c), c.Fall, c.OnFace);
            _dragged = c.Held;
            LieDown();
            Fester(FesterSeconds);
        }

        /// <summary>Where the arms and legs of a body lie, in the space of <paramref name="of"/>: what somebody who kneels beside it keeps clear of.</summary>
        internal System.Collections.Generic.List<KneelRules.Limb> LimbsIn(Transform of)
        {
            var limbs = new System.Collections.Generic.List<KneelRules.Limb>(10);
            Afterfall.Core.Vec3 In(Vector3 world)
            {
                Vector3 l = of.InverseTransformPoint(world);
                return new Afterfall.Core.Vec3(l.x, l.y, l.z);
            }
            void Add(Vector3 from, Vector3 to, float thick) => limbs.Add(new KneelRules.Limb(In(from), In(to), thick));
            foreach (bool right in new[] { false, true })
            {
                Vector3 elbow = (right ? _foreR : _foreL).position, hand = GripPoint(right), knee = (right ? _shinR : _shinL).position;
                Add((right ? _armR : _armL).position, elbow, 0.055f);
                Add(elbow, hand, 0.045f);
                Add(hand, hand + FingerDirection(right) * 0.09f, 0.035f);
                Add((right ? _legR : _legL).position, knee, 0.08f);
                Add(knee, (right ? _footR : _footL).position, 0.06f);
            }
            return limbs;
        }

        /// <summary>
        /// Copies the body as it is now into motionless meshes under <paramref name="into"/>, with the same shared materials and
        /// distances of detail: no bones, no animation, nothing left to work out. <paramref name="baked"/> gets
        /// the meshes made for it, which are the caller's to destroy.
        /// </summary>
        public void CopyStill(Transform into, System.Collections.Generic.List<Mesh> baked)
        {
            var near = new System.Collections.Generic.List<Renderer>();
            var far = new System.Collections.Generic.List<Renderer>();
            var copies = new System.Collections.Generic.Dictionary<Renderer, Renderer>();
            foreach (Renderer r in _renderers)
            {
                Renderer copy = r != null ? Still(r, into, baked) : null;
                if (copy == null) continue;
                copies[r] = copy;
            }
            LODGroup group = GetComponentInChildren<LODGroup>(true);
            if (group == null || group.lodCount < 2) return;
            LOD[] lods = group.GetLODs();
            // The full body close by and the plain one beyond: an infected's middle step is left out.
            foreach (Renderer r in lods[0].renderers)
                if (r != null && copies.TryGetValue(r, out Renderer copy)) near.Add(copy);
            foreach (Renderer r in lods[lods.Length - 1].renderers)
                if (r != null && copies.TryGetValue(r, out Renderer copy)) far.Add(copy);
            foreach (System.Collections.Generic.KeyValuePair<Renderer, Renderer> kv in copies)
                if (!near.Contains(kv.Value) && !far.Contains(kv.Value))
                {
                    // Worn gear has one shape for every distance.
                    near.Add(kv.Value);
                    far.Add(kv.Value);
                }
            if (near.Count == 0 || far.Count == 0) return;
            LODGroup still = into.gameObject.AddComponent<LODGroup>();
            still.SetLODs(new[] { new LOD(CharacterModels.Lod1Height, near.ToArray()), new LOD(CharacterModels.CullHeight, far.ToArray()) });
            still.RecalculateBounds();
        }

        private static Renderer Still(Renderer r, Transform into, System.Collections.Generic.List<Mesh> baked)
        {
            Mesh shape;
            if (r is SkinnedMeshRenderer skinned)
            {
                if (skinned.sharedMesh == null) return null;
                shape = new Mesh { name = "Still " + skinned.sharedMesh.name };
                skinned.BakeMesh(shape, true);
                shape.RecalculateBounds();
                shape.UploadMeshData(true);
                baked.Add(shape);
            }
            else
            {
                MeshFilter filter = r.GetComponent<MeshFilter>();
                shape = filter != null ? filter.sharedMesh : null;
                if (shape == null) return null;
            }
            var go = new GameObject(r.name) { layer = into.gameObject.layer };
            Transform from = r.transform;
            go.transform.SetParent(into, false);
            go.transform.SetPositionAndRotation(from.position, from.rotation);
            go.transform.localScale = from.lossyScale;
            go.AddComponent<MeshFilter>().sharedMesh = shape;
            var copy = go.AddComponent<MeshRenderer>();
            copy.sharedMaterial = CharacterModels.Dulled(r.sharedMaterial);
            copy.shadowCastingMode = r.shadowCastingMode;
            copy.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
            return copy;
        }
    }
}
