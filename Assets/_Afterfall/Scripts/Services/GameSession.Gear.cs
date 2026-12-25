using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Weather;
using Afterfall.Domain.Progress;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    /// <summary>A shot was fired: where it was heard from, how far, and what it did.</summary>
    public sealed class ShotFired : IGameEvent
    {
        public ShotFired(string weaponId, Vec3 position, float noiseRadius, int hits, int kills)
        {
            WeaponId = weaponId;
            Position = position;
            NoiseRadius = noiseRadius;
            Hits = hits;
            Kills = kills;
        }

        public string WeaponId { get; }
        public Vec3 Position { get; }
        public float NoiseRadius { get; }
        public int Hits { get; }
        public int Kills { get; }
        public override string ToString() => $"ShotFired {WeaponId} heard {NoiseRadius:0} m, hits {Hits}, kills {Kills}";
    }

    /// <summary>
    /// The survivor's gear: firearms (fire, reload, unload, magazines, accessories), hand-held lights and lighting
    /// fires. The rules live in <see cref="FirearmRules"/>, <see cref="LightRules"/> and <see cref="FireStartRules"/>;
    /// these commands add the survivor's state (alive, busy), the world (the infected, noise, weather, fires) and range.
    /// </summary>
    public sealed partial class GameSession
    {
        /// <summary>How close the survivor must be to a campfire to light it.</summary>
        public const float LightFireRange = 3.2f;

        /// <summary>Seconds lighting a fire keeps the survivor busy.</summary>
        public const float LightFireSeconds = 1.6f;

        /// <summary>The firearm held in the selected hotbar slot, or null.</summary>
        public ItemDefinition HeldFirearm => EquippedItem?.Firearm != null ? EquippedItem : null;

        /// <summary>True when the held firearm has a round to fire or a jam to clear: the trigger shoots instead of swinging it.</summary>
        public bool HeldFirearmLoaded
        {
            get
            {
                ItemStack st = Player.EquippedStack;
                return HeldFirearm != null && (FirearmRules.Rounds(st) > 0 || FirearmRules.IsJammed(st));
            }
        }

        /// <summary>The held firearm's statistics with its accessories (only valid while <see cref="HeldFirearm"/> is set).</summary>
        public ShotStats HeldShotStats => HeldFirearm != null ? FirearmRules.Stats(HeldFirearm, Player.EquippedStack, Content.Items) : default;

        /// <summary>Whether a shot can start now (checked before the body raises the weapon; the shot itself is <see cref="Fire"/>).</summary>
        public bool CanFire(out string reason)
        {
            reason = "";
            if (Player.Vitals.IsDead) reason = DeadReason;
            else if (HeldFirearm == null) reason = "You are not holding a firearm.";
            else if (Player.InVehicle) reason = "Not from inside a vehicle.";
            return reason.Length == 0;
        }

        /// <summary>
        /// Fires the held firearm. The presentation finds who is in the line of fire (nearest first); the domain uses a
        /// round, may jam, is heard <see cref="ShotStats.Noise"/> metres away, and hits up to
        /// <see cref="ShotStats.Pellets"/> of them by distance and accuracy.
        /// </summary>
        public OpResult Fire(IReadOnlyList<EntityId> targets)
        {
            if (!CanFire(out string why)) return OpResult.Fail("cannot_fire", why);
            if (Now < Player.NextActionTime) return OpResult.Fail("busy", "");
            ItemDefinition gun = HeldFirearm;
            int slot = Player.SelectedHotbar;
            ShotStats stats = FirearmRules.Stats(gun, Player.Inventory.GetSlot(slot), Content.Items);
            ShotOutcome outcome = FirearmRules.Shoot(Player.Inventory, slot, Content.Items, Rng);
            if (outcome == ShotOutcome.Empty)
            {
                Player.NextActionTime = Now + 0.3;
                return OpResult.Fail("empty", $"Click. The {gun.Name} is empty: reload (R).");
            }
            if (outcome == ShotOutcome.Jammed)
            {
                Player.NextActionTime = Now + 0.4;
                return OpResult.Fail("jammed", $"The {gun.Name} jams: clear it (R).");
            }
            if (outcome != ShotOutcome.Fired) return OpResult.Fail("not_firearm", "That is not a firearm.");
            Player.NextActionTime = Now + stats.Cooldown;
            // Shooting puts a book down, and everything around hears it.
            if (Player.Reading != null) ReadingRules.Stop(Player);
            EmitNoise(Player.Position, stats.Noise, "gunshot");
            int hits = 0, kills = 0, tried = 0;
            if (targets != null)
            {
                foreach (EntityId id in targets)
                {
                    if (tried >= stats.Pellets) break;
                    if (!World.Zombies.TryGetValue(id, out ZombieState z) || z.IsDead) continue;
                    float d = Vec3.Distance(z.Position, Player.Position);
                    if (d > stats.Range * FirearmRules.MaxRangeFactor) continue;
                    tried++;
                    if (!Rng.Chance(FirearmRules.HitChance(stats, d))) continue;
                    hits++;
                    if (Zombies.Damage(id, FirearmRules.DamageAt(stats, d), Player.Position)) kills++;
                }
            }
            Events.Publish(new ShotFired(gun.Id, Player.Position, stats.Noise, hits, kills));
            int left = FirearmRules.Rounds(Player.Inventory.GetSlot(slot));
            string tail = left == 0 ? " Empty." : "";
            return OpResult.Success((kills > 0 ? "Killed!" : hits > 0 ? "Hit." : "Missed.") + tail);
        }

        /// <summary>Reloads a firearm (the held one when <paramref name="slot"/> is -1): clears a jam, changes or tops up the magazine, or loads rounds.</summary>
        public OpResult Reload(int slot = -1)
        {
            if (Player.Vitals.IsDead) return OpResult.Fail("dead", DeadReason);
            if (Now < Player.NextActionTime) return OpResult.Fail("busy", "");
            if (slot < 0) slot = Player.SelectedHotbar;
            ItemStack st = Player.Inventory.GetSlot(slot);
            ItemDefinition def = st.IsEmpty ? null : Content.Items.Get(st.ItemId);
            OpResult r = def?.Magazine != null ? FirearmRules.LoadMagazine(Player.Inventory, slot, Content.Items) : FirearmRules.Reload(Player.Inventory, slot, Content.Items);
            if (r.Ok && def?.Firearm != null) Player.NextActionTime = Now + FirearmRules.Stats(def, Player.Inventory.GetSlot(slot), Content.Items).ReloadSeconds * 0.5;
            return r;
        }

        /// <summary>Whether <see cref="Reload"/> would do something now (and why not), without changing anything.</summary>
        public OpResult CanReload(int slot = -1)
        {
            if (Player.Vitals.IsDead) return OpResult.Fail("dead", DeadReason);
            if (slot < 0) slot = Player.SelectedHotbar;
            ItemStack st = Player.Inventory.GetSlot(slot);
            ItemDefinition def = st.IsEmpty ? null : Content.Items.Get(st.ItemId);
            if (def?.Magazine != null)
            {
                if (FirearmRules.Rounds(st) >= def.Magazine.Capacity) return OpResult.Fail("full", $"The {def.Name} is full.");
                return Player.Inventory.Available(def.Magazine.Ammo) > 0 ? OpResult.Success("") : OpResult.Fail("no_ammo", $"No {Content.Items.NameOf(def.Magazine.Ammo)} to load.");
            }
            return FirearmRules.Reload(Player.Inventory, slot, Content.Items, true);
        }

        /// <summary>Takes the magazine or the rounds out of a firearm, or the rounds out of a magazine.</summary>
        public OpResult Unload(int slot)
        {
            if (Player.Vitals.IsDead) return OpResult.Fail("dead", DeadReason);
            return FirearmRules.Unload(Player.Inventory, slot, Content.Items);
        }

        /// <summary>Fits the accessory in <paramref name="partSlot"/> to the firearm in <paramref name="gunSlot"/>.</summary>
        public OpResult Attach(int gunSlot, int partSlot)
        {
            if (Player.Vitals.IsDead) return OpResult.Fail("dead", DeadReason);
            return FirearmRules.Attach(Player.Inventory, gunSlot, partSlot, Content.Items);
        }

        /// <summary>Takes an accessory off a firearm.</summary>
        public OpResult Detach(int gunSlot, int index)
        {
            if (Player.Vitals.IsDead) return OpResult.Fail("dead", DeadReason);
            return FirearmRules.Detach(Player.Inventory, gunSlot, index, Content.Items);
        }

        // ------------------------------------------------------------------ lights

        /// <summary>Metres the survivor's carried light reaches (0 in the dark): the infected see a lit survivor at night as by day.</summary>
        public float LightRadius => Player == null || Player.Vitals.IsDead ? 0f : LightRules.Radius(Player.Inventory, Content.Items, Player.SelectedHotbar);

        /// <summary>The slot of the light that gives <see cref="LightRadius"/>, -1 when none is on.</summary>
        public int LightSlot => Player == null ? -1 : LightRules.Brightest(Player.Inventory, Content.Items, Player.SelectedHotbar);

        /// <summary>Switches a light on or off; a flame light is lit with a flame the survivor carries.</summary>
        public OpResult ToggleLight(int slot)
        {
            if (Player.Vitals.IsDead) return OpResult.Fail("dead", DeadReason);
            return LightRules.Toggle(Player.Inventory, slot, Content.Items, Rng, ExposedRain());
        }

        /// <summary>
        /// The light key: switches off the light that is on, or switches on the held light, else the first light in the
        /// hotbar, then in the backpack.
        /// </summary>
        public OpResult ToggleCarriedLight()
        {
            if (Player.Vitals.IsDead) return OpResult.Fail("dead", DeadReason);
            Inventory inv = Player.Inventory;
            int on = -1, first = -1;
            for (int i = 0; i < inv.SlotCount; i++)
            {
                ItemStack st = inv.GetSlot(i);
                if (st.IsEmpty || !Content.Items.TryGet(st.ItemId, out ItemDefinition d) || d.Light == null) continue;
                if (LightRules.IsOn(st) && on < 0) on = i;
                if (first < 0 || i == Player.SelectedHotbar) first = i;
            }
            if (on >= 0) return ToggleLight(on);
            if (first < 0) return OpResult.Fail("no_light", "You carry no light.");
            return ToggleLight(first);
        }

        /// <summary>Refills a light or a fire starter with its refill item.</summary>
        public OpResult Refill(int slot)
        {
            if (Player.Vitals.IsDead) return OpResult.Fail("dead", DeadReason);
            return LightRules.Refill(Player.Inventory, slot, Content.Items);
        }

        /// <summary>Rain on the survivor: 0 under a roof.</summary>
        private float ExposedRain() => Player.Sheltered ? 0f : WeatherNow.Rain;

        // ------------------------------------------------------------------ fire

        /// <summary>The nearest campfire within reach that is put out, or null.</summary>
        public Structure UnlitFireNear(Vec3 p)
        {
            Structure best = null;
            float bestD = float.MaxValue;
            foreach (Structure s in World.StructuresNear(p, LightFireRange + 3f))
            {
                if (s.Heater == null || !s.IsComplete || (s.Enabled && s.Heater.Lit)) continue;
                float d = Vec3.DistanceXZ(s.Position, p) - FootprintRadius(s);
                if (d <= LightFireRange && d < bestD)
                {
                    best = s;
                    bestD = d;
                }
            }
            return best;
        }

        /// <summary>
        /// Lights a campfire that has fuel, with a flame from <paramref name="starterSlot"/> (or the best one carried:
        /// matches, a lighter, a burning torch). Rain on an open fire can put the flame out; each try uses a match.
        /// </summary>
        public OpResult LightFire(EntityId structureId, int starterSlot = -1)
        {
            if (Player.Vitals.IsDead) return OpResult.Fail("dead", DeadReason);
            if (!World.Structures.TryGetValue(structureId, out Structure s) || s.Heater == null) return OpResult.Fail("missing", "There is no fire to light.");
            if (!s.IsComplete) return OpResult.Fail("unfinished", "Finish building it first.");
            if (Vec3.DistanceXZ(s.Position, Player.Position) > LightFireRange + FootprintRadius(s)) return OpResult.Fail("too_far", "Move closer to light it.");
            if (Now < Player.NextActionTime) return OpResult.Fail("busy", "");
            if (s.Enabled && s.Heater.Lit) return OpResult.Fail("lit", "It is already burning.");
            HeaterSpec spec = Content.Building(s.DefId)?.Heater;
            if (spec == null || Heaters.FuelSecondsLeft(s.Heater, spec) <= 0f) return OpResult.Fail("no_fuel", "Add logs or charcoal first, then light it.");
            int flame = FireStartRules.FindFlame(Player.Inventory, Content.Items, starterSlot);
            if (flame < 0) return OpResult.Fail("no_flame", "You need matches, a lighter or another flame to light it.");
            string with = Content.Items.NameOf(Player.Inventory.GetSlot(flame).ItemId);
            float wet = Climate.IsExposed(World, Content, s) ? WeatherNow.Rain : 0f;
            Player.NextActionTime = Now + LightFireSeconds;
            if (!FireStartRules.Strike(Player.Inventory, flame, Content.Items, Rng, wet, out string failed)) return OpResult.Fail("did_not_catch", failed);
            s.Enabled = true;
            s.Heater.Status = "Catching — it will burn in a moment";
            Did(Deeds.Fire);
            // A brazier or a stove set down from the backpack is named for itself.
            string name = !string.IsNullOrEmpty(s.SourceItem) ? Content.Items.NameOf(s.SourceItem) : Content.Building(s.DefId)?.Name ?? "fire";
            Events.Publish(new Notification($"You light the {name.ToLowerInvariant()} with the {with}.", Severity.Success));
            return OpResult.Success($"You light the {name.ToLowerInvariant()} with the {with}.");
        }
    }
}
