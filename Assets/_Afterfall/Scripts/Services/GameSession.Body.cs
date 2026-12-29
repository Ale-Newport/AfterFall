using System;
using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    // What the survivor's body does outside a fight: jumping and falling, drinking from open water, wet and dirty clothes,
    // and needing a toilet.
    public sealed partial class GameSession
    {
        /// <summary>Stamina one jump takes.</summary>
        public const float JumpStamina = 6f;

        /// <summary>The slowest the survivor gets while they can walk at all: enough to limp away, not to outrun anything.</summary>
        public const float SlowestWalk = 0.35f;

        /// <summary>How often clothes get wetter, drier and dirtier (game hours).</summary>
        private const double ClothesStep = 0.25;

        /// <summary>What a whole hour of heavy rain adds to clothes in the open, and what an hour takes away indoors, outdoors in the dry, and by a fire.</summary>
        public const float SoakPerHour = 0.9f, DryIndoorsPerHour = 0.25f, DryOutdoorsPerHour = 0.35f, DryByFirePerHour = 1f;

        // ------------------------------------------------------------------ jumping and falling

        /// <summary>Whether the survivor can jump now, and why not.</summary>
        public OpResult CanJump()
        {
            SurvivalState v = Player.Vitals;
            if (v.IsDead) return OpResult.Fail("dead", DeadReason);
            if (Asleep) return OpResult.Fail("asleep", "You are asleep.");
            foreach (Wound w in v.Wounds)
                if (w.Kind == WoundKind.Fracture && WoundRules.IsLeg(w)) return OpResult.Fail("leg", "You cannot jump on a broken leg.");
            if (v.Stamina < JumpStamina) return OpResult.Fail("exhausted", "Too exhausted to jump.");
            return OpResult.Success();
        }

        /// <summary>Jumps: it takes stamina, more with a heavy load.</summary>
        public OpResult Jump()
        {
            OpResult can = CanJump();
            if (!can.Ok) return can;
            if (World.Settings.IsCreative() && World.Settings.CreativeInvulnerable) return can;
            SurvivalRules.TrySpendStamina(Player.Vitals, Math.Min(Player.Vitals.Stamina, JumpStamina * (1f + 0.5f * Overload)));
            StopResting();
            return can;
        }

        /// <summary>How far over the comfortable weight the survivor carries, 0..1.</summary>
        private float Overload => Math.Max(0f, Math.Min(1f, (CarriedWeight - CarryComfort) / Math.Max(1f, CarryMax - CarryComfort)));

        /// <summary>The survivor landed after dropping <paramref name="metres"/>: a high fall hurts, may break a leg, and is heard.</summary>
        public void Land(float metres)
        {
            if (Player == null || Player.Vitals.IsDead || float.IsNaN(metres)) return;
            if (metres > 1.2f) EmitNoise(Player.Position, Math.Min(16f, 3f + 2f * metres), "footsteps");
            if (World.Settings.IsCreative() && World.Settings.CreativeInvulnerable) return;
            // Deep water breaks a fall.
            Vec3 at = Player.Position;
            if (World.Layout != null && World.Layout.WaterAt(at.X, at.Z, out float level) && level - at.Y > 1f) return;
            float damage = FallRules.Damage(metres, Overload);
            if (damage < 1f) return;
            bool broke = FallRules.BreaksLeg(metres, ConditionRoll("fall"), out string leg);
            Events.Publish(new SurvivorFell(metres, damage, broke));
            if (broke) Injure(WoundKind.Fracture, leg, "The fall leaves");
            else Events.Publish(new Notification(damage < 12f ? "You land hard." : "You land badly and hurt yourself.", Severity.Warning));
            DamagePlayer(damage, "a fall");
        }

        // ------------------------------------------------------------------ open water

        /// <summary>From higher over the water than this nobody reaches it: from a bridge, or the wall of a quay (m).</summary>
        public const float HighestBank = 1.6f;

        /// <summary>The open water within reach: its name, and whether it is the sea. False when there is none.</summary>
        public bool WaterInReach(Vec3 p, out string name, out bool sea)
        {
            name = "";
            sea = false;
            WorldLayout l = World.Layout;
            if (l == null) return false;
            for (int i = 0; i < 8; i++)
            {
                double a = i * Math.PI / 4;
                float x = p.X + (float)Math.Cos(a) * ItemUseService.WaterReach, z = p.Z + (float)Math.Sin(a) * ItemUseService.WaterReach;
                if (!l.WaterAt(x, z, out float level) || p.Y - level > HighestBank) continue;
                // Only the basin has a sea; the valley's water line is its lake.
                bool salt = l.IsChunked && level <= l.SeaLevel + 0.05f;
                if (name.Length > 0 && salt) continue;
                sea = salt;
                name = salt ? "sea" : IsLake(l, x, z) ? "lake" : "river";
                if (!salt) return true;
            }
            return name.Length > 0;
        }

        /// <summary>
        /// The open water the survivor means: within reach, and before them. Whoever turns away from it, or looks into the sky, is
        /// offered none of it.
        /// </summary>
        /// <param name="view">Which way the camera looks (degrees, 0 north).</param>
        /// <param name="pitch">How far up it looks (degrees above the horizon).</param>
        public bool WaterMeant(Vec3 p, float view, float pitch, out string name, out bool sea)
        {
            name = "";
            sea = false;
            if (pitch > ReachRules.LooksUp || !WaterInReach(p, out string found, out bool salt)) return false;
            for (int i = 0; i < 9; i++)
            {
                double a = (view + (i % 2 == 0 ? 1 : -1) * ((i + 1) / 2) * ReachRules.WaterCone / 4f) * Math.PI / 180.0;
                float east = (float)Math.Sin(a), north = (float)Math.Cos(a);
                // Water at the feet is before them too, though the ground rises again behind it.
                if (!World.Layout.WaterAt(p.X + east * ItemUseService.WaterReach, p.Z + north * ItemUseService.WaterReach, out _) &&
                    !World.Layout.WaterAt(p.X + east * ItemUseService.WaterReach * 0.4f, p.Z + north * ItemUseService.WaterReach * 0.4f, out _)) continue;
                name = found;
                sea = salt;
                return true;
            }
            return false;
        }

        private static bool IsLake(WorldLayout l, float x, float z)
        {
            if (!l.IsChunked && l.Lakes.Count == 0) return true;
            foreach (LakeInfo lake in l.Lakes)
            {
                float dx = x - lake.Center.X, dz = z - lake.Center.Z;
                if (dx * dx + dz * dz <= lake.Radius * lake.Radius) return true;
            }
            return !l.IsChunked && l.HeightAt(x, z) < l.WaterLevel + 0.15f;
        }

        /// <summary>Whether the survivor can drink from open water where they are, and why not.</summary>
        public OpResult CanDrinkFromWater() => CanDrinkOpenWater(out _);

        private OpResult CanDrinkOpenWater(out string name)
        {
            name = "";
            if (Player.Vitals.IsDead) return OpResult.Fail("dead", DeadReason);
            if (!WaterInReach(Player.Position, out name, out bool sea)) return OpResult.Fail("no_water", "Move closer to the water's edge.");
            if (sea) return OpResult.Fail("salt", "Sea water is too salty to drink.");
            if (Now < Player.NextActionTime) return OpResult.Fail("busy", "");
            return Player.Vitals.Thirst >= 99f ? OpResult.Fail("not_thirsty", "You are not thirsty.") : OpResult.Success();
        }

        /// <summary>A few mouthfuls of untreated water: as likely to make the survivor ill as from a bottle.</summary>
        private OpResult DrinkOpenWater()
        {
            OpResult can = CanDrinkOpenWater(out string name);
            if (!can.Ok) return can;
            Player.NextActionTime = Now + 1.5;
            Player.Vitals.Thirst = Math.Min(100f, Player.Vitals.Thirst + 20f);
            float risk = (Content.Fluid("water_untreated")?.Sickness ?? 0f) * Modifier(Mod.SicknessChance);
            if (!ConditionRoll("water").Chance(Math.Min(1f, risk))) return OpResult.Success($"You drink from the {name}. Boiled water is safer.");
            FoodRules.Upset(Player.Vitals);
            Events.Publish(new Notification("You feel sick. Rest, eat well and keep drinking clean water.", Severity.Warning));
            return OpResult.Success($"You drink from the {name}. Your stomach turns: it was not safe to drink.");
        }

        // ------------------------------------------------------------------ clothes

        /// <summary>
        /// Clothes get wet in the rain and dry again, faster in the sun and by a fire, in fixed steps of game time; in the basin's
        /// games they also get dirty (never per tick: a change remakes the stack's state).
        /// </summary>
        private void TickClothes(double dt)
        {
            double hour = World.Clock.SecondsPerGameHour * ClothesStep;
            if (Player.Worn == null || Math.Floor(Now / hour) == Math.Floor((Now - dt) / hour)) return;
            WeatherReadout w = WeatherReadout.Of(World);
            bool covered = Player.Sheltered || Player.InVehicle || (UmbrellaRules.Held(Player.Inventory, Content.Items, Player.SelectedHotbar) && UmbrellaRules.Works(w.Storm));
            float dirt = World.Settings.HasDistrictLinks() ? 0.025f * World.Settings.SurvivalDrain * (float)ClothesStep : 0f;
            float soak = covered ? 0f : w.Rain * SoakPerHour * (float)ClothesStep;
            float dry = soak > 0f ? 0f : (_heatC > 3f ? DryByFirePerHour : Player.Sheltered ? DryIndoorsPerHour : DryOutdoorsPerHour) * (float)ClothesStep;
            for (int i = 0; i < Player.Worn.SlotCount; i++)
            {
                ItemStack st = Player.Worn.GetSlot(i);
                if (st.IsEmpty) continue;
                ItemState state = st.State ?? new ItemState();
                float keepsOut = Content.Items.TryGet(st.ItemId, out ItemDefinition def) && def.Wear != null ? Math.Max(0f, Math.Min(1f, def.Wear.Water)) : 0f;
                float wet = Math.Max(0f, Math.Min(1f, state.Wet + soak * (1f - keepsOut) - dry));
                float dirty = Math.Min(1f, state.Dirt + dirt);
                if (Math.Abs(dirty - state.Dirt) > 0.0001f || Math.Abs(wet - state.Wet) > 0.0001f) Player.Worn.SetSlotRaw(i, st.WithState(state.WithDirt(dirty).WithWet(wet)));
            }
        }

        /// <summary>The heat of a fire or heater where the survivor is, from the last climate reading.</summary>
        private float _heatC;

        internal void NoteClimate(in ClimateReading climate) => _heatC = climate.HeatC;

        // ------------------------------------------------------------------ needing a toilet

        /// <summary>Whether this game keeps track of the bladder and hygiene.</summary>
        public bool HasBodilyNeeds => World.Settings.HasDistrictLinks();

        /// <summary>Goes behind a bush: only outdoors, and it leaves the hands dirty.</summary>
        public OpResult RelieveOutdoors()
        {
            SurvivalState v = Player.Vitals;
            if (v.IsDead) return OpResult.Fail("dead", DeadReason);
            if (!HasBodilyNeeds || v.Bladder < 25f) return OpResult.Fail("empty", "No need right now.");
            if (Player.InVehicle) return OpResult.Fail("vehicle", "Get out first.");
            if (Player.Sheltered) return OpResult.Fail("indoors", "Find a toilet, or go outside.");
            if (Now < Player.NextActionTime) return OpResult.Fail("busy", "");
            Player.NextActionTime = Now + 3.0;
            v.Bladder = 0f;
            v.Hygiene = Math.Max(0f, v.Hygiene - 8f);
            return OpResult.Success("Relieved. You could do with a wash.");
        }

        /// <summary>Held too long: the clothes suffer for it.</summary>
        private void HaveAccident()
        {
            SurvivalState v = Player.Vitals;
            v.Bladder = 0f;
            v.Hygiene = Math.Max(0f, v.Hygiene - 45f);
            if (Player.Worn != null)
                for (int i = 0; i < Player.Worn.SlotCount; i++)
                {
                    ItemStack st = Player.Worn.GetSlot(i);
                    if (st.IsEmpty || !Content.Items.TryGet(st.ItemId, out ItemDefinition def) || def.Wear?.Covers == null || (Array.IndexOf(def.Wear.Covers, "legs") < 0 && Array.IndexOf(def.Wear.Covers, "groin") < 0)) continue;
                    ItemState state = st.State ?? new ItemState();
                    Player.Worn.SetSlotRaw(i, st.WithState(state.WithDirt(Math.Min(1f, state.Dirt + 0.6f)).WithWet(Math.Max(state.Wet, 0.4f))));
                }
            Stress(12f);
            Events.Publish(new Notification("You could not hold it any longer. Wash yourself and your clothes.", Severity.Warning));
        }
    }
}
