using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using VisitorManagement.Api.Middleware;

namespace VisitorManagement.IntegrationTests;

public class ExceptionHandlingMiddlewareTests
{
    [Fact]
    public async Task UnexpectedException_Returns500WithSafeMessageAndCorrelationId_WithoutLeakingDetails()
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        context.Items[CorrelationIdMiddleware.ItemKey] = "unit-correlation-0003";
        var middleware = new ExceptionHandlingMiddleware(
            _ => throw new InvalidOperationException("Cannot open database 'secret-db' with password=hunter2"),
            NullLogger<ExceptionHandlingMiddleware>.Instance);

        await middleware.InvokeAsync(context);

        Assert.Equal(500, context.Response.StatusCode);
        context.Response.Body.Position = 0;
        var body = await new StreamReader(context.Response.Body).ReadToEndAsync();
        using var json = JsonDocument.Parse(body);
        Assert.Equal("unexpected_error", json.RootElement.GetProperty("code").GetString());
        Assert.Equal("unit-correlation-0003", json.RootElement.GetProperty("correlationId").GetString());
        Assert.Contains("Reference: unit-correlation-0003", json.RootElement.GetProperty("message").GetString());
        Assert.DoesNotContain("hunter2", body);
        Assert.DoesNotContain("secret-db", body);
    }
}
