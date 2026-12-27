using VisitorManagement.Application.Exceptions;

namespace VisitorManagement.Api.Middleware;

/// <summary>
/// Single place that turns exceptions into the stable error contract. Technical details are logged server-side
/// together with the correlation id and are never returned to the caller.
/// </summary>
public class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex) when (!context.Response.HasStarted)
        {
            await HandleAsync(context, ex);
        }
    }

    private async Task HandleAsync(HttpContext context, Exception exception)
    {
        switch (exception)
        {
            case ValidationException validation:
                _logger.LogWarning("Validation failed for fields {Fields}", string.Join(',', validation.Errors.Keys));
                await ErrorResponseWriter.WriteAsync(context, StatusCodes.Status400BadRequest, "validation_failed", validation.Message, validation.Errors);
                break;

            case InvalidCredentialsException:
                await ErrorResponseWriter.WriteAsync(context, StatusCodes.Status401Unauthorized, "invalid_credentials",
                    "Invalid username or password. Please verify your credentials and try again.");
                break;

            case NotFoundException notFound:
                _logger.LogInformation("Not found: {Message}", notFound.Message);
                await ErrorResponseWriter.WriteAsync(context, StatusCodes.Status404NotFound, "not_found", notFound.Message);
                break;

            case ConflictException conflict:
                _logger.LogWarning("Conflict: {Message}", conflict.Message);
                await ErrorResponseWriter.WriteAsync(context, StatusCodes.Status409Conflict, "conflict", conflict.Message);
                break;

            case BadHttpRequestException:
                _logger.LogWarning(exception, "Malformed request");
                await ErrorResponseWriter.WriteAsync(context, StatusCodes.Status400BadRequest, "validation_failed", "The request could not be read.");
                break;

            case OperationCanceledException when context.RequestAborted.IsCancellationRequested:
                _logger.LogInformation("Request cancelled by the client");
                context.Response.StatusCode = 499;
                break;

            default:
                _logger.LogError(exception, "Unhandled exception while processing {Method} {Path}", context.Request.Method, context.Request.Path.Value);
                var correlationId = CorrelationIdMiddleware.Get(context);
                await ErrorResponseWriter.WriteAsync(context, StatusCodes.Status500InternalServerError, "unexpected_error",
                    $"Unable to complete the request. Reference: {correlationId}.");
                break;
        }
    }
}
