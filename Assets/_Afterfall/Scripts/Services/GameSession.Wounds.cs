using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    // Wounds and first aid: the survivor's wounds, and treating one with a supply or an instrument from the backpack or a worn bag (Inventory.SlotsAtHand).
    public sealed partial class GameSession
    {
        /// <summary>The survivor's wounds (most recent last).</summary>
        public IReadOnlyList<Wound> Wounds => Player.Vitals.Wounds;

        /// <summary>Why the item in <paramref name="slot"/> cannot treat wound <paramref name="wound"/> now, or "".</summary>
        public string TreatProblem(int wound, int slot) => Choose(wound, slot, out _, out _);

        /// <summary>
        /// Treats wound <paramref name="wound"/> with the item in <paramref name="slot"/>: a supply is used up (and still gives
        /// the little health it always gave), an instrument wears; stitching uses a suture needle and wears what holds it.
        /// An instrument with more than one use (forceps) does what the wound needs.
        /// </summary>
        public OpResult TreatWound(int wound, int slot)
        {
            string p = Choose(wound, slot, out ItemDefinition item, out string act);
            if (p.Length > 0) return OpResult.Fail("first_aid", p);
            Wound w = Wounds[wound];
            // What is used up is taken before a tool is worn: in a worn bag the rest moves up when a stack goes or a tool breaks.
            if (item.FirstAid != null)
            {
                if (Player.Inventory.TakeFromSlot(slot, 1).IsEmpty) return OpResult.Fail("reserved", "Item is reserved.");
                if (act == WoundRules.Stitch) ToolActions.Wear(ToolActions.Find(WoundRules.Suture, ToolSources()));
                if (item.Consumable != null) ApplyTreatment(item.Consumable);
            }
            else
            {
                if (act == WoundRules.Suture)
                {
                    int needle = NeedleSlot(), stacks = Player.Inventory.SlotsAtHand;
                    if (Player.Inventory.TakeFromSlot(needle, 1).IsEmpty) return OpResult.Fail("reserved", "The suture needle is reserved.");
                    if (needle < slot && Player.Inventory.SlotsAtHand < stacks) slot--;
                }
                if (item.Tool != null) Player.Inventory.Wear(slot, System.Math.Max(1, item.Tool.WearPerUse));
            }
            // Looking again, or cutting a dressing off, is not treating anything.
            Practise(SkillIds.FirstAid, act == WoundRules.Examine ? (w.ExaminedHours > 0f ? 0f : 1f) : act == WoundRules.CutDressing ? 0f : 8f);
            string done = WoundRules.Apply(Player.Vitals, w, act, item.FirstAid);
            if (act == WoundRules.Antibiotic)
            {
                string held = HoldInfection();
                if (held.Length > 0) done += " " + held;
            }
            return OpResult.Success(done);
        }

        /// <summary>The wound the item in <paramref name="slot"/> would treat first (bleeding, glass, infection, broken bones), or -1.</summary>
        public int WoundFor(int slot)
        {
            ItemStack st = slot >= 0 && slot < Player.Inventory.SlotsAtHand ? Player.Inventory.GetSlot(slot) : ItemStack.Empty;
            if (st.IsEmpty) return -1;
            ItemDefinition item = Content.Items.Get(st.ItemId);
            List<string> acts = WoundRules.ActsOf(item);
            if (acts.Count == 0) return -1;
            int best = WoundRules.MostPressing(Player.Vitals, acts, item.FirstAid);
            return best >= 0 && TreatProblem(best, slot).Length == 0 ? best : -1;
        }

        /// <summary>
        /// What the infected's blow leaves on the survivor (after clothing took its share), told as it happens; rolled
        /// from the saved session stream.
        /// </summary>
        public Wound WoundFromAttack(float damage)
        {
            if (Player.Vitals.IsDead || (World.Settings.IsCreative() && World.Settings.CreativeInvulnerable)) return null;
            bool infection = World.Settings.Infection != InfectionMode.Off;
            Wound w = infection ? StruckByInfected(damage) : WoundRules.FromAttack(Player.Vitals, damage, World.SessionRng, Modifier(Mod.WoundChance));
            if (w != null && !infection) Stress(4f);
            if (w != null && w.Kind != WoundKind.Bite) Events.Publish(new Notification($"The infected leave {WoundRules.Fresh(w)}" + (w.Bleeding ? ": it is bleeding." : "."), Severity.Warning, w));
            return w;
        }

        /// <summary>Gives the survivor a wound from something other than the infected (glass, a crash), told as it happens.</summary>
        public Wound Injure(WoundKind kind, string place, string how)
        {
            if (Player.Vitals.IsDead || (World.Settings.IsCreative() && World.Settings.CreativeInvulnerable)) return null;
            Wound w = WoundRules.Inflict(Player.Vitals, kind, place);
            Events.Publish(new Notification($"{how} {WoundRules.Fresh(w)}" + (w.Bleeding ? ": it is bleeding." : "."), Severity.Warning, w));
            return w;
        }

        /// <summary>Picks what the item does to the wound (the first of its acts that can be done), or says why none can.</summary>
        private string Choose(int wound, int slot, out ItemDefinition item, out string act)
        {
            item = null;
            act = "";
            if (Player.Vitals.IsDead) return DeadReason;
            ItemStack st = slot >= 0 && slot < Player.Inventory.SlotsAtHand ? Player.Inventory.GetSlot(slot) : ItemStack.Empty;
            if (st.IsEmpty) return "Nothing there.";
            item = Content.Items.Get(st.ItemId);
            List<string> acts = WoundRules.ActsOf(item);
            if (acts.Count == 0) return $"{item.Name} is not for treating wounds.";
            if (Wounds.Count == 0) return "You have no wounds.";
            if (wound < 0 || wound >= Wounds.Count) return "There is no such wound.";
            if (item.HasDurability && st.Durability <= 0) return $"The {item.Name.ToLowerInvariant()} is broken.";
            string first = "";
            foreach (string a in acts)
            {
                string p = WoundRules.Problem(Player.Vitals, Wounds[wound], a, item.FirstAid);
                // Stitching takes both a suture needle and something to hold it with.
                if (p.Length == 0 && a == WoundRules.Stitch && !ToolActions.Find(WoundRules.Suture, ToolSources()).Found)
                    p = $"You need {ToolActions.Describe(WoundRules.Suture)} to stitch with.";
                if (p.Length == 0 && a == WoundRules.Suture && NeedleSlot() < 0) p = "You need a suture needle.";
                if (p.Length == 0)
                {
                    act = a;
                    return "";
                }
                // What is missing for an act the wound does need says more than an act it does not need.
                if (first.Length == 0 || (p.StartsWith("You need", System.StringComparison.Ordinal) && !first.StartsWith("You need", System.StringComparison.Ordinal))) first = p;
            }
            return first;
        }

        private int NeedleSlot()
        {
            for (int i = 0; i < Player.Inventory.SlotsAtHand; i++)
            {
                ItemStack st = Player.Inventory.GetSlot(i);
                if (!st.IsEmpty && Content.Items.TryGet(st.ItemId, out ItemDefinition d) && d.FirstAid != null && d.FirstAid.Act == WoundRules.Stitch) return i;
            }
            return -1;
        }
    }
}
