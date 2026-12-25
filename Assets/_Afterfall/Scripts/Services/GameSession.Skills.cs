using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Crafting;
using Afterfall.Domain.Events;
using Afterfall.Domain.Farming;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    /// <summary>
    /// Skills, traits and occupation in play: what they change (<see cref="Modifier"/>, <see cref="Bonus"/>), and practice
    /// from what the survivor does. A blank character changes nothing, so older saves play as they did.
    /// </summary>
    public sealed partial class GameSession
    {
        private Dictionary<string, float> _traitEffects = new Dictionary<string, float>();
        private Dictionary<string, float> _bookLearning = new Dictionary<string, float>();
        private OccupationDefinition _occupation;
        private float _traitLearning = 1f;

        // The skill in use while a modifier is asked for one kind of work (see SkillRules.OnlyInUse).
        private string _inUse;

        /// <summary>How near (m) an infected that has not noticed the survivor must be for creeping past it to teach anything.</summary>
        public const float CreepRange = 25f;

        partial void CreateSkills() => RefreshCharacter();

        /// <summary>Reads the traits, the occupation and the books read again: at the start, on loading, and when one of them changes.</summary>
        private void RefreshCharacter()
        {
            if (Player == null) return;
            var traits = new List<TraitDefinition>();
            _traitLearning = 1f;
            foreach (string id in Player.Character.Traits)
                if (Content.Traits.TryGetValue(id, out TraitDefinition t))
                {
                    traits.Add(t);
                    _traitLearning *= t.Learning;
                }
            _traitEffects = CharacterRules.Combine(traits);
            _occupation = Content.Occupation(Player.Character.Occupation);
            _bookLearning = Manuals.LearningFrom(Content.Items, World.Tech);
            RefreshCarryLimit();
        }

        /// <summary>
        /// Makes the survivor who the player chose to be: name, occupation (its skills, technologies and things) and traits.
        /// Once, on a new game, before its first tick.
        /// </summary>
        public OpResult BeginAs(SurvivorChoice choice)
        {
            if (choice == null) return OpResult.Fail("nobody", "Choose a survivor first.");
            string problem = CharacterRules.Problem(choice, Content.Occupations, Content.Traits);
            if (problem.Length > 0) return OpResult.Fail("invalid", problem);
            CharacterState c = Player.Character;
            if (c.Occupation.Length > 0 || c.Traits.Count > 0) return OpResult.Fail("begun", "This survivor's life has already begun.");
            c.Name = CharacterRules.CleanName(choice.Name);
            c.Occupation = choice.Occupation ?? "";
            c.Traits.AddRange(choice.Traits);
            OccupationDefinition job = Content.Occupation(c.Occupation);
            if (job != null)
            {
                foreach (KeyValuePair<string, int> kv in job.Skills)
                    if (c.Skills.Level(kv.Key) < kv.Value) c.Skills.Set(kv.Key, SkillRules.PracticeFor(kv.Value));
                foreach (string tech in job.Techs) Tech.Learn(tech);
            }
            // Traits first: a strong back has to be there before the backpack is filled.
            RefreshCharacter();
            if (job != null)
                foreach (ItemAmount a in job.Items)
                    for (int i = 0; i < a.Quantity; i++)
                        if (!Player.Inventory.TryAdd(a.ItemId, 1, -1, NewItems.StateOf(Content.Items.Get(a.ItemId)))) GiveToPlayerOrDrop(new ItemAmount(a.ItemId, 1), "Your things");
            return OpResult.Success();
        }

        /// <summary>
        /// Sets how much the backpack takes from the survivor's strength. Without any strength or trait it is left as the save
        /// holds it.
        /// </summary>
        public void RefreshCarryLimit()
        {
            if (Player?.Inventory == null || (Player.Character.Skills.Level(SkillIds.Strength) == 0 && !_traitEffects.ContainsKey(Mod.CarryMax))) return;
            Player.Inventory.MaxWeight = CarryMax;
        }

        /// <summary>Weight (kg) the survivor carries without slowing down.</summary>
        public float CarryComfort => PlayerState.CarryComfortKg * Modifier(Mod.CarryComfort);

        /// <summary>Most the survivor can carry (kg): strength and traits only, so a bad day never makes the backpack overflow.</summary>
        public float CarryMax
        {
            get
            {
                float factor = 1f;
                SkillModifier(Mod.CarryMax, ref factor);
                return PlayerState.CarryMaxKg * factor;
            }
        }

        /// <summary>What repairing <paramref name="s"/> takes from this survivor's hands.</summary>
        public List<ItemAmount> RepairCostOf(Structure s) => Construction.RepairCost(s, Modifier(Mod.RepairCost));

        // ------------------------------------------------------------------ what skills and traits change

        partial void SkillModifier(string name, ref float factor)
        {
            if (Player == null) return;
            if (_traitEffects.TryGetValue(name, out float trait)) factor *= trait;
            foreach (SkillEffect e in SkillRules.EffectsOn(name))
                if (Counts(e, out int level)) factor *= e.At(level);
        }

        partial void SkillBonus(string name, ref float bonus)
        {
            if (Player == null) return;
            if (_traitEffects.TryGetValue(name, out float trait)) bonus += trait;
            foreach (SkillEffect e in SkillRules.EffectsOn(name))
                if (Counts(e, out int level)) bonus += e.At(level);
        }

        private bool Counts(SkillEffect e, out int level)
        {
            level = Player.Character.Skills.Level(e.Skill);
            if (level == 0) return false;
            if (!SkillRules.OnlyInUse(e)) return true;
            // Crafting is meant when nothing else is said; a swing uses the skill of what is in the hand.
            if (e.Target == Mod.CraftSpeed) return e.Skill == (_inUse ?? SkillIds.Crafting);
            if (e.Target == Mod.ExtraYield) return e.Skill == _inUse;
            return e.Skill == (_inUse ?? MeleeSkill(EquippedItem));
        }

        /// <summary><see cref="Modifier"/> for work done with <paramref name="skill"/> (a stew is Cooking's, a chair Crafting's).</summary>
        public float ModifierFor(string name, string skill)
        {
            string was = _inUse;
            _inUse = skill;
            float factor = Modifier(name);
            _inUse = was;
            return factor;
        }

        /// <summary><see cref="Bonus"/> for work done with <paramref name="skill"/>.</summary>
        public float BonusFor(string name, string skill)
        {
            string was = _inUse;
            _inUse = skill;
            float bonus = Bonus(name);
            _inUse = was;
            return bonus;
        }

        /// <summary>Which of <see cref="SkillIds.Blades"/> and <see cref="SkillIds.Blunt"/> a weapon belongs to; bare hands are blunt.</summary>
        public static string MeleeSkill(ItemDefinition weapon)
        {
            ToolStats t = weapon?.Tool;
            if (t == null) return SkillIds.Blunt;
            if (t.Type == ToolType.Axe || t.Type == ToolType.Knife) return SkillIds.Blades;
            return t.Type == ToolType.Weapon && (t.Can("cut") || t.Can("chop") || t.Can("reap")) ? SkillIds.Blades : SkillIds.Blunt;
        }

        // ------------------------------------------------------------------ practice

        partial void ReadSkill(string skill, ref int level)
        {
            if (Player != null) level = Player.Character.Skills.Level(skill);
        }

        /// <summary>How much faster than usual the survivor learns a skill: the world's setting, their trade, traits and manuals.</summary>
        public float LearningFactor(string skill)
        {
            float factor = Math.Max(0f, World.Settings.XpRate) * _traitLearning;
            if (_occupation != null && _occupation.Skills.ContainsKey(skill)) factor *= CharacterRules.TradeLearning;
            if (_bookLearning.TryGetValue(skill, out float book)) factor *= book;
            return factor;
        }

        /// <summary>The help from manuals alone (1 when none about it was read).</summary>
        public float BookLearning(string skill) => _bookLearning.TryGetValue(skill, out float f) ? f : 1f;

        partial void GainSkill(string skill, float amount)
        {
            if (Player == null || Player.Vitals.IsDead) return;
            SkillBook skills = Player.Character.Skills;
            // A limit someone else has set on the backpack (tests, tools) stays as they set it.
            bool ours = skill == SkillIds.Strength && Math.Abs(Player.Inventory.MaxWeight - CarryMax) < 0.01f;
            if (skills.Gain(skill, amount * LearningFactor(skill)) <= 0) return;
            if (ours) RefreshCarryLimit();
            Events.Publish(new SkillImproved(skill, skills.Level(skill)));
        }

        // Every tick (10 Hz) while alive: what the way of moving trains.
        partial void TickSkills(double dt)
        {
            PlayerActivity a = Player.Activity;
            if (!a.Moving || a.Flying || a.Driving || Player.InVehicle) return;
            if (a.Sprinting) Practise(SkillIds.Fitness, 0.1f * (float)dt);
            if (CarriedWeight > CarryComfort) Practise(SkillIds.Strength, 0.1f * (float)dt);
            // Once a second is enough to look around; the whole second comes from the clock, so a loaded game keeps step.
            if (a.Crouching && Math.Floor(Now) > Math.Floor(Now - dt) && UnnoticedNear(CreepRange)) Practise(SkillIds.Stealth, 0.15f);
        }

        private bool UnnoticedNear(float range)
        {
            foreach (ZombieState z in World.Zombies.Values)
            {
                if (z.Mode == ZombieMode.Dead || z.Mode == ZombieMode.Chase || z.Mode == ZombieMode.Attack) continue;
                if (Math.Abs(z.Position.Y - Player.Position.Y) < 6f && Vec3.DistanceXZ(z.Position, Player.Position) <= range) return true;
            }
            return false;
        }

        /// <summary>A job of the survivor's own queue is done.</summary>
        internal void Crafted(RecipeDefinition r) => Practise(SkillRules.ForRecipe(r.Category), SkillRules.RecipePractice(r.Category, r.Duration));

        /// <summary>A read is finished: it is remembered, may teach a technology, and the first time trains its skill.</summary>
        internal string FinishReading(ItemDefinition read)
        {
            bool first = World.Tech.GetProgress(Afterfall.Domain.Technology.UnlockTrigger.ReadItem, read.Id) == 0;
            string message = ReadingRules.Finish(read, Tech).Message;
            string skill = Manuals.SkillFor(read);
            if (!first || skill.Length == 0) return message;
            // Practice first: what the manual adds to learning counts for what comes after it.
            Practise(skill, Manuals.Practice(read));
            _bookLearning = Manuals.LearningFrom(Content.Items, World.Tech);
            return message + (Manuals.Learning(read) > 1f ? $" {SkillRules.Info(skill).Name} will come to you faster now." : $" It taught you a little about {SkillRules.Info(skill).Name.ToLowerInvariant()}.");
        }

        // ------------------------------------------------------------------ work

        /// <summary>
        /// One more of <paramref name="itemId"/> now and then for a practised hand; true if it came and there was room. The roll
        /// is made only when there is a chance, and from its own stream, so it moves no other.
        /// </summary>
        private bool ExtraItem(string skill, string key, string itemId)
        {
            float chance = BonusFor(Mod.ExtraYield, skill);
            if (chance <= 0f || string.IsNullOrEmpty(itemId)) return false;
            DeterministicRandom rng = DeterministicRandom.Derive(World.Seed, "extra:" + key + ":" + (long)(World.Clock.ElapsedSeconds * 1000.0));
            return rng.Chance(Math.Min(0.9f, chance)) && Player.Inventory.TryAdd(itemId, 1);
        }

        /// <summary>The gathering practice of one harvest, and perhaps one more of what it gave.</summary>
        private void Gathered(ResourceNodeState node, ItemDefinition tool, List<ItemAmount> got)
        {
            Practise(SkillIds.Foraging, 1.5f);
            if (tool?.Tool != null && (tool.Tool.Type == ToolType.Axe || tool.Tool.Type == ToolType.Pickaxe)) Practise(SkillIds.Strength, 0.4f);
            if (got.Count == 0) return;
            string id = got[got.Count - 1].ItemId;
            if (!ExtraItem(SkillIds.Foraging, "forage:" + node.Id.Value, id)) return;
            got[got.Count - 1] = new ItemAmount(id, got[got.Count - 1].Quantity + 1);
        }

        /// <summary>Farm work done by hand trains Farming.</summary>
        private OpResult Farmed(OpResult r, float practice)
        {
            if (r.Ok) Practise(SkillIds.Farming, practice);
            return r;
        }

        private OpResult Reap(Structure plot)
        {
            CropPlan plan = Farming.PlanOf(plot);
            OpResult r = Farming.Harvest(plot, Player.Inventory);
            if (!r.Ok) return r;
            bool extra = plan.Valid && ExtraItem(SkillIds.Farming, "crop:" + plot.Id.Value, plan.Crop);
            Practise(SkillIds.Farming, 6f);
            return extra ? OpResult.Success(r.Message + " You save one more than most would.") : r;
        }

        /// <summary>The practice in finishing or mending a structure.</summary>
        private void Built(Structure s, float share)
        {
            BuildingDefinition def = Content.Building(s.DefId);
            if (def == null) return;
            // Breaking ground for a plot is farm work.
            Practise(def.Farm != null ? SkillIds.Farming : SkillIds.Building, SkillRules.BuildPractice(def.BuildSeconds) * share);
        }

        /// <summary>A practised cook gets more out of a cooked meal; <paramref name="meal"/> is the stack as it was eaten from.</summary>
        internal void SavourCooking(ItemStack meal)
        {
            float factor = Modifier(SkillRules.CookedFood);
            if (factor <= 1f || meal.IsEmpty || meal.State?.Cook != CookState.Cooked || !Content.Items.TryGet(meal.ItemId, out ItemDefinition def) || def.Food == null) return;
            float hunger = FoodRules.EffectOf(def, meal.State, ItemClock.Now).Hunger;
            if (hunger > 0f && !Player.Vitals.IsDead) Player.Vitals.Hunger = Math.Min(100f, Player.Vitals.Hunger + hunger * (factor - 1f));
        }

        /// <summary>Applies a treatment's effect; a practised hand gets more health out of it.</summary>
        private void ApplyTreatment(ConsumableEffect effect)
        {
            SurvivalRules.Apply(Player.Vitals, effect);
            if (effect == null || effect.Health <= 0f || Player.Vitals.IsDead) return;
            Player.Vitals.Health = Math.Max(0f, Math.Min(Player.Vitals.MaxHealth, Player.Vitals.Health + effect.Health * (Modifier(Mod.TreatHealth) - 1f)));
        }
    }
}
