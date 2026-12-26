using System;
using System.Globalization;

namespace Afterfall.Core
{
    /// <summary>
    /// Stable identity for every persistent runtime entity (structures, inventories,
    /// resource nodes, drops, zombies...). Values are allocated by <see cref="IdAllocator"/>
    /// and saved verbatim, so relationships survive save/load without object references.
    /// </summary>
    [Serializable]
    public readonly struct EntityId : IEquatable<EntityId>, IComparable<EntityId>
    {
        public static readonly EntityId None = new EntityId(0);

        public readonly long Value;

        public EntityId(long value)
        {
            Value = value;
        }

        public bool IsValid => Value > 0;

        public bool Equals(EntityId other) => Value == other.Value;
        public override bool Equals(object obj) => obj is EntityId other && Equals(other);
        public override int GetHashCode() => Value.GetHashCode();
        public int CompareTo(EntityId other) => Value.CompareTo(other.Value);
        public override string ToString() => "#" + Value.ToString(CultureInfo.InvariantCulture);

        public static bool operator ==(EntityId a, EntityId b) => a.Value == b.Value;
        public static bool operator !=(EntityId a, EntityId b) => a.Value != b.Value;
    }

    /// <summary>Monotonic, saveable id source. Never reuses ids within a world.</summary>
    public sealed class IdAllocator
    {
        private long _next;

        public IdAllocator(long next = 1)
        {
            _next = next < 1 ? 1 : next;
        }

        /// <summary>The value that the next call to <see cref="Allocate"/> will return. Persisted.</summary>
        public long NextValue => _next;

        public EntityId Allocate() => new EntityId(_next++);

        /// <summary>Ensures ids loaded from a save are never handed out again.</summary>
        public void EnsureAbove(EntityId id)
        {
            if (id.Value >= _next && !IsKeyed(id)) _next = id.Value + 1;
        }

        /// <summary>From here on ids are not counted: they follow from a key. Counting never comes near.</summary>
        private const long FirstKeyed = 1L << 48;

        public static bool IsKeyed(EntityId id) => id.Value >= FirstKeyed;

        /// <summary>Whether an id can be somebody's: handed out already, or one that follows from a key.</summary>
        public bool Knows(EntityId id) => id.Value < _next || IsKeyed(id);

        /// <summary>
        /// The id of something that was added to generated places later. It uses up none of the counted ones, so whoever is made
        /// after it keeps the id, and the looks and habits that follow from it. <paramref name="part"/> (0 to 7) is the thing
        /// itself or one of its inventories.
        /// </summary>
        public static EntityId Keyed(string key, int part) =>
            new EntityId(FirstKeyed + (long)(DeterministicRandom.Derive(0, "id:" + key).NextULong() >> 20) * 8 + part);
    }
}
