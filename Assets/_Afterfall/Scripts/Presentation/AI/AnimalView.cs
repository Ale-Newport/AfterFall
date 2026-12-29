using Afterfall.Core;
using Afterfall.Domain.Animals;
using Afterfall.Domain.Events;
using UnityEngine;
using UnityEngine.AI;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Body of a head of livestock (<see cref="AnimalState"/>): a code-art sheep on the NavMesh whose fleece grows and is shorn,
    /// whose head goes down to graze, eat and drink, and whose legs walk; a collar and a leash to the survivor's hand while it
    /// is led (trailing on the ground when the lead slipped), and a bow tie on a prize one. Decoration only: no solid collider,
    /// just a trigger to aim at.
    /// </summary>
    public sealed partial class AnimalView : EntityView, IInteractable
    {
        public NavMeshAgent Agent;
        public Vector3 LastDestination = new Vector3(float.NaN, 0, 0);
        private GameController _gc;
        private Transform _fleece, _topknot, _head, _collar, _bow, _leash;
        private readonly Transform[] _legs = new Transform[4];
        private string _bowItem = "";
        private Vector3 _lastPos;
        private float _speed, _gait, _graze;

        /// <summary>A grazing sheep lifts its head to watch the survivor within this distance.</summary>
        public const float WatchDistance = 4f;

        public bool HoldToInteract => false;
        public bool PrimaryHarvests => false;
        public Vector3 FocusPoint => transform.position + Vector3.up * 0.7f;
        public bool OnNavMesh => Agent != null && Agent.enabled && Agent.isOnNavMesh;

        /// <summary>Where the leash clips on, in world space.</summary>
        public Vector3 CollarPoint => _collar != null ? _collar.position + _collar.forward * 0.12f : FocusPoint;

        public static AnimalView Create(Transform parent, AnimalState a, GameController gc)
        {
            var go = new GameObject($"Animal_{a.Name}");
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(a.Position.ToUnity(), Quaternion.Euler(0f, a.Yaw, 0f));
            go.layer = Layers.Character;
            var view = go.AddComponent<AnimalView>();
            view.Id = a.Id;
            view._gc = gc;
            view.BuildBody(MeshFactory.SheepLookFor(a.Id.Value));

            // A trigger to aim at (the survivor walks through livestock rather than being blocked by it).
            var hit = new GameObject("Hitbox");
            hit.transform.SetParent(go.transform, false);
            hit.layer = Layers.Interactable;
            var bc = hit.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.center = new Vector3(0f, 0.6f, 0.05f);
            bc.size = new Vector3(0.75f, 1.0f, 1.3f);

            var agent = go.AddComponent<NavMeshAgent>();
            agent.areaMask = GameController.OnFoot;
            agent.radius = 0.35f;
            agent.height = 0.95f;
            agent.speed = LivestockRules.WalkSpeed;
            agent.acceleration = 10f;
            agent.angularSpeed = 300f;
            agent.stoppingDistance = 0.4f;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
            agent.enabled = false;
            view.Agent = agent;
            go.SetActive(true);
            view._lastPos = go.transform.position;
            return view;
        }

        private void BuildBody(MeshFactory.SheepLook look)
        {
            Material knit = MaterialLibrary.Surface(Art.CharacterSurfaces.Knit, Color.white, objectSpace: true, tileScale: 0.6f);
            Material skin = MaterialLibrary.Surface(Art.Surface.Skin, Color.white, objectSpace: true);
            Material leather = MaterialLibrary.Surface(Art.Surface.Leather, Color.white, objectSpace: true, tileScale: 0.4f);
            Material cloth = MaterialLibrary.Surface(Art.Surface.Fabric, Color.white, objectSpace: true, tileScale: 0.3f);
            Shapes.Mesh(transform, "Body", MeshFactory.SheepBody(look), skin, Vector3.zero);
            _fleece = Shapes.Mesh(transform, "Fleece", MeshFactory.SheepFleece(look), knit, Vector3.zero).transform;
            _head = new GameObject("Head").transform;
            _head.SetParent(transform, false);
            _head.localPosition = new Vector3(0f, 0.76f, 0.44f);
            Shapes.Mesh(_head, "Face", MeshFactory.SheepHead(look), skin, Vector3.zero);
            _topknot = Shapes.Mesh(_head, "Topknot", MeshFactory.SheepTopknot(look), knit, Vector3.zero).transform;
            Vector3[] hips = { new Vector3(0.13f, 0.46f, 0.27f), new Vector3(-0.13f, 0.46f, 0.27f), new Vector3(0.13f, 0.46f, -0.3f), new Vector3(-0.13f, 0.46f, -0.3f) };
            for (int i = 0; i < 4; i++) _legs[i] = Shapes.Mesh(transform, "Leg" + i, MeshFactory.SheepLeg(look), skin, hips[i]).transform;
            _collar = Shapes.Mesh(transform, "Collar", MeshFactory.SheepCollar(), leather, new Vector3(0f, 0.74f, 0.43f), Quaternion.Euler(45f, 0f, 0f)).transform;
            _collar.gameObject.SetActive(false);
            _leash = Shapes.Part(transform, "Leash", MeshFactory.Cylinder(6), cloth, Vector3.zero, Vector3.one, null, false).transform;
            _leash.GetComponent<MeshRenderer>().sharedMaterial = MaterialLibrary.Lit(new Color(0.69f, 0.23f, 0.18f), 0.2f);
            _leash.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (_gc?.Session == null || !_gc.Session.World.Animals.TryGetValue(Id, out AnimalState a)) return;
            // The NavMesh follows the survivor in a large world: an agent whose tile went away is placed again when it is back.
            if (Agent.enabled && _gc.NavReady && !Agent.isOnNavMesh) Agent.enabled = false;
            Vector3 domain = a.Position.ToUnity();
            // Moved by the simulation itself (a tour, a load): the body goes there.
            if ((new Vector3(domain.x, 0f, domain.z) - new Vector3(transform.position.x, 0f, transform.position.z)).sqrMagnitude > 16f)
            {
                domain.y = _gc.GroundHeight(domain);
                if (Agent.enabled) Agent.Warp(domain);
                else transform.position = domain;
                LastDestination = new Vector3(float.NaN, 0f, 0f);
                _lastPos = transform.position;
            }
            if (!Agent.enabled && _gc.NavReady && NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 4f, NavMesh.AllAreas))
            {
                Agent.enabled = true;
                Agent.Warp(hit.position);
            }
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            if (_gc.StandsStill)
            {
                if (OnNavMesh) Agent.isStopped = true;
                Dress(a);
                return;
            }
            if (OnNavMesh)
            {
                a.Position = transform.position.ToSim();
                bool feeds = a.Until > 0.0 && (a.Activity == AnimalActivity.Eating || a.Activity == AnimalActivity.Drinking);
                if (feeds) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, a.Yaw, 0f), dt * 5f);
                else if (Agent.velocity.sqrMagnitude > 0.02f)
                {
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(new Vector3(Agent.velocity.x, 0f, Agent.velocity.z)), dt * 6f);
                    a.Yaw = transform.eulerAngles.y;
                }
            }
            else
            {
                Vector3 target = a.Position.ToUnity();
                target.y = _gc.GroundHeight(target);
                transform.position = Vector3.MoveTowards(transform.position, target, 8f * dt);
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, a.Yaw, 0f), dt * 5f);
            }
            Vector3 pos = transform.position;
            _speed = Mathf.Lerp(_speed, new Vector3(pos.x - _lastPos.x, 0f, pos.z - _lastPos.z).magnitude / dt, dt * 8f);
            _lastPos = pos;
            Animate(a, dt);
            Dress(a);
        }

        /// <summary>The floating origin moved, and the body with it: it has walked nowhere, and is put back on the moved NavMesh in the next frame.</summary>
        internal void Shifted()
        {
            if (Agent != null && Agent.enabled) Agent.enabled = false;
            _lastPos = transform.position;
        }

        /// <summary>Legs walk with the speed; the head goes down to crop the grass when it stands, and to the feed or the water.</summary>
        private void Animate(AnimalState a, float dt)
        {
            _gait += dt * Mathf.Lerp(0f, 9f, Mathf.Clamp01(_speed / 1.2f)) * (1f + Mathf.Clamp01((_speed - 1.5f) / 4f) * 0.8f);
            float swing = Mathf.Clamp01(_speed / 0.8f) * (_speed > 3f ? 34f : 24f);
            for (int i = 0; i < 4; i++)
            {
                // Diagonal pairs move together (a walk and a trot both read right at this size).
                float phase = (i == 0 || i == 3) ? 0f : Mathf.PI;
                _legs[i].localRotation = Quaternion.Euler(Mathf.Sin(_gait + phase) * swing, 0f, 0f);
            }
            bool standing = _speed < 0.15f;
            bool down = standing && (a.Activity == AnimalActivity.Eating || a.Activity == AnimalActivity.Drinking || (a.Activity == AnimalActivity.Grazing && !a.Led));
            // Grazing: down most of the time, up now and then to look about, and up to watch the survivor close by.
            if (down && a.Activity == AnimalActivity.Grazing)
            {
                bool watching = _gc.Player != null && (transform.position - _gc.Player.transform.position).sqrMagnitude < WatchDistance * WatchDistance;
                down = !watching && Mathf.Repeat(Time.time * 0.13f + Id.Value * 0.37f, 1f) < 0.72f;
            }
            _graze = Mathf.MoveTowards(_graze, down ? 1f : 0f, dt * 1.8f);
            float chew = down ? Mathf.Sin(Time.time * 7f + Id.Value) * 3f : 0f;
            _head.localRotation = Quaternion.Euler(Mathf.Lerp(-8f, 52f, _graze) + chew + Mathf.Sin(_gait * 2f) * 3f * Mathf.Clamp01(_speed), 0f, 0f);
            _head.localPosition = new Vector3(0f, Mathf.Lerp(0.76f, 0.62f, _graze), Mathf.Lerp(0.44f, 0.5f, _graze));
        }

        /// <summary>The fleece as grown, the collar and leash, the bow tie.</summary>
        private void Dress(AnimalState a)
        {
            float f = Mathf.Clamp01(a.Fleece);
            bool woolly = f > 0.06f;
            if (_fleece.gameObject.activeSelf != woolly) _fleece.gameObject.SetActive(woolly);
            if (_topknot.gameObject.activeSelf != woolly) _topknot.gameObject.SetActive(woolly);
            if (woolly)
            {
                float s = Mathf.Lerp(0.74f, 1f, f);
                _fleece.localScale = new Vector3(s, Mathf.Lerp(0.8f, 1f, f), s);
                _fleece.localPosition = new Vector3(0f, (1f - Mathf.Lerp(0.8f, 1f, f)) * 0.62f, 0f);
                _topknot.localScale = Vector3.one * Mathf.Lerp(0.5f, 1f, f);
            }
            bool clipped = a.Leash.Length > 0;
            if (_collar.gameObject.activeSelf != clipped) _collar.gameObject.SetActive(clipped);
            if (_bowItem != a.BowTie)
            {
                _bowItem = a.BowTie;
                if (_bow != null) Destroy(_bow.gameObject);
                _bow = null;
                if (_bowItem.Length > 0)
                {
                    Color c = BowColor(_bowItem);
                    _bow = Shapes.Mesh(transform, "BowTie", MeshFactory.AnimalBowTie(c), MaterialLibrary.Surface(Art.Surface.Fabric, Color.white, objectSpace: true, tileScale: 0.2f),
                        Vector3.zero).transform;
                }
            }
            if (_bow != null)
            {
                _bow.localPosition = Vector3.Lerp(new Vector3(0f, 0.62f, 0.46f), new Vector3(0f, 0.6f, 0.53f), f);
                _bow.localRotation = Quaternion.Euler(Mathf.Lerp(45f, -30f, f), 0f, 0f);
            }
            Leash(a, clipped);
        }

        /// <summary>A bow tie's colour from its catalogue entry (the first of its art colours).</summary>
        private Color BowColor(string itemId)
        {
            if (_gc.Session.Content.Items.TryGet(itemId, out var def) && def.Art?.Colors != null && def.Art.Colors.Length > 0 &&
                ColorUtility.TryParseHtmlString(def.Art.Colors[0], out Color c)) return c;
            return new Color(0.56f, 0.17f, 0.23f);
        }

        /// <summary>The lead from the collar to the survivor's hand, or trailing on the ground from a slipped one.</summary>
        private void Leash(AnimalState a, bool clipped)
        {
            if (!clipped)
            {
                if (_leash.gameObject.activeSelf) _leash.gameObject.SetActive(false);
                return;
            }
            Vector3 from = CollarPoint;
            Vector3 to;
            Transform hand = a.Led && _gc.Player != null && _gc.Player.Rig != null ? _gc.Player.Rig.Hand : null;
            if (hand != null) to = hand.position;
            else
            {
                Vector3 ahead = transform.position + transform.forward * 0.9f + transform.right * 0.25f;
                ahead.y = _gc.GroundHeight(ahead) + 0.02f;
                to = ahead;
            }
            Vector3 d = to - from;
            float len = d.magnitude;
            if (len < 0.05f || len > 30f)
            {
                if (_leash.gameObject.activeSelf) _leash.gameObject.SetActive(false);
                return;
            }
            if (!_leash.gameObject.activeSelf) _leash.gameObject.SetActive(true);
            _leash.position = from;
            _leash.rotation = Quaternion.FromToRotation(Vector3.up, d / len);
            _leash.localScale = new Vector3(0.012f, len, 0.012f);
        }

        public string Prompt(GameController gc)
        {
            if (!gc.Session.World.Animals.TryGetValue(Id, out AnimalState a)) return null;
            string fleece = a.Fleece >= LivestockRules.MinFleece ? $"[R] Shear ({a.Fleece * 100f:0}% fleece)" : $"fleece {a.Fleece * 100f:0}% grown";
            string needs = a.Kept ? $" · fed {a.Fed * 100f:0}% · water {a.Watered * 100f:0}%" : "";
            string bow = a.BowTie.Length > 0 ? " · [Hold X] Untie the bow tie" : "";
            if (a.Led) return $"[E] Let {a.Name} go{(LivestockRules.AtSettlement(gc.Session.World, a.Position) ? " here (kept at the settlement)" : "")} · {fleece}{needs}{bow}";
            string lead = a.Leash.Length > 0 ? $"[E] Take up {a.Name}'s lead" : $"[E] Lead {a.Name} the {LivestockRules.KindOf(a).Name} (uses a leash)";
            return $"{lead} · {fleece}{needs}{bow}";
        }

        public void Interact(GameController gc)
        {
            if (!gc.Session.World.Animals.TryGetValue(Id, out AnimalState a)) return;
            OpResult r = a.Led ? gc.Session.LetAnimalGo(Id) : gc.Session.LeadAnimal(Id);
            gc.Toast(r.Message, r.Ok ? Severity.Info : Severity.Warning);
        }

        public void InteractHeld(GameController gc, float dt) { }
    }

    /// <summary>Walks livestock on the NavMesh through their views; straight over the ground for animals with no view.</summary>
    public sealed class NavAnimalMovement : IAnimalMovement
    {
        private readonly GameController _gc;
        private readonly DirectAnimalMovement _fallback = new DirectAnimalMovement();

        public NavAnimalMovement(GameController gc)
        {
            _gc = gc;
            _fallback.GroundHeight = p => gc.Session.World.Layout.HeightAt(p.X, p.Z);
        }

        public bool Step(AnimalState a, float speed, float arriveDistance, float dt)
        {
            AnimalView v = _gc.Sync != null ? _gc.Sync.AnimalViewOf(a.Id) : null;
            if (v == null || !v.OnNavMesh) return _fallback.Step(a, speed, arriveDistance, dt);
            Vector3 target = a.MoveTarget.ToUnity();
            Vector3 flat = v.transform.position - target;
            flat.y = 0f;
            if (flat.magnitude <= arriveDistance)
            {
                v.Agent.isStopped = true;
                return true;
            }
            v.Agent.isStopped = false;
            v.Agent.speed = speed;
            if (float.IsNaN(v.LastDestination.x) || (target - v.LastDestination).sqrMagnitude > 0.25f)
            {
                v.LastDestination = target;
                if (!v.Agent.SetDestination(target)) return _fallback.Step(a, speed, arriveDistance, dt);
            }
            // A spot it cannot reach (inside a building, over water) counts as reached at the end of its path.
            bool stuck = !v.Agent.pathPending && v.Agent.pathStatus != NavMeshPathStatus.PathComplete && v.Agent.velocity.sqrMagnitude < 0.02f;
            bool there = stuck || (!v.Agent.pathPending && v.Agent.remainingDistance <= Mathf.Max(v.Agent.stoppingDistance, arriveDistance) && flat.magnitude <= arriveDistance + 1.2f);
            // Told to stand, it would still walk on to the very place.
            if (there) v.Agent.isStopped = true;
            return there;
        }
    }
}
