using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Progress;
using Afterfall.Domain.Survival;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    // Work done by keeping a key held: taking furniture apart, forcing a door, boarding one up, silencing an alarm.
    // Presentation calls the command every fraction of a second; letting go starts the work over.
    public sealed partial class GameSession
    {
        /// <summary>A pause longer than this between two strokes starts the work over.</summary>
        private const double HeldGap = 1.0;

        private string _heldJob = "";
        private double _heldDone, _heldNeeded, _heldLast;

        /// <summary>How far the work in hand is, 0 to 1 (0 when none is).</summary>
        public float HeldWork01 => _heldJob.Length == 0 || _heldNeeded <= 0 ? 0f : (float)Math.Min(1.0, _heldDone / _heldNeeded);

        /// <summary>
        /// Adds <paramref name="dt"/> to a job; true once it has had <paramref name="needed"/> seconds. <paramref name="beat"/> is
        /// true about once a second, when its noise and effort count. Whoever works puts their book down.
        /// </summary>
        private bool KeepAt(string job, double dt, double needed, out bool beat)
        {
            StopReading();
            if (_heldJob != job || Now - _heldLast > HeldGap)
            {
                _heldJob = job;
                _heldDone = 0;
            }
            double before = _heldDone;
            _heldDone += Math.Max(0.0, dt);
            _heldNeeded = needed;
            _heldLast = Now;
            beat = Math.Floor(_heldDone) > Math.Floor(before);
            if (_heldDone < needed) return false;
            _heldJob = "";
            return true;
        }

        private readonly List<Inventory> _bagOnly = new List<Inventory>(1);

        /// <summary>A tool in the backpack or a worn bag for any of the actions ("pry|chop"), the one in hand first.</summary>
        public ToolRef CarriedTool(string actions)
        {
            Inventory bag = Player.Inventory;
            ItemDefinition held = EquippedItem;
            if (held != null && ToolActions.Satisfies(held, actions))
            {
                int slot = Player.SelectedHotbar;
                if (!held.HasDurability || bag.GetSlot(slot).Durability > 0) return new ToolRef { Inventory = bag, Slot = slot };
            }
            _bagOnly.Clear();
            _bagOnly.Add(bag);
            return ToolActions.Find(actions, _bagOnly);
        }

        /// <summary>
        /// What the hands work with in <paramref name="job"/>: the id of a tool in the backpack, "" for bare hands, or null when the
        /// thing already in the hand does it (a window struck in, a shoulder put to a door).
        /// </summary>
        public string InHandFor(HeldJob job)
        {
            switch (job)
            {
                case HeldJob.Fitting: case HeldJob.Furniture: return ToolFor(DismantleRules.Tools);
                case HeldJob.Board: case HeldJob.BoardWindow: return ToolFor("hammer");
                case HeldJob.Unboard: case HeldJob.UnboardWindow: return ToolFor(PlankRules.RemoveTools);
                case HeldJob.Pry: return ToolFor(BreakInRules.CrowbarAction);
                case HeldJob.Padlock: return ToolFor(LockRules.CutAction + "|" + LockRules.PryAction);
                case HeldJob.Bury: return ToolFor(CorpseRules.DigAction);
                case HeldJob.Burn: return PyreWith() == "petrol" ? Player.Inventory.GetSlot(Afterfall.Domain.Vehicles.FuelRules.CanWithFuel(Player.Inventory)).ItemId : "";
                case HeldJob.ClearWindow: case HeldJob.ShutWindow: return "";
                default: return null;
            }
        }

        private string ToolFor(string actions)
        {
            ToolRef tool = CarriedTool(actions);
            return tool.Found ? tool.Inventory.GetSlot(tool.Slot).ItemId : "";
        }

        private OpResult CanWork()
        {
            if (Player.Vitals.IsDead) return OpResult.Fail("dead", DeadReason);
            if (Player.InVehicle) return OpResult.Fail("in_vehicle", "Get out of the vehicle first.");
            return OpResult.Success();
        }

        private bool Tire(float stamina) => stamina <= 0f || SurvivalRules.TrySpendStamina(Player.Vitals, stamina);

        // ------------------------------------------------------------------ taking furniture apart

        /// <summary>Whether a generated structure is wooden furniture that comes apart (not a settlement's, not a cargo locker).</summary>
        public static bool ComesApart(Structure s) =>
            s != null && s.IsComplete && !s.PlayerBuilt && !s.SeedKey.StartsWith("transit:", StringComparison.Ordinal) && !Afterfall.Domain.Outbreak.EvacuationRules.IsTable(s.SeedKey) && DismantleRules.ComesApart(s.DefId);

        /// <summary>
        /// Takes apart a piece of furniture that is part of a building (<paramref name="key"/> names it), adding
        /// <paramref name="dt"/> seconds of work. Succeeds with no message while there is more to do; then its planks and nails
        /// are the survivor's, what lay in it is on the floor, and it is gone for good.
        /// </summary>
        public OpResult DismantleFitting(string kind, string key, Vec3 position, double dt)
        {
            if (string.IsNullOrEmpty(key) || World.RemovedFittings.Contains(key)) return OpResult.Fail("missing", "Nothing there.");
            if (!InFittingRange(position)) return OpResult.Fail("range", "Move closer on this floor.");
            OpResult r = TakeApart(kind, key, position, dt, out bool done);
            if (!r.Ok || !done) return r;
            FittedStore store = World.StoreAt(key);
            if (store == null && ActionFor(kind) == FittingAction.Store) store = MakeFittedStore(kind, key, position);
            if (store != null)
            {
                Spill(store.Contents, position);
                World.RemoveFittedStore(key);
            }
            World.RemovedFittings.Add(key);
            World.MarkChanged();
            Events.Publish(new FittingRemoved(key));
            return r;
        }

        /// <summary>Takes apart a cupboard, a wardrobe or a crate the world generated.</summary>
        public OpResult DismantleStructure(EntityId id, double dt)
        {
            if (!World.Structures.TryGetValue(id, out Structure s)) return OpResult.Fail("missing", "Nothing there.");
            if (!ComesApart(s)) return OpResult.Fail("fixed", "That does not come apart.");
            if (Vec3.Distance(s.Position, Player.Position) > InteractRange + FootprintRadius(s)) return OpResult.Fail("too_far", "Move closer.");
            if (s.StorageLocked) return OpResult.Fail("locked", "It is padlocked. Deal with the padlock first.");
            bool keyed = s.SeedKey.Length > 0;
            OpResult r = TakeApart(s.DefId, keyed ? s.SeedKey : "#" + s.Id.Value, s.Position, dt, out bool done);
            if (!r.Ok || !done) return r;
            Construction.SpillContents(s);
            if (keyed) World.RemovedFittings.Add(s.SeedKey);
            World.RemoveStructure(s.Id);
            Events.Publish(new BuildingRemoved(s.Id, s.DefId, "taken apart"));
            return r;
        }

        private OpResult TakeApart(string kind, string key, Vec3 position, double dt, out bool done)
        {
            done = false;
            OpResult r = CanWork();
            if (!r.Ok) return r;
            if (!DismantleRules.ComesApart(kind)) return OpResult.Fail("fixed", "That does not come apart.");
            ToolRef tool = CarriedTool(DismantleRules.Tools);
            if (!tool.Found) return OpResult.Fail("tool_required", "Taking it apart needs a hammer, a crowbar or an axe.");
            ItemDefinition def = Content.Items.Get(tool.ItemId);
            if (!Tire(DismantleRules.StaminaPerSecond * (float)dt)) return OpResult.Fail("exhausted", "Too exhausted. Catch your breath.");
            done = KeepAt("dismantle:" + key, dt, DismantleRules.Seconds(kind, def) / Math.Max(0.25f, Modifier(Mod.BuildSpeed)), out bool beat);
            if (beat || done) EmitNoise(position, DismantleRules.Noise, "dismantling");
            if (!done) return OpResult.Success();
            ToolActions.Wear(tool);
            DismantleRules.Roll(World.Seed, key, kind, out int planks, out int nails);
            GiveToPlayerOrDrop(new ItemAmount(DismantleRules.PlankItem, planks), "Salvaged wood");
            GiveToPlayerOrDrop(new ItemAmount(DismantleRules.NailItem, nails), "Salvaged nails");
            Practise(SkillIds.Building, 3f);
            Did(Deeds.TakeApart);
            return OpResult.Success($"+{Names.Counted(planks, Content.Items.NameOf(DismantleRules.PlankItem))}  +{Names.Counted(nails, Content.Items.NameOf(DismantleRules.NailItem))}");
        }

        private void Spill(Inventory from, Vec3 position)
        {
            var stacks = new List<ItemStack>();
            for (int i = 0; i < from.SlotCount; i++)
                if (!from.GetSlot(i).IsEmpty) stacks.Add(from.GetSlot(i));
            if (stacks.Count == 0) return;
            for (int i = 0; i < from.SlotCount; i++) from.SetSlotRaw(i, ItemStack.Empty);
            Construction.CreateDrop(stacks, position, "Contents of the " + from.Label, false);
        }

        // ------------------------------------------------------------------ planks across a door

        /// <summary>Nails planks across a closed door within reach: one for every <see cref="PlankRules.BoardSeconds"/> of work with a hammer.</summary>
        public OpResult BoardDoor(EntityId door, double dt)
        {
            OpResult r = AtDoor(door, out Structure s, out BuildingDefinition def);
            if (!r.Ok) return r;
            string problem = PlankRules.BoardProblem(s, def, Player.Inventory);
            if (problem.Length > 0) return OpResult.Fail("cannot_board", problem);
            ToolRef hammer = CarriedTool("hammer");
            if (!hammer.Found) return OpResult.Fail("tool_required", "Nailing planks up needs a hammer.");
            bool done = KeepAt("board:" + door.Value, dt, PlankRules.BoardSeconds / Math.Max(0.25f, Modifier(Mod.BuildSpeed)), out bool beat);
            if (beat || done) EmitNoise(s.Position, PlankRules.BoardNoise, "hammering");
            if (!done) return OpResult.Success();
            r = PlankRules.Board(s, def, Player.Inventory);
            if (!r.Ok) return r;
            // Looked for again: in a worn bag it may have moved up into the place of the planks.
            ToolActions.Wear(CarriedTool("hammer"));
            World.MarkChanged();
            Events.Publish(new DoorBoarded(s.Id, PlankRules.Count(s)));
            Practise(SkillIds.Building, 2f);
            Did(Deeds.Board);
            return r;
        }

        /// <summary>Prises every plank off a boarded door within reach with a crowbar or a hammer; half of them stay whole.</summary>
        public OpResult UnboardDoor(EntityId door, double dt)
        {
            OpResult r = AtDoor(door, out Structure s, out _);
            if (!r.Ok) return r;
            if (!PlankRules.Boarded(s)) return OpResult.Fail("not_boarded", "There are no planks on it.");
            ToolRef tool = CarriedTool(PlankRules.RemoveTools);
            if (!tool.Found) return OpResult.Fail("tool_required", "Taking the planks off needs a crowbar or a hammer.");
            bool done = KeepAt("unboard:" + door.Value, dt, PlankRules.RemoveSeconds * PlankRules.Count(s) / Math.Max(0.25f, Modifier(Mod.BuildSpeed)), out bool beat);
            if (beat || done) EmitNoise(s.Position, PlankRules.RemoveNoise, "prying planks off");
            if (!done) return OpResult.Success();
            PlankRules.TakeDown(s, out int planks, out int nails);
            GiveToPlayerOrDrop(new ItemAmount(DismantleRules.PlankItem, planks), "Planks");
            GiveToPlayerOrDrop(new ItemAmount(DismantleRules.NailItem, nails), "Nails");
            ToolActions.Wear(tool);
            World.MarkChanged();
            Events.Publish(new DoorBoarded(s.Id, 0));
            return OpResult.Success($"Took the planks off. Still good: {Counted.Of(planks, "plank")} and {Counted.Of(nails, "nail")}.");
        }

        private OpResult AtDoor(EntityId door, out Structure s, out BuildingDefinition def)
        {
            def = null;
            if (!World.Structures.TryGetValue(door, out s)) return OpResult.Fail("missing", "Nothing there.");
            def = Content.Building(s.DefId);
            if (!DoorRules.IsDoor(s, def)) return OpResult.Fail("not_door", "That is not a door.");
            OpResult r = CanWork();
            if (!r.Ok) return r;
            return Vec3.Distance(s.Position, Player.Position) > InteractRange + 1f ? OpResult.Fail("too_far", "Move closer.") : OpResult.Success();
        }

        // ------------------------------------------------------------------ breaking in

        /// <summary>
        /// Prises a locked door open at the frame with a crowbar from the backpack, adding <paramref name="dt"/> seconds of work.
        /// The lock is broken for good.
        /// </summary>
        public OpResult PryDoor(EntityId door, double dt)
        {
            OpResult r = AtDoor(door, out Structure s, out BuildingDefinition def);
            if (!r.Ok) return r;
            string problem = BreakInRules.Problem(s, def);
            if (problem.Length > 0) return OpResult.Fail("cannot_force", problem);
            ToolRef bar = CarriedTool(BreakInRules.CrowbarAction);
            if (!bar.Found) return OpResult.Fail("tool_required", "Prying it open needs a crowbar.");
            if (!Tire(2f * (float)dt)) return OpResult.Fail("exhausted", "Too exhausted. Catch your breath.");
            bool done = KeepAt("pry:" + door.Value, dt, BreakInRules.SecondsToPry(Bonus(Mod.LockChance)), out bool beat);
            if (beat) EmitNoise(s.Position, BreakInRules.PryWorkNoise, "prying");
            if (!done) return OpResult.Success();
            ToolActions.Wear(bar);
            EmitNoise(s.Position, BreakInRules.PryNoise, "a door forced");
            Practise(SkillIds.Locks, 6f);
            return BrokenIn(s, def, "The frame splits and the lock gives. The door will not lock again.");
        }

        /// <summary>One try at breaking a locked door open with a shoulder: loud, tiring, seldom enough and sometimes sore.</summary>
        public OpResult ShoulderDoor(EntityId door)
        {
            OpResult r = AtDoor(door, out Structure s, out BuildingDefinition def);
            if (!r.Ok) return r;
            if (Now < Player.NextActionTime) return OpResult.Fail("busy", "");
            string problem = BreakInRules.Problem(s, def);
            if (problem.Length > 0) return OpResult.Fail("cannot_force", problem);
            if (!Tire(BreakInRules.ShoulderStamina)) return OpResult.Fail("exhausted", "Too exhausted. Catch your breath.");
            Player.NextActionTime = Now + BreakInRules.ShoulderSeconds;
            EmitNoise(s.Position, BreakInRules.ShoulderNoise, "a door shouldered");
            // Two rolls every time, so the stream does not depend on the outcome.
            bool gives = Rng.NextFloat() < BreakInRules.ShoulderChance + Math.Max(0f, Bonus(Mod.LockChance)) * 0.25f;
            bool hurts = Rng.NextFloat() < BreakInRules.ShoulderHurtChance;
            if (gives)
            {
                Practise(SkillIds.Locks, 3f);
                return BrokenIn(s, def, "The lock gives and the door flies open. It will not lock again.");
            }
            if (hurts) DamagePlayer(BreakInRules.ShoulderHurt, "a door that would not give");
            return OpResult.Success(hurts ? "The door holds, and your shoulder does not thank you." : "The door shakes but holds.");
        }

        /// <summary>A blow at a door that is locked or boarded up with the axe or sledgehammer in hand: planks first, then the door.</summary>
        public OpResult StrikeDoor(EntityId door)
        {
            OpResult r = AtDoor(door, out Structure s, out BuildingDefinition def);
            if (!r.Ok) return r;
            if (Now < Player.NextActionTime) return OpResult.Fail("busy", "");
            ItemDefinition tool = EquippedItem;
            if (!BreakInRules.BreaksDoors(tool)) return OpResult.Fail("tool_required", "Only an axe or a sledgehammer gets through a door.");
            if (DoorRules.IsPassable(s, def) || (!s.DoorLocked && !PlankRules.Boarded(s))) return OpResult.Fail("open", "It is not locked: just open it.");
            if (!Tire(SwingCost(false))) return OpResult.Fail("exhausted", "Too exhausted to swing.");
            Player.NextActionTime = Now + tool.Tool.Cooldown * Modifier(Mod.MeleeCooldown);
            WearEquipped(Math.Max(1, tool.Tool.WearPerUse));
            EmitNoise(s.Position, BreakInRules.BlowNoise, "a door broken down");
            bool boarded = PlankRules.Boarded(s);
            int planks = PlankRules.Count(s);
            bool gone = Construction.Damage(s, BreakInRules.BlowDamage(tool) * Modifier(Mod.MeleeDamage), "your " + tool.Name.ToLowerInvariant(), Player.Position);
            s.Touched = true;
            if (gone || DoorRules.IsBroken(s, def))
            {
                Practise(SkillIds.Locks, 3f);
                if (gone)
                {
                    SetOffAlarm(s, def);
                    return OpResult.Success("The door is down.");
                }
                bool open = s.DoorOpen;
                OpResult through = BrokenIn(s, def, "The door hangs in splinters: the way is open.");
                s.DoorOpen = open;
                return through;
            }
            if (boarded)
            {
                if (planks != PlankRules.Count(s)) Events.Publish(new DoorBoarded(s.Id, PlankRules.Count(s)));
                return OpResult.Success(PlankRules.Boarded(s) ? $"Still {PlankRules.Describe(s)}." : "The last plank breaks away.");
            }
            return OpResult.Success($"Splinters fly. The door holds ({s.Health / def.MaxHealth * 100f:0}%).");
        }

        private OpResult BrokenIn(Structure s, BuildingDefinition def, string message)
        {
            BreakInRules.Force(s);
            Did(Deeds.BreakIn);
            World.MarkChanged();
            Events.Publish(new DoorForced(s.Id));
            SetOffAlarm(s, def);
            return OpResult.Success(message);
        }

        // ------------------------------------------------------------------ alarms

        /// <summary>Breaking through a door sets off the alarm of its building or flat, if it has one that still works.</summary>
        private void SetOffAlarm(Structure door, BuildingDefinition def)
        {
            if (door.PlayerBuilt) return;
            bool entrance = def.Id == "door_entrance";
            Vec3 panel = PanelSpot(door, def, entrance, out float yaw);
            RaiseAlarm(AlarmRules.KeyFor(door.SeedKey, entrance), AlarmRules.IsShop(BuildingAround(door)?.Plan, entrance), door.Position, panel, yaw);
        }

        private void RaiseAlarm(string key, bool shop, Vec3 at, Vec3 panel, float yaw)
        {
            if (key.Length == 0 || AlarmRules.BatteriesFlat(World) || World.SpentAlarms.Contains(key) || !AlarmRules.Armed(World.Seed, key, shop)) return;
            World.SpentAlarms.Add(key);
            World.Alarms.Add(new BuildingAlarm { Key = key, Until = Now + AlarmRules.RingSeconds, NextRing = Now, Position = panel, Yaw = yaw });
            World.MarkChanged();
            Events.Publish(new AlarmRinging(key, at));
            Events.Publish(new Notification("A burglar alarm goes off! Silence it at its panel by the door, or be gone before they come.", Severity.Danger));
        }

        /// <summary>The building a door is part of (its frame stands in the wall, so the rooms on both sides are asked).</summary>
        private PlacedPlan BuildingAround(Structure door)
        {
            foreach (float z in new[] { 0.8f, -0.8f })
                if (World.Layout.RoomAt(door.Position + WorldGenerator.Rotate(new Vec3(0f, 0.3f, z), door.Yaw), out PlacedPlan at) != null) return at;
            return null;
        }

        /// <summary>
        /// Where an alarm hangs: on the wall inside, beside the door at eye height if the room is wide enough there, else over the
        /// door. Inside is the building for a street door, and the far side from the survivor for one within.
        /// </summary>
        private Vec3 PanelSpot(Structure door, BuildingDefinition def, bool entrance, out float yaw)
        {
            Vec3 At(float x, float y, float z) => door.Position + WorldGenerator.Rotate(new Vec3(x, y, z), door.Yaw);
            WorldLayout layout = World.Layout;
            float side = WorldGenerator.Rotate(Player.Position - door.Position, -door.Yaw).Z >= 0f ? -1f : 1f;
            if (entrance)
                foreach (float s in new[] { side, -side })
                    if (layout.RoomAt(At(0f, 0.3f, s * 0.8f), out _) != null)
                    {
                        side = s;
                        break;
                    }
            yaw = side > 0f ? door.Yaw : door.Yaw + 180f;
            PlanRoom room = layout.RoomAt(At(0f, 0.3f, side * 0.8f), out _);
            float out_ = side * (entrance ? 0.2f : 0.14f), beside = def.SizeX * 0.5f + 0.35f;
            foreach (float x in new[] { beside, -beside })
                if (room != null && layout.RoomAt(At(x + Math.Sign(x) * 0.2f, 0.3f, side * 0.5f), out _) == room) return At(x, 1.5f, out_);
            return At(0f, def.SizeY + 0.22f, out_);
        }

        /// <summary>The ringing alarm with this key, or null.</summary>
        public BuildingAlarm AlarmAt(string key)
        {
            foreach (BuildingAlarm a in World.Alarms)
                if (a.Key == key) return a;
            return null;
        }

        /// <summary>Silences a ringing alarm at its panel: quietly with a screwdriver, or by beating it off the wall.</summary>
        public OpResult SilenceAlarm(string key, double dt)
        {
            OpResult r = CanWork();
            if (!r.Ok) return r;
            BuildingAlarm alarm = AlarmAt(key);
            if (alarm == null) return OpResult.Fail("missing", "It has stopped ringing.");
            if (Vec3.Distance(alarm.Position, Player.Position) > InteractRange + 0.6f) return OpResult.Fail("too_far", "Move closer to the panel.");
            ToolRef tool = CarriedTool(AlarmRules.ScrewAction);
            bool quiet = tool.Found;
            if (!quiet) tool = CarriedTool(AlarmRules.SmashActions);
            if (!tool.Found) return OpResult.Fail("tool_required", "Its cover is screwed down. You need a screwdriver, or something heavy to beat it off the wall.");
            float seconds = quiet ? AlarmRules.ScrewSeconds * (1f - Math.Max(0f, Math.Min(0.5f, Bonus(Mod.LockChance)))) : AlarmRules.SmashSeconds;
            if (!KeepAt("alarm:" + key, dt, seconds, out _)) return OpResult.Success();
            if (!quiet) EmitNoise(alarm.Position, AlarmRules.SmashNoise, "an alarm smashed");
            ToolActions.Wear(tool);
            World.Alarms.Remove(alarm);
            World.MarkChanged();
            Practise(SkillIds.Locks, 4f);
            return OpResult.Success(quiet ? "You cut the alarm's battery lead. Quiet again." : "You beat the alarm off the wall. Quiet again.");
        }
    }
}
