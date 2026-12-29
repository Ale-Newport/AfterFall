using System.Collections;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Fishing and gear set up from the backpack. A cast is thrown towards the water; the line waits there for a bite and
    /// what was caught (or not) comes in after <see cref="BiteWait"/>. A sleeping bag, a tent or a trap is aimed like a
    /// building and laid down by hand.
    /// </summary>
    public sealed partial class GameController
    {
        /// <summary>Seconds the line sits in the water after the cast lands, before it is drawn in.</summary>
        public const float BiteWait = 2.5f;

        private bool _fishPending;

        /// <summary>A cast is out and has not come in yet.</summary>
        public bool FishPending => _fishPending;

        /// <summary>What the last cast brought in (the tour reads it).</summary>
        public OpResult LastFish { get; private set; }

        /// <summary>Casts the rod or net in <paramref name="slot"/> towards the nearest open water.</summary>
        public OpResult Fish(int slot)
        {
            if (_fishPending || _sharpenPending || _strikePending || Session.Now < Session.Player.NextActionTime) return OpResult.Fail("busy", "");
            OpResult can = Session.CanFish(slot);
            if (!can.Ok) return can;
            string itemId = Session.Player.Inventory.GetSlot(slot).ItemId;
            Vec3 from = Player.transform.position.ToSim();
            // The camera may already face the lake while the angler is still turning toward it.
            Vector3 direction = CameraForwardFlat();
            bool open = WaterEdge.Cast(Session.World.Layout, from, Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg, out Vec3 water);
            float contact = Player.ActWith(itemId, BodyAction.Throw, open ? water.ToUnity() : WaterPoint());
            if (open && Session.Content.Items.Get(itemId).Tackle.Role == "rod")
            {
                _rod = itemId;
                _fishFrom = from;
                _fishAt = water;
                _lineAt = Time.time + contact;
            }
            // It stays in the hand while the line is out.
            Player.HoldInUse(itemId, contact + BiteWait);
            StartCoroutine(FishAt(slot, itemId, contact + BiteWait));
            return OpResult.Success($"Cast the {Names.Common(Session.Content.Items.NameOf(itemId))}…");
        }

        private IEnumerator FishAt(int slot, string itemId, float delay)
        {
            _fishPending = true;
            yield return new WaitForSeconds(delay);
            _fishPending = false;
            ReelIn();
            // The rod may have been moved in the backpack while the line was out.
            Inventory inv = Session.Player.Inventory;
            if (slot < 0 || slot >= inv.SlotCount || inv.GetSlot(slot).IsEmpty || inv.GetSlot(slot).ItemId != itemId)
            {
                slot = -1;
                for (int i = 0; i < inv.SlotCount && slot < 0; i++)
                    if (!inv.GetSlot(i).IsEmpty && inv.GetSlot(i).ItemId == itemId) slot = i;
            }
            OpResult r = slot >= 0 ? Session.Fish(slot) : OpResult.Fail("missing", $"The {Names.Common(Session.Content.Items.NameOf(itemId))} is gone.");
            LastFish = r;
            Toast(r.Message, r.Ok ? Severity.Success : Severity.Warning);
        }

        private string _rod;
        private Vec3 _fishFrom, _fishAt;
        private float _lineAt;
        private Art.SlackLine _thread;
        private SlackLineView _line;
        private Transform _float;

        internal bool LineOut => _line != null && _line.gameObject.activeSelf;

        internal Vec3 FloatPosition => _float.position.ToSim();

        private void ReelIn()
        {
            _rod = null;
            if (!LineOut) return;
            _line.gameObject.SetActive(false);
            _float.gameObject.SetActive(false);
        }

        // After the hand has moved. Both fixed points are in simulation coordinates across origin shifts.
        private void LateUpdate()
        {
            if (_rod == null) return;
            if (!Running || IsDead || Player == null || Player.Rig == null || Player.Vehicle != null ||
                Vec3.DistanceXZ(Player.transform.position.ToSim(), _fishFrom) > 0.75f)
            {
                ReelIn();
                return;
            }
            if (Session.Paused || Time.time < _lineAt) return;
            if (Player.Rig.HeldItem != _rod)
            {
                ReelIn();
                return;
            }
            if (_line == null)
            {
                _thread = new Art.SlackLine(16, 5, 0.0015f);
                _line = SlackLineView.Create(WorldRoot, "Fishing line", MaterialLibrary.Surface(Art.Surface.Fabric, Color.white), _thread, 0.65f, true);
                _float = Shapes.Mesh(WorldRoot, "Fishing float", MeshFactory.Sphere(2), MaterialLibrary.Surface(Art.Surface.PaintedMetal, new Color(1f, 0.18f, 0.04f)), Vector3.zero).transform;
                _float.localScale = new Vector3(0.055f, 0.08f, 0.055f);
                var stem = Shapes.Mesh(_float, "Stem", MeshFactory.Cylinder(), MaterialLibrary.Surface(Art.Surface.PaintedMetal, Color.white), Vector3.up * 0.55f);
                stem.transform.localScale = new Vector3(0.22f, 0.8f, 0.22f);
            }
            if (!LineOut)
            {
                _line.gameObject.SetActive(true);
                _float.gameObject.SetActive(true);
            }
            Vector3 tip = Player.Rig.RodTip, water = _fishAt.ToUnity();
            _float.position = water + Vector3.up * (0.014f + 0.009f * Mathf.Sin(Time.time * 4f));
            Vector3 way = _float.position + Vector3.up * 0.07f - tip;
            _thread.Hang(way.ToNumerics(), Mathf.Min(0.12f, way.magnitude * 0.05f), water.y - tip.y);
            _line.Show(tip);
        }

        /// <summary>A point on the water a few metres from the survivor, in the direction of the nearest open water.</summary>
        private Vector3 WaterPoint()
        {
            Vector3 p = Player.transform.position;
            WorldLayout layout = Session.World.Layout;
            for (float reach = 2f; reach <= 6f && layout != null; reach += 2f)
                for (int i = 0; i < 16; i++)
                {
                    float a = i * Mathf.PI / 8f;
                    Vector3 q = p + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * reach;
                    if (layout.WaterAt(q.x + Conversions.Origin.x, q.z + Conversions.Origin.z, out float level))
                        return new Vector3(q.x, level - Conversions.Origin.y, q.z);
                }
            return p + Player.transform.forward * 3f;
        }

        /// <summary>Starts aiming the sleeping bag, tent or trap in <paramref name="slot"/> to lay it out, pitch it or set it.</summary>
        public OpResult SetUpItem(int slot)
        {
            Inventory inv = Session.Player.Inventory;
            if (slot < 0 || slot >= inv.SlotCount || inv.GetSlot(slot).IsEmpty) return OpResult.Fail("missing", "Nothing to set up.");
            ItemDefinition d = Session.Content.Items.Get(inv.GetSlot(slot).ItemId);
            BuildingDefinition def = Session.Content.Building(CampRules.BuildingFor(d));
            if (def == null) return OpResult.Fail("not_placeable", $"The {Names.Common(d.Name)} cannot be set up.");
            Ui.CloseWindow();
            Build.BeginFromItem(def, slot, d.Id, CampRules.Verb(d));
            return OpResult.Success("");
        }
    }
}
