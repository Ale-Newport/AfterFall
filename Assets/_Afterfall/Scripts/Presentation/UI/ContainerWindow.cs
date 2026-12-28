using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;
using UnityEngine.UIElements;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation.UI
{
    /// <summary>What a crate, a cupboard or a pocket holds, beside the backpack.</summary>
    public sealed class ContainerWindow : WindowBase
    {
        private readonly EntityId _inventoryId;
        private readonly SlotPane _inside, _bag;
        private readonly Button _look, _all;
        private readonly LootPane _hands;

        public ContainerWindow(UiManager ui, GameController gc, EntityId inventoryId, string title, System.Action onTake = null) : base(ui, gc, title, "window--two")
        {
            _inventoryId = inventoryId;
            Inventory inv = gc.Session.World.FindInventory(inventoryId);
            var body = Root.Put(UiKit.Div("window-body"));
            _inside = Pane(body, "Inside", inv?.SlotCount ?? 0, 0, (s, e) => Move(_inventoryId, Gc.Session.Player.Inventory.Id, s.Index, e.shiftKey));
            _look = _inside.Head.Put(UiKit.Btn("Look through it", () => Report(Gc.Session.OpenStore(_inventoryId)), "btn--small", "btn--primary"));
            _all = _inside.Head.Put(UiKit.Btn("Take all", TakeAll, "btn--small", "btn--primary"));
            _bag = Pane(body, "Your backpack", PlayerState.BackpackSlots, PlayerState.HotbarSize, (s, e) => Move(Gc.Session.Player.Inventory.Id, _inventoryId, s.Index, e.shiftKey));
            if (gc.Session.World.Structures.TryGetValue(gc.Session.World.OwnerOf(inventoryId), out Structure piece)
                && GameSession.CanSlide(piece))
            {
                var row = Root.Put(UiKit.Div("row"));
                row.Add(UiKit.Text("Empty, it can be pushed along:", "muted"));
                row.Add(UiKit.Btn("Slide left", () => Report(Slide(Gc, _inventoryId, 1)), "btn--small"));
                row.Add(UiKit.Btn("Slide right", () => Report(Slide(Gc, _inventoryId, -1)), "btn--small"));
            }
            _hands = new LootPane(gc, HeadRoom, _bag.Facts, onTake);
            AddNote(gc.Session.CanPutInto(inventoryId).Ok ? LootPane.Hint : LootPane.TakeHint);
        }

        internal static OpResult Slide(GameController gc, EntityId inventory, int direction)
        {
            var world = gc.Session.World;
            var owner = world.OwnerOf(inventory);
            var view = gc.Sync.StructureViewOf(owner);
            if (view == null || !world.Structures.TryGetValue(owner, out var fixture))
                return OpResult.Fail("missing", "That furniture is no longer nearby.");
            bool Clear(Vec3 from, Vec3 to)
            {
                var def = view.Def;
                var middle = Vec3.Lerp(from, to, .5f).ToUnity() + Vector3.up * (def.SizeY * .5f);
                var half = new Vector3((def.SizeX + GameSession.SlideMetres) * .5f,
                    def.SizeY * .5f - .06f, def.SizeZ * .5f);
                foreach (var hit in Physics.OverlapBox(middle, half, view.transform.rotation, ~0, QueryTriggerInteraction.Ignore))
                    if (!hit.transform.IsChildOf(view.transform)) return false;
                return true;
            }
            var result = gc.Session.SlideStorage(inventory, direction, Clear);
            if (result.Ok)
            {
                view.transform.position = fixture.Position.ToUnity();
                Physics.SyncTransforms();
                gc.MarkNavDirty(new Rect(fixture.Position.X - 2, fixture.Position.Z - 2, 4, 4));
            }
            return result;
        }

        internal override SlotAction SlotDoes(ItemSlot slot) =>
            Gc.Session.CanPutInto(_inventoryId).Ok ? SlotAction.Move
            : System.Array.IndexOf(_bag.Slots, slot) >= 0 ? SlotAction.None : SlotAction.Take;

        private void Move(EntityId from, EntityId to, int slot, bool half)
        {
            Report(_hands.Move(from, slot, to, half));
            Refresh();
        }

        /// <summary>Takes everything that fits into the backpack (the "Take all" button).</summary>
        public void TakeAll() => Report(_hands.TakeAll(_inventoryId));

        public override void OnClose() => _hands.Close();

        public override void Refresh()
        {
            Inventory inv = Gc.Session.World.FindInventory(_inventoryId);
            if (inv == null || !Gc.Session.CanAccess(_inventoryId, out _))
            {
                Ui.CloseWindow();
                return;
            }
            bool unknown = Gc.Session.Unsearched(_inventoryId);
            UiKit.Show(_look, unknown && !Gc.Session.Looting.Busy);
            UiKit.Show(_all, !unknown);
            _inside.Facts.text = unknown ? "Not looked through yet" : LootPane.Filled(inv);
            if (unknown) foreach (ItemSlot s in _inside.Slots) s.Set(ItemStack.Empty, Gc.Session.Content.Items);
            else Fill(_inside.Slots, inv, Gc.Session.Content.Items);
            Fill(_bag.Slots, Gc.Session.Player.Inventory, Gc.Session.Content.Items);
            _hands.Mark(_inside.Slots, _inventoryId);
            _hands.Mark(_bag.Slots, Gc.Session.Player.Inventory.Id);
            _hands.Refresh();
        }
    }
}
