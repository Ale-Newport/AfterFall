using System;
using System.Collections.Generic;
using Unity.Collections.LowLevel.Unsafe;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The arrays meshes are put together in, handed from one to the next: streets and buildings are made all the time
    /// while the player moves, and new arrays for each would keep the garbage collector busy. For any thread.
    /// </summary>
    internal static class MeshBuffers
    {
        /// <summary>How much may lie here unused. What comes back beyond it goes to the collector.</summary>
        internal const long Most = 96L << 20;

        private const int Smallest = 6, Sizes = 25;
        private static readonly object Door = new object();

        /// <summary>Bytes lying unused, and arrays that had to be made because none of their size lay here.</summary>
        internal static long Held { get; private set; }
        internal static int Made { get; private set; }

        private static class Shelf<T> where T : struct
        {
            internal static readonly Stack<T[]>[] BySize = new Stack<T[]>[Sizes];
            internal static readonly int Bytes = UnsafeUtility.SizeOf<T>();
        }

        /// <summary>An array of at least <paramref name="count"/> elements, with whatever its last user left in it.</summary>
        internal static T[] Rent<T>(int count) where T : struct
        {
            int size = Smallest;
            while (1 << size < count) size++;
            if (size < Sizes)
                lock (Door)
                {
                    Stack<T[]> shelf = Shelf<T>.BySize[size];
                    if (shelf != null && shelf.Count > 0)
                    {
                        Held -= (long)Shelf<T>.Bytes << size;
                        return shelf.Pop();
                    }
                    Made++;
                }
            return new T[1 << size];
        }

        /// <summary>Gives an array back; whoever had it must not use it any more.</summary>
        internal static void Return<T>(ref T[] array) where T : struct
        {
            T[] back = array;
            array = Array.Empty<T>();
            if (back == null || back.Length == 0) return;
            int size = Smallest;
            while (1 << size < back.Length) size++;
            if (size >= Sizes || 1 << size != back.Length) return;
            long bytes = (long)Shelf<T>.Bytes << size;
            lock (Door)
            {
                if (Held + bytes > Most) return;
                Held += bytes;
                (Shelf<T>.BySize[size] ??= new Stack<T[]>()).Push(back);
            }
        }

        /// <summary>Makes room for <paramref name="count"/> elements and keeps the first <paramref name="used"/>.</summary>
        internal static void Grow<T>(ref T[] array, int used, int count) where T : struct
        {
            T[] larger = Rent<T>(count);
            Array.Copy(array, larger, used);
            Return(ref array);
            array = larger;
        }
    }
}
