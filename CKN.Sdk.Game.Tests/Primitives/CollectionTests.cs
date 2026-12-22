using CKN.Sdk.Primitives.Collections;

namespace CKN.Sdk.Game.Tests.Primitives;

public class CollectionTests
{
    private readonly struct Item : IComparable<Item>
    {
        public Item(int key, int order)
        {
            Key = key;
            Order = order;
        }

        public int Key { get; }

        public int Order { get; }

        public int CompareTo(Item other) => Key.CompareTo(other.Key);
    }

    private sealed class KeyComparer : IComparer<Item>
    {
        public int Compare(Item x, Item y) => x.Key.CompareTo(y.Key);
    }

    [Fact]
    public void StableSort_matches_linq_stable_order_for_every_overload()
    {
        var random = new System.Random(3001);
        foreach (int size in new[] { 0, 1, 2, 15, 16, 17, 31, 33, 100, 257, 1000, 2049 })
        {
            Item[] source = Enumerable.Range(0, size).Select(i => new Item(random.Next(0, System.Math.Max(1, size / 4)), i)).ToArray();
            Item[] expected = source.OrderBy(item => item.Key).ToArray();

            Item[] byComparison = (Item[])source.Clone();
            StableSort.Sort<Item>(byComparison, (x, y) => x.Key.CompareTo(y.Key));
            Item[] byComparer = (Item[])source.Clone();
            StableSort.Sort<Item>(byComparer, new KeyComparer());
            Item[] byComparable = (Item[])source.Clone();
            StableSort.Sort<Item>(byComparable);
            Item[] withScratch = (Item[])source.Clone();
            StableSort.Sort(withScratch.AsSpan(), new Item[size], new KeyComparer());

            foreach (Item[] actual in new[] { byComparison, byComparer, byComparable, withScratch })
            {
                Assert.Equal(expected.Select(i => (i.Key, i.Order)), actual.Select(i => (i.Key, i.Order)));
            }
        }
    }

    [Fact]
    public void StableSort_rejects_short_scratch_buffer()
    {
        var items = new int[20];
        Assert.Throws<ArgumentException>(() => StableSort.Sort(items.AsSpan(), new int[5], Comparer<int>.Default));
    }

    [Fact]
    public void SortedArrayDictionary_looks_up_and_enumerates_in_key_order()
    {
        var random = new System.Random(3002);
        int[] keys = Enumerable.Range(0, 500).Select(i => i * 3).OrderBy(_ => random.Next()).ToArray();
        var dictionary = new SortedArrayDictionary<int, string>(keys.Select(k => new KeyValuePair<int, string>(k, "v" + k)), Comparer<int>.Default);

        Assert.Equal(500, dictionary.Count);
        Assert.Equal(keys.OrderBy(k => k), dictionary.Keys.ToArray());
        Assert.Equal("v300", dictionary[300]);
        Assert.True(dictionary.TryGetValue(3, out string? three) && three == "v3");
        Assert.False(dictionary.TryGetValue(4, out _));
        Assert.True(dictionary.ContainsKey(0));
        Assert.False(dictionary.ContainsKey(1));
        Assert.Equal(~2, dictionary.IndexOfKey(4));
        Assert.Equal(1, dictionary.IndexOfKey(3));
        Assert.Equal(6, dictionary.KeyAt(2));
        Assert.Equal("v6", dictionary.ValueAt(2));
        Assert.Throws<KeyNotFoundException>(() => dictionary[1]);
        Assert.Equal(dictionary.Keys.ToArray(), dictionary.Select(pair => pair.Key).ToArray());
        IReadOnlyDictionary<int, string> readOnly = dictionary;
        Assert.Equal(500, readOnly.Keys.Count());
        Assert.Equal(500, readOnly.Values.Count());
        var enumerator = dictionary.GetEnumerator();
        Assert.True(enumerator.MoveNext());
        enumerator.Reset();
        Assert.True(enumerator.MoveNext());
        Assert.Equal(0, enumerator.Current.Key);
        enumerator.Dispose();
    }

    [Fact]
    public void SortedArrayDictionary_rejects_duplicate_keys()
    {
        var pairs = new[] { new KeyValuePair<int, int>(1, 1), new KeyValuePair<int, int>(1, 2) };
        Assert.Throws<ArgumentException>(() => new SortedArrayDictionary<int, int>(pairs, Comparer<int>.Default));
    }
}
