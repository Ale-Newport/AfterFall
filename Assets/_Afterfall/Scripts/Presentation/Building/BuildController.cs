using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using UnityEngine;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Blueprint placement: a ghost preview follows the aim point, snaps to foundations and
    /// walls, rotates, and is validated every frame. Geometric facts are measured with physics
    /// and passed to the domain <see cref="PlacementRules"/>, which decides and explains.
    /// </summary>
    public sealed class BuildController : MonoBehaviour
    {
        private GameController _gc;
        private BuildingDefinition _def;
        private GameObject _ghost;
        private Material _validMat, _invalidMat;
        private float _yaw;
        private Vector3 _position;
        private PlacementProbe _probe = new PlacementProbe();

        // How it will stand on the ground where it is aimed, and the earth that takes.
        private GroundPose _pose;

        /// <summary>How the ghost stood on the ground when it was last seen (the tour).</summary>
        internal GroundPose LastPose => _pose;

        private EarthUnder _earth;
        private Vector3 _fittedAt;
        private float _fittedYaw;
        private bool _onGround;
        private readonly List<EntityId> _nearby = new List<EntityId>();
        private readonly Collider[] _overlaps = new Collider[16];

        // Set when the ghost is an item being laid out, pitched or set (a sleeping bag, a tent, a trap).
        private int _itemSlot = -1;
        private string _itemId;

        public bool IsPlacing => _def != null;
        public BuildingDefinition Current => _def;
        public PlacementResult LastResult { get; private set; }
        public bool HasPosition { get; private set; }

        public void Initialize(GameController gc)
        {
            _gc = gc;
            _validMat = MaterialLibrary.Ghost(StructureVisuals.GhostValid);
            _invalidMat = MaterialLibrary.Ghost(StructureVisuals.GhostInvalid);
        }

        /// <summary>What is being placed, in words, for the panel that stands on the screen as long as it lasts.</summary>
        public string Doing { get; private set; } = "";

        /// <summary>Whether something from the backpack is being set down, not a building planned.</summary>
        public bool FromItem => _itemSlot >= 0;

        public void Begin(BuildingDefinition def)
        {
            CreateGhost(def);
            Doing = "Placing " + def.Name;
        }

        private void CreateGhost(BuildingDefinition def)
        {
            Cancel();
            _def = def;
            _ghost = new GameObject("Ghost_" + def.Id);
            _ghost.transform.SetParent(transform, false);
            StructureVisuals.Build(_ghost.transform, def, _validMat, false);
            foreach (Collider c in _ghost.GetComponentsInChildren<Collider>()) Destroy(c);
            _earth = EarthUnder.Create(_ghost.transform, _validMat, Layers.Ghost);
            _earth.gameObject.SetActive(false);
            _fittedAt = Vector3.positiveInfinity;
            Shapes.SetLayerRecursive(_ghost, Layers.Ghost);
        }

        /// <summary>Places the item in <paramref name="slot"/> as the structure it becomes, aimed like a building.</summary>
        public void BeginFromItem(BuildingDefinition def, int slot, string itemId, string verb)
        {
            CreateGhost(def);
            _itemSlot = slot;
            _itemId = itemId;
            GhostItemModel();
            Doing = $"{verb} the {Names.Common(_gc.Session.Content.Items.NameOf(itemId))}";
        }

        /// <summary>
        /// Hangs the item in <paramref name="slot"/> on the wall that a look from <paramref name="eye"/> toward
        /// <paramref name="target"/> meets, with the same probe and rules as aiming it. Used by the scripted tour.
        /// </summary>
        public OpResult HangAt(BuildingDefinition def, int slot, Vector3 eye, Vector3 target, out Structure structure)
        {
            structure = null;
            CreateGhost(def);
            _itemSlot = slot;
            _itemId = _gc.Session.Player.Inventory.GetSlot(slot).ItemId;
            GhostItemModel();
            OpResult r;
            Vector3 d = target - eye;
            if (!Physics.Raycast(eye, d.normalized, out RaycastHit hit, d.magnitude + 1f, WallMask, QueryTriggerInteraction.Ignore))
                r = OpResult.Fail("no_wall", "No wall there.");
            else
            {
                Evaluate(hit, false);
                r = Place(out structure);
            }
            Cancel();
            return r;
        }

        /// <summary>
        /// Sets up the item in <paramref name="slot"/> on the surface under <paramref name="point"/> with the same probe and
        /// rules as aiming it. Used by the scripted tour.
        /// </summary>
        public OpResult FromItemAt(BuildingDefinition def, int slot, Vector3 point, float yaw, out Structure structure)
        {
            structure = null;
            Inventory bag = _gc.Session.Player.Inventory;
            if (slot < 0 || slot >= bag.SlotCount || bag.GetSlot(slot).IsEmpty) return OpResult.Fail("no_item", "There is nothing in that slot to set down.");
            CreateGhost(def);
            _itemSlot = slot;
            _itemId = bag.GetSlot(slot).ItemId;
            GhostItemModel();
            _yaw = yaw;
            OpResult r;
            if (!Physics.Raycast(point + Vector3.up * 80f, Vector3.down, out RaycastHit hit, 160f, Layers.PlacementSurfaceMask, QueryTriggerInteraction.Ignore))
                r = OpResult.Fail("no_surface", "No surface below.");
            else
            {
                Evaluate(hit, false);
                r = Place(out structure);
            }
            Cancel();
            return r;
        }

        /// <summary>The furniture being set down, or null: its model shows in the ghost and its size is the footprint.</summary>
        private FurnitureStats GhostFurniture =>
            _itemId != null && _gc.Session.Content.Items.TryGet(_itemId, out ItemDefinition item) ? item.Furniture : null;

        /// <summary>A piece of furniture is aimed as itself: its own model, in the ghost's colours.</summary>
        private void GhostItemModel()
        {
            if (_ghost == null || GhostFurniture == null) return;
            ItemModelMeshes.Built built = ItemModelMeshes.For(_gc.Session.Content.Items.Get(_itemId));
            if (built == null) return;
            var go = new GameObject("Model");
            go.transform.SetParent(_ghost.transform, false);
            go.layer = Layers.Ghost;
            go.AddComponent<MeshFilter>().sharedMesh = built.Mesh;
            var r = go.AddComponent<MeshRenderer>();
            var mats = new Material[built.Materials.Length];
            for (int i = 0; i < mats.Length; i++) mats[i] = _validMat;
            r.sharedMaterials = mats;
        }

        /// <summary>Paints every material slot of a ghost renderer valid or invalid.</summary>
        private void Tint(Renderer r, bool valid)
        {
            Material m = valid ? _validMat : _invalidMat;
            Material[] now = r.sharedMaterials;
            if (now.Length <= 1)
            {
                r.sharedMaterial = m;
                return;
            }
            if (now[0] == m) return;
            for (int i = 0; i < now.Length; i++) now[i] = m;
            r.sharedMaterials = now;
        }

        public void Cancel()
        {
            if (_ghost != null) Destroy(_ghost);
            _ghost = null;
            _def = null;
            _itemSlot = -1;
            _itemId = null;
            LastResult = null;
        }

        private void Update()
        {
            if (_def == null || _gc?.Session == null) return;
            bool tactical = _gc.CameraRig.TacticalActive;
            GameInput input = _gc.Input;
            if (!_gc.PlacementInputActive) return;

            if ((tactical ? input.TacRotateBuild : input.Rotate).WasPressedThisFrame()) _yaw = (_yaw + (_def.Snap == SnapMode.Free ? 45f : 90f)) % 360f;
            float wheel = tactical ? input.TacZoom.ReadValue<float>() : input.Zoom.ReadValue<float>();
            if (Mathf.Abs(wheel) > 0.01f) _yaw = (_yaw + Mathf.Sign(wheel) * 15f + 360f) % 360f;

            UpdatePlacement(tactical);
            if ((tactical ? input.TacCommand : input.Secondary).WasPressedThisFrame())
            {
                Cancel();
                return;
            }
            if ((tactical ? input.TacSelect : input.Primary).WasPressedThisFrame() && HasPosition) TryPlace();
        }

        private void UpdatePlacement(bool tactical)
        {
            Ray ray = _gc.CameraRig.AimRay(tactical);
            float range = tactical ? 600f : 40f;
            int surfaces = FurnitureRules.OnWall(GhostFurniture) ? WallMask : Layers.PlacementSurfaceMask;
            HasPosition = Physics.Raycast(ray, out RaycastHit hit, range, surfaces, QueryTriggerInteraction.Ignore);
            // Planned (blueprint) foundations only have trigger hitboxes: detect them so pieces can be placed on top.
            if (surfaces == Layers.PlacementSurfaceMask
                && Physics.Raycast(ray, out RaycastHit trig, range, Layers.Mask(Layers.Interactable), QueryTriggerInteraction.Collide)
                && trig.collider.GetComponentInParent<StructureView>() is StructureView planned && planned.Def.ProvidesSupport
                && (!HasPosition || trig.distance < hit.distance))
            {
                hit = trig;
                HasPosition = true;
            }
            if (!HasPosition)
            {
                _ghost.SetActive(false);
                LastResult = null;
                return;
            }
            Evaluate(hit, tactical);
        }

        /// <summary>Snaps, probes and validates the ghost at a surface hit.</summary>
        private void Evaluate(RaycastHit hit, bool tactical)
        {
            _ghost.SetActive(true);
            Structure support = SupportFromHit(hit);
            Vector3 pos = hit.point;
            float yaw = _yaw;
            bool onSupport = false, onWall = false;
            FurnitureStats piece = GhostFurniture;

            if (FurnitureRules.OnWall(piece)) onWall = HangOnWall(hit, piece, ref pos, ref yaw);
            else switch (_def.Snap)
            {
                case SnapMode.Foundation:
                    pos = SnapFoundation(pos, ref yaw);
                    break;
                case SnapMode.Wall:
                    onSupport = SnapWall(ref pos, ref yaw);
                    break;
                case SnapMode.Roof:
                    onSupport = SnapRoof(ref pos, ref yaw);
                    break;
                default:
                    pos = new Vector3(Mathf.Round(pos.x * 4f) / 4f, pos.y, Mathf.Round(pos.z * 4f) / 4f);
                    if (support != null && IsSupportPiece(support))
                    {
                        onSupport = true;
                        pos.y = support.Position.Y + _gc.Session.Content.Building(support.DefId).SizeY;
                    }
                    else pos.y = _gc.GroundHeight(pos);
                    break;
            }

            _position = pos;
            _yawApplied = yaw;
            // Shown as it will stand: sloping with the ground, or plumb on leveled earth.
            bool onGround = _def.Snap == SnapMode.Free && !onSupport && !FurnitureRules.OnWall(piece);
            if (pos != _fittedAt || yaw != _fittedYaw || onGround != _onGround) FitToGround(pos, yaw, onGround, piece);
            BuildProbe(pos, yaw, onSupport, tactical, onWall);
            LastResult = _gc.Session.EvaluatePlacement(_def.Id, _probe);
            if (LastResult.Valid && DuplicateAt(pos)) LastResult.Reasons.Add("Something is already planned here.");
            bool valid = LastResult.Valid;
            foreach (Renderer r in _ghost.GetComponentsInChildren<Renderer>()) Tint(r, valid);
        }

        private float _yawApplied;

        private void FitToGround(Vector3 pos, float yaw, bool onGround, FurnitureStats piece)
        {
            _fittedAt = pos;
            _fittedYaw = yaw;
            _onGround = onGround;
            WorldLayout layout = _gc.Session.World.Layout;
            GroundStance stance = GroundFit.StanceOf(_def, piece);
            GroundFit.Footprint(_def, piece, out float width, out float depth);
            _pose = onGround ? GroundFit.Fit(stance, width, depth, pos.ToSim(), yaw, layout.HeightAt) : default;
            GroundPoses.Stand(_ghost.transform, pos, yaw, _pose);
            _earth.Shape(stance, _pose, width, depth, pos, yaw, layout.HeightAt);
        }

        private void TryPlace()
        {
            bool fromItem = _itemSlot >= 0;
            OpResult r = Place(out Structure s);
            if (!r.Ok)
            {
                _gc.Toast(r.Message, Severity.Warning);
                return;
            }
            if (fromItem)
            {
                // One item, one placement: the hands lay it down where it was aimed, or reach out and hang it on the wall.
                FurnitureStats piece = GhostFurniture;
                if (FurnitureRules.OnWall(piece)) _gc.Player.Act(BodyAction.Reach, _position + Vector3.up * (piece.Height * 0.5f));
                else _gc.Player.Act(BodyAction.PickUp, _position + Vector3.up * 0.2f);
                _gc.Toast(r.Message, Severity.Success);
                Cancel();
                return;
            }
            List<ItemAmount> missing = _gc.Session.Construction.RemainingCost(s);
            _gc.Toast(missing.Count > 0 ? $"{_def.Name} blueprint placed — bring the materials and hold E to build." : $"{_def.Name} blueprint placed — hold E to build.", Severity.Success);
        }

        private OpResult Place(out Structure s)
        {
            s = null;
            if (LastResult == null) return OpResult.Fail("no_surface", "No valid surface.");
            if (!LastResult.Valid) return OpResult.Fail("invalid", string.Join(" ", LastResult.Reasons));
            if (_itemSlot >= 0)
            {
                // The item may have moved in the backpack while it was being aimed: find it again.
                Inventory inv = _gc.Session.Player.Inventory;
                int slot = _itemSlot < inv.SlotCount && !inv.GetSlot(_itemSlot).IsEmpty && inv.GetSlot(_itemSlot).ItemId == _itemId ? _itemSlot : -1;
                for (int i = 0; i < inv.SlotCount && slot < 0; i++)
                    if (!inv.GetSlot(i).IsEmpty && inv.GetSlot(i).ItemId == _itemId) slot = i;
                if (slot < 0) return OpResult.Fail("missing", $"The {Names.Common(_gc.Session.Content.Items.NameOf(_itemId))} is no longer in the backpack.");
                return _gc.Session.PlaceFromItem(slot, _position.ToSim(), _yawApplied, _probe, out s);
            }
            return _gc.Session.PlaceBlueprint(_def.Id, _position.ToSim(), _yawApplied, _probe, out s);
        }

        /// <summary>
        /// Plans <paramref name="def"/> on the surface under <paramref name="point"/> as if it were aimed at
        /// from the strategic view: the same snapping, physics probe and rules as interactive placement.
        /// Used by the scripted tour.
        /// </summary>
        public OpResult PlanAt(BuildingDefinition def, Vector3 point, float yaw, out Structure structure)
        {
            structure = null;
            CreateGhost(def);
            _yaw = yaw;
            OpResult r;
            if (!Physics.Raycast(point + Vector3.up * 80f, Vector3.down, out RaycastHit hit, 160f, Layers.PlacementSurfaceMask, QueryTriggerInteraction.Ignore))
                r = OpResult.Fail("no_surface", "No surface below.");
            else
            {
                Evaluate(hit, true);
                r = Place(out structure);
            }
            Cancel();
            return r;
        }

        /// <summary>What a piece hangs on: walls of buildings, built and found, and the props of towns.</summary>
        private static int WallMask => Layers.Mask(Layers.Structure, Layers.Prop) | 1;

        /// <summary>
        /// Hangs a wall piece where the aim meets an upright face (within 25° of plumb, and not another piece of furniture):
        /// its back on the face, facing out, centred on the aim. False, with the piece where the aim is, when there is none.
        /// </summary>
        private bool HangOnWall(RaycastHit hit, FurnitureStats piece, ref Vector3 pos, ref float yaw)
        {
            Vector3 n = hit.normal;
            if (Mathf.Abs(n.y) > 0.42f) return false;
            if (hit.collider.GetComponentInParent<StructureView>() is StructureView sv && sv.Def != null
                && (FurnitureRules.IsFurniture(sv.Def.Id) || sv.Def.Id == DeviceRules.PlacedDevice)) return false;
            n.y = 0f;
            n.Normalize();
            yaw = Mathf.Atan2(n.x, n.z) * Mathf.Rad2Deg;
            pos = hit.point + n * (piece.Depth * 0.5f + 0.01f) - Vector3.up * (piece.Height * 0.5f);
            return true;
        }

        /// <summary>How far from the survivor a piece can be hung: an arm's length and a step.</summary>
        private const float WallReach = 4f;

        private void BuildProbe(Vector3 pos, float yaw, bool onSupport, bool tactical, bool onWall = false)
        {
            WorldLayout layout = _gc.Session.World.Layout;
            if (FurnitureRules.OnWall(GhostFurniture))
            {
                // A piece on a wall does not stand on the ground, and the wall it hangs on is not in its way.
                _probe = new PlacementProbe
                {
                    InsideMap = layout.IsInsideMap(pos.x + Conversions.Origin.x, pos.z + Conversions.Origin.z, 3f),
                    OnWall = onWall,
                    Distance = tactical ? 0f : Vector3.Distance(_gc.Player.transform.position + Vector3.up, pos + Vector3.up * (GhostFurniture.Height * 0.5f)),
                    MaxDistance = WallReach
                };
                return;
            }
            _probe = new PlacementProbe
            {
                InsideMap = layout.IsInsideMap(pos.x + Conversions.Origin.x, pos.z + Conversions.Origin.z, 3f),
                OnSupport = onSupport,
                HasGround = true,
                SlopeDegrees = onSupport ? 0f : FootprintSlope(pos, yaw),
                Gap = _pose.Gap,
                MaxGap = GroundFit.MostGap(GroundFit.StanceOf(_def, GhostFurniture)),
                InWater = !onSupport && layout.WaterAt(pos.x + Conversions.Origin.x, pos.z + Conversions.Origin.z, out float waterLevel) && _gc.GroundHeight(pos) < waterLevel + 0.1f,
                WaterNearby = WaterNear(layout, pos, 6f),
                Distance = tactical ? 0f : Vector3.Distance(_gc.Player.transform.position, pos),
                MaxDistance = 12f
            };

            FurnitureStats piece = GhostFurniture;
            Vector3 half = (piece != null ? new Vector3(piece.Width, Mathf.Max(0.2f, piece.Height), piece.Depth) : new Vector3(_def.SizeX, Mathf.Max(0.2f, _def.SizeY), _def.SizeZ)) * 0.5f;
            half = new Vector3(Mathf.Max(0.05f, half.x - 0.12f), Mathf.Max(0.05f, half.y - 0.08f), Mathf.Max(0.05f, half.z - 0.12f));
            // As it will stand, with the earth it will stand on.
            float earth = GroundFit.StanceOf(_def, piece) == GroundStance.Level ? _pose.Gap : 0f;
            half.y += earth * 0.5f;
            Quaternion lean = _pose.Lean(yaw);
            Vector3 center = pos + Vector3.up * _pose.Lift + lean * (Vector3.up * (half.y + 0.1f - earth));
            int n = Physics.OverlapBoxNonAlloc(center, half, _overlaps, lean * Quaternion.Euler(0, yaw, 0), Layers.PlacementBlockerMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider c = _overlaps[i];
                if (c.GetComponentInParent<PlayerCharacter>() != null && _def.Snap != SnapMode.Free) continue;
                EntityView view = c.GetComponentInParent<EntityView>();
                if (view is StructureView sv && sv.Def != null && sv.Def.ProvidesSupport && onSupport) continue;
                // Wall pieces meet at foundation corners; the same edge twice is refused by DuplicateAt.
                if (view is StructureView wall && wall.Def != null && wall.Def.Snap == SnapMode.Wall && _def.Snap == SnapMode.Wall && onSupport) continue;
                // A bed is as well under a tent that is pitched later as in one that stood there first.
                if (_def.Shelter && view is StructureView low && _gc.Session.World.Structures.TryGetValue(low.Id, out Structure under) && PlacementSpace.GoesOver(_def, low.Def, FurnitureRules.StatsOf(_gc.Session.Content, under))) continue;
                _probe.Blocked = true;
                // Somebody can step aside and a furnace can be taken down: they are named before a rock that stays.
                _probe.BlockedBy = Describe(c);
                if (_probe.BlockedBy != Scenery) break;
            }
            // What people walk over stops no physics, but nothing is put into it.
            if ((!_probe.Blocked || _probe.BlockedBy == Scenery) && PlacementSpace.InTheWay(_gc.Session.World, _gc.Session.Content, _def, piece, pos.ToSim(), yaw, _nearby) is string there)
            {
                _probe.Blocked = true;
                _probe.BlockedBy = there;
            }
            // Trees far from the survivor have no colliders, but the strategic view builds there too.
            if (!_probe.Blocked && !onSupport && _gc.Woods != null && _gc.Woods.InTheWay(center, half, yaw) is string tree)
            {
                _probe.Blocked = true;
                _probe.BlockedBy = tree;
            }
        }

        private const string Scenery = "scenery";

        private string Describe(Collider c)
        {
            if (c.GetComponentInParent<PlayerCharacter>() != null) return "you";
            if (c.GetComponentInParent<ColonistView>() is ColonistView p) return _gc.Session.World.Colonists.TryGetValue(p.Id, out ColonistState who) ? who.Name : "somebody";
            if (c.GetComponentInParent<VehicleView>() is VehicleView v) return v.Def.Name;
            if (c.GetComponentInParent<ZombieView>() != null) return "an infected";
            if (c.GetComponentInParent<ResourceNodeView>() is ResourceNodeView n) return n.Def.Name;
            if (c.GetComponentInParent<StructureView>() is StructureView v2) return _gc.Session.World.Structures.TryGetValue(v2.Id, out Structure s) ? PlacementSpace.NameOf(_gc.Session.Content, s) : v2.Def.Name;
            if (c.GetComponentInParent<GrowthView>() is GrowthView g) return g.Def.Name;
            if (c.GetComponentInParent<FittingView>() is FittingView f) return FittingNames.Title(f.Kind);
            // People in the street, and what drives there, are more than scenery, but go by no name.
            int layer = c.gameObject.layer;
            return layer == Layers.Character ? "somebody" : layer == Layers.Vehicle ? "a vehicle" : Scenery;
        }

        private float FootprintSlope(Vector3 pos, float yaw)
        {
            WorldLayout l = _gc.Session.World.Layout;
            Quaternion r = Quaternion.Euler(0, yaw, 0);
            GroundFit.Footprint(_def, GhostFurniture, out float width, out float depth);
            float hx = width * 0.5f, hz = depth * 0.5f;
            float min = float.MaxValue, max = float.MinValue;
            foreach (Vector3 c in new[] { new Vector3(-hx, 0, -hz), new Vector3(hx, 0, -hz), new Vector3(-hx, 0, hz), new Vector3(hx, 0, hz), Vector3.zero })
            {
                Vector3 p = pos + r * c;
                float h = l.HeightAt(p.x + Conversions.Origin.x, p.z + Conversions.Origin.z);
                min = Mathf.Min(min, h);
                max = Mathf.Max(max, h);
            }
            // A piece on its own is measured from corner to corner, or over a step if it is smaller; a foundation by its side.
            float span = Mathf.Max(0.5f, _def.Snap == SnapMode.Free ? 2f * Mathf.Sqrt(hx * hx + hz * hz) : Mathf.Max(width, depth));
            return Mathf.Max(l.Height.SlopeDegrees(pos.x + Conversions.Origin.x, pos.z + Conversions.Origin.z), Mathf.Atan2(max - min, span) * Mathf.Rad2Deg);
        }

        private static bool WaterNear(WorldLayout l, Vector3 p, float radius)
        {
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6f;
                Vector3 w = p.ToWorld();
                if (l.IsWater(w.x + Mathf.Cos(a) * radius, w.z + Mathf.Sin(a) * radius)) return true;
                if (l.IsWater(w.x + Mathf.Cos(a) * radius * 0.5f, w.z + Mathf.Sin(a) * radius * 0.5f)) return true;
            }
            return false;
        }

        private Structure SupportFromHit(RaycastHit hit)
        {
            StructureView v = hit.collider.GetComponentInParent<StructureView>();
            if (v == null) return null;
            _gc.Session.World.Structures.TryGetValue(v.Id, out Structure s);
            return s;
        }

        private bool IsSupportPiece(Structure s)
        {
            BuildingDefinition d = _gc.Session.Content.Building(s.DefId);
            return d != null && d.ProvidesSupport;
        }

        private IEnumerable<Structure> Nearby(Vector3 p, float radius, System.Func<BuildingDefinition, bool> filter)
        {
            foreach (Structure s in _gc.Session.World.Structures.Values)
            {
                BuildingDefinition d = _gc.Session.Content.Building(s.DefId);
                if (d == null || !filter(d)) continue;
                if (Vector3.Distance(s.Position.ToUnity(), p) <= radius) yield return s;
            }
        }

        private Vector3 SnapFoundation(Vector3 pos, ref float yaw)
        {
            Structure best = null;
            float bestD = 4.6f;
            foreach (Structure s in Nearby(pos, 6f, d => d.Snap == SnapMode.Foundation))
            {
                float d = Vector3.Distance(Flat(s.Position.ToUnity()), Flat(pos));
                if (d < bestD)
                {
                    bestD = d;
                    best = s;
                }
            }
            if (best == null)
            {
                Vector3 g = new Vector3(Mathf.Round(pos.x * 2f) / 2f, 0, Mathf.Round(pos.z * 2f) / 2f);
                g.y = MaxGround(g, yaw) - 0.05f;
                return g;
            }
            yaw = best.Yaw;
            Quaternion r = Quaternion.Euler(0, yaw, 0);
            Vector3 local = Quaternion.Inverse(r) * (pos - best.Position.ToUnity());
            float size = _def.SizeX;
            Vector3 offset = Mathf.Abs(local.x) > Mathf.Abs(local.z) ? new Vector3(Mathf.Sign(local.x) * size, 0, 0) : new Vector3(0, 0, Mathf.Sign(local.z) * size);
            return best.Position.ToUnity() + r * offset;
        }

        private float MaxGround(Vector3 c, float yaw)
        {
            WorldLayout l = _gc.Session.World.Layout;
            Quaternion r = Quaternion.Euler(0, yaw, 0);
            float hx = _def.SizeX * 0.5f, hz = _def.SizeZ * 0.5f;
            float max = float.MinValue;
            foreach (Vector3 o in new[] { new Vector3(-hx, 0, -hz), new Vector3(hx, 0, -hz), new Vector3(-hx, 0, hz), new Vector3(hx, 0, hz), Vector3.zero })
            {
                Vector3 p = c + r * o;
                max = Mathf.Max(max, l.HeightAt(p.x + Conversions.Origin.x, p.z + Conversions.Origin.z));
            }
            return max;
        }

        private bool SnapWall(ref Vector3 pos, ref float yaw)
        {
            Structure best = null;
            Vector3 bestEdge = pos;
            float bestYaw = yaw, bestD = 2.6f;
            Vector3 p = pos;
            foreach (Structure s in Nearby(pos, 5f, d => d.Snap == SnapMode.Foundation))
            {
                BuildingDefinition d = _gc.Session.Content.Building(s.DefId);
                Quaternion r = Quaternion.Euler(0, s.Yaw, 0);
                float top = s.Position.Y + d.SizeY;
                float h = d.SizeX * 0.5f;
                var edges = new[] { (new Vector3(0, 0, h), 0f), (new Vector3(0, 0, -h), 180f), (new Vector3(h, 0, 0), 90f), (new Vector3(-h, 0, 0), 270f) };
                foreach ((Vector3 local, float addYaw) in edges)
                {
                    Vector3 e = s.Position.ToUnity() + r * local;
                    e.y = top;
                    float dist = Vector3.Distance(Flat(e), Flat(p));
                    if (dist >= bestD) continue;
                    bestD = dist;
                    bestEdge = e;
                    bestYaw = s.Yaw + addYaw;
                    best = s;
                }
            }
            if (best == null) return false;
            pos = bestEdge;
            yaw = bestYaw;
            return true;
        }

        private bool SnapRoof(ref Vector3 pos, ref float yaw)
        {
            Structure best = null;
            float bestD = 3.2f;
            foreach (Structure s in Nearby(pos, 6f, d => d.Snap == SnapMode.Foundation))
            {
                float d = Vector3.Distance(Flat(s.Position.ToUnity()), Flat(pos));
                if (d < bestD)
                {
                    bestD = d;
                    best = s;
                }
            }
            if (best == null) return false;
            BuildingDefinition fd = _gc.Session.Content.Building(best.DefId);
            pos = best.Position.ToUnity() + Vector3.up * (fd.SizeY + 3f);
            yaw = best.Yaw;
            // A roof needs at least one wall standing on its foundation.
            foreach (Structure w in Nearby(pos, 6f, d => d.Snap == SnapMode.Wall))
            {
                if (Vector3.Distance(Flat(w.Position.ToUnity()), Flat(best.Position.ToUnity())) <= fd.SizeX * 0.5f + 0.2f) return true;
            }
            return false;
        }

        /// <summary>
        /// The same piece already planned here. Any wall-type piece (wood, brick, glazed) occupies its edge in either
        /// orientation; any foundation or roof (wooden, tiled, shingled) occupies its square whichever way it turns.
        /// </summary>
        private bool DuplicateAt(Vector3 pos)
        {
            SnapMode snap = _def.Snap;
            bool wallSlot = snap == SnapMode.Wall;
            foreach (Structure s in _gc.Session.World.Structures.Values)
            {
                bool sameSlot = s.DefId == _def.Id || (snap != SnapMode.Free && _gc.Session.Content.Building(s.DefId)?.Snap == snap);
                if (!sameSlot || Vector3.Distance(s.Position.ToUnity(), pos) >= 0.3f) continue;
                if (snap == SnapMode.Foundation || snap == SnapMode.Roof) return true;
                float turn = Mathf.Abs(Mathf.DeltaAngle(s.Yaw, _yawApplied));
                if (turn < 5f || (wallSlot && turn > 175f)) return true;
            }
            return false;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);
    }
}
