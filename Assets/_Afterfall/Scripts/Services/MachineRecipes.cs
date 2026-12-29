using System.Collections.Generic;
using System.Text;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Crafting;
using Afterfall.Domain.Industry;
using Afterfall.Domain.Items;

namespace Afterfall.Services
{
    /// <summary>
    /// The recipes of one machine and how each stands: whether the machine would start on it if it were set now, by the rules
    /// the machine works by (<see cref="MachineSystem"/>): what lies in it and in the crates it takes from, its fuel or power
    /// and the room for the products; and else what has to be loaded, what is missing or what stops the machine.
    /// Checked again only when one of these has changed.
    /// </summary>
    public sealed class MachineRecipes
    {
        private readonly GameSession _s;
        private readonly EntityId _machine;
        private readonly BuildingDefinition _def;
        private readonly List<RecipeEntry> _all = new List<RecipeEntry>();
        private readonly List<EntityId> _near = new List<EntityId>();
        private readonly List<Structure> _crates = new List<Structure>();
        private readonly List<ItemStack> _outside = new List<ItemStack>(), _products = new List<ItemStack>();
        private readonly StringBuilder _words = new StringBuilder();
        private long _seen = -1;

        public MachineRecipes(GameSession session, EntityId machine)
        {
            _s = session;
            _machine = machine;
            if (!session.World.Structures.TryGetValue(machine, out Structure s)) return;
            _def = session.Content.Building(s.DefId);
            if (_def?.Machine == null) return;
            foreach (RecipeDefinition r in session.Content.RecipesForStation(_def.Machine.Station))
                _all.Add(new RecipeEntry { Recipe = r, Group = r.Category, Order = _all.Count, Words = RecipeBook.WordsOf(r, session.Content.Items) });
        }

        public IReadOnlyList<RecipeEntry> All => _all;

        /// <summary>Goes up every time the recipes were checked again.</summary>
        public int Revision { get; private set; }

        /// <summary>Brings the list up to date; true when anything was checked again.</summary>
        public bool Refresh()
        {
            if (!_s.World.Structures.TryGetValue(_machine, out Structure s) || s.Machine == null || _def?.Machine == null) return false;
            LookRound(s);
            string stop = Stop(s);
            long now = Seen(s, stop);
            if (now == _seen) return false;
            _seen = now;
            foreach (RecipeEntry e in _all) Judge(e, s.Machine, stop);
            Revision++;
            return true;
        }

        /// <summary>The crates the machine takes from.</summary>
        private void LookRound(Structure s)
        {
            _crates.Clear();
            float range = _def.Machine.AutoTransferRange;
            if (range <= 0f) return;
            // Its own list: a caller may be going through World.StructuresNear itself.
            _s.World.StructureGrid.Query(s.Position, range, _near);
            foreach (EntityId id in _near)
                if (_s.World.Structures.TryGetValue(id, out Structure o) && MachineSystem.Reaches(s, o, range)) _crates.Add(o);
        }

        /// <summary>What keeps the machine from working whatever it is set to; "" when nothing does.</summary>
        private string Stop(Structure s)
        {
            if (!s.IsComplete) return "Not built yet";
            if (_def.IsBroken(s.Health)) return "Broken";
            if (!s.Enabled) return "Switched off";
            float watts = _def.Machine.PowerWatts;
            if (watts <= 0f || (s.Power != null && (s.Power.Powered || _s.Power.WouldPower(s, watts)))) return "";
            return _s.Power.NetworkOf(s.Id)?.AvailableWatts > 0f ? "Too little power" : "No power";
        }

