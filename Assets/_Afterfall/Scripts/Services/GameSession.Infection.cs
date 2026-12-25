using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;
using Afterfall.Domain.Threats;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    // The infection: which blows carry it, how it runs, and the survivor who rises again with it (InfectionRules).
    public sealed partial class GameSession
    {
        /// <summary>An infected that was the survivor is never left closer than this to where they wake (m).</summary>
        public const float TurnedFromSpawn = 35f;

        /// <summary>The stage of the infection the survivor carries.</summary>
        public InfectionStage Infection => InfectionRules.StageOf(Player?.Condition);

        private void CreateTurned()
        {
            Events.Subscribe<ZombieKilled>(e => LeaveBelongings(e.ZombieId, e.Position));
        }

        /// <summary>The wound an infected's blow leaves in a game with the infection: where it lands and what covers it count.</summary>
        private Wound StruckByInfected(float damage)
        {
            ConditionState c = Player.EnsureCondition();
            DeterministicRandom rng = ConditionRoll("blow");
            Wound w = InfectionRules.Strike(Player.Vitals, Player.Worn, Content.Items, damage, Modifier(Mod.WoundChance), rng);
            if (w == null) return null;
            bool bite = w.Kind == WoundKind.Bite;
            Stress(bite ? 20f : 4f);
            if (InfectionRules.Carries(w, World.Settings.Infection, rng)) InfectionRules.Infect(c);
            if (bite)
                Events.Publish(new Notification($"You are bitten in the {w.Place}! It is bleeding. Bites carry the infection: antibiotics hold it back for a while, and nothing cures it.", Severity.Danger, w));
            return w;
        }

        private void TickInfection(ConditionState c, float hours)
        {
            if (!c.Infected) return;
            if (World.Settings.Infection == InfectionMode.Off)
            {
                // Turned off in a running game: whoever carries it is free of it.
                c.ClearInfection();
                return;
            }
            InfectionRules.Tick(c, Player.Vitals, hours);
            InfectionStage stage = InfectionRules.StageOf(c);
            if (stage > c.InfectionTold)
            {
                c.InfectionTold = stage;
                string text = stage == InfectionStage.Queasy ? "You feel queasy and weak. This is no ordinary illness."
                    : stage == InfectionStage.Fever ? "A fever takes hold. The infection is spreading: put your affairs in order."
                    : stage == InfectionStage.Dying ? "You are burning up. You have hours left. What you carry will stay on you when you rise."
                    : "";
                if (text.Length > 0)
                {
                    Events.Publish(new Notification(text, Severity.Danger));
                    Stress(10f);
                }
            }
            if (Player.Vitals.IsDead) HandleDeath("the infection");
        }

        /// <summary>Antibiotics against the infection itself; returns what the survivor notices, or "".</summary>
        private string HoldInfection()
        {
            ConditionState c = Player.Condition;
            if (InfectionRules.StageOf(c) < InfectionStage.Queasy) return InfectionRules.Hold(c) ? "It may hold off what the bite carries for a while." : "";
            return InfectionRules.Hold(c) ? $"The sickness eases: it is held for {InfectionRules.AntibioticHours:0} hours." : "It does nothing more against the infection.";
        }

        /// <summary>
        /// The survivor died with the infection: what they were rises where they fell and keeps their belongings.
        /// Returns false when they did not carry it, and the death leaves the usual pile.
        /// </summary>
        private bool Turn(List<ItemStack> stacks, Vec3 at)
        {
            if (Player.Condition == null || !Player.Condition.Infected) return false;
            ZombieState z = Zombies.Spawn(at, "wanderer", ConditionRoll("turn"));
            var held = new Inventory(World.Ids.Allocate(), Content.Items, Math.Max(4, stacks.Count + 2), 0f, null, "Your belongings");
            foreach (ItemStack st in stacks)
                if (!held.TryAddStack(st)) throw new InvalidOperationException("The survivor's belongings did not fit.");
            World.RegisterInventory(held, z.Id);
            World.Turned.Add(new TurnedSurvivor { ZombieId = z.Id, Position = at, Belongings = held });
            // It has left the dead: a game saved and loaded before waking up raises nobody a second time.
            Player.Condition.ClearInfection();
            World.MarkChanged();
            Events.Publish(new SurvivorTurned(z.Id, at));
            return true;
        }

        /// <summary>Ten times a second: notes where they are, and leaves the belongings of one that is gone where it last was.</summary>
        private void TickTurned()
        {
            for (int i = World.Turned.Count - 1; i >= 0; i--)
            {
                TurnedSurvivor t = World.Turned[i];
                if (World.Zombies.TryGetValue(t.ZombieId, out ZombieState z) && !z.IsDead) t.Position = z.Position;
                else LeaveBelongings(t.ZombieId, z?.Position ?? t.Position);
            }
        }

        private void LeaveBelongings(EntityId zombie, Vec3 at)
        {
            for (int i = World.Turned.Count - 1; i >= 0; i--)
            {
                TurnedSurvivor t = World.Turned[i];
                if (t.ZombieId != zombie) continue;
                World.Turned.RemoveAt(i);
                var stacks = new List<ItemStack>();
                for (int s = 0; s < t.Belongings.SlotCount; s++)
                    if (!t.Belongings.GetSlot(s).IsEmpty) stacks.Add(t.Belongings.GetSlot(s));
                t.Belongings.ClearAll();
                World.UnregisterInventory(t.Belongings);
                if (stacks.Count > 0) Construction.CreateDrop(stacks, at, "Your belongings", true);
                World.MarkChanged();
                Events.Publish(new Notification(stacks.Count > 0 ? "What you had become lies still. Your belongings are beside it." : "What you had become lies still.", Severity.Success));
            }
        }

        /// <summary>
        /// On waking after a death: one that rose next to the bed has wandered off by then, so nobody wakes up beside it.
        /// Says where to look for it.
        /// </summary>
        private void MoveTurnedFrom(Vec3 spawn)
        {
            for (int i = 0; i < World.Turned.Count; i++)
            {
                TurnedSurvivor t = World.Turned[i];
                if (!World.Zombies.TryGetValue(t.ZombieId, out ZombieState z) || z.IsDead) continue;
                if (Vec3.Distance(z.Position, spawn) < TurnedFromSpawn && FindGround(spawn, out Vec3 at))
                {
                    z.Position = z.Home = z.MoveTarget = t.Position = at;
                    z.Mode = ZombieMode.Idle;
                    z.BreachTarget = EntityId.None;
                    z.Climb = 0f;
                    z.AtWindow = "";
                    z.TimeSinceSeen = 999f;
                    World.MarkChanged();
                    Events.Publish(new InfectedPlaced(z.Id, at));
                }
                if (i != World.Turned.Count - 1) continue;
                Vec3 d = z.Position - spawn;
                Events.Publish(new Notification($"What you became has your belongings, about {Math.Max(10, (int)Math.Round(d.Magnitude / 10f) * 10)} m to the {ThreatDirector.Compass(d)}.", Severity.Warning));
            }
        }

        /// <summary>Open, dry ground away from the survivor and out of every building.</summary>
        private bool FindGround(Vec3 from, out Vec3 at)
        {
            DeterministicRandom rng = ConditionRoll("wander");
            at = from;
            if (World.Layout == null) return false;
            for (int i = 0; i < 40; i++)
            {
                double a = rng.Range(0f, 360f) * Math.PI / 180.0;
                float r = rng.Range(TurnedFromSpawn + 5f, TurnedFromSpawn + 45f);
                float x = from.X + (float)Math.Cos(a) * r, z = from.Z + (float)Math.Sin(a) * r;
                if (!World.Layout.IsInsideMap(x, z)) continue;
                Vec3 p = World.Layout.Ground(x, z);
                if (!Threats.IsValidSpawn(p, TurnedFromSpawn) || Zombies.IsInsideBlocker(p, 0.6f) || World.Layout.RoomAt(p + new Vec3(0f, 0.5f, 0f), out PlacedPlan _) != null) continue;
                at = p;
                return true;
            }
            return false;
        }
    }
}
