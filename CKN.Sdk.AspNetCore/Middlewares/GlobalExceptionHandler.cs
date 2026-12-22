using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using CKN.Sdk.Core.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CKN.Sdk.AspNetCore.Middlewares;

/// <summary>
/// A global exception handler that translates domain and validation exceptions into RFC 9457 ProblemDetails.
/// </summary>
/// <remarks>
/// Security: unexpected exceptions never send their message or stack trace to the client outside the
/// <c>Development</c> environment. The client receives a generic title and a <c>traceId</c> that support staff can
/// use to find the full exception in the server logs. Domain (<see cref="CustomException"/>) and validation messages
/// are written for clients on purpose and are returned as before.
/// </remarks>
public sealed class GlobalExceptionHandler : IExceptionHandler
{
    /// <summary>The generic detail text returned for unexpected exceptions outside Development.</summary>
    public const string GenericErrorDetail = "The server could not process the request. Quote the traceId when you report the problem.";

    private readonly ILogger<GlobalExceptionHandler> _logger;
    private readonly bool _includeExceptionDetails;

    /// <summary>
    /// Initializes a new instance that never includes exception details in responses (production-safe default).
    /// </summary>
    /// <param name="logger">The logger.</param>
    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger)
        : this(logger, includeExceptionDetails: false)
    {
    }

    /// <summary>
    /// Initializes a new instance that includes exception messages only when the host runs in Development.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="environment">The host environment.</param>
    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger, IHostEnvironment environment)
        : this(logger, (environment ?? throw new ArgumentNullException(nameof(environment))).IsDevelopment())
    {
    }

    private GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger, bool includeExceptionDetails)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _includeExceptionDetails = includeExceptionDetails;
    }

    /// <inheritdoc />
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(exception);

        var traceId = Activity.Current?.Id ?? httpContext.TraceIdentifier;
        _logger.LogError(exception, "Unhandled exception for request {TraceId}", traceId);

        var problemDetails = new ProblemDetails
        {
            Instance = httpContext.Request.Path
        };

        if (exception is ValidationException validationException)
        {
            problemDetails.Title = "Validation Error";
            problemDetails.Status = StatusCodes.Status400BadRequest;
            problemDetails.Detail = "One or more validation errors occurred.";

            if (validationException.Errors != null)
            {
                problemDetails.Extensions["errors"] = validationException.Errors;
            }
        }
        else if (exception is CustomException customException)
        {
            // Domain exceptions carry client-facing messages by design.
            problemDetails.Title = "Domain Error";
            problemDetails.Status = customException.StatusCode;
            problemDetails.Detail = customException.Message;

            if (customException.Errors != null)
            {
                problemDetails.Extensions["errors"] = customException.Errors;
            }
        }
        else
        {
            problemDetails.Title = "An unexpected error occurred.";
            problemDetails.Status = StatusCodes.Status500InternalServerError;
            problemDetails.Detail = _includeExceptionDetails ? exception.Message : GenericErrorDetail;
        }

        problemDetails.Extensions["traceId"] = traceId;
        httpContext.Response.StatusCode = problemDetails.Status ?? StatusCodes.Status500InternalServerError;

        await httpContext.Response.WriteAsJsonAsync(problemDetails, cancellationToken).ConfigureAwait(false);

        return true;
    }
}