        /// <summary>Everything the marks depend on in one number. The machine asks its own slots for room every tick, which counts up their version: their contents are looked at instead.</summary>
        private long Seen(Structure s, string stop)
        {
            MachineState m = s.Machine;
            unchecked
            {
                long h = _s.Player.Inventory.Version;
                h = h * 31 + _s.World.Tech.Unlocked.Count;
                h = h * 31 + stop.GetHashCode();
                h = h * 31 + (m.FuelBurnRemaining > 0f ? 1 : 0);
                h = Contents(h, m.Input);
                h = Contents(h, m.Output);
                if (m.Fuel != null) h = Contents(h, m.Fuel);
                foreach (Structure c in _crates) h = Contents(h * 31 + (long)c.Id.Value, c.Storage);
                return h;
            }
        }

        private static long Contents(long h, Inventory inv)
        {
            unchecked
            {
                for (int i = 0; i < inv.SlotCount; i++)
                {
                    ItemStack st = inv.GetSlot(i);
                    h = h * 31 + (st.IsEmpty ? 0 : st.ItemId.GetHashCode() * 17L + st.Quantity);
                }
                return h;
            }
        }

        private void Judge(RecipeEntry e, MachineState m, string stop)
        {
            e.Lacks = "";
            e.Missing.Clear();
            if (!_s.World.Tech.IsUnlocked(e.Recipe.RequiredTech))
            {
                e.Standing = RecipeStanding.Locked;
                return;
            }
            Inventory bag = _s.Player.Inventory;
            bool load = false;
            _outside.Clear();
            foreach (ItemAmount a in e.Recipe.Inputs)
            {
                int outside = a.Quantity - m.Input.Available(a.ItemId);
                if (outside <= 0) continue;
                _outside.Add(new ItemStack(a.ItemId, outside));
                int carry = outside - InCrates(a.ItemId);
                if (carry <= 0) continue;
                int lack = carry - bag.Available(a.ItemId);
                if (lack > 0) e.Missing.Add(new ItemAmount(a.ItemId, lack));
                else load = true;
            }
            if (e.Missing.Count > 0)
            {
                e.Standing = e.Missing.Count == 1 ? RecipeStanding.OneShort : RecipeStanding.Short;
                e.Lacks = Listed(e.Missing);
                return;
            }
            if (stop.Length == 0 && !HasRoom(m, e.Recipe)) stop = "Output full";
            if (stop.Length == 0 && _outside.Count > 0 && !m.Input.CanFitStacks(_outside)) stop = "Input full";
            bool fuel = _def.Machine.FuelSlots > 0 && m.FuelBurnRemaining <= 0f && !Burns(m.Fuel) && !CratesBurn(m, e.Recipe);
            if (stop.Length == 0 && fuel && !BagBurns(m, bag)) stop = "Needs fuel";
            if (stop.Length > 0)
            {
                e.Standing = RecipeStanding.Stopped;
                e.Lacks = stop;
            }
            else if (load || fuel)
            {
                e.Standing = RecipeStanding.AtHand;
                e.Lacks = load ? "" : "fuel";
            }
            else e.Standing = RecipeStanding.Ready;
        }

        private int InCrates(string item)
        {
            int n = 0;
            foreach (Structure c in _crates) n += c.Storage.Available(item);
            return n;
        }

        /// <summary>Whether the products fit, or what lies in their way goes into the crates.</summary>
        private bool HasRoom(MachineState m, RecipeDefinition r)
        {
            _products.Clear();
            foreach (ItemAmount a in r.Outputs) _products.Add(new ItemStack(a.ItemId, a.Quantity));
            if (m.Output.CanFitStacks(_products)) return true;
            for (int i = 0; i < m.Output.SlotCount; i++)
            {
                ItemStack st = m.Output.GetSlot(i);
                if (st.IsEmpty) continue;
                int room = 0;
                foreach (Structure c in _crates) room += c.Storage.SpaceFor(st.ItemId, st.State);
                if (room < st.Quantity) return false;
            }
            return _crates.Count > 0;
        }

        private bool Burns(Inventory fuel)
        {
            for (int i = 0; fuel != null && i < fuel.SlotCount; i++)
                if (Burns(fuel.GetSlot(i))) return true;
            return false;
        }

