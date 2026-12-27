using System;
using System.Threading;
using System.Threading.Tasks;

namespace CKN.Sdk.Messaging.Webhooks;

/// <summary>
/// Remembers accepted webhook signatures until their timestamp leaves the tolerance window, so that each signed
/// request is processed at most once.
/// </summary>
/// <remarks>
/// The default <see cref="InMemoryWebhookReplayCache"/> protects one process only. Deployments with more than one
/// instance behind a load balancer must register a shared implementation, for example one that uses an atomic
/// "set if not exists with expiry" command in a distributed cache.
/// </remarks>
public interface IWebhookReplayCache
{
    /// <summary>
    /// Records a signature that passed verification.
    /// </summary>
    /// <param name="signature">The verified signature, used as the cache key.</param>
    /// <param name="expiresAt">When the entry may be forgotten: the request timestamp plus the tolerance and one second for clock rounding.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>
    /// <see langword="true"/> when the signature is new; <see langword="false"/> when it was already recorded and has
    /// not expired (a replay), or when the cache cannot accept more entries (fail closed).
    /// </returns>
    ValueTask<bool> TryRegisterAsync(string signature, DateTimeOffset expiresAt, CancellationToken cancellationToken = default);
}
