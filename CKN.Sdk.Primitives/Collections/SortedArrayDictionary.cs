using System;
using System.Collections;
using System.Collections.Generic;

namespace CKN.Sdk.Primitives.Collections
{
    /// <summary>
    /// An immutable map stored as two sorted arrays. Lookups are binary searches and enumeration always runs in key
    /// order, so iterating it can never introduce run-to-run or runtime-to-runtime differences (DET-05).
    /// </summary>
    /// <typeparam name="TKey">Key type.</typeparam>
    /// <typeparam name="TValue">Value type.</typeparam>
    /// <remarks>
    /// Intended for static data that is built once and read many times (rules tables, registries). Building is
    /// O(n log n); duplicate keys are rejected.
    /// </remarks>
    public sealed class SortedArrayDictionary<TKey, TValue> : IReadOnlyDictionary<TKey, TValue>
    {
        private readonly TKey[] _keys;
        private readonly TValue[] _values;
        private readonly IComparer<TKey> _comparer;

        /// <summary>Builds the map.</summary>
        /// <param name="items">Key-value pairs in any order.</param>
        /// <param name="comparer">Total order over the keys.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ArgumentException">Two items have equal keys.</exception>
        public SortedArrayDictionary(IEnumerable<KeyValuePair<TKey, TValue>> items, IComparer<TKey> comparer)
        {
            Guard.NotNull(items, nameof(items));
            _comparer = Guard.NotNull(comparer, nameof(comparer));

            var pairs = new List<KeyValuePair<TKey, TValue>>(items);
            KeyValuePair<TKey, TValue>[] array = pairs.ToArray();
            StableSort.Sort(array.AsSpan(), new KeyComparer(comparer));

            _keys = new TKey[array.Length];
            _values = new TValue[array.Length];
            for (int i = 0; i < array.Length; i++)
            {
                if (i > 0 && comparer.Compare(array[i - 1].Key, array[i].Key) == 0)
                {
                    throw new ArgumentException("Duplicate key: " + array[i].Key, nameof(items));
                }

                _keys[i] = array[i].Key;
                _values[i] = array[i].Value;
            }
        }

        /// <summary>Number of entries.</summary>
        public int Count => _keys.Length;

        /// <summary>Keys in ascending order.</summary>
        public ReadOnlySpan<TKey> Keys => _keys;

        /// <summary>Values in key order.</summary>
        public ReadOnlySpan<TValue> Values => _values;

        IEnumerable<TKey> IReadOnlyDictionary<TKey, TValue>.Keys => _keys;

        IEnumerable<TValue> IReadOnlyDictionary<TKey, TValue>.Values => _values;

        /// <summary>Gets the value for <paramref name="key"/>.</summary>
        /// <exception cref="KeyNotFoundException">The key is not present.</exception>
        public TValue this[TKey key]
        {
            get
            {
                int index = IndexOfKey(key);
                if (index < 0)
                {
                    throw new KeyNotFoundException("Key not found: " + key);
                }

                return _values[index];
            }
        }

        /// <summary>Returns the key at position <paramref name="index"/> (ascending order).</summary>
        public TKey KeyAt(int index) => _keys[index];

        /// <summary>Returns the value at position <paramref name="index"/>.</summary>
        public TValue ValueAt(int index) => _values[index];

        /// <summary>Finds the position of <paramref name="key"/>.</summary>
        /// <returns>The index, or the bitwise complement of the insertion point when the key is absent.</returns>
        public int IndexOfKey(TKey key)
        {
            int low = 0;
            int high = _keys.Length - 1;
            while (low <= high)
            {
                int mid = low + ((high - low) >> 1);
                int order = _comparer.Compare(_keys[mid], key);
                if (order == 0)
                {
                    return mid;
                }

                if (order < 0)
                {
                    low = mid + 1;
                }
                else
                {
                    high = mid - 1;
                }
            }

            return ~low;
        }

        /// <summary><see langword="true"/> when the map contains <paramref name="key"/>.</summary>
        public bool ContainsKey(TKey key) => IndexOfKey(key) >= 0;

        /// <summary>Gets the value for <paramref name="key"/>.</summary>
        public bool TryGetValue(TKey key, out TValue value)
        {
            int index = IndexOfKey(key);
            if (index >= 0)
            {
                value = _values[index];
                return true;
            }

            value = default!;
            return false;
        }

        /// <summary>Returns an enumerator over the entries in key order.</summary>
        public Enumerator GetEnumerator() => new Enumerator(this);

        IEnumerator<KeyValuePair<TKey, TValue>> IEnumerable<KeyValuePair<TKey, TValue>>.GetEnumerator() => GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        /// <summary>Allocation-free enumerator in key order.</summary>
        public struct Enumerator : IEnumerator<KeyValuePair<TKey, TValue>>
        {
            private readonly SortedArrayDictionary<TKey, TValue> _map;
            private int _index;

            internal Enumerator(SortedArrayDictionary<TKey, TValue> map)
            {
                _map = map;
                _index = -1;
            }

            /// <inheritdoc />
            public KeyValuePair<TKey, TValue> Current => new KeyValuePair<TKey, TValue>(_map._keys[_index], _map._values[_index]);

            object IEnumerator.Current => Current;

            /// <inheritdoc />
            public bool MoveNext() => ++_index < _map._keys.Length;

            /// <inheritdoc />
            public void Reset() => _index = -1;

            /// <inheritdoc />
            public void Dispose()
            {
            }
        }

        private readonly struct KeyComparer : IComparer<KeyValuePair<TKey, TValue>>
        {
            private readonly IComparer<TKey> _comparer;

            public KeyComparer(IComparer<TKey> comparer)
            {
                _comparer = comparer;
            }

            public int Compare(KeyValuePair<TKey, TValue> x, KeyValuePair<TKey, TValue> y) => _comparer.Compare(x.Key, y.Key);
        }
    }
}