        private bool Burns(ItemStack st) => !st.IsEmpty && _s.Content.Items.Get(st.ItemId).BurnSeconds > 0f;

        /// <summary>Whether the backpack or a worn bag has fuel for the machine besides what the recipe being judged takes out of it.</summary>
        private bool BagBurns(MachineState m, Inventory bag)
        {
            for (int i = 0; i < bag.SlotsAtHand; i++)
            {
                ItemStack st = bag.GetSlot(i);
                if (Burns(st) && m.Fuel.Accepts(st.ItemId) && bag.Available(st.ItemId) > Outside(st.ItemId) - InCrates(st.ItemId)) return true;
            }
            return false;
        }

        /// <summary>How much of an item the recipe being judged still takes from outside the machine.</summary>
        private int Outside(string item)
        {
            foreach (ItemStack st in _outside)
                if (st.ItemId == item) return st.Quantity;
            return 0;
        }

        /// <summary>Whether the machine finds fuel in the crates after it has taken the ingredients for two goes.</summary>
        private bool CratesBurn(MachineState m, RecipeDefinition r)
        {
            foreach (Structure c in _crates)
                for (int i = 0; i < c.Storage.SlotCount; i++)
                {
                    ItemStack st = c.Storage.GetSlot(i);
                    if (!Burns(st) || !m.Fuel.Accepts(st.ItemId)) continue;
                    int taken = 0;
                    foreach (ItemAmount a in r.Inputs)
                        if (a.ItemId == st.ItemId) taken = System.Math.Max(0, a.Quantity * 2 - m.Input.Count(st.ItemId));
                    if (InCrates(st.ItemId) > taken) return true;
                }
            return false;
        }

        /// <summary>
        /// "Iron Ore ×3, Charcoal ×2 in 16 s". What is <paramref name="missing"/> comes first, between <paramref name="open"/> and
        /// <paramref name="close"/>, with how many more it takes: "Iron Ore ×3 (1 more), Charcoal ×2 in 16 s".
        /// </summary>
        public string Formula(RecipeDefinition r, List<ItemAmount> missing = null, string open = "", string close = "")
        {
            _words.Clear();
            for (int lacking = missing != null ? 1 : 0; lacking >= 0; lacking--)
                foreach (ItemAmount a in r.Inputs)
                {
                    int more = missing?.Find(m => m.ItemId == a.ItemId).Quantity ?? 0;
                    if (more > 0 != (lacking == 1)) continue;
                    if (_words.Length > 0) _words.Append(", ");
                    if (more > 0) _words.Append(open);
                    _words.Append(Names.Counted(a.Quantity, _s.Content.Items.NameOf(a.ItemId)));
                    if (more > 0 && more < a.Quantity) _words.Append(" (").Append(more).Append(" more)");
                    if (more > 0) _words.Append(close);
                }
            return _words.Append(_words.Length > 0 ? " in " : "In ").Append(r.Duration.ToString("0.#")).Append(" s").ToString();
        }

        private string Listed(List<ItemAmount> items)
        {
            _words.Clear();
            foreach (ItemAmount a in items)
            {
                if (_words.Length > 0) _words.Append(", ");
                _words.Append(Names.Counted(a.Quantity, _s.Content.Items.NameOf(a.ItemId)));
            }
            return _words.ToString();
        }

        /// <summary>The recipes that have all of <paramref name="words"/> (lower case, or null): what can start now first, what is not known yet last.</summary>
        public void Select(string[] words, List<RecipeEntry> into)
        {
            into.Clear();
            foreach (RecipeEntry e in _all)
            {
                if (words != null && !RecipeBook.Matches(e, words)) continue;
                e.Rank = (int)e.Standing;
                into.Add(e);
            }
            into.Sort((a, b) => a.Rank != b.Rank ? a.Rank.CompareTo(b.Rank) : a.Order.CompareTo(b.Order));
        }
    }
}
