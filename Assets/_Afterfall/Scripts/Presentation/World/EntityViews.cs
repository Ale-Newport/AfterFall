using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Animals;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;
using Afterfall.Domain.Events;
using Afterfall.Domain.Industry;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using UnityEngine;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    /// <summary>Something the player can aim at and use with the interact key.</summary>
    public interface IInteractable
    {
        /// <summary>Prompt text such as "[E] Chop Pine Tree"; null when nothing can be done.</summary>
        string Prompt(GameController gc);

        void Interact(GameController gc);

        /// <summary>True if holding the interact key performs continuous work (construction).</summary>
        bool HoldToInteract { get; }

        void InteractHeld(GameController gc, float dt);

        /// <summary>True if the primary action (left click) should harvest instead of attack.</summary>
        bool PrimaryHarvests { get; }

        Vector3 FocusPoint { get; }
    }

    /// <summary>Base class for GameObjects that visualise a domain entity.</summary>
    public abstract class EntityView : MonoBehaviour
    {
        public EntityId Id;

        /// <summary>
        /// Where a hand takes something lying on the ground (a branch pile, a dropped bundle): its edge
        /// nearest <paramref name="from"/>, a little in, at about half its height and never more than 35 cm up.
        /// </summary>
        public static Vector3 PickPoint(Transform root, Vector3 from)
        {
            Vector3 ground = root.position;
            if (!NearEdge(root, from, 0.12f, out Vector3 p, out Bounds b)) return ground + Vector3.up * 0.1f;
            p.y = ground.y + Mathf.Clamp((b.max.y - ground.y) * 0.6f, 0.06f, 0.35f);
            return p;
        }

        /// <summary>
        /// The point of <paramref name="root"/>'s drawn shape nearest <paramref name="from"/> seen from above,
        /// moved <paramref name="inset"/> in toward its middle (y left at 0), and the shape's bounds.
        /// </summary>
        protected static bool NearEdge(Transform root, Vector3 from, float inset, out Vector3 point, out Bounds bounds)
        {
            point = root.position;
            bounds = new Bounds(root.position, Vector3.zero);
            Renderer[] rs = root.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return false;
            bounds = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) bounds.Encapsulate(rs[i].bounds);
            Vector3 centre = new Vector3(bounds.center.x, 0f, bounds.center.z);
            Vector3 near = bounds.ClosestPoint(new Vector3(from.x, bounds.center.y, from.z));
            near.y = 0f;
            point = Vector3.MoveTowards(near, centre, inset);
            return true;
        }
    }

    /// <summary>
    /// A harvestable node. Most are gathered with a click; a car wreck is salvaged only by holding the
    /// interact key (never by a stray click), and a gas station pump opens the pump window instead.
    /// </summary>
    public sealed class ResourceNodeView : EntityView, IInteractable
    {
        public ResourceNodeDefinition Def;
        public bool BuiltDepleted;
        private float _held, _lastHeld;

        public bool IsPump => Def.Id == Afterfall.Domain.Vehicles.FuelRules.PumpNode;
        public bool Deliberate => Def.HoldSeconds > 0f;

        public bool HoldToInteract => Deliberate;
        public bool PrimaryHarvests => !IsPump && !Deliberate;
        public Vector3 FocusPoint => transform.position + Vector3.up;

        /// <summary>Progress (0–1) of holding the key on a wreck; it lapses when the key is let go.</summary>
        public float HoldProgress => Time.time - _lastHeld < 0.4f ? Mathf.Clamp01(_held / Def.HoldSeconds) : 0f;

        public string Prompt(GameController gc)
        {
            if (!gc.Session.World.ResourceNodes.TryGetValue(Id, out ResourceNodeState n)) return null;
            if (IsPump)
            {
                ResourceNodeState pump = gc.Session.Fuel.Pump(Id);
                string problem = Afterfall.Domain.Vehicles.FuelRules.PumpProblem(pump);
                return problem.Length > 0 ? $"Fuel pump — {problem}" : $"[E] Use the fuel pump — {pump.FuelLitres:0} L left in the station tank (hand crank)";
            }
            if (n.Depleted) return $"{Def.Name} (exhausted)";
            string tool = Def.RequiredTool != ToolType.None ? $"  — needs {HarvestRules.ToolName(Def.RequiredTool)}" : Def.PreferredTool != ToolType.None ? $"  — faster with {HarvestRules.ToolName(Def.PreferredTool)}" : "";
            if (Deliberate)
            {
                float p = HoldProgress;
                return p > 0f ? $"Salvaging the {Def.Name.ToLowerInvariant()}… {p * 100f:0}%" : $"{Def.Name} — burnt out, not a working vehicle · [Hold E] {Def.Verb} for scrap{tool}";
            }
            return $"[E / LMB] {Def.Verb} {Def.Name}{tool}";
        }

        public void Interact(GameController gc)
        {
            if (IsPump) gc.OpenPump(this);
            else if (Deliberate)
            {
                _held = 0f;
                _lastHeld = Time.time;
            }
            else gc.HarvestTarget(this);
        }

        public void InteractHeld(GameController gc, float dt)
        {
            if (!Deliberate) return;
            if (Time.time - _lastHeld > 0.4f) _held = 0f;
            _lastHeld = Time.time;
            _held += dt;
            if (_held < Def.HoldSeconds) return;
            _held = 0f;
            gc.HarvestTarget(this);
        }
    }

    public sealed class DropView : EntityView, IInteractable
    {
        public bool HoldToInteract => false;
        public bool PrimaryHarvests => false;
        public Vector3 FocusPoint => transform.position + Vector3.up * 0.3f;

        public string Prompt(GameController gc)
        {
            if (!gc.Session.World.Drops.TryGetValue(Id, out WorldDrop d)) return null;
            return $"[E] Open {d.Label}";
        }

        public void Interact(GameController gc)
        {
            if (!gc.Session.World.Drops.TryGetValue(Id, out WorldDrop d)) return;
            gc.Player.Act(BodyAction.PickUp, PickPoint(transform, gc.Player.transform.position));
            // Each thing taken out of the bundle is picked up off the ground again.
            gc.Ui.OpenContainer(d.Contents.Id, d.Label, () =>
            {
                if (this != null) gc.Player.Act(BodyAction.PickUp, PickPoint(transform, gc.Player.transform.position));
            });
        }

        public void InteractHeld(GameController gc, float dt) { }
    }

    public sealed class WaterInteractable : MonoBehaviour, IInteractable
    {
        public bool HoldToInteract => false;
        public bool PrimaryHarvests => false;
        public Vector3 FocusPoint => transform.position;
        public string Prompt(GameController gc) => "[E] Drink from the lake";

        public void Interact(GameController gc)
        {
            OpResult r = gc.Session.DrinkFromWater();
            gc.Toast(r.Message, r.Ok ? Severity.Info : Severity.Warning);
        }

        public void InteractHeld(GameController gc, float dt) { }
    }

    public sealed class StructureView : EntityView, IInteractable
    {
        public BuildingDefinition Def;
        public bool BuiltComplete;
        private Transform _engine, _fire, _lampHead, _indicator, _crops, _soil, _leaf;
        // The plant shapes a plot can show (leafy, grain, tall, vine, flower), in the order of CropFormNames.
        private Transform[] _cropForms;
        private static readonly string[] CropFormNames = { "leafy", "grain", "tall", "vine", "flower" };
        private static readonly string[] CropFormParts = { "Crops", "CropsGrain", "CropsTall", "CropsVine", "CropsFlower" };
        private BoxCollider _leafCollider;
        private UnityEngine.AI.NavMeshObstacle _leafObstacle;
        private float _leafAngle;
        private Material _soilMat;
        private Light _light, _fireLight;
        private Material _fireMat, _lampMat;
        private Vector3 _indicatorScale = Vector3.one, _fireScale = Vector3.one;
        private float _vibe, _nextSmoke, _nextSparks;
        // A wall's finish as drawn, and the lining that shows it (FinishLinings).
        private string _finish = "";
        private GameObject _lining;
        private string _padlock = "";
        private GameObject _padlockGo;

        public bool HoldToInteract => !BuiltComplete;
        public bool PrimaryHarvests => false;
        public Vector3 FocusPoint => transform.position + Vector3.up * Mathf.Max(0.5f, Def.SizeY * 0.5f);

        /// <summary>Pieces at most this tall are taken from on top (tables, counters, desks, crates); taller ones at a shelf inside.</summary>
        private const float TopReachHeight = 1.3f;

        /// <summary>
        /// Where a hand takes something kept in this piece of furniture, from <paramref name="from"/>, worked
        /// out on its footprint (furniture is modelled about its base centre, the open side toward +z): on its
        /// top, 14 cm in from the edge nearest the survivor, for a table, counter, desk, sink or crate; in
        /// through the front at about a metre up (a shelf at waist to chest height) for a bookcase, store
        /// shelf, locker, wardrobe or fridge.
        /// </summary>
        public Vector3 TakePoint(Vector3 from)
        {
            float hx = Mathf.Max(0.05f, Def.SizeX * 0.5f), hz = Mathf.Max(0.05f, Def.SizeZ * 0.5f), top = Def.SizeY;
            Vector3 l = transform.InverseTransformPoint(from);
            Vector3 p;
            if (top <= TopReachHeight)
            {
                // The nearest point of the top's outline, moved in toward its middle.
                p = new Vector3(Mathf.Clamp(l.x, -hx, hx), 0f, Mathf.Clamp(l.z, -hz, hz));
                p = Vector3.MoveTowards(p, Vector3.zero, Mathf.Min(0.14f, Mathf.Min(hx, hz)));
                p.y = top + 0.03f;
            }
            else p = new Vector3(Mathf.Clamp(l.x, -hx + 0.2f, hx - 0.2f), Mathf.Clamp(1.0f, 0.3f, top - 0.3f), hz - 0.14f);
            return transform.TransformPoint(p);
        }

        public void CacheParts()
        {
            _engine = _fire = _lampHead = _indicator = _soil = _leaf = null;
            _cropForms = new Transform[CropFormParts.Length];
            FindParts(transform);
            _crops = _cropForms[0];
            if (_leaf != null && Def.IsDoor && BuiltComplete) SetUpDoorLeaf();
            if (_soil != null && BuiltComplete)
            {
                _soilMat = new Material(_soil.GetComponent<Renderer>().sharedMaterial);
                _soil.GetComponent<Renderer>().sharedMaterial = _soilMat;
            }
            if (_indicator != null) _indicatorScale = _indicator.localScale;
            // Firelight spilling out of the furnace mouth onto the ground in front, or rising from a campfire.
            if (_fire != null && BuiltComplete) SetUpFire(Def.Heater != null ? new Vector3(0f, 0.7f, 0f) : new Vector3(0f, 0.25f, 0.8f));
            if (_lampHead != null && BuiltComplete)
            {
                _lampMat = MaterialLibrary.EmissiveInstance(new Color(0.85f, 0.82f, 0.7f), Color.black);
                _lampHead.GetComponent<Renderer>().sharedMaterial = _lampMat;
                var lgo = new GameObject("Light");
                lgo.transform.SetParent(_lampHead, false);
                lgo.transform.localPosition = new Vector3(0, -0.3f, 0);
                _light = lgo.AddComponent<Light>();
                _light.type = LightType.Point;
                _light.range = Def.Light?.Range ?? 12f;
                _light.intensity = 0f;
                _light.color = new Color(1f, 0.86f, 0.62f);
                _light.shadows = LightShadows.None;
            }
        }

        /// <summary>
        /// The door leaf's collider and NavMesh obstacle swing with it. The collider is left out of the
        /// NavMesh bake, so the doorway stays walkable, and the obstacle carves it only while the door is closed.
        /// </summary>
        private void SetUpDoorLeaf()
        {
            float w = Def.SizeX - StructureModels.DoorHingeInset - 0.055f, h = Def.SizeY - 0.07f;
            var go = new GameObject("LeafCollider");
            go.transform.SetParent(_leaf, false);
            go.layer = Layers.Structure;
            _leafCollider = go.AddComponent<BoxCollider>();
            _leafCollider.center = new Vector3(w * 0.5f, h * 0.5f, 0f);
            _leafCollider.size = new Vector3(w, h, StructureModels.DoorLeafThickness + 0.02f);
            var mod = go.AddComponent<Unity.AI.Navigation.NavMeshModifier>();
            mod.ignoreFromBuild = true;
            _leafObstacle = go.AddComponent<UnityEngine.AI.NavMeshObstacle>();
            _leafObstacle.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
            _leafObstacle.center = _leafCollider.center;
            _leafObstacle.size = new Vector3(w + 0.1f, h, 0.3f);
            _leafObstacle.carving = true;
            _leafObstacle.carveOnlyStationary = false;
        }

        private float _leafLatch;

        /// <summary>
        /// The knob on the face of the leaf toward <paramref name="from"/>, as a function that follows the leaf as it
        /// swings (the side is chosen once, so the hand keeps the same knob).
        /// </summary>
        public System.Func<HandHold> DoorHandle(Vector3 from)
        {
            if (_leaf == null) return () => new HandHold(transform.position + Vector3.up, Vector3.zero, Vector3.zero);
            float w = Def.SizeX - StructureModels.DoorHingeInset - 0.055f;
            float side = _leaf.InverseTransformPoint(from).z < 0f ? -1f : 1f;
            Vector3 knob = new Vector3(w - 0.08f, 1.0f, side * (StructureModels.DoorLeafThickness * 0.5f + 0.035f));
            Transform leaf = _leaf;
            // The palm against the knob, toward the leaf; the fingers wrap round it, pointing toward the hinge.
            return () => leaf != null
                ? new HandHold(leaf.TransformPoint(knob), leaf.TransformDirection(new Vector3(0f, 0f, -side)), leaf.TransformDirection(Vector3.left))
                : new HandHold(transform.position + Vector3.up, Vector3.zero, Vector3.zero);
        }

        /// <summary>Holds the leaf still for <paramref name="seconds"/> while the survivor's hand reaches the knob.</summary>
        public void LatchDoor(float seconds) => _leafLatch = seconds;

        /// <summary>The game it stands in, for the sounds a door makes.</summary>
        internal GameController Game;

        private bool _doorKnown, _doorWasOpen, _doorToShut;

        // The latch is heard when the leaf begins to move, and the frame when it comes home, whoever moves it.
        private void HearDoor(bool broken, bool open)
        {
            AudioDirector audio = Game != null ? Game.Audio : null;
            if (_doorKnown && !broken && open != _doorWasOpen && audio != null)
            {
                if (open) audio.PlayAt(DoorSound(true), transform.position + Vector3.up, 0.7f, 0.05f);
                _doorToShut = !open;
            }
            _doorKnown = true;
            _doorWasOpen = open;
            if (!_doorToShut || _leafAngle < -9f) return;
            _doorToShut = false;
            audio.PlayAt(DoorSound(false), transform.position + Vector3.up, 0.7f, 0.05f);
        }

        private string DoorSound(bool open) => Def.Id == "door_entrance" ? open ? "door_metal_open" : "door_metal_close" : open ? "door_wood_open" : "door_wood_close";

        /// <summary>Doors swing open (toward their front), and a broken door hangs askew and stops blocking.</summary>
        private void AnimateDoor(Structure s, float dt)
        {
            if (_leafLatch > 0f)
            {
                _leafLatch -= dt;
                return;
            }
            bool broken = DoorRules.IsBroken(s, Def);
            float target = broken ? -72f : s.DoorOpen ? -95f : 0f;
            HearDoor(broken, s.DoorOpen);
            _leafAngle = Mathf.MoveTowards(_leafAngle, target, 220f * dt);
            _leaf.localRotation = Quaternion.Euler(0f, _leafAngle, broken ? 7f : 0f);
            bool blocking = !broken && !s.DoorOpen;
            if (_leafCollider != null) _leafCollider.enabled = !broken;
            if (_leafObstacle != null && _leafObstacle.enabled != blocking) _leafObstacle.enabled = blocking;
        }

        /// <summary>Whether the door's NavMesh obstacle is carving (closed and intact).</summary>
        public bool DoorBlocksNavigation => _leafObstacle != null && _leafObstacle.enabled;

        // Every name is read once: Unity makes a new string each time it is asked for one. The first part of a name counts.
        private void FindParts(Transform t)
        {
            string name = t.name;
            int crop = System.Array.IndexOf(CropFormParts, name);
            if (crop >= 0 && _cropForms[crop] == null) _cropForms[crop] = t;
            else if (name == "Engine" && _engine == null) _engine = t;
            else if (name == "Fire" && _fire == null) _fire = t;
            else if (name == "LampHead" && _lampHead == null) _lampHead = t;
            else if (name == "Indicator" && _indicator == null) _indicator = t;
            else if (name == "Soil" && _soil == null) _soil = t;
            else if (name == "Leaf" && _leaf == null) _leaf = t;
            for (int i = 0; i < t.childCount; i++) FindParts(t.GetChild(i));
        }

        /// <summary>Lines the wall's inside face with its finish (paint, wallpaper, plaster), or takes the lining away.</summary>
        private void SetFinish(string finish)
        {
            _finish = finish;
            if (_lining != null) Destroy(_lining);
            _lining = null;
            Mesh mesh = finish.Length == 0 ? null : FinishLinings.For(Def.Visual, Def.SizeX, Def.SizeY, Def.SizeZ);
            if (mesh == null) return;
            _lining = new GameObject("Finish");
            _lining.transform.SetParent(transform, false);
            _lining.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = _lining.AddComponent<MeshRenderer>();
            r.sharedMaterial = FinishLinings.Material(finish);
            // The wall behind casts the shadow; a one-sided lining would leak light through it.
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>
        /// Hangs the padlock's own item model on the structure (<c>LockRules</c>), or takes it away: on a door, from the leaf
        /// above the knob on its front; on a store, from the middle of its front (+z, where a locker's doors are), below the lid or at hand height. Decoration: no collider.
        /// </summary>
        public void RefreshPadlock(Structure s, ItemCatalog items)
        {
            string id = s?.Padlock ?? "";
            if (id == _padlock) return;
            _padlock = id;
            if (_padlockGo != null) Destroy(_padlockGo);
            _padlockGo = null;
            if (id.Length == 0 || items == null || !items.TryGet(id, out ItemDefinition item)) return;
            ItemModelMeshes.Built built = ItemModelMeshes.For(item);
            if (built == null) return;
            _padlockGo = new GameObject("Padlock");
            bool door = Def.IsDoor && _leaf != null;
            _padlockGo.transform.SetParent(door ? _leaf : transform, false);
            if (door)
            {
                float w = Def.SizeX - StructureModels.DoorHingeInset - 0.055f;
                _padlockGo.transform.localPosition = new Vector3(w - 0.08f, 1.15f, -(StructureModels.DoorLeafThickness * 0.5f + 0.03f));
            }
            else _padlockGo.transform.localPosition = new Vector3(0f, Mathf.Clamp(Def.SizeY - 0.14f, 0.2f, 0.85f), Def.SizeZ * 0.5f + 0.025f);
            _padlockGo.AddComponent<MeshFilter>().sharedMesh = built.Mesh;
            _padlockGo.AddComponent<MeshRenderer>().sharedMaterials = built.Materials;
        }

        private int _planks;
        private GameObject _planksGo;

        /// <summary>The planks nailed across a door (<see cref="PlankRules"/>), from jamb to jamb on both faces, drawn as many as are left.</summary>
        public void RefreshPlanks(Structure s)
        {
            int count = s == null || !Def.IsDoor ? 0 : PlankRules.Count(s);
            if (count == _planks) return;
            _planks = count;
            if (_planksGo != null) Destroy(_planksGo);
            _planksGo = count == 0 ? null : DoorPlanks.Build(transform, count, Def.SizeX, Def.SizeY, Def.SizeZ, (int)(Id.Value % 97));
        }

        private string _furnitureItem = "";
        private GameObject _furnitureModel;

        /// <summary>
        /// A piece of furniture set down or hung on a wall (<c>FurnitureRules</c>): its own item model at its real size, as it
        /// was set down (a hung piece's back on the wall); the hitbox fitted to it; and, when it stands and is big enough to
        /// walk round, a box collider of its size that the infected's paths are carved round too.
        /// </summary>
        public void RefreshFurniture(Structure s, ContentDatabase content)
        {
            if (!FurnitureRules.IsFurniture(Def.Id) || s == null || _furnitureItem == (s.SourceItem ?? "")) return;
            _furnitureItem = s.SourceItem ?? "";
            if (_furnitureModel != null) Destroy(_furnitureModel);
            _furnitureModel = null;
            if (!content.Items.TryGet(_furnitureItem, out ItemDefinition item) || item.Furniture == null) return;
            FurnitureStats f = item.Furniture;
            _furnitureModel = new GameObject("Furniture");
            _furnitureModel.layer = Layers.Structure;
            _furnitureModel.transform.SetParent(transform, false);
            ItemModelMeshes.Built built = ItemModelMeshes.For(item);
            if (built != null)
            {
                _furnitureModel.AddComponent<MeshFilter>().sharedMesh = built.Mesh;
                _furnitureModel.AddComponent<MeshRenderer>().sharedMaterials = Def.Light != null ? LampMaterials(built) : built.Materials;
            }
            if (Def.Light != null) LightFurniture(f);
            if (Def.Heater != null) FireFurniture(f);
            Transform hit = transform.Find("Hitbox");
            if (hit != null && hit.TryGetComponent(out BoxCollider aim))
            {
                aim.center = new Vector3(0f, Mathf.Max(0.3f, f.Height * 0.5f), 0f);
                aim.size = new Vector3(Mathf.Max(0.6f, f.Width), Mathf.Max(0.6f, f.Height), Mathf.Max(0.6f, f.Depth));
            }
            if (!FurnitureRules.Solid(f)) return;
            var box = _furnitureModel.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, f.Height * 0.5f, 0f);
            box.size = new Vector3(f.Width, f.Height, f.Depth);
            var obstacle = _furnitureModel.AddComponent<UnityEngine.AI.NavMeshObstacle>();
            obstacle.carving = true;
            obstacle.carveOnlyStationary = true;
            obstacle.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
            obstacle.center = box.center;
            obstacle.size = box.size;
        }

        /// <summary>
        /// The "Fire" part's flames glow and dance, and a firelight shines from <paramref name="lightAt"/> above it, while the
        /// fire burns (<see cref="RefreshVisualState"/>).
        /// </summary>
        private void SetUpFire(Vector3 lightAt)
        {
            _fireMat = MaterialLibrary.EmissiveInstance(new Color(0.1f, 0.08f, 0.07f), Color.black);
            foreach (Renderer r in _fire.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = _fireMat;
            _fireScale = _fire.localScale;
            var fgo = new GameObject("FireLight");
            fgo.transform.SetParent(_fire, false);
            fgo.transform.localPosition = lightAt;
            _fireLight = fgo.AddComponent<Light>();
            _fireLight.type = LightType.Point;
            _fireLight.range = Def.Heater?.LightRange ?? 4.5f;
            _fireLight.intensity = 0f;
            _fireLight.color = new Color(1f, 0.55f, 0.22f);
            _fireLight.shadows = LightShadows.None;
        }

        /// <summary>
        /// The flames of a brazier, a grill or a wood stove set down from the backpack: tongues of fire rising out of a
        /// brazier's basket, a low glow over a grill's coals, and the firelight behind a stove's door.
        /// </summary>
        private void FireFurniture(FurnitureStats f)
        {
            var fire = new GameObject("Fire");
            fire.transform.SetParent(_furnitureModel.transform, false);
            if (f.Fire == FurnitureRules.Stove)
            {
                // The glow behind the stove's door window, just proud of its face.
                fire.transform.localPosition = new Vector3(0f, f.Height * 0.42f, f.Depth * 0.5f + 0.012f);
                Shapes.Part(fire.transform, "Glow", MeshFactory.Box(Vector3.one), null, Vector3.zero, new Vector3(f.Width * 0.42f, f.Height * 0.2f, 0.01f), null, false);
                _fire = fire.transform;
                SetUpFire(new Vector3(0f, 0.2f, 0.5f));
                return;
            }
            bool grill = f.Fire == FurnitureRules.Grill;
            fire.transform.localPosition = new Vector3(0f, f.Height * (grill ? 0.8f : 0.9f), 0f);
            int count = grill ? 5 : 6;
            float reach = f.Width * (grill ? 0.22f : 0.2f);
            for (int i = 0; i < count; i++)
            {
                float a = i * 2.399f;
                float r = reach * Mathf.Sqrt((i + 0.5f) / count);
                float h = grill ? 0.1f + (i % 3) * 0.03f : 0.3f + (i % 3) * 0.1f;
                Shapes.Part(fire.transform, "Flame", MeshFactory.Cone(7), null, new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r),
                    new Vector3(grill ? 0.08f : 0.12f, h, grill ? 0.08f : 0.12f), null, false);
            }
            _fire = fire.transform;
            SetUpFire(new Vector3(0f, 0.6f, 0f));
        }

        /// <summary>A lamp's own materials: its glass (a bulb, a globe, panes, lenses) glows while it is lit (<c>_lampMat</c>).</summary>
        private Material[] LampMaterials(ItemModelMeshes.Built built)
        {
            var materials = (Material[])built.Materials.Clone();
            if (_lampMat == null) _lampMat = MaterialLibrary.EmissiveInstance(new Color(0.92f, 0.9f, 0.82f), Color.black);
            int i = 0;
            foreach (Art.Items.ItemSurface surface in built.Model.Mesh.Triangles.Keys)
            {
                if (surface == Art.Items.ItemSurface.Glass && i < materials.Length) materials[i] = _lampMat;
                i++;
            }
            return materials;
        }

        /// <summary>A lamp set down shines from near its top (a work light from its heads, forward), as far as its building says.</summary>
        private void LightFurniture(FurnitureStats f)
        {
            var lgo = new GameObject("Light");
            lgo.transform.SetParent(_furnitureModel.transform, false);
            lgo.transform.localPosition = new Vector3(0f, f.Height * 0.9f, f.Lamp == FurnitureRules.WorkLamp ? 0.2f : 0f);
            _light = lgo.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.range = Def.Light.Range;
            _light.intensity = 0f;
            _light.color = new Color(1f, 0.86f, 0.62f);
            _light.shadows = LightShadows.None;
        }

        private string _deviceItem = "";
        private GameObject _deviceModel;
        private Transform _deviceFx;
        private readonly List<Transform> _devicePuffs = new List<Transform>();
        private Material _deviceFxMat;
        private Light _deviceLight;
        private float _deviceAge;
        private bool _deviceFxOwnsMaterial;

        /// <summary>
        /// A device set down or thrown (<c>DeviceSystem</c>): its own item model on the ground, then, once it has gone off,
        /// a flash, flames, a smoke cloud or sparks the size of its radius until it is spent. Decoration: no collider.
        /// </summary>
        private string _supplyItem = "";
        private GameObject _supplyModel;
        private Transform _supplyLevel;
        private int _supplyLeft = -1;

        /// <summary>
        /// A feed bag or a water dish set down for the animals (<see cref="LivestockRules"/>): its own item model on the ground, with
        /// a heap of feed in front of the bag or water in the dish as much as is left. Decoration: no collider.
        /// </summary>
        public void RefreshAnimalSupply(Structure s, ContentDatabase content)
        {
            if (s == null || (Def.Id != LivestockRules.Feeder && Def.Id != LivestockRules.WaterDish)) return;
            if (_supplyItem != (s.SourceItem ?? ""))
            {
                _supplyItem = s.SourceItem ?? "";
                if (_supplyModel != null) Destroy(_supplyModel);
                _supplyModel = null;
                _supplyLevel = null;
                _supplyLeft = -1;
                if (!content.Items.TryGet(_supplyItem, out ItemDefinition item)) return;
                _supplyModel = new GameObject("Supply");
                _supplyModel.transform.SetParent(transform, false);
                ItemModelMeshes.Built built = ItemModelMeshes.For(item);
                if (built != null)
                {
                    var model = new GameObject("Model");
                    model.transform.SetParent(_supplyModel.transform, false);
                    model.AddComponent<MeshFilter>().sharedMesh = built.Mesh;
                    model.AddComponent<MeshRenderer>().sharedMaterials = built.Materials;
                }
                bool feed = Def.Id == LivestockRules.Feeder;
                Mesh level = feed ? MeshFactory.Blob(3) : MeshFactory.Cylinder(16, true);
                Material mat = feed ? MaterialLibrary.Surface(Art.Surface.Gravel, new Color(0.64f, 0.5f, 0.3f), objectSpace: true, tileScale: 0.05f)
                    : MaterialLibrary.Surface(Art.Surface.Plain, new Color(0.36f, 0.5f, 0.58f), 0.92f);
                _supplyLevel = Shapes.Part(_supplyModel.transform, feed ? "Feed" : "Water", level, mat, Vector3.zero, Vector3.zero, null, false).transform;
            }
            if (_supplyLevel == null) return;
            int left = LivestockRules.Left(content, s);
            if (left == _supplyLeft) return;
            _supplyLeft = left;
            if (!content.Items.TryGet(_supplyItem, out ItemDefinition def) || def.Animal == null) return;
            if (Def.Id == LivestockRules.Feeder)
            {
                float f = Mathf.Clamp01(left / (float)Mathf.Max(1, def.Animal.Servings));
                _supplyLevel.localPosition = new Vector3(0f, 0.01f, 0.26f);
                _supplyLevel.localScale = f > 0f ? new Vector3(0.26f, 0.07f, 0.2f) * Mathf.Lerp(0.45f, 1f, f) : Vector3.zero;
            }
            else
            {
                float f = Mathf.Clamp01(left / (float)Mathf.Max(1, def.Fluid?.CapacityMl ?? 1));
                float r = def.Art != null && def.Art.P != null && def.Art.P.TryGetValue("r", out float pr) ? pr : 0.1f;
                float h = def.Art != null && def.Art.P != null && def.Art.P.TryGetValue("h", out float ph) ? ph : 0.05f;
                _supplyLevel.localPosition = new Vector3(0f, h * 0.15f, 0f);
                _supplyLevel.localScale = f > 0f ? new Vector3(r * 1.8f * Mathf.Lerp(0.6f, 0.94f, f), h * Mathf.Lerp(0.1f, 0.8f, f), r * 1.8f * Mathf.Lerp(0.6f, 0.94f, f)) : Vector3.zero;
            }
        }

        public void RefreshDevice(Structure s, ContentDatabase content, float dt)
        {
            if (Def.Id != DeviceRules.PlacedDevice || s == null) return;
            if (_deviceItem != (s.SourceItem ?? ""))
            {
                _deviceItem = s.SourceItem ?? "";
                if (_deviceModel != null) Destroy(_deviceModel);
                _deviceModel = null;
                ItemModelMeshes.Built built = content.Items.TryGet(_deviceItem, out ItemDefinition item) ? ItemModelMeshes.For(item) : null;
                if (built != null)
                {
                    _deviceModel = new GameObject("Device");
                    _deviceModel.transform.SetParent(transform, false);
                    _deviceModel.transform.localPosition = new Vector3(0f, 0.02f, 0f);
                    // Lying on its side, as it landed or was set down; an alarm clock stands on its feet.
                    bool clock = item?.Device?.Trigger == DeviceRules.Clock;
                    _deviceModel.transform.localRotation = clock ? Quaternion.identity : Quaternion.Euler(0f, 0f, 90f);
                    _deviceModel.AddComponent<MeshFilter>().sharedMesh = built.Mesh;
                    _deviceModel.AddComponent<MeshRenderer>().sharedMaterials = built.Materials;
                }
            }
            DeviceStats d = DeviceRules.StatsOf(content, s);
            if (d == null) return;
            if (s.EndsAt < 0.0)
            {
                // An alarm clock that has stopped ringing waits, still, to be picked up.
                if (_deviceFx != null) StopDeviceFx();
                return;
            }
            if (_deviceFx == null) StartDeviceFx(d);
            _deviceAge += dt;
            float n = Mathf.PerlinNoise(Time.time * 6f, Id.Value * 0.31f);
            switch (d.Effect)
            {
                case DeviceRules.Blast:
                {
                    // A fireball that swells to the blast's size and fades in half a second.
                    float u = Mathf.Clamp01(_deviceAge / 0.45f);
                    _deviceFx.localScale = Vector3.one * Mathf.Lerp(0.4f, d.Radius * 1.6f, Mathf.Sqrt(u));
                    MaterialLibrary.SetColor(_deviceFxMat, new Color(1f, 0.78f - u * 0.4f, 0.35f - u * 0.3f, 0.85f * (1f - u)));
                    _deviceLight.intensity = 9f * (1f - u);
                    break;
                }
                case DeviceRules.Fire:
                    MaterialLibrary.SetEmission(_deviceFxMat, new Color(1f, 0.42f, 0.08f) * (2.4f + n * 1.8f));
                    for (int i = 0; i < _devicePuffs.Count; i++)
                    {
                        float m = Mathf.PerlinNoise(Time.time * 5f + i * 1.7f, Id.Value * 0.13f);
                        _devicePuffs[i].localScale = new Vector3(0.45f + m * 0.15f, 0.7f + m * 0.9f, 0.45f + m * 0.15f);
                    }
                    _deviceLight.intensity = 1.6f + n * 1.4f;
                    break;
                case DeviceRules.Smoke:
                    // The cloud swells to its size in a few seconds and drifts slowly.
                    float grow = Mathf.Clamp01(_deviceAge / 3f);
                    for (int i = 0; i < _devicePuffs.Count; i++)
                    {
                        Transform p = _devicePuffs[i];
                        float m = Mathf.PerlinNoise(Time.time * 0.4f + i * 2.3f, Id.Value * 0.07f);
                        p.localScale = Vector3.one * (d.Radius * (0.55f + m * 0.35f) * grow + 0.3f);
                    }
                    break;
                default:
                    // A racket: the device jumps and sparks.
                    if (_deviceModel != null) _deviceModel.transform.localPosition = new Vector3((n - 0.5f) * 0.06f, 0.02f + Mathf.Abs(Mathf.Sin(Time.time * 23f)) * 0.05f, (0.5f - n) * 0.06f);
                    MaterialLibrary.SetEmission(_deviceFxMat, new Color(1f, 0.85f, 0.4f) * (Mathf.Sin(Time.time * 31f) > 0.2f ? 6f : 0f));
                    _deviceLight.intensity = Mathf.Sin(Time.time * 31f) > 0.2f ? 2.5f : 0f;
                    break;
            }
        }

        private void StopDeviceFx()
        {
            Destroy(_deviceFx.gameObject);
            _deviceFx = null;
            _deviceLight = null;
            _devicePuffs.Clear();
            if (_deviceFxOwnsMaterial && _deviceFxMat != null) Destroy(_deviceFxMat);
            _deviceFxMat = null;
            if (_deviceModel != null) _deviceModel.transform.localPosition = new Vector3(0f, 0.02f, 0f);
        }

        private void StartDeviceFx(DeviceStats d)
        {
            _deviceAge = 0f;
            _deviceFxOwnsMaterial = d.Effect == DeviceRules.Fire || d.Effect == DeviceRules.Noise;
            _deviceFx = new GameObject("Device effect").transform;
            _deviceFx.SetParent(transform, false);
            var lgo = new GameObject("Device light");
            lgo.transform.SetParent(_deviceFx, false);
            lgo.transform.localPosition = new Vector3(0f, 0.8f, 0f);
            _deviceLight = lgo.AddComponent<Light>();
            _deviceLight.type = LightType.Point;
            _deviceLight.range = Mathf.Max(4f, d.Radius * 2.5f);
            _deviceLight.color = new Color(1f, 0.6f, 0.25f);
            _deviceLight.shadows = LightShadows.None;
            _deviceLight.intensity = 0f;
            switch (d.Effect)
            {
                case DeviceRules.Blast:
                    _deviceFxMat = MaterialLibrary.UnlitTransparent(new Color(1f, 0.8f, 0.4f, 0.85f));
                    Shapes.Mesh(_deviceFx, "Fireball", MeshFactory.Sphere(2), _deviceFxMat, new Vector3(0f, 0.3f, 0f), null, false);
                    if (_deviceModel != null) _deviceModel.SetActive(false);
                    break;
                case DeviceRules.Fire:
                {
                    _deviceFxMat = MaterialLibrary.EmissiveInstance(new Color(0.2f, 0.08f, 0.02f), Color.black);
                    // Tongues of flame scattered over the burning ground, a fixed pattern per device.
                    int count = Mathf.Clamp(Mathf.RoundToInt(d.Radius * 3f), 4, 14);
                    for (int i = 0; i < count; i++)
                    {
                        float a = (Id.Value * 0.61f + i * 2.399f) % (Mathf.PI * 2f);
                        float r = d.Radius * 0.75f * Mathf.Sqrt((i + 0.5f) / count);
                        GameObject f = Shapes.Mesh(_deviceFx, "Flame", MeshFactory.Cone(7), _deviceFxMat, new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r), null, false);
                        _devicePuffs.Add(f.transform);
                    }
                    break;
                }
                case DeviceRules.Smoke:
                {
                    _deviceFxMat = MaterialLibrary.UnlitTransparent(new Color(0.72f, 0.73f, 0.72f, 0.55f));
                    for (int i = 0; i < 7; i++)
                    {
                        float a = i * 2.399f, r = i == 0 ? 0f : d.Radius * 0.45f;
                        GameObject p = Shapes.Mesh(_deviceFx, "Smoke", MeshFactory.Sphere(2), _deviceFxMat, new Vector3(Mathf.Cos(a) * r, 0.6f + i * 0.12f, Mathf.Sin(a) * r), null, false);
                        _devicePuffs.Add(p.transform);
                    }
                    break;
                }
                default:
                    _deviceFxMat = MaterialLibrary.EmissiveInstance(new Color(0.9f, 0.8f, 0.4f), Color.black);
                    Shapes.Mesh(_deviceFx, "Sparks", MeshFactory.Sphere(1), _deviceFxMat, new Vector3(0f, 0.12f, 0f), null, false).transform.localScale = Vector3.one * 0.12f;
                    break;
            }
        }

        /// <summary>Updates animated state (machine activity, lights) from the domain.</summary>
        /// <param name="cropForm">How the planted crop looks (<c>SeedStats.Form</c>); null for structures that grow nothing.</param>
        public void RefreshVisualState(Structure s, float dt, Vector3 observer, string cropForm = null)
        {
            if (s == null || !s.IsComplete) return;
            if ((s.Finish ?? "") != _finish) SetFinish(s.Finish ?? "");
            if (_leaf != null && Def.IsDoor) AnimateDoor(s, dt);
            if (_engine != null && s.Generator != null)
            {
                _vibe += dt * 40f;
                float k = s.Generator.Running && s.Generator.OutputWatts > 1f ? 0.012f : 0f;
                _engine.localPosition = new Vector3(Mathf.Sin(_vibe) * k, _engine.localPosition.y, Mathf.Cos(_vibe * 1.3f) * k);
            }
            if (_fireMat != null && s.Heater != null)
            {
                // Flames dance and the light flickers while the fire burns; a dead fire leaves dark embers.
                bool lit = s.Heater.Lit;
                float n = Mathf.PerlinNoise(Time.time * 5f, Id.Value * 0.37f);
                float flicker = lit ? 2.4f + n * 1.6f : 0f;
                MaterialLibrary.SetEmission(_fireMat, new Color(1f, 0.42f, 0.08f) * flicker);
                _fire.localScale = lit ? Vector3.Scale(_fireScale, new Vector3(1f + (n - 0.5f) * 0.12f, 0.85f + n * 0.35f, 1f + (0.5f - n) * 0.12f)) : Vector3.Scale(_fireScale, new Vector3(1f, 0.15f, 1f));
                if (_fireLight != null) _fireLight.intensity = lit ? 1.1f + n * 0.9f : Mathf.MoveTowards(_fireLight.intensity, 0f, dt * 2f);
            }
            if (_fireMat != null && s.Machine != null)
            {
                bool burning = s.Machine.FuelBurnRemaining > 0f && s.Machine.Status == MachineStatus.Working;
                if (burning && Def.Visual == "furnace" && Time.time >= _nextSmoke)
                {
                    Vector3 flue = transform.TransformPoint(Vector3.up * Def.SizeY);
                    WorldEffects.Smoke(flue, observer, 1.15f);
                    _nextSmoke = Time.time + 0.36f;
                    if (Time.time >= _nextSparks)
                    {
                        WorldEffects.Sparks(flue, observer);
                        _nextSparks = Time.time + 2f + Mathf.Repeat(Id.Value * 0.37f, 1.5f);
                    }
                }
                float flicker = burning ? 2.2f + Mathf.PerlinNoise(Time.time * 6f, Id.Value) * 1.4f : 0f;
                MaterialLibrary.SetEmission(_fireMat, new Color(1f, 0.45f, 0.1f) * flicker);
                if (_fireLight != null) _fireLight.intensity = burning ? flicker * 0.55f : Mathf.MoveTowards(_fireLight.intensity, 0f, dt * 2f);
            }
            if (_indicator != null && s.Machine != null)
            {
                // The beacon pulses while the machine works.
                _indicator.localScale = s.Machine.Status == MachineStatus.Working ? _indicatorScale * (1f + Mathf.PingPong(Time.time * 1.6f, 0.35f)) : _indicatorScale;
            }
            if (_crops != null && s.Crop != null)
            {
                bool planted = s.Crop.Planted;
                int form = System.Math.Max(0, System.Array.IndexOf(CropFormNames, cropForm ?? "leafy"));
                for (int i = 0; i < _cropForms.Length; i++)
                    if (_cropForms[i] != null) _cropForms[i].gameObject.SetActive(planted && i == form);
                Transform shown = _cropForms[form] ?? _crops;
                if (planted)
                {
                    float g = Mathf.Clamp01(s.Crop.Growth);
                    shown.localScale = new Vector3(1f, Mathf.Lerp(0.15f, 1.6f, g), 1f) * Mathf.Lerp(0.4f, 1f, g);
                }
                if (_soilMat != null) MaterialLibrary.SetColor(_soilMat, Color.Lerp(new Color(0.45f, 0.36f, 0.25f), new Color(0.16f, 0.11f, 0.07f), s.Crop.Water / 100f));
            }
            if (_light != null)
            {
                bool on = s.Power != null && s.Power.Powered && s.Enabled;
                _light.intensity = Mathf.MoveTowards(_light.intensity, on ? 2.2f : 0f, dt * 6f);
                MaterialLibrary.SetEmission(_lampMat, on ? new Color(1f, 0.85f, 0.55f) * 2.5f : Color.black);
            }
        }

        public string Prompt(GameController gc)
        {
            if (!gc.Session.World.Structures.TryGetValue(Id, out Structure s)) return null;
            if (!s.IsComplete)
            {
                const string cancel = "  · [Hold X] Cancel";
                List<ItemAmount> remaining = gc.Session.Construction.RemainingCost(s);
                if (remaining.Count == 0 && Def.NeedsTool)
                    return PlacementRules.ToolSlot(Def, gc.Session.Player.Inventory) >= 0
                        ? $"[Hold E] Break the ground for {Def.Name}  {gc.Session.Construction.WorkProgress01(s) * 100:0}%{cancel}"
                        : $"{Def.Name}: {PlacementRules.NeedsToolReason(Def)}{cancel}";
                if (remaining.Count == 0) return $"[Hold E] Build {Def.Name}  {gc.Session.Construction.WorkProgress01(s) * 100:0}%{cancel}";
                var parts = new List<string>();
                foreach (ItemAmount a in remaining)
                {
                    int have = gc.Session.Player.Inventory.Available(a.ItemId);
                    parts.Add($"{a.Quantity} {gc.Session.Content.Items.NameOf(a.ItemId)}{(have > 0 ? $" (have {have})" : "")}");
                }
                return $"[Hold E] Deliver & build {Def.Name} — needs {string.Join(", ", parts)}{cancel}";
            }
            string own = !string.IsNullOrEmpty(s.SourceItem) ? (Def.Id == FurnitureRules.Hung || Def.Id == FurnitureRules.HungStorage ? "  · [Hold X] Take down" : "  · [Hold X] Pack up") : s.PlayerBuilt ? "  · [Hold X] Demolish" : "";
            if (Def.IsDoor) return DoorPrompt(gc, s) + (PlankRules.Boarded(s) ? "" : own);
            if (!string.IsNullOrEmpty(s.SourceItem) && s.Storage != null && !FurnitureRules.IsStorage(Def.Id))
            {
                // A trap: what it holds, and whether it is baited.
                TrapStats trap = TrapRules.StatsOf(gc.Session.Content, s);
                string state = trap != null && TrapRules.HasCatch(s, trap) ? "something is caught in it" : trap != null && TrapRules.BaitSlot(s, trap) >= 0 ? "baited, waiting" : "not baited (put food in it)";
                return $"[E] Check the {Names.Common(Def.Name)} — {state}{own}";
            }
            if (NeedsRepair(s))
                return $"[E] Repair {Def.Name} ({s.Health:0}/{Def.MaxHealth:0}){(Def.IsBroken(s.Health) ? " — BROKEN" : "")} — {RepairCostText(gc, s)}{own}";
            if (s.Crop != null && Def.Farm != null)
            {
                Afterfall.Domain.Farming.CropPlan plan = gc.Session.Farming.PlanOf(s);
                ItemCatalog items = gc.Session.Content.Items;
                Inventory inv = gc.Session.Player.Inventory;
                string crop = items.NameOf(plan.Valid ? plan.Crop : Def.Farm.CropItem);
                string water = s.Crop.Irrigated ? "irrigated" : $"soil water {s.Crop.Water:0}%";
                string care = (s.Crop.Fertilized ? " · fertilised" : "") + (s.Crop.Mulched ? " · mulched" : "") + (s.Crop.Protected ? " · sprayed" : "");
                if (!s.Crop.Planted)
                {
                    string seed = gc.Session.Farming.SeedToPlant(s, inv);
                    return seed.Length > 0
                        ? $"[E] Plant {items.NameOf(seed)} (have {inv.Count(seed)}; choose another seed with Plant in the inventory) · {water}{care}{own}"
                        : $"{Def.Name}: no seeds to plant (seed packets turn up in barns and shops) · {water}{care}{own}";
                }
                if (s.Crop.Ready)
                    return $"[E] Harvest {crop}{(plan.Reap && gc.Session.Farming.ReapingTool(inv) < 0 ? " by hand (a scythe would save half of it)" : "")}{own}";
                string action = s.Crop.Water < 30f && !s.Crop.Irrigated ? "[E] Water (uses a water bottle) · " : "";
                return $"{action}{crop} growing {s.Crop.Growth * 100:0}% · {water}{care}{(s.Crop.Water <= 0f && !s.Crop.Irrigated ? " — DRY, not growing" : "")}{own}";
            }
            if (gc.Session.PostOf(s.SeedKey) is Domain.Outbreak.EvacuationPost post) return UI.EvacuationWindow.PromptOf(gc.Session, post);
            if (gc.Session.StopFor(s.SeedKey) is TransitStop stop) return $"[E] {stop.Name} · {stop.Mode} · Departures and cargo";
            string padlocked = s.StorageLocked ? " (padlocked)" : s.DefId == "loot_sink" ? " · [R] " + gc.TapText(s.Position.ToUnity()) : gc.FridgeText(s);
            if (!s.PlayerBuilt && s.Storage != null) return $"[E] Search {Def.Name}{padlocked}{(s.Searched ? (s.Storage.IsEmpty ? " (empty)" : " (searched)") : "")}{(gc.CanTakeApart && Services.GameSession.ComesApart(s) ? "  · [Hold X] Take apart" : "")}";
            if (s.Storage != null) return $"[E] Open {StorageName(s)}{padlocked}{ColdText(s)}{own}";
            if (s.Machine != null) return $"[E] Operate {Def.Name} — {UI.UiKit.StatusText(s.Machine)}{own}";
            // A piece set down from the backpack (a brazier, a floor lamp, a kitchen range) is what it is, not the building it became.
            string named = string.IsNullOrEmpty(s.SourceItem) ? Def.Name : gc.Session.Content.Items.NameOf(s.SourceItem);
            if (s.Heater != null) return $"[E] Tend {named} — {s.Heater.Status}{own}";
            if (s.Generator != null) return $"[E] Generator — {s.Generator.Status}{own}";
            if (Def.Cooker != null) return $"[E] Use {named}{CookerText(s, Def.Cooker.Use)}{own}";
            if (!string.IsNullOrEmpty(Def.CraftingStation)) return $"[E] Use {Def.Name}{own}";
            if (Def.IsBed) return $"[E] {named}: rest or sleep{(gc.Session.Player.SpawnStructureId == s.Id ? " (your respawn point)" : "")}{own}";
            if (Def.Light != null) return $"[E] Switch {(s.Enabled ? "off" : "on")} {named} — {s.Power?.Reason}{own}";
            if (s.Battery != null) return $"[E] {Def.Name} — {s.Battery.StoredJoules / 1000:0}/{Def.Battery.CapacityKJ:0} kJ{own}";
            if (Def.PowerNode != null) return $"{Def.Name} — grid {s.Power?.NetworkId}{own}";
            if (Def.LightningRod != null) return $"{Def.Name} — guards structures within {Def.LightningRod.Radius:0} m from lightning{own}";
            if (Def.Id == LivestockRules.Feeder)
                return $"{named} — {LivestockRules.Left(gc.Session.Content, s)}/{Mathf.Max(1, gc.Session.Content.Items.Get(s.SourceItem)?.Animal?.Servings ?? 1)} feeds left for the animals{own}";
            if (Def.Id == LivestockRules.WaterDish)
                return $"[E] Pour water in the {Names.Common(named)} — {LivestockRules.Left(gc.Session.Content, s)}/{gc.Session.Content.Items.Get(s.SourceItem)?.Fluid?.CapacityMl ?? 0} ml{own}";
            string use = gc.Session.PlacedUse(s);
            if (use != null) return $"[E] {(use == "sink" ? gc.TapText(s.Position.ToUnity()) : FittingView.Verb(use))} · {named}{own}";
            // Something set down from the backpack is what it is (an alarm clock, a painting), not the building it became.
            if (!string.IsNullOrEmpty(s.SourceItem)) return $"{gc.Session.Content.Items.NameOf(s.SourceItem)}{own}";
            return $"{Def.Name} ({s.Health:0}/{Def.MaxHealth:0}){own}";
        }

        /// <summary>Whether a fridge or a freezer is keeping its food: " — cold", or why it is not; "" for any other store.</summary>
        private string ColdText(Structure s)
        {
            if (Def.Cooler == null) return "";
            if (s.Power != null && s.Power.Powered) return " — cold";
            string why = s.Power != null && !string.IsNullOrEmpty(s.Power.Reason) ? s.Power.Reason : "no power";
            return $" — not cold: {why}";
        }

        /// <summary>
        /// Whether a cooker or a hand-worked machine can be used: " — powered" while it has power, a hint while it is idle, or
        /// why it has none.
        /// </summary>
        private static string CookerText(Structure s, string use)
        {
            if (s.Power != null && s.Power.Powered) return " — powered";
            string why = s.Power != null && !string.IsNullOrEmpty(s.Power.Reason) ? s.Power.Reason : "not on the grid";
            return why.StartsWith("Idle") ? $" — stand at it to {use}" : $" — no power: {why}";
        }

        /// <summary>What a store is called: a storage piece of furniture by its own name ("Filing Cabinet"), the rest by their building.</summary>
        internal string StorageName(Structure s) => FurnitureRules.IsStorage(Def.Id) && s.Storage != null ? s.Storage.Label : Def.Name;

        public void Interact(GameController gc)
        {
            if (!gc.Session.World.Structures.TryGetValue(Id, out Structure s)) return;
            if (!s.IsComplete)
            {
                InteractHeld(gc, 0.25f);
                return;
            }
            if (Def.Id == LivestockRules.WaterDish)
            {
                OpResult poured = gc.FillWaterDish(this);
                if (!poured.Ok && !string.IsNullOrEmpty(poured.Message)) gc.Toast(poured.Message, Severity.Warning);
                return;
            }
            if (Def.IsDoor)
            {
                bool broken = DoorRules.IsBroken(s, Def);
                OpResult d = broken ? gc.Session.Repair(s.Id) : gc.Session.ToggleDoor(s.Id);
                gc.Toast(d.Message, d.Ok ? Severity.Info : Severity.Warning);
                if (d.Ok)
                {
                    if (broken) gc.Player.Act(BodyAction.Hammer, transform.position + Vector3.up * 1.0f);
                    else
                    {
                        // The hand takes the knob, the latch gives at the contact moment, and the hand rides the leaf.
                        System.Func<HandHold> knob = DoorHandle(gc.Player.transform.position);
                        LatchDoor(gc.Player.Act(BodyAction.OpenDoor, knob().Point, knob));
                    }
                }
                return;
            }
            if (NeedsRepair(s))
            {
                OpResult rep = gc.Session.Repair(s.Id);
                gc.Toast(rep.Message, rep.Ok ? Severity.Success : Severity.Warning);
                if (rep.Ok) gc.Player.Act(BodyAction.Hammer, transform.position + Vector3.up * 0.8f);
                return;
            }
            if (s.Crop != null)
            {
                OpResult fr = !s.Crop.Planted ? gc.Session.PlantCrop(s.Id) : s.Crop.Ready ? gc.Session.HarvestCrop(s.Id) : gc.Session.WaterCrop(s.Id);
                gc.Toast(fr.Message, fr.Ok ? Severity.Success : Severity.Warning);
                if (fr.Ok) gc.Player.Act(BodyAction.Harvest, transform.position);
                return;
            }
            if (gc.Session.PostOf(s.SeedKey) is Domain.Outbreak.EvacuationPost post)
            {
                gc.Ui.OpenWindow(new UI.EvacuationWindow(gc.Ui, gc, post));
                return;
            }
            if (gc.Session.StopFor(s.SeedKey) is TransitStop stop)
            {
                gc.Ui.OpenWindow(new UI.TransitWindow(gc.Ui, gc, stop, s));
                return;
            }
            if (s.Storage != null && s.StorageLocked && !gc.Session.CanAccess(s.Storage.Id, out string shut))
            {
                // A tug at the padlock, and what it needs.
                gc.Player.Act(BodyAction.Reach, TakePoint(gc.Player.transform.position));
                gc.Toast(shut, Severity.Warning);
                return;
            }
            if (s.Storage != null)
            {
                // Step up to it and put a hand on the shelf or the top, then search there; each thing
                // taken out is reached for again.
                gc.Player.TakeFrom(TakePoint(gc.Player.transform.position), true);
                gc.Ui.OpenContainer(s.Storage.Id, StorageName(s), () =>
                {
                    if (this != null) gc.Player.TakeFrom(TakePoint(gc.Player.transform.position), true);
                });
            }
            else if (s.Machine != null || s.Generator != null || s.Battery != null || s.Heater != null) gc.Ui.OpenMachine(s.Id);
            else if (!string.IsNullOrEmpty(Def.CraftingStation)) gc.Ui.OpenInventory(true);
            else if (Def.IsBed) gc.OpenSleep(gc.Session.SpotOn(s));
            else if (Def.Light != null)
            {
                OpResult r = gc.Session.ToggleEnabled(s.Id);
                gc.Toast(r.Message);
            }
            else if (gc.Session.PlacedUse(s) is string kind) FittingView.Use(gc, kind, null, s.Position.ToUnity());
        }

        private string DoorPrompt(GameController gc, Structure s)
        {
            if (DoorRules.IsBroken(s, Def))
                return $"[E] Repair {Def.Name} ({s.Health:0}/{Def.MaxHealth:0}) — BROKEN, it cannot close — {RepairCostText(gc, s)}";
            bool key = DoorRules.HasKey(gc.Session.Player.Inventory, s);
            string lockName = DoorRules.LockName(s);
            if (s.DoorOpen) return $"[E] Close {Def.Name.ToLowerInvariant()}";
            string board = gc.CanBoardUp && PlankRules.Count(s) < PlankRules.MaxPlanks ? "  · [Hold F] Board up" : "";
            if (PlankRules.Boarded(s)) return $"{Def.Name}, {PlankRules.Describe(s)}{(gc.CanUnboard ? "  · [Hold X] Take them off" : " — a crowbar or a hammer takes them off")}{board}";
            Services.HeldJob work = Services.KeyRules.AtDoor(s, Def, false, key, gc.HasCrowbar);
            string force = work == Services.HeldJob.Shoulder ? "  · [Hold X] Try your shoulder" : work != Services.HeldJob.None && gc.HasCrowbar ? "  · [Hold X] Force it with your crowbar" : "";
            if (s.DoorLocked) return (key ? $"[E] Unlock and open (you have the key to {lockName}) · [R] Unlock only" : $"Locked — needs the key to {lockName}{force}") + board;
            return $"[E] Open {Def.Name.ToLowerInvariant()}{(key ? " · [R] Lock with your key" : "")}{(s.LockBroken && string.IsNullOrEmpty(s.LockId) ? " (its lock is broken)" : "")}{board}";
        }

        /// <summary>E repairs pieces with no other use (walls, barricades, foundations) and anything broken.</summary>
        private bool NeedsRepair(Structure s) => s.PlayerBuilt && s.Health < Def.MaxHealth - 0.5f && (IsPassive() || Def.IsBroken(s.Health));

        /// <summary>Pieces with no other use (walls, barricades, foundations).</summary>
        private bool IsPassive() => Def.Farm == null && Def.Storage == null && Def.Machine == null && Def.Generator == null && Def.Battery == null && Def.Light == null && Def.Heater == null && !Def.IsBed && string.IsNullOrEmpty(Def.CraftingStation);

        private static string RepairCostText(GameController gc, Structure s)
        {
            List<ItemAmount> cost = gc.Session.RepairCostOf(s);
            var parts = new List<string>();
            foreach (ItemAmount a in cost) parts.Add($"{a.Quantity} {gc.Session.Content.Items.NameOf(a.ItemId)}");
            return (parts.Count == 0 ? "free" : string.Join(", ", parts)) + (gc.Session.HasTool(ToolType.Hammer) ? "" : " + hammer");
        }

        public void InteractHeld(GameController gc, float dt)
        {
            OpResult r = gc.Session.BuildStep(Id, dt);
            // Breaking ground is a stroke down into the soil; everything else is hammered together.
            BodyAction motion = Def.NeedsTool ? BodyAction.Mine : BodyAction.Hammer;
            if (gc.Player.Rig.Action != motion) gc.Player.Act(motion, transform.position + Vector3.up * (Def.NeedsTool ? 0.05f : 0.6f));
            if (!r.Ok && !string.IsNullOrEmpty(r.Message)) gc.ToastThrottled(r.Message, Severity.Warning);
        }
    }
}
