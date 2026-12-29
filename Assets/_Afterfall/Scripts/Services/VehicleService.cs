using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Power;
using Afterfall.Domain.Survival;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    /// <summary>Options for a vehicle spawned from the creative panel.</summary>
    public sealed class VehicleSpawnOptions
    {
        public int Paint;
        public float FuelFraction = 1f;
        public float Condition = 100f;
        public bool Locked;
        public bool GiveKey = true;
    }

    /// <summary>
    /// Player commands for vehicles and the physical facts the presentation reports (where a moving
    /// vehicle is, how far it went, crashes). Fuel, condition, locks and keys follow
    /// <see cref="VehicleRules"/>; running engines are heard by the infected (<see cref="VehicleSystem"/>).
    /// </summary>
    public sealed partial class VehicleService
    {
        public const float EnterRange = 3.2f;
        public const float SmashNoise = 22f;
        public const float HornNoise = 32f;

        private readonly GameSession _s;
        private double _lastHitWarning = -1e9;

        public VehicleService(GameSession session)
        {
            _s = session;
        }

        private WorldState World => _s.World;
        private PlayerState Player => _s.Player;

        public VehicleState Get(EntityId id) => World.Vehicles.TryGetValue(id, out VehicleState v) ? v : null;
        public VehicleDefinition Def(VehicleState v) => v != null ? _s.Content.Vehicle(v.DefId) : null;

        /// <summary>The vehicle the survivor is driving, or null.</summary>
        public VehicleState Current => Player.InVehicle ? Get(Player.VehicleId) : null;

        /// <summary>Speed of the driven vehicle last reported by the physics (m/s).</summary>
        public float CurrentSpeed { get; private set; }

        private bool InReach(VehicleState v, VehicleDefinition def) =>
            Vec3.DistanceXZ(v.Position, Player.Position) <= EnterRange + Math.Max(def.SizeX, def.SizeZ) * 0.5f;

        private OpResult Check(EntityId id, out VehicleState v, out VehicleDefinition def, bool needReach = true)
        {
            v = Get(id);
            def = Def(v);
            if (Player.Vitals.IsDead) return OpResult.Fail("dead", "You are dead.");
            if (v == null || def == null) return OpResult.Fail("missing", "There is no vehicle there.");
            if (needReach && Player.VehicleId != id && !InReach(v, def)) return OpResult.Fail("too_far", "Move closer to it.");
            return OpResult.Success();
        }

        // ------------------------------------------------------------ getting in and out

        /// <summary>Why the survivor cannot get in right now ("" if they can): checked before the climb-in starts.</summary>
        public string EnterProblem(EntityId id)
        {
            OpResult r = Check(id, out VehicleState v, out VehicleDefinition def);
            if (!r.Ok) return r.Message;
            if (Player.InVehicle) return "You are already in a vehicle.";
            if (v.TowedBy.IsValid) return "It is on a tow chain: unhitch it first.";
            if (v.Locked && !VehicleRules.HasKey(Player.Inventory, v)) return $"Locked. It needs the key to {VehicleRules.Name(v, def)}, or a smashed window.";
            return "";
        }

        public const float HailRange = 18f;

        public OpResult Hail(StreetTraffic.Car car)
        {
            if (!_s.Traffic.Active(car)) return OpResult.Fail("missing", "It has gone.");
            if (Player.InVehicle || Player.Vitals.IsDead) return OpResult.Fail("busy", "You cannot signal a driver now.");
            var d = Player.Position - car.Vehicle.Position;
            if (d.Magnitude > HailRange) return OpResult.Fail("too_far", "Move closer to it.");
            if (!car.CanPullOver())
                return OpResult.Fail("crossing", "Wait until it is clear of the crossing.");
            car.HoldForDriver(_s.Now);
            return OpResult.Success("The driver is stopping. Walk up to it and press E to take the wheel.");
        }

        public OpResult TakeWheel(StreetTraffic.Car car)
        {
            if (!_s.Traffic.Active(car)) return OpResult.Fail("missing", "It has gone.");
            if (Player.InVehicle || Player.Vitals.IsDead) return OpResult.Fail("busy", "You cannot drive now.");
            var source = car.Vehicle;
            var def = Def(source);
            if (def == null || !InReach(source, def) || Math.Abs(source.Position.Y - Player.Position.Y) > 2.5f)
                return OpResult.Fail("too_far", "Move closer to the vehicle.");
            if (_s.Now >= car.HailedUntil || car.Speed > .1f || car.InJunction)
                return OpResult.Fail("moving", "Signal the driver and wait for a safe stop.");
            var vehicle = Create(World, _s.Content, def, source.Position, source.Yaw);
            vehicle.SeedKey = source.SeedKey;
            vehicle.Paint = source.Paint;
            vehicle.KeyInIgnition = true;
            vehicle.EngineOn = true;
            VehicleLoot.Load(World, _s.Content, vehicle, car.LoadTable);
            World.AddVehicle(vehicle);
            var result = Enter(vehicle.Id);
            if (result.Ok) _s.Traffic.Retire(car, vehicle);
            else World.RemoveVehicle(vehicle.Id);
            return result;
        }

        public OpResult Enter(EntityId id)
        {
            OpResult r = Check(id, out VehicleState v, out VehicleDefinition def);
            if (!r.Ok) return r;
            if (Player.InVehicle) return OpResult.Fail("busy", "You are already in a vehicle.");
            if (v.TowedBy.IsValid) return OpResult.Fail("towed", "It is on a tow chain: unhitch it first.");
            r = VehicleRules.Enter(v, def, Player.Inventory);
            if (!r.Ok) return r;
            // Seated, the driver pulls the door shut behind them.
            v.DoorsOpen &= ~1;
            Player.VehicleId = v.Id;
            Player.Position = v.Position;
            CurrentSpeed = 0f;
            return r;
        }

        /// <summary>Gets out (only when nearly stopped); the engine is switched off.</summary>
        public OpResult Exit()
        {
            VehicleState v = Current;
            if (v == null) return OpResult.Fail("not_in", "You are not in a vehicle.");
            if (CurrentSpeed > 3f) return OpResult.Fail("moving", "Stop first.");
            bool wasOn = v.EngineOn;
            v.EngineOn = false;
            Player.VehicleId = EntityId.None;
            CurrentSpeed = 0f;
            string exit = VehicleWords.Exit(Def(v));
            return OpResult.Success(wasOn ? $"You switch the engine off and {exit}." : $"You {exit}.");
        }

        /// <summary>Out of the vehicle at once, whatever its speed (death, teleports, loading problems).</summary>
        public void ForceExit()
        {
            VehicleState v = Current;
            if (v != null) v.EngineOn = false;
            Player.VehicleId = EntityId.None;
            CurrentSpeed = 0f;
        }

        public OpResult SmashWindow(EntityId id)
        {
            OpResult r = Check(id, out VehicleState v, out VehicleDefinition def);
            if (!r.Ok) return r;
            r = VehicleRules.SmashWindow(v, def);
            if (!r.Ok) return r;
            _s.EmitNoise(v.Position, SmashNoise, "breaking glass");
            SetOffAlarm(v);
            // Bare hands through glass: often a shard in the hand. Gloves keep it out.
            bool gloved = WearRules.WornIndex(Player.Worn, _s.Content.Items, EquipSlot.Hands) >= 0;
            if (!gloved && World.SessionRng.Chance(0.5f)) _s.Injure(WoundKind.Shard, "right hand", "The glass leaves");
            return r;
        }

        public OpResult SetLocked(EntityId id, bool locked)
        {
            OpResult r = Check(id, out VehicleState v, out VehicleDefinition def);
            return r.Ok ? VehicleRules.SetLocked(v, def, Player.Inventory, locked) : r;
        }

        // ------------------------------------------------------------ engine

        public OpResult ToggleEngine()
        {
            VehicleState v = Current;
            if (v == null) return OpResult.Fail("not_in", "Get in first.");
            if (v.EngineOn) return VehicleRules.StopEngine(v);
            OpResult r = VehicleRules.StartEngine(v, Def(v), Player.Inventory);
            if (r.Ok) _s.EmitNoise(v.Position, VehicleFitRules.EngineNoise(v, Def(v), _s.Content.Items), "engine");
            return r;
        }

        /// <summary>The hotwiring prompt's question: could the player attempt it now, and how likely is it to work?</summary>
        public bool CanTryHotwire(out string reason, out float chance)
        {
            chance = 0f;
            VehicleState v = Current;
            reason = "";
            if (v == null) return false;
            VehicleDefinition def = Def(v);
            if (v.Hotwired || v.KeyInIgnition || VehicleRules.HasKey(Player.Inventory, v)) return false;
            chance = VehicleRules.HotwireChance(v, def, _s.World.Tech.IsUnlocked("electricity"), _s.Bonus(Mod.HotwireChance));
            if (Player.Inventory.Available(VehicleRules.HotwireTool) <= 0) reason = "needs a screwdriver";
            else if (Player.Inventory.Available(VehicleRules.HotwireWire) <= 0) reason = "needs copper wire";
            return true;
        }

        /// <summary>One hotwiring attempt after the player has worked at it for the vehicle's hotwiring time.</summary>
        public OpResult Hotwire()
        {
            VehicleState v = Current;
            if (v == null) return OpResult.Fail("not_in", "Get in first.");
            VehicleDefinition def = Def(v);
            _s.EmitNoise(v.Position, 8f, "tinkering");
            OpResult r = VehicleRules.Hotwire(v, def, Player.Inventory, World.Tech.IsUnlocked("electricity"), World.SessionRng, out bool loud, _s.Bonus(Mod.HotwireChance));
            if (r.Ok || loud) _s.Practise(SkillIds.Mechanics, r.Ok ? 25f : 6f);
            if (loud) _s.EmitNoise(v.Position, HornNoise, "car horn");
            if (!r.Ok && r.Code == "failed") SetOffAlarm(v);
            return r;
        }

        // ------------------------------------------------------------ service

        /// <summary>
        /// Pours a sealed fuel can into the tank. If the whole can does not fit, what is left goes into a
        /// jerrycan you carry; without one the can stays sealed (fuel is never spilled away).
        /// </summary>
        public OpResult Refuel(EntityId id)
        {
            OpResult r = Check(id, out VehicleState v, out VehicleDefinition def);
            if (!r.Ok) return r;
            Inventory inv = Player.Inventory;
            if (inv.Available(VehicleRules.FuelItem) <= 0) return OpResult.Fail("no_fuel", "You need a fuel can (or pour from a jerrycan at the filler).");
            float capacity = VehicleFitRules.FuelCapacity(v, def, _s.Content.Items);
            float room = capacity - v.Fuel;
            if (room < 1f) return OpResult.Fail("full", "The tank is full.");
            if (!CanGoesIn(inv, room, out int over))
                return OpResult.Fail("overflow", $"The tank only takes {room:0.0} L and a can holds {VehicleRules.LitresPerCan:0} L. Carry a jerrycan with room for the rest, or pour from a jerrycan.");
            if (over <= 0) return VehicleRules.Refuel(v, def, inv);
            float poured = VehicleRules.LitresPerCan - over / (float)FuelRules.Dl;
            inv.TryRemove(VehicleRules.FuelItem, 1);
            v.Fuel += poured;
            // Looked for again: in a worn bag it has moved up into the place of the can.
            FuelRules.ChangeCan(inv, FuelRules.CanWithRoom(inv), over);
            return OpResult.Success($"Poured in {poured:0.0} L ({v.Fuel:0}/{capacity:0} L); the other {over / (float)FuelRules.Dl:0.0} L went into your jerrycan.");
        }

        /// <summary>
        /// Whether a sealed can may be emptied into a tank with so much <paramref name="room"/> (L): what is <paramref name="over"/> (dl)
        /// has to fit into the first jerrycan with room.
        /// </summary>
        private static bool CanGoesIn(Inventory inv, float room, out int over)
        {
            over = (int)Math.Round(VehicleRules.LitresPerCan * FuelRules.Dl) - (int)Math.Floor(room * FuelRules.Dl);
            if (over <= 0) return true;
            int spareSlot = FuelRules.CanWithRoom(inv);
            return spareSlot >= 0 && FuelRules.CanCapacityDl(inv.Catalog) - (int)Math.Round(FuelRules.CanLitres(inv.GetSlot(spareSlot)) * FuelRules.Dl) >= over;
        }

        /// <summary>Why no sealed fuel can goes into the tank now, short enough for a button; "" when one does.</summary>
        public string RefuelProblem(VehicleState v, VehicleDefinition def)
        {
            float room = VehicleFitRules.FuelCapacity(v, def, _s.Content.Items) - v.Fuel;
            if (room < 1f) return "The tank is full";
            if (Player.Inventory.Available(VehicleRules.FuelItem) <= 0) return "No sealed fuel can to pour in";
            return CanGoesIn(Player.Inventory, room, out _) ? ""
                : $"Room for {room:0.0} L, and a can holds {VehicleRules.LitresPerCan:0} L: carry a jerrycan for the rest";
        }

        /// <summary>What it takes to hitch the vehicle behind another, short enough for a button; "" when it can be tried now.</summary>
        public string HitchProblem(VehicleState v, VehicleDefinition def) =>
            TowerFor(v, def) == null ? $"To tow it, park a vehicle with its back within {TowRules.HitchReach:0.#} m of this one's front"
            : !ToolActions.Find(TowRules.Action, new[] { Player.Inventory }).Found ? "To tow it, carry a heavy chain, a chain with a hook or a large hook" : "";

        /// <summary>What it takes to pump the tyres now, short enough for a button; "" when it can be done.</summary>
        public string PumpProblem(VehicleState v) => VehicleFitRules.PumpProblem(v, _s.ToolSources());

        /// <summary>What it takes to clip a battery charger on now, short enough for a button; "" when it can be done.</summary>
        public string ChargerProblem(VehicleState v, VehicleDefinition def) => VehicleFitRules.ChargerProblem(v, def, Player.Inventory, PowerNear(v) != null);

        public OpResult Repair(EntityId id, VehicleComponent c)
        {
            OpResult r = Check(id, out VehicleState v, out _);
            if (!r.Ok) return r;
            if (Player.VehicleId == id) return OpResult.Fail("inside", "Get out to work on it.");
            if (v.EngineOn && c == VehicleComponent.Engine) return OpResult.Fail("running", "Switch the engine off first.");
            r = VehicleRules.Repair(v, c, Player.Inventory, _s.HasTool(ToolType.Hammer), Def(v), _s.Modifier(Mod.VehicleRepair));
            // Swapping a battery to and fro is no practice.
            if (r.Ok && c != VehicleComponent.Battery) _s.Practise(SkillIds.Mechanics, 15f);
            if (r.Ok) _s.EmitNoise(v.Position, 9f, "repairs");
            return r;
        }

        // ------------------------------------------------------------ parts

        /// <summary>
        /// Fits the vehicle part in backpack <paramref name="slot"/> from outside, with the tools it names (in the backpack
        /// or storage within reach, worn once each). Noisy work.
        /// </summary>
        public OpResult FitPart(EntityId id, int slot)
        {
            OpResult r = Check(id, out VehicleState v, out VehicleDefinition def);
            if (!r.Ok) return r;
            if (Player.VehicleId == id) return OpResult.Fail("inside", "Get out to work on it.");
            r = VehicleFitRules.Fit(v, def, Player.Inventory, slot, _s.ToolSources());
            if (r.Ok) _s.EmitNoise(v.Position, 9f, "repairs");
            return r;
        }

        /// <summary>Pumps soft tyres back up with a foot pump (never past 60%).</summary>
        public OpResult PumpTyres(EntityId id)
        {
            OpResult r = Check(id, out VehicleState v, out _);
            if (!r.Ok) return r;
            if (Player.VehicleId == id) return OpResult.Fail("inside", "Get out to reach the tires.");
            return VehicleFitRules.Pump(v, _s.ToolSources());
        }

        /// <summary>Switches the fitted light bar's flashing on or off (from the seat or beside it).</summary>
        public OpResult SetLightbar(EntityId id, bool on)
        {
            OpResult r = Check(id, out VehicleState v, out _);
            return r.Ok ? VehicleFitRules.SetLightbar(v, on) : r;
        }

        /// <summary>Clips a battery charger from the backpack to the battery and plugs it into the nearest powered structure within reach.</summary>
        public OpResult ClipCharger(EntityId id)
        {
            OpResult r = Check(id, out VehicleState v, out VehicleDefinition def);
            if (!r.Ok) return r;
            if (Player.VehicleId == id) return OpResult.Fail("inside", "Get out to reach the battery.");
            Structure plug = PowerNear(v);
            string name = plug != null ? (_s.Content.Building(plug.DefId)?.Name ?? "socket").ToLowerInvariant() : "";
            return VehicleFitRules.ClipCharger(v, def, Player.Inventory, plug?.Id ?? EntityId.None, name);
        }

        /// <summary>Unplugs the charger and puts it back in the backpack.</summary>
        public OpResult UnclipCharger(EntityId id)
        {
            OpResult r = Check(id, out VehicleState v, out VehicleDefinition def);
            if (!r.Ok) return r;
            if (Player.VehicleId == id) return OpResult.Fail("inside", "Get out to reach the battery.");
            r = VehicleFitRules.UnclipCharger(v, Player.Inventory);
            if (r.Ok) _s.Power.Unplug(v.Id);
            return r;
        }

        // ------------------------------------------------------------ towing

        /// <summary>The vehicle whose back is nearest this one's front, within a tow chain's reach (null if none).</summary>
        public VehicleState TowerFor(VehicleState v, VehicleDefinition def)
        {
            VehicleState best = null;
            float bestGap = TowRules.HitchReach;
            foreach (VehicleState o in World.Vehicles.Values)
            {
                VehicleDefinition od = Def(o);
                if (o == v || od == null || Vec3.DistanceXZ(o.Position, v.Position) > TowRules.HitchReach + (od.SizeZ + def.SizeZ) * 0.5f) continue;
                float gap = TowRules.Gap(v, def, o, od);
                if (gap > bestGap) continue;
                bestGap = gap;
                best = o;
            }
            return best;
        }

        /// <summary>Hitches the vehicle <paramref name="id"/> behind the one parked with its back to its front, with a tow chain from the backpack.</summary>
        public OpResult Hitch(EntityId id)
        {
            OpResult r = Check(id, out VehicleState v, out VehicleDefinition def);
            if (!r.Ok) return r;
            if (Player.InVehicle) return OpResult.Fail("inside", "Get out to hitch a chain.");
            VehicleState tower = TowerFor(v, def);
            return TowRules.Hitch(v, def, tower, Def(tower), Player.Inventory);
        }

        /// <summary>Unhitches the tow that vehicle <paramref name="id"/> is in (towed or towing); the chain goes back in the backpack.</summary>
        public OpResult Unhitch(EntityId id)
        {
            OpResult r = Check(id, out VehicleState v, out _);
            if (!r.Ok) return r;
            if (Player.InVehicle) return OpResult.Fail("inside", "Get out to reach the chain.");
            VehicleState towed = v.TowedBy.IsValid ? v : Get(v.Towing);
            if (towed == null) return OpResult.Fail("none", "No tow chain is attached.");
            return TowRules.Unhitch(towed, Get(towed.TowedBy), Player.Inventory);
        }

        /// <summary>The most a vehicle does now (km/h): its own top speed, or what the tow behind it leaves of that.</summary>
        public float TopKmh(VehicleState v)
        {
            VehicleDefinition def = Def(v), towed = Def(TowedBehind(v));
            return def == null ? 0f : towed == null ? def.MaxSpeedKmh : Math.Min(def.MaxSpeedKmh, TowRules.MaxKmh(def, towed));
        }

        /// <summary>The vehicle hitched behind <paramref name="v"/>, or null.</summary>
        public VehicleState TowedBehind(VehicleState v) => v != null && v.Towing.IsValid ? Get(v.Towing) : null;

        /// <summary>The nearest complete structure within the charger's reach whose network has power to give (a running generator or stored charge).</summary>
        public Structure PowerNear(VehicleState v)
        {
            Structure best = null;
            float bestDistance = float.MaxValue;
            foreach (Structure st in World.StructuresNear(v.Position, VehicleFitRules.ChargerReach))
            {
                if (st.Power == null || !st.IsComplete) continue;
                PowerNetworkInfo net = _s.Power.NetworkOf(st.Id);
                if (net == null || (net.RunningGenerators == 0 && net.StoredJoules <= 1.0)) continue;
                float d = Vec3.DistanceXZ(st.Position, v.Position);
                if (d > VehicleFitRules.ChargerReach || d >= bestDistance) continue;
                best = st;
                bestDistance = d;
            }
            return best;
        }

        /// <summary>Opens or closes one door (front-left 0, front-right 1, rear-left 2, rear-right 3); its key unlocks a locked one.</summary>
        public OpResult SetDoor(EntityId id, int door, bool open)
        {
            OpResult r = Check(id, out VehicleState v, out VehicleDefinition def);
            if (!r.Ok) return r;
            bool inside = Player.VehicleId == id;
            if (inside && door != 0) return OpResult.Fail("reach", "Reach that door from outside.");
            return VehicleRules.SetDoor(v, def, door, open, Player.Inventory);
        }

        /// <summary>Opens or closes the trunk lid or a pickup's tailgate (from outside).</summary>
        public OpResult SetTrunk(EntityId id, bool open)
        {
            OpResult r = Check(id, out VehicleState v, out VehicleDefinition def);
            if (!r.Ok) return r;
            if (Player.VehicleId == id) return OpResult.Fail("inside", $"Get out to reach the {VehicleWords.Cargo(def)}.");
            return VehicleRules.SetTrunk(v, def, open, Player.Inventory);
        }

        public OpResult SetHood(EntityId id, bool open)
        {
            OpResult r = Check(id, out VehicleState v, out VehicleDefinition def);
            if (!r.Ok) return r;
            if (Player.VehicleId == id) return OpResult.Fail("inside", "Get out to reach the hood.");
            return VehicleRules.SetHood(v, def, open, Player.Inventory);
        }

        public OpResult SetGlovebox(EntityId id, bool open)
        {
            OpResult r = Check(id, out VehicleState v, out VehicleDefinition def);
            return r.Ok ? VehicleRules.SetGlovebox(v, def, open, Player.VehicleId == id) : r;
        }

        /// <summary>Opens or closes all its doors (not while locked).</summary>
        public OpResult SetDoorsOpen(EntityId id, bool open)
        {
            OpResult r = Check(id, out VehicleState v, out VehicleDefinition def);
            if (!r.Ok) return r;
            if (def.Doors == 0) return OpResult.Fail("no_doors", $"{VehicleWords.A(def)} has no doors.");
            if (v.Locked && open) return OpResult.Fail("locked", "It is locked.");
            v.DoorsOpen = open ? (1 << def.Doors) - 1 : 0;
            return OpResult.Success(open ? "Doors open." : "Doors closed.");
        }

        /// <summary>Marks a vehicle as the settlement's (it shows on the map as yours).</summary>
        public OpResult Claim(EntityId id, bool claim)
        {
            OpResult r = Check(id, out VehicleState v, out VehicleDefinition def);
            if (!r.Ok) return r;
            v.Claimed = claim;
            v.Known = true;
            return OpResult.Success(claim ? $"The {VehicleWords.Noun(def)} now belongs to your settlement." : "No longer marked as yours.");
        }

        public void MarkInspected(EntityId id)
        {
            VehicleState v = Get(id);
            if (v != null) v.Known = true;
        }

        // ------------------------------------------------------------ facts from the physics

        /// <summary>
        /// The driven or moving vehicle's transform and travel this frame: fuel burns with distance,
        /// throttle and time; the survivor rides along.
        /// </summary>
        public void ReportDriving(EntityId id, Vec3 position, float yaw, float metres, float throttle, double seconds, float speed, float revs = PlainRevs)
        {
            VehicleState v = Get(id);
            VehicleDefinition def = Def(v);
            if (v == null || def == null) return;
            v.Position = position;
            v.Yaw = yaw;
            bool wasOn = v.EngineOn;
            // Towing, the engine works harder for every metre, and the vehicle behind is pulled after it.
            VehicleState towed = TowedBehind(v);
            VehicleDefinition towedDef = Def(towed);
            VehicleRules.BurnFuel(v, def, metres, throttle, seconds, towedDef != null ? TowRules.FuelFactor(def, towedDef) : 1f);
            if (towedDef != null) TowRules.Follow(towed, towedDef, v, def);
            if (Player.VehicleId == id)
            {
                CurrentSpeed = speed;
                CurrentRevs = revs;
                Player.Position = position;
                Player.Yaw = yaw;
            }
            if (wasOn && !v.EngineOn && v.Fuel <= 0f)
                _s.Events.Publish(new Notification("The engine coughs and dies: the tank is empty. Pour in a fuel can.", Severity.Warning));
        }

        /// <summary>A parked vehicle settled or was pushed: write its resting transform back.</summary>
        public void ReportResting(EntityId id, Vec3 position, float yaw)
        {
            VehicleState v = Get(id);
            if (v == null) return;
            v.Position = position;
            v.Yaw = yaw;
        }

        /// <summary>
        /// A collision at <paramref name="speed"/> m/s (relative): the vehicle is damaged, and so is the driver in a hard crash.
        /// <paramref name="at"/> is where it was hit, in its own frame: it keeps the mark.
        /// </summary>
        public void ReportCrash(EntityId id, float speed, Vec3? at = null)
        {
            VehicleState v = Get(id);
            if (v == null || speed < 4f) return;
            bool running = v.EngineOn;
            VehicleRules.Crash(v, speed, VehicleFitRules.CrashFactor(v, _s.Content.Items) * ImpactRules.CrashShare(Def(v)));
            if (at.HasValue) DentRules.Add(v, Def(v), at.Value, speed);
            HearCrash(v, speed);
            if (Player.VehicleId == id && speed > 14f)
            {
                _s.DamagePlayer((speed - 14f) * 2.5f, "a crash");
                // A hard crash breaks a bone; a lesser one cuts.
                if (speed > 20f) _s.Injure(WoundKind.Fracture, World.SessionRng.Chance(0.5f) ? "left leg" : "right arm", "The crash leaves");
                else if (speed > 16f) _s.Injure(WoundKind.Cut, "forehead", "The crash leaves");
            }
            if (running && !v.EngineOn) _s.Events.Publish(new Notification("The engine dies in the crash.", Severity.Warning));
        }

        /// <summary>The vehicle ran into an infected at <paramref name="speed"/> m/s.</summary>
        public OpResult HitInfected(EntityId vehicleId, EntityId zombieId, float speed)
        {
            VehicleState v = Get(vehicleId);
            if (v == null || !World.Zombies.TryGetValue(zombieId, out ZombieState z) || z.IsDead || speed < 3f) return OpResult.Fail("none", "");
            // Being hit by a ton of steel. One that is thrown flies on its own (the body in the scene): it is not pushed besides.
            bool killed = _s.Zombies.Damage(zombieId, ImpactRules.Harm(speed), v.Position,
                new HitImpact { Kind = HitKind.Blunt, Force = ImpactRules.BlowAt(speed) == BodyBlow.Throw ? 0f : 1.6f, KnockdownChance = 1f, RunOver = true });
            WearFromBody(v, speed);
            return OpResult.Success(killed ? "Run down." : "Hit.");
        }

        /// <summary>
        /// The infected attacking someone in a vehicle hit the vehicle instead while its body holds;
        /// a wrecked body lets them reach the driver.
        /// </summary>
        public bool AbsorbAttack(float damage)
        {
            VehicleState v = Current;
            if (v == null || v.Body <= 0f) return false;
            v.Body = Math.Max(0f, v.Body - damage * ImpactRules.InfectedShare(Def(v)));
            if (_s.Now - _lastHitWarning > 8.0)
            {
                _lastHitWarning = _s.Now;
                _s.Events.Publish(new Notification($"The infected are tearing at the {VehicleWords.Noun(Def(v))} (body {v.Body:0}%)!", Severity.Danger));
            }
            return true;
        }

        // ------------------------------------------------------------ creation

        /// <summary>
        /// Creates a vehicle in the world (seeding and the creative panel). With a <paramref name="key"/> the ids from
        /// <paramref name="keyed"/> on (0 the vehicle, 1 its cargo space, 2 its glovebox) follow from it instead of being counted.
        /// </summary>
        public static VehicleState Create(WorldState world, Afterfall.Domain.Content.ContentDatabase content, VehicleDefinition def, Vec3 position, float yaw, string key = null, int keyed = 0)
        {
            EntityId Id(int part) => key != null && part >= keyed ? IdAllocator.Keyed(key, part) : world.Ids.Allocate();
            var v = new VehicleState { Id = Id(0), DefId = def.Id, Position = position, Yaw = yaw, Fuel = def.FuelCapacity * 0.5f };
            v.Storage = new Inventory(Id(1), content.Items, def.StorageSlots, def.StorageMaxWeight, null, CargoLabel(def));
            if (def.HasGlovebox) v.Glovebox = new Inventory(Id(2), content.Items, def.GloveboxSlots, def.GloveboxMaxWeight, InventoryFilter.Small(def.GloveboxItemWeight), def.Name + " glovebox");
            foreach (KeyValuePair<string, string> part in def.Factory) v.Fitted[part.Key] = part.Value;
            return v;
        }

        public static string CargoLabel(VehicleDefinition def) =>
            def.Name + " " + VehicleWords.Cargo(def);
    }

    /// <summary>Running engines are noise the infected follow; a running engine with nobody reporting it idles its fuel away.</summary>
    public sealed class VehicleSystem : ISimulationSystem
    {
        private readonly GameSession _s;

        public VehicleSystem(GameSession session)
        {
            _s = session;
        }

        public string Name => "Vehicles";

        public void Tick(double dt)
        {
            double hours = dt * 24.0 / _s.World.Clock.DayLengthSeconds;
            foreach (VehicleState v in _s.World.Vehicles.Values)
            {
                if (v.AlarmUntil > 0) _s.Vehicles.RingAlarm(v);
                if (v.LightbarOn)
                {
                    _s.EmitNoise(v.Position, VehicleFitRules.LureRadius, "light bar");
                    if (VehicleFitRules.DrainLightbar(v, hours))
                        _s.Events.Publish(new Notification("A light bar flickers out: the battery is flat.", Severity.Warning));
                }
                if (v.ChargingFrom.IsValid) Charge(v, hours);
                _s.TickCarRadio(v, hours);
                if (!v.EngineOn) continue;
                VehicleDefinition def = _s.Content.Vehicle(v.DefId);
                if (def == null) continue;
                float revs = _s.Player.VehicleId == v.Id ? _s.Vehicles.CurrentRevs : 0f;
                _s.EmitNoise(v.Position, CarAlarmRules.EngineLoudness(VehicleFitRules.EngineNoise(v, def, _s.Content.Items), revs), "engine");
                // Nobody is driving it (left running): it idles until the tank runs dry.
                if (_s.Player.VehicleId != v.Id) VehicleRules.BurnFuel(v, def, 0f, 0f, dt);
            }
        }

        /// <summary>
        /// A clipped-on charger draws its watts from the network it is plugged into and fills the battery while the network
        /// carries it; the lead pulls out if the vehicle has moved away, and a full battery stops it.
        /// </summary>
        private void Charge(VehicleState v, double hours)
        {
            if (!_s.World.Structures.TryGetValue(v.ChargingFrom, out Structure plug) || Vec3.DistanceXZ(plug.Position, v.Position) > VehicleFitRules.ChargerReach + 0.5f)
            {
                v.ChargingFrom = EntityId.None;
                _s.Power.Unplug(v.Id);
                _s.Events.Publish(new Notification("The battery charger's lead has pulled out: the vehicle is too far from the power.", Severity.Warning));
                return;
            }
            _s.Power.Plug(v.Id, v.ChargingFrom, VehicleFitRules.ChargerWatts);
            if (!VehicleFitRules.Charge(v, hours, _s.Power.PlugPowered(v.Id))) return;
            _s.Power.Unplug(v.Id);
            _s.Events.Publish(new Notification("A vehicle's battery is fully charged: unclip the charger.", Severity.Info));
        }
    }
}
