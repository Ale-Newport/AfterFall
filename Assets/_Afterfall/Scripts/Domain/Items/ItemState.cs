using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Afterfall.Domain.Items
{
    public enum CookState
    {
        Raw,
        Cooked,
        Burnt
    }

    /// <summary>
    /// What makes one item different from another of the same definition: when it was made (food spoils
    /// from then), whether it is cooked, the fluid in it, how wet or dirty it is, what a bag holds, a name,
    /// how often it was mended. Immutable: every change returns a new state, so copies of an
    /// <see cref="ItemStack"/> never share a mutable object. Null means the default (fresh, raw, empty, dry, clean).
    /// <para>
    /// Stacks merge only when their <see cref="StackKey"/> matches; the creation time is not part of the key:
    /// merged food takes the quantity-weighted average age, as many survival games do.
    /// </para>
    /// </summary>
    public sealed class ItemState
    {
        /// <summary>Game hours (<see cref="ItemClock"/>) when it was made, picked or found; NaN = not recorded.</summary>
        public double Created { get; }

        public CookState Cook { get; }

        /// <summary>Fluid id held (<c>fluids.json</c>), null when empty.</summary>
        public string Fluid { get; }

        public int FluidMl { get; }

        /// <summary>0..1 wetness of clothing.</summary>
        public float Wet { get; }

        /// <summary>0..1 dirt and blood on clothing.</summary>
        public float Dirt { get; }

        /// <summary>What a bag or case holds; null when empty.</summary>
        public IReadOnlyList<ItemStack> Contents { get; }

        /// <summary>A name the player gave it; null for none.</summary>
        public string Name { get; }

        /// <summary>Times it was mended (each repair restores less).</summary>
        public int Repairs { get; }

        private string _key;

        public ItemState(double created = double.NaN, CookState cook = CookState.Raw, string fluid = null, int fluidMl = 0,
            float wet = 0f, float dirt = 0f, IReadOnlyList<ItemStack> contents = null, string name = null, int repairs = 0)
        {
            Created = created;
            Cook = cook;
            Fluid = string.IsNullOrEmpty(fluid) || fluidMl <= 0 ? null : fluid;
            FluidMl = Fluid == null ? 0 : fluidMl;
            Wet = Clamp01(wet);
            Dirt = Clamp01(dirt);
            Contents = contents == null || contents.Count == 0 || AllEmpty(contents) ? null : Compact(contents);
            Name = string.IsNullOrEmpty(name) ? null : name;
            Repairs = Math.Max(0, repairs);
        }

        public static readonly ItemState Default = new ItemState();

        public bool HasCreated => !double.IsNaN(Created);
        public bool HasFluid => Fluid != null && FluidMl > 0;
        public bool HasContents => Contents != null;

        /// <summary>True when nothing distinguishes it from a plain item (it can be stored as null).</summary>
        public bool IsDefault => !HasCreated && Cook == CookState.Raw && !HasFluid && Wet <= 0f && Dirt <= 0f && !HasContents && Name == null && Repairs == 0;

        public ItemState WithCreated(double hours) => new ItemState(hours, Cook, Fluid, FluidMl, Wet, Dirt, Contents, Name, Repairs);
        public ItemState WithCook(CookState cook) => new ItemState(Created, cook, Fluid, FluidMl, Wet, Dirt, Contents, Name, Repairs);
        public ItemState WithFluid(string fluid, int ml) => new ItemState(Created, Cook, fluid, ml, Wet, Dirt, Contents, Name, Repairs);
        public ItemState WithWet(float wet) => new ItemState(Created, Cook, Fluid, FluidMl, wet, Dirt, Contents, Name, Repairs);
        public ItemState WithDirt(float dirt) => new ItemState(Created, Cook, Fluid, FluidMl, Wet, dirt, Contents, Name, Repairs);
        public ItemState WithContents(IReadOnlyList<ItemStack> contents) => new ItemState(Created, Cook, Fluid, FluidMl, Wet, Dirt, contents, Name, Repairs);
        public ItemState WithName(string name) => new ItemState(Created, Cook, Fluid, FluidMl, Wet, Dirt, Contents, name, Repairs);
        public ItemState WithRepairs(int repairs) => new ItemState(Created, Cook, Fluid, FluidMl, Wet, Dirt, Contents, Name, repairs);

        /// <summary>Null for the default state, so plain items stay plain in saves and comparisons.</summary>
        public static ItemState Normalize(ItemState s) => s == null || s.IsDefault ? null : s;

        /// <summary>
        /// What must match for two stacks to merge (everything but the creation time). Wetness and dirt are
        /// compared in tenths so a damp shirt does not refuse to stack over a rounding difference.
        /// </summary>
        public static string StackKey(ItemState s)
        {
            if (s == null) return "";
            if (s._key != null) return s._key;
            var b = new StringBuilder();
            if (s.Cook != CookState.Raw) b.Append('c').Append((int)s.Cook);
            if (s.HasFluid) b.Append('f').Append(s.Fluid).Append(':').Append(s.FluidMl);
            int wet = (int)Math.Round(s.Wet * 10f), dirt = (int)Math.Round(s.Dirt * 10f);
            if (wet > 0) b.Append('w').Append(wet);
            if (dirt > 0) b.Append('d').Append(dirt);
            if (s.Name != null) b.Append('n').Append(s.Name.Length).Append(':').Append(s.Name);
            if (s.Repairs > 0) b.Append('r').Append(s.Repairs);
            if (s.HasContents) b.Append("#bag"); // never equal in practice: containers do not stack
            s._key = b.ToString();
            return s._key;
        }

        /// <summary>
        /// The state of <paramref name="qa"/> units of <paramref name="a"/> merged with <paramref name="qb"/> of
        /// <paramref name="b"/> (same <see cref="StackKey"/>): the creation time is the quantity-weighted average.
        /// </summary>
        public static ItemState Merge(ItemState a, int qa, ItemState b, int qb)
        {
            if (a == null && b == null) return null;
            ItemState basis = a ?? b;
            double ca = a?.Created ?? double.NaN, cb = b?.Created ?? double.NaN;
            double created;
            if (double.IsNaN(ca)) created = cb;
            else if (double.IsNaN(cb)) created = ca;
            else created = (ca * Math.Max(0, qa) + cb * Math.Max(0, qb)) / Math.Max(1, qa + qb);
            return Normalize(basis.WithCreated(created));
        }

        public override string ToString()
        {
            var b = new StringBuilder();
            if (HasCreated) b.Append("made ").Append(Created.ToString("0.##", CultureInfo.InvariantCulture)).Append("h ");
            if (Cook != CookState.Raw) b.Append(Cook).Append(' ');
            if (HasFluid) b.Append(FluidMl).Append("ml ").Append(Fluid).Append(' ');
            if (Wet > 0f) b.Append("wet ").Append(Wet.ToString("0.##", CultureInfo.InvariantCulture)).Append(' ');
            if (Dirt > 0f) b.Append("dirt ").Append(Dirt.ToString("0.##", CultureInfo.InvariantCulture)).Append(' ');
            if (HasContents) b.Append(Contents.Count).Append(" stacks inside ");
            if (Name != null) b.Append('"').Append(Name).Append("\" ");
            if (Repairs > 0) b.Append("mended ").Append(Repairs).Append(' ');
            return b.ToString().TrimEnd();
        }

        private static float Clamp01(float v) => float.IsNaN(v) ? 0f : v < 0f ? 0f : v > 1f ? 1f : v;

        private static bool AllEmpty(IReadOnlyList<ItemStack> stacks)
        {
            foreach (ItemStack s in stacks)
                if (!s.IsEmpty) return false;
            return true;
        }

        private static IReadOnlyList<ItemStack> Compact(IReadOnlyList<ItemStack> stacks)
        {
            // Keep slot positions (a bag shows its items where they were put): copy, empties included.
            var copy = new ItemStack[stacks.Count];
            for (int i = 0; i < stacks.Count; i++) copy[i] = stacks[i].IsEmpty ? ItemStack.Empty : stacks[i];
            return Array.AsReadOnly(copy);
        }
    }

    /// <summary>The state of a newly made or found item (a bottle of water starts full).</summary>
    public static class NewItems
    {
        public static ItemState StateOf(ItemDefinition def) => FluidRules.InitialState(def);
    }

    /// <summary>
    /// The game time used to date items as they are made, picked or found (perishable food). The session sets it
    /// every frame; it is per thread so parallel simulations (tests) never share it.
    /// </summary>
    public static class ItemClock
    {
        [ThreadStatic] private static double _now;

        /// <summary>Current game time in hours since the start of the game.</summary>
        public static double Now
        {
            get => _now;
            set => _now = value;
        }
    }
}
