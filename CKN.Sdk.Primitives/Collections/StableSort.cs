using System;
using System.Buffers;
using System.Collections.Generic;

namespace CKN.Sdk.Primitives.Collections
{
    /// <summary>
    /// A stable sort (equal elements keep their input order) with one fixed algorithm, so the result is identical on
    /// every runtime.
    /// </summary>
    /// <remarks>
    /// Why not <c>Array.Sort</c>: it is unstable, and .NET, Mono and IL2CPP ship different
    /// implementations, so elements that compare equal can end up in a different order on different machines. In a
    /// lockstep simulation that is a desync (DET-05). This sort uses insertion sort for runs of 16 elements and a
    /// bottom-up merge sort above that: O(n log n) time, no recursion, and no allocation when the caller passes a
    /// scratch buffer.
    /// </remarks>
    public static class StableSort
    {
        private const int RunLength = 16;

        /// <summary>Sorts <paramref name="items"/> using <paramref name="scratch"/> as temporary storage.</summary>
        /// <typeparam name="T">Element type.</typeparam>
        /// <typeparam name="TComparer">Comparer type; pass a struct comparer for the fastest code.</typeparam>
        /// <param name="items">Elements to sort in place.</param>
        /// <param name="scratch">Temporary storage, at least as long as <paramref name="items"/>.</param>
        /// <param name="comparer">Comparison; it must be consistent (a total preorder).</param>
        /// <exception cref="ArgumentException"><paramref name="scratch"/> is shorter than <paramref name="items"/>.</exception>
        public static void Sort<T, TComparer>(Span<T> items, Span<T> scratch, TComparer comparer)
            where TComparer : IComparer<T>
        {
            int count = items.Length;
            if (scratch.Length < count)
            {
                throw new ArgumentException("The scratch buffer must be at least as long as the items.", nameof(scratch));
            }

            if (count < 2)
            {
                return;
            }

            for (int start = 0; start < count; start += RunLength)
            {
                int length = count - start < RunLength ? count - start : RunLength;
                InsertionSort(items.Slice(start, length), comparer);
            }

            if (count <= RunLength)
            {
                return;
            }

            Span<T> source = items;
            Span<T> target = scratch.Slice(0, count);
            bool sortedInScratch = false;
            for (int width = RunLength; width < count; width *= 2)
            {
                for (int left = 0; left < count; left += 2 * width)
                {
                    int middle = left + width < count ? left + width : count;
                    int right = left + (2 * width) < count ? left + (2 * width) : count;
                    Merge(source, left, middle, right, target, comparer);
                }

                Span<T> swap = source;
                source = target;
                target = swap;
                sortedInScratch = !sortedInScratch;
            }

            if (sortedInScratch)
            {
                source.CopyTo(items);
            }
        }

        /// <summary>Sorts <paramref name="items"/> with a pooled scratch buffer.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="comparer"/> is null.</exception>
        public static void Sort<T>(Span<T> items, IComparer<T> comparer)
        {
            Guard.NotNull(comparer, nameof(comparer));
            SortPooled(items, comparer);
        }

        /// <summary>Sorts <paramref name="items"/> with a comparison delegate and a pooled scratch buffer.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="comparison"/> is null.</exception>
        public static void Sort<T>(Span<T> items, Comparison<T> comparison)
        {
            Guard.NotNull(comparison, nameof(comparison));
            SortPooled(items, new ComparisonComparer<T>(comparison));
        }

        /// <summary>Sorts <paramref name="items"/> by their natural order with a pooled scratch buffer.</summary>
        public static void Sort<T>(Span<T> items)
            where T : IComparable<T>
        {
            SortPooled(items, default(NaturalComparer<T>));
        }

        private static void SortPooled<T, TComparer>(Span<T> items, TComparer comparer)
            where TComparer : IComparer<T>
        {
            if (items.Length <= RunLength)
            {
                InsertionSort(items, comparer);
                return;
            }

            T[] rented = ArrayPool<T>.Shared.Rent(items.Length);
            try
            {
                Sort(items, rented.AsSpan(0, items.Length), comparer);
            }
            finally
            {
                // Clear so the pool does not keep references alive.
                Array.Clear(rented, 0, items.Length);
                ArrayPool<T>.Shared.Return(rented);
            }
        }

        private static void InsertionSort<T, TComparer>(Span<T> items, TComparer comparer)
            where TComparer : IComparer<T>
        {
            for (int i = 1; i < items.Length; i++)
            {
                T current = items[i];
                int j = i - 1;
                while (j >= 0 && comparer.Compare(items[j], current) > 0)
                {
                    items[j + 1] = items[j];
                    j--;
                }

                items[j + 1] = current;
            }
        }

        private static void Merge<T, TComparer>(Span<T> source, int left, int middle, int right, Span<T> target, TComparer comparer)
            where TComparer : IComparer<T>
        {
            if (middle >= right || comparer.Compare(source[middle - 1], source[middle]) <= 0)
            {
                // The halves are already in order (or there is no right half): copy unchanged.
                source.Slice(left, right - left).CopyTo(target.Slice(left));
                return;
            }

            int i = left;
            int j = middle;
            int k = left;
            while (i < middle && j < right)
            {
                // Take from the right only when strictly smaller: this is what makes the sort stable.
                if (comparer.Compare(source[j], source[i]) < 0)
                {
                    target[k++] = source[j++];
                }
                else
                {
                    target[k++] = source[i++];
                }
            }

            while (i < middle)
            {
                target[k++] = source[i++];
            }

            while (j < right)
            {
                target[k++] = source[j++];
            }
        }

        private readonly struct ComparisonComparer<T> : IComparer<T>
        {
            private readonly Comparison<T> _comparison;

            public ComparisonComparer(Comparison<T> comparison)
            {
                _comparison = comparison;
            }

            public int Compare(T x, T y) => _comparison(x, y);
        }

        private readonly struct NaturalComparer<T> : IComparer<T>
            where T : IComparable<T>
        {
            public int Compare(T x, T y) => x.CompareTo(y);
        }
    }
}
