using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using UnityEngine;
using UnityEngine.AI;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    /// <summary>Physical body of a survivor/colonist: NavMesh movement, rig animation, talk interaction.</summary>
    public sealed partial class ColonistView : EntityView, IInteractable
    {
        public NavMeshAgent Agent;
        public HumanoidRig Rig;
        public Vector3 LastDestination = new Vector3(float.NaN, 0, 0);

        /// <summary>Seconds spent standing at the end of a path that does not reach the destination.</summary>
        public float StalledTime;
        private GameController _gc;
        private Vector3 _lastPos;
        private float _speed;
        private float _poseTime, _poseDistance;
        private int _posePeriod;
        private CapsuleCollider _body;
        private GameObject _hitbox;
        private bool _hidden;

        public bool HoldToInteract => false;
        public bool PrimaryHarvests => false;
        public Vector3 FocusPoint => Abed ? _sleeper.Middle : transform.position + Vector3.up * 1.4f;
        public bool OnNavMesh => Agent != null && Agent.enabled && Agent.isOnNavMesh;

        /// <summary>The models of the bodies of <see cref="PersonLook"/>.</summary>
        private static readonly string[] Bodies = { "survivor_f", "colonist_m", "colonist_f2", "colonist_m2", "colonist_f", "colonist_m3", "colonist_f3" };

        private static readonly Color[] Satchels = { new Color(0.4f, 0.33f, 0.24f), new Color(0.2f, 0.22f, 0.27f), new Color(0.31f, 0.2f, 0.13f), new Color(0.33f, 0.35f, 0.26f) };

        /// <summary>
        /// Somebody of the living by their number (<see cref="PersonLook"/>): one of seven models in one of five tints, some with
        /// a satchel. The procedural bodies come in three figures.
        /// </summary>
        public static HumanoidRig.Palette PaletteFor(int look)
        {
            int body = PersonLook.Body(look);
            HumanoidRig.Palette p = Figure(body % 2 == 1 ? 1 : body % 4 == 0 ? 0 : 2);
            if (!CharacterModels.Enabled || !CharacterModels.Available) return p;
            p.Variant = CharacterModels.VariantOf(Bodies[body], p.Female, PersonLook.Tint(look));
            p.Satchel = look % 3 == 0;
            if (p.Satchel) p.Accent = Satchels[look / 3 % Satchels.Length];
            return p;
        }

        private static HumanoidRig.Palette Figure(int figure)
        {
            switch (figure)
            {
                case 0:
                    // Canvas chore coat, ponytail, shoulder satchel.
                    return new HumanoidRig.Palette
                    {
                        Skin = new Color(0.82f, 0.65f, 0.53f),
                        Shirt = new Color(0.53f, 0.33f, 0.2f),
                        Pants = new Color(0.27f, 0.27f, 0.28f),
                        Shoes = new Color(0.26f, 0.18f, 0.12f),
                        Accent = new Color(0.4f, 0.33f, 0.24f),
                        Hair = new Color(0.42f, 0.2f, 0.1f),
                        Under = new Color(0.6f, 0.58f, 0.52f),
                        Eyes = new Color(0.3f, 0.38f, 0.22f),
                        HairStyle = HumanoidRig.HairStyle.Ponytail,
                        Outfit = HumanoidRig.Outfit.WorkJacket,
                        Legwear = HumanoidRig.Legwear.Work,
                        Female = true,
                        Satchel = true,
                        Variant = 0
                    };
                case 1:
                    // Denim jacket, beard and a cap.
                    return new HumanoidRig.Palette
                    {
                        Skin = new Color(0.5f, 0.35f, 0.25f),
                        Shirt = new Color(0.27f, 0.38f, 0.5f),
                        Pants = new Color(0.45f, 0.4f, 0.3f),
                        Shoes = new Color(0.2f, 0.15f, 0.11f),
                        Accent = new Color(0.5f, 0.2f, 0.15f),
                        Hair = new Color(0.1f, 0.08f, 0.07f),
                        Under = new Color(0.74f, 0.7f, 0.62f),
                        HairStyle = HumanoidRig.HairStyle.Crop,
                        Outfit = HumanoidRig.Outfit.Trucker,
                        Legwear = HumanoidRig.Legwear.Work,
                        Headwear = HumanoidRig.Headwear.Cap,
                        Beard = true,
                        Variant = 1
                    };
                default:
                    // Utility vest over a shirt, bob haircut, neck bandana.
                    return new HumanoidRig.Palette
                    {
                        Skin = new Color(0.68f, 0.5f, 0.38f),
                        Shirt = new Color(0.45f, 0.42f, 0.26f),
                        Pants = new Color(0.24f, 0.29f, 0.4f),
                        Shoes = new Color(0.22f, 0.17f, 0.13f),
                        Accent = new Color(0.38f, 0.31f, 0.23f),
                        Hair = new Color(0.11f, 0.08f, 0.07f),
                        Under = new Color(0.44f, 0.47f, 0.52f),
                        Eyes = new Color(0.22f, 0.15f, 0.1f),
                        HairStyle = HumanoidRig.HairStyle.Bob,
                        Outfit = HumanoidRig.Outfit.Vest,
                        Legwear = HumanoidRig.Legwear.Jeans,
                        Female = true,
                        Bandana = true,
                        Variant = 2
                    };
            }
        }

        public static ColonistView Create(Transform parent, ColonistState c, GameController gc)
        {
            var go = new GameObject($"Colonist_{c.Name}");
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(c.Position.ToUnity(), Quaternion.Euler(0, c.Yaw, 0));
            go.layer = Layers.Character;
            var view = go.AddComponent<ColonistView>();
            view.Id = c.Id;
            view._gc = gc;
            var col = go.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0, 0.9f, 0);
            col.height = 1.8f;
            col.radius = 0.3f;
            view._body = col;
            view.Rig = HumanoidRig.Create(go.transform, PaletteFor(c.Outfit), false);
            Shapes.SetLayerRecursive(view.Rig.gameObject, Layers.Character);
            // Interaction hitbox (trigger) so the survivor can be aimed at.
            var hit = new GameObject("Hitbox");
            hit.transform.SetParent(go.transform, false);
            hit.layer = Layers.Interactable;
            view._hitbox = hit;
            var bc = hit.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.center = new Vector3(0, 0.9f, 0);
            bc.size = new Vector3(0.8f, 1.8f, 0.8f);

            var agent = go.AddComponent<NavMeshAgent>();
            agent.areaMask = GameController.OnFoot;
            agent.radius = 0.3f;
            agent.height = 1.8f;
            agent.speed = ColonySystem.WalkSpeed;
            agent.acceleration = 12f;
            agent.angularSpeed = 360f;
            agent.stoppingDistance = c.SeedKey.StartsWith("survivor:cross:", System.StringComparison.Ordinal) ||
                c.SeedKey.StartsWith("survivor:walk:", System.StringComparison.Ordinal) ||
                c.SeedKey.StartsWith("survivor:market:", System.StringComparison.Ordinal) ? .45f : .8f;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
            agent.enabled = false;
            view.Agent = agent;
            go.SetActive(true);
            view._lastPos = go.transform.position;
            return view;
        }

        private void Update()
        {
            if (_gc?.Session == null || !_gc.Session.World.Colonists.TryGetValue(Id, out ColonistState c)) return;
            bool down = c.Activity == ColonistActivity.Down;
            if (down) LeaveDoor();
            if (down && !Rig.IsDead)
            {
                // The body that is laid there later lies the way they faced (WorldSync.Lay), however far this one has turned.
                OutOfBed(Quaternion.Euler(0f, c.Yaw, 0f));
                transform.rotation = Quaternion.Euler(0f, c.Yaw, 0f);
                Rig.LieAs(CorpseRules.PoseSeed(CorpseRules.LookOf(c)), c.Fall, c.FellForward);
            }
            Rig.SetDead(down);
            if (down)
            {
                if (Agent.enabled) Agent.enabled = false;
                if (_hidden) Hide(false);
                Fly(c, Time.deltaTime);
                if (ColonySystem.KilledByInfected(c)) Rig.BleedOut(_gc.Blood, Time.deltaTime);
                Rig.Animate(0f, false, true, Time.deltaTime);
                return;
            }
            // Behind a door there is nobody to see, to talk to or to walk into.
            bool hidden = !c.Recruited && _gc.Session.Colony.IsHidden(c);
            if (hidden != _hidden) Hide(hidden);
            // Also for the way through a door, where somebody else moves the body.
            Rig.Fleeing = ColonySystem.IsFleeing(c);
            Rig.Frightened = ColonySystem.IsAfraid(c);
            bool passing = AtDoor(c, hidden);
            if (GoesToBed(c)) return;
            // In the large region the NavMesh follows the survivor: an agent whose tile went away is
            // taken off and placed again when the NavMesh is back under it.
            if (Agent.enabled && _gc.NavReady && !Agent.isOnNavMesh) Agent.enabled = false;
            if (!Agent.enabled && _gc.NavReady && NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 4f, NavMesh.AllAreas))
            {
                Agent.enabled = true;
                Agent.Warp(hit.position);
            }
            if (_gc.StandsStill)
            {
                if (OnNavMesh) Agent.isStopped = true;
                return;
            }
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            if (OnNavMesh)
            {
                if (!c.Recruited && !c.HasMoveTarget && !Agent.isStopped) Agent.isStopped = true;
                c.Position = transform.position.ToSim();
                if (Agent.velocity.sqrMagnitude > 0.05f)
                {
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(new Vector3(Agent.velocity.x, 0, Agent.velocity.z)), dt * 8f);
                    c.Yaw = transform.eulerAngles.y;
                }
            }
            else
            {
                Vector3 target = c.Position.ToUnity();
                target.y = _gc.Session.World.Layout.FootingAt(c.Position);
                transform.position = Vector3.MoveTowards(transform.position, target, 8f * dt);
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0, c.Yaw, 0), dt * 6f);
            }
            if (!c.Recruited && _gc.Session.Colony.LooksAtBody(c)) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.Euler(0f, c.Yaw, 0f), dt * 200f);
            else if (!c.Recruited && !c.HasMoveTarget && _gc.Player != null && !_gc.Session.Player.InVehicle)
            {
                Vector3 toPlayer = _gc.Player.transform.position - transform.position;
                toPlayer.y = 0;
                if (toPlayer.sqrMagnitude > .01f && toPlayer.sqrMagnitude < 16)
                {
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(toPlayer), dt * 300);
                    c.Yaw = transform.eulerAngles.y;
                }
                // Without hurry to whatever they look at next (ColonySystem.LookAbout).
                else if (OnNavMesh && Agent.velocity.sqrMagnitude <= .05f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.Euler(0f, c.Yaw, 0f), dt * 120f);
            }
            Vector3 pos = transform.position;
            if (_hidden || passing)
            {
                // The one who leads them through the door knows the step.
                Rig.GroundFeet = false;
                _lastPos = pos;
                return;
            }
            _speed = Mathf.Lerp(_speed, new Vector3(pos.x - _lastPos.x, 0, pos.z - _lastPos.z).magnitude / dt, dt * 8f);
            _lastPos = pos;
            // Navigation, targeting and interaction still update above on every frame.
            // Stagger the cost of retargeting the skeleton. Preserve distance through skipped poses.
            // WorldSync creates the first survivors one frame before the camera.
            var camera = _gc.CameraRig != null ? _gc.CameraRig.Camera : null;
            float range = camera != null ? (camera.transform.position - pos).sqrMagnitude : 0f;
            int period = range < 22 * 22 ? 1 : range < 52 * 52 ? 2 : range < 100 * 100 ? 4 : 6;
            if (c.Activity == ColonistActivity.Working) period = 1;
            _poseDistance += _speed * dt;
            _poseTime += dt;
            if (period == _posePeriod && (Time.frameCount + Id.Value) % period != 0 &&
                _poseTime < (period == 2 ? .034f : .067f)) return;
            _posePeriod = period;
            Rig.FeelGround(!_flight.Active, range);
            Rig.Animate(_poseDistance / _poseTime, c.Activity == ColonistActivity.Resting, true, _poseTime);
            _poseTime = _poseDistance = 0;
            if (c.Activity == ColonistActivity.Working && _speed < 0.2f) Rig.PlaySwingIfIdle();
        }

        /// <summary>The floating origin moved, and the body with it: it has walked nowhere, and is put back on the moved NavMesh in the next frame.</summary>
        internal void Shifted()
        {
            if (Agent != null && Agent.enabled) Agent.enabled = false;
            _lastPos = transform.position;
        }

        private void Hide(bool hidden)
        {
            _hidden = hidden;
            Rig.gameObject.SetActive(!hidden || _doorstep != null);
            _hitbox.SetActive(!hidden);
            _body.enabled = !hidden;
        }

        public string Prompt(GameController gc)
        {
            if (!gc.Session.World.Colonists.TryGetValue(Id, out ColonistState c)) return null;
            if (c.Activity == ColonistActivity.Down) return $"{c.Name} (dead)";
            if (!c.Recruited && gc.Session.Colony.AfraidLine(c) != null) return Frightened(c.Name);
            if (!c.Recruited)
                return Invitation(gc, c.Name, gc.Session.Colony.TermsOf(c));
            return $"[E] {c.Name}: {c.Status}  · food {c.Vitals.Hunger:0}% · water {c.Vitals.Thirst:0}% · morale {c.Morale:0} ({MoraleRules.Describe(c.Morale)})";
        }

        internal static string Invitation(GameController gc, string name, Afterfall.Domain.Outbreak.StreetStories.Terms terms) =>
            terms.Settled ? $"[E] Talk to {name}"
                : terms.Item.Length > 0 && terms.Count > 0
                ? $"[E] Talk to {name} — they ask for {Names.Asked(terms.Count, gc.Session.Content.Items.NameOf(terms.Item))} and a free bed"
                : $"[E] Talk to {name} — invite them to your settlement (needs a free bed)";

        internal static string Frightened(string name) => $"[E] Talk to {name} (frightened)";

        public void Interact(GameController gc)
        {
            if (!gc.Session.World.Colonists.TryGetValue(Id, out ColonistState c)) return;
            if (!c.Recruited)
            {
                OpResult r = gc.Session.Recruit(Id);
                gc.Toast(r.Message, r.Ok ? Severity.Success : Severity.Warning);
                return;
            }
            string fails = c.RecentFailures.Count > 0 ? $" Last problem: {c.RecentFailures[0]}" : "";
            gc.Toast($"{c.Name}: \"{c.Status}.\"{fails}", Severity.Info);
        }

        public void InteractHeld(GameController gc, float dt) { }
    }

    /// <summary>Moves colonists with their NavMeshAgent; falls back to straight lines without a view or NavMesh.</summary>
    public sealed class NavColonistMovement : IColonistMovement, IColonistRoom
    {
        private readonly GameController _gc;
        private readonly DirectColonistMovement _fallback = new DirectColonistMovement();

        public NavColonistMovement(GameController gc)
        {
            _gc = gc;
            _fallback.GroundHeight = p => gc.Session.World.Layout.FootingAt(p);
        }

        public bool Step(ColonistState c, float speed, float arriveDistance, float dt)
        {
            ColonistView v = _gc.Sync != null ? _gc.Sync.ColonistViewOf(c.Id) : null;
            // Nowhere before they are out of bed and on their feet. In it they have arrived, however far from its middle they left the floor.
            if (v != null && v.Abed) return v.IsInBedAt(c.MoveTarget);
            if (v == null || !v.OnNavMesh) return _fallback.Step(c, speed, arriveDistance, dt);
            Vector3 target = c.MoveTarget.ToUnity();
            Vector3 flat = v.transform.position - target;
            flat.y = 0f;
            if (flat.magnitude <= arriveDistance)
            {
                v.Agent.isStopped = true;
                return true;
            }
            v.Agent.isStopped = false; // also clears a pause stop
            v.Agent.speed = speed;
            if (float.IsNaN(v.LastDestination.x) || (target - v.LastDestination).sqrMagnitude > 0.25f)
            {
                v.LastDestination = target;
                v.StalledTime = 0f;
                if (!v.Agent.SetDestination(target)) return _fallback.Step(c, speed, arriveDistance, dt);
            }
            bool stalled = !v.Agent.pathPending && v.Agent.pathStatus != NavMeshPathStatus.PathComplete && v.Agent.velocity.sqrMagnitude < 0.04f;
            v.StalledTime = stalled ? v.StalledTime + dt : 0f;
            // A closed door carves the NavMesh, so the path ends at it: open it (if unlocked) and go on.
            if (stalled && v.StalledTime > 0.3f && _gc.Doors != null && _gc.Doors.TryOpenNear(c))
            {
                v.StalledTime = 0f;
                v.LastDestination = new Vector3(float.NaN, float.NaN, float.NaN);
            }
            // A target inside a carved obstacle (crate, machine) can only be approached to its edge.
            return !v.Agent.pathPending && v.Agent.remainingDistance <= Mathf.Max(v.Agent.stoppingDistance, arriveDistance) && flat.magnitude <= arriveDistance + 1.5f;
        }

        public bool CannotReach(ColonistState c)
        {
            ColonistView v = _gc.Sync != null ? _gc.Sync.ColonistViewOf(c.Id) : null;
            // The clock is that of the last goal stepped towards. A new one has not been tried yet.
            return v != null && v.OnNavMesh && v.StalledTime > StallLimit && (c.MoveTarget.ToUnity() - v.LastDestination).sqrMagnitude <= 0.25f;
        }

        public bool CanWalk(ColonistState c)
        {
            ColonistView v = _gc.Sync != null ? _gc.Sync.ColonistViewOf(c.Id) : null;
            return v != null && v.OnNavMesh;
        }

        public Vec3 Towards(ColonistState c, Vec3 place)
        {
            ColonistView v = _gc.Sync != null ? _gc.Sync.ColonistViewOf(c.Id) : null;
            if (v == null || !_gc.NavReady) return c.Position;
            // Whoever a car has thrown has no agent any more: the ground is asked from where they are.
            int walked = v.Agent.areaMask;
            if (!NavMesh.SamplePosition(c.Position.ToUnity(), out NavMeshHit from, 0.8f, walked)) return c.Position;
            if (NavMesh.Raycast(from.position, place.ToUnity(), out NavMeshHit wall, walked)) return wall.position.ToSim();
            return NavMesh.SamplePosition(place.ToUnity(), out NavMeshHit there, 0.8f, walked) ? there.position.ToSim() : c.Position;
        }

        /// <summary>Game seconds a colonist may stand at the end of a partial path before the job is given up.</summary>
        public const float StallLimit = 4f;
    }
}
