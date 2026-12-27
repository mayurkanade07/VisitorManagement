using System.Diagnostics;
using System.Text.RegularExpressions;
using VisitorManagement.Application.Common;
using VisitorManagement.Application.Dtos;
using VisitorManagement.Application.Interfaces.Services;

namespace VisitorManagement.Api.Middleware;

/// <summary>
/// Accepts a safe incoming X-Correlation-ID (or generates one), exposes it on HttpContext, returns it in the
/// response header and puts it in the logging scope so every log line of the request carries the same id.
/// </summary>
public class CorrelationIdMiddleware
{
    public const string HeaderName = "X-Correlation-ID";
    public const string ItemKey = "CorrelationId";

    private static readonly Regex SafeId = new("^[A-Za-z0-9\\-_]{8,64}$", RegexOptions.Compiled);

    private readonly RequestDelegate _next;
    private readonly ILogger<CorrelationIdMiddleware> _logger;

    public CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var incoming = context.Request.Headers[HeaderName].FirstOrDefault();
        var correlationId = incoming is not null && SafeId.IsMatch(incoming) ? incoming : Guid.NewGuid().ToString("N");

        context.Items[ItemKey] = correlationId;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        var scope = new Dictionary<string, object>
        {
            ["CorrelationId"] = correlationId,
            ["Source"] = LogSources.Api
        };

        using (_logger.BeginScope(scope))
        {
            var stopwatch = Stopwatch.StartNew();
            try
            {
                await _next(context);
            }
            finally
            {
                // Path only (no query string) so search terms never reach the logs.
                _logger.LogInformation("HTTP {Method} {Path} responded {StatusCode} in {ElapsedMs} ms",
                    context.Request.Method, context.Request.Path.Value, context.Response.StatusCode, stopwatch.ElapsedMilliseconds);
            }
        }
    }

    public static string Get(HttpContext context) =>
        context.Items.TryGetValue(ItemKey, out var value) && value is string id ? id : Guid.NewGuid().ToString("N");
}

public class HttpContextCorrelationIdAccessor : ICorrelationIdAccessor
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public HttpContextCorrelationIdAccessor(IHttpContextAccessor httpContextAccessor) =>
        _httpContextAccessor = httpContextAccessor;

    public string CorrelationId =>
        _httpContextAccessor.HttpContext is { } context ? CorrelationIdMiddleware.Get(context) : Guid.NewGuid().ToString("N");
}

public static class ErrorResponseWriter
{
    public static Task WriteAsync(
        HttpContext context, int status, string code, string message, IDictionary<string, string[]>? errors = null)
    {
        context.Response.StatusCode = status;
        var body = new ErrorResponse(status, code, message, CorrelationIdMiddleware.Get(context), errors);
        return context.Response.WriteAsJsonAsync(body);
    }
}
