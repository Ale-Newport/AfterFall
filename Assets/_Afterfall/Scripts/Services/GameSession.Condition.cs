using System;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    // The survivor's body and mind: fatigue, panic, pain, stress and boredom (ConditionRules), sitting down for a moment,
    // and the medicines and small comforts that help.
    public sealed partial class GameSession
    {
        /// <summary>Seconds that sitting down for a moment takes.</summary>
        public const float RestDuration = 6f;

        /// <summary>How near the dead weigh on the mind (m).</summary>
        private const float BodiesRange = 8f;

        partial void CreateCondition()
        {
            Events.Subscribe<PlayerDamaged>(_ =>
            {
                StopResting();
                if (Asleep) WakeUp("Something hurts you awake!", true);
            });
            Events.Subscribe<PlayerDied>(_ =>
            {
                Sleep = null;
                StopResting();
            });
            Events.Subscribe<ThreatWarningIssued>(e =>
            {
                // Nightfall is no reason to wake; anything else on its way is.
                if (Asleep && !e.Message.StartsWith("Dusk", StringComparison.Ordinal)) WakeUp(e.Message, true);
            });
            Events.Subscribe<ColonistDown>(_ => Stress(18f));
            CreateTurned();
            // Saves from before the bed one wakes in was kept from being dropped with its floor.
            if (Player != null && Player.SpawnStructureId.IsValid) WakeIn(Player.SpawnStructureId);
        }

        partial void TickCondition(double dt)
        {
            PlayerState p = Player;
            GameSettings set = World.Settings;
            TickTurned();
            if (p.Vitals.IsDead) return;
            TickClothes(dt);
            if (set.IsCreative() && set.CreativeInvulnerable)
            {
                p.Condition = null;
                TickSleep();
                return;
            }
            bool matters = set.SleepNeeded || set.Nerves || set.Infection != InfectionMode.Off;
            if (p.Condition == null && !matters)
            {
                TickSleep();
                return;
            }
            ConditionState c = p.EnsureCondition();
            float seconds = (float)dt, hours = (float)(dt / World.Clock.SecondsPerGameHour);
            TickRest(c, seconds);
            var i = new ConditionInputs
            {
                Moving = p.Activity.Moving, Sprinting = p.Activity.Sprinting && p.Activity.Moving, Sheltered = p.Sheltered,
                Asleep = Asleep, SleepQuality = Asleep ? Sleep.Quality : 0f,
                FatigueRate = Modifier(Mod.FatigueRate), PanicRate = Modifier(Mod.PanicRate)
            };
            if (set.Nerves)
            {
                SenseThreats(c, seconds);
                i.Threat = c.Threat;
                i.NearBodies = c.NearBodies;
                i.Reading = p.Reading != null;
                i.Music = RadioRules.Listening(p.Inventory, Content.Items) || CarRadioPlays();
                i.Busy = p.Crafting.Jobs.Count > 0 || Fuel.Active;
            }
            ConditionRules.Tick(c, p.Vitals, set, i, seconds, hours);
            TickInfection(c, hours);
            TickSleep();
        }

        /// <summary>
        /// Twice a second: the infected that frighten the survivor, which are those hunting close by and those in plain sight,
        /// and whether the dead lie near. Kept in the condition, so a loaded game feels the same.
        /// </summary>
        private void SenseThreats(ConditionState c, float seconds)
        {
            c.SenseIn -= seconds;
            if (c.SenseIn > 0f) return;
            c.SenseIn = Math.Max(0f, c.SenseIn + 0.5f);
            PlayerState p = Player;
            c.Threat = 0f;
            c.NearBodies = false;
            // Free flight is a camera, and nobody frightens a sleeper: what comes near wakes them instead.
            if (p.Activity.Flying || Asleep) return;
            int count = 0;
            float nearest = float.MaxValue;
            foreach (ZombieState z in World.Zombies.Values)
            {
                float d = Vec3.Distance(z.Position, p.Position);
                if (z.IsDead)
                {
                    if (d <= BodiesRange) c.NearBodies = true;
                    continue;
                }
                if (d > ConditionRules.PanicRange) continue;
                if (z.Mode != ZombieMode.Chase && z.Mode != ZombieMode.Attack && !Zombies.Sees(z, p.Position)) continue;
                count++;
                nearest = Math.Min(nearest, d);
            }
            foreach (Domain.Corpses.CorpseState body in World.Corpses.Values)
                if (!c.NearBodies && Vec3.Distance(body.Position, p.Position) <= BodiesRange) c.NearBodies = true;
            bool dark = !p.Sheltered && World.Clock.Daylight01 < 0.4f && LightRadius <= 0f;
            c.Threat = ConditionRules.ThreatPanic(count, nearest, dark, World.Metrics.ZombiesKilled);
        }

        partial void ConditionModifier(string name, ref float factor)
        {
            if (Player != null) factor *= ConditionRules.Factor(name, Player.Condition, Player.Vitals, World.Settings, Asleep);
        }

        partial void ConditionBonus(string name, ref float bonus)
        {
            if (Player != null) bonus += ConditionRules.Bonus(name, Player.Condition);
        }

        partial void FeelStress(float amount)
        {
            if (Player == null || Player.Vitals.IsDead || !World.Settings.Nerves) return;
            ConditionState c = Player.EnsureCondition();
            // Antidepressants take the edge off a shock as well.
            if (amount > 0f && c.MoodHours > 0f) amount *= 0.6f;
            c.Stress = Math.Max(0f, Math.Min(100f, c.Stress + amount));
        }

        private void EaseBoredom(float amount)
        {
            if (World.Settings.Nerves && Player.Condition != null) Player.Condition.Boredom = Math.Max(0f, Player.Condition.Boredom - amount);
        }

        /// <summary>The rates the survivor's body runs at now (skills, traits, sleep, dirt, the infection).</summary>
        internal BodyRates BodyRatesNow() => new BodyRates
        {
            StaminaRegen = Modifier(Mod.StaminaRegen), SprintDrain = Modifier(Mod.SprintDrain),
            Hunger = Modifier(Mod.HungerRate), Thirst = Modifier(Mod.ThirstRate), Heal = Modifier(Mod.HealRate)
        };

        // ------------------------------------------------------------------ sitting down for a moment

        /// <summary>Whether the survivor is sitting down for a moment (moving or being hurt ends it).</summary>
        public bool Resting => Player?.Condition != null && Player.Condition.RestSeconds > 0f;

        /// <summary>
        /// Sits down for <see cref="RestDuration"/>: stamina comes back over it, and stress and boredom ease, though not again
        /// and again (<see cref="ConditionRules.EasePerHour"/>): something done only for that (<paramref name="pastime"/>) is
        /// refused until then. Nobody rests while they are hunted.
        /// </summary>
        private OpResult SitDown(float stamina, float stress, float boredom, string text, bool pastime = false)
        {
            if (HuntedWithin(SleepRules.HuntedRange * 0.5f)) return OpResult.Fail("danger", "Not now: the infected are hunting close by.");
            ConditionState c = Player.EnsureCondition();
            bool eases = World.Settings.Nerves && c.EasedHours <= 0f;
            if (pastime && World.Settings.Nerves && !eases) return OpResult.Fail("enough", "You have had enough of that for now.");
            c.RestSeconds = RestDuration;
            c.RestStamina = stamina / RestDuration;
            c.RestStress = eases ? stress / RestDuration : 0f;
            c.RestBoredom = eases ? boredom / RestDuration : 0f;
            return OpResult.Success(text);
        }

        public void StopResting()
        {
            if (Player?.Condition != null) Player.Condition.RestSeconds = 0f;
        }

        private void TickRest(ConditionState c, float seconds)
        {
            if (c.RestSeconds <= 0f) return;
            if (Player.Activity.Moving || Player.Vitals.IsDead)
            {
                c.RestSeconds = 0f;
                return;
            }
            float s = Math.Min(seconds, c.RestSeconds);
            c.RestSeconds -= s;
            SurvivalState v = Player.Vitals;
            v.Stamina = Math.Min(v.MaxStamina, v.Stamina + c.RestStamina * s);
            c.Stress = Math.Max(0f, c.Stress - c.RestStress * s);
            c.EasedHours += c.RestStress * s / ConditionRules.EasePerHour;
            c.Boredom = Math.Max(0f, c.Boredom - c.RestBoredom * s);
        }

        /// <summary>Whether an infected on the hunt is within <paramref name="range"/> metres of the survivor.</summary>
        private bool HuntedWithin(float range)
        {
            foreach (ZombieState z in World.Zombies.Values)
                if ((z.Mode == ZombieMode.Chase || z.Mode == ZombieMode.Attack) && Vec3.Distance(z.Position, Player.Position) <= range) return true;
            return false;
        }

        // ------------------------------------------------------------------ medicines and small comforts

        /// <summary>Why a medicine would be wasted now, or "" (and for everything that is no medicine).</summary>
        private string MedicineProblem(ItemDefinition def) => World.Settings.Nerves ? Remedies.Problem(def.Id, Player.Condition) : "";

        /// <summary>What a medicine just taken does, for the message; "" when the item is none.</summary>
        private string Medicate(ItemDefinition def)
        {
            if (def.FirstAid?.Act == WoundRules.Antibiotic) return HoldInfection();
            return World.Settings.Nerves ? Remedies.Take(def.Id, Player.EnsureCondition()) : "";
        }

        /// <summary>Whether the survivor can smoke this or play a round of it (<see cref="UsePastime"/>).</summary>
        public bool IsPastime(ItemDefinition def) =>
            def != null && World.Settings.Nerves && def.Tool == null && (Remedies.IsSmoke(def.Id) || def.Comfort?.Kind == Remedies.GamesComfort);

        /// <summary>Smokes one, which takes a flame, or plays a game alone for a moment.</summary>
        private OpResult UsePastime(int slot, ItemDefinition def)
        {
            if (Now < Player.NextActionTime) return OpResult.Fail("busy", "");
            if (!Remedies.IsSmoke(def.Id)) return SitDown(10f, 5f, 25f, $"You pass the time with the {Names.Common(def.Name)}.", true);
            int flame = FireStartRules.FindFlame(Player.Inventory, Content.Items, -1, slot);
            if (flame < 0) return OpResult.Fail("no_flame", "You need a lighter or matches.");
            float wet = Player.Sheltered ? 0f : WeatherNow.Rain;
            Player.NextActionTime = Now + 1.5;
            if (!FireStartRules.Strike(Player.Inventory, flame, Content.Items, ConditionRoll("smoke"), wet, out string failed)) return OpResult.Fail("did_not_catch", failed);
            if (Player.Inventory.TakeFromSlot(slot, 1).IsEmpty) return OpResult.Fail("reserved", "Item is reserved.");
            Stress(-Remedies.SmokeEase);
            EaseBoredom(5f);
            return OpResult.Success($"You smoke a {Names.Common(def.Name)}. Your nerves settle.");
        }

        /// <summary>What a drink does to the mind: coffee keeps awake, tea and alcohol ease it.</summary>
        internal void FeelDrink(string fluid, int ml)
        {
            if (string.IsNullOrEmpty(fluid) || ml <= 0) return;
            if (fluid == "coffee" && World.Settings.SleepNeeded) Player.EnsureCondition().WakefulHours = Remedies.CoffeeHours;
            float ease = Remedies.FluidEase(fluid) * ml / 1000f;
            if (ease > 0f) Stress(-ease);
        }

        /// <summary>A stream for one roll of the survivor's own fortune (a bite, a fall): keyed by a saved count.</summary>
        internal DeterministicRandom ConditionRoll(string what) =>
            DeterministicRandom.Derive(World.Seed, "condition:" + what + ":" + Player.EnsureCondition().Rolls++.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }
}
