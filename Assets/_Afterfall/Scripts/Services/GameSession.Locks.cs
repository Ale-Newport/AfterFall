using System;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;

namespace Afterfall.Services
{
    // Locks and keys: padlocks on doors and stores, bolt cutters and crowbars, slipping a latch, copying a key.
    public sealed partial class GameSession
    {
        /// <summary>How far past a door's or a store's footprint the survivor can work its lock, in metres.</summary>
        public const float LockReach = 1.6f;

        /// <summary>The door or store nearest <paramref name="p"/> within reach that <paramref name="fits"/> accepts; or null.</summary>
        public Structure LockTargetNear(Vec3 p, Func<Structure, BuildingDefinition, bool> fits)
        {
            Structure best = null;
            float bestD = float.MaxValue;
            foreach (Structure s in World.StructuresNear(p, LockReach + 4f))
            {
                BuildingDefinition def = Content.Building(s.DefId);
                if (def == null || !s.IsComplete || (!def.IsDoor && s.Storage == null) || s.IsGear) continue;
                if (Math.Abs(s.Position.Y - p.Y) > DoorRules.FloorReach || !fits(s, def)) continue;
                float d = Vec3.DistanceXZ(s.Position, p) - FootprintRadius(s);
                if (d > LockReach || d >= bestD) continue;
                best = s;
                bestD = d;
            }
            return best;
        }

        /// <summary>Puts the padlock in <paramref name="slot"/> on a door or store within reach and locks it (<see cref="LockRules.Fit"/>).</summary>
        public OpResult FitPadlock(EntityId target, int slot)
        {
            OpResult r = LockWork(target, out Structure s, out BuildingDefinition def);
            if (!r.Ok) return r;
            r = LockRules.Fit(World, s, def, Player.Inventory, slot, World.SessionRng);
            return Done(r, LockRules.FitSeconds);
        }

        /// <summary>Locks or unlocks the padlock on a door or store within reach, with its key or code.</summary>
        public OpResult SetPadlock(EntityId target, bool locked)
        {
            OpResult r = LockWork(target, out Structure s, out BuildingDefinition def);
            if (!r.Ok) return r;
            return Done(LockRules.SetLocked(s, def, Player.Inventory, locked), 0.5f);
        }

        /// <summary>Takes the padlock off a door or store within reach, with its key or code, back into the backpack.</summary>
        public OpResult TakeOffPadlock(EntityId target)
        {
            OpResult r = LockWork(target, out Structure s, out BuildingDefinition def);
            if (!r.Ok) return r;
            return Done(LockRules.TakeOff(s, def, Player.Inventory), LockRules.FitSeconds);
        }

        /// <summary>
        /// Cuts the padlock off a door or store within reach with the bolt cutters in <paramref name="slot"/>, or prises its hasp off
        /// with a crowbar (heard <see cref="LockRules.PryNoise"/> metres away).
        /// </summary>
        public OpResult BreakPadlock(EntityId target, int slot)
        {
            OpResult r = LockWork(target, out Structure s, out BuildingDefinition def);
            if (!r.Ok) return r;
            ItemDefinition tool = SlotItem(slot);
            bool cut = tool?.Tool != null && tool.Tool.Can(LockRules.CutAction);
            bool pry = !cut && tool?.Tool != null && tool.Tool.Can(LockRules.PryAction);
            if (!cut && !pry) return OpResult.Fail("no_tool", "Bolt cutters cut a padlock off; a crowbar prises its hasp off.");
            if (Player.Inventory.GetSlot(slot).Durability <= 0 && tool.HasDurability) return OpResult.Fail("broken", $"The {tool.Name.ToLowerInvariant()} is broken.");
            r = LockRules.Break(s, def, Player.Inventory, new ToolRef { Inventory = Player.Inventory, Slot = slot }, pry);
            if (r.Ok && pry) EmitNoise(s.Position, LockRules.PryNoise, "a hasp prised off");
            if (r.Ok) Practise(SkillIds.Locks, 4f);
            return Done(r, pry ? LockRules.PrySeconds : LockRules.CutSeconds);
        }

