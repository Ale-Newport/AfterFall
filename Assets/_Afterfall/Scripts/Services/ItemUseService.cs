using System;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Progress;
using Afterfall.Domain.Survival;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    /// <summary>
    /// The survivor's commands on the items they carry: eating food, drinking from vessels, filling them at water,
    /// pouring between them, and boiling or cooking at a lit fire. Every command checks distance and state and
    /// explains a refusal (<see cref="OpResult"/>); the rules themselves live in <see cref="FoodRules"/> and
    /// <see cref="FluidRules"/>.
    /// </summary>
    public sealed class ItemUseService
    {
        /// <summary>How close a lit campfire or stove must be to cook or boil on it.</summary>
        public const float FireRange = 3.5f;

        /// <summary>How close to open water filling works (the same reach as drinking from a lake).</summary>
        public const float WaterReach = 2.5f;

        /// <summary>Longest the survivor is kept busy by one cooking action, in seconds.</summary>
        public const float MaxCookSeconds = 8f;

        private readonly GameSession _s;

        public ItemUseService(GameSession session)
        {
            _s = session;
        }

        private Inventory Inv => _s.Player.Inventory;

        public OpResult Eat(int slot)
        {
            if (!Ready(out OpResult fail)) return fail;
            float before = _s.Player.Vitals.Sickness;
            ItemStack meal = slot >= 0 && slot < Inv.SlotCount ? Inv.GetSlot(slot) : ItemStack.Empty;
            OpResult r = FoodRules.Eat(Inv, slot, _s.Player.Vitals, ItemClock.Now, _s.Rng, _s.ToolSources(), _s.Modifier(Mod.SicknessChance));
            if (r.Ok)
            {
                _s.SavourCooking(meal);
                _s.Did(Deeds.Eat);
            }
            return Report(r, before);
        }

        public OpResult Drink(int slot)
        {
            if (!Ready(out OpResult fail)) return fail;
            float before = _s.Player.Vitals.Sickness;
            string fluid = slot >= 0 && slot < Inv.SlotCount ? FluidRules.FluidOf(Inv.GetSlot(slot)) : null;
            OpResult r = FluidRules.Drink(Inv, slot, _s.Player.Vitals, _s.Content.Fluids, _s.Rng, out int drunk, _s.Modifier(Mod.SicknessChance));
            if (r.Ok)
            {
                _s.FeelDrink(fluid, drunk);
                _s.Did(Deeds.Drink);
            }
            return Report(r, before);
        }

        /// <summary>Fills the vessel in <paramref name="slot"/> at open water (untreated until boiled).</summary>
        public OpResult Fill(int slot)
        {
            if (!Ready(out OpResult fail)) return fail;
            if (!_s.WaterInReach(_s.Player.Position, out _, out bool sea)) return OpResult.Fail("no_water", "Move closer to the water's edge to fill it.");
            if (sea) return OpResult.Fail("salt", "Sea water is no use: it is too salty, and boiling does not change that.");
            FluidDefinition fluid = _s.Content.Fluid("water_untreated");
            if (fluid == null) return OpResult.Fail("no_water", "No water here.");
            return Report(FluidRules.Fill(Inv, slot, fluid, _s.Content.Fluids));
        }

        public OpResult Pour(int fromSlot, int toSlot, int ml = 0)
        {
            if (!Ready(out OpResult fail)) return fail;
            return Report(FluidRules.Pour(Inv, fromSlot, Inv, toSlot, ml, _s.Content.Fluids, out _));
        }

        public OpResult Empty(int slot)
        {
            if (!Ready(out OpResult fail)) return fail;
            return Report(FluidRules.Empty(Inv, slot, out _));
        }

        /// <summary>Drops water purification tablets into the first vessel of untreated water carried.</summary>
        public OpResult Purify(int slot)
        {
            if (!Ready(out OpResult fail)) return fail;
            OpResult r = PurifyRules.Purify(Inv, slot, _s.Content.Items, _s.Content.Fluids);
            if (r.Ok) Busy(1.5f);
            return Report(r);
        }

        /// <summary>Boils what a heatproof vessel holds at a lit fire nearby.</summary>
        public OpResult Boil(int slot)
        {
            if (!Ready(out OpResult fail)) return fail;
            if (LitFireNear(_s.Player.Position) == null) return OpResult.Fail("no_fire", "You need a lit campfire, a stove or a microwave with power close by.");
            OpResult r = FluidRules.Boil(Inv, slot, _s.Content.Fluids);
            if (r.Ok) Busy(4f);
            return Report(r);
        }

        /// <summary>Cooks the raw food stack in <paramref name="slot"/> at a lit fire nearby.</summary>
        public OpResult Cook(int slot)
        {
            if (!Ready(out OpResult fail)) return fail;
            if (LitFireNear(_s.Player.Position) == null) return OpResult.Fail("no_fire", "You need a lit campfire, a stove or a microwave with power close by.");
            ItemStack st = slot >= 0 && slot < Inv.SlotCount ? Inv.GetSlot(slot) : ItemStack.Empty;
            ItemDefinition def = st.IsEmpty ? null : _s.Content.Items.Get(st.ItemId);
            OpResult r = FoodRules.Cook(Inv, slot);
            if (r.Ok)
            {
                double gameMinutes = FoodRules.CookMinutes(def, st.Quantity);
                Busy((float)Math.Min(MaxCookSeconds, gameMinutes / 60.0 * _s.World.Clock.SecondsPerGameHour) / Math.Max(0.1f, _s.ModifierFor(Mod.CraftSpeed, SkillIds.Cooking)));
                _s.Practise(SkillIds.Cooking, 4f);
            }
            return Report(r);
        }

        /// <summary>
        /// Whether something gives cooking heat now: a burning fire or stove, an electric cooker with power, or a gas stove
        /// left in a building (what counts as a "campfire" for the recipes).
        /// </summary>
        public bool IsHot(Structure s)
        {
            if (!s.IsComplete) return false;
            if (s.Heater != null) return s.Heater.Lit;
            BuildingDefinition def = _s.Content.Building(s.DefId);
            if (def == null || def.CraftingStation != "campfire" || def.IsBroken(s.Health)) return false;
            return def.Cooker == null || (s.Power != null && s.Power.Powered);
        }

        /// <summary>The nearest source of cooking heat (<see cref="IsHot"/>) within <see cref="FireRange"/>, or null.</summary>
        public Structure LitFireNear(Vec3 p)
        {
            Structure best = null;
            float bestD = float.MaxValue;
            foreach (Structure s in _s.World.StructuresNear(p, FireRange + 2f))
            {
                if (!IsHot(s)) continue;
                float d = Vec3.DistanceXZ(s.Position, p);
                if (d <= FireRange && d < bestD)
                {
                    best = s;
                    bestD = d;
                }
            }
            return best;
        }

        public bool NearWater(Vec3 p)
        {
            if (_s.World.Layout == null) return false;
            for (int i = 0; i < 8; i++)
            {
                double a = i * Math.PI / 4;
                if (_s.World.Layout.IsWater(p.X + (float)Math.Cos(a) * WaterReach, p.Z + (float)Math.Sin(a) * WaterReach)) return true;
            }
            return false;
        }

        private bool Ready(out OpResult fail)
        {
            fail = default;
            if (_s.Player.Vitals.IsDead)
            {
                fail = OpResult.Fail("dead", "You are dead.");
                return false;
            }
            if (_s.Now < _s.Player.NextActionTime)
            {
                fail = OpResult.Fail("busy", "");
                return false;
            }
            return true;
        }

        private void Busy(float seconds) => _s.Player.NextActionTime = _s.Now + Math.Max(0f, seconds);

        /// <summary>The caller shows the result; food poisoning is also announced, since it lasts.</summary>
        private OpResult Report(OpResult r, float sicknessBefore = float.MaxValue)
        {
            if (r.Ok && _s.Player.Vitals.Sickness > sicknessBefore)
                _s.Events.Publish(new Notification("You feel sick. Rest, eat well and keep drinking clean water.", Severity.Warning));
            return r;
        }
    }
}
