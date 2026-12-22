using System.Net;
using System.Text.Json;
using CKN.Sdk.AspNetCore.Middlewares;
using CKN.Sdk.Core.Common.Results;
using CKN.Sdk.Core.Exceptions;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace CKN.Sdk.Tests.AspNetCore;

public class GlobalExceptionHandlerTests
{
    private readonly Mock<ILogger<GlobalExceptionHandler>> _loggerMock;
    private readonly GlobalExceptionHandler _handler;

    public GlobalExceptionHandlerTests()
    {
        _loggerMock = new Mock<ILogger<GlobalExceptionHandler>>();
        _handler = new GlobalExceptionHandler(_loggerMock.Object);
    }

    [Fact]
    public async Task TryHandleAsync_WithValidationException_ShouldReturnBadRequest()
    {
        // Arrange
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        
        var exception = new ValidationException(new Dictionary<string, string[]> 
        { 
            { "Field", new[] { "Error message" } }
        });

        // Act
        var result = await _handler.TryHandleAsync(context, exception, CancellationToken.None);

        // Assert
        result.Should().BeTrue();
        context.Response.StatusCode.Should().Be((int)HttpStatusCode.BadRequest);
        
        context.Response.Body.Seek(0, SeekOrigin.Begin);
        var reader = new StreamReader(context.Response.Body);
        var responseBody = await reader.ReadToEndAsync();
        
        responseBody.Should().Contain("Validation Error");
        responseBody.Should().Contain("One or more validation errors occurred");
    }

    [Fact]
    public async Task TryHandleAsync_WithGenericException_ShouldReturnInternalServerErrorWithoutDetails()
    {
        // Arrange
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        context.TraceIdentifier = "trace-123";

        var exception = new Exception("Test generic error with connection string Server=secret");

        // Act
        var result = await _handler.TryHandleAsync(context, exception, CancellationToken.None);

        // Assert
        result.Should().BeTrue();
        context.Response.StatusCode.Should().Be((int)HttpStatusCode.InternalServerError);

        var responseBody = await ReadBodyAsync(context);

        responseBody.Should().Contain("An unexpected error occurred");
        responseBody.Should().Contain("traceId");
        responseBody.Should().NotContain("Test generic error");
        responseBody.Should().NotContain("secret");
    }

    [Fact]
    public async Task TryHandleAsync_InProduction_ShouldNotLeakExceptionMessage()
    {
        // Arrange
        var environment = new Mock<IHostEnvironment>();
        environment.SetupGet(e => e.EnvironmentName).Returns(Environments.Production);
        var handler = new GlobalExceptionHandler(_loggerMock.Object, environment.Object);
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        // Act
        await handler.TryHandleAsync(context, new InvalidOperationException("internal detail"), CancellationToken.None);

        // Assert
        var responseBody = await ReadBodyAsync(context);
        responseBody.Should().NotContain("internal detail");
        responseBody.Should().Contain("traceId");
    }

    [Fact]
    public async Task TryHandleAsync_InDevelopment_ShouldIncludeExceptionMessage()
    {
        // Arrange
        var environment = new Mock<IHostEnvironment>();
        environment.SetupGet(e => e.EnvironmentName).Returns(Environments.Development);
        var handler = new GlobalExceptionHandler(_loggerMock.Object, environment.Object);
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        // Act
        await handler.TryHandleAsync(context, new InvalidOperationException("developer detail"), CancellationToken.None);

        // Assert
        var responseBody = await ReadBodyAsync(context);
        responseBody.Should().Contain("developer detail");
    }

    private static async Task<string> ReadBodyAsync(HttpContext context)
    {
        context.Response.Body.Seek(0, SeekOrigin.Begin);
        using var reader = new StreamReader(context.Response.Body);
        return await reader.ReadToEndAsync();
    }
}
