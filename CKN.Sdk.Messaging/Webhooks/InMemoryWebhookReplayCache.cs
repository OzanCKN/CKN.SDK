using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace CKN.Sdk.Messaging.Webhooks;

/// <summary>
/// A bounded, thread-safe, single-process <see cref="IWebhookReplayCache"/>.
/// </summary>
/// <remarks>
/// Entries are kept in a dictionary for lookup and in a priority queue ordered by expiry, so expired entries are
/// removed in O(log n) each on the next insert. Only signatures that passed verification reach the cache, so an
/// attacker without the secret cannot fill it. When it is full, new signatures are refused (fail closed) rather than
/// forgetting entries that could then be replayed.
/// </remarks>
public sealed class InMemoryWebhookReplayCache : IWebhookReplayCache
{
    /// <summary>The default number of entries: about 330 accepted webhooks per second for a 5-minute window.</summary>
    public const int DefaultCapacity = 100_000;

    private readonly Dictionary<string, DateTimeOffset> _entries = new(StringComparer.Ordinal);
    private readonly PriorityQueue<string, DateTimeOffset> _expiryQueue = new();
    private readonly object _gate = new();
    private readonly TimeProvider _timeProvider;
    private readonly int _capacity;

    /// <summary>
    /// Initializes a new instance with <see cref="DefaultCapacity"/>.
    /// </summary>
    /// <param name="timeProvider">The clock used to drop expired entries.</param>
    public InMemoryWebhookReplayCache(TimeProvider timeProvider)
        : this(timeProvider, DefaultCapacity)
    {
    }

    /// <summary>
    /// Initializes a new instance.
    /// </summary>
    /// <param name="timeProvider">The clock used to drop expired entries.</param>
    /// <param name="capacity">The largest number of entries held at the same time.</param>
    public InMemoryWebhookReplayCache(TimeProvider timeProvider, int capacity)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);

        _timeProvider = timeProvider;
        _capacity = capacity;
    }

    /// <summary>Gets the number of entries currently held, including expired ones not yet removed.</summary>
    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _entries.Count;
            }
        }
    }

    /// <inheritdoc />
    public ValueTask<bool> TryRegisterAsync(string signature, DateTimeOffset expiresAt, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(signature);

        lock (_gate)
        {
            RemoveExpired(_timeProvider.GetUtcNow());

            if (_entries.ContainsKey(signature) || _entries.Count >= _capacity)
            {
                return new ValueTask<bool>(false);
            }

            _entries.Add(signature, expiresAt);
            _expiryQueue.Enqueue(signature, expiresAt);
            return new ValueTask<bool>(true);
        }
    }

    private void RemoveExpired(DateTimeOffset now)
    {
        while (_expiryQueue.TryPeek(out var signature, out var expiresAt) && expiresAt <= now)
        {
            _expiryQueue.Dequeue();
            _entries.Remove(signature);
        }
    }
}
