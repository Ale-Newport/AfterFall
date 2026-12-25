using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Afterfall.Core;
using Afterfall.Domain.World;

namespace Afterfall.Persistence
{
    /// <summary>
    /// A save's content cut loose from the running world, so it can be written while the game goes on.
    /// The mapper builds most of it afresh but hands over a few of the world's own objects (settings, needs,
    /// weather…); those are copied here. SaveCoverageTests checks that nothing is still shared.
    /// </summary>
    public static class DetachedSave
    {
        // The long lists, which the mapper makes from new objects all the way down. Everything else is copied,
        // so a member added to WorldDto or PlayerDto later is safe without anybody thinking of it.
        private static readonly HashSet<string> MadeFresh = new HashSet<string>(StringComparer.Ordinal)
        {
            nameof(WorldDto.Structures), nameof(WorldDto.PowerLinks), nameof(WorldDto.Nodes), nameof(WorldDto.Freight), nameof(WorldDto.FittedStores),
            nameof(WorldDto.Drops), nameof(WorldDto.Zombies), nameof(WorldDto.Jobs), nameof(WorldDto.WorkZones), nameof(WorldDto.SeededChunks),
            nameof(WorldDto.DormantChunks), nameof(WorldDto.SeededFloors), nameof(WorldDto.Vehicles), nameof(WorldDto.Corpses), nameof(WorldDto.Graves)
        };

        private static readonly PropertyInfo[] Members = typeof(WorldDto).GetProperties(BindingFlags.Public | BindingFlags.Instance);
        private static readonly MethodInfo Clone = typeof(object).GetMethod("MemberwiseClone", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly Dictionary<Type, FieldInfo[]> References = new Dictionary<Type, FieldInfo[]>();

        /// <summary>Takes the picture; on the thread that runs the simulation.</summary>
        public static SaveFile Capture(WorldState world, string slot, double playtimeSeconds)
        {
            SaveFile file = SaveSerializer.Capture(world, slot, playtimeSeconds);
            foreach (PropertyInfo p in Members)
            {
                if (MadeFresh.Contains(p.Name) || !p.CanWrite || IsValue(p.PropertyType)) continue;
                p.SetValue(file.World, Copy(p.GetValue(file.World)));
            }
            return file;
        }

        /// <summary>A copy that shares no object that could change with the original.</summary>
        internal static object Copy(object source)
        {
            if (source == null || IsValue(source.GetType())) return source;
            Type type = source.GetType();
            if (source is Array array)
            {
                var copied = (Array)array.Clone();
                if (!IsValue(type.GetElementType()))
                    for (int i = 0; i < copied.Length; i++) copied.SetValue(Copy(copied.GetValue(i)), i);
                return copied;
            }
            if (source is IDictionary map)
            {
                var copied = (IDictionary)Activator.CreateInstance(type);
                foreach (DictionaryEntry e in map) copied.Add(e.Key, Copy(e.Value));
                return copied;
            }
            if (source is IList list)
            {
                var copied = (IList)Activator.CreateInstance(type);
                foreach (object o in list) copied.Add(Copy(o));
                return copied;
            }
            // Sets of texts and numbers.
            if (source is IEnumerable) return Activator.CreateInstance(type, source);
            object clone = Clone.Invoke(source, null);
            foreach (FieldInfo f in ReferencesOf(type)) f.SetValue(clone, Copy(f.GetValue(clone)));
            return clone;
        }

        private static FieldInfo[] ReferencesOf(Type type)
        {
            if (References.TryGetValue(type, out FieldInfo[] known)) return known;
            var found = new List<FieldInfo>();
            for (Type t = type; t != null && t != typeof(object); t = t.BaseType)
                foreach (FieldInfo f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    if (!IsValue(f.FieldType)) found.Add(f);
            return References[type] = found.ToArray();
        }

        private static bool IsValue(Type t) => t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(Vec3) || t == typeof(EntityId) ||
            (Nullable.GetUnderlyingType(t) is Type inner && IsValue(inner));
    }
}