        /// <summary>One try at slipping the latch of a locked door within reach with the card in <paramref name="slot"/>.</summary>
        public OpResult SlipLatch(EntityId door, int slot)
        {
            OpResult r = LockWork(door, out Structure s, out BuildingDefinition def);
            if (!r.Ok) return r;
            r = LockRules.Slip(s, def, Player.Inventory, slot, World.SessionRng, Bonus(Mod.LockChance));
            if (r.Ok || r.Code == "latch_held") Practise(SkillIds.Locks, r.Ok ? 12f : 2f);
            Player.NextActionTime = Now + LockRules.SlipSeconds;
            Events.Publish(new Notification(r.Message, r.Ok ? Severity.Success : Severity.Info));
            return r;
        }

        /// <summary>
        /// Cuts a key blank from the backpack into a copy of the key in <paramref name="keySlot"/>: at a key cutting machine with
        /// power if one is at hand, otherwise with a file.
        /// </summary>
        public OpResult CopyKey(int keySlot)
        {
            if (Player.Vitals.IsDead) return OpResult.Fail("dead", DeadReason);
            if (Now < Player.NextActionTime) return OpResult.Fail("busy", "");
            bool machine = StationsInRange().Contains(FurnitureRules.KeyCutterStation);
            ToolRef file = machine ? default(ToolRef) : ToolActions.Find(LockRules.CopyAction, new[] { Player.Inventory });
            return Done(LockRules.CopyKey(Player.Inventory, keySlot, file, machine), LockRules.CopySeconds);
        }

        /// <summary>A key in the backpack that a key blank could copy, with a blank and a file at hand: why not, or "".</summary>
        public string CopyKeyProblem(int keySlot)
        {
            ItemDefinition d = SlotItem(keySlot);
            if (!LockRules.IsKey(d) || string.IsNullOrEmpty(Player.Inventory.GetSlot(keySlot).Tag)) return "Choose a key to copy.";
            bool blank = false;
            for (int i = 0; i < Player.Inventory.SlotCount && !blank; i++) blank = LockRules.IsBlank(SlotItem(i));
            if (!blank) return "You need a key blank to cut the copy from.";
            if (!ToolActions.Find(LockRules.CopyAction, new[] { Player.Inventory }).Found && !StationsInRange().Contains(FurnitureRules.KeyCutterStation))
                return "You need a file, or a key cutting machine with power, to cut the copy.";
            return "";
        }

        private ItemDefinition SlotItem(int slot)
        {
            if (slot < 0 || slot >= Player.Inventory.SlotCount) return null;
            ItemStack st = Player.Inventory.GetSlot(slot);
            return st.IsEmpty ? null : Content.Items.Get(st.ItemId);
        }

        private OpResult LockWork(EntityId target, out Structure s, out BuildingDefinition def)
        {
            def = null;
            if (!World.Structures.TryGetValue(target, out s)) return OpResult.Fail("missing", "There is nothing there.");
            def = Content.Building(s.DefId);
            if (Player.Vitals.IsDead) return OpResult.Fail("dead", DeadReason);
            if (Player.InVehicle) return OpResult.Fail("in_vehicle", "Get out of the vehicle first.");
            if (Vec3.DistanceXZ(s.Position, Player.Position) - FootprintRadius(s) > LockReach + 0.5f) return OpResult.Fail("too_far", "Move closer.");
            if (Now < Player.NextActionTime) return OpResult.Fail("busy", "");
            return OpResult.Success();
        }

        private OpResult Done(OpResult r, float seconds)
        {
            if (!r.Ok) return r;
            Player.NextActionTime = Now + seconds;
            Events.Publish(new Notification(r.Message, Severity.Success));
            return r;
        }
    }
}
