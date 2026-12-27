using System;
using System.Linq;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace CKN.Sdk.Messaging.Webhooks;

/// <summary>
/// Registers webhook signature verification.
/// </summary>
public static class WebhookServiceCollectionExtensions
{
    /// <summary>
    /// Registers verification for one webhook sender and binds its settings from configuration.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="name">The sender name; pass the same name to <c>MapCknWebhook</c> or <see cref="IWebhookReceiver"/>.</param>
    /// <param name="configuration">The configuration section with the <see cref="WebhookSignatureOptions"/> values.</param>
    /// <returns>The options builder, for further configuration.</returns>
    /// <remarks>The settings are validated when the host starts; a missing or short secret stops the application.</remarks>
    public static OptionsBuilder<WebhookSignatureOptions> AddCknWebhookSignatures(this IServiceCollection services, string name, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return AddCore(services, name).Bind(configuration);
    }

    /// <summary>
    /// Registers verification for one webhook sender and configures its settings in code.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="name">The sender name; pass the same name to <c>MapCknWebhook</c> or <see cref="IWebhookReceiver"/>.</param>
    /// <param name="configure">Sets the <see cref="WebhookSignatureOptions"/> values. Read the secret from a secret store; never write it in code.</param>
    /// <returns>The options builder, for further configuration.</returns>
    /// <remarks>The settings are validated when the host starts; a missing or short secret stops the application.</remarks>
    public static OptionsBuilder<WebhookSignatureOptions> AddCknWebhookSignatures(this IServiceCollection services, string name, Action<WebhookSignatureOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        return AddCore(services, name).Configure(configure);
    }

    private static OptionsBuilder<WebhookSignatureOptions> AddCore(IServiceCollection services, string name)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(name);

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IWebhookReplayCache>(sp => new InMemoryWebhookReplayCache(sp.GetRequiredService<TimeProvider>()));
        services.TryAddSingleton<WebhookSignatureVerifier>();
        services.TryAddTransient<IWebhookReceiver, WebhookReceiver>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<WebhookSignatureOptions>, WebhookSignatureOptionsValidator>());

        return services.AddOptions<WebhookSignatureOptions>(name).ValidateOnStart();
    }

    /// <summary>Turns <see cref="WebhookSignatureOptions.GetValidationErrors"/> into options validation failures.</summary>
    private sealed class WebhookSignatureOptionsValidator : IValidateOptions<WebhookSignatureOptions>
    {
        public ValidateOptionsResult Validate(string? name, WebhookSignatureOptions options)
        {
            var errors = options.GetValidationErrors();
            return errors.Count == 0
                ? ValidateOptionsResult.Success
                : ValidateOptionsResult.Fail(errors.Select(error => $"Webhook '{name}': {error}"));
        }
    }
}
