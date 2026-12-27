using System;
using System.Buffers;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CKN.Sdk.Core.Events;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CKN.Sdk.Messaging.Webhooks;

/// <summary>
/// Maps webhook endpoints that verify the sender's signature before publishing to the event bus.
/// </summary>
public static class WebhookEndpointExtensions
{
    private const string LoggerCategory = "CKN.Sdk.Messaging.Webhooks";
    private const int ReadChunkBytes = 16 * 1024;

    /// <summary>
    /// Maps a POST endpoint that verifies the signed request (see <see cref="WebhookSignature"/>), deserializes the
    /// body and publishes it as an integration event.
    /// </summary>
    /// <typeparam name="TIntegrationEvent">The type of the integration event in the request body.</typeparam>
    /// <param name="endpoints">The endpoint route builder.</param>
    /// <param name="pattern">The route pattern.</param>
    /// <param name="optionsName">
    /// The sender name registered with <see cref="WebhookServiceCollectionExtensions"/>; <see langword="null"/> uses
    /// the unnamed default options.
    /// </param>
    /// <returns>The endpoint convention builder.</returns>
    /// <exception cref="InvalidOperationException">
    /// Signature verification is not registered or the sender's settings are invalid (for example, no secret). The
    /// error is raised while the application maps its endpoints, so a misconfigured endpoint never accepts traffic.
    /// </exception>
    /// <remarks>
    /// Responses: 200 when the event was published; 401 with a generic problem for any unsigned, invalid, expired or
    /// replayed request (the reason is logged, never returned); 413 when the body is larger than
    /// <see cref="WebhookSignatureOptions.MaxBodyBytes"/>; 400 when a correctly signed body is not a valid event.
    /// </remarks>
    public static IEndpointConventionBuilder MapCknWebhook<TIntegrationEvent>(this IEndpointRouteBuilder endpoints, string pattern, string? optionsName = null)
        where TIntegrationEvent : IIntegrationEvent
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        ArgumentException.ThrowIfNullOrEmpty(pattern);

        var name = optionsName ?? Options.DefaultName;
        EnsureConfigured(endpoints.ServiceProvider, name);

        return endpoints.MapPost(pattern, (RequestDelegate)(context => HandleAsync<TIntegrationEvent>(context, name)));
    }

    private static void EnsureConfigured(IServiceProvider services, string name)
    {
        if (services.GetService<WebhookSignatureVerifier>() is null)
        {
            throw new InvalidOperationException(
                "Webhook signature verification is not registered. Call services.AddCknWebhookSignatures(...) before mapping webhook endpoints.");
        }

        WebhookSignatureOptions options;
        try
        {
            options = services.GetRequiredService<IOptionsMonitor<WebhookSignatureOptions>>().Get(name);
        }
        catch (OptionsValidationException ex)
        {
            throw new InvalidOperationException($"Webhook signature options '{name}' are invalid: {string.Join(" ", ex.Failures)}", ex);
        }

        var errors = options.GetValidationErrors();
        if (errors.Count > 0)
        {
            throw new InvalidOperationException($"Webhook signature options '{name}' are invalid: {string.Join(" ", errors)}");
        }
    }

    private static async Task HandleAsync<TIntegrationEvent>(HttpContext context, string optionsName)
        where TIntegrationEvent : IIntegrationEvent
    {
        var services = context.RequestServices;
        var options = services.GetRequiredService<IOptionsMonitor<WebhookSignatureOptions>>().Get(optionsName);
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(LoggerCategory);
        var cancellationToken = context.RequestAborted;

        var bufferedBody = await ReadBodyAsync(context.Request, options.MaxBodyBytes, cancellationToken).ConfigureAwait(false);
        if (bufferedBody is not { } body)
        {
            logger.LogWarning("Webhook {Sender} rejected: the body is larger than {Limit} bytes.", optionsName, options.MaxBodyBytes);
            await Results.Problem(statusCode: StatusCodes.Status413PayloadTooLarge, title: "Payload too large.")
                .ExecuteAsync(context).ConfigureAwait(false);
            return;
        }

        // StringValues.ToString() joins repeated headers with commas, which then fails parsing; that is intended.
        var signature = context.Request.Headers[options.SignatureHeaderName].ToString();
        var timestamp = context.Request.Headers[options.TimestampHeaderName].ToString();
        var verifier = services.GetRequiredService<WebhookSignatureVerifier>();
        var result = await verifier.VerifyAsync(body, signature, timestamp, options, cancellationToken).ConfigureAwait(false);

        if (result != WebhookVerificationResult.Valid)
        {
            logger.LogWarning("Webhook {Sender} rejected: {Reason}.", optionsName, result);
            await Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Webhook rejected.")
                .ExecuteAsync(context).ConfigureAwait(false);
            return;
        }

        TIntegrationEvent? integrationEvent;
        try
        {
            integrationEvent = JsonSerializer.Deserialize<TIntegrationEvent>(body.Span);
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "Webhook {Sender} rejected: the signed body is not a valid {EventType}.", optionsName, typeof(TIntegrationEvent).Name);
            integrationEvent = default;
        }

        if (integrationEvent is null)
        {
            await Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid webhook payload.")
                .ExecuteAsync(context).ConfigureAwait(false);
            return;
        }

        await services.GetRequiredService<IEventBus>().PublishAsync(integrationEvent, cancellationToken).ConfigureAwait(false);
        await Results.Ok().ExecuteAsync(context).ConfigureAwait(false);
    }

    /// <summary>
    /// Reads the whole body, or returns <see langword="null"/> as soon as it exceeds <paramref name="limit"/>.
    /// The signature covers the exact bytes, so the body must be buffered before it is verified.
    /// </summary>
    private static async Task<ReadOnlyMemory<byte>?> ReadBodyAsync(HttpRequest request, int limit, CancellationToken cancellationToken)
    {
        if (request.ContentLength > limit)
        {
            return null;
        }

        using var buffer = new MemoryStream((int)Math.Min(request.ContentLength ?? ReadChunkBytes, limit));
        var chunk = ArrayPool<byte>.Shared.Rent(ReadChunkBytes);
        try
        {
            int read;
            while ((read = await request.Body.ReadAsync(chunk.AsMemory(0, ReadChunkBytes), cancellationToken).ConfigureAwait(false)) > 0)
            {
                if (buffer.Length + read > limit)
                {
                    return null;
                }

                buffer.Write(chunk, 0, read);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(chunk);
        }

        return buffer.ToArray();
    }
}
