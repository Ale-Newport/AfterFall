using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Items
{
    /// <summary>
    /// Fishing from the water's edge with a rod (a hook or a lure carried for its line) or a net. Each cast may bring in a
    /// fish, sooner with a lure, bait (one is used per cast) and a float; landing a fish can cost the hook or the lure, and
    /// the rod wears. What bites is one of the catalogue's whole fish (items tagged <see cref="CatchTag"/>): small fish
    /// often, big ones rarely, and a net only takes small ones.
    /// </summary>
    public static class FishingRules
    {
        /// <summary>The tag on the fish a cast can bring in.</summary>
        public const string CatchTag = "catch";

        /// <summary>Fish heavier than this (kg) slip through a net.</summary>
        public const float NetLimitKg = 0.8f;

        private const float RodChance = 0.35f, NetChance = 0.3f, MaxChance = 0.9f, RubbishChance = 0.15f;

        /// <summary>The item a cast drags up when nothing bites, if the catalogue has it.</summary>
        public const string Rubbish = "fishing_trash";

        public static bool IsRodOrNet(ItemDefinition d) => d?.Tackle != null && (d.Tackle.Role == "rod" || d.Tackle.Role == "net");

        /// <summary>The first slot holding tackle with <paramref name="role"/> (the strongest hook or lure for "line"), or -1.</summary>
        public static int SlotOf(Inventory inv, string role)
        {
            int best = -1;
            float bonus = float.MinValue;
            for (int i = 0; i < inv.SlotCount; i++)
            {
                ItemStack st = inv.GetSlot(i);
                if (st.IsEmpty || !inv.Catalog.TryGet(st.ItemId, out ItemDefinition d) || d.Tackle == null) continue;
                bool match = role == "line" ? d.Tackle.Role == "hook" || d.Tackle.Role == "lure" : d.Tackle.Role == role;
                if (!match || d.Tackle.Bonus <= bonus) continue;
                best = i;
                bonus = d.Tackle.Bonus;
            }
            return best;
        }

        /// <summary>Whether the rod or net in <paramref name="slot"/> can be cast now, and why not.</summary>
        public static OpResult CanFish(Inventory inv, int slot)
        {
            if (inv == null || slot < 0 || slot >= inv.SlotCount || inv.GetSlot(slot).IsEmpty) return OpResult.Fail("missing", "Nothing to fish with.");
            if (!inv.Catalog.TryGet(inv.GetSlot(slot).ItemId, out ItemDefinition d) || !IsRodOrNet(d)) return OpResult.Fail("not_tackle", $"You cannot fish with the {Names.Common(inv.Catalog.NameOf(inv.GetSlot(slot).ItemId))}.");
            if (d.Tackle.Role == "rod" && SlotOf(inv, "line") < 0) return OpResult.Fail("no_hook", $"The {Names.Common(d.Name)} needs a hook or a lure on its line.");
            return OpResult.Success();
        }

        /// <summary>Every fish a cast can bring in, by id (sorted, so a roll picks the same fish everywhere).</summary>
        public static List<ItemDefinition> Catches(ItemCatalog items, bool net)
        {
            var list = new List<ItemDefinition>();
            foreach (ItemDefinition d in items.All)
                if (d.HasTag(CatchTag) && (!net || d.Weight <= NetLimitKg)) list.Add(d);
            list.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            return list;
        }

        /// <summary>
        /// One cast with the rod or net in <paramref name="slot"/>. Uses one bait if any is carried. On a bite, a fish
        /// chosen by <paramref name="rng"/> (lighter fish are likelier) goes into <paramref name="inv"/> (or is reported
        /// as dropped if there is no room); the hook or lure may be lost; the rod wears. <paramref name="skill"/> is added to
        /// the chance of a bite.
        /// </summary>
        public static OpResult Fish(Inventory inv, int slot, DeterministicRandom rng, out string caught, float skill = 0f)
        {
            caught = null;
            OpResult can = CanFish(inv, slot);
            if (!can.Ok) return can;
            ItemCatalog items = inv.Catalog;
            ItemDefinition rod = items.Get(inv.GetSlot(slot).ItemId);
            bool net = rod.Tackle.Role == "net";
            var used = new List<string> { Names.Common(rod.Name) };

            float chance = (net ? NetChance : RodChance) + rod.Tackle.Bonus + skill;
            int line = net ? -1 : SlotOf(inv, "line");
            string lineId = line >= 0 ? inv.GetSlot(line).ItemId : null;
            if (lineId != null)
            {
                ItemDefinition l = items.Get(lineId);
                chance += l.Tackle.Bonus;
                used.Add(Names.Common(l.Name));
            }
            int floatSlot = net ? -1 : SlotOf(inv, "float");
            if (floatSlot >= 0)
            {
                ItemDefinition f = items.Get(inv.GetSlot(floatSlot).ItemId);
                chance += f.Tackle.Bonus;
                used.Add(Names.Common(f.Name));
            }
            int bait = SlotOf(inv, "bait");
            if (bait >= 0)
            {
                ItemDefinition b = items.Get(inv.GetSlot(bait).ItemId);
                chance += b.Tackle.Bonus;
                used.Add(Names.Common(b.Name) + " for bait");
                inv.TakeFromSlot(bait, 1);
            }
            chance = Math.Min(MaxChance, chance);
            string with = "Cast with the " + Join(used);

            bool bite = rng.Chance(chance);
            if (!bite)
            {
                // Nothing bites; now and then the line drags something up.
                if (rng.Chance(RubbishChance) && items.Contains(Rubbish) && inv.AddUpTo(Rubbish, 1) == 1)
                {
                    caught = Rubbish;
                    return OpResult.Success($"{with}: nothing bit, but the line dragged up {Names.Article(items.NameOf(Rubbish))}.");
                }
                return OpResult.Success($"{with}: nothing is biting.");
            }

            List<ItemDefinition> fish = Catches(items, net);
            if (fish.Count == 0) return OpResult.Success($"{with}: something bit and got away.");
            ItemDefinition pick = Pick(fish, rng);
            int rodSlot = FindAgain(inv, rod.Id, slot);
            if (inv.AddUpTo(pick.Id, 1) < 1) return OpResult.Success($"{with}: hooked {Names.Article(pick.Name)}, but there was no room for it and it slipped back.");
            caught = pick.Id;
            string tail = "";
            if (lineId != null)
            {
                ItemDefinition l = items.Get(lineId);
                int at = FindAgain(inv, lineId, line);
                if (at >= 0 && rng.Chance(l.Tackle.LossChance))
                {
                    inv.TakeFromSlot(at, 1);
                    tail = $" The {Names.Common(l.Name)} was lost.";
                }
            }
            if (rodSlot >= 0 && rod.HasDurability && rod.Tool != null && inv.Wear(rodSlot, rod.Tool.WearPerUse)) tail += $" The {Names.Common(rod.Name)} broke.";
            return OpResult.Success($"{with}: caught {Names.Article(pick.Name)}.{tail}");
        }

        private static ItemDefinition Pick(List<ItemDefinition> fish, DeterministicRandom rng)
        {
            float total = 0f;
            foreach (ItemDefinition d in fish) total += Weight(d);
            float r = rng.NextFloat() * total;
            foreach (ItemDefinition d in fish)
            {
                r -= Weight(d);
                if (r <= 0f) return d;
            }
            return fish[fish.Count - 1];
        }

        /// <summary>How often a fish bites relative to others: the lighter, the likelier.</summary>
        private static float Weight(ItemDefinition d) => 1f / Math.Max(0.15f, d.Weight);

        private static int FindAgain(Inventory inv, string id, int hint)
        {
            if (hint >= 0 && hint < inv.SlotCount && !inv.GetSlot(hint).IsEmpty && inv.GetSlot(hint).ItemId == id) return hint;
            for (int i = 0; i < inv.SlotCount; i++)
                if (!inv.GetSlot(i).IsEmpty && inv.GetSlot(i).ItemId == id) return i;
            return -1;
        }

        private static string Join(List<string> parts)
        {
            if (parts.Count == 1) return parts[0];
            return string.Join(", ", parts.GetRange(0, parts.Count - 1)) + " and " + parts[parts.Count - 1];
        }
    }

    /// <summary>
    /// Traps for small game. A trap set on the ground (<c>ConstructionService.PlaceFromItem</c>) rolls once per game hour for a catch
    /// while it holds none: the chance is one in <see cref="TrapStats.Hours"/> baited (food in it, one portion used per
    /// catch) and a third of that unbaited. The catch waits in the trap until it is checked.
    /// </summary>
    public static class TrapRules
    {
        /// <summary>Unbaited, a trap takes this many times longer.</summary>
        public const float UnbaitedFactor = 3f;

        /// <summary>At most this many hours are rolled in one go (a long time away still gets its chances, in steps).</summary>
        private const int MaxHoursPerCheck = 96;

        public static TrapStats StatsOf(ContentDatabase content, Structure s) =>
            string.IsNullOrEmpty(s.SourceItem) || !content.Items.TryGet(s.SourceItem, out ItemDefinition d) ? null : d.Trap;

        /// <summary>Whether the trap already holds something it caught.</summary>
        public static bool HasCatch(Structure s, TrapStats trap)
        {
            if (s.Storage == null) return false;
            foreach (string id in trap.Catches)
                if (s.Storage.Count(id) > 0) return true;
            return false;
        }

        /// <summary>The slot of the food baiting the trap (anything edible that is not a catch), or -1.</summary>
        public static int BaitSlot(Structure s, TrapStats trap)
        {
            if (s.Storage == null) return -1;
            for (int i = 0; i < s.Storage.SlotCount; i++)
            {
                ItemStack st = s.Storage.GetSlot(i);
                if (st.IsEmpty || Array.IndexOf(trap.Catches, st.ItemId) >= 0) continue;
                if (s.Storage.Catalog.TryGet(st.ItemId, out ItemDefinition d) && d.Food != null) return i;
            }
            return -1;
        }

        /// <summary>
        /// Rolls the trap's whole game hours up to <paramref name="nowHours"/>. Returns the item caught, or null. The roll
        /// for each hour comes from the world seed, the trap and the hour, so it is the same after a save and a load.
        /// </summary>
        public static string Check(WorldState world, ContentDatabase content, Structure s, double nowHours)
        {
            TrapStats trap = StatsOf(content, s);
            if (trap == null || s.Storage == null || trap.Catches.Length == 0) return null;
            if (nowHours - s.CheckedHour > MaxHoursPerCheck) s.CheckedHour = nowHours - MaxHoursPerCheck;
            string caught = null;
            while (s.CheckedHour + 1.0 <= nowHours)
            {
                s.CheckedHour += 1.0;
                if (caught != null || HasCatch(s, trap)) continue;
                int bait = BaitSlot(s, trap);
                float chance = 1f / (Math.Max(1f, trap.Hours) * (bait >= 0 ? 1f : UnbaitedFactor));
                DeterministicRandom rng = DeterministicRandom.Derive(world.Seed, "trap:" + s.Id.Value + ":" + (long)Math.Floor(s.CheckedHour));
                if (!rng.Chance(chance)) continue;
                string animal = trap.Catches[rng.Range(0, trap.Catches.Length)];
                if (!content.Items.Contains(animal)) continue;
                if (bait >= 0) s.Storage.TakeFromSlot(bait, 1);
                if (s.Storage.AddUpTo(animal, 1) == 1) caught = animal;
            }
            return caught;
        }
    }

    /// <summary>The simulation of set traps: each rolls its hours as game time passes.</summary>
    public sealed class TrapSystem : ISimulationSystem
    {
        private readonly WorldState _world;
        private readonly ContentDatabase _content;
        private readonly List<Structure> _traps = new List<Structure>();

        public TrapSystem(WorldState world, ContentDatabase content)
        {
            _world = world;
            _content = content;
        }

        public string Name => "Traps";

        public void Tick(double dt)
        {
            // Each trap's rolls depend only on the seed, the trap and the hour, so the order they are checked in does not matter.
            _traps.Clear();
            foreach (Structure s in _world.Structures.Values)
                if (s.IsGear && s.IsComplete && s.Storage != null && TrapRules.StatsOf(_content, s) != null) _traps.Add(s);
            double now = _world.Clock.GameHours;
            foreach (Structure s in _traps) TrapRules.Check(_world, _content, s, now);
        }
    }

    /// <summary>
    /// Camping gear and traps set up from the backpack: a sleeping bag is laid out and a tent pitched as a bed (a respawn
    /// point and a bed a colonist can claim; a tent also shelters), a trap is set on the ground, a folding barricade is set
    /// up across a gap. The structure keeps the item, which comes back whole when it is packed up
    /// (<c>ConstructionService.PackUp</c>).
    /// </summary>
    public static class CampRules
    {
        /// <summary>The structure <paramref name="item"/> becomes when it is set up, or "".</summary>
        public static string BuildingFor(ItemDefinition item) =>
            item?.Camp != null ? item.Camp.Pitches ?? "" : item?.Trap != null ? item.Trap.Sets ?? "" : item?.Deploys ?? "";

        /// <summary>"Set up" in the item's own words: lay out a sleeping bag, pitch a tent, set a trap, set up a barricade.</summary>
        public static string Verb(ItemDefinition item, bool past = false)
        {
            if (item?.Trap != null) return "Set";
            if (item?.Furniture != null && FurnitureRules.OnWall(item.Furniture)) return past ? "Hung" : "Hang";
            if (item?.Device != null || item?.Furniture != null || item?.Animal != null) return "Set down";
            if (!string.IsNullOrEmpty(item?.Deploys)) return "Set up";
            if (IsTent(item)) return past ? "Pitched" : "Pitch";
            return past ? "Laid out" : "Lay out";
        }

        /// <summary>Whether the item is a tent (it pitches a shelter) rather than a sleeping bag.</summary>
        public static bool IsTent(ItemDefinition item) => item?.Camp != null && (item.Camp.Pitches ?? "").Contains("tent");

        /// <summary>
        /// Morale and its reason for a colonist whose bed is camping gear or a bed set down from the backpack (a mattress, a
        /// cot), or 0 and null.
        /// </summary>
        public static float BedComfort(ContentDatabase content, Structure bed, out string reason)
        {
            reason = null;
            if (bed == null || string.IsNullOrEmpty(bed.SourceItem) || !content.Items.TryGet(bed.SourceItem, out ItemDefinition d)) return 0f;
            if (d.Furniture != null && d.Furniture.Kind == FurnitureRules.Bed && d.Furniture.Rest > 0f)
            {
                reason = "a proper bed to sleep in";
                return d.Furniture.Rest;
            }
            if (d.Camp == null || d.Camp.Comfort <= 0f) return 0f;
            reason = IsTent(d) ? "a dry tent to sleep in" : "a warm sleeping bag";
            return d.Camp.Comfort;
        }
    }

    /// <summary>Item names inside sentences.</summary>
    public static class Names
    {
        /// <summary>"Can Opener" → "can opener"; words with digits ("P-38") and those written in capitals ("SUV", "TV") keep their case.</summary>
        public static string Common(string name)
        {
            if (string.IsNullOrEmpty(name)) return name ?? "";
            string[] words = name.Split(' ');
            for (int i = 0; i < words.Length; i++)
            {
                bool digits = false;
                foreach (char ch in words[i]) digits |= char.IsDigit(ch);
                if (!digits && !Capitals(words[i])) words[i] = words[i].ToLowerInvariant();
            }
            return string.Join(" ", words);
        }

        private static bool Capitals(string word)
        {
            int letters = 0;
            foreach (char ch in word)
            {
                if (char.IsLower(ch)) return false;
                if (char.IsLetter(ch)) letters++;
            }
            return letters > 1;
        }

        /// <summary>"a bluegill", "an alligator gar", "an SUV": what is spelled out letter by letter goes by the sound of its first one.</summary>
        public static string Article(string name)
        {
            string n = Common(name);
            string first = n.Split(' ')[0];
            bool vowel = n.Length > 0 && (Capitals(first) && first != "SWAT" ? "AEFHILMNORSX" : "aeiouAEIOU").IndexOf(n[0]) >= 0;
            return (vowel ? "an " : "a ") + n;
        }

        /// <summary>What somebody asks for, inside a sentence: "a bandage", "bandage ×2".</summary>
        public static string Asked(int n, string name) => n == 1 ? Article(name) : Counted(n, Common(name));

        /// <summary>
        /// So many of an item: "Rope", "Log ×2", "Wooden Planks ×8". Names keep the form of the catalogue, where some stand for
        /// one (Log) and some for many (Nails), so the number follows and no plural has to be made.
        /// </summary>
        public static string Counted(int n, string name) => n == 1 ? name : $"{name} ×{n}";
    }
}
